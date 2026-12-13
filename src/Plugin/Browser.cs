using System;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using Team17.Online;
using UnityEngine;
using UnityEngine.UI;

namespace LevelBrowser
{
    [BepInPlugin("oc2.levelbrowser", "LevelBrowser", "0.1.0.3")]
    public sealed partial class Browser : BaseUnityPlugin
    {
        static Browser instance;
        readonly Harmony hooks = new Harmony("oc2.levelbrowser");
        FrontendRootMenu root;
        Suppressor block;
        bool visible, groups;
        List<Pack> packs;
        List<Level> rows = new List<Level>();
        int group, cursor, index, top, opened, groupTop;
        Level Current => rows.Count == 0 ? null : rows[index];
        static int Players => Mathf.Clamp(ClientUserSystem.m_Users.Count, 1, 4);
        static readonly Type Status = typeof(GameSession).Assembly.GetType("ConnectionStatus");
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
            Close();
            DestroyPanel();
            hooks.UnpatchSelf();
            instance = null;
        }

        [HarmonyPatch(typeof(FrontendRootMenu), "Show")]
        static class MenuPatch
        {
            static void Postfix(FrontendRootMenu __instance, bool __result)
            {
                if (!__result || !instance) return;
                instance.root = __instance;
                if (!instance.returning) instance.returnKey = null;
                try { instance.InstallEntry(); }
                catch (Exception error) { instance.Logger.LogWarning(error); }
            }
        }

        void InstallEntry()
        {
            Words.Refresh();
            foreach (var options in root.GetComponentsInChildren<FrontendCampaignTabOptions>(true))
            {
                var parent = options.transform.Find("4Options") as RectTransform;
                if (!parent) continue;
                var existing = parent.Find("LevelBrowserEntry");
                if (existing)
                {
                    existing.GetComponentInChildren<T17Text>(true).SetNonLocalizedText(Words.Get(0));
                    return;
                }
                var source = parent.Find("Load Game");
                if (!source) continue;
                var button = source.GetComponent<T17Button>();
                if (!button) continue;
                var clone = Instantiate(button, parent, false);
                clone.name = "LevelBrowserEntry";
                clone.onClick = new Button.ButtonClickedEvent();
                clone.onClick.AddListener(Open);
                clone.GetComponentInChildren<T17Text>(true).SetNonLocalizedText(Words.Get(0));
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

        void Open()
        {
            if (!root || visible || !Host || selecting) return;
            Words.Refresh();
            packs = Pack.Read(T17FrontendFlow.Instance);
            if (packs.Count == 0) { Logger.LogWarning("No campaign directories found"); return; }
            mode = GameModes.Kind.Campaign;
            progress.Clear();
            packs.Insert(0, new Pack { Id = -2, Name = Words.Get(1) });
            SelectGroup(1);
            index = rows.IndexOf(packs[1].Levels[0]);
            Move(0);
            Show();
        }

        void Show()
        {
            text = null;
            opened = Time.frameCount;
            if (block == null && root.CachedEventSystem) block = root.CachedEventSystem.Disable(this);
            visible = true;
            ShowPanel();
        }

        void Close()
        {
            visible = false;
            if (panel != null && panel.Container) panel.Container.gameObject.SetActive(false);
            if (block != null && root && root.CachedEventSystem) root.CachedEventSystem.ReleaseSuppressor(block);
            else block?.Release();
            block = null;
        }

        void SelectGroup(int n)
        {
            cursor = group = n;
            rows = VisibleLevels(n);
            groups = false;
            top = index = 0;
            groupTop = Mathf.Clamp(groupTop, cursor - 6, cursor);
        }

        void Move(int delta)
        {
            if (groups)
            {
                cursor = Mathf.Clamp(cursor + delta, 0, packs.Count - 1);
                groupTop = Mathf.Clamp(groupTop, cursor - 6, cursor);
            }
            else if (rows.Count > 0)
            {
                index = Mathf.Clamp(index + delta, 0, rows.Count - 1);
                top = Mathf.Clamp(top, index - 7, index);
            }
        }

        void Back()
        {
            if (groups) Close();
            else { groups = true; cursor = group; Move(0); }
        }

        void Accept()
        {
            if (groups) SelectGroup(cursor);
            else ChooseSave();
        }

        static bool Press(PlayerInputLookup.LogicalButtonID id)
        {
            var button = PlayerInputLookup.GetUIButton(id);
            return button != null && button.JustPressed();
        }

        void Update()
        {
            Poll();
            if (watching) return;
            if (!root || !root.isActiveAndEnabled)
            {
                if (visible) Close();
                if (!root) { pending = null; selecting = null; resume = false; }
                return;
            }
            if (!visible)
            {
                if (returning) Restore();
                else if (resume) { resume = false; Show(); }
                else if (!selecting && Input.GetKeyDown(KeyCode.F8) && !root.IsChildMenuOpen()) Open();
                return;
            }
            if (Time.frameCount == opened) return;
            if (panel != null)
            {
                try { if (panel.Pointer()) return; }
                catch (Exception error) { PanelFailed(error); }
            }
            if (Current != null && !MaskUtils.HasFlag(Current.Scene.m_supportedGameModes, mode)) CycleMode();
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1)) Back();
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.JoystickButton0))
            {
                if (panel != null) panel.Submit();
                else Accept();
            }
            else if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.JoystickButton2)) Pin(Current);
            else if (Input.GetKeyDown(KeyCode.M) || Input.GetKeyDown(KeyCode.JoystickButton3)) CycleMode();
            else if (Input.GetKeyDown(KeyCode.LeftArrow) || Press(PlayerInputLookup.LogicalButtonID.UILeft)) { groups = true; cursor = group; Move(0); }
            else if (Input.GetKeyDown(KeyCode.RightArrow) || Press(PlayerInputLookup.LogicalButtonID.UIRight)) groups = false;
            else if (Input.GetKeyDown(KeyCode.DownArrow) || Press(PlayerInputLookup.LogicalButtonID.UIDown)) Move(1);
            else if (Input.GetKeyDown(KeyCode.UpArrow) || Press(PlayerInputLookup.LogicalButtonID.UIUp)) Move(-1);
        }
    }
}
