using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Bootstrap;
using HarmonyLib;
using LitJson;
using UnityEngine;

namespace LevelBrowser
{
    // All DIY sets share one survival file per slot, including on DIYLevel 0.12.
    internal sealed partial class DiyLibrary
    {
        sealed class SurvivalSave
        {
            public string version;
            public string[] levelDataJson;
            public string lastLevelEntered;
        }

        sealed class SurvivalLevel
        {
            public string sceneName;
            public string levelName;
            public int survivalModeTime;
        }

        static string saveDirectory;
        readonly Dictionary<int,Dictionary<string,SurvivalLevel>> timeFiles =
            new Dictionary<int,Dictionary<string,SurvivalLevel>>();

        internal LevelScore BestTime(Kitchen kitchen,int slot)
        {
            if (!timeFiles.TryGetValue(slot,out var times))
            {
                try
                {
                    times=ReadTimes(SurvivalPath(slot));
                }
                catch (Exception error)
                {
                    Debug.LogWarning("[LevelBrowser] Cannot read DIY survival times: "+error);
                    times=new Dictionary<string,SurvivalLevel>();
                }
                timeFiles.Add(slot,times);
            }
            SurvivalLevel result;
            return times.TryGetValue(kitchen.Scene,out result)?LevelScore.TimeRecord(result.survivalModeTime):null;
        }

        static string SurvivalPath(int slot)
        {
            if (slot<0 || slot>=3) throw new ArgumentOutOfRangeException(nameof(slot));
            return Path.Combine(saveDirectory,"DIYLevel_SaveFile_Survival_"+slot+".save");
        }

        static Dictionary<string,SurvivalLevel> ReadTimes(string file)
        {
            var best=new Dictionary<string,SurvivalLevel>(StringComparer.Ordinal);
            if (!File.Exists(file)) return best;
            var data=JsonMapper.ToObject<SurvivalSave>(File.ReadAllText(file));
            if (data?.levelDataJson==null) throw new FormatException("Missing DIY survival levelDataJson");
            foreach (string json in data.levelDataJson)
            {
                var entry=JsonMapper.ToObject<SurvivalLevel>(json);
                if (string.IsNullOrEmpty(entry?.sceneName)||LevelScore.TimeRecord(entry.survivalModeTime)==null)
                    throw new FormatException("Invalid DIY survival record");
                SurvivalLevel previous;
                if (!best.TryGetValue(entry.sceneName,out previous)||entry.survivalModeTime>previous.survivalModeTime)
                    best[entry.sceneName]=entry;
            }
            return best;
        }

        internal static void SaveTime(int slot,string scene,string name,LevelScore result,string version)
        {
            if (result==null||result.Seconds<=0||string.IsNullOrEmpty(scene)) return;
            string file=SurvivalPath(slot);
            var best=ReadTimes(file);
            SurvivalLevel previous;
            best.TryGetValue(scene,out previous);
            best[scene]=new SurvivalLevel {
                sceneName=scene,levelName=name,
                survivalModeTime=Math.Max(previous?.survivalModeTime??0,result.Seconds)
            };
            var keys=new List<string>(best.Keys);
            keys.Sort(StringComparer.Ordinal);
            var data=new SurvivalSave {
                version=version,lastLevelEntered=scene,
                levelDataJson=keys.ConvertAll(key=>JsonMapper.ToJson(best[key])).ToArray()
            };
            var writer=new JsonWriter { PrettyPrint=true,IndentValue=4 };
            JsonMapper.ToJson(data,writer);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file+".tmp",writer.ToString());
            if (File.Exists(file)) File.Replace(file+".tmp",file,null);
            else File.Move(file+".tmp",file);
        }

        static string SurvivalName(object current,string scene)
        {
            var sets=Catalog;
            foreach (var pair in sets)
            {
                var set=Property(pair,"Value");
                if (set==null || (current!=null && current!=set)) continue;
                foreach (var info in (Array)Field(set,"levelInfos"))
                    if (Text(info,"sceneName")==scene)
                        return Text(set,"levelSetName")+"/"+Text(info,"levelName");
            }
            return scene;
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
                    var plugin=Chainloader.PluginInfos["dev.gua.overcooked.diylevel"];
                    EnsureStaticBindings();
                    var set=Bundles?.SessionSet;
                    if (Bundles!=null && set==null) return;
                    string scene=variants[0].SceneName;
                    SaveTime(session.SaveSlot,scene,SurvivalName(set,scene),
                        LevelScore.TimeRecord(score.iSurvivalModeTime),plugin.Metadata.Version.ToString());
                }
                catch (Exception error)
                {
                    Debug.LogWarning("[LevelBrowser] Cannot store DIY survival times: "+error);
                }
            }
        }
    }
}
