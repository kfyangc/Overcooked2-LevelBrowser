using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    // Visibility is local presentation state. Never trim the catalog used for saves or presence.
    internal sealed class LevelVisibility
    {
        ConfigEntry<string> setting;
        internal readonly HashSet<string> Hidden=new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<Collection,Collection> filtered=new Dictionary<Collection,Collection>();

        internal void Bind(ConfigFile config)
        {
            setting=config.Bind(ConfigSettings.BrowserSection,"HiddenLevels","",
                new ConfigDescription("Level keys hidden from browsing and random selection",null,ConfigSettings.HiddenTag));
            Hidden.UnionWith(setting.Value.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries));
        }

        internal void Invalidate() => filtered.Clear();

        internal bool Apply(HashSet<string> selection)
        {
            if (Hidden.SetEquals(selection)) return false;
            Hidden.Clear();
            Hidden.UnionWith(selection);
            Invalidate();
            if (setting!=null)
            {
                var keys=new List<string>(Hidden);
                keys.Sort(StringComparer.Ordinal);
                setting.Value=string.Join(",",keys.ToArray());
            }
            return true;
        }

        internal void Migrate(DiyPreferenceMigration migration)
        {
            Invalidate();
            if (Hidden.Count==0) return;
            var updated=new HashSet<string>();
            if (migration.MigrateFavorites(new List<string>(Hidden),updated)) Apply(updated);
        }

        internal List<Level> Filter(List<Level> rows,bool following)
        {
            if (!following&&Hidden.Count!=0) rows.RemoveAll(level=>Hidden.Contains(level.Key));
            return rows;
        }

        // Older builds ignore non-level keys in the pin list and still receive complete card data.
        internal void AppendHostMask(List<string> pins,List<Level> pack)
        {
            foreach (var level in pack)
                if (Hidden.Contains(level.Key)) pins.Add("!"+level.Key);
        }

        internal static void ApplyHostMask(List<Level> rows,HashSet<string> pins) =>
            rows.RemoveAll(level=>pins.Contains("!"+level.Key));

        internal Collection VisibleSet(Collection set,bool following)
        {
            if (following||Hidden.Count==0) return set;
            Collection view;
            if (!filtered.TryGetValue(set,out view))
                filtered[set]=view=set.VisibleItems(k=>!Hidden.Contains(k.Key));
            return view;
        }
    }

    // Remember only the last key for this panel. Undo must never replace the whole hidden list.
    internal sealed class QuickHide
    {
        string key;
        float until;

        internal void Clear() => key=null;
        internal bool CanUndo(LevelVisibility visibility,float now) =>
            key!=null&&now<until&&visibility.Hidden.Contains(key);

        internal bool Hide(LevelVisibility visibility,string levelKey,float now)
        {
            if (string.IsNullOrEmpty(levelKey)||visibility.Hidden.Contains(levelKey)) return false;
            var keys=new HashSet<string>(visibility.Hidden) {levelKey};
            visibility.Apply(keys);
            key=levelKey;
            until=now+5f;
            return true;
        }

        internal string Undo(LevelVisibility visibility,float now)
        {
            if (!CanUndo(visibility,now)) return null;
            string restored=key;
            var keys=new HashSet<string>(visibility.Hidden);
            keys.Remove(restored);
            visibility.Apply(keys);
            Clear();
            return restored;
        }
    }
}
