using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    internal sealed class RandomPool
    {
        readonly Random random=new Random();
        string lastDraw;
        ConfigEntry<string> rangeConfig;
        HashSet<string> selected;

        // An empty setting follows all installed DIY collections and no official packs.
        internal void BindRange(ConfigFile config)
        {
            rangeConfig=config.Bind(ConfigSettings.BrowserSection,"RandomRange","",
                new ConfigDescription("Random level pool keys. Empty selects all DIY sets only.",null,ConfigSettings.HiddenTag));
            var keys=rangeConfig.Value.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);
            selected=keys.Length==0?null:new HashSet<string>(keys);
        }

        internal HashSet<string> Selected
        {
            get => selected;
            set
            {
                selected=value;
                if (rangeConfig==null) return;
                var keys=value==null?new string[0]:new List<string>(value).ToArray();
                Array.Sort(keys,StringComparer.Ordinal);
                rangeConfig.Value=string.Join(",",keys);
            }
        }

        internal static string OfficialKey(Pack pack) => "official:"+pack.Id;

        internal static List<string> OfficialCandidates(List<Pack> packs,HashSet<string> selected,Predicate<Level> playable)
        {
            var result=new List<string>();
            if (selected==null) return result;
            foreach (var pack in packs)
            {
                if (pack.Id==Pack.FavoritesPackId||!pack.Owned||!selected.Contains(OfficialKey(pack))) continue;
                foreach (var level in pack.Levels)
                    if (!level.IsThroneGroup&&playable(level)) result.Add(level.Key);
            }
            return result;
        }

        internal static List<string> Candidates(List<Collection> sets,HashSet<string> selected,
            List<DiyCatalogSnapshot> peers)
        {
            var keys=new List<string>();
            if (sets==null) return keys;
            var seen=new HashSet<string>();
            foreach (var set in sets)
            {
                if (selected!=null&&!selected.Contains(set.PinKey)) continue;
                foreach (var item in set.Items)
                {
                    if (!seen.Add(item.Key)) continue;
                    bool blocked=false;
                    foreach (var peer in peers)
                    {
                        var state=DiyMapPresence.Resolve(peer,set.Identity,item.Scene).State;
                        if (state==DiyPresenceState.Missing||state==DiyPresenceState.MissingKitchen||
                            state==DiyPresenceState.Loading)
                        {
                            blocked=true;
                            break;
                        }
                    }
                    if (!blocked) keys.Add(item.Key);
                }
            }
            return keys;
        }

        internal string Draw(List<Collection> sets,List<DiyCatalogSnapshot> peers,List<string> official,HashSet<string> hidden)
        {
            var keys=Candidates(sets,Selected,peers);
            keys.AddRange(official);
            if (hidden!=null&&hidden.Count!=0) keys.RemoveAll(hidden.Contains);
            if (keys.Count>1) keys.Remove(lastDraw);
            if (keys.Count==0) return null;
            lastDraw=keys[random.Next(keys.Count)];
            return lastDraw;
        }
    }
}
