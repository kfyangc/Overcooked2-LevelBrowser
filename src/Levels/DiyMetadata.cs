using System;
using System.Collections.Generic;
using System.IO;
using LitJson;

namespace LevelBrowser
{
    // Match DIYLevel's metadata v1 wire format, including its nested JSON strings.
    internal sealed class DiyMetadata
    {
        internal sealed class Level
        {
            public string levelName="", levelNameZH="", sceneName="";
        }

        public int metadataVersion;
        public string levelSetName="", levelSetNameZH="", author="", version="", uid="", baseUID="";
        public string worldMapSceneName="", infoBundleName="";
        // The game's LitJson boxes JSON integers as Int32 or Int64 without widening.
        public object infoBundleSize;
        public long infoBundleLastWriteTime;
        public string[] levelInfosJson;
        internal Level[] Levels;

        static bool IsInfo(string name) => !string.IsNullOrEmpty(name) && Path.GetFileName(name)==name &&
            name.StartsWith("info",StringComparison.OrdinalIgnoreCase) &&
            !name.EndsWith(".manifest",StringComparison.OrdinalIgnoreCase) &&
            !name.EndsWith(".meta",StringComparison.OrdinalIgnoreCase);

        bool Matches(FileInfo file) => file.Exists &&
            (infoBundleSize is int || infoBundleSize is long) && file.Length==Convert.ToInt64(infoBundleSize) &&
            file.LastWriteTimeUtc.Ticks==infoBundleLastWriteTime;

        static DiyMetadata Read(string path,string folder)
        {
            if (!File.Exists(path)) return null;
            var data=JsonMapper.ToObject<DiyMetadata>(File.ReadAllText(path));
            if (data==null || data.metadataVersion!=1 || !IsInfo(data.infoBundleName) ||
                !data.Matches(new FileInfo(Path.Combine(folder,data.infoBundleName))) ||
                data.levelInfosJson==null) return null;
            data.Levels=new Level[data.levelInfosJson.Length];
            for (int i=0;i<data.Levels.Length;i++)
            {
                var level=JsonMapper.ToObject<Level>(data.levelInfosJson[i]);
                if (string.IsNullOrEmpty(level?.sceneName)) return null;
                data.Levels[i]=level;
            }
            return data;
        }

