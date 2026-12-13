using System;
using System.Collections.Generic;
using System.Text;
using BepInEx.Configuration;
using UnityEngine;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        ConfigEntry<string> favorites;
        HashSet<string> pins;
        readonly List<string> pinOrder=new List<string>();
        int favoriteFilter;
        string favoriteQuery="";
        DiyLibrary diyCatalog;

        // Keep delimiters in user-provided scene names out of the config list.
        internal static string KitchenKey(string package,string scene)
        {
            return "diy:"+Convert.ToBase64String(Encoding.UTF8.GetBytes(package))+
                ":"+Convert.ToBase64String(Encoding.UTF8.GetBytes(scene));
        }

        internal static List<Level> OrderedFavorites(IEnumerable<string> keys,List<Level> available,int filter)
        {
            var lookup=new Dictionary<string,Level>();
            foreach(var entry in available)
                if (!lookup.ContainsKey(entry.Key)) lookup.Add(entry.Key,entry);
            var list=new List<Level>();
            foreach(string key in keys)
            {
                Level entry;
                if (lookup.TryGetValue(key,out entry)&&(filter==0||filter==(entry.IsDiy?2:1))) list.Add(entry);
            }
            return list;
        }

        void InitFavorites()
        {
            favorites = Config.Bind("Browser", "Pinned", "", "Favorite levels in selection order");
            pins=new HashSet<string>();
            foreach(var key in favorites.Value.Split(','))
                if (key.Length>0&&pins.Add(key)) pinOrder.Add(key);
        }

        List<Level> VisibleLevels(int n)
        {
            var list = new List<Level>();
            if (n == 0)
            {
                foreach (var pack in packs)
                    foreach (var level in pack.Levels)
                        if (ActivePins.Contains(level.Key)) list.Add(level);
                if (watching||mapRoot) return list;
                if (DiyLibrary.Installed&&favoriteFilter!=1&&pinOrder.Exists(k=>k.StartsWith("diy:",StringComparison.Ordinal)))
                {
                    if (diyCatalog==null) diyCatalog=new DiyLibrary();
                    diyCatalog.Refresh();
                    foreach(var set in diyCatalog.Sets)
                        foreach(var item in set.Items)
                            if (pins.Contains(item.Key))
                                list.Add(new Level {Key=item.Key,Name=item.Name,DiySet=set,Kitchen=item});
                }
                list=OrderedFavorites(pinOrder,list,favoriteFilter);
                if (favoriteQuery.Length!=0)
                    list.RemoveAll(level=>!MatchesFavorite(level,favoriteQuery));
                return list;
            }
            else list.AddRange(packs[n].Levels);
            return list;
        }

        internal static bool MatchesFavorite(Level level,string query)
        {
            var origin=level.IsDiy?level.DiySet.Name+" "+level.DiySet.Author:level.Pack.Name;
            return (level.Name+" "+origin).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0;
        }

        void TogglePin(string key)
        {
            if (pins.Add(key)) pinOrder.Add(key);
            else { pins.Remove(key); pinOrder.Remove(key); }
            favorites.Value=string.Join(",",pinOrder.ToArray());
        }

        void RefreshFavorites()
        {
            string key=SelectedRow?.Key;
            rows=VisibleLevels(0);
            int match=rows.FindIndex(l=>l.Key==key);
            index=match>=0?match:Mathf.Clamp(index,0,Math.Max(0,rows.Count-1));
            KeepVisible();
        }

        void Pin(Level level)
        {
            if (level==null) return;
            TogglePin(level.Key);
            if (group==0) RefreshFavorites();
            else revision++;
        }
    }
}
