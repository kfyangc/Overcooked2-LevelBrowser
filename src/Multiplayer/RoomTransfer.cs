using System;
using System.Collections.Generic;
using System.Text;
using Steamworks;
using UnityEngine;

namespace LevelBrowser
{
    // Each revision belongs to one publisher and one lobby lifetime. Requests
    // contain just the advertised token. A reply adds '|' and a UTF-8 payload.
    internal sealed class RoomDocument
    {
        internal const int MaxBytes=256*1024;
        internal const int TokenSize=33;
        static readonly Encoding Utf8=new UTF8Encoding(false,true);
        internal string Token;
        internal byte[] Packet;
        internal bool Complete;
        internal float Started,NextRequest;

        internal static bool Valid(string token,char kind)
        {
            if (token==null||token.Length!=TokenSize||token[0]!=kind) return false;
            for (int i=1;i<TokenSize;i++)
                if (!(token[i]>='0'&&token[i]<='9'||token[i]>='a'&&token[i]<='f')) return false;
            return true;
        }

        internal void Set(char kind,string data)
        {
            Token=kind+Guid.NewGuid().ToString("N");
            Packet=Encode(data);
            if (Packet==null) Token="U";
        }

        // The same revision can be requested by peers using different catalog keys.
        internal byte[] Encode(string data)
        {
            if (data==null||Token==null||Token.Length!=TokenSize||Utf8.GetByteCount(data)>MaxBytes) return null;
            return Utf8.GetBytes(Token+"|"+data);
        }

        internal bool Observe(string token,float now)
        {
            if (Token==token) return false;
            Token=token;
            Complete=false;
            Started=NextRequest=now;
            return true;
        }

        internal byte[] Request(float now)
        {
            if (Complete||now<NextRequest||Token==null||Token.Length!=TokenSize) return null;
            NextRequest=now+(now-Started<6f?2f:10f);
            return Encoding.ASCII.GetBytes(Token);
        }

        internal static bool Matches(byte[] bytes,int size,string token)
        {
            if (size<TokenSize||size>bytes.Length||size>MaxBytes+TokenSize+1||
                token==null||token.Length!=TokenSize) return false;
            for (int i=0;i<TokenSize;i++) if (bytes[i]!=token[i]) return false;
            return true;
        }

        internal string Read(byte[] bytes,int size)
        {
            if (Complete||size<=TokenSize||!Matches(bytes,size,Token)||bytes[TokenSize]!='|') return null;
            try { return Utf8.GetString(bytes,TokenSize+1,size-TokenSize-1); }
            catch (DecoderFallbackException) { return null; }
        }
    }

    public sealed partial class Browser
    {
        const int TransferChannel=24177;
        const string DiyCatalogHeadKey=Channel+"catalog.p1", TeamKey=Channel+"team.p1";
        readonly RoomDocument localCatalog=new RoomDocument(), localTeam=new RoomDocument();
        readonly byte[] transferBuffer=new byte[1024*1024];
        readonly Dictionary<ulong,TransferPeer> transferPeers=new Dictionary<ulong,TransferPeer>();
        float nextTransferWarning;

        sealed class TransferPeer
        {
            internal readonly RoomDocument Catalog=new RoomDocument(), Team=new RoomDocument(), HostList=new RoomDocument();
            internal string ListData;
            internal DiyCatalogSnapshot Snapshot;
            internal float NextCatalogReply,NextTeamReply,NextListReply;
        }

        void Advertise(RoomDocument doc,char kind,string data)
        {
            doc.Set(kind,data);
            if (doc.Packet==null) Logger.LogWarning("[RoomTransfer] Too large: "+kind);
            SteamMatchmaking.SetLobbyMemberData(lobby,kind=='C'?DiyCatalogHeadKey:TeamKey,doc.Token);
        }

        static void SendDocument(CSteamID id,byte[] packet)
        {
            if (packet!=null)
                SteamNetworking.SendP2PPacket(id,packet,(uint)packet.Length,EP2PSend.k_EP2PSendReliable,TransferChannel);
        }

