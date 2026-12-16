using System;
using System.Collections.Generic;
using System.Text;
using Steamworks;
using Team17.Online;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        const string DiyCatalogHeadKey = Channel+"maps.h";
        const string DiyCatalogChunkPrefix = Channel+"maps.";
        const int DiyCatalogChunkBytes = 2000;
        const int DiyCatalogMaxChunks = 64;

        string sentCatalogSignature;
        int sentCatalogChunks;
        float nextCatalogSyncAt;

        readonly Dictionary<ulong, RemoteCatalogCache> remoteCatalogs = new Dictionary<ulong, RemoteCatalogCache>();

        sealed class RemoteCatalogCache
        {
            internal string Header;
            internal DiyCatalogSnapshot Snapshot;
        }

        // Split by UTF-8 byte budget (Steam Lobby member data limits are byte-based,
        // and CJK collection names use 3 bytes per char) without splitting surrogate pairs.
        internal static string[] SplitChunksUtf8(string payload, int maxBytes = DiyCatalogChunkBytes)
        {
            if (string.IsNullOrEmpty(payload)) return new string[0];
            if (maxBytes < 4) throw new ArgumentOutOfRangeException(nameof(maxBytes));
            var chars = payload.ToCharArray();
            var chunks = new List<string>();
            int start = 0;
            while (start < chars.Length)
            {
                int bytes = 0;
                int end = start;
                while (end < chars.Length)
                {
                    int step = char.IsHighSurrogate(chars[end]) && end + 1 < chars.Length &&
                        char.IsLowSurrogate(chars[end + 1]) ? 2 : 1;
                    int charBytes = Encoding.UTF8.GetByteCount(chars, end, step);
                    if (bytes + charBytes > maxBytes)
                    {
                        if (end == start) end += step;
                        break;
                    }
                    bytes += charBytes;
                    end += step;
                }
                chunks.Add(new string(chars, start, end - start));
                start = end;
            }
            return chunks.ToArray();
        }

        internal static string FrameChunk(string revision, int index, string body) =>
            revision + ":" + index + "|" + body;

        internal static bool UnframeChunk(string raw, string expectedRevision, int expectedIndex, out string body)
        {
            body = null;
            if (string.IsNullOrEmpty(raw)) return false;
            string prefix = expectedRevision + ":" + expectedIndex + "|";
            if (!raw.StartsWith(prefix, StringComparison.Ordinal)) return false;
            body = raw.Substring(prefix.Length);
            return true;
        }

        internal static bool ParseCatalogHeader(string raw, out bool loading, out string revision, out int chunks)
        {
            loading = false;
            revision = null;
            chunks = 0;
            if (string.IsNullOrEmpty(raw) || raw.Length > 40) return false;
            var parts = raw.Split('|');
            if (parts.Length != 3) return false;
            if (parts[0] == "L") loading = true;
            else if (parts[0] == "C") loading = false;
            else return false;
            revision = parts[1];
            return revision.Length == 32 && int.TryParse(parts[2], out chunks) &&
                chunks >= 0 && chunks <= DiyCatalogMaxChunks && (!loading || chunks == 0);
        }

        internal static string CatalogHeader(bool loading, string revision, int chunks) =>
            chunks > DiyCatalogMaxChunks ? "U" : (loading ? "L|" : "C|") + revision + "|" + chunks;

        void ResetDiyCatalogSync()
        {
            sentCatalogSignature = null;
            sentCatalogChunks = 0;
            nextCatalogSyncAt = 0;
            remoteCatalogs.Clear();
            DiyLibrary.ResetSnapshotCache();
        }

        void SyncDiyCatalog()
        {
            if (!HasLobby) return;
            float now = UnityEngine.Time.unscaledTime;
            if (now < nextCatalogSyncAt) return;
            nextCatalogSyncAt = now + 1f;
            if (remoteCatalogs.Count != 0)
            {
                var users = ClientUserSystem.m_Users;
                foreach (var id in new List<ulong>(remoteCatalogs.Keys))
                {
                    int slot = 0;
                    while (slot < users.Count && PeerSteamId(slot).m_SteamID != id) slot++;
                    if (slot == users.Count) remoteCatalogs.Remove(id);
                }
            }

            var snapshot = DiyLibrary.Installed
                ? DiyLibrary.CaptureLocalSnapshot()
                : new DiyCatalogSnapshot(false, null);
            string signature = (snapshot.Loading ? "L|" : "C|") + snapshot.Payload;
            if (signature == sentCatalogSignature) return;

            var chunks = snapshot.Loading ? new string[0] : SplitChunksUtf8(snapshot.Payload);
            // A fresh id also distinguishes a rejoining client with the same chunk count.
            string revision = Guid.NewGuid().ToString("N");
            string header = CatalogHeader(snapshot.Loading, revision, chunks.Length);
            if (header == "U")
            {
                Logger.LogWarning("[DiyCatalogSync] Local DIY catalog exceeds chunk limit: " + chunks.Length);
                chunks = new string[0];
            }

            for (int i = 0; i < chunks.Length; i++)
                SteamMatchmaking.SetLobbyMemberData(lobby, DiyCatalogChunkPrefix + i, FrameChunk(revision, i, chunks[i]));
            for (int i = chunks.Length; i < sentCatalogChunks; i++)
                SteamMatchmaking.SetLobbyMemberData(lobby, DiyCatalogChunkPrefix + i, "");
            SteamMatchmaking.SetLobbyMemberData(lobby, DiyCatalogHeadKey, header);

            sentCatalogChunks = chunks.Length;
            sentCatalogSignature = signature;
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
            if (!HasLobby || !id.IsValid()) return null;
            string header = SteamMatchmaking.GetLobbyMemberData(lobby, id, DiyCatalogHeadKey);
            if (string.IsNullOrEmpty(header) || header == "U")
            {
                remoteCatalogs.Remove(id.m_SteamID);
                return null;
            }

            RemoteCatalogCache cached;
            if (remoteCatalogs.TryGetValue(id.m_SteamID, out cached) && cached.Header == header && cached.Snapshot != null)
                return cached.Snapshot;

            bool loading;
            string rev;
            int count;
            if (!ParseCatalogHeader(header, out loading, out rev, out count)) return null;
            if (loading)
            {
                var snap = new DiyCatalogSnapshot(true, null);
                remoteCatalogs[id.m_SteamID] = new RemoteCatalogCache { Header = header, Snapshot = snap };
                return snap;
            }

            var sb = new StringBuilder();
            for (int i = 0; i < count; i++)
            {
                string part = SteamMatchmaking.GetLobbyMemberData(lobby, id, DiyCatalogChunkPrefix + i);
                string body;
                if (!UnframeChunk(part, rev, i, out body))
                    return new DiyCatalogSnapshot(true, null);
                sb.Append(body);
            }

            var decoded = DiyCatalogSnapshot.Decode(false, sb.ToString());
            if (decoded == null) return null;
            remoteCatalogs[id.m_SteamID] = new RemoteCatalogCache { Header = header, Snapshot = decoded };
            return decoded;
        }

        internal IEnumerable<Collection> RemoteOnlyCollections(DiyLibrary catalog)
        {
            if (!HasLobby) yield break;
            var localKeys = new HashSet<string>(StringComparer.Ordinal);
            if (catalog != null)
                foreach (var set in catalog.Sets)
                    if (set.Identity != null && set.Identity.IsValid) localKeys.Add(set.Identity.Key);

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var users = ClientUserSystem.m_Users;
            int count = Math.Min(4, users.Count);
            for (int p = 0; p < count; p++)
            {
                var id = PeerSteamId(p);
                var snap = RemoteCatalogSnapshot(id);
                if (snap == null || snap.Loading) continue;
                foreach (var entry in snap.Entries.Values)
                {
                    var key = entry.Identity.Key;
                    if (localKeys.Contains(key) || !seen.Add(key)) continue;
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
                var presence = DiyMapPresence.Resolve(snap, group.Identity, scene);
                string value = presence.Version;
                if (presence.State == DiyPresenceState.Missing)
                    missing = idLabel + (value = Words.Get(Word.MissingCollection));
                else if (presence.State == DiyPresenceState.MissingKitchen)
                    missing = idLabel + (value = Words.Get(Word.MissingKitchen));
                else if (presence.State == DiyPresenceState.Loading)
                    waiting = idLabel + (value = Words.Get(Word.Syncing));
                else if (presence.State == DiyPresenceState.Loaded)
                {
                    reported++;
                    if (scene == null)
                    {
                        var scenes = snap.Entries[group.Identity.Key].Scenes;
                        if (group.Items.Exists(k => !scenes.Contains(k.Scene)))
                            missing = idLabel + Words.Get(Word.MissingKitchen);
                    }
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
