using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Team17.Online;
using UnityEngine;
using UnityEngine.UI;

namespace LevelBrowser
{
    internal static class FrontendLoad
    {
        // Root.Show and LoadingScreenFlow.Finish can run in either order.
        // Give components enabled by Show a Start pass before cloning them.
        internal static bool Ready(int shown, int frame, bool loading, bool inputReady) =>
            frame != shown && !loading && inputReady;
    }

    // BepInEx parses this attribute with System.Version.
    [BepInPlugin("oc2.levelbrowser", "LevelBrowser", "1.1.2")]
    [BepInIncompatibility("com.ch3ngyz.plugin.diylevel.sorting")]
    public sealed partial class Browser : BaseUnityPlugin
    {
        internal const string DisplayVersion = "1.1.2";
        static Browser instance;
        internal enum EntryFocus { Official, Favorites, DIY, FirstCard }
        ConfigSettings configSettings;
        ConfigEntry<EntryFocus> initialFocus;
        ConfigEntry<bool> earlyFourStars;
        ConfigEntry<bool> skipExitConfirmation;
        ConfigEntry<bool> randomAutoStart;
        ConfigEntry<bool> storyEntryAtTop;
        readonly LevelVisibility visibility=new LevelVisibility();

        // Only a fresh menu entry chooses a tab. Restores and guest views own their selection.
        internal static int InitialSource(EntryFocus focus,bool hasDiy,bool restoring)
        {
            if (restoring||focus==EntryFocus.FirstCard) return -1;
            if (focus==EntryFocus.Favorites) return 0;
            if (focus==EntryFocus.DIY&&hasDiy) return 2;
            return 1;
        }

        readonly Harmony hooks = new Harmony("oc2.levelbrowser");
        FrontendRootMenu root;
        StoryEntry storyEntry;
        int rootShown;
        float reportWaitAt;
        bool FrontendReady => root && root.isActiveAndEnabled && T17FrontendFlow.Instance &&
            T17FrontendFlow.Instance.m_Rootmenu == root &&
            FrontendLoad.Ready(rootShown, Time.frameCount, LoadingScreenFlow.IsLoading,
                root.CurrentGamepadUser != null && root.CachedEventSystem);

        FrontendOptionsMenu FrontendOptions()
        {
            // Same registry used by T17FrontendFlow.ShowClientSaveDialog.
            var source = root.SearchAllForMenuOfType<FrontendOptionsMenu>();
            if (!source) throw new InvalidOperationException("FrontendRootMenu has no registered FrontendOptionsMenu");
            CacheTemplate(source);
            return source;
        }
        bool visible;
        List<Pack> packs;
        List<Level> rows = new List<Level>();
        int group, index, top, opened;
        Level SelectedRow => rows.Count==0||MissingHostFavorite?null:rows[index];
        bool InDiy => panel!=null && panel.Diy;
        Level Target => InDiy ? panel.TargetKitchen : SelectedRow;
        Level CampaignLevel => Target?.IsDiy==true ? null : Target;
        static int Players => Mathf.Clamp(ClientUserSystem.m_Users.Count, 1, 4);
        static bool Host => !(bool)AccessTools.Method(Status, "IsInSession").Invoke(null, null)
            || (bool)AccessTools.Method(Status, "IsHost").Invoke(null, null);

        void Awake()
        {
            instance = this;
            configSettings = new ConfigSettings(msg => Logger.LogWarning(msg));
            initialFocus = configSettings.Bind(Config, ConfigSettings.BrowserSection, "InitialFocus", EntryFocus.Official,
                ConfigSettings.EntryText.GroupBrowser, ConfigSettings.EntryText.InitialFocusName, ConfigSettings.EntryText.InitialFocusDesc, 40,
                ConfigSettings.FormatEntryFocus, ConfigSettings.ParseEntryFocus);
            storyEntryAtTop = configSettings.Bind(Config, ConfigSettings.BrowserSection, "StoryEntryAtTop", false,
                ConfigSettings.EntryText.GroupBrowser, ConfigSettings.EntryText.StoryEntryAtTopName, ConfigSettings.EntryText.StoryEntryAtTopDesc, 30);
            skipExitConfirmation = configSettings.Bind(Config, ConfigSettings.BrowserSection, "SkipExitConfirmation", false,
                ConfigSettings.EntryText.GroupBrowser, ConfigSettings.EntryText.SkipExitConfirmationName, ConfigSettings.EntryText.SkipExitConfirmationDesc, 20);
            randomAutoStart = configSettings.Bind(Config, ConfigSettings.BrowserSection, "RandomAutoStart", true,
                ConfigSettings.EntryText.GroupBrowser, ConfigSettings.EntryText.RandomAutoStartName, ConfigSettings.EntryText.RandomAutoStartDesc, 15);
            earlyFourStars = configSettings.Bind(Config, ConfigSettings.BrowserSection, "EarlyFourStars", false,
                ConfigSettings.EntryText.GroupBrowser, ConfigSettings.EntryText.EarlyFourStarsName, ConfigSettings.EntryText.EarlyFourStarsDesc, 10);
            storyEntryAtTop.SettingChanged += OnStoryEntrySettingChanged;
            configSettings.TryConnectModSettings();
            InitFavorites();
            randomPool.BindRange(Config);
            visibility.Bind(Config);
            pendingDiyPreferences=HasDiyFavorites||collectionPins.Count!=0||randomPool.Selected!=null||visibility.Hidden.Count!=0;
            hooks.PatchAll(typeof(Browser).Assembly);
            DiyModes.Install(hooks, diyDispatch, msg => Logger.LogInfo(msg), (context, error) => Logger.LogWarning("[" + context + "] " + error));
            Logger.LogInfo("[DiyModes] Installed available=" + DiyModes.Available + " sync=" + DiyModeSync.Available);
        }

