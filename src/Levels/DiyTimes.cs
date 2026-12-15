using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Bootstrap;
using HarmonyLib;
using LitJson;
using UnityEngine;

namespace LevelBrowser
{
    // DIYLevel 0.11.1 serializes stars and highScore only. Keep the native
    // survival result alongside its slot without changing the DIY save schema.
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

        readonly Dictionary<string,SurvivalLevel>[] times=new Dictionary<string,SurvivalLevel>[3];

        internal LevelScore BestTime(Kitchen kitchen,int slot)
        {
            if (Empty(slot)) return null;
            if (times[slot]==null)
            {
                try { times[slot]=ReadTimes(savePaths[slot]); }
                catch (Exception error)
                {
                    Debug.LogWarning("[LevelBrowser] Cannot read DIY survival times: "+error);
                    times[slot]=new Dictionary<string,SurvivalLevel>();
                }
            }
            SurvivalLevel result;
            return times[slot].TryGetValue(kitchen.Scene,out result)?LevelScore.TimeRecord(result.survivalModeTime):null;
        }

        static string SurvivalPath(string path)
        {
            string name=Path.GetFileName(path);
            for(int slot=0;slot<3;slot++)
                if (string.Equals(name,"DIYLevel_SaveFile_"+slot+".save",StringComparison.OrdinalIgnoreCase))
                    return Path.Combine(Path.GetDirectoryName(path),"DIYLevel_SaveFile_Survival_"+slot+".save");
            throw new ArgumentException("Unexpected DIY save filename: "+name);
        }

        static Dictionary<string,SurvivalLevel> ReadTimes(string path)
        {
            var best=new Dictionary<string,SurvivalLevel>(StringComparer.Ordinal);
            string file=SurvivalPath(path);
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

        internal static void SaveTime(string path,string scene,string name,LevelScore result,string version)
        {
            if (result==null||result.Seconds<=0||string.IsNullOrEmpty(scene)||!File.Exists(path)) return;
            var best=ReadTimes(path);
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
            string file=SurvivalPath(path);
            File.WriteAllText(file+".tmp",writer.ToString());
            if (File.Exists(file)) File.Replace(file+".tmp",file,null);
            else File.Move(file+".tmp",file);
        }

        static string SurvivalName(Type manager,string scene)
        {
            var sets=(System.Collections.IEnumerable)AccessTools.Field(manager,"levelSetInfos").GetValue(null);
            foreach (var pair in sets)
            {
                var set=Property(pair,"Value");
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
                    var manager=plugin.Instance.GetType().Assembly.GetType("OC2DIYLevel.DIYLevelAssetBundleManager",true);
                    string scene=variants[0].SceneName;
                    SaveTime(Slots.FileAddress(15,session.SaveSlot),scene,SurvivalName(manager,scene),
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
