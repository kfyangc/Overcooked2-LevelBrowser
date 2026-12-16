using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using GameModes;
using HarmonyLib;
using Team17.Online;
using Team17.Online.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LevelBrowser
{
    // Owns Practice / Survival mode injection for DIY kitchens without requiring
    // any external helper mod. Reads the browser's unified mode selection.
    public sealed class DiyModes
    {
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly MethodInfo NativeKind = AccessTools.PropertyGetter(typeof(GameSession), "GameModeKind");
        static readonly MethodInfo ModeReader = AccessTools.Method(typeof(DiyModes), nameof(ReadActiveMode));
        static readonly FieldInfo NextScene = AccessTools.Field(typeof(LoadingScreenFlow), "s_nextScene");
        static readonly Type StatusType = typeof(GameSession).Assembly.GetType("ConnectionStatus", true);
        static readonly MethodInfo IsInSessionMethod = AccessTools.Method(StatusType, "IsInSession");
        static readonly MethodInfo IsHostMethod = AccessTools.Method(StatusType, "IsHost");
        static readonly Type MessengerType = typeof(GameSession).Assembly.GetType("ServerMessenger");
        static readonly FieldInfo LocalServerField = MessengerType == null ? null : AccessTools.Field(MessengerType, "m_LocalServer");

        static DiyModes current;
        static Func<string, Kind> readSelection;
        static Action<string> logInfo;
        static Action<string, Exception> reportError;
        static FieldInfo customArcadeHosting;
        static bool customArcadeLookedUp;

        GameSession activeSession;
        string activeScene;
        Kind activeMode;
        DiyModeSync remoteRound;

        internal static bool Available { get; private set; }

        internal static bool IsInSession() => IsInSessionMethod != null && (bool)IsInSessionMethod.Invoke(null, null);
        internal static bool IsHost() => IsHostMethod != null && (bool)IsHostMethod.Invoke(null, null);
        internal static Server LocalServer() => LocalServerField == null ? null : LocalServerField.GetValue(null) as Server;

        static bool IsCustomArcadeHosting()
        {
            if (!customArcadeLookedUp)
            {
                customArcadeLookedUp = true;
                var type = AccessTools.TypeByName("OC2DIYLevel.CustomArcade.SteamLobbyManager");
                customArcadeHosting = type == null ? null : AccessTools.Field(type, "isHosting");
            }
            return customArcadeHosting != null && customArcadeHosting.GetValue(null) is bool hosting && hosting;
        }

        internal static void Install(Harmony harmony, Func<string, Kind> selectionProvider, Action<string> onInfo, Action<string, Exception> onError)
        {
            readSelection = selectionProvider;
            logInfo = onInfo;
            reportError = onError;
            current = new DiyModes();
            Available = false;
            try
            {
                var loadLevel = MessengerType == null ? null : AccessTools.Method(MessengerType, "LoadLevel",
                    new[] { typeof(string), typeof(GameState), typeof(bool), typeof(GameState) });
                if (loadLevel == null || NativeKind == null || NextScene == null || IsInSessionMethod == null)
                    throw new MissingMethodException("DIY game mode load boundary is unavailable.");

                var transpiler = new HarmonyMethod(AccessTools.Method(typeof(DiyModes), nameof(ReadRoundMode)));
                PatchReader(harmony, transpiler, typeof(GameSession), "GetGameModeServer");
                PatchReader(harmony, transpiler, typeof(GameSession), "GetGameModeClient");
                PatchReader(harmony, transpiler, typeof(LoadingScreenUIController), "SetupKitchenLoad");
                PatchReader(harmony, transpiler, typeof(InGamePauseMenu), "Show");
                PatchReader(harmony, transpiler, typeof(InGameModeSettingsBehaviour), "Show");

                harmony.Patch(loadLevel, new HarmonyMethod(AccessTools.Method(typeof(DiyModes), nameof(BeforeDispatch)))
                {
                    priority = Priority.First
                });
                Available = true;
                DiyModeSync.Install(harmony, MessengerType);
                SceneManager.activeSceneChanged += OnActiveSceneChanged;
            }
            catch (Exception error)
            {
                Available = false;
                reportError?.Invoke("DiyModes.Install", error);
            }
        }

        internal static void Shutdown()
        {
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            current?.EndRound(false);
            current = null;
            readSelection = null;
            logInfo = null;
            reportError = null;
            Available = false;
            DiyModeSync.ResetAvailability();
        }

        static void OnActiveSceneChanged(Scene previous, Scene next)
        {
            current?.SceneEntered(next.name);
        }

        static void PatchReader(Harmony harmony, HarmonyMethod transpiler, Type type, string name)
        {
            var method = AccessTools.DeclaredMethod(type, name);
            if (method == null) throw new MissingMethodException(type.FullName, name);
            harmony.Patch(method, transpiler: transpiler);
        }

        static IEnumerable<CodeInstruction> ReadRoundMode(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            bool found = false;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(NativeKind))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = ModeReader;
                    found = true;
                }
                yield return instruction;
            }
            if (!found) throw new InvalidOperationException("Native game mode read not found in " + original);
        }

        internal static bool CanChoose()
        {
            if (!Available) return false;
            bool inSession = IsInSession();
            if (inSession && !CanHostMode()) return false;
            var users = ClientUserSystem.m_Users;
            if (users == null || users.Count < 1 || users.Count > 4) return false;
            for (int i = 0; i < users.Count; i++)
            {
                if (users._items[i] == null || (!inSession && !users._items[i].IsLocal)) return false;
            }
            return true;
        }

        static bool CanHostMode()
        {
            if (!DiyModeSync.Available || !IsHost() || IsCustomArcadeHosting() ||
                ConnectionModeSwitcher.GetRequestedConnectionState() != NetConnectionState.Server)
                return false;
            if (!(ConnectionModeSwitcher.GetAgentData() is ServerOptions options)) return false;
            return options.gameMode == GameMode.OnlineKitchen &&
                (options.visibility == OnlineMultiplayerSessionVisibility.ePrivate ||
                 options.visibility == OnlineMultiplayerSessionVisibility.eClosed);
        }

        // FastInit may supply only lightweight metadata. When the full config
        // isn't loaded yet, PrepareDispatch checks the real kitchen at dispatch.
        internal static bool AllowsVariants(object info, int players)
        {
            if (info == null) return false;
            var type = info.GetType();
            var kind = type.GetField("levelType", Members)?.GetValue(info);
            if (kind != null && kind.ToString() != "Campaign") return false;
            var config = type.GetField("config_" + players + "p", Members)?.GetValue(info);
            if (config == null) return true;
            var scripted = config.GetType().GetField("scriptedRecipes", Members)?.GetValue(config) as Array;
            return scripted == null || scripted.Length == 0;
        }

        static bool Supports(LevelConfigBase config, Kind kind)
        {
            var campaign = config as CampaignLevelConfig;
            if (!campaign || config.GetType() != typeof(CampaignLevelConfig) ||
                campaign.m_rounds == null || campaign.m_rounds.Length == 0 || campaign.m_rounds[0] == null)
                return false;
            if (kind == Kind.Practice)
                return campaign.m_practiceConfig != null && campaign.m_practiceConfig.m_uiPrefab != null;
            var survival = campaign.m_survivalConfig;
            return survival != null && survival.m_uiPrefab != null && survival.m_recipeTimes != null &&
                survival.m_outroFlowroutineData != null && survival.m_outroFlowroutineData.m_timesUpUIPrefab != null &&
                survival.m_outroFlowroutineData.m_survivalModeRatingUIController != null;
        }

        static void BeforeDispatch(string __0, GameState __1, GameState __3)
        {
            if (current == null) return;
            try
            {
                bool kitchen = __1 == GameState.LoadKitchen && (__3 == GameState.RunKitchen || __3 == GameState.RunLevelIntro);
                current.PrepareDispatch(__0, kitchen);
            }
            catch (Exception error)
            {
                reportError?.Invoke("DiyModes.BeforeDispatch", error);
            }
        }

        void PrepareDispatch(string scene, bool kitchen)
        {
            if (!kitchen)
            {
                EndRound(true);
                return;
            }
            var session = GameUtils.GetGameSession();
            if (OwnsRound(session) && string.Equals(activeScene, scene, StringComparison.Ordinal) &&
                string.Equals(SceneManager.GetActiveScene().name, scene, StringComparison.Ordinal))
                return;

            EndRound(true);
            var selected = readSelection != null ? readSelection(scene) : Kind.Campaign;
            if (selected == Kind.Campaign || !CanChoose() || ServerGameSetup.Mode != GameMode.Campaign ||
                !session || session.DLC != 15 || !session.Progress ||
                session.TypeSettings.Type != GameSession.GameType.Cooperative)
                return;

            bool inSession = IsInSession();
            var server = inSession ? LocalServer() : null;
            if (inSession && server == null) return;

            var directory = session.Progress.GetSceneDirectory();
            if (!directory || directory.Scenes == null) return;

            int players = ClientUserSystem.m_Users.Count;
            foreach (var entry in directory.Scenes)
            {
                if (entry == null || entry.SceneVarients == null) continue;
                var variant = entry.GetSceneVarient(players);
                if (variant == null || !string.Equals(variant.SceneName, scene, StringComparison.Ordinal)) continue;
                if (Supports(variant.LevelConfig, selected))
                {
                    activeSession = session;
                    activeScene = scene;
                    activeMode = selected;
                    if (server != null) remoteRound = new DiyModeSync(server);
                    logInfo?.Invoke("[DiyModes] Activated mode=" + selected + " scene=" + scene + " online=" + (server != null));
                }
                else
                {
                    logInfo?.Invoke("[DiyModes] Kitchen config does not support mode=" + selected + " scene=" + scene);
                }
                break;
            }
        }

        public static Kind ReadActiveMode(GameSession session)
        {
            try
            {
                if (current != null && current.AppliesTo(session)) return current.activeMode;
            }
            catch (Exception error)
            {
                reportError?.Invoke("DiyModes.ReadActiveMode", error);
            }
            return session.GameModeKind;
        }

        bool AppliesTo(GameSession session)
        {
            if (!OwnsRound(session)) return false;
            string name = SceneManager.GetActiveScene().name;
            if (string.Equals(name, activeScene, StringComparison.Ordinal)) return true;
            return name == "Loading" && string.Equals(NextScene.GetValue(null) as string, activeScene, StringComparison.Ordinal);
        }

        bool OwnsRound(GameSession session)
        {
            if (activeScene == null || activeSession != session) return false;
            if (remoteRound != null) return remoteRound.OwnsServer();
            return !IsInSession() && CanChoose();
        }

        internal static void SynchronizeRound()
        {
            current?.DoSynchronizeRound();
        }

        void DoSynchronizeRound()
        {
            if (remoteRound == null) return;
            if (OwnsRound(GameUtils.GetGameSession()) &&
                string.Equals(activeScene, SceneManager.GetActiveScene().name, StringComparison.Ordinal) &&
                remoteRound.Publish(activeSession.GameModeSessionConfig, activeMode))
                return;
            EndRound(true);
        }

        internal static DiyModeSync ActiveSync(Server server, out Kind mode)
        {
            if (current != null) return current.FindActiveSync(server, out mode);
            mode = Kind.Campaign;
            return null;
        }

        DiyModeSync FindActiveSync(Server server, out Kind mode)
        {
            mode = activeMode;
            if (remoteRound != null && remoteRound.Server == server && OwnsRound(GameUtils.GetGameSession()) &&
                string.Equals(activeScene, SceneManager.GetActiveScene().name, StringComparison.Ordinal))
                return remoteRound;
            return null;
        }

        internal static void NotifyServerReset(Server server)
        {
            current?.ServerReset(server);
        }

        void ServerReset(Server server)
        {
            if (remoteRound != null && remoteRound.Server == server) EndRound(false);
        }

        void SceneEntered(string scene)
        {
            if (scene != "Loading" && !string.Equals(scene, activeScene, StringComparison.Ordinal))
                EndRound(false);
        }

        internal static void NotifyLeaving()
        {
            current?.EndRound(true);
        }

        internal static void ReportSyncError(string context, Exception error)
        {
            reportError?.Invoke(context, error);
        }

        void EndRound(bool restorePeers)
        {
            var sync = remoteRound;
            var session = activeSession;
            remoteRound = null;
            activeSession = null;
            activeScene = null;
            if (restorePeers && sync != null && session == GameUtils.GetGameSession() && sync.OwnsServer())
                sync.Restore();
        }
    }
}
