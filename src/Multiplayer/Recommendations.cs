using System;
using System.Collections.Generic;
using Steamworks;
using UnityEngine;

namespace LevelBrowser
{
    // Track senders by machine, not by their mutable seat numbers.
    internal sealed class Recommendations
    {
        internal readonly List<string> Keys=new List<string>();
        readonly Dictionary<string,HashSet<ulong>> senders=new Dictionary<string,HashSet<ulong>>();
        readonly Dictionary<ulong,float> next=new Dictionary<ulong,float>();

        internal bool Add(string key,ulong sender,float now)
        {
            float until;
            if (next.TryGetValue(sender,out until)&&now<until) return false;
            next[sender]=now+2;
            if (!Keys.Remove(key)) senders[key]=new HashSet<ulong>();
            senders[key].Add(sender);
            Keys.Insert(0,key);
            if (Keys.Count>40) { senders.Remove(Keys[40]); Keys.RemoveAt(40); }
            return true;
        }

        internal void Prune(Dictionary<ulong,int> seats)
        {
            foreach(var id in new List<ulong>(next.Keys))
                if (!seats.ContainsKey(id)) next.Remove(id);
            for(int i=Keys.Count-1;i>=0;i--)
            {
                var set=senders[Keys[i]];
                set.RemoveWhere(id=>!seats.ContainsKey(id));
                if (set.Count==0) { senders.Remove(Keys[i]); Keys.RemoveAt(i); }
            }
        }

        internal void Clear()
        {
            Keys.Clear();
            senders.Clear();
        }

        internal string Encode(Dictionary<ulong,int> seats)
        {
            var entries=new List<string>();
            foreach(string key in Keys)
            {
                int mask=0;
                foreach(var sender in senders[key]) mask|=1<<seats[sender];
                entries.Add(mask+"|"+key);
            }
            return string.Join(",",entries.ToArray());
        }
    }

    public sealed partial class Browser
    {
        const int TeamFilter=3;
        const string TeamKey=Channel+"team", SuggestKey=Channel+"suggest";
        Recommendations history=new Recommendations();
        readonly Dictionary<ulong,string> lastOffers=new Dictionary<ulong,string>();
        readonly List<string> suggestions=new List<string>();
        readonly Dictionary<string,int> authors=new Dictionary<string,int>();
        string lastTeam,teamHeader,teamEvent="",sentTeam;
        int teamRevision;
        bool unread;
        float suggestAfter;
        bool TeamPage => !watching&&!InDiy&&group==0&&favoriteFilter==TeamFilter;

        void ResetTeam()
        {
            history=new Recommendations();
            lastOffers.Clear();
            lastTeam=teamHeader=sentTeam=null;
            teamEvent="";
            suggestAfter=0;
            suggestions.Clear();
            authors.Clear();
            unread=false;
            teamRevision++;
            if (favoriteFilter==TeamFilter) favoriteFilter=0;
            sentLookup=null;
            sentAnswers.Clear();
        }

        Level FindKitchen(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (key.StartsWith("diy:",StringComparison.Ordinal))
            {
                if (!DiyLibrary.Installed) return null;
                if (diyCatalog==null) { diyCatalog=new DiyLibrary(); diyCatalog.Refresh(); }
                foreach (var set in diyCatalog.Sets)
                    foreach (var item in set.Items)
                        if (item.Key==key) return Level.FromKitchen(set,item);
            }
            else if (packs!=null)
                foreach(var pack in packs)
                    foreach(var level in pack.Levels)
                        if (level.Key==key) return level;
            return null;
        }

        string SuggestBlock(Level level)
        {
            if (!freeBrowse||level==null||!HasLobby) return Words.Get(Word.NotReady);
            if (Time.unscaledTime<suggestAfter) return Words.Get(Word.Sent)+" "+Mathf.CeilToInt(suggestAfter-Time.unscaledTime)+"s";
            if (!level.IsDiy) return null;
            var snapshot=RemoteCatalogSnapshot(SteamMatchmaking.GetLobbyOwner(lobby));
            var state=DiyMapPresence.Resolve(snapshot,level.DiySet.Identity,level.Kitchen.Scene).State;
            if (state==DiyPresenceState.Unreported||state==DiyPresenceState.Loading) return Words.Get(Word.Syncing);
            return state==DiyPresenceState.Missing||state==DiyPresenceState.MissingKitchen?Words.Get(Word.HostMissing):null;
        }

        void Suggest(Level level)
        {
            if (SuggestBlock(level)!=null||Host||Frozen) return;
            SteamMatchmaking.SetLobbyMemberData(lobby,SuggestKey,Guid.NewGuid().ToString("N")+"|"+level.Key);
            suggestAfter=Time.unscaledTime+2;
        }

