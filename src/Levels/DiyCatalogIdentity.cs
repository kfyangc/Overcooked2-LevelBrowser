using System;
using System.Collections.Generic;
using System.Text;

namespace LevelBrowser
{
    internal enum DiyPresenceState
    {
        Unreported,
        Loading,
        Missing,
        MissingKitchen,
        MultipleVersions,
        VersionUnknown,
        Loaded
    }

    internal sealed class DiyMapIdentity : IEquatable<DiyMapIdentity>
    {
        internal readonly string ChineseName;
        internal readonly string EnglishName;
        internal readonly string Author;
        internal readonly string Key;
        internal readonly string VersionUid;

        internal bool IsValid => !string.IsNullOrEmpty(Key);

        internal DiyMapIdentity(string chineseName, string englishName, string author, string baseUid, string uid)
        {
            ChineseName = chineseName ?? "";
            EnglishName = englishName ?? "";
            Author = author ?? "";
            if (!string.IsNullOrEmpty(baseUid)&&uid!=baseUid) VersionUid=uid;
            // Preserve the exact package string already used for pins and kitchen keys.
            Key = !string.IsNullOrEmpty(baseUid) ? baseUid : !string.IsNullOrEmpty(uid) ? uid :
                EnglishName.Length + ChineseName.Length == 0 ? "" : EnglishName + "\n" + ChineseName + "\n" + Author;
        }

        public bool Equals(DiyMapIdentity other) =>
            other != null && string.Equals(Key, other.Key, StringComparison.Ordinal);

        public override bool Equals(object obj) => Equals(obj as DiyMapIdentity);

        public override int GetHashCode() => Key.GetHashCode();
    }

    internal sealed class DiyCatalogEntry
    {
        internal readonly DiyMapIdentity Identity;
        internal readonly HashSet<string> Scenes = new HashSet<string>(StringComparer.Ordinal);
        internal readonly List<string> Versions = new List<string>();

        internal DiyCatalogEntry(DiyMapIdentity identity)
        {
            Identity = identity;
        }

        internal void AddVersion(string version)
        {
            string trimmed = version == null ? string.Empty : version.Trim();
            if (!Versions.Contains(trimmed)) Versions.Add(trimmed);
            Versions.Sort(StringComparer.Ordinal);
        }
    }

    internal sealed class DiyCatalogSnapshot
    {
        internal readonly bool Loading;
        internal readonly Dictionary<string, DiyCatalogEntry> Entries =
            new Dictionary<string, DiyCatalogEntry>(StringComparer.Ordinal);
        internal readonly string Payload;

        internal DiyCatalogSnapshot(bool loading, IEnumerable<DiyCatalogEntry> entries)
        {
            Loading = loading;
            var ordered = new List<DiyCatalogEntry>();
            if (entries != null)
            {
                foreach (var entry in entries)
                {
                    if (entry?.Identity == null || !entry.Identity.IsValid) continue;
                    DiyCatalogEntry existing;
                    if (!Entries.TryGetValue(entry.Identity.Key, out existing))
                    {
                        existing = new DiyCatalogEntry(entry.Identity);
                        Entries[entry.Identity.Key] = existing;
                        ordered.Add(existing);
                    }
                    existing.Scenes.UnionWith(entry.Scenes);
                    foreach (var v in entry.Versions) existing.AddVersion(v);
                }
            }
            ordered.Sort((a, b) => string.CompareOrdinal(a.Identity.Key, b.Identity.Key));
            Payload = EncodeEntries(ordered);
        }

        internal bool TryGet(DiyMapIdentity identity, out DiyCatalogEntry entry)
        {
            entry = null;
            return identity != null && identity.IsValid && Entries.TryGetValue(identity.Key, out entry);
        }

        static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            var sb = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '\\') sb.Append("\\\\");
                else if (c == '\t') sb.Append("\\t");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == ',') sb.Append("\\c");
                else sb.Append(c);
            }
            return sb.ToString();
        }

        static string Unescape(string value)
        {
            if (string.IsNullOrEmpty(value) || value.IndexOf('\\') < 0) return value ?? "";
            var sb = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '\\' && i + 1 < value.Length)
                {
                    char next = value[++i];
                    if (next == 't') sb.Append('\t');
                    else if (next == 'n') sb.Append('\n');
                    else if (next == 'r') sb.Append('\r');
                    else if (next == 'c') sb.Append(',');
                    else sb.Append(next);
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        static string EncodeEntries(List<DiyCatalogEntry> entries)
        {
            if (entries.Count == 0) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (i > 0) sb.Append('\n');
                sb.Append(Escape(e.Identity.Key)).Append('\t')
                  .Append(Escape(e.Identity.ChineseName)).Append('\t')
                  .Append(Escape(e.Identity.EnglishName)).Append('\t')
                  .Append(Escape(e.Identity.Author)).Append('\t');
                for (int j = 0; j < e.Versions.Count; j++)
                {
                    if (j > 0) sb.Append(',');
                    sb.Append(Escape(e.Versions[j]));
                }
                var scenes = new List<string>(e.Scenes);
                scenes.Sort(StringComparer.Ordinal);
                foreach (var scene in scenes) sb.Append('\t').Append(Escape(scene));
            }
            return sb.ToString();
        }

        internal static DiyCatalogSnapshot Decode(bool loading, string payload)
        {
            var list = new List<DiyCatalogEntry>();
            if (!string.IsNullOrEmpty(payload))
            {
                var lines = payload.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].Length == 0) continue;
                    var cols = lines[i].Split('\t');
                    if (cols.Length < 6 || cols[0].Length == 0) return null;
                    var id = new DiyMapIdentity(Unescape(cols[1]), Unescape(cols[2]), Unescape(cols[3]), Unescape(cols[0]), null);
                    var entry = new DiyCatalogEntry(id);
                    for (int k = 5; k < cols.Length; k++)
                    {
                        if (cols[k].Length == 0) return null;
                        entry.Scenes.Add(Unescape(cols[k]));
                    }
                    var versions = cols[4].Split(',');
                    for (int j = 0; j < versions.Length; j++) entry.AddVersion(Unescape(versions[j]));
                    list.Add(entry);
                }
            }
            return new DiyCatalogSnapshot(loading, list);
        }
    }

    internal struct DiyMapPresence
    {
        internal DiyPresenceState State;
        internal string Version;

        internal static DiyMapPresence Resolve(DiyCatalogSnapshot snapshot, DiyMapIdentity identity, string scene)
        {
            if (identity == null || !identity.IsValid)
                return new DiyMapPresence { State = DiyPresenceState.Unreported, Version = "" };
            if (snapshot == null)
                return new DiyMapPresence { State = DiyPresenceState.Unreported, Version = "" };
            if (snapshot.Loading)
                return new DiyMapPresence { State = DiyPresenceState.Loading, Version = "" };
            DiyCatalogEntry entry;
            if (!snapshot.TryGet(identity, out entry))
                return new DiyMapPresence { State = DiyPresenceState.Missing, Version = "" };
            if (scene != null && !entry.Scenes.Contains(scene))
                return new DiyMapPresence { State = DiyPresenceState.MissingKitchen, Version = "" };
            if (entry.Versions.Count > 1)
                return new DiyMapPresence { State = DiyPresenceState.MultipleVersions, Version = "" };
            if (entry.Versions.Count == 0 || entry.Versions[0].Length == 0)
                return new DiyMapPresence { State = DiyPresenceState.VersionUnknown, Version = "" };
            return new DiyMapPresence { State = DiyPresenceState.Loaded, Version = entry.Versions[0] };
        }
    }
}
