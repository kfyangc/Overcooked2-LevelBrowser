using System;
using System.Collections.Generic;
using System.Reflection;
using GameModes;
using HarmonyLib;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        static readonly Type Messenger = typeof(GameSession).Assembly.GetType("ServerMessenger");
        static readonly MethodInfo Setup = AccessTools.Method(Messenger, "SetupCoopSession");
        static readonly MethodInfo Load = AccessTools.Method(Messenger, "LoadLevel",
            new[] { typeof(uint), typeof(uint), typeof(GameState), typeof(GameState) });
        Kind mode;
        string returnKey;
        bool returning;

        void CycleMode()
        {
            if (Current == null) return;
            for (int i = 1; i <= 3; i++)
            {
                var next = (Kind)(((int)mode+i)%3);
                if (!MaskUtils.HasFlag(Current.Scene.m_supportedGameModes, next)) continue;
                mode = next;
                break;
            }
        }

        [HarmonyPatch(typeof(SaveSlotElement), "ServerLoadCampaign")]
        static class Launch
        {
            static bool Prefix(SaveSlotElement __instance, GameSession session, ref bool ___m_bTriggeredLoad)
            {
                var b = instance;
                if (!b || !b.selecting || b.pending == null || !Host ||
                    !__instance.transform.IsChildOf(b.selecting.transform)) return true;
                var level = b.pending;
                b.SetPicker("");
                b.pending = null;
                b.selecting = null;
                if (__instance.DLC != level.Pack.Id || session.DLC != level.Pack.Id ||
                    session.SaveSlot != __instance.Slot || !b.GetSlots(level.Pack).Allowed(level, session.SaveSlot) ||
                    session.Progress.GetSceneDirectory() != level.Pack.Directory)
                {
                    b.Logger.LogWarning("[Launch] Slot or DLC changed, keeping native campaign for "+level.Key);
                    return true;
                }

                b.plan.Loaded(level.Pack.Id,session.SaveSlot);
                var save = session.Progress.SaveData;
                var variant = level.Scene.GetSceneVarient(Players);
                if (variant == null || string.IsNullOrEmpty(variant.SceneName) ||
                    !Slots.CanPlay(level, save) || !MaskUtils.HasFlag(level.Scene.m_supportedGameModes, b.mode))
                {
                    b.Logger.LogWarning("[Launch] Level or mode unavailable after loading "+level.Key);
                    return true;
                }

                // Preserve the game's mandatory first scene and tutorial sequence.
                if (session.Progress.LoadFirstScene && !save.IsLevelComplete(session.Progress.FirstSceneIndex))
                {
                    b.Logger.LogInfo("[Launch] Native first-scene sequence for "+level.Key);
                    b.BeginRound(level);
                    return true;
                }
                var config = new SessionConfig();
                config.Copy(session.GameModeSessionConfig);
                config.m_kind = b.mode;
                session.FillShownMetaDialogStatus();
                if (!(bool)Setup.Invoke(null, new object[] { session.DLC, save, session.m_shownMetaDialogs, config }))
                {
                    b.Logger.LogError("[Launch] Native SetupCoopSession failed for "+level.Key);
                    return true;
                }
                ServerGameSetup.Mode = GameMode.Campaign;
                session.LevelSettings = new GameSession.GameLevelSettings { SceneDirectoryVarientEntry = variant };
                session.Progress.SetLastLevelEntered(level.Index);
                GameUtils.GetMetaGameProgress().SetLastPlayedTheme(level.Scene.Theme);
                b.BeginRound(level);
                Load.Invoke(null, new object[] { (uint)level.Index, (uint)Players, GameState.LoadKitchen, GameState.RunKitchen });
                if (T17FrontendFlow.Instance) T17FrontendFlow.Instance.HideWaitingForPlayers();
                ___m_bTriggeredLoad = true;
                return false;
            }
        }

        [HarmonyPatch]
        static class Finish
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(ServerCampaignFlowController), "GetNextScene");
                yield return AccessTools.Method(typeof(GameModes.Horde.ServerHordeFlowController), "GetNextScene");
            }

            static void Postfix(ref string __result, ref GameState __0, ref GameState __1)
            {
                var b = instance;
                if (!b || b.returnKey == null) return;
                if (__0==GameState.LoadKitchen)
                {
                    if (b.Current!=null) b.BeginRound(b.Current);
                    return;
                }
                var session = GameUtils.GetGameSession();
                if (!session || session.DLC + ":" + session.Progress.SaveData.LastLevelEntered != b.returnKey ||
                    __0 != GameState.CampaignMap || __result != session.TypeSettings.WorldMapScene)
                {
                    b.Logger.LogInfo("[Return] Preserving native transition to "+__result);
                    if (!session || session.DLC+":"+session.Progress.SaveData.LastLevelEntered!=b.returnKey)
                        b.returnKey=null;
                    return;
                }
                if (!b.AllSaved())
                {
                    b.mapPending=true;
                    string missing=!b.AllModded() ? "compatible player plugin" : b.round==null ? "round token" :
                        b.savedRound!=b.round ? "local save confirmation" : "remote save confirmation";
                    b.Logger.LogInfo("[Return] Keeping original map: missing "+missing+".");
                    return;
                }
                b.PrepareFrontend();
                b.Logger.LogInfo("[Return] Saves confirmed, restoring browser without map.");
                __result = "StartScreen";
                __0 = GameState.MainMenu;
                __1 = GameState.NotSet;

            }
        }

        void Restore()
        {
            returning = false;
            var key = returnKey;
            returnKey = null;
            Open(key);
            if (key!=null&&key.StartsWith("diy:",StringComparison.Ordinal))
            {
                bool launch=chooseAfterReturn;
                chooseAfterReturn=false;
                if (!visible) return;
                try
                {
                    if (!panel.GoToKitchen(key))
                        throw new InvalidOperationException("DIY kitchen unavailable after returning to frontend");
                    if (launch&&Target?.Key==key&&Approved(Target)) panel.LaunchKitchen(Target.DiySet,Target.Kitchen);
                }
                catch(Exception error) { PanelFailed("Restore DIY",error); }
                return;
            }
            if (chooseAfterReturn)
            {
                chooseAfterReturn=false;
                if (visible && Current?.Key==key) ChooseSave();
            }
        }
    }
}
