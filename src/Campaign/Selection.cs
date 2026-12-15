using HarmonyLib;
using Steamworks;
using UnityEngine;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        SelectSaveDialog selecting;
        Level pending;
        bool resume,guestAuto;
        string diyLaunch,diyReturn;
        CanvasGroup masked;

        void RevealPicker()
        {
            if (!masked) return;
            masked.alpha=1;
            masked.interactable=masked.blocksRaycasts=true;
            Destroy(masked);
            masked=null;
        }

        void MaskPicker(SelectSaveDialog picker)
        {
            if (masked&&masked.gameObject==picker.gameObject) return;
            RevealPicker();
            masked=picker.gameObject.AddComponent<CanvasGroup>();
            masked.alpha=0;
            masked.interactable=masked.blocksRaycasts=false;
        }

        [HarmonyPatch(typeof(SelectSaveDialog),"Show")]
        static class HidePreparedPicker
        {
            static void Postfix(SelectSaveDialog __instance,bool __result)
            {
                var b=instance;
                if (b&&__result&&b.IsBrowserPicker(__instance)) b.MaskPicker(__instance);
            }
        }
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
            static void Prefix(GameStateMessage.ClientSavePayload ___m_ClientSavePayload)
            {
                var b=instance;
                if (!b || Host||___m_ClientSavePayload==null) return;
                b.guestSelection=b.BrowserPickerActive(___m_ClientSavePayload.DLCID);
                b.guestAuto=b.guestSelection&&b.submittedKey!=null&&
                    SteamMatchmaking.GetLobbyMemberData(b.lobby,SteamMatchmaking.GetLobbyOwner(b.lobby),PickerKey)==b.submittedKey;
                b.submittedKey=null;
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
                ? selecting==dialog && (pending!=null||diyLaunch!=null)
                : guestAuto && dialog.name=="ClientSavePicker");
        }

        System.Collections.IEnumerator AfterSlotsLoaded(SelectSaveDialog picker,System.Collections.IEnumerator original)
        {
            if (IsBrowserPicker(picker)) MaskPicker(picker);
            while (original.MoveNext()) yield return original.Current;
            if (!picker || !IsBrowserPicker(picker)) yield break;
            int slot=LocalSlot(picker.DLC);
            foreach (var element in picker.GetComponentsInChildren<SaveSlotElement>(false))
            {
                if (element.Slot!=slot || element.DLC!=picker.DLC) continue;
                var state=(SaveLoadResult?)AccessTools.Field(typeof(SaveSlotElement),"m_slotState").GetValue(element);
                if ((state==SaveLoadResult.Exists||state==SaveLoadResult.NotExist)&&
                    plan.Matches(picker.DLC,slot,state==SaveLoadResult.NotExist))
                {
                    if (picker.CachedEventSystem) picker.CachedEventSystem.SetSelectedGameObject(element.gameObject);
                    // Drive the native iterator to completion. A busy connection
                    // can reject a click immediately, leaving an invisible picker.
                    var load=element.TriggerSlotRoutine();
                    while (load.MoveNext()) yield return load.Current;
                    if (!picker||!element||element.SaveGameReady||!IsBrowserPicker(picker)) yield break;
                    break;
                }
            }
            // If the underlying file changed, require a new explicit selection.
            RevealPicker();
            Logger.LogWarning("[Picker] Slot changed, unavailable or load declined. Native confirmation required.");
            panelError=DiyLibrary.Local("自动选档未完成，请在原版窗口确认","Slot unavailable. Confirm in the game dialog.");
            errorUntil=Time.unscaledTime+8;
        }

        [HarmonyPatch(typeof(SaveSlotElement),"OnSaveGameReady")]
        static class RememberLoadedSlot
        {
            static void Postfix(SaveSlotElement __instance)
            {
                var b=instance;
                if (!b||!__instance.SaveGameReady||__instance.Slot<0||__instance.Slot>=3) return;
                var picker=__instance.GetComponentInParent<SelectSaveDialog>();
                if (picker&&b.IsBrowserPicker(picker))
                {
                    b.plan.Loaded(__instance.DLC,__instance.Slot);
                    if (__instance.DLC==15 && Host)
                    {
                        b.diyReturn=b.diyLaunch;
                        b.diyLaunch=null;
                        b.selecting=null;
                    }
                }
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
                if (b.masked&&b.masked.gameObject==__instance.gameObject) b.RevealPicker();
                if (__instance.name=="ClientSavePicker") b.guestPickerOpen=b.guestAuto=false;
                if (b.selecting!=__instance) return;
                b.SetPicker("");
                b.diyLaunch=null;
                b.pending = null;
                b.selecting = null;
                b.resume = true;
            }
        }
    }
}
