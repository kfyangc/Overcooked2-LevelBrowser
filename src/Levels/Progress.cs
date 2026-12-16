using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using Team17.Online;
using UnityEngine;
using Data = GameProgress.GameProgressData;

namespace LevelBrowser
{
    internal sealed class LevelScore
    {
        internal readonly string Points, Medals;
        internal readonly int Stars;
        internal readonly int Seconds;
        internal readonly int HealthPercent;

        LevelScore(int score,int stars)
        {
            Points=score.ToString();
            Stars=stars;
            Medals=new string('★',stars);
            HealthPercent=-1;
        }

        internal static LevelScore Create(int score,int stars) =>
            score<0 || stars<0 || stars>4 ? null : new LevelScore(score,stars);

        LevelScore(int seconds)
        {
            Seconds=seconds;
            Points=(seconds/60).ToString("00")+":"+(seconds%60).ToString("00");
            Medals="";
            HealthPercent=-1;
        }

        internal static LevelScore TimeRecord(int seconds) =>
            seconds>0&&seconds<=Data.LevelProgress.MaxTime?new LevelScore(seconds):null;

        LevelScore(int percent,bool health)
        {
            HealthPercent=percent;
            Points=percent+"%";
            Medals="";
        }

        internal static int HordePercent(int unorm)
        {
            int bits=GameUtils.GetRequiredBitCount(Data.LevelProgress.InvalidScore);
            return Mathf.RoundToInt(FloatUtils.FromUnorm(unorm,bits)*100f);
        }

        internal static LevelScore HealthRecord(int percent) =>
            percent>=0&&percent<=100?new LevelScore(percent,true):null;

        internal string Encode() => Seconds>0?"t:"+Seconds:HealthPercent>=0?"h:"+HealthPercent:Points+","+Stars;

        internal static LevelScore Decode(string value)
        {
            int score,stars;
            if (value.StartsWith("t:",StringComparison.Ordinal))
                return int.TryParse(value.Substring(2),out score)?TimeRecord(score):null;
            if (value.StartsWith("h:",StringComparison.Ordinal))
                return int.TryParse(value.Substring(2),out score)?HealthRecord(score):null;
            var pair=value.Split(',');
            return pair.Length==2 && int.TryParse(pair[0],out score) && score<=Data.LevelProgress.MaxScore &&
                int.TryParse(pair[1],out stars) ? Create(score,stars) : null;
        }
    }

    internal sealed class Slots
    {
        internal readonly Data[] Saves = new Data[3];
        internal readonly bool[] Missing = new bool[3];
        internal readonly int[] Totals = new int[3];
        readonly Dictionary<int,LevelScore[]> scores = new Dictionary<int,LevelScore[]>();
        readonly Dictionary<int,LevelScore[]> times = new Dictionary<int,LevelScore[]>();
        readonly Dictionary<int,bool[]> access = new Dictionary<int,bool[]>();

        internal static string FileAddress(int dlc,int slot)
        {
            // DIYLevel patches this very method to redirect DLC 15 to its JSON saves.
            var manager = GameUtils.RequireManager<SaveManager>();
            var path = AccessTools.Method(typeof(PCSaveManager), "GetFileAddress");
            var coop = Enum.Parse(path.GetParameters()[0].ParameterType, "CoopSlot");
            return (string)path.Invoke(manager,new object[] { coop,slot,dlc });
        }

        internal static bool FileMissing(string path)
        {
            // File.Exists also returns false on access errors. Only a missing
            // file or directory is valid evidence for creating a slot.
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("Invalid path", "path");
            try { File.GetAttributes(path); return false; }
            catch (FileNotFoundException) { return true; }
            catch (DirectoryNotFoundException) { return true; }
            catch (System.IO.IsolatedStorage.IsolatedStorageException)
            {
                // Unity 2017 Mono throws IsolatedStorageException from GetAttributes
                // when a save file does not exist yet. Confirm absence via its directory.
                string dir = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return true;
                return Directory.GetFiles(dir, Path.GetFileName(path)).Length == 0;
            }
        }

        internal Slots(Pack pack, Action<string> warn)
        {
            for (int slot = 0; slot < 3; slot++)
            {
                try
                {
                    var file = FileAddress(pack.Id,slot);
                    // Unity Mono can throw IsolatedStorageException for an unused slot.
                    if (FileMissing(file)) { Missing[slot] = true; continue; }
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
            Data fresh = null;
            for (int i = 0; i < 3; i++)
                if (Missing[i] && pack.Directory)
                {
                    fresh = new Data();
                    fresh.FillOut(pack.Directory);
                    break;
                }
            foreach (var level in pack.Levels)
            {
                var allowed = access[level.Index] = new bool[3];
                var labels = scores[level.Index] = new LevelScore[3];
                var best = times[level.Index] = new LevelScore[3];
                for (int i = 0; i < 3; i++)
                {
                    var save = Saves[i];
                    labels[i] = FormatScore(level,i);
                    best[i] = LevelScore.TimeRecord(save?.GetLevelProgress(level.Index)?.SurvivalModeTime??0);
                    allowed[i] = pack.Owned && (save == null
                        ? Missing[i] && (fresh != null ? CanPlay(level, fresh) : level.MatchesSceneIndex(pack.First))
                        : CanPlay(level, save));
                }
            }
        }

        // The native check consults the active session, which may belong to a different DLC.
        internal static bool CanPlay(Level level, Data save) =>
            CanPlayIndex(level.Pack, level.ResolveIndex(save), save);

        internal static bool CanPlayIndex(Pack pack, int index, Data save)
        {
            var progress = save.GetLevelProgress(index);
            if (progress.Completed) return true;
            if (index == pack.First) return true;
            var scene = pack.Directory.Scenes[index];
            if (!progress.Purchased && save.GetStarTotal() < scene.StarCost) return false;
            return Chain(pack.Directory, save, index, new HashSet<int>(), true);
        }

        static bool Chain(SceneDirectoryData directory, Data save, int index, HashSet<int> seen, bool allowGate = false)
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
                // Only the immediate story gate may be pending. Its kitchen prerequisites
                // must already be complete, even when previewing a different save.
                if ((previous.Completed || (allowGate && StoryGate(directory, parent, index))) &&
                    (!scene.IsHidden || previous.ObjectivesCompleted) &&
                    Chain(directory, save, parent, seen)) return true;
            }
            return root && !scene.IsHidden;
        }

