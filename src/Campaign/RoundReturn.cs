using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using Steamworks;
using Team17.Online;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        // Each round gets a new token. A stale lobby value must not make the
        // next round skip the stock map's save step.
        const string RoundKey=Channel+"round", SavedKey=Channel+"saved";
        string round, savedRound;
        bool guestSelection;
        GameSession directKitchen;
        bool HasLobby => lobby.IsValid() && lobby.IsLobby();

        internal static bool MatchesRoundToken(string token, string key) =>
            token!=null && key!=null && token.Length==key.Length+33 && token.StartsWith(key+"|",StringComparison.Ordinal);

        void BeginRound(Level level, int actualIndex = -1)
        {
            RememberTarget(level);
            directKitchen=level.IsDiy && DiyLibrary.Bundles!=null ? GameUtils.GetGameSession() : null;
            if (level.IsDiy)
            {
                // DIYLevel owns its save and its transition to StartScreen.
                round=savedRound=null;
                return;
            }
            int sceneIndex = actualIndex >= 0 ? actualIndex : level.Index;
            round=level.Pack.Id+":"+sceneIndex+"|"+Guid.NewGuid().ToString("N");
            savedRound=null;
            if (HasLobby) SteamMatchmaking.SetLobbyMemberData(lobby,RoundKey,round);
        }

        string ActiveRound(GameSession session)
        {
            if (!session || session.TypeSettings.Type!=GameSession.GameType.Cooperative) return null;
            string key=session.DLC+":"+session.Progress.SaveData.LastLevelEntered;
            if (Host) return MatchesRoundToken(round,key) ? round : null;
            if (!HasLobby || !guestSelection) return null;
            var token=SteamMatchmaking.GetLobbyMemberData(lobby,SteamMatchmaking.GetLobbyOwner(lobby),RoundKey);
            return MatchesRoundToken(token,key) ? token : null;
        }

        bool AllSaved()
        {
            if (round==null || savedRound!=round) return false;
            var users=ClientUserSystem.m_Users;
            for (int i=0;i<users.Count;i++)
            {
                var u=users._items[i];
                if (u.IsLocal) continue;
                if (!HasLobby || u.PlatformID==null ||
                    SteamMatchmaking.GetLobbyMemberData(lobby,u.PlatformID.m_steamId,SavedKey)!=round) return false;
            }
            return true;
        }

        bool AllModded()
        {
            var users=ClientUserSystem.m_Users;
            for (int i=0;i<users.Count;i++)
            {
                var user=users._items[i];
                if (user.IsLocal) continue;
                if (!HasLobby||user.PlatformID==null||!SupportsPlan(user.PlatformID.m_steamId)) return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(ClientFlowControllerBase),"OnGameStateChanged")]
        static class SaveOnFinish
        {
            static void Postfix(Serialisable __1,ref IEnumerator ___m_outroRoutine)
            {
                var b=instance;
                if (!b||___m_outroRoutine==null||(b.returnKey==null&&!b.guestSelection)||
                    ((GameStateMessage)__1).m_State!=GameState.RunLevelOutro) return;
                var session=GameUtils.GetGameSession();
                if (!session||session.DLC==15) return;
                if (!b.AllModded()) return;
                ___m_outroRoutine=b.CompleteRound(___m_outroRoutine);
            }
        }

        [HarmonyPatch(typeof(ClientStoryLevelFlowController),"OnGameStateChanged")]
        static class SaveOnStoryFinish
        {
            static bool Prefix(ClientStoryLevelFlowController __instance,Serialisable __1,ref bool ___m_isFinished)
            {
                var b=instance;
                if (!b||(b.returnKey==null&&!b.guestSelection)||
                    ((GameStateMessage)__1).m_State!=GameState.RunLevelOutro) return true;
                var session=GameUtils.GetGameSession();
                if (!session||session.DLC==15||!b.AllModded()) return true;
                ___m_isFinished=true;
                GameUtils.RequireManager<MultiplayerController>().StopSynchronisation();
                __instance.StartCoroutine(b.CompleteStoryOutro());
                return false;
            }
        }

        static readonly MethodInfo ClientGameState = AccessTools.Method(
            typeof(GameSession).Assembly.GetType("ClientMessenger", true), "GameState", new[] { typeof(GameState) });

        IEnumerator CompleteStoryOutro()
        {
            var save=CompleteRound(EmptyRoutine());
            while (save.MoveNext()) yield return save.Current;
            ClientGameState.Invoke(null, new object[] { GameState.RanLevelOutro });
        }

        static IEnumerator EmptyRoutine() { yield break; }

        // ClientFlowControllerBase drives this iterator before reporting
        // RanLevelOutro. Finish the local write before allowing scene changes.
        IEnumerator CompleteRound(IEnumerator original)
        {
            while (original.MoveNext()) yield return original.Current;
            var session=GameUtils.GetGameSession();
            string token=ActiveRound(session);
            if (token==null || session.SaveSlot<0 || (!Host && !session.Progress.UseSlaveSlot))
            {
                Logger.LogWarning("[Return] Save unavailable: "+(token==null?"round mismatch":"no writable slot"));
                yield break;
            }
            var manager=GameUtils.RequireManager<SaveManager>();
            while (manager.IsSaving) yield return null;
            if (!session || session!=GameUtils.GetGameSession()) yield break;
            SaveLoadResult? result=null;
            session.SaveSession(status=>{
                if (status.Status==SaveSystemStatus.SaveStatus.Complete) result=status.Result;
            });
            while (!result.HasValue && session) yield return null;
            if (result!=SaveLoadResult.Exists)
            {
                Logger.LogError("[Return] Local save failed: "+result);
                yield break;
            }
            savedRound=token;
            Logger.LogInfo("[Return] Local save confirmed before RanLevelOutro.");
            if (!Host)
            {
                if (HasLobby) SteamMatchmaking.SetLobbyMemberData(lobby,SavedKey,token);
                yield break;
            }
            float deadline=Time.realtimeSinceStartup+2f;
            while (!AllSaved() && Time.realtimeSinceStartup<deadline) yield return null;
        }

        void PrepareFrontend()
        {
            returning=true;
            mapPending=false;
            ServerGameSetup.Mode=GameMode.OnlineKitchen;
            if (ConnectionModeSwitcher.GetRequestedConnectionState()==NetConnectionState.Server)
            {
                var options=(ServerOptions)ConnectionModeSwitcher.GetAgentData();
                options.gameMode=GameMode.OnlineKitchen;
                options.visibility=OnlineMultiplayerSessionVisibility.ePrivate;
                ConnectionModeSwitcher.RequestConnectionState(NetConnectionState.Server,options);
            }
        }

        static MethodInfo LoadScene => AccessTools.Method(Messenger,"LoadLevel",
            new[]{typeof(string),typeof(GameState),typeof(bool),typeof(GameState)});

        // During the first load the active scene can still be "Loading".
        // A map or frontend transition also visits it, so verify the destination.
        internal static bool MatchesKitchenQuit(string active,string kitchen,string destination,string map)
        {
            if (string.IsNullOrEmpty(kitchen) || active==map || active=="StartScreen") return false;
            return string.Equals(active=="Loading" ? destination : active,kitchen,StringComparison.OrdinalIgnoreCase);
        }

        internal static bool PreserveMapTarget(bool visible,bool onMap,bool transitioning) =>
            visible && onMap && !transitioning;

        [HarmonyPatch(typeof(GameUtils),"QuitLevel")]
        static class QuitKitchen
        {
            static readonly FieldInfo NextScene=AccessTools.Field(typeof(LoadingScreenFlow),"s_nextScene");

            static bool Prefix()
            {
                var b=instance;
                if (!b || !Host || b.returning || b.mapPending) return true;
                // An external quit can arrive just after InMap opened the panel.
                // ExitBrowser has already closed it when the player chose Exit.
                if (PreserveMapTarget(b.visible,b.mapRoot,b.mapLaunching || b.continuation!=null))
                {
                    var target=b.Target;
                    if (target!=null)
                    {
                        b.RememberTarget(target);
                        b.Logger.LogInfo("[Return] External map quit, preserving browser selection.");
                    }
                    return true;
                }
                if (b.returnKey==null || b.round==null) return true;
                var session=GameUtils.GetGameSession();
                if (!session || b.ActiveRound(session)==null) return true;
                string active=SceneManager.GetActiveScene().name;
                string destination=active=="Loading" ? NextScene?.GetValue(null) as string : null;
                if (!MatchesKitchenQuit(active,session.LevelSettings?.SceneDirectoryVarientEntry?.SceneName,
                    destination,session.TypeSettings.WorldMapScene)) return true;
                if (!b.AllModded())
                {
                    b.mapPending=true;
                    // Quitting a mandatory intro can send the whole room to
                    // StartScreen instead. InMap clears this intent.
                    b.returning=true;
                    b.Logger.LogInfo("[Return] Mixed room quit: preserving native map transition.");
                    return true;
                }
                b.Logger.LogInfo("[Return] Kitchen quit from "+active+", restoring browser without map.");
                b.PrepareFrontend();
                LoadScene.Invoke(null,new object[]{"StartScreen",GameState.MainMenu,true,GameState.NotSet});
                return false;
            }
        }
    }
}
