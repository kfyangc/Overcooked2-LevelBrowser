using System;
using System.Collections.Generic;
using System.Reflection;
using GameModes;
using HarmonyLib;
using Steamworks;
using Team17.Online;
using UnityEngine;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        const string ViewKey = "oc2.lb.view.2", ScoreKey = "oc2.lb.score.1";
        // Partial class file order is unspecified. Keep dependent initializers together.
        static readonly Type Status = typeof(GameSession).Assembly.GetType("ConnectionStatus", true);
        static readonly FieldInfo Coordinator = AccessTools.Field(Status, "m_iOnlineMultiplayerSessionCoordinator");
        static readonly FieldInfo Room = AccessTools.Field(typeof(SteamOnlineMultiplayerSessionCoordinator), "m_lobbyId");
        readonly string[,] remote = new string[4,3];
        CSteamID lobby;
        float pollAfter;
        string sentView, sentScore, seenView, remoteKey;
        bool watching;
        const string PickerKey="oc2.lb.picker.2";
        bool guestPickerOpen;
        void SetPicker(string value)
        {
            if (HasLobby) SteamMatchmaking.SetLobbyMemberData(lobby,PickerKey,value);
        }

        bool BrowserPickerActive(int dlc)
        {
            if (!HasLobby) return false;
            var key=SteamMatchmaking.GetLobbyMemberData(lobby,SteamMatchmaking.GetLobbyOwner(lobby),PickerKey);
            if (string.IsNullOrEmpty(key) || !root) return false;
            if (key.StartsWith("diy:",StringComparison.Ordinal)) return dlc==15&&DiyLibrary.Installed;
            if (packs==null)
            {
                Words.Refresh();
                packs=Pack.Read(T17FrontendFlow.Instance);
                packs.Insert(0,new Pack { Id=-2,Name=Words.Get(1) });
            }
            if (!packs.Exists(pack=>pack.Id==dlc&&pack.Levels.Exists(level=>level.Key==key))) return false;
            if (!mapTemplate)
            {
                try { FrontendOptions(); }
                catch (Exception error)
                {
                    Logger.LogError("[Picker] Cannot cache the guest map menu: "+error);
                    return false;
                }
            }
            return true;
        }
        HashSet<string> sharedPins;
        HashSet<string> ActivePins => watching ? sharedPins : pins;

        void Publish(string key, string value, ref string previous)
        {
            if (previous == value) return;
            SteamMatchmaking.SetLobbyMemberData(lobby, key, value);
            previous = value;
        }

        void LeaveView()
        {
            if (watching) Close();
            watching = false;
            guestRequest=null;
            seenView = remoteKey = null;
        }

        void Poll()
        {
            if (Time.unscaledTime < pollAfter) return;
            pollAfter = Time.unscaledTime + .25f;
            try
            {
                var steam = Coordinator.GetValue(null) as SteamOnlineMultiplayerSessionCoordinator;
                var id = steam == null ? default(CSteamID) : (CSteamID)Room.GetValue(steam);
                if (id != lobby)
                {
                    LeaveView();
                    guestSelection=false;
                    guestPickerOpen=guestAuto=false;
                    plan.Leave();
                    CancelPreparation();
                    sentPlan=sentRequest=guestRequest=null;
                    submittedKey=null;
                    for (int p=0;p<4;p++) peerSlots[p]=-1;
                    lobby = id;
                    sentView = sentScore = sentVersion = null;
                }
                if (!HasLobby) { if (preparing) SyncPlan(); return; }
                Publish(VersionKey,Info.Metadata.Version.ToString(),ref sentVersion);
                var owner = SteamMatchmaking.GetLobbyOwner(id);
                if (Host)
                {
                    if (watching) LeaveView();
                    string view = "";
                    if (visible&&Owner&&panel!=null&&(InDiy||SelectedRow?.IsDiy==true)) view=panel.DiyView();
                    else if (visible && Owner && packs!=null)
                    {
                        var selectedPins = rows.FindAll(l => !l.IsDiy && pins.Contains(l.Key)).ConvertAll(l => l.Key);
                        view = (Current?.Key ?? "") + "|" + (int)mode + "|" + packs[group].Id + "|" +
                            string.Join(",", selectedPins.ToArray()) + "|" + top + "|" + EncodeCards();
                    }
                    Publish(ViewKey,view,ref sentView);
                }
                else
                {
                    string view = SteamMatchmaking.GetLobbyMemberData(id,owner,ViewKey);
                    if (guestPickerOpen || !Owner || !Owner.isActiveAndEnabled || (!mapRoot && !FrontendReady) ||
                        string.IsNullOrEmpty(view) || view.Length > 8000)
                        LeaveView();
                    else if (view != seenView && !Follow(view)) LeaveView();
                }
                SyncPlan();
                if (!visible || Target == null)
                {
                    Publish(ScoreKey,"",ref sentScore);
                    remoteKey = null;
                    return;
                }
                var level = Target;
                var slots = level.IsDiy?null:GetSlots(level.Pack);
                string data = level.Key;
                for (int i = 0; i < 3; i++)
                {
                    if (level.IsDiy)
                    {
                        string cell=diyCatalog.LocalResults(level.Kitchen)[i];
                        data+=cell==null?"|-":"|"+cell.Split('\n')[0]+","+diyCatalog.Stars(level.Kitchen,i);
                        continue;
                    }
                    var record = slots.Saves[i]?.GetLevelProgress(level.Index);
                    data += record == null || record.HighScore < 0 || record.HighScore == GameProgress.GameProgressData.LevelProgress.InvalidScore ? "|-" : "|" + record.HighScore + "," + record.ScoreStars;
                }
                Publish(ScoreKey,data,ref sentScore);
                var users = ClientUserSystem.m_Users;
                Array.Clear(remote,0,remote.Length);
                remoteKey = level.Key;
                for (int i = 0; i < Math.Min(4, users.Count); i++)
                {
                    var user = users._items[i];
                    if (user.IsLocal || user.PlatformID == null) continue;
                    string payload = SteamMatchmaking.GetLobbyMemberData(id,user.PlatformID.m_steamId,ScoreKey);
                    if (string.IsNullOrEmpty(payload) || payload.Length > 1024) continue;
                    var fields = payload.Split('|');
                    if (fields.Length != 4 || fields[0] != remoteKey) continue;
                    for (int slot = 0; slot < 3; slot++)
                    {
                        var pair = fields[slot+1].Split(',');
                        int score, stars;
                        if (pair.Length == 2 && int.TryParse(pair[0],out score) && score >= 0 && score <= GameProgress.GameProgressData.LevelProgress.MaxScore &&
                            int.TryParse(pair[1],out stars) && stars >= 0 && stars <= 4)
                            remote[i,slot] = score + "\n" + new string('★',stars);
                    }
                }
            }
            catch (Exception error)
            {
                if (preparing) { CancelPreparation(); PanelFailed("Preparation",error); }
                LeaveView();
                Logger.LogWarning(error);
                pollAfter = Time.unscaledTime + 10;
            }
        }

        string EncodeCards()
        {
            var cards = new List<string>();
            foreach (var level in rows)
            {
                if (level.IsDiy) continue;
                var state = Card(level);
                int flags = state.Stars + (state.Locked ? 8 : 0) + (state.Owned ? 16 : 0);
                cards.Add(level.Key+":"+state.Slot+":"+state.Total+":"+flags);
            }
            return string.Join(",",cards.ToArray());
        }

        static Dictionary<string,CardState> DecodeCards(string value)
        {
            var incoming = new Dictionary<string,CardState>();
            if (value.Length==0) return incoming;
            foreach (var entry in value.Split(','))
            {
                var fields = entry.Split(':');
                int slot,total,flags,dlc,index;
                if (fields.Length!=5 || !int.TryParse(fields[0],out dlc) || !int.TryParse(fields[1],out index) ||
                    index<0 || !int.TryParse(fields[2],out slot) || slot<0 || slot>2 ||
                    !int.TryParse(fields[3],out total) || total<0 || total>65535 ||
                    !int.TryParse(fields[4],out flags) || flags<0 || flags>31 || (flags&7)>4) return null;
                string key=dlc+":"+index;
                if (incoming.ContainsKey(key)) return null;
                incoming[key]=new CardState {
                    Slot=slot,Total=total,Stars=flags&7,Locked=(flags&8)!=0,Owned=(flags&16)!=0
                };
            }
            return incoming;
        }

        bool Follow(string view)
        {
            if (view.StartsWith("D|",StringComparison.Ordinal)||view.StartsWith("C|",StringComparison.Ordinal))
                return FollowDiy(view);
            if (visible&&InDiy) panel.LeaveDiy();
            var parts = view.Split('|');
            int kind, id, scroll;
            if (parts.Length != 6 || !int.TryParse(parts[1],out kind) || kind < 0 || kind > 2 ||
                !int.TryParse(parts[2],out id) || !int.TryParse(parts[4],out scroll)) return false;
            if (!watching)
            {
                Words.Refresh();
                if (!mapRoot)
                {
                    packs = Pack.Read(T17FrontendFlow.Instance);
                    packs.Insert(0,new Pack { Id = -2, Name = Words.Get(1) });
                }
                progress.Clear();
            }
            int selected = packs.FindIndex(p => p.Id == id);
            if (selected < 0) return false;
            sharedPins = new HashSet<string>(parts[3].Split(','));
            var incoming=DecodeCards(parts[5]);
            if (incoming==null) return false;
            hostCards.Clear();
            foreach (var pair in incoming) hostCards.Add(pair.Key,pair.Value);
            revision++;
            watching = true;
            SelectGroup(selected);
            index = rows.FindIndex(l => l.Key == parts[0]);
            if (index < 0 && rows.Count==0 && parts[0].Length==0) index=0;
            if (index < 0 || rows.Exists(l=>!hostCards.ContainsKey(l.Key))) return false;
            mode = (Kind)kind;
            top = Mathf.Clamp(scroll,0,LastTop);
            if (group==0) KeepVisible();
            seenView = view;
            if (!visible) Show();
            return true;
        }
    }
}
