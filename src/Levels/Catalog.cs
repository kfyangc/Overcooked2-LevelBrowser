using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace LevelBrowser
{
    internal sealed class Pack
    {
        internal const int FavoritesPackId = -2;

        internal int Id, First;
        internal string Name;
        internal bool Owned;
        internal SceneDirectoryData Directory;
        internal readonly List<Level> Levels = new List<Level>();

        internal static bool IsThroneRoom(SceneDirectoryData.SceneDirectoryEntry scene) =>
            scene != null && !scene.UseKitchenLoadingScreen && !scene.HasScoreBoundaries;

        internal static int ThroneInsertIndex(List<Level> levels) => 0;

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

        internal static string SeasonalBranchName(SceneDirectoryData.World world, Func<string, string> localize)
        {
            string branchKey = SeasonalBranchKey(world);
            if (branchKey == null || localize == null) return null;
            string branch = localize(branchKey);
            if (string.IsNullOrEmpty(branch)) return null;
            branch = branch.Trim();
            return branch.Length == 0 ? null : branch;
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
                var throneIndices = new List<int>();
                string throneLabel = null;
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
                        if (throneLabel == null) throneLabel = label;
                        throneIndices.Add(i);
                        continue;
                    }
                    string branch = SeasonalBranchName(scene.World, LookupNative);
                    pack.Levels.Add(new Level { Pack = pack, Index = i, Name = label, Branch = branch, Key = pack.Id + ":" + i });
                }
                if (throneIndices.Count != 0)
                {
                    int firstThrone = throneIndices[0];
                    var throne = new Level {
                        Pack = pack,
                        Index = firstThrone,
                        Name = throneLabel,
                        Key = pack.Id + ":" + firstThrone,
                        ThroneIndices = throneIndices.ToArray()
                    };
                    pack.Levels.Insert(ThroneInsertIndex(pack.Levels), throne);
                }
                if (pack.Levels.Count != 0) packs.Add(pack);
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
        internal int[] ThroneIndices;
        internal bool IsThroneGroup => ThroneIndices != null && ThroneIndices.Length > 0;
        internal bool CanFavorite => !IsThroneGroup;
        internal bool IsHorde
        {
            get
            {
                if (IsDiy || Pack == null || Pack.Directory == null) return false;
                var variants = Scene?.SceneVarients;
                if (variants == null) return false;
                for (int i = 0; i < variants.Length; i++)
                    if (variants[i] != null && variants[i].LevelConfig is GameModes.Horde.HordeLevelConfig) return true;
                return false;
            }
        }
        internal SceneDirectoryData.SceneDirectoryEntry Scene => Pack.Directory.Scenes[Index];
        internal string Key, Name, Branch;
        internal string FullName => string.IsNullOrEmpty(Branch) ? Name : Branch + "  " + Name;
        internal string DisplayTitle => IsDiy ? Name : !string.IsNullOrEmpty(Branch) ? Branch + "  " + Name : Pack.Name + "  " + Name;

        // Matches MultiLevelMiniPortalMapNode: pick the highest unlocked Throne Room
        // for the active save, falling back to the first entry when none is unlocked.
        internal static int ResolveThroneIndex(int[] indices, Func<int, bool> isUnlocked)
        {
            if (indices == null || indices.Length == 0) return -1;
            int best = indices[0];
            if (isUnlocked == null) return best;
            for (int i = 0; i < indices.Length; i++)
            {
                int candidate = indices[i];
                if (isUnlocked(candidate) && candidate > best) best = candidate;
            }
            return best;
        }

        internal int ResolveIndex(GameProgress.GameProgressData save)
        {
            if (!IsThroneGroup) return Index;
            if (save == null) return ThroneIndices[0];
            return ResolveThroneIndex(ThroneIndices, i => Slots.CanPlayIndex(Pack, i, save));
        }

        internal SceneDirectoryData.SceneDirectoryEntry SceneAt(GameProgress.GameProgressData save) =>
            Pack.Directory.Scenes[ResolveIndex(save)];

        internal bool MatchesSceneIndex(int sceneIndex) =>
            IsThroneGroup ? Array.IndexOf(ThroneIndices, sceneIndex) >= 0 : Index == sceneIndex;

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
