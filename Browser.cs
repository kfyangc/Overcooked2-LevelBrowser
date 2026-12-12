using System;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using Team17.Online;
using UnityEngine;
using UnityEngine.UI;

namespace LevelBrowser
{
    [BepInPlugin("oc2.levelbrowser", "LevelBrowser", "0.1.0.1")]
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
            foreach (var button in root.GetComponentsInChildren<T17Button>(true))
            {
                var label = button.GetComponentInChildren<T17Text>(true);
                if (!label) continue;
                if (label.m_LocalizationTag != "Text.Menu.Story") continue;
                if (button.GetComponentInParent<FrontendCampaignTabOptions>()) continue;
                var parent = button.transform.parent;
                if (parent.Find("LevelBrowserEntry")) return;
                var clone = Instantiate(button, parent, false);
                clone.name = "LevelBrowserEntry";
                clone.onClick = new Button.ButtonClickedEvent();
                clone.onClick.AddListener(Open);
                clone.GetComponentInChildren<T17Text>(true).SetNonLocalizedText(Words.Get(0));
                clone.transform.SetSiblingIndex(button.transform.GetSiblingIndex() + 1);
                if (!parent.GetComponent<LayoutGroup>())
                {
                    var rect = (RectTransform)clone.transform;
                    var origin = rect.anchoredPosition;
                    float dy = rect.rect.height * 1.1f;
                    foreach (var sibling in parent.GetComponentsInChildren<T17Button>(true))
                    {
                        if (sibling.transform.parent != parent || sibling == button) continue;
                        var other = (RectTransform)sibling.transform;
                        if (other.anchoredPosition.y <= origin.y &&
                            Mathf.Abs(other.anchoredPosition.x - origin.x) < 5)
                            other.anchoredPosition -= Vector2.up * dy;
                    }
                }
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
            if (!root || visible || !Host) return;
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
            if (root.CachedEventSystem) block = root.CachedEventSystem.Disable(this);
            visible = true;
        }

        void Close()
        {
            visible = false;
            block?.Release();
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
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1)) Back();
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.JoystickButton0)) Accept();
            else if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.JoystickButton2)) Pin(Current);
            else if (Input.GetKeyDown(KeyCode.M) || Input.GetKeyDown(KeyCode.JoystickButton3)) CycleMode();
            else if (Input.GetKeyDown(KeyCode.LeftArrow) || Press(PlayerInputLookup.LogicalButtonID.UILeft)) { groups = true; cursor = group; Move(0); }
            else if (Input.GetKeyDown(KeyCode.RightArrow) || Press(PlayerInputLookup.LogicalButtonID.UIRight)) groups = false;
            else if (Input.GetKeyDown(KeyCode.DownArrow) || Press(PlayerInputLookup.LogicalButtonID.UIDown)) Move(1);
            else if (Input.GetKeyDown(KeyCode.UpArrow) || Press(PlayerInputLookup.LogicalButtonID.UIUp)) Move(-1);
        }
    }
}
