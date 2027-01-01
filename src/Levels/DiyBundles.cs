using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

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

        readonly Queue<Sprite> thumbnails=new Queue<Sprite>();
        internal bool Reading { get; private set; }

        internal bool Request(Image target,DiyLibrary.Kitchen kitchen)
        {
            if (Reading || Checking || !target || LoadingScreenFlow.IsLoading) return false;
            var current=Get(loader,"Current");
            if (current!=null && Field(current,"LevelSet")==kitchen.Set) return false;
            target.sprite=null;
            ((MonoBehaviour)Get(manager,"Instance")).StartCoroutine(Preview(kitchen));
            return true;
        }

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
                    var levels=(Array)Field(info,"levelInfos");
                    // Reuse the open bundle for nearby cards. Limit work per
                    // frame and release promptly when a launch begins.
                    int start=kitchen.Siblings.IndexOf(kitchen);
                    for (int i=0;i<Math.Min(16,kitchen.Siblings.Count) && !Checking;i++)
                    {
                        var item=kitchen.Siblings[(start+i)%kitchen.Siblings.Count];
                        if (item.Image) continue;
                        foreach (var level in levels)
                        {
                            if (level==null || (string)Field(level,"sceneName")!=item.Scene) continue;
                            var sprite=Field(level,"screenshot") as Sprite;
                            if (sprite)
                            {
                                item.Image=Copy(sprite);
                                thumbnails.Enqueue(item.Image);
                                if (thumbnails.Count>64) Evict();
                            }
                            break;
                        }
                        if (i%4==3) yield return null;
                    }
                }
            }
            finally { Reading=false; }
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

        void Evict()
        {
            var sprite=thumbnails.Dequeue();
            if (!sprite) return;
            UnityEngine.Object.Destroy(sprite.texture);
            UnityEngine.Object.Destroy(sprite);
        }

        internal void Clear()
        {
            while (thumbnails.Count!=0) Evict();
        }
    }
}
