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
            if (level == null || !Host || !GetSlots(level.Pack).Allowed(level)) return;
            if (!MaskUtils.HasFlag(level.Scene.m_supportedGameModes, mode)) CycleMode();
            if (!MaskUtils.HasFlag(level.Scene.m_supportedGameModes, mode)) return;
            var variant = level.Scene.GetSceneVarient(Players);
            if (variant == null || string.IsNullOrEmpty(variant.SceneName)) return;
            var dialog = root.SearchAllForMenuOfType<SelectSaveDialog>();
            if (dialog && dialog.name == "ClientSavePicker")
                dialog = System.Array.Find(root.GetComponentsInChildren<SelectSaveDialog>(true), d => d.name == "Load_Save");
            if (!dialog) return;
            Close();
            dialog.Mode = SaveDialogMode.LoadGame;
            dialog.DLC = level.Pack.Id;
            if (!dialog.Show(root.CurrentGamepadUser, root, root.gameObject, false))
            {
                Show();
                return;
            }
            pending = level;
            selecting = dialog;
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
                if (!b || !__result || b.selecting != __instance) return;
                b.pending = null;
                b.selecting = null;
                b.resume = true;
            }
        }
    }
}