        static bool StoryRoom(SceneDirectoryData.SceneDirectoryEntry room) =>
            Pack.IsThroneRoom(room) && room.ActuallyAllowed && !room.IsHidden && room.StarCost == 0 &&
            room.Label != null && room.Label.Contains("ThroneRoom");

        internal static bool StoryGate(SceneDirectoryData directory, int room, int kitchen)
        {
            var scenes = directory.Scenes;
            if (room < 0 || room >= scenes.Length || kitchen < 0 || kitchen >= scenes.Length ||
                !StoryRoom(scenes[room])) return false;
            var next = scenes[kitchen];
            return next != null && next.ActuallyAllowed && next.HasScoreBoundaries && !next.IsHidden &&
                Array.IndexOf(next.PreviousEntriesToUnlock, room) >= 0;
        }

        internal static int PendingRoom(SceneDirectoryData directory, Data save, int kitchen)
        {
            var scenes = directory.Scenes;
            if (save == null || kitchen < 0 || kitchen >= scenes.Length ||
                !scenes[kitchen].HasScoreBoundaries || !save.IsLevelComplete(kitchen)) return -1;
            for (int i = 0; i < scenes.Length; i++)
            {
                var room = scenes[i];
                if (!StoryRoom(room) || save.IsLevelComplete(i)) continue;
                // DLC openings and existing saves may still lack the incoming room.
                // DLC finales are themselves the New Game+ chain end.
                bool followsKitchen = Array.IndexOf(room.PreviousEntriesToUnlock, kitchen) >= 0;
                if (!StoryGate(directory, i, kitchen) &&
                    !(followsKitchen && (room.LevelChainEnd || OpensKitchen(directory, i)))) continue;
                if (Chain(directory, save, i, new HashSet<int>())) return i;
            }
            return -1;
        }

        static bool OpensKitchen(SceneDirectoryData directory, int room)
        {
            for (int i = 0; i < directory.Scenes.Length; i++)
                if (StoryGate(directory, room, i)) return true;
            return false;
        }

        internal bool Allowed(Level level, int slot = -1)
        {
            var flags = access[level.Index];
            return slot == -1 ? flags[0] || flags[1] || flags[2] : slot >= 0 && slot < 3 && flags[slot];
        }

        internal LevelScore Score(Level level, int slot) => scores[level.Index][slot];
        internal LevelScore BestTime(Level level,int slot) => times[level.Index][slot];

        LevelScore FormatScore(Level level, int slot)
        {
            if (level.IsThroneGroup) return null;
            var data = Saves[slot]?.GetLevelProgress(level.Index);
            if (data==null || data.HighScore==Data.LevelProgress.InvalidScore || data.HighScore<0) return null;
            if (level.IsHorde) return LevelScore.HealthRecord(LevelScore.HordePercent(data.HighScore));
            return LevelScore.Create(data.HighScore,Mathf.Clamp(data.ScoreStars,0,4));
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

        int revision;

        bool Survival(Level level) => level!=null&&(watching&&level.IsDiy
            ? panel.DiyModeIndex(level)==(int)GameModes.Kind.Survival : EffectiveMode(level)==GameModes.Kind.Survival);

        LevelScore LocalScore(Level level,int slot,bool survival)
        {
            if (level.IsDiy) return survival?diyCatalog.BestTime(level.Kitchen,slot):diyCatalog.LocalResults(level.Kitchen)[slot];
            var slots=GetSlots(level.Pack);
            return survival?slots.BestTime(level,slot):slots.Score(level,slot);
        }

        LevelScore ScoreAt(Level level,int player,int slot,bool survival,string query)
        {
            if (LocalColumn(player)) return LocalScore(level,slot,survival);
            var peerScores=remote[player].Get(PeerSteamId(player).m_SteamID,query);
            var record=peerScores?[slot];
            return record!=null&&(record.Seconds>0)==survival&&(survival||(record.HealthPercent>=0)==level.IsHorde)?record:null;
        }

        static string CurrentScore(Level level,int player,bool survival)
        {
            var users=ClientUserSystem.m_Users;
            var session=GameUtils.GetGameSession();
            if (!session || session.DLC!=level.StorageId || player>=users.Count) return "—";
            if (level.IsThroneGroup) return "—";
            GameProgress.HighScores.Score score=null;
            if (!session.HighScoreRepository.GetScore(users._items[player].Machine,level.Index,ref score)||score==null) return "—";
            if (survival) return LevelScore.TimeRecord(score.iSurvivalModeTime)?.Points??"—";
            if (score.iHighScore>=0 && score.iHighScore!=Data.LevelProgress.InvalidScore)
                return level.IsHorde ? LevelScore.HordePercent(score.iHighScore)+"%" : score.iHighScore.ToString();
            return "—";
        }
    }
}
