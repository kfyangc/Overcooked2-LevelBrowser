using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using GameModes;
using HarmonyLib;
using Team17.Online;
using Team17.Online.Multiplayer;
using Team17.Online.Multiplayer.Connection;
using Team17.Online.Multiplayer.Messaging;

namespace LevelBrowser
{
    // Synchronizes a DIY round's Practice/Survival mode with remote clients
    // via native SessionConfigSync messages and restores Campaign on exit.
    public sealed class DiyModeSync
    {
        static readonly FieldInfo RemoteConnections = AccessTools.Field(typeof(Server), "m_RemoteClientConnections");
        static readonly FieldInfo LocalConnection = AccessTools.Field(typeof(Server), "m_LocalClientConnection");
        static readonly MethodInfo Broadcast = AccessTools.Method(typeof(Server), "BroadcastMessageToAll");

        internal readonly Server Server;
        Dictionary<IOnlineMultiplayerSessionUserId, NetworkConnection> recipients;
        SessionConfig nativeConfig;

        internal static bool Available { get; private set; }

        internal DiyModeSync(Server server)
        {
            Server = server;
        }

        internal static void ResetAvailability()
        {
            Available = false;
        }

        internal static void Install(Harmony harmony, Type messenger)
        {
            Available = false;
            var sendConfig = AccessTools.Method(messenger, "SendHostModeConfigChanged", new[] { typeof(SessionConfig) });
            var changeState = AccessTools.DeclaredMethod(typeof(ServerKitchenLoader), "ChangeGameState", new[] { typeof(GameState) });
            var loadByIndex = AccessTools.Method(messenger, "LoadLevel",
                new[] { typeof(uint), typeof(uint), typeof(GameState), typeof(GameState) });
            if (RemoteConnections == null || LocalConnection == null || Broadcast == null ||
                sendConfig == null || changeState == null || loadByIndex == null)
                throw new MissingMemberException("Native online game mode sync boundary is unavailable.");

            harmony.Patch(sendConfig, transpiler: Patch(nameof(RouteSettingsBroadcast)));
            harmony.Patch(changeState, prefix: Patch(nameof(BeforeScan)));
            harmony.Patch(loadByIndex, prefix: Patch(nameof(BeforeLeaving)));
            harmony.Patch(AccessTools.Method(typeof(GameUtils), "QuitLevel"), prefix: Patch(nameof(BeforeLeaving)));
            harmony.Patch(AccessTools.Method(typeof(Server), "Reset"), prefix: Patch(nameof(BeforeReset)));
            Available = true;
        }

        static HarmonyMethod Patch(string name) => new HarmonyMethod(AccessTools.Method(typeof(DiyModeSync), name))
        {
            priority = Priority.First
        };

        internal bool OwnsServer() => DiyModes.IsInSession() && DiyModes.IsHost() && Server == DiyModes.LocalServer();

        internal bool Publish(SessionConfig config, Kind mode)
        {
            var connections = GetConnections();
            var users = ServerUserSystem.m_Users;
            if (connections == null || users == null || users.Count < 1 || users.Count > 4) return false;

            var byMachine = new Dictionary<User.MachineID, IOnlineMultiplayerSessionUserId>();
            for (int i = 0; i < users.Count; i++)
            {
                var user = users._items[i];
                if (user == null || user.GameState != GameState.LoadedKitchen) return false;
                if (!user.IsLocal && (user.SessionId != null || !byMachine.ContainsKey(user.Machine)))
                    byMachine[user.Machine] = user.SessionId;
            }

            var targets = new Dictionary<IOnlineMultiplayerSessionUserId, NetworkConnection>();
            foreach (var sessionId in byMachine.Values)
            {
                NetworkConnection conn;
                if (sessionId == null || !connections.TryGetValue(sessionId, out conn) ||
                    conn == null || conn is LocalLoopbackConnection)
                    return false;
                targets[sessionId] = conn;
            }

            nativeConfig = Copy(config, config.m_kind);
            recipients = targets;
            SendToRecipients(Message(config, mode));
            return true;
        }

