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
        static readonly MethodInfo SendProgress = AccessTools.Method(Messenger, "GameProgressData",
            new[] { typeof(GameProgress.GameProgressData), typeof(bool[]) });
        static readonly MethodInfo Load = AccessTools.Method(Messenger, "LoadLevel",
            new[] { typeof(uint), typeof(uint), typeof(GameState), typeof(GameState) });
        Kind mode;

        [HarmonyPatch(typeof(SaveSlotElement), "ServerLoadCampaign")]
        static class Launch
        {
            static bool Prefix(SaveSlotElement __instance, GameSession session, ref bool ___m_bTriggeredLoad)
            {
                var b = instance;
                if (!b || !b.selecting || b.pending == null || b.pending.IsDiy || !Host ||
                    !__instance.transform.IsChildOf(b.selecting.transform)) return true;
                var level = b.pending;
                b.EndPicker();
                if (__instance.DLC != level.Pack.Id || session.DLC != level.Pack.Id ||
                    session.SaveSlot != __instance.Slot || !b.GetSlots(level.Pack).Allowed(level, session.SaveSlot) ||
                    session.Progress.GetSceneDirectory() != level.Pack.Directory)
                {
                    b.Logger.LogWarning("[Launch] Slot or DLC changed, keeping native campaign for "+level.Key);
                    return true;
                }

                b.plan.Loaded(level.Pack.Id,session.SaveSlot);
                var save = session.Progress.SaveData;
                int targetIndex = level.ResolveIndex(save);
                var targetScene = level.Pack.Directory.Scenes[targetIndex];
                var variant = targetScene.GetSceneVarient(Players);
                var activeMode = b.EffectiveMode(level);
                if (variant == null || string.IsNullOrEmpty(variant.SceneName) ||
                    !Slots.CanPlayIndex(level.Pack, targetIndex, save) || !MaskUtils.HasFlag(targetScene.m_supportedGameModes, activeMode))
                {
                    b.Logger.LogWarning("[Launch] Level or mode unavailable after loading "+level.Key);
                    return true;
                }

                // Preserve the game's mandatory first scene and tutorial sequence,
                // while keeping LastLevelEntered and return tracking aligned with the browser.
                if (session.Progress.LoadFirstScene && !save.IsLevelComplete(session.Progress.FirstSceneIndex) &&
                    !Slots.StoryGate(level.Pack.Directory, session.Progress.FirstSceneIndex, targetIndex))
                {
                    targetIndex = session.Progress.FirstSceneIndex;
                    targetScene = level.Pack.Directory.Scenes[targetIndex];
                    variant = targetScene.GetSceneVarient(Players);
                    activeMode = Kind.Campaign;
                    if (variant == null || string.IsNullOrEmpty(variant.SceneName))
                    {
                        b.Logger.LogInfo("[Launch] Native first-scene sequence for "+level.Key);
                        session.Progress.SetLastLevelEntered(targetIndex);
                        b.BeginRound(level, targetIndex);
                        return true;
                    }
                }
                var config = new SessionConfig();
                config.Copy(session.GameModeSessionConfig);
                config.m_kind = activeMode;
                session.FillShownMetaDialogStatus();
                b.EnableFourStars(session, targetIndex, activeMode);
                if (!(bool)Setup.Invoke(null, new object[] { session.DLC, save, session.m_shownMetaDialogs, config }))
                {
                    b.Logger.LogError("[Launch] Native SetupCoopSession failed for "+level.Key);
                    return true;
                }
                ServerGameSetup.Mode = GameMode.Campaign;
                session.LevelSettings = new GameSession.GameLevelSettings { SceneDirectoryVarientEntry = variant };
                session.Progress.SetLastLevelEntered(targetIndex);
                GameUtils.GetMetaGameProgress().SetLastPlayedTheme(targetScene.Theme);
                b.BeginRound(level, targetIndex);
                Load.Invoke(null, new object[] { (uint)targetIndex, (uint)Players, GameState.LoadKitchen, GameState.RunKitchen });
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
                if (b.round == null)
                {
                    if (b.directKitchen && b.directKitchen==GameUtils.GetGameSession() && __0==GameState.CampaignMap && __result=="WorldMap")
                    {
                        __result="StartScreen";
                        __0=GameState.MainMenu;
                        __1=GameState.NotSet;
                    }
                    return;
                }
                if (__0==GameState.LoadKitchen)
                {
                    if (b.CampaignLevel!=null)
                    {
                        var currentSession = GameUtils.GetGameSession();
                        int actual = currentSession ? b.CampaignLevel.ResolveIndex(currentSession.Progress.SaveData) : b.CampaignLevel.Index;
                        b.BeginRound(b.CampaignLevel, actual);
                    }
                    return;
                }
                var session = GameUtils.GetGameSession();
                if (!session || b.ActiveRound(session) == null ||
                    __0 != GameState.CampaignMap || __result != session.TypeSettings.WorldMapScene)
                {
                    b.Logger.LogInfo("[Return] Preserving native transition to "+__result);
                    if (!session || b.ActiveRound(session) == null)
                        b.returnKey=null;
                    return;
                }
                b.RedirectMapExit(ref __result, ref __0, ref __1);
            }
        }

        // Story/Throne Room levels bypass ServerFlowControllerBase.GetNextScene and call
        // ServerMessenger.LoadLevel(WorldMapScene, CampaignMap, ...) directly.
        [HarmonyPatch]
        static class RedirectMapReturn
        {
            static MethodBase TargetMethod() => AccessTools.Method(Messenger, "LoadLevel",
                new[] { typeof(string), typeof(GameState), typeof(bool), typeof(GameState) });

            static void Prefix(ref string __0, ref GameState __1, ref GameState __3)
            {
                var b = instance;
                if (!b || !Host || b.returnKey == null || b.round == null || __1 != GameState.CampaignMap) return;
                var session = GameUtils.GetGameSession();
                if (!session || b.ActiveRound(session) == null || __0 != session.TypeSettings.WorldMapScene) return;
                b.RedirectMapExit(ref __0, ref __1, ref __3);
            }
        }

        void RedirectMapExit(ref string scene, ref GameState loadState, ref GameState endState)
        {
            if (!AllSaved())
            {
                if (!mapPending)
                {
                    mapPending = true;
                    string missing = !AllModded() ? "compatible player plugin" :
                        savedRound != round ? "local save confirmation" : "remote save confirmation";
                    Logger.LogInfo("[Return] Keeping original map: missing " + missing + ".");
                    if (AllModded()) mapSaveNotice = true;
                }
                return;
            }
            PrepareFrontend();
            Logger.LogInfo("[Return] Saves confirmed, restoring browser without map.");
            scene = "StartScreen";
            loadState = GameState.MainMenu;
            endState = GameState.NotSet;
        }

    }
}
