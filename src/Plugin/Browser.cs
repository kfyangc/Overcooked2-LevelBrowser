using System;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using Team17.Online;
using UnityEngine;
using UnityEngine.UI;

namespace LevelBrowser
{
    [BepInPlugin("oc2.levelbrowser", "LevelBrowser", "0.1.0.5")]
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
            opened = Time.frameCount;
            heldDirection = 0;
            inputModule = root.CachedEventSystem ? root.CachedEventSystem.GetComponent<T17StandaloneInputModule>() : null;
            if (block == null && root.CachedEventSystem) block = root.CachedEventSystem.Disable(this);
            visible = true;
            ShowPanel();
        }

        void Close()
        {
            visible = false;
            panel?.Deactivate();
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
            ListNavigation.Position(packs.Count,7,false,cursor,ref groupTop,ref cursor);
        }

        void ScrollLevels(int start)
        {
            ListNavigation.Position(rows.Count,8,true,start,ref top,ref index);
        }

        void Move(int delta)
        {
            if (groups)
                ListNavigation.Position(packs.Count,7,false,cursor+delta,ref groupTop,ref cursor);
            else
                ListNavigation.Position(rows.Count,8,false,index+delta,ref top,ref index);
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

        T17StandaloneInputModule inputModule;
        int heldDirection;
        float nextMove;

        static bool Held(PlayerInputLookup.LogicalButtonID id)
        {
            var button = PlayerInputLookup.GetUIButton(id);
            return button != null && (button.JustPressed() || button.IsDown());
        }

        int Direction()
        {
            if (Input.GetKey(KeyCode.LeftArrow) || Held(PlayerInputLookup.LogicalButtonID.UILeft)) return -2;
            if (Input.GetKey(KeyCode.RightArrow) || Held(PlayerInputLookup.LogicalButtonID.UIRight)) return 2;
            if (Input.GetKey(KeyCode.DownArrow) || Held(PlayerInputLookup.LogicalButtonID.UIDown)) return 1;
            if (Input.GetKey(KeyCode.UpArrow) || Held(PlayerInputLookup.LogicalButtonID.UIUp)) return -1;
            float x = PlayerInputLookup.GetUIValue(PlayerInputLookup.LogicalValueID.MovementX)?.GetValue() ?? 0;
            float y = PlayerInputLookup.GetUIValue(PlayerInputLookup.LogicalValueID.MovementY)?.GetValue() ?? 0;
            if (inputModule && inputModule.InvertYAxis) y = -y;
            if (Mathf.Max(Mathf.Abs(x),Mathf.Abs(y)) < .55f) return 0;
            if (Mathf.Abs(x) > Mathf.Abs(y)) return x < 0 ? -2 : 2;
            return y > 0 ? -1 : 1;
        }

        void Navigate()
        {
            int direction = Direction();
            bool repeat = heldDirection == direction;
            heldDirection = direction;
            if (direction == 0 || (repeat && Time.unscaledTime < nextMove)) return;
            float delay = inputModule ? inputModule.repeatDelay : .4f;
            float rate = inputModule ? inputModule.inputActionsPerSecond : 8f;
            nextMove = Time.unscaledTime + (repeat ? 1f/Mathf.Max(1f,rate) : delay);
            if (direction == -2) { if (!groups) Back(); }
            else if (direction == 2) { groups = false; Move(0); }
            else Move(direction);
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
            try { HandleInput(); }
            catch (Exception error) { PanelFailed("Input", error); }
        }

        void HandleInput()
        {
            if (panel.Pointer()) return;
            if (Current != null && !MaskUtils.HasFlag(Current.Scene.m_supportedGameModes, mode)) CycleMode();
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1)) Back();
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.JoystickButton0))
            {
                panel.Submit();
            }
            else if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.JoystickButton2)) Pin(Current);
            else if (Input.GetKeyDown(KeyCode.M) || Input.GetKeyDown(KeyCode.JoystickButton3)) CycleMode();
            else Navigate();
        }
    }
}
