using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace LevelBrowser
{
    internal sealed partial class DiyLibrary
    {
        // The optional experience plugin normally supplies cached local scores.
        // Without it, read the same DIYLevel save model without starting a session.
        readonly Dictionary<string,string[]> localResults=new Dictionary<string,string[]>();

        internal string[] LocalResults(Kitchen item)
        {
            string[] values;
            if (scores==null&&!checkedSlots) Empty(0);
            if (localResults.TryGetValue(item.Scene,out values)) return values;
            values=new string[3];
            if (scores!=null)
            {
                var records=(Array)read.Invoke(scores,new object[]{item.Scene});
                if (records!=null)
                    for(int i=0;i<Math.Min(3,records.Length);i++)
                    {
                        var record=records.GetValue(i);
                        if (record!=null&&Field(record,"Status").ToString()=="Record")
                            values[i]=Format((int)Field(record,"Score"),(int)Field(record,"Stars"));
                    }
            }
            localResults[item.Scene]=values;
            return values;
        }

        static string Format(int score,int stars) =>
            score<0||stars<0||stars>4?null:score+"\n"+new string('★',stars);

        void ReadLocalFile(Type manager,string file,int slot)
        {
            try
            {
                var data=JsonUtility.FromJson(File.ReadAllText(file),AccessTools.Inner(manager,"DIYLevelSaveData"));
                var levelType=AccessTools.Inner(manager,"LevelData");
                var entries=new Dictionary<string,string>();
                foreach(string json in (string[])Field(data,"levelDataJson"))
                {
                    object level=JsonUtility.FromJson(json,levelType);
                    string scene=Text(level,"sceneName");
                    if (string.IsNullOrEmpty(scene)) continue;
                    entries[scene]=entries.ContainsKey(scene)?null:Format((int)Field(level,"highScore"),(int)Field(level,"stars"));
                }
                foreach(var pair in entries)
                {
                    if (!localResults.ContainsKey(pair.Key)) localResults[pair.Key]=new string[3];
                    localResults[pair.Key][slot]=pair.Value;
                }
            }
            catch(Exception error)
            {
                Debug.LogWarning("[LevelBrowser] Cannot preview DIY slot "+(slot+1)+": "+error.Message);
            }
        }
    }
}