        internal static DiyMetadata Load(string folder,out string warning)
        {
            warning=null;
            string path=Path.Combine(folder,"metadata.json");
            try
            {
                var cached=Read(path,folder);
                if (cached!=null) return cached;
            }
            catch (Exception) { /* Rebuild an unreadable cache from the bundle. */ }

            var files=Array.FindAll(new DirectoryInfo(folder).GetFiles("info*"),f=>IsInfo(f.Name));
            if (files.Length!=1) throw new IOException("Expected one info bundle");
            var file=files[0];
            var data=DirectCoverReader.ReadMetadata(file);
            data.metadataVersion=1;
            data.infoBundleName=file.Name;
            data.infoBundleSize=file.Length;
            data.infoBundleLastWriteTime=file.LastWriteTimeUtc.Ticks;
            data.levelInfosJson=Array.ConvertAll(data.Levels,level=>JsonMapper.ToJson(level));
            if (!data.Matches(new FileInfo(file.FullName))) throw new IOException("Info bundle changed during indexing");

            string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllText(temporary,JsonMapper.ToJson(data));
                if (File.Exists(path)) File.Replace(temporary,path,null);
                else File.Move(temporary,path);
            }
            catch (Exception error)
            {
                warning=error.Message;
                if (File.Exists(temporary)) File.Delete(temporary);
            }
            return data;
        }
    }

    // Inspect only the set and its referenced levels, in their serialized order.
    internal static partial class DirectCoverReader
    {
        internal static DiyMetadata ReadMetadata(FileInfo file)
        {
            ReadUnityFsHeader(file.FullName,file.Length,out var blocks,out var starts,out var nodes);
            DiyMetadata result=null;
            using (var source=new BlockReader(file.FullName,blocks,starts,null))
            foreach (var node in nodes)
            {
                if ((node.Flags & 4)==0) continue;
                var external=new List<string>();
                var objects=ReadObjectTable(source,node,external);
                foreach (var obj in objects.Values)
                {
                    if (obj.Type.ClassId!=114 || !obj.Type.Has("levelSetName") || !obj.Type.Has("levelInfos")) continue;
                    var data=new DiyMetadata();
                    Pointer[] levels=null;
                    Pointer map=default(Pointer);

                    var fields=obj.Type.Fields;
                    using (var reader=OpenObject(source,node,obj))
                    for (int i=1;i<fields.Length;i=fields[i].End)
                    {
                        switch (fields[i].Name)
                        {
                            case "levelSetName": data.levelSetName=ReadString(reader); break;
                            case "levelSetNameZH": data.levelSetNameZH=ReadString(reader); break;
                            case "author": data.author=ReadString(reader); break;
                            case "version": data.version=ReadString(reader); break;
                            case "uid": data.uid=ReadString(reader); break;
                            case "baseUID": data.baseUID=ReadString(reader); break;
                            case "worldMapInfo": map=ReadPointer(reader,fields,i); break;
                            case "levelInfos":
                                int element=ArrayData(fields,i);
                                levels=new Pointer[Count(reader,MaxItems)];
                                for (int j=0;j<levels.Length;j++) levels[j]=ReadPointer(reader,fields,element);
                                if (((fields[i].Meta|fields[i+1].Meta)&0x4000)!=0) Align(reader);
                                break;
                            default: SkipField(reader,fields,i); break;
                        }
                    }
                    if (levels==null) continue;
                    if (result!=null) throw new IOException("Ambiguous LevelSetInfo");
                    if (map.Id!=0) data.worldMapSceneName=map.File==0
                        ? ReadLevel(source,node,objects,map).sceneName
                        : ReadSharedMap(file,external[map.File-1],map.Id);
                    data.Levels=Array.ConvertAll(levels,p=>ReadLevel(source,node,objects,p));
                    result=data;
                }
            }
            return result ?? throw new IOException("Missing LevelSetInfo");
        }

        static string ReadSharedMap(FileInfo info,string asset,long id)
        {
            // DIYLevel loads common* beside the levels directory. Never open
            // a file path supplied by a bundle's external reference table.
            var root=info.Directory.Parent?.Parent;
            if (root==null) throw new IOException("Missing DIYLevel root");
            foreach (var file in root.GetFiles("common*"))
            {
                if (file.Extension==".manifest" || file.Extension==".meta") continue;
                ReadUnityFsHeader(file.FullName,file.Length,out var blocks,out var starts,out var nodes);
                foreach (var node in nodes)
                {
                    if (!string.Equals(node.Name,asset,StringComparison.OrdinalIgnoreCase)) continue;
                    using (var source=new BlockReader(file.FullName,blocks,starts,null))
                        return ReadLevel(source,node,ReadObjectTable(source,node),new Pointer { Id=id }).sceneName;
                }
            }
            throw new IOException("Missing shared world map asset "+asset);
        }

        static BinaryReader OpenObject(BlockReader source,NodeInfo node,ObjectEntry obj)
        {
            if (obj.Size>MaxObject) throw new IOException("Oversized metadata object");
            return new BinaryReader(new MemoryStream(source.ReadRange(node.Offset+obj.Offset,obj.Size),false));
        }

        static DiyMetadata.Level ReadLevel(BlockReader source,NodeInfo node,
            Dictionary<long,ObjectEntry> objects,Pointer pointer)
        {
            if (pointer.File!=0 || !objects.TryGetValue(pointer.Id,out var obj) || obj.Type.ClassId!=114)
                throw new IOException("Invalid level reference "+pointer.File+"/"+pointer.Id);
            var level=new DiyMetadata.Level();
            var fields=obj.Type.Fields;
            using (var reader=OpenObject(source,node,obj))
            for (int i=1;i<fields.Length;i=fields[i].End)
            {
                switch (fields[i].Name)
                {
                    case "sceneName": level.sceneName=ReadString(reader); break;
                    case "levelName": level.levelName=ReadString(reader); break;
                    case "levelNameZH": level.levelNameZH=ReadString(reader); break;
                    default: SkipField(reader,fields,i); break;
                }
            }
            if (string.IsNullOrEmpty(level.sceneName)) throw new IOException("Missing scene name");
            return level;
        }
    }
}
