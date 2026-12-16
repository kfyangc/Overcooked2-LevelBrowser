using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace LevelBrowser
{
    // Keep the optional plugin types out of the assembly's load-time dependencies.
    internal sealed partial class DiyLibrary
    {
        static bool Contains(string value,string term) =>
            !string.IsNullOrEmpty(value)&&value.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;

        internal sealed class Kitchen
        {
            internal object Info;
            internal string Name, OtherName, Scene, Key;
            internal Sprite Image;
        }

        internal sealed class Collection
        {
            internal object Identity;
            internal string Name, Author, Version, Uid, PinKey;
            internal int Completed=-1;
            internal Report Availability;
            internal readonly List<Kitchen> Items=new List<Kitchen>();
            internal string Chinese,English;
            string lastQuery;
            List<Kitchen> results;

            // Pack terms apply to every kitchen. The rest must match the same kitchen.
            internal List<Kitchen> Search(string query)
            {
                if (query.Length==0) return Items;
                if (lastQuery==query) return results;
                var matches=Items;
                foreach(string term in query.Split((char[])null,StringSplitOptions.RemoveEmptyEntries))
                {
                    if (Contains(Chinese??Name,term)||Contains(English,term)||Contains(Author,term)) continue;
                    matches=matches.FindAll(k=>Contains(k.Name,term)||Contains(k.OtherName,term));
                    if (matches.Count==0) break;
                }
                lastQuery=query;
                return results=matches;
            }

            internal bool MatchesMetadata(string query) => Search(query)==Items;
            internal bool Matches(string query) => MatchesMetadata(query)||Search(query).Count>0;
        }

        internal readonly List<Collection> Sets=new List<Collection>();
        readonly FieldInfo catalog;
        readonly MethodInfo select, preview;
        readonly FieldInfo boundImage, boundKey;
        readonly object sharing, scores;
        internal readonly DiyModes Modes;
        readonly Type identityType;
        readonly MethodInfo capture, read, getScores, scoreKey, resolve;
        readonly PropertyInfo players;
        object[] snapshot=new object[0];
        bool? lastChinese;

        internal static bool Installed => Chainloader.PluginInfos.ContainsKey("dev.gua.overcooked.diylevel");
        static string Name(string zh,string en) => string.IsNullOrEmpty(zh)?en:string.IsNullOrEmpty(en)?zh:Words.IsChinese?zh:en;

        static object Field(object obj,string key) => AccessTools.Field(obj.GetType(),key).GetValue(obj);
        static object Property(object obj,string key) => AccessTools.Property(obj.GetType(),key).GetValue(obj,null);
        static string Text(object obj,string key) => Field(obj,key) as string??"";

        internal DiyLibrary()
        {
            var plugin=Chainloader.PluginInfos["dev.gua.overcooked.diylevel"].Instance;
            var assembly=plugin.GetType().Assembly;
            catalog=AccessTools.Field(assembly.GetType("OC2DIYLevel.DIYLevelAssetBundleManager",true),"levelSetInfos");
            select=AccessTools.Method(assembly.GetType("OC2DIYLevel.DIYLevelEntryUI",true),"OnLevelSelected");
            var fast=AccessTools.TypeByName("DIYLevelFastInit.OnDemandResources");
            if (fast!=null)
            {
                preview=AccessTools.Method(fast,"PreviewPrefix");
                var cache=fast.Assembly.GetType("DIYLevelFastInit.ThumbnailCache",true);
                boundImage=AccessTools.Field(cache,"_image");
                boundKey=AccessTools.Field(cache,"_boundKey");
            }
            BepInEx.PluginInfo info;
            if (!Chainloader.PluginInfos.TryGetValue("com.ch3ngyz.plugin.diylevel.sorting",out info)) return;
            Modes=new DiyModes(info.Instance);
            sharing=Field(info.Instance,"MapSharing");
            scores=Field(info.Instance,"SaveScores");
            var mod=sharing.GetType().Assembly;
            identityType=mod.GetType("OC2DIYLevelSorting.MapIdentity",true);
            capture=AccessTools.Method(sharing.GetType(),"CaptureEntryGate");
            resolve=AccessTools.Method(mod.GetType("OC2DIYLevelSorting.MapPresence",true),"Resolve");
            players=AccessTools.Property(sharing.GetType(),"PlayerSlots");
            read=AccessTools.Method(scores.GetType(),"Read");
            getScores=AccessTools.Method(sharing.GetType(),"GetScores");
            scoreKey=AccessTools.Method(mod.GetType("OC2DIYLevelSorting.SaveScoreKey",true),"Create");
        }

        internal bool Refresh()
        {
            Words.Refresh();
            var raw=catalog.GetValue(null) as IList;
            int count=raw==null?0:raw.Count;
            var next=new object[count];
            bool changed=count!=snapshot.Length||lastChinese!=Words.IsChinese;
            for (int i=0;i<count;i++)
            {
                next[i]=Property(raw[i],"Value");
                changed|=i>=snapshot.Length||!ReferenceEquals(next[i],snapshot[i]);
            }
            if (!changed) return false;
            lastChinese=Words.IsChinese;
            Sets.Clear();
            foreach (var set in next)
            {
                if (!(set as UnityEngine.Object)) continue;
                var items=Field(set,"levelInfos") as Array;
                if (items==null) continue;
                var zh=Text(set,"levelSetNameZH");
                var en=Text(set,"levelSetName");
                var group=new Collection {Name=Name(zh,en),Chinese=zh,English=en,Author=Text(set,"author"),
                    Version=Text(set,"version"),Uid=Text(set,"uid")};
                if (identityType!=null)
                    group.Identity=Activator.CreateInstance(identityType,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,
                        null,new object[]{zh,en,group.Author},null);
                string identity=Text(set,"baseUID");
                if (identity.Length==0) identity=group.Uid;
                if (identity.Length==0) identity=en+"\n"+zh+"\n"+group.Author;
                group.PinKey=Browser.CollectionKey(identity);
                foreach (var item in items)
                {
                    if (!(item as UnityEngine.Object)) continue;
                    string scene=Text(item,"sceneName");
                    if (scene.Length==0) continue;
                    string chinese=Text(item,"levelNameZH"),english=Text(item,"levelName");
                    string title=Name(chinese,english);
                    group.Items.Add(new Kitchen {Info=item,Scene=scene,Key=Browser.KitchenKey(identity,scene),
                        Name=title.Length==0?scene:title,OtherName=title==chinese?english:chinese});
                }
                if (group.Items.Count>0) Sets.Add(group);
            }
            snapshot=next;
            return true;
        }

        internal bool Request(Image target,Kitchen kitchen)
        {
            kitchen.Image=Field(kitchen.Info,"screenshot") as Sprite;
            if (kitchen.Image||preview==null) return false;
            return !(bool)preview.Invoke(null,new object[]{target,kitchen.Info});
        }

        readonly bool[] missing=new bool[3];
        readonly string[] savePaths=new string[3];
        bool checkedSlots;
        internal bool Empty(int slot)
        {
            if (!checkedSlots)
            {
                var type=select.DeclaringType.Assembly.GetType("OC2DIYLevel.DIYLevelSaveManager",true);
                var path=AccessTools.Method(type,"GetFileAddress");
                for (int i=0;i<3;i++)
                {
                    string file=savePaths[i]=(string)path.Invoke(null,new object[]{i});
                    missing[i]=!System.IO.File.Exists(file);
                    if (!missing[i]&&scores==null) ReadLocalFile(type,file,i);
                }
                checkedSlots=true;
            }
            return missing[slot];
        }

        internal int Stars(Kitchen kitchen,int slot)
        {
            return LocalResults(kitchen)[slot]?.Stars??0;
        }

        // Only consume the return queued by our own OnLevelSelected call.
        internal static void ConsumeReturn(string key)
        {
            BepInEx.PluginInfo info;
            if (!Chainloader.PluginInfos.TryGetValue("com.ch3ngyz.plugin.diylevel.sorting",out info)) return;
            var restore=Field(info.Instance,"Return");
            if (restore==null) return;
            var state=Field(restore,"State");
            if (state==null || !(bool)Field(state,"Pending")) return;
            var scene=Text(state,"SceneName");
            if (key.EndsWith(":"+Browser.SceneToken(scene),StringComparison.Ordinal))
                AccessTools.Method(state.GetType(),"Complete").Invoke(state,null);
        }

        internal int Progress(Collection group)
        {
            if (group.Items.Count==0) return -1;
            if (group.Completed>=0) return group.Completed;
            return group.Completed=group.Items.FindAll(k=>Array.Exists(LocalResults(k),v=>v!=null)).Count;
        }

        internal IEnumerable<Collection> Remote()
        {
            if (sharing==null) yield break;
            foreach (object entry in (IEnumerable)Field(sharing,"remoteEntries"))
            {
                object id=Property(entry,"Identity");
                string zh=(string)Property(id,"ChineseName"),en=(string)Property(id,"EnglishName");
                yield return new Collection {Identity=id,Version="",Chinese=zh,English=en,Name=Name(zh,en),
                    Author=(string)Property(id,"Author")};
            }
        }
        internal bool Answered(Image target) => target.sprite ||
            (ReferenceEquals(boundImage.GetValue(null),target)&&boundKey.GetValue(null)!=null);
        internal void Cancel(Image target)
        {
            if (preview!=null&&target) preview.Invoke(null,new object[]{target,null});
        }

        internal void Launch(Kitchen item,FrontendRootMenu root)
        {
            // DIYLevel dereferences the carousel handler before invoking Show.
            // Its normal menu only binds that handler in FrontendDLCMenu.Show.
            var field=AccessTools.Field(select.DeclaringType,"dlcSelectButton");
            var original=(DlcSelectButton)field.GetValue(null);
            var dlc=root.GetComponentInChildren<FrontendDLCMenu>(true);
            var button=original?original:root.GetComponentInChildren<DlcSelectButton>(true);
            if (!dlc||!button) throw new InvalidOperationException("Missing DIYLevel DLC carousel");
            var handler=AccessTools.Field(typeof(DlcSelectButton),"m_buttonHandler");
            var before=handler.GetValue(button);
            try
            {
                field.SetValue(null,button);
                handler.SetValue(button,dlc);
                select.Invoke(null,new object[]{item.Scene});
            }
            finally
            {
                handler.SetValue(button,before);
                field.SetValue(null,original);
            }
        }

        internal LevelScore[,] SharedScores(Collection set,Kitchen item)
        {
            if (scores==null) return null;
            var key=scoreKey.Invoke(null,new object[]{set.Uid,item.Scene});
            if (key==null) return null;
            var result=new LevelScore[4,3];
            foreach (var slot in (Array)players.GetValue(sharing,null))
            {
                if (slot==null||(bool)Field(slot,"IsLocal")) continue;
                int player=(int)Field(slot,"Slot");
                if (player<0||player>=4) continue;
                var records=(Array)getScores.Invoke(sharing,new[]{Field(slot,"SourceId"),key});
                if (records==null) continue;
                for(int i=0;i<Math.Min(records.Length,3);i++)
                    result[player,i]=ReadRecord(records.GetValue(i));
            }
            return result;
        }

        internal sealed class Report
        {
            internal string Status, Details;
            internal bool Blocked, Warn;
            internal int Filter;
        }

        // Only a complete set of matching reports qualifies for "ready".
        internal static int Category(int expected,int matching,bool missing,bool mismatch,bool pending)
        {
            if (missing) return 2;
            if (pending) return 4;
            if (mismatch) return 3;
            return matching==expected?1:4;
        }

        internal object Context(Collection group) => sharing==null?null:capture.Invoke(sharing,new[]{group.Identity});

        internal Report Check(Collection group,object context,int remoteCount,bool launching=false)
        {
            if (remoteCount==0&&context==null) return new Report {Status=Words.Get(Word.FilterLocal),Details="1P   "+group.Version};
            int reported=0, observed=0;
            var details=new List<string>();
            string missing=null, mismatch=null, waiting=null;
            if (context!=null)
            {
                foreach (var slot in (Array)Field(context,"Slots"))
                {
                    string id=((int)Field(slot,"Slot")+1)+"P  ";
                    if ((bool)Field(slot,"IsLocal")) { details.Add(id+(group.Items.Count==0?Words.Get(Word.Missing):group.Version)); continue; }
                    observed++;
                    var presence=resolve.Invoke(null,new[]{Field(slot,"Catalog"),group.Identity});
                    string state=Property(presence,"State").ToString();
                    string version=(string)Property(presence,"Version");
                    string value=version;
                    if (state=="Missing") missing=id+(value=Words.Get(Word.MissingCollection));
                    else if (state=="Loading") waiting=id+(value=Words.Get(Word.Syncing));
                    else if (state=="Loaded")
                    {
                        reported++;
                        if (version!=group.Version||version=="") mismatch=id+Words.Get(Word.VersionMismatch);
                    }
                    else if (state=="MultipleVersions"||state=="VersionUnknown")
                        mismatch=id+(value=Words.Get(Word.CheckVersion));
                    else value=Words.Get(Word.Unknown);
                    details.Add(id+value);
                }
            }
            string decision=launching&&context!=null?Field(Field(context,"Decision"),"State").ToString():"";
            bool blocked=missing!=null||waiting!=null||decision=="Missing"||decision=="Pending";
            int filter=Category(Math.Max(remoteCount,observed),reported,missing!=null,mismatch!=null,waiting!=null);
            bool warn=filter!=1||decision=="VersionMismatch"||decision=="Damaged";
            return new Report {Blocked=blocked,Warn=warn,Details=string.Join("\n",details.ToArray()),
                Filter=filter,
                Status=missing??waiting??mismatch??(blocked?Words.Get(Word.NotReady):
                    warn?Words.Get(Word.FilterUnverified):remoteCount==0?Words.Get(Word.FilterLocal):Words.Get(Word.FilterReady))};
        }
    }
}