        void Start()
        {
            configSettings?.TryConnectModSettings();
            Words.Refresh();
            configSettings?.SyncLanguage();
        }

        void OnDestroy()
        {
            if (storyEntryAtTop != null) storyEntryAtTop.SettingChanged -= OnStoryEntrySettingChanged;
            configSettings?.Dispose();
            configSettings = null;
            searchKeys.Reset();
            if (checkingSet) EndPicker();
            DiyLibrary.Covers.Clear();
            DiyModes.Shutdown();
            if (storyEntry) storyEntry.Remove();
            storyEntry = null;
            ClearWaitMask();
            RevealPicker();
            Close();
            DestroyPanel();
            DiscardTemplate();
            hooks.UnpatchSelf();
            instance = null;
        }

        [HarmonyPatch(typeof(FrontendMenuBehaviour), "Show")]
        static class StoryMenuPatch
        {
            static void Prefix(FrontendMenuBehaviour __instance, GamepadUser __0)
            {
                var b = instance;
                if (!b || !(__instance is FrontendCampaignTabOptions)) return;
                try { b.RefreshEntry((FrontendCampaignTabOptions)__instance, __0); }
                catch (Exception error) { b.Logger.LogWarning(error); }
            }
        }

        [HarmonyPatch(typeof(FrontendRootMenu), "Show")]
        static class MenuPatch
        {
            static void Postfix(FrontendRootMenu __instance, bool __result)
            {
                if (!__result || !instance) return;
                instance.mapAssets.FrontendLoaded();
                if (instance.root!=__instance)
                {
                    instance.diyCatalog=null;
                    // Start metadata IO while the frontend is opening.
                    try { DiyLibrary.IsCatalogLoading(); }
                    catch (Exception error) { instance.Logger.LogWarning("[DIY] Cannot preload catalog: "+error); }
                    instance.returning=instance.returnKey!=null;
                    instance.mapSaveNotice=false;
                }
                instance.root = __instance;
                instance.rootShown = Time.frameCount;
                if (instance.returning)
                {
                    instance.reportWaitAt=Time.unscaledTime+5;
                    instance.Logger.LogInfo("[Return] Frontend shown, frame="+instance.rootShown+
                        " loading="+LoadingScreenFlow.IsLoading+" target="+instance.returnKey);
                }
                instance.guestPickerOpen=instance.guestAuto=false;
                instance.guestSelection=false;
                instance.mapReady=false;
                instance.mapPending=false;
                instance.mapLaunching=false;
                instance.mapRoot=null;
                try { instance.InstallEntry(); }
                catch (Exception error) { instance.Logger.LogWarning(error); }
            }
        }

        static string EntryText() => DiyLibrary.Installed ? Words.Get(Word.Kitchens) : Words.Get(Word.OfficialLevels);

        void InstallEntry()
        {
            if (!root) return;
            foreach (var options in root.GetComponentsInChildren<FrontendCampaignTabOptions>(true))
            {
                if (RefreshEntry(options, root.CurrentGamepadUser)) return;
            }
            Logger.LogWarning("[Entry] Could not install the browser entry. Story menu 4Options/DLC button not found.");
        }