        internal void Restore()
        {
            if (recipients != null) SendToRecipients(Message(nativeConfig, nativeConfig.m_kind));
        }

        void SendToRecipients(SessionConfigSyncMessage message)
        {
            var connections = GetConnections();
            if (connections == null) return;
            foreach (var recipient in recipients)
            {
                if (Matches(connections, recipient))
                    Server.SendMessageToClient(recipient.Key, MessageType.SessionConfigSync, message, true);
            }
        }

        bool SendSettings(SessionConfigSyncMessage original, Kind mode, bool reliable)
        {
            if (recipients == null || recipients.Count == 0) return false;
            var connections = GetConnections();
            if (connections == null) return false;

            nativeConfig = Copy(original.m_config, original.m_config.m_kind);
            var overrideMessage = Message(nativeConfig, mode);
            foreach (var item in new List<KeyValuePair<IOnlineMultiplayerSessionUserId, NetworkConnection>>(connections))
            {
                if (Matches(connections, item))
                    Server.SendMessageToClient(item.Key, MessageType.SessionConfigSync,
                        Matches(recipients, item) ? overrideMessage : original, reliable);
            }
            if (LocalConnection.GetValue(Server) != null)
                Server.SendMessageToClient(null, MessageType.SessionConfigSync, original, reliable);
            return true;
        }

        Dictionary<IOnlineMultiplayerSessionUserId, NetworkConnection> GetConnections() =>
            RemoteConnections.GetValue(Server) as Dictionary<IOnlineMultiplayerSessionUserId, NetworkConnection>;

        static bool Matches(Dictionary<IOnlineMultiplayerSessionUserId, NetworkConnection> connections,
            KeyValuePair<IOnlineMultiplayerSessionUserId, NetworkConnection> target)
        {
            NetworkConnection value;
            return connections.TryGetValue(target.Key, out value) && target.Value == value;
        }

        static SessionConfig Copy(SessionConfig source, Kind mode)
        {
            var copy = new SessionConfig();
            copy.Copy(source);
            copy.m_kind = mode;
            return copy;
        }

        static SessionConfigSyncMessage Message(SessionConfig source, Kind mode)
        {
            var message = new SessionConfigSyncMessage();
            message.Initialise(Copy(source, mode));
            return message;
        }

        static IEnumerable<CodeInstruction> RouteSettingsBroadcast(IEnumerable<CodeInstruction> instructions)
        {
            var route = AccessTools.Method(typeof(DiyModeSync), nameof(BroadcastSettings));
            bool found = false;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(Broadcast))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = route;
                    found = true;
                }
                yield return instruction;
            }
            if (!found) throw new InvalidOperationException("Native SessionConfigSync broadcast was not found.");
        }

        public static void BroadcastSettings(Server server, MessageType type, Serialisable message, bool reliable)
        {
            try
            {
                var syncMessage = message as SessionConfigSyncMessage;
                if (type == MessageType.SessionConfigSync && syncMessage != null)
                {
                    Kind mode;
                    var active = DiyModes.ActiveSync(server, out mode);
                    if (active != null && active.SendSettings(syncMessage, mode, reliable)) return;
                }
            }
            catch (Exception error)
            {
                DiyModes.ReportSyncError("DiyModeSync.BroadcastSettings", error);
            }
            server.BroadcastMessageToAll(type, message, reliable);
        }

        static void BeforeScan(GameState __0)
        {
            if (__0 != GameState.ScanNetworkEntities) return;
            try { DiyModes.SynchronizeRound(); }
            catch (Exception error)
            {
                DiyModes.ReportSyncError("DiyModeSync.BeforeScan", error);
                BeforeLeaving();
            }
        }

        static void BeforeLeaving()
        {
            try { DiyModes.NotifyLeaving(); }
            catch (Exception error) { DiyModes.ReportSyncError("DiyModeSync.BeforeLeaving", error); }
        }

        static void BeforeReset(Server __instance)
        {
            try { DiyModes.NotifyServerReset(__instance); }
            catch (Exception error) { DiyModes.ReportSyncError("DiyModeSync.BeforeReset", error); }
        }
    }
}
