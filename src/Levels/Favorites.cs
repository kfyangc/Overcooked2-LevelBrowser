using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        ConfigEntry<string> favorites;
        HashSet<string> pins;

        void InitFavorites()
        {
            favorites = Config.Bind("Browser", "Pinned", "", "Pinned campaign levels (DLC:index)");
            pins = new HashSet<string>(favorites.Value.Split(','));
            pins.Remove("");
        }

        List<Level> VisibleLevels(int n)
        {
            var list = new List<Level>();
            if (n == 0)
            {
                foreach (var pack in packs)
                    foreach (var level in pack.Levels)
                        if (ActivePins.Contains(level.Key)) list.Add(level);
            }
            else
            {
                var all = packs[n].Levels;
                list.AddRange(all.FindAll(l => ActivePins.Contains(l.Key)));
                list.AddRange(all.FindAll(l => !ActivePins.Contains(l.Key)));
            }
            return list;
        }

        void Pin(Level level)
        {
            if (level == null) return;
            if (!pins.Add(level.Key)) pins.Remove(level.Key);
            favorites.Value = string.Join(",", new List<string>(pins).ToArray());
            rows = VisibleLevels(group);
            index = rows.Contains(level) ? rows.IndexOf(level) : Mathf.Max(0,Mathf.Min(index,rows.Count-1));
            top = Mathf.Min(top,Mathf.Max(0,rows.Count-8));
            groups = false;
            KeepVisible();
        }
    }
}
