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
