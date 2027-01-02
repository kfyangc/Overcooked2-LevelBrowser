using HarmonyLib;
using Steamworks;
using UnityEngine;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        SelectSaveDialog selecting;
        Level pending;
        readonly DiyDispatch diyDispatch=new DiyDispatch();
        bool guestAuto;
        SelectSaveDialog guestDialog;
        bool invokingDiy, pickerShown;
        CanvasGroup masked;

        CanvasGroup waitMask;

        void ClearWaitMask()
        {
            if (!waitMask) return;
            waitMask.alpha=1;
            waitMask.interactable=waitMask.blocksRaycasts=true;
            Destroy(waitMask);
            waitMask=null;
        }

        // Keep the native countdown and LoadReadySlot handshake alive.
        [HarmonyPatch(typeof(T17FrontendFlow),"ShowWaitingForPlayers")]
        static class BrowserWait
        {
            static void Prefix(out bool __state)
            {
                __state=instance && instance.masked && instance.panel!=null;
            }

            static void Postfix(bool __state,FrontendMenuBehaviour ___m_saveWaitDialog)
            {
                var b=instance;
                if (!__state||!b||b.panel==null||!___m_saveWaitDialog||
                    !___m_saveWaitDialog.gameObject.activeInHierarchy) return;
                b.panel.ShowLaunchWait(b.pending??b.Target,true);
                if (!b.panel.HasLaunchWait||b.waitMask) return;
                b.waitMask=___m_saveWaitDialog.gameObject.AddComponent<CanvasGroup>();
                b.waitMask.alpha=0;
                b.waitMask.interactable=b.waitMask.blocksRaycasts=false;
            }
        }

        [HarmonyPatch(typeof(T17FrontendFlow),"HideWaitingForPlayers")]
        static class EndBrowserWait
        {
            static void Postfix()
            {
                if (instance) instance.ClearWaitMask();
            }
        }

        void RevealPicker()
        {
            if (!waitMask) panel?.HideLaunchWait();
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
            panel?.ShowLaunchWait(pending??Target);
        }

        [HarmonyPatch(typeof(SelectSaveDialog),"Show")]
        static class HidePreparedPicker
        {
            // OnLevelSelected normally inherits the DLC carousel as parent.
            [HarmonyPriority(Priority.Last)]
            static void Prefix(SelectSaveDialog __instance,ref GamepadUser __0,ref BaseMenuBehaviour __1)
            {
                var b=instance;
                if (!b) return;
                if (!b.invokingDiy)
                {
                    b.diyDispatch.Clear();
                    return;
                }
                if (__instance.DLC!=15) return;
                __0=b.root.CurrentGamepadUser;
                __1=b.root;
                b.selecting=__instance;
            }

            static void Postfix(SelectSaveDialog __instance,bool __result)
            {
                var b=instance;
                if (!b||!__result||!b.IsBrowserPicker(__instance)) return;
                if (b.selecting==__instance) b.pickerShown=true;
                b.MaskPicker(__instance);
            }
        }
        float deniedUntil;

        void EndPicker(bool diyStarted=false)
        {
            if (checkingSet)
            {
                DiyWorldMap.Clear();
                checkingSet=false;
                DiyLibrary.Bundles.EndCheck(diyStarted);
            }
            diyDispatch.PickerClosed(diyStarted);
            SetPicker(null);
            selecting=null;
            pending=null;
            pickerShown=false;
        }

        bool checkingSet;

        System.Collections.IEnumerator WaitForSet(Level level,LaunchRequest launch)
        {
            var bundles=DiyLibrary.Bundles;
            while (checkingSet && bundles.Checking && !bundles.Accepted && root && Host)
                yield return null;
            if (!checkingSet || pending!=level) yield break;
            try
            {
                if (!bundles.Checking || !bundles.Accepted || !root || !Host)
                    throw new System.InvalidOperationException("DIYLevel did not confirm this set on all clients");
                OpenPicker(level,launch);
            }
            catch (System.Exception error)
            {
                Logger.LogWarning("[DIY] "+error);
                RememberTarget(level);
                returning=true;
                RevealPicker();
                EndPicker();
                panelError=Words.Get(bundles.Accepted ? Word.ErrorSlotUnavailable : Word.CheckVersion);
                errorUntil=Time.unscaledTime+8;
            }
        }

        void ChooseSave(Level level,LaunchRequest launch)
        {
            // Pop the browser first. Removing it under another menu causes
            // FrontendRootMenu.OnMenuHide to close that menu as well.
            Close();
            pending=level;
            try
            {
                SetPicker(launch);
                if (level.IsDiy && DiyLibrary.Bundles!=null)
                {
                    DiyLibrary.Bundles.BeginCheck(level.Kitchen.Set);
                    checkingSet=true;
                    panel?.ShowLaunchWait(level);
                    StartCoroutine(WaitForSet(level,launch));
                }
                else OpenPicker(level,launch);
            }
            catch
            {
                RevealPicker();
                EndPicker();
                throw;
            }
        }

        void OpenPicker(Level level,LaunchRequest launch)
        {
            try
            {
                invokingDiy=level.IsDiy;
                if (level.IsDiy)
                {
                    var kitchen=level.Kitchen;
                    var mode=launch.ModeFor(kitchen.Scene);
                    diyDispatch.Begin(launch);
                    Logger.LogInfo("[DiyModes] Requested mode="+mode+" scene="+kitchen.Scene);
                    if (checkingSet)
                        DiyWorldMap.Arm(hooks,DiyLibrary.Bundles.WorldMap,kitchen.Set,
                            ()=>LaunchKitchen(kitchen,mode!=GameModes.Kind.Campaign));
                }
                // Legacy OnLevelSelected opens its own picker and runs other mods' guards.
                if (level.IsDiy && !checkingSet) diyCatalog.Launch(level.Kitchen,root,hooks);
                else
                {
                    selecting=root.SearchAllForMenuOfType<SelectSaveDialog>();
                    if (selecting && selecting.name=="ClientSavePicker")
                        selecting=System.Array.Find(root.GetComponentsInChildren<SelectSaveDialog>(true),d=>d.name=="Load_Save");
                    if (!selecting) throw new System.InvalidOperationException("Load_Save dialog not found");
                    selecting.Mode=SaveDialogMode.LoadGame;
                    selecting.DLC=level.StorageId;
                    selecting.Show(root.CurrentGamepadUser,root,root.gameObject,false);
                }
                if (!pickerShown) throw new System.InvalidOperationException("Save picker did not open for "+level.Key);
                Logger.LogInfo("[Picker] Opened for "+level.Key);
            }
            finally { invokingDiy=false; }
        }

        void LaunchKitchen(DiyLibrary.Kitchen kitchen,bool variant)
        {
            var bundles=DiyLibrary.Bundles;
            var session=GameUtils.GetGameSession();
            if (!Host || !session || session.DLC!=15 || !bundles.Checking ||
                bundles.SessionSet!=kitchen.Set || bundles.Selected!=kitchen.Set)
                throw new System.InvalidOperationException("DIY session changed before kitchen dispatch");
            Logger.LogInfo("[Picker] Direct DIY kitchen "+kitchen.Scene);
            StartCoroutine(bundles.Dispatch(kitchen,session,variant));
        }

        // DIYLevel intercepts ServerLoadCampaign for DLC 15. Its successful
        // load flag is the same one the game sets for a campaign launch.
        [HarmonyPatch(typeof(SaveSlotElement),"ServerLoadCampaign")]
        static class DiyStarted
        {
            static void Postfix(SaveSlotElement __instance,bool ___m_bTriggeredLoad)
            {
                var b=instance;
                if (!b||!___m_bTriggeredLoad||b.pending?.IsDiy!=true||!b.selecting||
                    __instance.DLC!=b.pending.StorageId||!__instance.transform.IsChildOf(b.selecting.transform)) return;
                b.BeginRound(b.pending);
                b.EndPicker(diyStarted:true);
            }
        }

        [HarmonyPatch(typeof(T17FrontendFlow),"ShowClientSaveDialog")]
        static class GuestPicker
        {
            [HarmonyPriority(Priority.Last)]
            static void Prefix(GameStateMessage.ClientSavePayload ___m_ClientSavePayload,
                SelectSaveDialog ___m_OnlineClientSaveDialog)
            {
                var b=instance;
                if (!b || Host||___m_ClientSavePayload==null) return;
                var owner=b.HasLobby?SteamMatchmaking.GetLobbyOwner(b.lobby):default(CSteamID);
                string request=b.HasLobby?SteamMatchmaking.GetLobbyMemberData(b.lobby,owner,RequestKey):null;
                string picker=b.HasLobby?SteamMatchmaking.GetLobbyMemberData(b.lobby,owner,PickerRequestKey):null;
                string confirmed=LaunchRequest.ConfirmedKey(b.submitted,request,picker);
                string key=confirmed??(b.HasLobby?SteamMatchmaking.GetLobbyMemberData(b.lobby,owner,PickerKey):null);
                b.guestDialog=___m_OnlineClientSaveDialog;
                b.guestSelection=b.BrowserPickerActive(___m_ClientSavePayload.DLCID,key);
                b.guestAuto=b.guestSelection&&confirmed!=null&&b.guestDialog;
                b.Logger.LogInfo("[Picker] Guest dlc="+___m_ClientSavePayload.DLCID+
                    " submitted="+(b.submitted!=null)+" requestMatch="+(request!=null&&request==b.submitted)+
                    " pickerMatch="+(picker!=null&&picker==b.submitted)+" auto="+b.guestAuto);
                b.submitted=null;
                b.guestPickerOpen=true;
                if (b.GuestView) b.LeaveView();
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
                ? selecting==dialog && pending!=null && dialog.DLC==pending.StorageId
                : guestAuto && dialog==guestDialog);
        }

        bool SlotUnchanged(int dlc,int slot,bool empty,bool automatic)
        {
            try
            {
                var bundles=DiyLibrary.Bundles;
                if (dlc==15 && bundles!=null)
                {
                    var set=bundles.Selected;
                    // With a legacy host, DIYLevel reports NotExist for all three
                    // slots and loads the chosen number when the kitchen arrives.
                    if (set==null)
                        return guestAuto && empty && slot>=0 && slot<3 && (!automatic||plan.MatchesDiySlot(slot));
                    return (!automatic||plan.MatchesDiy(slot,bundles.SavePath(set,slot),empty))
                        && Slots.FileMissing(bundles.ReadPath(set,slot))==empty;
                }
                return (!automatic||plan.Matches(dlc,slot,empty)) && Slots.FileMissing(Slots.FileAddress(dlc,slot))==empty;
            }
            catch (System.Exception error)
            {
                Logger.LogError("[Picker] Cannot verify slot "+slot+" for DLC "+dlc+": "+error);
                return false;
            }
        }

        [HarmonyPatch(typeof(SaveSlotElement),"SaveNewGame")]
        static class GuardCreation
        {
            // TriggerSlotRoutine can wait for a connection change. LoadSaveRoutine
            // can also switch to creation if the previously selected file vanished.
            static bool Prefix(SaveSlotElement __instance,SaveLoadResult? ___m_slotState,
                ref System.Collections.IEnumerator __result)
            {
                var b=instance;
                if (!b||__instance.Mode!=SaveDialogMode.LoadGame) return true;
                var picker=__instance.GetComponentInParent<SelectSaveDialog>();
                if (!picker||!b.IsBrowserPicker(picker)) return true;
                int id=__instance.DLC,slot=__instance.Slot;
                if (___m_slotState==SaveLoadResult.NotExist&&b.SlotUnchanged(id,slot,true,b.masked)) return true;
                b.Logger.LogWarning("[Picker] Refused creation after the selected slot changed.");
                b.RevealPicker();
                b.panelError=Words.Get(Word.ErrorSaveChanged);
                b.errorUntil=Time.unscaledTime+8;
                __result=Cancelled();
                return false;
            }

            static System.Collections.IEnumerator Cancelled() { yield break; }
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
                    SlotUnchanged(picker.DLC,slot,state==SaveLoadResult.NotExist,true))
                {
                    if (picker.CachedEventSystem) picker.CachedEventSystem.SetSelectedGameObject(element.gameObject);
                    // SaveSlotElement.Update and CleanUp must own the same iterator.
                    var routine=AccessTools.Field(typeof(SaveSlotElement),"m_slotClickedRoutine");
                    element.OnSlotClicked();
                    while (element && picker && IsBrowserPicker(picker) && routine.GetValue(element)!=null)
                        yield return null;
                    if (!picker||!element||element.SaveGameReady||!IsBrowserPicker(picker)||!masked) yield break;
                    break;
                }
            }
            // If the underlying file changed, require a new explicit selection.
            RevealPicker();
            Logger.LogWarning("[Picker] Slot changed, unavailable or load declined. Native confirmation required.");
            panelError=Words.Get(Word.ErrorSlotUnavailable);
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
                if (picker&&(b.IsBrowserPicker(picker)||(!Host&&b.guestSelection&&picker==b.guestDialog)))
                {
                    var bundles=DiyLibrary.Bundles;
                    if (__instance.DLC==15&&bundles!=null)
                    {
                        var set=bundles.Selected;
                        b.plan.ApproveDiy(__instance.Slot,set==null?null:bundles.SavePath(set,__instance.Slot),false);
                    }
                    else b.plan.Loaded(__instance.DLC,__instance.Slot);
                }
            }
        }

        [HarmonyPatch(typeof(SaveSlotElement), "OnSlotClicked")]
        static class CheckSlot
        {
            static bool Prefix(SaveSlotElement __instance)
            {
                var b = instance;
                if (!b || !b.selecting || b.pending == null || b.pending.IsDiy ||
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
                if (__instance==b.guestDialog)
                {
                    b.guestPickerOpen=b.guestAuto=false;
                    b.guestDialog=null;
                }
                if (b.selecting!=__instance) return;
                if (b.pending!=null)
                {
                    b.RememberTarget(b.pending);
                    b.returning=true;
                }
                b.EndPicker();
            }
        }
    }
}
