using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace LevelBrowser
{
    internal sealed class Pack
    {
        internal int Id, First;
        internal string Name;
        internal bool Owned;
        internal SceneDirectoryData Directory;
        internal readonly List<Level> Levels = new List<Level>();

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
                for (int i = 0; i < scenes.Length; i++)
                {
                    var scene = scenes[i];
                    if (scene == null || !scene.ActuallyAllowed || scene.SceneVarients == null ||
                        !System.Array.Exists(scene.SceneVarients, v => v != null && !string.IsNullOrEmpty(v.SceneName))) continue;
                    string label = scene.Label;
                    if (string.IsNullOrEmpty(label))
                        label = System.Array.Find(scene.SceneVarients, v => v != null && !string.IsNullOrEmpty(v.SceneName)).SceneName;
                    string localized;
                    if (label.StartsWith("Text.") && Localization.Get(label, out localized)) label = localized;
                    pack.Levels.Add(new Level { Pack = pack, Index = i, Name = label, Key = pack.Id + ":" + i });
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
