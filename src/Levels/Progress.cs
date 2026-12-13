using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using Team17.Online;
using UnityEngine;
using Data = GameProgress.GameProgressData;

namespace LevelBrowser
{
    internal sealed class Slots
    {
        internal readonly Data[] Saves = new Data[3];
        internal readonly bool[] Missing = new bool[3];
        internal readonly int[] Totals = new int[3];
        readonly Dictionary<int,string[]> scores = new Dictionary<int,string[]>();
        readonly Dictionary<int,bool[]> access = new Dictionary<int,bool[]>();

        internal Slots(Pack pack, Action<string> warn)
        {
            var manager = GameUtils.RequireManager<SaveManager>();
            var path = AccessTools.Method(typeof(PCSaveManager), "GetFileAddress");
            var coop = Enum.Parse(path.GetParameters()[0].ParameterType, "CoopSlot");
            for (int slot = 0; slot < 3; slot++)
            {
                try
                {
                    var file = (string)path.Invoke(manager, new object[] { coop, slot, pack.Id });
                    // Unity Mono can throw IsolatedStorageException for an unused slot.
                    if (!File.Exists(file)) { Missing[slot] = true; continue; }
                    var save = new Data();
                    if (!save.ByteLoad(File.ReadAllBytes(file)))
                    {
                        warn("Cannot decode save for DLC " + pack.Id + ", slot " + (slot + 1));
                        continue;
                    }
                    save.FillOut(pack.Directory);
                    Saves[slot] = save;
                    Totals[slot] = save.GetStarTotal();
                }
                catch (FileNotFoundException) { Missing[slot] = true; }
                catch (DirectoryNotFoundException) { Missing[slot] = true; }
                catch (Exception error)
                {
                    warn("Cannot read DLC " + pack.Id + ", slot " + (slot + 1) + ": " + error);
                }
            }
            foreach (var level in pack.Levels)
            {
                var allowed = access[level.Index] = new bool[3];
                var labels = scores[level.Index] = new string[3];
                for (int i = 0; i < 3; i++)
                {
                    var save = Saves[i];
                    labels[i] = FormatScore(level,i);
                    allowed[i] = pack.Owned && (save == null
                        ? Missing[i] && level.Index == pack.First
                        : CanPlay(level, save));
                }
            }
        }

        // The native check consults the active session, which may belong to a different DLC.
        internal static bool CanPlay(Level level, Data save)
        {
            var progress = save.GetLevelProgress(level.Index);
            if (progress.Completed) return true;
            if (level.Index == level.Pack.First) return true;
            if (!progress.Purchased && save.GetStarTotal() < level.Scene.StarCost) return false;
            return Chain(level.Pack.Directory, save, level.Index, new HashSet<int>());
        }

        static bool Chain(SceneDirectoryData directory, Data save, int index, HashSet<int> seen)
        {
            if (!seen.Add(index)) return false;
            var scene = directory.Scenes[index];
            bool root = true;
            foreach (int parent in scene.PreviousEntriesToUnlock)
            {
                if (parent == -1) continue;
                root = false;
                if (parent < 0 || parent >= directory.Scenes.Length) continue;
                var previous = save.GetLevelProgress(parent);
                if (previous.Completed && (!scene.IsHidden || previous.ObjectivesCompleted) &&
                    Chain(directory, save, parent, seen)) return true;
            }
            return root && !scene.IsHidden;
        }

        internal bool Allowed(Level level, int slot = -1)
        {
            var flags = access[level.Index];
            return slot == -1 ? flags[0] || flags[1] || flags[2] : slot >= 0 && slot < 3 && flags[slot];
        }

        internal string Score(Level level, int slot) => scores[level.Index][slot];

        string FormatScore(Level level, int slot)
        {
            var data = Saves[slot]?.GetLevelProgress(level.Index);
            if (data == null || data.HighScore < 0 || data.HighScore == Data.LevelProgress.InvalidScore) return "—";
            return data.HighScore + "\n" + new string('★', Mathf.Clamp(data.ScoreStars, 0, 4));
        }
    }

    public sealed partial class Browser
    {
        readonly Dictionary<int,Slots> progress = new Dictionary<int,Slots>();
        Slots GetSlots(Pack pack)
        {
            Slots value;
            if (!progress.TryGetValue(pack.Id, out value))
                value = progress[pack.Id] = new Slots(pack, e => Logger.LogWarning(e));
            return value;
        }

        // Previewing a slot must never change the game's last-played slot.
        readonly Dictionary<int,int> previews = new Dictionary<int,int>();
        readonly Dictionary<int,int> confirmedSlots = new Dictionary<int,int>();
        int revision;

        int PreviewSlot(Pack pack)
        {
            int slot;
            if (!previews.TryGetValue(pack.Id,out slot))
            {
                slot = GameUtils.GetMetaGameProgress().GetLastSaveSlot(pack.Id);
                if (slot < 0 || slot >= 3) slot = 0;
                previews[pack.Id] = slot;
            }
            return slot;
        }

        void NextSlot()
        {
            if (Current == null || watching) return;
            var pack = Current.Pack;
            previews[pack.Id] = (PreviewSlot(pack)+1)%3;
            revision++;
        }

        string ScoreText(Level level, int column, int row)
        {
            if (row == 0) return column == 0 ? Words.Get(3) : column+"P";
            if (column == 0) return row==4 ? Words.Get(13) : Words.Get(4)+" "+row;
            if (level == null) return "—";
            var users = ClientUserSystem.m_Users;
            bool local = users.Count == 0 ? column == 1 :
                column <= users.Count && users._items[column-1].IsLocal;
            if (row==4)
            {
                var session=GameUtils.GetGameSession();
                if (!session || session.DLC!=level.Pack.Id || column>users.Count) return "—";
                GameProgress.HighScores.Score score=null;
                if (session.HighScoreRepository.GetScore(users._items[column-1].Machine,level.Index,ref score) &&
                    score!=null && score.iHighScore>=0 && score.iHighScore!=65535) return score.iHighScore.ToString();
                return "—";
            }
            if (local) return GetSlots(level.Pack).Score(level,row-1);
            return remoteKey == level.Key ? remote[column-1,row-1] ?? "—" : "—";
        }

    }
}
