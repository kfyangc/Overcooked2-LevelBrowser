using System;
using System.Collections.Generic;
using Steamworks;
using Team17.Online;
using Version=System.Version;
using UnityEngine;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    // Consent is scoped to a room and a storage namespace (all DIY sets share 15).
    internal sealed class SavePlan
    {
        readonly Dictionary<int,int> slots=new Dictionary<int,int>();
        readonly Dictionary<int,bool> approvals=new Dictionary<int,bool>();
        int previewId, previewSlot=-1;

        // Navigation can preview another save without losing consent for
        // the original one. Only an explicit submit commits the new slot.
        internal void Preview(int dlc,int slot)
        {
            if (slot<0||slot>=3) throw new ArgumentOutOfRangeException("slot");
            previewId=dlc;
            previewSlot=slot;
        }

        internal bool CancelPreview()
        {
            bool changed=previewSlot>=0;
            previewSlot=-1;
            return changed;
        }

        internal int Get(int dlc,int fallback)
        {
            int slot;
            if (!TryGet(dlc,out slot))
                slots[dlc]=slot=fallback>=0&&fallback<3?fallback:0;
            return slot;
        }

        internal void Select(int dlc,int slot)
        {
            if (slot<0||slot>=3) throw new ArgumentOutOfRangeException("slot");
            if (previewId==dlc) CancelPreview();
            int before;
            if (!slots.TryGetValue(dlc,out before)||before!=slot) approvals.Remove(dlc);
            slots[dlc]=slot;
        }

        internal void Approve(int dlc,bool empty)
        {
            if (previewId==dlc&&previewSlot>=0) Select(dlc,previewSlot);
            approvals[dlc]=empty;
        }
        internal bool Matches(int dlc,int slot,bool empty)
        {
            int selected;
            bool creating;
            return approvals.TryGetValue(dlc,out creating)&&creating==empty&&
                slots.TryGetValue(dlc,out selected)&&selected==slot;
        }
        internal void Loaded(int dlc,int slot) { Select(dlc,slot); Approve(dlc,false); }
        internal void Leave() { CancelPreview(); approvals.Clear(); }
        internal bool TryGet(int dlc,out int slot)
        {
            if (previewId==dlc&&previewSlot>=0) { slot=previewSlot; return true; }
            return slots.TryGetValue(dlc,out slot);
        }
    }

    public sealed partial class Browser
    {
        const string PlanKey="oc2.lb.plan.1", RequestKey="oc2.lb.request.1";
        readonly SavePlan plan=new SavePlan();
        readonly int[] peerSlots={-1,-1,-1,-1};
        readonly bool[] peersReady=new bool[4];
        LaunchRequest request;
        string sentRequest, sentPlan, guestRequest, submitted;
        bool preparing => request!=null;
        bool exiting;
        bool Frozen => preparing||exiting;
        bool reloadGuests;
        int waitingFor;
        int LocalSlot(int dlc)
        {
            int slot;
            return plan.TryGet(dlc,out slot)?slot:plan.Get(dlc,GameUtils.GetMetaGameProgress().GetLastSaveSlot(dlc));
        }
        bool SlotSubmitted => watching&&guestRequest!=null&&Target!=null&&Approved(Target);
        int PreviewSlot(Pack pack) => LocalSlot(pack.Id);
        bool Empty(Level l,int slot) => l.IsDiy?diyCatalog.Empty(slot):GetSlots(l.Pack).Missing[slot];
        bool Approved(Level l)
        {
            int id=l.StorageId, slot=LocalSlot(id);
            return plan.Matches(id,slot,Empty(l,slot));
        }
        bool Approve()
        {
            var l=Target;
            if (l==null||!visible||Frozen||SlotSubmitted||mapLaunching) return false;
            int dlc=l.StorageId, slot=LocalSlot(dlc);
            if (!l.IsDiy&&GetSlots(l.Pack).Saves[slot]==null&&!Empty(l,slot)) return false;
            plan.Approve(dlc,Empty(l,slot));
            revision++;
            pollAfter=0;
            return true;
        }

        static bool LocalColumn(int p)
        {
            var users=ClientUserSystem.m_Users;
            return users.Count==0?p==0:p<users.Count&&users._items[p].IsLocal;
        }

        void BeginPreparation()
        {
            var level=Target;
            if (Frozen||!Host||level==null||!Approved(level)) return;
            var next=new LaunchRequest(level.Key);
            if (!CanLaunch(level,next,true)) return;
            request=next;
            pollAfter=0;
        }

        void CancelPreparation()
        {
            request=null;
            waitingFor=0;
            exiting=false;
            pollAfter=0;
            revision++;
        }

        // Do not accept a ready value left over from another kitchen or round.
        internal static bool ReadPlan(string raw,int dlc,string token,out int slot,out bool reload)
        {
            slot=-1;
            reload=false;
            if (string.IsNullOrEmpty(raw)||raw.Length>64) return false;
            var fields=raw.Split('|');
            int n;
            if (fields.Length!=4||fields[0]!=dlc.ToString()||!int.TryParse(fields[1],out n)||
                n<0||n>2||(fields[2]!="0"&&fields[2]!="1")) return false;
            reload=fields[2]=="1";
            slot=n;
            return fields[3]==(token??"+");
        }

        bool SupportsPlan(CSteamID id)
        {
            var ver=SteamMatchmaking.GetLobbyMemberData(lobby,id,VersionKey);
            if (string.IsNullOrEmpty(ver)||ver.Length>32) return false;
            try { return new Version(ver).CompareTo(new Version(0,1,0,18))>=0; }
            catch (Exception) { return false; }
        }

        void SyncPlan()
        {
            var l=visible?Target:null;
            if (preparing&&(l==null||!Host||request.Key!=l.Key||!Approved(l))) CancelPreparation();
            waitingFor=0;
            reloadGuests=false;
            if (HasLobby)
            {
                var owner=SteamMatchmaking.GetLobbyOwner(lobby);
                if (Host) Publish(RequestKey,request?.Message??"",ref sentRequest);
                else
                {
                    var message=SteamMatchmaking.GetLobbyMemberData(lobby,owner,RequestKey);
                    guestRequest=l!=null&&watching&&LaunchRequest.Matches(message,l.Key)?message.Substring(0,32):null;
                }
                string data="";
                int dlc=l==null?0:l.StorageId;
                if (l!=null)
                {
                    int slot=LocalSlot(dlc);
                    var session=GameUtils.GetGameSession();
                    bool reload=mapRoot&&(!session||session.DLC!=dlc||session.SaveSlot!=slot);
                    data=dlc+"|"+slot+"|"+(reload?"1":"0")+"|"+(Approved(l)?(request?.Token??guestRequest??"+"):"-");
                    if (watching) submitted=SlotSubmitted?guestRequest+"|"+l.Key:null;
                }
                Publish(PlanKey,data,ref sentPlan);
                var users=ClientUserSystem.m_Users;
                for(int i=0;i<4;i++)
                {
                    peersReady[i]=false;
                    peerSlots[i]=-1;
                    if (l==null||i>=users.Count||LocalColumn(i)||users._items[i].PlatformID==null) continue;
                    var id=users._items[i].PlatformID.m_steamId;
                    var raw=SteamMatchmaking.GetLobbyMemberData(lobby,id,PlanKey);
                    bool reload;
                    peersReady[i]=ReadPlan(raw,dlc,request?.Token??guestRequest,out peerSlots[i],out reload);
                    if (!preparing) continue;
                    if (!SupportsPlan(id)) continue;
                    if (!peersReady[i]&&waitingFor==0) waitingFor=i+1;
                    reloadGuests|=reload;
                }
            }
            if (!preparing||waitingFor!=0) return;
            var ready=request;
            CancelPreparation();
            try { LaunchPrepared(ready); }
            catch (Exception error) { PanelFailed("Launch",error); }
        }
    }
}
