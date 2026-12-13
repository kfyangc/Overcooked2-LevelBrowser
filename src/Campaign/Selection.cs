using HarmonyLib;
using UnityEngine;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        SelectSaveDialog selecting;
        Level pending;
        bool resume;
        float deniedUntil;

        void ChooseSave()
        {
            var level = Current;
            if (level == null || !Host || Card(level).Locked) return;
            if (!MaskUtils.HasFlag(level.Scene.m_supportedGameModes, mode)) CycleMode();
            if (!MaskUtils.HasFlag(level.Scene.m_supportedGameModes, mode)) return;
            var variant = level.Scene.GetSceneVarient(Players);
            if (variant == null || string.IsNullOrEmpty(variant.SceneName)) return;
            if (mapRoot) { SelectFromMap(level); return; }
            var dialog = root.SearchAllForMenuOfType<SelectSaveDialog>();
            if (dialog && dialog.name == "ClientSavePicker")
                dialog = System.Array.Find(root.GetComponentsInChildren<SelectSaveDialog>(true), d => d.name == "Load_Save");
            if (!dialog) throw new System.InvalidOperationException("Load_Save dialog not found");
            Close();
            dialog.Mode = SaveDialogMode.LoadGame;
            dialog.DLC = level.Pack.Id;
            SetPicker(level.Key);
            pending = level;
            selecting = dialog;
            if (!dialog.Show(root.CurrentGamepadUser, root, root.gameObject, false))
            {
                SetPicker("");
                selecting=null;
                pending=null;
                Show();
            }
        }

        [HarmonyPatch(typeof(T17FrontendFlow),"ShowClientSaveDialog")]
        static class GuestPicker
        {
            static void Prefix()
            {
                var b=instance;
                if (!b || Host) return;
                b.guestSelection=b.BrowserPickerActive();
                b.guestPickerOpen=true;
                if (b.watching) b.LeaveView();
            }
        }

        [HarmonyPatch(typeof(SelectSaveDialog),"ShowSlotElements")]
        static class ReuseSlot
        {
            static void Postfix(SelectSaveDialog __instance, ref System.Collections.IEnumerator __result)
            {
                var b=instance;
                if (!b || !b.IsBrowserPicker(__instance)) return;
                __result=b.AfterSlotsLoaded(__instance,__result);
            }
        }

        bool IsBrowserPicker(SelectSaveDialog dialog)
        {
            return dialog.Mode==SaveDialogMode.LoadGame && (Host
                ? selecting==dialog && pending!=null
                : guestSelection && dialog.name=="ClientSavePicker");
        }

        System.Collections.IEnumerator AfterSlotsLoaded(SelectSaveDialog picker,System.Collections.IEnumerator original)
        {
            while (original.MoveNext()) yield return original.Current;
            if (!picker || !IsBrowserPicker(picker)) yield break;
            int remembered;
            bool reuse=confirmedSlots.TryGetValue(picker.DLC,out remembered);
            int slot=Host ? PreviewSlot(pending.Pack) : remembered;
            if (!Host && !reuse) yield break;
            foreach (var element in picker.GetComponentsInChildren<SaveSlotElement>(false))
            {
                if (element.Slot!=slot || element.DLC!=picker.DLC) continue;
                if (picker.CachedEventSystem) picker.CachedEventSystem.SetSelectedGameObject(element.gameObject);
                // Only reuse an existing valid save after the native dialog has read it.
                var state=(SaveLoadResult?)AccessTools.Field(typeof(SaveSlotElement),"m_slotState").GetValue(element);
                if (reuse && remembered==slot && state==SaveLoadResult.Exists) element.OnSlotClicked();
                break;
            }
        }

        [HarmonyPatch(typeof(SaveSlotElement),"OnSaveGameReady")]
        static class RememberGuestSlot
        {
            static void Postfix(SaveSlotElement __instance)
            {
                var b=instance;
                if (b && !Host && b.guestSelection && __instance.SaveGameReady)
                    b.confirmedSlots[__instance.DLC]=__instance.Slot;
            }
        }

        [HarmonyPatch(typeof(SaveSlotElement), "OnSlotClicked")]
        static class CheckSlot
        {
            static bool Prefix(SaveSlotElement __instance)
            {
                var b = instance;
                if (!b || !b.selecting || b.pending == null ||
                    !__instance.transform.IsChildOf(b.selecting.transform)) return true;
                var level = b.pending;
                if (__instance.DLC == level.Pack.Id && __instance.Slot >= 0 &&
                    b.GetSlots(level.Pack).Allowed(level, __instance.Slot)) return true;
                b.deniedUntil = Time.unscaledTime + 2;
                return false;
            }
        }

        [HarmonyPatch(typeof(SelectSaveDialog), "Hide")]
        static class CancelSelection
        {
            static void Postfix(SelectSaveDialog __instance, bool __result)
            {
                var b = instance;
                if (!b || !__result) return;
                if (__instance.name=="ClientSavePicker") b.guestPickerOpen=false;
                if (b.selecting!=__instance) return;
                b.SetPicker("");
                b.pending = null;
                b.selecting = null;
                b.resume = true;
            }
        }
    }
}
