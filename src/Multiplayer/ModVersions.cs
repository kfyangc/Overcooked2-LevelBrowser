using System;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Steamworks;
using Team17.Online;

namespace LevelBrowser
{
    internal sealed partial class DiyLibrary
    {
        static readonly string[] Prerequisites={
            "BepInEx","DiyLevel","Runtime","FastInit","DisconnectFix","ExperienceOptimization"
        };
        internal const int BrowserRow=6;

        // null means no report. Only an explicit Missing report becomes "".
        internal static string DecodeVersion(string state,string value)
        {
            if (state=="Missing") return "";
            if (state!="Present"||string.IsNullOrEmpty(value)||value.Length>32) return null;
            int parts=1, digits=0;
            foreach (char c in value)
            {
                if (c>='0'&&c<='9') digits++;
                else if (c=='.'&&digits>0&&parts<4) { parts++; digits=0; }
                else return null;
            }
            return parts>=2&&digits>0?value:null;
        }

        static string PluginVersion(string guid)
        {
            PluginInfo info;
            if (!Chainloader.PluginInfos.TryGetValue(guid,out info)) return "";
            return info.Instance?info.Metadata.Version.ToString():null;
        }

        internal static string[] LocalVersions(string browser)
        {
            var fast=PluginVersion("oc2.diylevel.fastinit");
            return new[]{
                typeof(BaseUnityPlugin).Assembly.GetName().Version.ToString(),
                PluginVersion("dev.gua.overcooked.diylevel"),
                PluginVersion("oc2.oc2diylevelruntimewloader"),
                fast==""?PluginVersion("yang.oc2.diylevel.fastinit"):fast,
                PluginVersion("com.ch3ngyz.plugin.overcooked2.diylevel.multipartmessagefix"),
                PluginVersion("com.ch3ngyz.plugin.diylevel.sorting"),browser
            };
        }

        internal string[][] VersionReports()
        {
            var result=new string[4][];
            if (sharing==null) return result;
            // Experience Optimization replaces the per-slot snapshot on roster changes.
            var reports=AccessTools.Field(sharing.GetType(),"prerequisitePlayers")?.GetValue(sharing) as Array;
            if (reports==null) return result;
            foreach (object player in reports)
            {
                if (player==null) continue;
                int index=(int)Field(player,"Slot");
                object versions=Field(player,"Versions");
                if (versions==null||index<0||index>=result.Length) continue;
                var column=result[index]=new string[BrowserRow+1];
                for (int row=0;row<Prerequisites.Length;row++)
                {
                    var value=Field(versions,Prerequisites[row]);
                    if (value!=null) column[row]=DecodeVersion(Property(value,"State").ToString(),
                        (string)Property(value,"Version"));
                }
            }
            return result;
        }
    }

    public sealed partial class Browser
    {
        const string VersionKey="oc2.lb.version.1";
        string sentVersion;

        string RemoteBrowserVersion(int slot)
        {
            if (!HasLobby) return null;
            var users=ClientUserSystem.m_Users;
            var user=users._items[slot];
            // Couch guests share the Steam member of their machine.
            for (int i=0;i<users.Count;i++)
            {
                var other=users._items[i];
                if (other==null||other.IsLocal||!other.Machine.Equals(user.Machine)||other.PlatformID==null) continue;
                var id=other.PlatformID.m_steamId;
                if (!id.IsValid()) continue;
                var version=DiyLibrary.DecodeVersion("Present",SteamMatchmaking.GetLobbyMemberData(lobby,id,VersionKey));
                if (version!=null) return version;
            }
            return null;
        }
    }
}
