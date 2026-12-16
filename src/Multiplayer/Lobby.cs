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
        // Keep incompatible builds on separate channels, including the guest picker.
        const string Channel = "oc2.lb.v2.";
        const string ViewKey = Channel+"view", ScoreKey = Channel+"score";
        // Partial class file order is unspecified. Keep dependent initializers together.
        static readonly Type Status = typeof(GameSession).Assembly.GetType("ConnectionStatus", true);
        static readonly FieldInfo Coordinator = AccessTools.Field(Status, "m_iOnlineMultiplayerSessionCoordinator");
        static readonly FieldInfo Room = AccessTools.Field(typeof(SteamOnlineMultiplayerSessionCoordinator), "m_lobbyId");
        readonly LevelScore[,] remote = new LevelScore[4,3];
        CSteamID lobby;
        float pollAfter;
        string sentView, sentScore, seenView, remoteKey, sentCapability;
        bool watching;
        const string PickerKey=Channel+"picker";
        bool guestPickerOpen;
        const string PickerRequestKey=Channel+"picker.request";
        void SetPicker(LaunchRequest launch)
        {
            if (!HasLobby) return;
            SteamMatchmaking.SetLobbyMemberData(lobby,PickerRequestKey,launch?.Message??"");
            SteamMatchmaking.SetLobbyMemberData(lobby,PickerKey,launch?.Key??"");
        }

        internal static bool HasOfficialLevel(List<Pack> catalog,int dlc,string key)
        {
            if (catalog==null) return false;
            return catalog.Exists(pack=>pack.Levels.Exists(level=>level.StorageId==dlc&&level.Key==key));
        }

        bool BrowserPickerActive(int dlc,string key)
        {
            if (!HasLobby) return false;
            if (string.IsNullOrEmpty(key) || !root) return false;
            if (key.StartsWith("diy:",StringComparison.Ordinal)) return dlc==15&&DiyLibrary.Installed;
            if (packs==null) ReadCatalog();
            if (!HasOfficialLevel(packs,dlc,key)) return false;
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
            if (GuestView) Close();
            freeBrowse=canBrowse=false;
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
                    lastLobbyTrace=null;
                    LeaveView();
                    guestSelection=false;
                    guestPickerOpen=guestAuto=false;
                    plan.Leave();
                    CancelPreparation();
                    sentPlan=sentRequest=guestRequest=null;
                    submitted=null;
                    for (int p=0;p<4;p++) peerSlots[p]=-1;
                    lobby = id;
                    sentView = sentScore = sentPrereq = sentCapability = null;
                    ResetDiyCatalogSync();
                    ResetTeam();
                    sentBrowse=null;
                }
                if (!HasLobby)
                {
                    TraceLobby(default(CSteamID),steam==null?"no-coordinator":"no-lobby");
                    if (preparing) SyncPlan();
                    return;
                }
                Publish(CapabilityKey, PlanCapability, ref sentCapability);
                Publish(PrereqKey, DiyLibrary.EncodeLocalVersions(DiyLibrary.LocalVersions(DisplayVersion)), ref sentPrereq);
                SyncDiyCatalog();
                var owner = SteamMatchmaking.GetLobbyOwner(id);
                if (Host)
                {
                    if (GuestView) LeaveView();
                    Publish(BrowseKey,visible&&Owner&&panel!=null?((int)EffectiveMode(Target)).ToString():"",ref sentBrowse);
                    string view = "";
                    if (visible&&Owner&&panel!=null&&(InDiy||Target?.IsDiy==true)) view=panel.DiyView();
                    else if (visible && Owner && packs!=null)
                    {
                        var selectedPins = rows.FindAll(l => !l.IsDiy && (TeamPage||pins.Contains(l.Key))).ConvertAll(l => l.Key);
                        view = (Target?.Key ?? "") + "|" + (int)EffectiveMode(Target) + "|" + packs[group].Id + "|" +
                            string.Join(",", selectedPins.ToArray()) + "|" + top + "|" + EncodeCards();
                    }
                    Publish(ViewKey,view,ref sentView);
                    TraceLobby(owner,visible?"publishing":"idle");
                }
                else ReceiveView(owner);
                SyncTeam(owner);
                SyncPlan();
                SyncLookups();
                if (!visible || Target == null)
                {
                    Publish(ScoreKey,"",ref sentScore);
                    remoteKey = null;
                    return;
                }
                var level = Target;
                string data=level.Key;
                bool survival=Survival(level);
                for(int i=0;i<3;i++) data+="|"+(LocalScore(level,i,survival)?.Encode()??"-");
                Publish(ScoreKey,data,ref sentScore);
                var users = ClientUserSystem.m_Users;
                Array.Clear(remote,0,remote.Length);
                remoteKey = level.Key;
                for (int i = 0; i < Math.Min(4, users.Count); i++)
                {
                    var peer=PeerSteamId(i);
                    if (!peer.IsValid()) continue;
                    var answer=SteamMatchmaking.GetLobbyMemberData(id,peer,AnswerKey+SteamUser.GetSteamID().m_SteamID);
                    if (!string.IsNullOrEmpty(answer)&&answer.Length<=2400&&answer.StartsWith(sentLookup+"|",StringComparison.Ordinal))
                    {
                        var values=answer.Split('|');
                        if (values.Length==4)
                        {
                            for(int slot=0;slot<3;slot++) remote[i,slot]=LevelScore.Decode(values[slot+1]);
                            continue;
                        }
                    }
                    string payload = SteamMatchmaking.GetLobbyMemberData(id,peer,ScoreKey);
                    if (string.IsNullOrEmpty(payload) || payload.Length > 1024) continue;
                    var fields = payload.Split('|');
                    if (fields.Length != 4 || fields[0] != remoteKey) continue;
                    for(int slot=0;slot<3;slot++)
                        remote[i,slot]=LevelScore.Decode(fields[slot+1]);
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
            if (!watching||!visible) ReadCatalog();
            int selected = packs.FindIndex(p => p.Id == id);
            if (selected < 0) return false;
            sharedPins = new HashSet<string>(parts[3].Split(','));
            var incoming=DecodeCards(parts[5]);
            if (incoming==null) return false;
            hostCards.Clear();
            foreach (var pair in incoming) hostCards.Add(pair.Key,pair.Value);
            revision++;
            watching = true;
            favoriteFilter=0;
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
