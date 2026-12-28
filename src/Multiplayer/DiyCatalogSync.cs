using System;
using System.Collections.Generic;
using Steamworks;
using Team17.Online;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        string sentCatalogSignature,sentVersionCatalog;
        byte[] versionCatalogPacket;
        float nextCatalogSyncAt;
        static readonly DiyCatalogSnapshot WaitingCatalog=new DiyCatalogSnapshot(true,null);

        void ResetDiyCatalogSync()
        {
            sentCatalogSignature=sentVersionCatalog=null;
            versionCatalogPacket=null;
            nextCatalogSyncAt=0;
            transferPeers.Clear();
            localCatalog.Token=localTeam.Token=null;
            localCatalog.Packet=localTeam.Packet=null;
            DiyLibrary.ResetSnapshotCache();
        }

        void SyncDiyCatalog()
        {
            float now=UnityEngine.Time.unscaledTime;
            if (now<nextCatalogSyncAt) return;
            nextCatalogSyncAt=now+1f;
            var snapshot=DiyLibrary.Installed?DiyLibrary.CaptureLocalSnapshot():new DiyCatalogSnapshot(false,null);
            string signature=snapshot.Loading?null:snapshot.Payload;
            if (localCatalog.Token!=null&&signature==sentCatalogSignature&&snapshot.VersionPayload==sentVersionCatalog) return;
            if (snapshot.Loading)
            {
                localCatalog.Token="L";
                localCatalog.Packet=null;
                SteamMatchmaking.SetLobbyMemberData(lobby,DiyCatalogHeadKey,"L");
            }
            else Advertise(localCatalog,'C',snapshot.Payload);
            sentCatalogSignature=signature;
            sentVersionCatalog=snapshot.VersionPayload;
            versionCatalogPacket=localCatalog.Encode(sentVersionCatalog);
        }

        // Before FastInit 1.10.3 the cached LevelSetInfoSO only carried uid, not baseUID.
        internal static bool NeedsVersionUid(string fastInit)
        {
            if (string.IsNullOrEmpty(fastInit)) return false;
            var parts=fastInit.Split('.');
            int major,minor,patch=0;
            if (parts.Length<2||!int.TryParse(parts[0],out major)||!int.TryParse(parts[1],out minor)||
                (parts.Length>2&&!int.TryParse(parts[2],out patch))) return false;
            return major==1&&(minor<10||minor==10&&patch<3);
        }

        byte[] CatalogReply(string fastInit)
        {
            if (versionCatalogPacket!=null&&NeedsVersionUid(fastInit))
                return versionCatalogPacket;
            return localCatalog.Packet;
        }

        // The cursor and save request are shared by the room. Use an alias only if a
        // received catalog actually lists this scene under it. Freeze it for the round.
        string RoomKitchenKey(Collection set,Kitchen kitchen)
        {
            if (request!=null&&request.Key==kitchen.Key) return request.RoomKey;
            if (kitchen.VersionKey!=null)
                foreach (var peer in transferPeers.Values)
                {
                    var entry=peer.Snapshot?.Find(set.Identity,kitchen.Scene,set);
                    if (entry!=null&&entry.Identity.Key==set.Identity.VersionUid&&entry.Scenes.Contains(kitchen.Scene))
                        return kitchen.VersionKey;
                }
            return kitchen.Key;
        }

        CSteamID PeerSteamId(int slot)
        {
            var users = ClientUserSystem.m_Users;
            if (slot < 0 || slot >= users.Count) return default(CSteamID);
            var user = users._items[slot];
            if (user == null || user.IsLocal) return default(CSteamID);
            for (int i = 0; i < users.Count; i++)
            {
                var other = users._items[i];
                if (other == null || other.IsLocal || !other.Machine.Equals(user.Machine) || other.PlatformID == null) continue;
                var id = other.PlatformID.m_steamId;
                if (id.IsValid()) return id;
            }
            return default(CSteamID);
        }

        DiyCatalogSnapshot RemoteCatalogSnapshot(CSteamID id)
        {
            TransferPeer peer;
            if (!HasLobby||!id.IsValid()||!transferPeers.TryGetValue(id.m_SteamID,out peer)) return null;
            if (peer.Snapshot!=null) return peer.Snapshot;
            if (peer.Catalog.Token=="U") return null;
            return UnityEngine.Time.unscaledTime-peer.Catalog.Started<6f?WaitingCatalog:null;
        }

        internal IEnumerable<Collection> RemoteOnlyCollections(DiyLibrary catalog)
        {
            if (!HasLobby) yield break;
            var seen = new List<DiyCatalogEntry>();
            var users = ClientUserSystem.m_Users;
            int count = Math.Min(4, users.Count);
            for (int p = 0; p < count; p++)
            {
                var id = PeerSteamId(p);
                var snap = RemoteCatalogSnapshot(id);
                if (snap == null || snap.Loading) continue;
                foreach (var entry in snap.Entries)
                {
                    if (catalog!=null&&catalog.Sets.Exists(entry.Matches)) continue;
                    if (seen.Exists(e=>e.Identity.Key==entry.Identity.Key&&e.Scenes.Overlaps(entry.Scenes))) continue;
                    seen.Add(entry);
                    string zh = entry.Identity.ChineseName, en = entry.Identity.EnglishName;
                    yield return new Collection
                    {
                        Identity = entry.Identity,
                        Version = "",
                        Chinese = zh,
                        English = en,
                        Name = DiyLibrary.DisplayName(zh, en),
                        Author = entry.Identity.Author
                    };
                }
            }
        }

        internal Report CheckDiyCollection(Collection group, int remoteCount, string scene = null)
        {
            if (remoteCount == 0)
                return new Report { Status = Words.Get(Word.FilterLocal), Details = "1P   " + group.Version };

            var users = ClientUserSystem.m_Users;
            int count = Math.Min(4, users.Count);
            int reported = 0, observed = 0;
            var details = new List<string>();
            string missing = null, mismatch = null, waiting = null;

            for (int p = 0; p < count; p++)
            {
                string idLabel = (p + 1) + "P  ";
                if (LocalColumn(p))
                {
                    details.Add(idLabel + (group.Items.Count == 0 ? Words.Get(Word.Missing) : group.Version));
                    continue;
                }
                observed++;
                var snap = RemoteCatalogSnapshot(PeerSteamId(p));
                var presence = DiyMapPresence.ForCollection(snap, group, scene);
                string value = presence.Version;
                if (presence.State == DiyPresenceState.Missing)
                    missing = idLabel + (value = Words.Get(Word.MissingCollection));
                else if (presence.State == DiyPresenceState.MissingKitchen)
                {
                    if (value.Length==0) value=Words.Get(Word.MissingKitchen);
                    missing=idLabel+Words.Get(Word.MissingKitchen);
                }
                else if (presence.State == DiyPresenceState.Loading)
                    waiting = idLabel + (value = Words.Get(Word.Syncing));
                else if (presence.State == DiyPresenceState.Loaded)
                {
                    reported++;
                    if (presence.Version != group.Version || presence.Version.Length == 0)
                        mismatch = idLabel + Words.Get(Word.VersionMismatch);
                }
                else if (presence.State == DiyPresenceState.MultipleVersions || presence.State == DiyPresenceState.VersionUnknown)
                    mismatch = idLabel + (value = Words.Get(Word.CheckVersion));
                else
                    value = Words.Get(Word.Unknown);
                details.Add(idLabel + value);
            }

            bool blocked = missing != null || waiting != null;
            int filter = Category(Math.Max(remoteCount, observed), reported, missing != null, mismatch != null, waiting != null);
            bool warn = filter != 1;
            return new Report
            {
                Blocked = blocked,
                Warn = warn,
                Details = string.Join("\n", details.ToArray()),
                Filter = filter,
                Status = missing ?? waiting ?? mismatch ?? (blocked ? Words.Get(Word.NotReady) :
                    warn ? Words.Get(Word.FilterUnverified) : Words.Get(Word.FilterReady))
            };
        }
    }
}
