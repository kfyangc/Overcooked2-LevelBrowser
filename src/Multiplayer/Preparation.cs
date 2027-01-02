using System;
using System.Collections.Generic;
using Steamworks;
using Team17.Online;
using UnityEngine;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    // Consent is scoped to a room and a storage namespace (all DIY sets share 15).
    internal sealed class SavePlan
    {
        readonly Dictionary<int,int> slots=new Dictionary<int,int>();
        readonly Dictionary<int,bool> approvals=new Dictionary<int,bool>();
        // 0.12 shares the chosen number, but each set has its own file state.
        bool diyConfirmed;
        readonly Dictionary<string,bool> diyEmpty=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);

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
            int before;
            if (!slots.TryGetValue(dlc,out before)||before!=slot)
            {
                approvals.Remove(dlc);
                if (dlc==15) ClearDiy();
            }
            slots[dlc]=slot;
        }

        internal void Approve(int dlc,int slot,bool empty)
        {
            Select(dlc,slot);
            approvals[dlc]=empty;
        }
        internal bool Matches(int dlc,int slot,bool empty)
        {
            int selected;
            bool creating;
            return approvals.TryGetValue(dlc,out creating)&&creating==empty&&
                slots.TryGetValue(dlc,out selected)&&selected==slot;
        }
        internal void Loaded(int dlc,int slot) => Approve(dlc,slot,false);
        internal void ApproveDiy(int slot,string path,bool empty)
        {
            Select(15,slot);
            diyConfirmed=true;
            // A guest of a legacy host only knows the slot number at this point.
            if (path!=null) diyEmpty[path]=empty;
        }

        internal bool MatchesDiySlot(int slot) => diyConfirmed && slots[15]==slot;

        internal bool ReadyDiy(int slot,string path,bool empty,bool readable)
        {
            if (!readable||!MatchesDiySlot(slot)) return false;
            if (diyEmpty.TryGetValue(path,out var expected)) return expected==empty;
            diyEmpty[path]=empty;
            return true;
        }

        internal bool MatchesDiy(int slot,string path,bool empty) =>
            MatchesDiySlot(slot)&&diyEmpty.TryGetValue(path,out var expected)&&expected==empty;

        void ClearDiy()
        {
            diyConfirmed=false;
            diyEmpty.Clear();
        }

        internal void Leave()
        {
            approvals.Clear();
            ClearDiy();
        }
        internal bool TryGet(int dlc,out int slot) => slots.TryGetValue(dlc,out slot);
    }

    public sealed partial class Browser
    {
        const string PlanKey=Channel+"plan", RequestKey=Channel+"request";
        const string CapabilityKey=Channel+"capability", PlanCapability="plan";
        readonly SavePlan plan=new SavePlan();
        readonly int[] peerSlots={-1,-1,-1,-1};
        readonly bool[] peersReady=new bool[4];
        LaunchRequest request;
        string sentRequest, sentPlan, guestRequest, submitted;
        bool preparing => request!=null;
        bool Frozen => preparing||panel?.PromptOpen==true;
        bool reloadGuests;
        int waitingFor;
        int LocalSlot(int dlc)
        {
            int slot;
            return plan.TryGet(dlc,out slot)?slot:plan.Get(dlc,GameUtils.GetMetaGameProgress().GetLastSaveSlot(dlc));
        }
        bool SlotSubmitted => watching&&guestRequest!=null&&Target!=null&&Approved(Target);
        int PreviewSlot(Pack pack) => LocalSlot(pack.Id);
        bool Empty(Level l,int slot) => l.IsDiy?diyCatalog.Empty(l.Kitchen,slot):GetSlots(l.Pack).Missing[slot];
        bool Readable(Level l,int slot) => l.IsDiy?diyCatalog.Readable(l.Kitchen,slot):Empty(l,slot)||GetSlots(l.Pack).Saves[slot]!=null;
        bool Approved(Level l)
        {
            int id=l.StorageId, slot=LocalSlot(id);
            // A pending picker must not acknowledge a new host request using
            // the previously confirmed slot while the guest is deciding.
            if (panel?.ChangingChef==true||panel?.ChoosingSlot==true) return false;
            if (l.IsDiy&&DiyLibrary.Bundles!=null)
                return plan.ReadyDiy(slot,diyCatalog.SaveTarget(l.Kitchen,slot),Empty(l,slot),Readable(l,slot));
            return plan.Matches(id,slot,Empty(l,slot));
        }
        bool Approve(int slot)
        {
            var l=Target;
            if (l==null||!visible||preparing||mapLaunching||slot<0||slot>=3) return false;
            int dlc=l.StorageId;
            if (!Readable(l,slot)) return false;
            if (l.IsDiy&&DiyLibrary.Bundles!=null)
                plan.ApproveDiy(slot,diyCatalog.SaveTarget(l.Kitchen,slot),Empty(l,slot));
            else plan.Approve(dlc,slot,Empty(l,slot));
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
            if (GuestView||Frozen||!Host||level==null||!Approved(level)) return;
            var roomKey=level.IsDiy?RoomKitchenKey(level.DiySet,level.Kitchen):level.Key;
            var next=new LaunchRequest(level.Key,level.Kitchen?.Scene,EffectiveMode(level),roomKey);
            if (!CanLaunch(level,next,true)) return;
            request=next;
            pollAfter=0;
        }

        void CancelPreparation()
        {
            request=null;
            waitingFor=0;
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

        bool SupportsPlan(CSteamID id) => HasLobby && id.IsValid() &&
            SteamMatchmaking.GetLobbyMemberData(lobby,id,CapabilityKey)==PlanCapability;

        void SyncPlan()
        {
            var l=visible?Target:null;
            if (preparing&&(l==null||!Host||request.Key!=l.Key||!Approved(l))) CancelPreparation();
            waitingFor=0;
            reloadGuests=false;
            if (HasLobby)
            {
                var owner=SteamMatchmaking.GetLobbyOwner(lobby);
                string guestMessage=null;
                if (Host)
                {
                    // Keep the acknowledged request alive until the native picker finishes.
                    if (pending==null)
                    {
                        string message=request?.Message??"";
                        if (message!=sentRequest) SetPicker(request);
                        Publish(RequestKey,message,ref sentRequest);
                    }
                }
                else
                {
                    guestMessage=SteamMatchmaking.GetLobbyMemberData(lobby,owner,RequestKey);
                    guestRequest=watching&&LaunchRequest.MatchesLevel(guestMessage,l)?guestMessage.Substring(0,32):null;
                }
                string data="";
                int dlc=l==null?0:l.StorageId;
                if (l!=null)
                {
                    int slot=LocalSlot(dlc);
                    var session=GameUtils.GetGameSession();
                    bool reload=mapRoot&&(!session||session.DLC!=dlc||session.SaveSlot!=slot);
                    data=dlc+"|"+slot+"|"+(reload?"1":"0")+"|"+(Approved(l)?(request?.Token??guestRequest??"+"):"-");
                    // Keep the exact acknowledged key, even when the host uses our version UID.
                    if (watching) submitted=SlotSubmitted?guestMessage:null;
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
