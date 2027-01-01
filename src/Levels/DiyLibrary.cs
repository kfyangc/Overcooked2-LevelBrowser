using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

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
            internal string BundlePath;
            internal List<Kitchen> Siblings;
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
        internal static DiyBundles Bundles { get; private set; }
        readonly MethodInfo select, preview;
        readonly FieldInfo boundImage, boundKey;
        object[] snapshot = new object[0];
        bool? lastChinese;

        static FieldInfo cachedCatalogField;
        static IList Catalog => Bundles != null ? Bundles.Catalog : cachedCatalogField?.GetValue(null) as IList;
        static PropertyInfo cachedInitializedProp;
        static FieldInfo cachedFastInitLoadingField, cachedFastInitPreparingField;
        static bool staticBindingsLookedUp;
        static object[] cachedSnapshotRefs = new object[0];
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
            var fastInit = AccessTools.TypeByName("DIYLevelFastInit.FastInitPlugin");
            if (fastInit != null)
            {
                cachedFastInitLoadingField = AccessTools.Field(fastInit, "Loading");
                cachedFastInitPreparingField = AccessTools.Field(fastInit, "InfoFilesPreparing");
            }
        }

        internal static void ResetSnapshotCache()
        {
            cachedSnapshotRefs = new object[0];
            cachedLocalSnapshot = null;
        }

        internal static bool IsCatalogLoading()
        {
            if (!Installed) return false;
            EnsureStaticBindings();
            if (Bundles != null) return !Bundles.Ready;
            if (cachedCatalogField == null) return true;
            if (cachedInitializedProp != null && !(bool)cachedInitializedProp.GetValue(null, null)) return true;
            if (cachedFastInitLoadingField != null && cachedFastInitLoadingField.GetValue(null) is bool loading && loading)
                return true;
            if (cachedFastInitPreparingField != null && cachedFastInitPreparingField.GetValue(null) is bool preparing && preparing)
                return true;
            return false;
        }

        internal static DiyCatalogSnapshot CaptureLocalSnapshot()
        {
            if (!Installed) return new DiyCatalogSnapshot(false, null);
            EnsureStaticBindings();
            if (IsCatalogLoading())
            {
                cachedSnapshotRefs = new object[0];
                cachedLocalSnapshot = null;
                return new DiyCatalogSnapshot(true, null);
            }

            var raw = Catalog;
            int count = raw == null ? 0 : raw.Count;
            bool same = cachedLocalSnapshot != null && count == cachedSnapshotRefs.Length;
            var currentRefs = same ? cachedSnapshotRefs : new object[count];
            for (int i = 0; i < count; i++)
            {
                var set = Property(raw[i], "Value");
                if (same && !ReferenceEquals(set, cachedSnapshotRefs[i]))
                {
                    same = false;
                    currentRefs = new object[count];
                    Array.Copy(cachedSnapshotRefs, currentRefs, i);
                }
                if (!same) currentRefs[i] = set;
            }
            if (same) return cachedLocalSnapshot;

            var entries = new List<DiyCatalogEntry>();
            for (int i = 0; i < count; i++)
            {
                var group = ReadCollection(currentRefs[i]);
                if (group == null) continue;
                var entry = new DiyCatalogEntry(group.Identity);
                entry.AddVersion(group.Version);
                foreach (var kitchen in group.Items) entry.Scenes.Add(kitchen.Scene);
                entries.Add(entry);
            }
            cachedSnapshotRefs = currentRefs;
            return cachedLocalSnapshot = new DiyCatalogSnapshot(false, entries);
        }

        internal DiyLibrary()
        {
            EnsureStaticBindings();
            if (Bundles != null) return;
            var plugin = Chainloader.PluginInfos["dev.gua.overcooked.diylevel"].Instance;
            var assembly = plugin.GetType().Assembly;
            select = AccessTools.Method(assembly.GetType("OC2DIYLevel.DIYLevelEntryUI", true), "OnLevelSelected");
            var fast = AccessTools.TypeByName("DIYLevelFastInit.OnDemandResources");
            if (fast != null)
            {
                preview = AccessTools.Method(fast, "PreviewPrefix");
                var cache = fast.Assembly.GetType("DIYLevelFastInit.ThumbnailCache", true);
                boundImage = AccessTools.Field(cache, "_image");
                boundKey = AccessTools.Field(cache, "_boundKey");
            }
        }

        internal bool Refresh()
        {
            Words.Refresh();
            var raw = Bundles != null && !Bundles.Ready ? null : Catalog;
            int count = raw == null ? 0 : raw.Count;
            var next = new object[count];
            bool changed = count != snapshot.Length || lastChinese != Words.IsChinese;
            for (int i = 0; i < count; i++)
            {
                next[i] = Property(raw[i], "Value");
                changed |= i >= snapshot.Length || !ReferenceEquals(next[i], snapshot[i]);
            }
            if (!changed) return false;
            lastChinese = Words.IsChinese;
            Sets.Clear();
            libraryTotals=null;
            for (int i=0;i<count;i++)
            {
                var set = next[i];
                var group = ReadCollection(set);
                if (Bundles != null && group != null)
                {
                    string path = System.IO.Path.Combine((string)Property(raw[i], "Key"), Text(set, "infoBundleName"));
                    foreach (var kitchen in group.Items)
                    {
                        kitchen.BundlePath = path;
                        kitchen.Siblings = group.Items;
                    }
                }
                if (group != null) Sets.Add(group);
            }
            snapshot = next;
            return true;
        }

        // Both the UI and the lobby must reject the same empty or invalid kitchens.
        static Collection ReadCollection(object set)
        {
            if (set == null || (set is UnityEngine.Object obj && !obj)) return null;
            var items = Field(set, "levelInfos") as Array;
            if (items == null) return null;
            var zh = Text(set, "levelSetNameZH");
            var en = Text(set, "levelSetName");
            var group = new Collection
            {
                Name = DisplayName(zh, en),
                Chinese = zh,
                English = en,
                Author = Text(set, "author"),
                Version = Text(set, "version").Trim()
            };
            var baseUid=AccessTools.Field(set.GetType(),"baseUID")?.GetValue(set) as string;
            group.Identity = new DiyMapIdentity(zh, en, group.Author, baseUid, Text(set, "uid"));
            if (!group.Identity.IsValid) return null;
            string identity = group.Identity.Key;
            group.PinKey = Browser.CollectionKey(identity);
            foreach (var item in items)
            {
                if (item == null || (item is UnityEngine.Object unityItem && !unityItem)) continue;
                string scene = Text(item, "sceneName");
                if (scene.Length == 0) continue;
                string chinese = Text(item, "levelNameZH"), english = Text(item, "levelName");
                string title = DisplayName(chinese, english);
                var kitchen=new Kitchen
                {
                    Info = item, Set = set,
                    Scene = scene,
                    Name = title.Length == 0 ? scene : title,
                    OtherName = title == chinese ? english : chinese
                };
                kitchen.SetKeys(group.Identity);
                group.Items.Add(kitchen);
            }
            return group.Items.Count == 0 ? null : group;
        }

        internal bool Request(Image target, Kitchen kitchen)
        {
            if (Bundles != null) return Bundles.Request(target, kitchen);
            kitchen.Image = Field(kitchen.Info, "screenshot") as Sprite;
            if (kitchen.Image || preview == null) return false;
            return !(bool)preview.Invoke(null, new object[] { target, kitchen.Info });
        }

        internal int Stars(Kitchen kitchen, int slot) => LocalResults(kitchen)[slot]?.Stars ?? 0;

        internal int Progress(Collection group)
        {
            if (group.Items.Count == 0) return -1;
            if (group.Completed >= 0) return group.Completed;
            return group.Completed = group.Items.FindAll(k => Array.Exists(LocalResults(k), v => v != null)).Count;
        }

        internal bool Answered(Image target) => target.sprite ||
            (Bundles != null ? !Bundles.Reading : ReferenceEquals(boundImage.GetValue(null), target) && boundKey.GetValue(null) != null);

        internal void Cancel(Image target)
        {
            if (preview != null && target) preview.Invoke(null, new object[] { target, null });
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