        void RequestDocuments(CSteamID owner,float now)
        {
            var present=new HashSet<ulong>();
            var self=SteamUser.GetSteamID();
            int count=SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i=0;i<count;i++)
            {
                var id=SteamMatchmaking.GetLobbyMemberByIndex(lobby,i);
                if (!id.IsValid()||id==self) continue;
                string token=SteamMatchmaking.GetLobbyMemberData(lobby,id,DiyCatalogHeadKey);
                if (!RoomDocument.Valid(token,'C')&&token!="L"&&token!="U") continue;
                present.Add(id.m_SteamID);
                TransferPeer peer;
                if (!transferPeers.TryGetValue(id.m_SteamID,out peer))
                    transferPeers.Add(id.m_SteamID,peer=new TransferPeer());
                if (peer.Catalog.Observe(token,now)) peer.Snapshot=null;
                SendDocument(id,peer.Catalog.Request(now));
                string team=id==owner?SteamMatchmaking.GetLobbyMemberData(lobby,id,TeamKey):null;
                peer.Team.Observe(RoomDocument.Valid(team,'T')?team:null,now);
                SendDocument(id,peer.Team.Request(now));
                string hostList=id==owner?ListToken(SteamMatchmaking.GetLobbyMemberData(lobby,id,ListViewKey)):null;
                if (peer.HostList.Observe(hostList,now)) peer.ListData=null;
                SendDocument(id,peer.HostList.Request(now));
            }
            foreach (ulong id in new List<ulong>(transferPeers.Keys))
                if (!present.Contains(id)) transferPeers.Remove(id);
        }

        void ReceiveDocuments(CSteamID owner,float now)
        {
            var self=SteamUser.GetSteamID();
            uint size;
            for (int i=0;i<16&&SteamNetworking.IsP2PPacketAvailable(out size,TransferChannel);i++)
            {
                CSteamID id;
                if (!SteamNetworking.ReadP2PPacket(transferBuffer,(uint)transferBuffer.Length,out size,out id,TransferChannel)) break;
                TransferPeer peer;
                if (!transferPeers.TryGetValue(id.m_SteamID,out peer)||size<RoomDocument.TokenSize) continue;
                bool team=transferBuffer[0]=='T';
                bool hostList=transferBuffer[0]=='F';
                if (size==RoomDocument.TokenSize)
                {
                    var doc=hostList?localList:team?localTeam:localCatalog;
                    if (((team||hostList)&&owner!=self)||!RoomDocument.Matches(transferBuffer,RoomDocument.TokenSize,doc.Token)) continue;
                    if (now<(hostList?peer.NextListReply:team?peer.NextTeamReply:peer.NextCatalogReply)) continue;
                    if (hostList) peer.NextListReply=now+.25f;
                    else if (team) peer.NextTeamReply=now+.25f;
                    else peer.NextCatalogReply=now+1f;
                    SendDocument(id,doc==localCatalog?CatalogReply(RemotePrereqVersions(id)?[DiyLibrary.FastInitRow]):doc.Packet);
                    continue;
                }
                if ((team||hostList)&&id!=owner) continue;
                var incoming=hostList?peer.HostList:team?peer.Team:peer.Catalog;
                string data=incoming.Read(transferBuffer,(int)size);
                if (data==null) continue;
                if (hostList) peer.ListData=data;
                else if (team)
                {
                    int split=data.IndexOf(';');
                    if (split!=0&&split!=33) continue;
                    string stamp=data.Substring(0,split);
                    ApplyTeam(data.Substring(split+1),stamp!=teamEvent?stamp:"");
                    teamEvent=stamp;
                }
                else
                {
                    peer.Snapshot=DiyCatalogSnapshot.Decode(false,data);
                    if (peer.Snapshot==null) continue;
                }
                incoming.Complete=true;
                Logger.LogInfo("[RoomTransfer] Received "+(hostList?"host list":team?"picks":"catalog")+" bytes="+size);
            }
        }

        void SyncDocuments(CSteamID owner)
        {
            float now=Time.unscaledTime;
            try
            {
                SyncDiyCatalog();
                SyncTeam();
                RequestDocuments(owner,now);
                ReceiveDocuments(owner,now);
            }
            catch (Exception error)
            {
                // The main lobby poll must continue to render and follow a view.
                if (now<nextTransferWarning) return;
                nextTransferWarning=now+10f;
                Logger.LogWarning("[RoomTransfer] "+error.GetType().Name);
            }
        }
    }
}