        bool RefreshEntry(FrontendCampaignTabOptions options, GamepadUser user)
        {
            if (!options) return false;
            Words.Refresh();
            configSettings?.SyncLanguage();
            bool canOpen = Host;
            if (!storyEntry || storyEntry.transform != options.transform)
            {
                storyEntry = options.GetComponent<StoryEntry>();
                if (!storyEntry)
                {
                    if (!canOpen) return true;
                    var parent = options.transform.Find("4Options") as RectTransform;
                    var source = parent ? (parent.Find("DLC") ?? parent.Find("Load Game")) : null;
                    var button = source ? source.GetComponent<T17Button>() : null;
                    if (!button) return false;
                    storyEntry = options.gameObject.AddComponent<StoryEntry>();
                    storyEntry.Initialize(parent, button, "LevelBrowserEntry", () => Open());
                }
            }
            storyEntry.Refresh(canOpen, EntryText(), user, storyEntryAtTop.Value);
            return true;
        }

        void OnStoryEntrySettingChanged(object sender, EventArgs args)
        {
            if (!storyEntry || !root) return;
            try { storyEntry.Refresh(Host, EntryText(), root.CurrentGamepadUser, storyEntryAtTop.Value); }
            catch (Exception error) { Logger.LogWarning(error); }
        }

        void Open(string restoreKey = null)
        {
            if (!FrontendReady || visible || !Host || selecting || checkingSet) return;
#if GUEST_PREVIEW
            if (previewGuest) LeaveView();
#endif
            diyDispatch.Clear();
            try
            {
                ReadCatalog();
                diyCatalog=null;
                if (restoreKey==null) favoriteFilter=0;
                int previousTop = top;
                int selected=1;
                if (restoreKey!=null)
                {
                    selected=group==0?0:packs.FindIndex(p=>p.Levels.Exists(l=>l.Key==restoreKey));
                    if (selected<0) selected=1;
                }
                SelectGroup(selected);
                if (restoreKey == null)
                {
                    mode = GameModes.Kind.Campaign;
                    index = 0;
                }
                else
                {
                    index = Math.Max(0,rows.FindIndex(l => l.Key == restoreKey));
                    top = previousTop;
                }
                KeepVisible();
                Show(InitialSource(initialFocus.Value,DiyLibrary.Installed,restoreKey!=null));
            }
            catch (Exception error) { PanelFailed("Catalog",error); }
        }

        void Show(int initialSource=-1)
        {
            ResetScores();
            opened = Time.frameCount;
            visible = true;
            ShowPanel(initialSource);
        }

        void Close()
        {
            try { panel?.Deactivate(); }
            finally { PanelHidden(); }
        }

        void PanelHidden()
        {
            searchKeys.Reset();
            visible = false;
            if (Frozen) CancelPreparation();
        }

        void SelectGroup(int n)
        {
            group = n;
            rows = VisibleLevels(n);
            top = index = 0;
        }

        void KeepVisible()
        {
            int row = index/Columns;
            top = Mathf.Clamp(top,Math.Max(0,row-VisibleRows+1),Math.Min(row,LastTop));
        }

        void Update()
        {
            Poll();
#if GUEST_PREVIEW
            try { UpdateGuestPreview(); }
            catch (Exception error) { PanelFailed("Guest preview",error); }
#endif
            if (mapRoot) PreviewMap();
            else mapFocus.Tick(null,0);
            if (!Owner || !Owner.isActiveAndEnabled)
            {
                if (visible) Close();
                if (!root && pending!=null) EndPicker();
                return;
            }
            if (mapLaunching) return;
            if (!visible)
            {
                if (Words.Refresh())
                {
                    configSettings?.SyncLanguage();
                    if (storyEntry) storyEntry.SetLabel(EntryText());
                }
                if (mapRoot) return;
                CheckSavedDiyPreferences();
                if (returning)
                {
                    if (FrontendReady && !selecting && Host && !T17DialogBoxManager.HasAnyOpenDialogs()) Restore();
                    else if (Time.unscaledTime>=reportWaitAt)
                    {
                        reportWaitAt=float.PositiveInfinity;
                        Logger.LogWarning("[Return] Still waiting for frontend: loading="+LoadingScreenFlow.IsLoading+
                            " activeRoot="+(T17FrontendFlow.Instance && T17FrontendFlow.Instance.m_Rootmenu==root)+
                            " user="+(root.CurrentGamepadUser!=null)+" input="+(root.CachedEventSystem!=null)+
                            " picker="+(selecting!=null)+" host="+Host+" dialogs="+T17DialogBoxManager.HasAnyOpenDialogs());
                    }
                }
                return;
            }
            if (Time.frameCount == opened) return;
            try
            {
                if (panel==null || !panel.SamplePad() || Frozen) return;
                panel.HandleShortcuts();
            }
            catch (Exception error) { PanelFailed("Shortcut",error); }
        }
    }
}
