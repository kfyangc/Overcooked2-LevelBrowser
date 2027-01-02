using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace LevelBrowser
{
    // Keep the optional DIYLevel types out of the assembly's load-time dependencies.
    internal sealed partial class DiyLibrary
    {
        static bool Contains(string value, string term) =>
            !string.IsNullOrEmpty(value) && value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;

        internal sealed class Kitchen
        {
            internal object Info, Set;
            internal string Folder;
            internal string CoverKey;
            internal bool NoCover;
            internal string Name, OtherName, Scene, Key, VersionKey;
            internal Sprite Image;
            internal LevelScore[] Results;

            internal void SetKeys(DiyMapIdentity identity)
            {
                Key=Browser.KitchenKey(identity.Key,Scene);
                VersionKey=string.IsNullOrEmpty(identity.VersionUid)?null:Browser.KitchenKey(identity.VersionUid,Scene);
            }
        }

        internal sealed class Collection
        {
            internal DiyMapIdentity Identity;
            internal string Name, Author, Version, PinKey;
            internal int Completed = -1;
            internal int[] Totals;
            internal Report Availability;
            internal readonly List<Kitchen> Items = new List<Kitchen>();
            internal Collection Source;
            internal string Chinese, English;
            string lastQuery;
            List<Kitchen> results;

            // Filter before search and cover selection, without mutating shared kitchen objects.
            internal Collection VisibleItems(Predicate<Kitchen> include)
            {
                if (Items.TrueForAll(include)) return this;
                var visible=new Collection {
                    Identity=Identity, Name=Name, Author=Author, Version=Version, PinKey=PinKey,
                    Chinese=Chinese, English=English, Source=Source??this
                };
                visible.Items.AddRange(Items.FindAll(include));
                return visible;
            }

            // Pack terms apply to every kitchen. The rest must match the same kitchen.
            internal List<Kitchen> Search(string query)
            {
                if (query.Length == 0) return Items;
                if (lastQuery == query) return results;
                var matches = Items;
                foreach (string term in query.Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (Contains(Chinese ?? Name, term) || Contains(English, term) || Contains(Author, term)) continue;
                    matches = matches.FindAll(k => Contains(k.Name, term) || Contains(k.OtherName, term));
                    if (matches.Count == 0) break;
                }
                lastQuery = query;
                return results = matches;
            }

            internal bool MatchesMetadata(string query) => Search(query) == Items;
            internal bool Matches(string query) => MatchesMetadata(query) || Search(query).Count > 0;
        }

        internal readonly List<Collection> Sets = new List<Collection>();
        internal static readonly DiyCovers Covers = new DiyCovers();
        internal static DiyBundles Bundles { get; private set; }
        readonly MethodInfo select;
        CatalogBatch snapshot;
        internal bool Loading => snapshot==null;
        bool? lastChinese;

        static FieldInfo cachedCatalogField;
        static IList Catalog => Bundles != null ? Bundles.Catalog : cachedCatalogField?.GetValue(null) as IList;
        static PropertyInfo cachedInitializedProp;
        static bool staticBindingsLookedUp;
        static CatalogBatch currentBatch;
        static DiyCatalogSnapshot cachedLocalSnapshot;

        internal static bool Installed => Chainloader.PluginInfos.ContainsKey("dev.gua.overcooked.diylevel");
        internal static string DisplayName(string zh, string en) =>
            string.IsNullOrEmpty(zh) ? en : string.IsNullOrEmpty(en) ? zh : Words.IsChinese ? zh : en;

        static object Field(object obj, string key) => AccessTools.Field(obj.GetType(), key).GetValue(obj);
        static object Property(object obj, string key) => AccessTools.Property(obj.GetType(), key).GetValue(obj, null);
        static string Text(object obj, string key) => Field(obj, key) as string ?? "";

        static void EnsureStaticBindings()
        {
            if (staticBindingsLookedUp || !Installed) return;
            var plugin = Chainloader.PluginInfos["dev.gua.overcooked.diylevel"].Instance;
            if (!plugin) return;
            saveDirectory=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(plugin.GetType().Assembly.Location),"savefiles");
            var modern = plugin.GetType().Assembly.GetType("OC2DIYLevel.LevelSetBundles.DIYLevelAssetBundleManager");
            if (modern != null)
            {
                Bundles = new DiyBundles(modern);
                staticBindingsLookedUp = true;
                return;
            }
            staticBindingsLookedUp = true;
            var manager = plugin.GetType().Assembly.GetType("OC2DIYLevel.DIYLevelAssetBundleManager", false);
            if (manager != null)
            {
                cachedCatalogField = AccessTools.Field(manager, "levelSetInfos");
                cachedInitializedProp = AccessTools.Property(manager, "IsInitialized");
            }
        }

        sealed class CatalogRow
        {
            internal object Native;
            internal string Folder, Warning;
            internal DiyMetadata Data;
        }

        // One ordered snapshot for the lobby and the UI. The worker never
        // dereferences Unity objects or replaces a native session object.
        sealed class CatalogBatch
        {
            internal readonly CatalogRow[] Rows;
            internal volatile bool Ready;

            internal CatalogBatch(IList raw)
            {
                Rows=new CatalogRow[raw.Count];
                for (int i=0;i<Rows.Length;i++)
                    Rows[i]=new CatalogRow { Native=Property(raw[i],"Value"), Folder=(string)Property(raw[i],"Key") };
                if (Rows.Length==0 || !System.Threading.ThreadPool.QueueUserWorkItem(Load)) Ready=true;
            }

            internal bool Matches(IList raw)
            {
                if (Rows.Length!=raw.Count) return false;
                for (int i=0;i<Rows.Length;i++)
                    if (!ReferenceEquals(Rows[i].Native,Property(raw[i],"Value")) ||
                        Rows[i].Folder!=(string)Property(raw[i],"Key")) return false;
                return true;
            }

            void Load(object state)
            {
                foreach (var row in Rows)
                {
                    try { row.Data=DiyMetadata.Load(row.Folder,out row.Warning); }
                    catch (Exception error) { row.Warning=error.Message; }
                }
                Ready=true;
            }
        }

        internal static void ResetSnapshotCache() => cachedLocalSnapshot=null;

        internal static bool IsCatalogLoading()
        {
            if (!Installed) return false;
            EnsureStaticBindings();
            bool ready=Bundles!=null ? Bundles.Ready : cachedCatalogField!=null &&
                (cachedInitializedProp==null || (bool)cachedInitializedProp.GetValue(null,null));
            var raw=ready ? Catalog : null;
            if (raw==null)
            {
                currentBatch=null;
                ResetSnapshotCache();
                return true;
            }
            if (currentBatch==null || !currentBatch.Matches(raw))
            {
                currentBatch=new CatalogBatch(raw);
                ResetSnapshotCache();
            }
            return !currentBatch.Ready;
        }

        static IEnumerable<Collection> Collections(CatalogBatch batch)
        {
            foreach (var row in batch.Rows)
            {
                if (row.Warning!=null)
                {
                    Debug.LogWarning("[LevelBrowser] "+row.Folder+"/metadata.json: "+row.Warning);
                    row.Warning=null;
                }
                var group=ReadCollection(row.Native,row.Data,row.Folder);
                if (group!=null) yield return group;
            }
        }

        internal static DiyCatalogSnapshot CaptureLocalSnapshot()
        {
            if (!Installed) return new DiyCatalogSnapshot(false,null);
            if (IsCatalogLoading()) return new DiyCatalogSnapshot(true,null);
            if (cachedLocalSnapshot!=null) return cachedLocalSnapshot;
            var entries=new List<DiyCatalogEntry>();
            foreach (var group in Collections(currentBatch))
            {
                var entry=new DiyCatalogEntry(group.Identity);
                entry.AddVersion(group.Version);
                foreach (var kitchen in group.Items) entry.Scenes.Add(kitchen.Scene);
                entries.Add(entry);
            }
            return cachedLocalSnapshot=new DiyCatalogSnapshot(false,entries);
        }

        internal DiyLibrary()
        {
            EnsureStaticBindings();
            if (Bundles != null) return;
            var plugin = Chainloader.PluginInfos["dev.gua.overcooked.diylevel"].Instance;
            var assembly = plugin.GetType().Assembly;
            select = AccessTools.Method(assembly.GetType("OC2DIYLevel.DIYLevelEntryUI", true), "OnLevelSelected");
        }

        internal bool Refresh()
        {
            Words.Refresh();
            var next=IsCatalogLoading() ? null : currentBatch;
            if (next==snapshot && lastChinese==Words.IsChinese) return false;
            lastChinese=Words.IsChinese;
            Sets.Clear();
            libraryTotals=null;
            if (next!=null) Sets.AddRange(Collections(next));
            snapshot=next;
            return true;
        }

        // Both the UI and the lobby must reject the same empty or invalid kitchens.
        static Collection ReadCollection(object set,DiyMetadata data,string folder)
        {
            if (set == null || (set is UnityEngine.Object obj && !obj)) return null;
            var items = Field(set, "levelInfos") as Array;
            if (items == null) return null;
            // A hot replacement may have changed the files since the plugin
            // built its directory. Only expose kitchens the session can resolve.
            if (data!=null)
            {
                if (items.Length!=data.Levels.Length) data=null;
                else for (int i=0;i<items.Length;i++)
                {
                    var info=items.GetValue(i);
                    if (info==null || Text(info,"sceneName")!=data.Levels[i].sceneName)
                    {
                        data=null;
                        break;
                    }
                }
            }
            var zh = data?.levelSetNameZH ?? Text(set,"levelSetNameZH");
            var en = data?.levelSetName ?? Text(set,"levelSetName");
            var group = new Collection
            {
                Name = DisplayName(zh, en),
                Chinese = zh,
                English = en,
                Author = data?.author ?? Text(set,"author"),
                Version = (data?.version ?? Text(set,"version")).Trim()
            };
            var baseUid=data?.baseUID ?? AccessTools.Field(set.GetType(),"baseUID")?.GetValue(set) as string;
            string uid=data?.uid ?? Text(set,"uid");
            group.Identity = new DiyMapIdentity(zh, en, group.Author, baseUid, uid);
            if (!group.Identity.IsValid) return null;
            string identity = group.Identity.Key;
            group.PinKey = Browser.CollectionKey(identity);
            string stamp=folder+"|"+uid+"|"+group.Version+"|"+data?.infoBundleLastWriteTime+"|";
            for (int i=0;i<items.Length;i++)
            {
                var item=items.GetValue(i);
                var level=data?.Levels[i];
                if (item == null || (item is UnityEngine.Object unityItem && !unityItem)) continue;
                string scene = level?.sceneName ?? Text(item,"sceneName");
                if (scene.Length == 0) continue;
                string chinese=level?.levelNameZH ?? Text(item,"levelNameZH");
                string english=level?.levelName ?? Text(item,"levelName");
                string title = DisplayName(chinese, english);
                var kitchen=new Kitchen
                {
                    Info = item, Set = set, Folder=folder, CoverKey=stamp+scene,
                    Scene = scene,
                    Name = title.Length == 0 ? scene : title,
                    OtherName = title == chinese ? english : chinese
                };
                kitchen.SetKeys(group.Identity);
                group.Items.Add(kitchen);
            }
            return group.Items.Count == 0 ? null : group;
        }

        internal int Stars(Kitchen kitchen, int slot) => LocalResults(kitchen)[slot]?.Stars ?? 0;

        internal int Progress(Collection group)
        {
            if (group.Items.Count == 0) return -1;
            if (group.Completed >= 0) return group.Completed;
            return group.Completed = group.Items.FindAll(k => Array.Exists(LocalResults(k), v => v != null)).Count;
        }

        internal void Launch(Kitchen item, FrontendRootMenu root, Harmony hooks)
        {
            // DIYLevel dereferences the carousel handler before invoking Show.
            // Its normal menu only binds that handler in FrontendDLCMenu.Show.
            var field = AccessTools.Field(select.DeclaringType, "dlcSelectButton");
            var original = (DlcSelectButton)field.GetValue(null);
            var dlc = root.GetComponentInChildren<FrontendDLCMenu>(true);
            var button = original ? original : root.GetComponentInChildren<DlcSelectButton>(true);
            if (!dlc || !button) throw new InvalidOperationException("Missing DIYLevel DLC carousel");
            var handler = AccessTools.Field(typeof(DlcSelectButton), "m_buttonHandler");
            var before = handler.GetValue(button);
            try
            {
                field.SetValue(null, button);
                handler.SetValue(button, dlc);
                EmcPicker.Select(hooks,select,item.Scene);
            }
            finally
            {
                handler.SetValue(button, before);
                field.SetValue(null, original);
            }
        }

        internal sealed class Report
        {
            internal string Status, Details;
            internal bool Blocked, Warn;
            internal bool NeedsConfirmation => Filter==3;
            internal int Filter;
        }

        // Only a complete set of matching reports qualifies for "ready".
        internal static int Category(int expected, int matching, bool missing, bool mismatch, bool pending)
        {
            if (missing) return 2;
            if (pending) return 4;
            if (mismatch) return 3;
            return matching == expected ? 1 : 4;
        }
    }
}
