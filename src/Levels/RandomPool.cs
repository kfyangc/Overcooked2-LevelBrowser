using System;
using System.Collections.Generic;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    internal sealed class RandomPool
    {
        readonly Random random=new Random();
        string lastDraw;
        // Null includes all installed DIY collections and no official packs.
        internal HashSet<string> Selected;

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

        internal string Draw(List<Collection> sets,List<DiyCatalogSnapshot> peers,List<string> official)
        {
            var keys=Candidates(sets,Selected,peers);
            keys.AddRange(official);
            if (keys.Count>1) keys.Remove(lastDraw);
            if (keys.Count==0) return null;
            lastDraw=keys[random.Next(keys.Count)];
            return lastDraw;
        }
    }
}
