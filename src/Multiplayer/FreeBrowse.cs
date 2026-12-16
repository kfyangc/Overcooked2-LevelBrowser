using System;
using System.Collections.Generic;
using Steamworks;
using GameModes;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        const string BrowseKey=Channel+"browse", LookupKey=Channel+"lookup", AnswerKey=Channel+"answer.";
        string latestView,sentBrowse,sentLookup;
        readonly Dictionary<ulong,string> sentAnswers=new Dictionary<ulong,string>();
        bool freeBrowse,canBrowse;
        bool GuestView => watching||freeBrowse;
        int guestMode;

        void ToggleFollow()
        {
            if (!GuestView||Frozen||!canBrowse||guestRequest!=null||Host) return;
            if (freeBrowse) ResumeFollow();
            else
            {
                string key=Target?.Key;
                watching=false;
                freeBrowse=true;
                mode=(Kind)guestMode;
                favoriteFilter=0;
                if (!InDiy)
                {
                    int pack=group;
                    if (pack==0&&key!=null) pack=packs.FindIndex(p=>p.Levels.Exists(l=>l.Key==key));
                    SelectGroup(Math.Max(0,pack));
                    index=Math.Max(0,rows.FindIndex(l=>l.Key==key));
                    KeepVisible();
                }
                revision++;
                panel.ChangeFollow();
            }
            pollAfter=0;
        }

        void ResumeFollow()
        {
            freeBrowse=false;
            watching=true;
            favoriteFilter=0;
            panel.ChangeFollow();
            seenView=null;
            if (string.IsNullOrEmpty(latestView)||!Follow(latestView)) FollowUnavailable();
        }

        void FollowUnavailable()
        {
            if (!watching)
            {
                ReadCatalog();
                watching=true;
                sharedPins=new HashSet<string>();
            }
            if (visible) panel.LeaveDiy();
            sharedPins.Clear();
            favoriteFilter=0;
            SelectGroup(0);
            seenView=latestView;
            if (!visible) Show();
        }

        void ReceiveView(CSteamID owner)
        {
            string view=SteamMatchmaking.GetLobbyMemberData(lobby,owner,ViewKey);
            string state=SteamMatchmaking.GetLobbyMemberData(lobby,owner,BrowseKey);
            canBrowse=state!=null&&state.Length==1&&state[0]>='0'&&state[0]<='2';
            if (guestPickerOpen||!Owner||!Owner.isActiveAndEnabled||(!mapRoot&&!FrontendReady)||
                (!canBrowse&&string.IsNullOrEmpty(view))||(view!=null&&view.Length>8000))
            { LeaveView(); return; }
            latestView=view??"";
            if (canBrowse)
            {
                guestMode=state[0]-'0';
                if (freeBrowse) mode=(Kind)guestMode;
            }
            var requestData=SteamMatchmaking.GetLobbyMemberData(lobby,owner,RequestKey);
            if (freeBrowse&&(!canBrowse||!string.IsNullOrEmpty(requestData))) ResumeFollow();
            if (freeBrowse||latestView==seenView&&visible) return;
            if (latestView.Length==0||!Follow(latestView))
            {
                if (canBrowse) FollowUnavailable();
                else LeaveView();
            }
        }

        // Answer each peer's current kitchen independently of our own cursor.
        void SyncLookups()
        {
            var level=visible?Target:null;
            string query=level==null?"":(Survival(level)?"T":"S")+level.Key;
            Publish(LookupKey,query,ref sentLookup);
            if (!visible) return;
            for(int i=0;i<Players;i++)
            {
                var peer=PeerSteamId(i);
                if (!peer.IsValid()||!SupportsPlan(peer)) continue;
                string raw=SteamMatchmaking.GetLobbyMemberData(lobby,peer,LookupKey);
                string response="";
                if (!string.IsNullOrEmpty(raw)&&raw.Length<=2000&&(raw[0]=='T'||raw[0]=='S'))
                {
                    var kitchen=FindKitchen(raw.Substring(1));
                    if (kitchen!=null)
                    {
                        response=raw;
                        for(int slot=0;slot<3;slot++)
                            response+="|"+(LocalScore(kitchen,slot,raw[0]=='T')?.Encode()??"-");
                    }
                }
                string previous;
                sentAnswers.TryGetValue(peer.m_SteamID,out previous);
                Publish(AnswerKey+peer.m_SteamID,response,ref previous);
                sentAnswers[peer.m_SteamID]=previous;
            }
        }
    }
}
