using System;

namespace LevelBrowser
{
    // Keep only stable data while crossing scenes. Catalog objects belong to
    // the old scene and must be resolved again before launching.
    internal sealed class LaunchRequest
    {
        internal readonly string Key;
        internal readonly string Token=Guid.NewGuid().ToString("N");
        internal readonly string RoomKey;
        internal string Message => Token+"|"+RoomKey;
        string confirmedReport;

        readonly string diyScene;
        readonly GameModes.Kind selectedMode;

        internal LaunchRequest(string key, string scene, GameModes.Kind mode, string roomKey)
        {
            Key=key;
            RoomKey=roomKey??key;
            diyScene=scene;
            selectedMode=mode;
        }

        internal GameModes.Kind ModeFor(string scene) =>
            !string.IsNullOrEmpty(diyScene) && diyScene==scene ? selectedMode : GameModes.Kind.Campaign;

        internal static bool Matches(string message,string key) =>
            message!=null && key!=null && message.Length==33+key.Length &&
            message.EndsWith("|"+key,StringComparison.Ordinal);

        internal static bool MatchesLevel(string message,Level level) =>
            level!=null&&(Matches(message,level.Key)||Matches(message,level.Kitchen?.VersionKey));

        // The native save RPC can beat the lobby's picker update. Accept only
        // the exact round already acknowledged by this guest.
        internal static string ConfirmedKey(string submitted,string request,string picker)
        {
            string active=string.IsNullOrEmpty(request)?picker:request;
            if (submitted==null||submitted!=active||submitted.Length<=33||submitted[32]!='|') return null;
            return submitted.Substring(33);
        }

        internal bool AcceptReport(string warning,bool confirmed)
        {
            if (confirmed) confirmedReport=warning;
            return warning==null||warning==confirmedReport;
        }

        internal static bool CanReuseSession(bool diy,bool reload,int storage,int slot,int loadedStorage,int loadedSlot)
            => !diy && !reload && storage==loadedStorage && slot==loadedSlot;
    }

    // Stock DIYLevel dispatches inside ServerLoadCampaign. FastInit resumes it
    // later, after the picker has already reported a successful launch.
    internal sealed class DiyDispatch
    {
        LaunchRequest pending;

        internal void Begin(LaunchRequest launch) => pending=launch;
        internal void Clear() => pending=null;
        internal void PickerClosed(bool started)
        {
            if (!started) Clear();
        }

        internal GameModes.Kind Take(string scene)
        {
            var launch=pending;
            pending=null;
            return launch?.ModeFor(scene) ?? GameModes.Kind.Campaign;
        }
    }

    public sealed partial class Browser
    {
        LaunchRequest continuation;
        string returnKey;
        bool returning, returnToLibrary;

        void ReadCatalog()
        {
            Words.Refresh();
            if (!mapRoot)
            {
                packs=Pack.Read(T17FrontendFlow.Instance);
                if (packs.Count==0) throw new InvalidOperationException("No campaign directories found");
                packs.Insert(0,new Pack { Id=Pack.FavoritesPackId, Name=Words.Get(Word.Favorites) });
            }
            else if (packs!=null && packs.Count>0 && packs[0].Id==Pack.FavoritesPackId)
                packs[0].Name=Words.Get(Word.Favorites);
            progress.Clear();
        }

        bool CanLaunch(Level level,LaunchRequest launch,bool confirming)
        {
            if (level.IsDiy) return panel.CheckCollection(level,launch,confirming);
            return CanLaunchOfficial(level);
        }

        bool CanLaunchOfficial(Level level)
        {
            if (Card(level).Locked) return false;
            var save=GetSlots(level.Pack).Saves[PreviewSlot(level.Pack)];
            var scene=level.SceneAt(save);
            var activeMode=EffectiveMode(level);
            var variant=scene.GetSceneVarient(Players);
            return variant!=null && !string.IsNullOrEmpty(variant.SceneName) &&
                MaskUtils.HasFlag(scene.m_supportedGameModes,activeMode);
        }

        void LaunchPrepared(LaunchRequest launch)
        {
            var level=Target;
            if (!visible||!Host||level==null||level.Key!=launch.Key||!Approved(level)||
                !CanLaunch(level,launch,false)) return;
            if (!mapRoot)
            {
                ChooseSave(level,launch);
                return;
            }
            var session=GameUtils.GetGameSession();
            if (session && LaunchRequest.CanReuseSession(level.IsDiy,reloadGuests,level.StorageId,
                LocalSlot(level.StorageId),session.DLC,session.SaveSlot))
            {
                SelectFromMap(level);
                return;
            }
            // Only StartScreen can create the next session and open its picker.
            RememberTarget(level);
            continuation=launch;
            returning=true;
            Close();
            GameUtils.QuitLevel();
        }

        void RememberTarget(Level level)
        {
            returnKey=level.Key;
            returnToLibrary=InDiy;
        }

        void Restore()
        {
            var key=returnKey;
            var launch=continuation;
            returning=false;
            continuation=null;
            returnKey=null;
            Open(key);
            if (!visible) return;
            try
            {
                // A DIY favorite can already be selected in the mixed grid.
                // Only navigate into its collection for a library-origin launch.
                if ((returnToLibrary && !panel.GoToKitchen(key)) || Target?.Key!=key)
                {
                    Logger.LogWarning("[Return] Target unavailable after catalog refresh: "+key);
                    panelError=Words.Get(Word.ErrorPreviousUnavailable);
                    errorUntil=UnityEngine.Time.unscaledTime+8;
                    return;
                }
                Logger.LogInfo("[Return] Restored "+key+" frame="+UnityEngine.Time.frameCount+
                    " library="+InDiy+" continueLaunch="+(launch!=null));
                if (launch!=null) LaunchPrepared(launch);
            }
            catch (Exception error) { PanelFailed("Restore",error); }
        }
    }
}
