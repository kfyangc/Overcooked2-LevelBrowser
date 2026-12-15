using System;
using AssetBundles;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Team17.Online.Multiplayer.Messaging;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        FrontendOptionsMenu mapTemplate;
        GameObject templateHolder;
        readonly MapAssets mapAssets = new MapAssets();
        InGameRootMenu mapRoot;
        bool mapPending, mapReady, chooseAfterReturn, mapLaunching;
        BaseMenuBehaviour Owner => mapRoot ? (BaseMenuBehaviour)mapRoot : root;

        // The template survives a scene change, but its MonoScripts are owned by
        // StartScreen.sharedAssets. The game sweeps every inactive scene bundle
        // after EVERY scene load, including additive loads. Defer the last
        // Unload(true) until StartScreen owns a reference again.
        [HarmonyPatch(typeof(AssetBundleManager),nameof(AssetBundleManager.UnloadAssetBundle))]
        sealed class MapAssets
        {
            const string Bundle = "startscreen";
            bool held;

            internal bool Defer(string name,int references,bool needed)
            {
                if (name!=Bundle || references!=1 || (!held && !needed)) return false;
                held=true;
                return true;
            }

            internal bool Finish(int references)
            {
                bool release=held && references>1;
                held=false;
                return release;
            }

            static int References()
            {
                string error;
                var bundle=AssetBundleManager.GetLoadedAssetBundle(Bundle,out error);
                return bundle?.m_ReferencedCount ?? 0;
            }

            static bool Prefix(string __0)
            {
                var b=instance;
                if (__0!=Bundle || !b) return true;
                int count=References();
                bool starting=b.mapTemplate && (b.returnKey!=null || b.guestSelection);
                bool alreadyHeld=b.mapAssets.held;
                if (b.mapAssets.Defer(__0,count,starting))
                {
                    if (!alreadyHeld) b.Logger.LogInfo("[Return] Retaining StartScreen scripts for map browser.");
                    return false;
                }
                if (count<=1) b.DiscardTemplate();
                return true;
            }

            internal void FrontendLoaded()
            {
                if (!held || !Finish(References())) return;
                AssetBundleManager.UnloadAssetBundle(Bundle);
                instance.Logger.LogInfo("[Return] Released retained StartScreen reference.");
            }
        }

        void DiscardTemplate()
        {
            if (templateHolder) Destroy(templateHolder);
            templateHolder=null;
            mapTemplate=null;
        }

        void CacheTemplate(FrontendOptionsMenu source)
        {
            if (mapTemplate) return;
            DiscardTemplate();
            templateHolder = new GameObject("LevelBrowserTemplates",typeof(RectTransform));
            templateHolder.SetActive(false);
            templateHolder.transform.SetParent(transform,false);
            mapTemplate=Instantiate(source,templateHolder.transform,false);
            mapTemplate.gameObject.SetActive(false);
        }

        Transform MapCanvas()
        {
            var canvas=new GameObject("OfficialLevelCanvas",typeof(RectTransform),typeof(Canvas),
                typeof(CanvasScaler),typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<Canvas>().sortingOrder=25;
            var scaler=canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080);
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            return canvas.transform;
        }

        [HarmonyPatch(typeof(ClientWorldMapFlowController),"OnGameStateChanged")]
        static class MapState
        {
            static void Postfix(Serialisable __1)
            {
                var b=instance;
                if (!b || (b.returnKey==null && !b.guestSelection)) return;
                if (((GameStateMessage)__1).m_State==GameState.InMap) b.mapReady=true;
            }
        }

        [HarmonyPatch(typeof(ClientWorldMapFlowController),"UpdateSynchronising")]
        static class AfterMapIntro
        {
            static void Postfix(System.Collections.IEnumerator ___m_popupRoutine)
            {
                var b=instance;
                if (!b || !b.mapReady || ___m_popupRoutine!=null || !T17InGameFlow.Instance ||
                    LoadingScreenFlow.IsLoading || T17DialogBoxManager.HasAnyOpenDialogs() ||
                    GameUtils.RequireManager<SaveManager>().IsSaving) return;
                var menu=T17InGameFlow.Instance.m_Rootmenu;
                if (!menu || menu.CurrentGamepadUser==null || !menu.CachedEventSystem || menu.GetCurrentOpenMenu()) return;
                b.mapReady=false;
                if (!b.mapTemplate || b.packs==null)
                {
                    b.Logger.LogError("[Return] Cannot restore map browser: missing menu template or catalog");
                    return;
                }
                b.mapRoot=menu;
                // Direct kitchen loads can destroy the frontend without calling
                // ClientSavePicker.Hide. The map now owns the guest's focus.
                b.guestPickerOpen=b.guestAuto=false;
                b.seenView=null;
                b.submittedKey=null;
                b.progress.Clear();
                b.revision++;
                if (!Host) return;
                b.mapPending=false;
                b.returning=false;
                b.returnKey=null;
                if (b.group==0) b.RefreshFavorites();
                b.KeepVisible();
                b.Show();
            }
        }

        [HarmonyPatch(typeof(InGameRootMenu),"DoNavigateOnUICancel")]
        static class CancelMapPanel
        {
            static bool Prefix(InGameRootMenu __instance)
            {
                var b=instance;
                if (!b || !b.visible || b.mapRoot!=__instance) return true;
                if (!b.watching && !b.mapLaunching) b.BackOrExit();
                return false;
            }
        }

        void ChangeCampaign(string key)
        {
            Close();
            returnKey=key;
            chooseAfterReturn=returning=true;
            GameUtils.QuitLevel();
        }

        void SelectFromMap(Level level)
        {
            var session=GameUtils.GetGameSession();
            var variant=level.Scene.GetSceneVarient(Players);
            if (!session || variant==null || string.IsNullOrEmpty(variant.SceneName)) return;
            if (reloadGuests || session.DLC!=level.Pack.Id || session.SaveSlot!=PreviewSlot(level.Pack))
            {
                // The real save picker belongs to StartScreen.
                ChangeCampaign(level.Key);
                return;
            }
            var save=session.Progress.SaveData;
            if (!Slots.CanPlay(level,save) || GameUtils.RequireManager<SaveManager>().IsSaving) return;
            if (mapLaunching) return;
            mapLaunching=true;
            if (session.GameModeKind!=mode)
            {
                session.GameModeKind=mode;
                session.CommitGameModeSessionConfig();
            }
            session.LevelSettings=new GameSession.GameLevelSettings { SceneDirectoryVarientEntry=variant };
            session.Progress.SetLastLevelEntered(level.Index);
            GameUtils.GetMetaGameProgress().SetLastPlayedTheme(level.Scene.Theme);
            BeginRound(level);
            StartCoroutine(SaveBeforeMapLaunch(session,level,variant.PlayerCount));
        }

        System.Collections.IEnumerator SaveBeforeMapLaunch(GameSession session,Level level,int players)
        {
            var manager=GameUtils.RequireManager<SaveManager>();
            while (manager.IsSaving) yield return null;
            if (!session || !mapRoot) { mapLaunching=false; yield break; }
            SaveLoadResult? result=null;
            session.SaveSession(s=>{
                if (s.Status==SaveSystemStatus.SaveStatus.Complete) result=s.Result;
            });
            while (!result.HasValue && session) yield return null;
            mapLaunching=false;
            if (!session || !mapRoot) yield break;
            if (result!=SaveLoadResult.Exists)
            {
                returnKey=null;
                PanelFailed("Map save",new InvalidOperationException(result.ToString()));
                yield break;
            }
            Close();
            Load.Invoke(null,new object[]{(uint)level.Index,(uint)(players>0?players:Players),GameState.LoadKitchen,GameState.RunKitchen});
        }
    }
}
