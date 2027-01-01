using System;
using BepInEx;
using BepInEx.Bootstrap;
using Steamworks;
using Team17.Online;

namespace LevelBrowser
{
    internal sealed partial class DiyLibrary
    {
        internal const int FastInitRow = 3, BrowserRow = 5;

        // null means no report. Only an explicit Missing report becomes "".
        internal static string DecodeVersion(string state, string value)
        {
            if (state == "Missing") return "";
            if (state != "Present" || string.IsNullOrEmpty(value) || value.Length > 32) return null;
            int parts = 1, digits = 0;
            foreach (char c in value)
            {
                if (c >= '0' && c <= '9') digits++;
                else if (c == '.' && digits > 0 && parts < 4) { parts++; digits = 0; }
                else return null;
            }
            return parts >= 2 && digits > 0 ? value : null;
        }

        internal static bool UsesNativeBundles(string version)
        {
            if (string.IsNullOrEmpty(version)) return false;
            var parts=version.Split('.');
            return parts.Length>=2 && int.TryParse(parts[0],out var major) &&
                int.TryParse(parts[1],out var minor) && (major>0 || minor>=12);
        }

        static string PluginVersion(string guid)
        {
            PluginInfo info;
            if (!Chainloader.PluginInfos.TryGetValue(guid, out info)) return "";
            return info.Instance ? info.Metadata.Version.ToString() : null;
        }

        internal static string[] LocalVersions(string browser)
        {
            var fast = PluginVersion("oc2.diylevel.fastinit");
            return new[]
            {
                typeof(BaseUnityPlugin).Assembly.GetName().Version.ToString(),
                PluginVersion("dev.gua.overcooked.diylevel"),
                PluginVersion("oc2.oc2diylevelruntimewloader"),
                fast == "" ? PluginVersion("yang.oc2.diylevel.fastinit") : fast,
                PluginVersion("com.ch3ngyz.plugin.overcooked2.diylevel.multipartmessagefix"),
                browser
            };
        }

        internal static string EncodeLocalVersions(string[] versions)
        {
            if (versions == null || versions.Length != BrowserRow + 1) return "";
            var tokens = new string[versions.Length];
            for (int i = 0; i < versions.Length; i++)
                tokens[i] = versions[i] == null ? "?" : versions[i].Length == 0 ? "-" : versions[i];
            return string.Join("|", tokens);
        }

        internal static string[] DecodeRemoteVersions(string raw)
        {
            if (string.IsNullOrEmpty(raw) || raw.Length > 256) return null;
            var parts = raw.Split('|');
            if (parts.Length != BrowserRow + 1) return null;
            var result = new string[BrowserRow + 1];
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == "-") result[i] = "";
                else if (parts[i] == "?") result[i] = null;
                else if (i == BrowserRow && parts[i].Length <= 32 &&
                         System.Text.RegularExpressions.Regex.IsMatch(parts[i], @"\A[0-9]+\.[0-9]+\.[0-9]+-beta\.[0-9]+\z"))
                    result[i] = parts[i];
                else result[i] = DecodeVersion("Present", parts[i]);
            }
            return result;
        }
    }

    public sealed partial class Browser
    {
        const string PrereqKey = Channel+"prereq";
        string sentPrereq;

        string[] RemotePrereqVersions(CSteamID id)
        {
            if (!HasLobby || !id.IsValid()) return null;
            return DiyLibrary.DecodeRemoteVersions(SteamMatchmaking.GetLobbyMemberData(lobby, id, PrereqKey));
        }

        internal string[][] RemoteVersionReports()
        {
            var result = new string[4][];
            if (!HasLobby) return result;
            var users = ClientUserSystem.m_Users;
            int count = Math.Min(4, users.Count);
            for (int p = 0; p < count; p++)
            {
                if (LocalColumn(p)) continue;
                var decoded = RemotePrereqVersions(PeerSteamId(p));
                if (decoded != null) result[p] = decoded;
            }
            return result;
        }
    }
}
