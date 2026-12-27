using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LevelBrowser
{
    internal sealed class SearchKeyBlock
    {
        static readonly KeyCode[] KeyboardKeys = BuildKeyboardKeys();
        readonly HashSet<KeyCode> held = new HashSet<KeyCode>();
        readonly HashSet<KeyCode> released = new HashSet<KeyCode>();
        readonly List<KeyCode> scratch = new List<KeyCode>();
        int syncedFrame = -1;
        bool active;

        static KeyCode[] BuildKeyboardKeys()
        {
            var seen = new HashSet<KeyCode>();
            var list = new List<KeyCode>();
            foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
            {
                if (IsKeyboard(key) && seen.Add(key)) list.Add(key);
            }
            return list.ToArray();
        }

        internal static bool IsKeyboard(KeyCode key) => key > KeyCode.None && key < KeyCode.Mouse0;

        internal static bool IsKeyboardName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return !name.StartsWith("mouse", StringComparison.OrdinalIgnoreCase) &&
                !name.StartsWith("joystick", StringComparison.OrdinalIgnoreCase);
        }

        internal void Reset()
        {
            active = false;
            syncedFrame = -1;
            held.Clear();
            released.Clear();
        }

        void Sync(bool typing, int frame, Func<KeyCode, bool> rawHeld, Func<KeyCode, bool> rawUp)
        {
            if (typing)
            {
                active = true;
                syncedFrame = frame;
                if (held.Count > 0) held.Clear();
                if (released.Count > 0) released.Clear();
                return;
            }
            if (active)
            {
                active = false;
                syncedFrame = frame;
                held.Clear();
                released.Clear();
                for (int i = 0; i < KeyboardKeys.Length; i++)
                {
                    var key = KeyboardKeys[i];
                    if (rawHeld(key)) held.Add(key);
                    else if (rawUp(key)) released.Add(key);
                }
                return;
            }
            if (frame == syncedFrame) return;
            syncedFrame = frame;
            if (released.Count > 0) released.Clear();
            if (held.Count == 0) return;
            scratch.Clear();
            foreach (var key in held)
            {
                if (!rawHeld(key)) scratch.Add(key);
            }
            for (int i = 0; i < scratch.Count; i++)
            {
                var key = scratch[i];
                held.Remove(key);
                released.Add(key);
            }
        }

        internal bool Suppress(KeyCode key, bool typing, int frame, Func<KeyCode, bool> rawHeld, Func<KeyCode, bool> rawUp)
        {
            if (!IsKeyboard(key)) return false;
            if (!typing && !active && held.Count == 0 && released.Count == 0) return false;
            Sync(typing, frame, rawHeld, rawUp);
            return active || held.Contains(key) || released.Contains(key);
        }

        internal bool Suppress(string name, bool typing, int frame, Func<KeyCode, bool> rawHeld, Func<KeyCode, bool> rawUp)
        {
            if (!IsKeyboardName(name)) return false;
            if (!typing && !active && held.Count == 0 && released.Count == 0) return false;
            Sync(typing, frame, rawHeld, rawUp);
            return active || held.Count > 0 || released.Count > 0;
        }
    }

    public sealed partial class Browser
    {
        static readonly SearchKeyBlock searchKeys = new SearchKeyBlock();
        static readonly Func<KeyCode, bool> RawKeyHeld = ReadRawKey;
        static readonly Func<KeyCode, bool> RawKeyUp = ReadRawKeyUp;
        [ThreadStatic] static bool readingRawKey;

        static bool ReadRawKey(KeyCode key)
        {
            readingRawKey = true;
            try { return Input.GetKey(key); }
            finally { readingRawKey = false; }
        }

        static bool ReadRawKeyUp(KeyCode key)
        {
            readingRawKey = true;
            try { return Input.GetKeyUp(key); }
            finally { readingRawKey = false; }
        }

        static bool SearchTyping()
        {
            var b = instance;
            return b && b.visible && b.panel != null && b.panel.BlockingKeyboard;
        }

        static bool AllowSearchKey(KeyCode key, ref bool result)
        {
            if (readingRawKey) return true;
            if (!searchKeys.Suppress(key, SearchTyping(), Time.frameCount, RawKeyHeld, RawKeyUp)) return true;
            result = false;
            return false;
        }

        static bool AllowSearchKeyName(string name, ref bool result)
        {
            if (readingRawKey) return true;
            if (!searchKeys.Suppress(name, SearchTyping(), Time.frameCount, RawKeyHeld, RawKeyUp)) return true;
            result = false;
            return false;
        }

        // UGUI InputField reads keyboard input via Event.PopEvent and IME
        // composition rather than Input.GetKey*. Suppressing keyboard key
        // queries while typing stops external mod hotkeys and InControl from
        // stealing focus or firing actions on typed characters.
        [HarmonyPatch]
        static class SuppressSearchKeyCodes
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(Input), nameof(Input.GetKeyDown), new[] { typeof(KeyCode) });
                yield return AccessTools.Method(typeof(Input), nameof(Input.GetKey), new[] { typeof(KeyCode) });
                yield return AccessTools.Method(typeof(Input), nameof(Input.GetKeyUp), new[] { typeof(KeyCode) });
            }

            [HarmonyPriority(Priority.First)]
            static bool Prefix(KeyCode __0, ref bool __result) => AllowSearchKey(__0, ref __result);
        }

        [HarmonyPatch]
        static class SuppressSearchKeyNames
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(Input), nameof(Input.GetKeyDown), new[] { typeof(string) });
                yield return AccessTools.Method(typeof(Input), nameof(Input.GetKey), new[] { typeof(string) });
                yield return AccessTools.Method(typeof(Input), nameof(Input.GetKeyUp), new[] { typeof(string) });
            }

            [HarmonyPriority(Priority.First)]
            static bool Prefix(string __0, ref bool __result) => AllowSearchKeyName(__0, ref __result);
        }

        [HarmonyPatch(typeof(T17StandaloneInputModule), "UpdateMouseKeyboardFocus")]
        static class PreserveSearchFocusPatch
        {
            static bool Prefix(T17StandaloneInputModule __instance)
            {
                var b = instance;
                return !b || !b.visible || b.panel == null || !b.panel.PreserveSearchFocus(__instance);
            }
        }

        sealed partial class NativePanel
        {
            GamepadUser inputUser;
            T17EventSystem inputEvents;
            GameObject lastFocus;
            ControlPadInput.PadNum inputPad;
            bool keyboard,interrupted,resetPad,padSave,padFavorite;
            int held;

            bool InputBlocked => ChangingChef||interrupted||!Owner.CachedEventSystem||
                Owner.CachedEventSystem.IsDisabled()||T17DialogBoxManager.HasAnyOpenDialogs();

            internal bool BlockingKeyboard
            {
                get
                {
                    if (!open||!Diy||!search||!search.gameObject.activeInHierarchy) return false;
                    var events=Owner?Owner.CachedEventSystem:null;
                    if (!events||events.IsDisabled()||T17DialogBoxManager.HasAnyOpenDialogs()) return false;
                    return search.isFocused||events.currentSelectedGameObject==search.gameObject||searchEnded==Time.frameCount;
                }
            }

            internal bool PreserveSearchFocus(T17StandaloneInputModule module)
            {
                if (!open||!Diy||!search||!search.gameObject.activeInHierarchy) return false;
                var events=Owner?Owner.CachedEventSystem:null;
                if (!events||events.IsDisabled()||T17DialogBoxManager.HasAnyOpenDialogs()) return false;
                if (!module||module.gameObject!=events.gameObject) return false;
                return search.isFocused||events.currentSelectedGameObject==search.gameObject;
            }

            // Use reference identity: a replacement profile can retain the same Steam UID.
            void SyncInput()
            {
                var events=Owner.CachedEventSystem;
                var user=Owner.CurrentGamepadUser;
                var pad=PlayerInputLookup.GetPadForPlayer(PlayerInputLookup.Player.One);
                bool dialog=T17DialogBoxManager.HasAnyOpenDialogs();
                if (!events||user==null||pad==ControlPadInput.PadNum.Count||dialog||events.IsDisabled())
                {
                    if (dialog||legend&&(legend.m_LocalizationTag!=legendTag||legend.text!=renderedLegend))
                        RestoreLegendSize();
                    interrupted=true;
                    return;
                }
                bool keys=PCPadInputProvider.IsKeyboard(pad);
                bool first=inputUser==null;
                bool changed=!ReferenceEquals(user,inputUser)||events!=inputEvents||pad!=inputPad||keys!=keyboard;
                bool lostLegend=legend.m_LocalizationTag=="Text.Menu.LegendAccept"&&legendTag!=legend.m_LocalizationTag;
                if (!changed&&!interrupted&&!lostLegend) return;
                inputUser=user;
                inputPad=pad;
                inputEvents=events;
                keyboard=keys;
                ApplyDeviceIcons();
                resetPad=true;
                bool resume=interrupted||!first||lostLegend;
                interrupted=false;
                if (!resume) return;

                // Controller switching runs UpdateAndConstrainSelectableNavigation on
                // every active menu, replacing explicit neighbors with spatial guesses.
                foreach (var button in Menu.GetComponentsInChildren<T17Button>(true))
                    button.SetEventSystem(events);
                kitchens.m_VerticalScrollBar.SetEventSystem(events);
                // A host may have changed groups while this client was in a
                // dialog. Let the pending rebuild wire the new cards in that case.
                bool rebuilding=Diy?dirtyGrid:bound!=browser.rows;
                if (!rebuilding) LinkColumns();
                LinkOptions(new[]{leave,exitCancel},true);
                LinkOptions(slotOptions,false);
                LinkOptions(clearOptions,true);
                if (PromptOpen&&activePrompt==rangePrompt) RefreshRange();
                if (PromptOpen&&activePrompt==hiddenPrompt) RefreshHiddenLevels();
                if (PromptOpen&&activePrompt==settingsPrompt) LinkSettings();
                if (PromptOpen) events.SetSelectedGameObject(promptFocus.gameObject);
                else if (!rebuilding)
                {
                    if (!browser.watching&&lastFocus&&lastFocus.activeInHierarchy&&!levels.Exists(b=>b.gameObject==lastFocus))
                        events.SetSelectedGameObject(lastFocus);
                    else FocusCard();
                }

                // A native dialog leaves LegendAccept behind. Convert again even
                // for an unchanged tag so T17 regenerates the keyboard variant.
                legend.SetLocalisedTextCatchAll(legendTag);
                legend.Convert();
                renderedLegend=null;
                browser.Logger.LogInfo("[Input] Resumed device="+(keyboard?"keyboard":"pad")+" slot="+pad);
            }

            static int Pressed(int previous,int current,bool suppress) =>
                suppress?0:current&~previous;

            internal bool SamplePad()
            {
                if (ChangingChef||chefCurtain) return false;
                SyncInput();
                if (interrupted) return false;
                int down=0;
                if (!keyboard)
                {
                    var provider=Singleton<PCPadInputProvider>.Get();
                    if (provider.IsDown(inputPad,ControlPadInput.Button.X)) down|=1;
                    if (provider.IsDown(inputPad,ControlPadInput.Button.Y)) down|=2;
                }
                int pressed=Pressed(held,down,resetPad||browser.Frozen);
                held=down;
                padFavorite=(pressed&1)!=0;
                padSave=(pressed&2)!=0;
                bool ready=!resetPad;
                resetPad=false;
                return ready;
            }
        }
    }
}
