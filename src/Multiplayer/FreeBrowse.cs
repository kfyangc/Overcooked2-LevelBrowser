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
#if GUEST_PREVIEW
        bool CanControlGuestView => GuestView&&(!Host||previewGuest);
#else
        bool CanControlGuestView => GuestView&&!Host;
#endif
        bool CanStartFreeBrowse => watching&&canBrowse&&guestRequest==null&&!Frozen;
        int guestMode;

        void ToggleFollow()
        {
            if (!CanControlGuestView||Frozen||!canBrowse||guestRequest!=null) return;
            if (freeBrowse) ResumeFollow();
            else
            {
                string key=Target?.Key;
                sharedFavorites=null;
                hostCollections=null;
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
            hostCollections=null;
            sharedFavorites=null;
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
            string view=ReadListView(owner)??SteamMatchmaking.GetLobbyMemberData(lobby,owner,ViewKey);
            string state=SteamMatchmaking.GetLobbyMemberData(lobby,owner,BrowseKey);
            ApplyGuestView(owner,view,state);
        }

        void ApplyGuestView(CSteamID owner,string view,string state)
        {
            canBrowse=state!=null&&state.Length==1&&state[0]>='0'&&state[0]<='2';
            if (guestReturn)
            {
                var action=HiddenGuestAction(guestPickerOpen,canBrowse,view,restoreGuest);
                if (action==HiddenAction.Leave)
                {
                    LeaveView();
                    return;
                }
                if (action!=HiddenAction.Restore||!CanReturnToBrowser()) return;
                ClearGuestReturn();
                seenView=null;
                if (freeBrowse&&canBrowse)
                {
                    var previous=panel;
                    Show();
                    if (!visible) return;
                    panel.RestoreLibrary(previous);
                }
                else freeBrowse=false;
            }
            string blocked=guestPickerOpen?"picker":!Owner?"missing-menu":!Owner.isActiveAndEnabled?"inactive-menu":
                !mapRoot&&!FrontendReady?"frontend":!canBrowse&&string.IsNullOrEmpty(view)?"no-view":
                view!=null&&view.Length>8000&&!IsListView(view)?"oversize":null;
            if (blocked!=null)
            {
                TraceLobby(owner,blocked);
                LeaveView();
                return;
            }
            latestView=view??"";
            if (canBrowse)
            {
                guestMode=state[0]-'0';
                if (freeBrowse) mode=(Kind)guestMode;
            }
            string requestData=null;
#if GUEST_PREVIEW
            if (!previewGuest)
#endif
                requestData=SteamMatchmaking.GetLobbyMemberData(lobby,owner,RequestKey);
            if (freeBrowse&&(!canBrowse||!string.IsNullOrEmpty(requestData))) ResumeFollow();
            if (freeBrowse||latestView==seenView&&visible)
            {
                TraceLobby(owner,freeBrowse?"free":"following");
                return;
            }
            if (latestView.Length==0||!Follow(latestView))
            {
                TraceLobby(owner,latestView.Length==0?"empty-view":"invalid-view");
                if (canBrowse) FollowUnavailable();
                else LeaveView();
            }
            else TraceLobby(owner,visible?"following":"show-failed");
        }

        // Answer each peer's current kitchen independently of our own cursor.
        void SyncLookups(bool refresh)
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
                string previous;
                sentAnswers.TryGetValue(peer.m_SteamID,out previous);
                if (!refresh&&previous!=null&&raw!=null&&raw.Length<=2000&&
                    previous.StartsWith(raw+"|",StringComparison.Ordinal)) continue;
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
                Publish(AnswerKey+peer.m_SteamID,response,ref previous);
                sentAnswers[peer.m_SteamID]=previous;
            }
        }
    }
}
