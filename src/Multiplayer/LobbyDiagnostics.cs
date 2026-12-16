using System;
using Steamworks;
using UnityEngine;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        string lastLobbyTrace;

        // Sample only presence for deduplication. Cursor movement changes payload lengths.
        string PeerTrace(CSteamID peer,out string lengths)
        {
            int view=SteamMatchmaking.GetLobbyMemberData(lobby,peer,ViewKey)?.Length??0;
            int browse=SteamMatchmaking.GetLobbyMemberData(lobby,peer,BrowseKey)?.Length??0;
            int versions=SteamMatchmaking.GetLobbyMemberData(lobby,peer,PrereqKey)?.Length??0;
            int catalog=SteamMatchmaking.GetLobbyMemberData(lobby,peer,DiyCatalogHeadKey)?.Length??0;
            lengths=" view="+view+" browse="+browse+" versions="+versions+" catalogHeader="+catalog;
            return (view>0?"V":"-")+(browse>0?"B":"-")+(versions>0?"P":"-")+(catalog>0?"C":"-");
        }

        void TraceLobby(CSteamID owner,string stage)
        {
            try
            {
                string state="stage="+stage;
                string lengths="";
                if (HasLobby)
                {
                    var local=SteamUser.GetSteamID();
                    state+=" host="+Host+" players="+Players+" members="+SteamMatchmaking.GetNumLobbyMembers(lobby)+
                        " ownerLocal="+(owner==local)+" owner="+(owner.IsValid()?PeerTrace(owner,out lengths):"invalid");
                    string ignored;
                    if (owner!=local) state+=" local="+PeerTrace(local,out ignored);
                    for (int i=0;i<Players;i++)
                    {
                        var peer=PeerSteamId(i);
                        if (!peer.IsValid()) continue;
                        state+=" p"+(i+1)+"="+(peer==owner?"owner":PeerTrace(peer,out ignored));
                    }
                    if (Host) state+=" sent="+(!string.IsNullOrEmpty(sentView))+" catalogBytes="+(localCatalog.Packet?.Length??0);
                    if (stage=="frontend")
                        state+=" flowRoot="+(T17FrontendFlow.Instance && T17FrontendFlow.Instance.m_Rootmenu==root)+
                            " loading="+LoadingScreenFlow.IsLoading+" shownNow="+(rootShown==Time.frameCount)+
                            " user="+(root.CurrentGamepadUser!=null)+" events="+(root.CachedEventSystem!=null);
                }
                if (state==lastLobbyTrace) return;
                lastLobbyTrace=state;
                Logger.LogInfo("[LobbyDiag] "+state+lengths);
            }
            catch (Exception error)
            {
                // A probe failure must never close the browser or delay the next poll.
                if (lastLobbyTrace=="probe-error") return;
                lastLobbyTrace="probe-error";
                Logger.LogWarning("[LobbyDiag] probe-error "+error.GetType().Name);
            }
        }
    }
}
