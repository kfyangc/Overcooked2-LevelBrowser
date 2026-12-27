using System;
using System.Collections.Generic;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    // Only a local map can prove the relationship between its version UID and base UID.
    internal sealed class DiyPreferenceMigration
    {
        readonly Dictionary<string,string> collections=new Dictionary<string,string>();
        readonly Dictionary<string,string> packages=new Dictionary<string,string>();

        internal DiyPreferenceMigration(List<Collection> sets,HashSet<string> pinned,HashSet<string> range)
        {
            var qualified=new Dictionary<string,HashSet<string>>();
            FindQualifiedKeys(pinned,qualified);
            FindQualifiedKeys(range,qualified);
            var groups=new Dictionary<string,List<Collection>>();
            foreach (var set in sets)
            {
                var key=Browser.CollectionKey(set.Identity.Key);
                List<Collection> group;
                if (!groups.TryGetValue(key,out group)) groups.Add(key,group=new List<Collection>());
                group.Add(set);
            }
            foreach (var pair in groups)
            {
                var key=pair.Key;
                var group=pair.Value;
                // Some unrelated maps were built from the same editor template.
                // Versions sharing a kitchen still belong to the same collection.
                bool separate=group.Count>1&&!group[0].Items.Exists(item=>
                    group.TrueForAll(set=>set.Items.Exists(other=>other.Scene==item.Scene)));
                foreach (var set in group)
                {
                    set.PinKey=PinKey(set,key,separate,qualified);
                    Add(collections,key,set.PinKey);
                    Add(packages,key,key);
                    if (string.IsNullOrEmpty(set.Identity.VersionUid)) continue;
                    string legacy=Browser.CollectionKey(set.Identity.VersionUid);
                    Add(collections,legacy,set.PinKey);
                    Add(packages,legacy,key);
                }
            }
        }

        static void FindQualifiedKeys(HashSet<string> saved,Dictionary<string,HashSet<string>> qualified)
        {
            if (saved==null) return;
            foreach (string key in saved)
            {
                int sep=key.IndexOf('@');
                if (sep<0) continue;
                string package=key.Substring(0,sep);
                HashSet<string> keys;
                if (!qualified.TryGetValue(package,out keys)) qualified.Add(package,keys=new HashSet<string>());
                keys.Add(key);
            }
        }

        static string PinKey(Collection set,string key,bool separate,Dictionary<string,HashSet<string>> qualified)
        {
            // Keep an existing scene qualifier across reordering and sibling removal.
            HashSet<string> saved;
            if (qualified.TryGetValue(key,out saved))
            {
                foreach (var item in set.Items)
                {
                    string candidate=key+"@"+Browser.SceneToken(item.Scene);
                    if (saved.Contains(candidate)) return candidate;
                }
            }
            return separate&&set.Items.Count!=0?key+"@"+Browser.SceneToken(set.Items[0].Scene):key;
        }

        static void Add(Dictionary<string,string> aliases,string from,string to)
        {
            string existing;
            if (aliases.TryGetValue(from,out existing)&&existing!=to) to=null;
            aliases[from]=to;
        }

        internal bool MigrateCollections(HashSet<string> keys)
        {
            if (keys==null||keys.Count==0) return false;
            bool changed=false;
            foreach (var pair in collections)
            {
                if (pair.Value==null||pair.Key==pair.Value||!keys.Remove(pair.Key)) continue;
                keys.Add(pair.Value);
                changed=true;
            }
            return changed;
        }

        internal bool MigrateFavorites(List<string> order,HashSet<string> pins)
        {
            // Replace just the package prefix. Even a temporarily removed scene keeps its place.
            bool changed=false;
            for (int i=0;i<order.Count;i++)
            {
                var key=order[i];
                if (!key.StartsWith("diy:",StringComparison.Ordinal)) continue;
                int sep=key.IndexOf(':',4);
                if (sep<=4||sep==key.Length-1) continue;
                string old=key.Substring(0,sep),stable;
                if (!packages.TryGetValue(old,out stable)||stable==null||stable==old) continue;
                order[i]=stable+key.Substring(sep);
                changed=true;
            }
            if (!changed) return false;
            pins.Clear();
            order.RemoveAll(key=>!pins.Add(key));
            return true;
        }
    }
}
