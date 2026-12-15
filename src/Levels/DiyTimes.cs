using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace LevelBrowser
{
    // DIYLevel 0.11.1 serializes stars and highScore only. Keep the native
    // survival result alongside its slot without changing the DIY save schema.
    internal sealed partial class DiyLibrary
    {
        readonly Dictionary<string,LevelScore>[] times=new Dictionary<string,LevelScore>[3];

        internal LevelScore BestTime(Kitchen kitchen,int slot)
        {
            if (Empty(slot)) return null;
            if (times[slot]==null)
            {
                try { times[slot]=ReadTimes(savePaths[slot]); }
                catch (Exception error)
                {
                    Debug.LogWarning("[LevelBrowser] Cannot read DIY survival times: "+error);
                    times[slot]=new Dictionary<string,LevelScore>();
                }
            }
            LevelScore result;
            return times[slot].TryGetValue(Browser.SceneToken(kitchen.Scene),out result)?result:null;
        }

        const string Suffix=".lb-times";

        static Dictionary<string,LevelScore> ReadTimes(string path)
        {
            var best=new Dictionary<string,LevelScore>();
            if (!File.Exists(path+Suffix)) return best;
            var lines=File.ReadAllLines(path+Suffix);
            // Recreating a deleted slot starts a new set of records.
            if (lines.Length==0||lines[0]!=File.GetCreationTimeUtc(path).Ticks.ToString()) return best;
            for(int i=1;i<lines.Length;i++)
            {
                int split=lines[i].IndexOf('|');
                if (split<=0) continue;
                var score=LevelScore.Decode(lines[i].Substring(split+1));
                if (score!=null&&score.Seconds>0) best[lines[i].Substring(0,split)]=score;
            }
            return best;
        }

        internal static void SaveTime(string path,string scene,LevelScore result)
        {
            if (result==null||result.Seconds<=0||string.IsNullOrEmpty(scene)||!File.Exists(path)) return;
            var best=ReadTimes(path);
            string key=Browser.SceneToken(scene);
            LevelScore previous;
            if (best.TryGetValue(key,out previous)&&previous.Seconds>=result.Seconds) return;
            best[key]=result;
            var lines=new List<string>{File.GetCreationTimeUtc(path).Ticks.ToString()};
            foreach(var entry in best) lines.Add(entry.Key+"|"+entry.Value.Encode());
            string file=path+Suffix;
            File.WriteAllLines(file+".tmp",lines.ToArray());
            if (File.Exists(file)) File.Replace(file+".tmp",file,null);
            else File.Move(file+".tmp",file);
        }

        // Survival has its own outro. DIYLevel's CoopStarRatingUIController
        // save hook only runs for campaign scores.
        [HarmonyPatch(typeof(GameProgress),"RecordLevelScore")]
        static class SaveSurvival
        {
            static void Postfix(GameProgress __instance,GameProgress.HighScores.Score score)
            {
                if (score==null||score.iSurvivalModeTime<=0||!Installed) return;
                try
                {
                    var session=GameUtils.GetGameSession();
                    if (!session||session.DLC!=15||session.Progress!=__instance||
                        session.SaveSlot<0||session.SaveSlot>=3) return;
                    var scenes=__instance.GetSceneDirectory().Scenes;
                    if (score.iLevelID<0||score.iLevelID>=scenes.Length) return;
                    var variants=scenes[score.iLevelID].SceneVarients;
                    if (variants==null||variants.Length==0) return;
                    SaveTime(Slots.FileAddress(15,session.SaveSlot),variants[0].SceneName,
                        LevelScore.TimeRecord(score.iSurvivalModeTime));
                }
                catch (Exception error)
                {
                    Debug.LogWarning("[LevelBrowser] Cannot store DIY survival times: "+error);
                }
            }
        }
    }
}