        void ClearTeam()
        {
            if (!Host||!HasLobby) return;
            history.Clear();
            teamEvent="";
            BroadcastTeam("");
        }

        void SyncTeam(CSteamID owner)
        {
            if (!Host)
            {
                string header=SteamMatchmaking.GetLobbyMemberData(lobby,owner,TeamKey);
                if (header==teamHeader) return;
                bool loading;
                string revision;
                int count;
                if (!ParseCatalogHeader(header,out loading,out revision,out count)||loading) return;
                var data=new System.Text.StringBuilder();
                for(int i=0;i<count;i++)
                {
                    string body;
                    if (!UnframeChunk(SteamMatchmaking.GetLobbyMemberData(lobby,owner,TeamKey+i),revision,i,out body)) return;
                    data.Append(body);
                }
                string raw=data.ToString();
                int split=raw.IndexOf(';');
                if (split<0) return;
                string stamp=raw.Substring(0,split);
                ApplyTeam(raw.Substring(split+1),stamp!=teamEvent?stamp:"");
                teamEvent=stamp;
                teamHeader=header;
                return;
            }

            // ClientUserSystem may be empty while loading a kitchen.
            if (!visible||panel==null) return;
            var seats=new Dictionary<ulong,int>();
            for(int i=0;i<Players;i++)
            {
                var peer=PeerSteamId(i);
                ulong id=peer.m_SteamID;
                if (!peer.IsValid()||seats.ContainsKey(id)) continue;
                seats[id]=i;
                string offer=SteamMatchmaking.GetLobbyMemberData(lobby,peer,SuggestKey);
                string last;
                if (string.IsNullOrEmpty(offer)||(lastOffers.TryGetValue(id,out last)&&offer==last)) continue;
                lastOffers[id]=offer;
                if (preparing||offer.Length<34||offer.Length>2000||offer[32]!='|'||!SupportsPlan(peer)) continue;
                string key=offer.Substring(33);
                var level=FindKitchen(key);
                if (level==null||!history.Add(key,id,Time.unscaledTime)) continue;
                teamEvent=Guid.NewGuid().ToString("N")+i;
                panel?.NotifyTeam(level,i);
            }
            foreach(var id in new List<ulong>(lastOffers.Keys))
                if (!seats.ContainsKey(id)) lastOffers.Remove(id);
            history.Prune(seats);
            string dataToSend=history.Encode(seats);
            if (dataToSend!=lastTeam||sentTeam!=teamEvent) BroadcastTeam(dataToSend);
        }

        void BroadcastTeam(string data)
        {
            var chunks=SplitChunksUtf8(teamEvent+";"+data);
            string rev=Guid.NewGuid().ToString("N");
            for(int i=0;i<chunks.Length;i++)
                SteamMatchmaking.SetLobbyMemberData(lobby,TeamKey+i,FrameChunk(rev,i,chunks[i]));
            SteamMatchmaking.SetLobbyMemberData(lobby,TeamKey,CatalogHeader(false,rev,chunks.Length));
            ApplyTeam(data,teamEvent!=sentTeam?teamEvent:"");
            sentTeam=teamEvent;
            lastTeam=data;
        }

        void ApplyTeam(string data,string stamp)
        {
            var entries=data.Length==0?new string[0]:data.Split(',');
            if (entries.Length>40) return;
            var incoming=new Dictionary<string,int>();
            var order=new List<string>();
            foreach(var entry in entries)
            {
                int mask;
                var fields=entry.Split('|');
                if (fields.Length!=2||!int.TryParse(fields[0],out mask)||mask<=0||mask>15||
                    fields[1].Length==0||fields[1].Length>2000||incoming.ContainsKey(fields[1])) return;
                incoming.Add(fields[1],mask);
                order.Add(fields[1]);
            }
            authors.Clear();
            suggestions.Clear();
            foreach(string key in order) { authors[key]=incoming[key]; suggestions.Add(key); }
            teamRevision++;
            if (order.Count==0) unread=false;
            else if (stamp.Length==33)
            {
                int seat=stamp[32]-'0';
                if (seat>=0&&seat<4&&!LocalColumn(seat))
                {
                    unread=true;
                    if (!Host&&visible) panel?.NotifyTeam(FindKitchen(order[0]),seat);
                }
            }
            if (favoriteFilter==TeamFilter)
            {
                bool refresh=visible&&TeamPage;
                if (order.Count==0) favoriteFilter=0;
                if (refresh) RefreshFavorites();
            }
        }
    }
}
