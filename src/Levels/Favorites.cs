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
        ConfigEntry<string> collectionConfig;
        HashSet<string> collectionPins;
        HashSet<string> pins;
        readonly List<string> pinOrder=new List<string>();
        int favoriteFilter;
        DiyLibrary diyCatalog;
        bool pendingDiyPreferences;
        float nextPreferenceCheck;

        // Keep delimiters in user-provided scene names out of the config list.
        internal static string CollectionKey(string package) => "diy:"+Convert.ToBase64String(Encoding.UTF8.GetBytes(package));

        internal static string KitchenKey(string package,string scene)
        {
            return CollectionKey(package)+":"+Convert.ToBase64String(Encoding.UTF8.GetBytes(scene));
        }

        internal static void PinnedFirst(List<DiyLibrary.Collection> sets,HashSet<string> pinned)
        {
            if (pinned.Count==0) return;
            var first=sets.FindAll(s=>pinned.Contains(s.PinKey));
            if (first.Count==0) return;
            sets.RemoveAll(s=>pinned.Contains(s.PinKey));
            sets.InsertRange(0,first);
        }

        void ToggleCollectionPin(string key)
        {
            if (!collectionPins.Add(key)) collectionPins.Remove(key);
            SaveCollectionPins();
        }

        void SaveCollectionPins() => collectionConfig.Value=string.Join(",",new List<string>(collectionPins).ToArray());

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
            collectionConfig=Config.Bind("Browser","PinnedCollections","",
                new ConfigDescription("DIY collections shown first in the library",null,ConfigSettings.HiddenTag));
            collectionPins=new HashSet<string>(collectionConfig.Value.Split(','));
            collectionPins.Remove("");
            favorites = Config.Bind("Browser", "Pinned", "",
                new ConfigDescription("Favorite levels in selection order", null, ConfigSettings.HiddenTag));
            pins=new HashSet<string>();
            foreach(var key in favorites.Value.Split(','))
                if (key.Length>0&&pins.Add(key)) pinOrder.Add(key);
        }

        bool HasDiyFavorites => pinOrder.Exists(k=>k.StartsWith("diy:",StringComparison.Ordinal));

        // Capture legacy IDs before the next map update even if the player never opens the DIY tab.
        void CheckSavedDiyPreferences()
        {
            if (!pendingDiyPreferences||!root||Time.unscaledTime<nextPreferenceCheck) return;
            nextPreferenceCheck=Time.unscaledTime+1;
            try
            {
                if (!DiyLibrary.Installed) { pendingDiyPreferences=false; return; }
                if (!DiyLibrary.IsCatalogLoading()) RefreshDiyCatalog();
            }
            catch (Exception e)
            {
                pendingDiyPreferences=false;
                Logger.LogWarning("[DIY] Could not migrate saved preferences: "+e);
            }
        }

        bool RefreshDiyCatalog()
        {
            if (diyCatalog==null) diyCatalog=new DiyLibrary();
            bool changed=diyCatalog.Refresh();
            if (changed) visibility.Invalidate();
            if (!changed&&!pendingDiyPreferences) return false;
            // A partial startup catalog cannot resolve duplicate IDs reliably.
            if (DiyLibrary.IsCatalogLoading()) { pendingDiyPreferences=true; return changed; }
            pendingDiyPreferences=false;
            ApplyDiyPreferences(diyCatalog.Sets);
            return true;
        }

        void ApplyDiyPreferences(List<DiyLibrary.Collection> local)
        {
            var migration=new DiyPreferenceMigration(local,collectionPins,randomPool.Selected);
            visibility.Migrate(migration);
            if (migration.MigrateFavorites(pinOrder,pins)) favorites.Value=string.Join(",",pinOrder.ToArray());
            if (migration.MigrateCollections(collectionPins)) SaveCollectionPins();
            var range=randomPool.Selected;
            if (migration.MigrateCollections(range)) randomPool.Selected=range;
        }

        List<DiyLibrary.Collection> FavoriteSets(bool refresh)
        {
            if (!DiyLibrary.Installed) return null;
            if (diyCatalog==null||refresh) RefreshDiyCatalog();
            return diyCatalog.Sets;
        }

        internal static List<Level> LoadedFavorites(List<Pack> packs,List<DiyLibrary.Collection> sets,
            HashSet<string> keys,bool hostView)
        {
            var list=new List<Level>();
            if (keys.Count==0) return list;
            foreach (var pack in packs)
                foreach (var level in pack.Levels)
                    if ((hostView||level.CanFavorite)&&keys.Contains(level.Key)) list.Add(level);
            if (sets!=null)
                foreach(var set in sets)
                    foreach(var item in set.Items)
                        if (keys.Contains(item.Key)) list.Add(Level.FromKitchen(set,item));
            return list;
        }

        List<Level> LocalFavorites()
        {
            // Counting must not consume a catalog change before the grid can refresh.
            var sets=HasDiyFavorites?FavoriteSets(false):null;
            return visibility.Filter(OrderedFavorites(pinOrder,LoadedFavorites(packs,sets,pins,false),0),false);
        }

        List<Level> VisibleLevels(int n)
        {
            var list = new List<Level>();
            if (n == 0)
            {
                if (!watching&&favoriteFilter==TeamFilter)
                {
                    foreach(string key in suggestions)
                    {
                        if (visibility.Hidden.Contains(key)) continue;
                        var level=FindKitchen(key);
                        if (level!=null) list.Add(level);
                    }
                    return list;
                }
                bool hasDiy=watching?sharedFavorites!=null&&sharedFavorites.Stars.Count>0:HasDiyFavorites;
                var sets=favoriteFilter!=1&&hasDiy?FavoriteSets(true):null;
                list=LoadedFavorites(packs,sets,ActivePins,watching);
                if (watching&&sharedFavorites==null) return list;
                if (watching) return OrderedFavorites(sharedFavorites.Order,list,favoriteFilter);
                return visibility.Filter(OrderedFavorites(pinOrder,list,favoriteFilter),false);
            }
            else list.AddRange(packs[n].Levels);
            return visibility.Filter(list,watching);
        }

        void TogglePin(string key)
        {
            if (pins.Add(key)) pinOrder.Add(key);
            else { pins.Remove(key); pinOrder.Remove(key); }
            favorites.Value=string.Join(",",pinOrder.ToArray());
        }

        void RefreshFavorites()
        {
            string key=watching&&sharedFavorites!=null?sharedFavorites.SelectedKey:SelectedRow?.Key;
            rows=VisibleLevels(0);
            int match=rows.FindIndex(l=>l.Key==key);
            index=match>=0?match:Mathf.Clamp(index,0,Math.Max(0,rows.Count-1));
            KeepVisible();
        }

        void Pin(Level level)
        {
            if (level==null || !level.CanFavorite) return;
            TogglePin(level.Key);
            if (group==0) RefreshFavorites();
            else revision++;
        }
    }
}
