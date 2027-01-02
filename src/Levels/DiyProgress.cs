using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace LevelBrowser
{
    internal sealed partial class DiyLibrary
    {
        sealed class Slot
        {
            internal string Path;
            internal bool Missing, Unreadable;
            internal readonly Dictionary<string,LevelScore> Scores = new Dictionary<string,LevelScore>();
        }

        readonly Dictionary<string,Slot> files = new Dictionary<string,Slot>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<object,Slot[]> slots = new Dictionary<object,Slot[]>();
        readonly Dictionary<object,string[]> saveTargets = new Dictionary<object,string[]>();

        // The read path may fall back to the same legacy file for several sets.
        internal string SaveTarget(Kitchen item,int index)
        {
            if (!saveTargets.TryGetValue(item.Set,out var paths)) saveTargets[item.Set]=paths=new string[3];
            return paths[index]??(paths[index]=Bundles.SavePath(item.Set,index));
        }

        Slot GetSlot(Kitchen item,int index)
        {
            object key = Bundles == null ? this : item.Set;
            if (!slots.TryGetValue(key,out var group)) slots[key] = group = new Slot[3];
            if (group[index] != null) return group[index];
            Type manager = Bundles?.SaveManager ??
                select.DeclaringType.Assembly.GetType("OC2DIYLevel.DIYLevelSaveManager",true);
            string path = Bundles != null ? Bundles.ReadPath(item.Set,index) :
                (string)AccessTools.Method(manager,"GetFileAddress").Invoke(null,new object[]{index});
            if (!files.TryGetValue(path,out var slot))
            {
                slot = new Slot { Path=path, Missing=!File.Exists(path) };
                if (!slot.Missing) slot.Unreadable = !ReadLocalFile(manager,slot,index);
                files.Add(path,slot);
            }
            return group[index] = slot;
        }

        internal bool Empty(Kitchen item,int slot) => GetSlot(item,slot).Missing;
        internal bool Readable(Kitchen item,int slot) => !GetSlot(item,slot).Unreadable;
        int[] libraryTotals;

        // Legacy saves share one scene namespace. Native sets may reuse scene names.
        internal int StarTotal(Collection set, int slot)
        {
            if (set?.Source!=null) set=set.Source;
            if (slot<0 || slot>=3) return -1;
            var totals=set==null?libraryTotals:set.Totals;
            if (totals==null)
            {
                totals=new int[3];
                var seen=new Dictionary<Slot,HashSet<string>>();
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

        void AddStars(Collection set, Dictionary<Slot,HashSet<string>> seen, int[] totals)
        {
            foreach (var kitchen in set.Items)
            {
                for (int i=0;i<3;i++)
                {
                    if (totals[i]<0) continue;
                    var slot=GetSlot(kitchen,i);
                    // GetSlot interns slots by resolved path, including shared legacy files.
                    if (!seen.TryGetValue(slot,out var scenes))
                        seen.Add(slot,scenes=new HashSet<string>(StringComparer.Ordinal));
                    if (!scenes.Add(kitchen.Scene)) continue;
                    if (slot.Unreadable) totals[i]=-1;
                    else if (slot.Scores.TryGetValue(kitchen.Scene,out var score)) totals[i]+=score?.Stars??0;
                }
            }
        }

        internal LevelScore[] LocalResults(Kitchen item)
        {
            if (item.Results == null)
            {
                var values = new LevelScore[3];
                for (int i=0;i<3;i++) GetSlot(item,i).Scores.TryGetValue(item.Scene,out values[i]);
                item.Results = values;
            }
            return item.Results;
        }

        bool ReadLocalFile(Type manager, Slot target, int slot)
        {
            try
            {
                var data = JsonUtility.FromJson(File.ReadAllText(target.Path), AccessTools.Inner(manager, "DIYLevelSaveData"));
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
                foreach (var pair in entries) target.Scores.Add(pair.Key,pair.Value);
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
