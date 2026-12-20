using System;
using System.Collections.Generic;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    internal sealed class DiyRandom
    {
        readonly Random random=new Random();
        string lastDraw;
        // Null includes new packs discovered after the default selection was made.
        internal HashSet<string> Selected;

        internal static List<string> Candidates(List<Collection> sets,HashSet<string> selected,
            List<DiyCatalogSnapshot> peers,string current)
        {
            var keys=new List<string>();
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
            if (keys.Count>1) keys.Remove(current);
            return keys;
        }

        internal string Draw(List<Collection> sets,List<DiyCatalogSnapshot> peers)
        {
            var keys=Candidates(sets,Selected,peers,lastDraw);
            if (keys.Count==0) return null;
            lastDraw=keys[random.Next(keys.Count)];
            return lastDraw;
        }
    }
}
