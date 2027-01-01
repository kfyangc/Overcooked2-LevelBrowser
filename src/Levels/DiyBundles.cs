using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace LevelBrowser
{
    // DIYLevel 0.12 exposes metadata until the chosen set is loaded.
    internal sealed class DiyBundles
    {
        readonly Type manager, network, loader, infoBundle;
        internal readonly Type SaveManager;

        internal DiyBundles(Type manager)
        {
            this.manager=manager;
            var assembly=manager.Assembly;
            network=assembly.GetType("OC2DIYLevel.Networking.DIYLevelCommunication",true);
            loader=assembly.GetType("OC2DIYLevel.LevelSetBundles.LevelSetLoader",true);
            infoBundle=assembly.GetType("OC2DIYLevel.LevelSetBundles.InfoBundle",true);
            SaveManager=assembly.GetType("OC2DIYLevel.LevelSetBundles.DIYLevelSaveManager",true);
        }

        static object Get(Type type,string name) => type.GetProperty(name).GetValue(null,null);
        static object Field(object obj,string name) => obj.GetType().GetField(name).GetValue(obj);
        internal System.Reflection.MethodInfo WorldMap => manager.GetMethod("LoadWorldMapServer");
        internal bool Ready => (bool)Get(manager,"IsInitialized");
        internal IList Catalog => (IList)Get(manager,"levelSetInfos");
        internal object SessionSet => manager.GetField("sessionLevelSet").GetValue(null);
        internal object Selected
        {
            get => manager.GetField("selectedLevelSet").GetValue(null);
            private set => manager.GetField("selectedLevelSet").SetValue(null,value);
        }

        internal string SavePath(object set,int slot,bool fallback)
        {
            var path=SaveManager.GetMethod("GetFileAddress");
            string file=(string)path.Invoke(null,new object[]{set,slot});
            return fallback && set!=null && Slots.FileMissing(file)
                ? (string)path.Invoke(null,new object[]{null,slot}) : file;
        }

        // The native request also selects the matching set on each guest before
        // the game sends its save RPC. Keep the check alive through the picker.
        object Check => Get(network,"levelSetCheck");
        Action owner;
        internal bool Checking => owner!=null;
        internal bool Accepted { get; private set; }

        internal void BeginCheck(object set)
        {
            if (Check!=null) throw new InvalidOperationException("DIYLevel check already active");
            Accepted=false;
            var uid=new Guid((string)Field(set,"uid"));
            var baseUid=new Guid((string)Field(set,"baseUID"));
            Selected=set;
            owner=()=>owner=null;
            Func<bool> complete=()=>
            {
                Accepted=(bool)GetInstance(Check,"AllInstalled");
                return Accepted;
            };
            try
            {
                network.GetMethod("BeginLevelSetCheck").Invoke(null,new object[]{uid,baseUid,complete,owner});
                if (Check==null) owner=null;
            }
            catch
            {
                EndCheck(false);
                throw;
            }
        }

        internal void EndCheck(bool started)
        {
            var check=Check;
            if (owner!=null && check!=null && ReferenceEquals(Field(check,"OnEnd"),owner))
                network.GetMethod("EndLevelSetCheck").Invoke(null,null);
            owner=null;
            if (!started) Selected=null;
        }

        static object GetInstance(object obj,string name) => obj.GetType().GetProperty(name).GetValue(obj,null);

        internal IEnumerator Dispatch(DiyLibrary.Kitchen kitchen,GameSession session,bool variant)
        {
            // The native loader normally populates configs after LoadLevel.
            // Mode selection needs the real config at ServerMessenger.LoadLevel.
            if (variant)
            {
                loader.GetMethod("Select").Invoke(null,new[]{kitchen.Set});
                var current=Get(loader,"Current");
                loader.GetMethod("Begin").Invoke(current,null);
                while (ReferenceEquals(current,Get(loader,"Current")) && !(bool)GetInstance(current,"Finished"))
                    yield return null;
                if (!ReferenceEquals(current,Get(loader,"Current"))) yield break;
                // On failure let DIYLevel's loading screen handle the return.
            }
            if (!session || session!=GameUtils.GetGameSession() || SessionSet!=kitchen.Set || Selected!=kitchen.Set)
                yield break;
            // The native single-kitchen quit and outro hooks key off this value.
            session.TypeSettings.WorldMapScene="WorldMap";
            session.GameModeKind=GameModes.Kind.Campaign;
            session.CommitGameModeSessionConfig();
            session.FillShownMetaDialogStatus();
            manager.Assembly.GetType("OC2DIYLevel.Extension.ServerMessengerPublicizer",true)
                .GetMethod("SetupCoopSession").Invoke(null,new object[]{session});
            manager.GetMethod("LoadLevelServer").Invoke(null,new object[]{kitchen.Scene});
        }

        // Only the main thread owns Unity objects. Workers publish immutable
        // pixel data and never queue more work than the visible cards need.
        sealed class Read
        {
            internal DiyLibrary.Kitchen Kitchen;
            internal volatile bool Cancelled;
            internal volatile DirectCoverData Data;

            internal void Run(object state)
            {
                try { Data=DirectCoverReader.ReadCover(Kitchen.BundlePath,Kitchen.Scene,()=>Cancelled); }
                catch (OperationCanceledException) { }
            }
        }

        sealed class Cover
        {
            internal Sprite Image;
            internal int Bytes, Frame;
        }

        readonly List<Read> reads=new List<Read>();
        readonly Dictionary<string,Cover> covers=new Dictionary<string,Cover>();
        int used;
        internal bool Reading { get; private set; }

        internal void CancelReads()
        {
            foreach (var read in reads) read.Cancelled=true;
            reads.Clear();
        }

        internal void Request(DiyLibrary.Kitchen kitchen)
        {
            if (kitchen.NoCover || Checking) return;
            if (covers.TryGetValue(kitchen.CoverKey,out var cover))
            {
                if (cover.Image)
                {
                    cover.Frame=Time.frameCount;
                    kitchen.Image=cover.Image;
                    return;
                }
                Evict(kitchen.CoverKey);
            }
            if (kitchen.NativeCover)
            {
                if (Reading || LoadingScreenFlow.IsLoading) return;
                var current=Get(loader,"Current");
                if (current!=null && Field(current,"LevelSet")==kitchen.Set) return;
                ((MonoBehaviour)Get(manager,"Instance")).StartCoroutine(Preview(kitchen));
                return;
            }
            if (reads.Count>=3) return;
            foreach (var pending in reads)
                if (pending.Kitchen.CoverKey==kitchen.CoverKey) return;
            var read=new Read { Kitchen=kitchen };
            if (ThreadPool.QueueUserWorkItem(read.Run)) reads.Add(read);
        }

        internal void Pump()
        {
            for (int i=reads.Count-1;i>=0;i--)
            {
                var read=reads[i];
                var data=read.Data;
                if (data==null) continue;
                reads.RemoveAt(i);
                var kitchen=read.Kitchen;
                if (data.Status==DirectCoverStatus.NoScreenshot) { kitchen.NoCover=true; continue; }
                if (data.Status!=DirectCoverStatus.Ok)
                {
                    kitchen.NativeCover=true;
                    Debug.Log("[LevelBrowser] Native preview for "+kitchen.Scene+": "+data.FallbackReason);
                    continue;
                }
                Texture2D texture=null;
                try
                {
                    texture=new Texture2D(data.Width,data.Height,(TextureFormat)data.TextureFormat,false);
                    texture.LoadRawTextureData(data.RawData);
                    texture.Apply(false,true);
                    texture.wrapMode=TextureWrapMode.Clamp;
                    var rect=new Rect(data.RectX,data.RectY,data.RectWidth,data.RectHeight);
                    var image=Sprite.Create(texture,rect,new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
                    if (!image) throw new InvalidOperationException("Cannot create cover sprite");
                    Store(kitchen,image,data.RawData.Length);
                    texture=null;
                }
                catch (Exception error)
                {
                    kitchen.NativeCover=true;
                    Debug.LogWarning("[LevelBrowser] Cover upload: "+error.Message);
                }
                finally { if (texture) UnityEngine.Object.Destroy(texture); }
            }
        }

        void Store(DiyLibrary.Kitchen kitchen,Sprite image,int bytes)
        {
            if (covers.ContainsKey(kitchen.CoverKey)) Evict(kitchen.CoverKey);
            while (covers.Count>0 && (covers.Count>=192 || used+bytes>32*1024*1024))
            {
                string oldest=null;
                foreach (var pair in covers)
                    if (oldest==null || pair.Value.Frame<covers[oldest].Frame) oldest=pair.Key;
                Evict(oldest);
            }
            used+=bytes;
            kitchen.Image=image;
            covers.Add(kitchen.CoverKey,new Cover { Image=image,Bytes=bytes,Frame=Time.frameCount });
        }

        // Only unsupported bundle formats need the native Unity loader.
        IEnumerator Preview(DiyLibrary.Kitchen kitchen)
        {
            Reading=true;
            try
            {
                using (var source=(IDisposable)Activator.CreateInstance(infoBundle))
                {
                    yield return infoBundle.GetMethod("Load").Invoke(source,new object[]{kitchen.BundlePath});
                    var info=GetInstance(source,"Info");
                    if (info==null) yield break;
                    foreach (var level in (Array)Field(info,"levelInfos"))
                    {
                        if (level==null || (string)Field(level,"sceneName")!=kitchen.Scene) continue;
                        var sprite=Field(level,"screenshot") as Sprite;
                        if (sprite) Store(kitchen,Copy(sprite),320*240*4);
                        break;
                    }
                }
            }
            finally { Reading=false; kitchen.NoCover=!kitchen.Image; }
        }

        // InfoBundle.Dispose unloads its sprites, so keep only a small GPU copy.
        static Sprite Copy(Sprite sprite)
        {
            var rect=sprite.textureRect;
            var texture=sprite.texture;
            int w=Mathf.Clamp((int)rect.width,1,320);
            int h=Mathf.Clamp(Mathf.RoundToInt(w*rect.height/rect.width),1,240);
            var old=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(w,h);
            try
            {
                Graphics.Blit(texture,rt,new Vector2(rect.width/texture.width,rect.height/texture.height),
                    new Vector2(rect.x/texture.width,rect.y/texture.height));
                RenderTexture.active=rt;
                var copy=new Texture2D(w,h,TextureFormat.RGBA32,false);
                copy.ReadPixels(new Rect(0,0,w,h),0,0);
                copy.Apply(false,true);
                return Sprite.Create(copy,new Rect(0,0,w,h),new Vector2(.5f,.5f));
            }
            finally { RenderTexture.active=old; RenderTexture.ReleaseTemporary(rt); }
        }

        void Evict(string key)
        {
            var entry=covers[key];
            covers.Remove(key);
            used-=entry.Bytes;
            var sprite=entry.Image;
            if (!sprite) return;
            UnityEngine.Object.Destroy(sprite.texture);
            UnityEngine.Object.Destroy(sprite);
        }

        internal void Clear()
        {
            CancelReads();
            foreach (string key in new List<string>(covers.Keys)) Evict(key);
            DirectCoverReader.ClearCache();
        }
    }
}
