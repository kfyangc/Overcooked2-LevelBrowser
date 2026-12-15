using System;
using System.Collections.Generic;
using BepInEx;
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

    [BepInPlugin("oc2.levelbrowser", "LevelBrowser", "0.1.0.19")]
    public sealed partial class Browser : BaseUnityPlugin
    {
        static Browser instance;
        readonly Harmony hooks = new Harmony("oc2.levelbrowser");
        FrontendRootMenu root;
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
        Level SelectedRow => rows.Count == 0 ? null : rows[index];
        bool InDiy => panel!=null && panel.Diy;
        Level Target => InDiy ? panel.TargetKitchen : SelectedRow;
        Level CampaignLevel => Target?.IsDiy==true ? null : Target;
        static int Players => Mathf.Clamp(ClientUserSystem.m_Users.Count, 1, 4);
        static bool Host => !(bool)AccessTools.Method(Status, "IsInSession").Invoke(null, null)
            || (bool)AccessTools.Method(Status, "IsHost").Invoke(null, null);

        void Awake()
        {
            instance = this;
            InitFavorites();
            hooks.PatchAll(typeof(Browser).Assembly);
        }

        void OnDestroy()
        {
            RevealPicker();
            Close();
            DestroyPanel();
            DiscardTemplate();
            hooks.UnpatchSelf();
            instance = null;
        }

        [HarmonyPatch(typeof(FrontendRootMenu), "Show")]
        static class MenuPatch
        {
            static void Prefix(FrontendRootMenu __instance)
            {
                var b=instance;
                if (!b||b.root==__instance||b.continuation!=null||b.returnKey==null||
                    !b.returnKey.StartsWith("diy:",StringComparison.Ordinal)) return;
                try { DiyLibrary.ConsumeReturn(b.returnKey); }
                catch(Exception error) { b.Logger.LogWarning("[DIY] Return integration: "+error); }
            }

            static void Postfix(FrontendRootMenu __instance, bool __result)
            {
                if (!__result || !instance) return;
                instance.mapAssets.FrontendLoaded();
                if (instance.root!=__instance)
                {
                    instance.diyCatalog=null;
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

        void InstallEntry()
        {
            Words.Refresh();
            string label=DiyLibrary.Installed?DiyLibrary.Local("厨房速选","Kitchens"):Words.Get(0);
            foreach (var options in root.GetComponentsInChildren<FrontendCampaignTabOptions>(true))
            {
                var parent = options.transform.Find("4Options") as RectTransform;
                if (!parent) continue;
                var existing = parent.Find("LevelBrowserEntry");
                if (existing)
                {
                    existing.GetComponentInChildren<T17Text>(true).SetNonLocalizedText(label);
                    return;
                }
                var source = parent.Find("Load Game");
                if (!source) continue;
                var button = source.GetComponent<T17Button>();
                if (!button) continue;
                var clone = Instantiate(button, parent, false);
                clone.name = "LevelBrowserEntry";
                clone.onClick = new Button.ButtonClickedEvent();
                clone.onClick.AddListener(() => Open());
                clone.GetComponentInChildren<T17Text>(true).SetNonLocalizedText(label);
                clone.transform.SetSiblingIndex(source.GetSiblingIndex() + 1);
                // Keep the top edge fixed while the vertical group lays out the extra row.
                float height = ((RectTransform)source).rect.height;
                parent.offsetMin -= Vector2.up * height;
                LayoutRebuilder.MarkLayoutForRebuild(parent);
                var nav = button.navigation;
                if (nav.mode == Navigation.Mode.Explicit)
                {
                    var next = nav.selectOnDown;
                    nav.selectOnDown = clone;
                    button.navigation = nav;
                    nav.selectOnUp = button;
                    nav.selectOnDown = next;
                    clone.navigation = nav;
                    if (next)
                    {
                        var below = next.navigation;
                        below.selectOnUp = clone;
                        next.navigation = below;
                    }
                }
                return;
            }
            Logger.LogInfo("Story button not found. Use F8 on the main menu.");
        }

        void Open(string restoreKey = null)
        {
            if (!FrontendReady || visible || !Host || selecting) return;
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
                    index = rows.IndexOf(packs[1].Levels[0]);
                }
                else
                {
                    index = Math.Max(0,rows.FindIndex(l => l.Key == restoreKey));
                    top = previousTop;
                }
                KeepVisible();
                Show();
            }
            catch (Exception error) { PanelFailed("Catalog",error); }
        }

        void Show()
        {
            opened = Time.frameCount;
            visible = true;
            ShowPanel();
        }

        void Close()
        {
            try { panel?.Deactivate(); }
            finally { PanelHidden(); }
        }

        void PanelHidden()
        {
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
                if (mapRoot) return;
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
                else if (!selecting && Input.GetKeyDown(KeyCode.F8) && !root.IsChildMenuOpen()) Open();
                return;
            }
            if (Time.frameCount == opened) return;
            try
            {
                if (panel!=null && (panel.PersonalInput() || panel.HandleDiyKeys())) return;
                if (CampaignLevel != null && !MaskUtils.HasFlag(CampaignLevel.Scene.m_supportedGameModes, mode)) CycleMode();
                if (Input.GetKeyDown(KeyCode.JoystickButton4)) SelectGroup((group+packs.Count-1)%packs.Count);
                else if (Input.GetKeyDown(KeyCode.JoystickButton5)) SelectGroup((group+1)%packs.Count);
                else if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.JoystickButton2)) Pin(SelectedRow);
                else if (Input.GetKeyDown(KeyCode.M) || Input.GetKeyDown(KeyCode.JoystickButton3)) CycleMode();
            }
            catch (Exception error) { PanelFailed("Shortcut",error); }
        }
    }
}
