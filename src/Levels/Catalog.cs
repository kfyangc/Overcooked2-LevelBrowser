using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace LevelBrowser
{
    internal sealed class Pack
    {
        internal const int FavoritesPackId = -2;
        internal const int ThroneRoomsPackId = -3;

        internal int Id, First;
        internal string Name;
        internal bool Owned;
        internal SceneDirectoryData Directory;
        internal readonly List<Level> Levels = new List<Level>();
        internal readonly List<Level> ThroneRooms = new List<Level>();
        internal bool IsThroneCollection => Id == ThroneRoomsPackId;

        internal Level FindLevel(int index) =>
            Levels.Find(l => l.Index == index) ?? ThroneRooms.Find(l => l.Index == index);

        internal static bool IsThroneRoom(SceneDirectoryData.SceneDirectoryEntry scene) =>
            scene != null && !scene.UseKitchenLoadingScreen && !scene.HasScoreBoundaries;

        internal static string SeasonalBranchKey(SceneDirectoryData.World world)
        {
            switch (world)
            {
                case SceneDirectoryData.World.DLC3_One: return "Text.Theme.Wonderland";
                case SceneDirectoryData.World.DLC4_One: return "Text.Theme.Lunar";
                case SceneDirectoryData.World.DLC9_One: return "Text.Theme.DLC09Theme01";
                case SceneDirectoryData.World.DLC10_One: return "Text.Theme.Lunar2";
                case SceneDirectoryData.World.DLC11_One: return "Text.Theme.Summer";
                case SceneDirectoryData.World.DLC13_One: return "Text.Theme.MoonFestival";
                default: return null;
            }
        }

        internal static string FormatSeasonalLabel(SceneDirectoryData.World world, string label, Func<string, string> localize)
        {
            string branchKey = SeasonalBranchKey(world);
            if (branchKey == null || localize == null) return label;
            string branch = localize(branchKey);
            if (string.IsNullOrEmpty(branch)) return label;
            branch = branch.Trim();
            return branch.Length == 0 ? label : branch + " " + label;
        }

        internal static string ThroneSectionName()
        {
            string localized;
            return Localization.Get("Text.Menu.ThroneRoom01", out localized) && !string.IsNullOrEmpty(localized)
                ? localized.Trim()
                : "Throne Room";
        }

        static string LookupNative(string key)
        {
            string localized;
            return Localization.Get(key, out localized) ? localized : null;
        }

        internal static List<Pack> Read(T17FrontendFlow flow)
        {
            var manager = GameUtils.RequireManager<DLCManager>();
            var field = AccessTools.Field(typeof(T17FrontendFlow), "m_CoopGameSessionPrefabs");
            var data = (DLCSerializedData<GameSession>)field.GetValue(flow);
            var packs = new List<Pack>();
            var throneRooms = new List<Level>();
            foreach (var prefab in data.AllData)
            {
                if (!prefab || prefab.DLC == 15 || packs.Exists(p => p.Id == prefab.DLC)) continue;
                var progress = prefab.GetComponentInChildren<GameProgress>(true);
                if (!progress || !progress.GetSceneDirectory()) continue;
                var dlc = manager.AllDlc.Find(d => d && d.m_DLCID == prefab.DLC);
                if (prefab.DLC != -1 && !dlc) continue;
                string name = Localization.Get("Text.Menu.Story");
                if (dlc && !Localization.Get(dlc.m_NameLocalizationKey, out name)) name = dlc.name;
                var pack = new Pack {
                    Id = prefab.DLC, Name = name, First = progress.FirstSceneIndex,
                    Owned = prefab.DLC == -1 || manager.IsDLCAvailable(dlc),
                    Directory = progress.GetSceneDirectory()
                };
                var scenes = pack.Directory.Scenes;
                int throneNumber = 0;
                for (int i = 0; i < scenes.Length; i++)
                {
                    var scene = scenes[i];
                    if (scene == null || !scene.ActuallyAllowed || scene.SceneVarients == null ||
                        !Array.Exists(scene.SceneVarients, v => v != null && !string.IsNullOrEmpty(v.SceneName))) continue;
                    string label = scene.Label;
                    if (string.IsNullOrEmpty(label))
                        label = Array.Find(scene.SceneVarients, v => v != null && !string.IsNullOrEmpty(v.SceneName)).SceneName;
                    string localized;
                    if (label.StartsWith("Text.") && Localization.Get(label, out localized)) label = localized;
                    if (IsThroneRoom(scene))
                    {
                        throneNumber++;
                        var throne = new Level { Pack = pack, Index = i, Name = label + " " + throneNumber, Key = pack.Id + ":" + i };
                        pack.ThroneRooms.Add(throne);
                        throneRooms.Add(throne);
                        continue;
                    }
                    label = FormatSeasonalLabel(scene.World, label, LookupNative);
                    pack.Levels.Add(new Level { Pack = pack, Index = i, Name = label, Key = pack.Id + ":" + i });
                }
                if (pack.Levels.Count != 0) packs.Add(pack);
            }
            if (throneRooms.Count != 0)
            {
                var thronePack = new Pack { Id = ThroneRoomsPackId, Name = ThroneSectionName(), Owned = true };
                thronePack.Levels.AddRange(throneRooms);
                packs.Add(thronePack);
            }
            return packs;
        }
    }

    internal sealed class Level
    {
        internal Pack Pack;
        internal DiyLibrary.Collection DiySet;
        internal DiyLibrary.Kitchen Kitchen;
        internal bool IsDiy => Kitchen!=null;
        internal int StorageId => IsDiy ? 15 : Pack.Id;
        internal static Level FromKitchen(DiyLibrary.Collection set, DiyLibrary.Kitchen item) =>
            new Level { Key=item.Key, Name=item.Name, DiySet=set, Kitchen=item };
        internal int Index;
        internal SceneDirectoryData.SceneDirectoryEntry Scene => Pack.Directory.Scenes[Index];
        internal string Key, Name;
        internal Sprite Preview(int players)
        {
            var variant = Scene.GetSceneVarient(players);
            if (variant != null && variant.Screenshot) return variant.Screenshot;
            foreach (var other in Scene.SceneVarients)
                if (other != null && other.Screenshot) return other.Screenshot;
            return Scene.LoadScreenOverride;
        }
    }
}
