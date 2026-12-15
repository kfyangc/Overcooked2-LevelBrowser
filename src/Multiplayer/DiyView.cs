using System;
using System.Collections.Generic;
using System.Text;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        // A collection may be installed in a completely different order on the
        // other machine. Resolve the host key against the local catalog.
        readonly Dictionary<string,int> diyStars=new Dictionary<string,int>();

        internal static string SceneToken(string scene) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(scene));

        bool FollowDiy(string view)
        {
            if (!Installed) return false;
            var parts=view.Split('|');
            if (parts.Length!=3 || !parts[1].StartsWith("diy:",StringComparison.Ordinal)) return false;
            if (diyCatalog==null) diyCatalog=new DiyLibrary();
            diyCatalog.Refresh();
            var set=diyCatalog.Sets.Find(s=>s.Items.Exists(k=>k.Key==parts[1]));
            if (set==null) return false;
            diyStars.Clear();
            foreach (var entry in parts[2].Split(','))
            {
                int pos=entry.IndexOf(':');
                if (pos<=0||pos!=entry.Length-2) continue;
                int n=entry[pos+1]-'0';
                if (n>=0&&n<=4) diyStars[entry.Substring(0,pos)]=n;
            }
            if (!watching)
            {
                Words.Refresh();
                if (!mapRoot)
                {
                    packs=Pack.Read(T17FrontendFlow.Instance);
                    packs.Insert(0,new Pack { Id=-2,Name=Words.Get(1) });
                }
                progress.Clear();
                watching=true;
                sharedPins=new HashSet<string>();
                SelectGroup(1);
                Show();
            }
            if (!visible||panel==null) return false;
            bool ok=panel.GoToKitchen(parts[1],parts[0]=="C");
            if (ok) seenView=view;
            return ok;
        }

        sealed partial class NativePanel
        {
            internal string DiyView()
            {
                if (Diy&&dirtyGrid) return "";
                var level=browser.Target;
                if (level==null||!level.IsDiy)
                {
                    var set=SelectedSet;
                    return set==null||set.Items.Count==0?"":"C|"+set.Items[0].Key+"|";
                }
                var result=new StringBuilder("D|"+level.Key+"|");
                foreach(var item in level.DiySet.Items)
                {
                    var token=SceneToken(item.Scene);
                    if (result.Length+token.Length+3>7800) break;
                    result.Append(token).Append(':').Append(Rating(item)).Append(',');
                }
                return result.ToString();
            }

            internal int Rating(Kitchen item)
            {
                if (!browser.watching) return library.Stars(item,browser.LocalSlot(15));
                int stars;
                return browser.diyStars.TryGetValue(SceneToken(item.Scene),out stars)?stars:0;
            }

            internal void LeaveDiy()
            {
                if (Diy) Official(1);
            }

            internal bool GoToKitchen(string key,bool collection=false)
            {
                if (!diyButton) return false;
                if (!Diy||collection||dirtyGrid||openedSet==null||!openedSet.Items.Exists(k=>k.Key==key))
                {
                    filter=0;
                    libraryQuery=kitchenQuery="";
                    OpenLibrary();
                    UpdateLibrary();
                    setIndex=displayed.FindIndex(set=>set.Items.Exists(k=>k.Key==key));
                    if (setIndex<0) { setIndex=0; return false; }
                    if (!collection) openedSet=displayed[setIndex];
                    RebuildDiy();
                }
                if (collection) return true;
                int n=diyCards.FindIndex(c=>c.item?.Key==key);
                if (n<0) return false;
                diyIndex=n;
                HighlightDiy();
                LinkSources();
                Owner.CachedEventSystem.SetSelectedGameObject(levels[n].gameObject);
                kitchens.ScrollToEntry(levels[n].gameObject,false);
                return true;
            }
        }
    }
}
