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
                b.pending = null;
                b.selecting = null;
                if (__instance.DLC != level.Pack.Id || session.DLC != level.Pack.Id ||
                    session.SaveSlot != __instance.Slot || !b.GetSlots(level.Pack).Allowed(level, session.SaveSlot) ||
                    session.Progress.GetSceneDirectory() != level.Pack.Directory) return true;

                var save = session.Progress.SaveData;
                var variant = level.Scene.GetSceneVarient(Players);
                if (variant == null || string.IsNullOrEmpty(variant.SceneName) ||
                    !Slots.CanPlay(level, save) || !MaskUtils.HasFlag(level.Scene.m_supportedGameModes, b.mode))
                    return true;

                // Preserve the game's mandatory first scene and tutorial sequence.
                if (session.Progress.LoadFirstScene && !save.IsLevelComplete(session.Progress.FirstSceneIndex))
                {
                    if (level.Index == session.Progress.FirstSceneIndex) b.returnKey = level.Key;
                    return true;
                }
                var config = new SessionConfig();
                config.Copy(session.GameModeSessionConfig);
                config.m_kind = b.mode;
                session.FillShownMetaDialogStatus();
                if (!(bool)Setup.Invoke(null, new object[] { session.DLC, save, session.m_shownMetaDialogs, config }))
                    return true;
                ServerGameSetup.Mode = GameMode.Campaign;
                session.LevelSettings = new GameSession.GameLevelSettings { SceneDirectoryVarientEntry = variant };
                session.Progress.SetLastLevelEntered(level.Index);
                GameUtils.GetMetaGameProgress().SetLastPlayedTheme(level.Scene.Theme);
                b.returnKey = level.Key;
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
                if (!b || b.returnKey == null || __0 == GameState.LoadKitchen) return;
                var session = GameUtils.GetGameSession();
                if (!session || session.DLC + ":" + session.Progress.SaveData.LastLevelEntered != b.returnKey ||
                    __0 != GameState.CampaignMap || __result != session.TypeSettings.WorldMapScene)
                {
                    b.returnKey = null;
                    return;
                }
                __result = "StartScreen";
                __0 = GameState.MainMenu;
                __1 = GameState.NotSet;
                b.returning = true;
            }
        }

        void Restore()
        {
            returning = false;
            var key = returnKey;
            returnKey = null;
            int oldTop = top;
            int oldGroup = group;
            var oldMode = mode;
            Open();
            if (!visible) return;
            if (oldGroup < packs.Count) SelectGroup(oldGroup);
            int position = rows.FindIndex(l => l.Key == key);
            if (position < 0) return;
            index = position;
            top = oldTop;
            Move(0);
            mode = oldMode;
        }
    }
}
