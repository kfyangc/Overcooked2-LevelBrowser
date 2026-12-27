using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace LevelBrowser
{
    internal sealed partial class DiyLibrary
    {
        readonly Dictionary<string, LevelScore[]> localResults = new Dictionary<string, LevelScore[]>();
        int[] libraryTotals;

        // Save records are keyed by scene. Count an installed scene once even
        // when multiple versions of the same collection are loaded.
        internal int StarTotal(Collection set, int slot)
        {
            if (set?.Source!=null) set=set.Source;
            if (slot<0 || slot>=3 || !Readable(slot)) return -1;
            var totals=set==null?libraryTotals:set.Totals;
            if (totals==null)
            {
                totals=new int[3];
                var seen=new HashSet<string>(StringComparer.Ordinal);
                if (set==null)
                {
                    foreach (var group in Sets) AddStars(group,seen,totals);
                    libraryTotals=totals;
                }
                else
                {
                    AddStars(set,seen,totals);
                    set.Totals=totals;
                }
            }
            return totals[slot];
        }

        void AddStars(Collection set, HashSet<string> seen, int[] totals)
        {
            foreach (var kitchen in set.Items)
            {
                LevelScore[] scores;
                if (!seen.Add(kitchen.Scene) || !localResults.TryGetValue(kitchen.Scene,out scores)) continue;
                for (int i=0;i<3;i++) totals[i]+=scores[i]?.Stars??0;
            }
        }

        internal LevelScore[] LocalResults(Kitchen item)
        {
            EnsureSlotsChecked();
            LevelScore[] values;
            if (localResults.TryGetValue(item.Scene, out values)) return values;
            values = new LevelScore[3];
            localResults[item.Scene] = values;
            return values;
        }

        bool ReadLocalFile(Type manager, string file, int slot)
        {
            try
            {
                var data = JsonUtility.FromJson(File.ReadAllText(file), AccessTools.Inner(manager, "DIYLevelSaveData"));
                var rawEntries = data == null ? null : Field(data, "levelDataJson") as string[];
                if (rawEntries == null) return false;
                var levelType = AccessTools.Inner(manager, "LevelData");
                var entries = new Dictionary<string, LevelScore>();
                foreach (string json in rawEntries)
                {
                    object level = JsonUtility.FromJson(json, levelType);
                    if (level == null) continue;
                    string scene = Text(level, "sceneName");
                    if (string.IsNullOrEmpty(scene)) continue;
                    entries[scene] = entries.ContainsKey(scene)
                        ? null
                        : LevelScore.Create((int)Field(level, "highScore"), (int)Field(level, "stars"));
                }
                foreach (var pair in entries)
                {
                    if (!localResults.ContainsKey(pair.Key)) localResults[pair.Key] = new LevelScore[3];
                    localResults[pair.Key][slot] = pair.Value;
                }
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("[LevelBrowser] Cannot preview DIY slot " + (slot + 1) + ": " + error.Message);
                return false;
            }
        }
    }
}
