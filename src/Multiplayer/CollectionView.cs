using System;
using System.Collections.Generic;
using System.Text;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    // Rows describe the host's visible list, including search results and team-only packs.
    internal sealed class CollectionView
    {
        readonly List<Collection> rows=new List<Collection>();
        readonly Dictionary<int,HashSet<string>> visibleScenes=new Dictionary<int,HashSet<string>>();
        public readonly HashSet<int> Pins=new HashSet<int>();
        internal readonly string Data;
        internal int Count => rows.Count;

        CollectionView(string data) { Data=data; }

        // A scene-qualified pin means this base UID can describe more than one map.
        internal static bool NeedsScenes(Collection set) =>
            set.Source!=null||set.Items.Count!=0&&set.PinKey?.IndexOf('@')>=0;

        internal static string Encode(List<Collection> sets,HashSet<string> pins)
        {
            var result=new StringBuilder();
            foreach (var set in sets)
            {
                if (result.Length>0) result.Append(',');
                result.Append(set.PinKey!=null&&pins.Contains(set.PinKey)?'1':'0')
                    .Append(Browser.SceneToken(set.Identity.Key)).Append(':')
                    .Append(Browser.SceneToken(set.Version??"")).Append(':')
                    .Append(Browser.SceneToken(set.Name??"")).Append(':')
                    .Append(Browser.SceneToken(set.Author??""));
                if (NeedsScenes(set))
                    result.Append(':').Append(string.Join(".",set.Items.ConvertAll(k=>Browser.SceneToken(k.Scene)).ToArray()));
            }
            return result.ToString();
        }

        static string Read(string value) => Encoding.UTF8.GetString(Convert.FromBase64String(value));

        internal static CollectionView Decode(string data)
        {
            var view=new CollectionView(data);
            if (data.Length==0) return view;
            try
            {
                foreach (string line in data.Split(','))
                {
                    var fields=line.Split(':');
                    if ((fields.Length!=4&&fields.Length!=5)||fields[0].Length<2||(line[0]!='0'&&line[0]!='1')) return null;
                    string id=Read(fields[0].Substring(1)),name=Read(fields[2]),author=Read(fields[3]);
                    if (id.Length==0) return null;
                    var key=Browser.CollectionKey(id);
                    if (fields.Length==5)
                    {
                        var scenes=new HashSet<string>();
                        foreach (var token in fields[4].Split('.'))
                        {
                            if (token.Length==0) return null;
                            scenes.Add(Read(token));
                        }
                        view.visibleScenes.Add(view.rows.Count,scenes);
                    }
                    if (line[0]=='1') view.Pins.Add(view.rows.Count);
                    view.rows.Add(new Collection {
                        Identity=new DiyMapIdentity("",name,author,id,""), PinKey=key,
                        Name=name, Author=author, Version=Read(fields[1])
                    });
                }
            }
            catch (FormatException) { return null; }
            return view;
        }

        static bool Matches(Collection set,Collection row,HashSet<string> scenes)
        {
            if (!set.Identity.MatchesKey(row.Identity.Key)) return false;
            if (scenes!=null) return set.Items.Exists(k=>scenes.Contains(k.Scene));
            // The host's title may be in either language.
            return row.Identity.Key==set.Identity.VersionUid||string.IsNullOrEmpty(row.Name)||
                row.Name==set.Name||row.Name==set.Identity.ChineseName||row.Name==set.Identity.EnglishName;
        }

        internal List<Collection> Resolve(List<Collection> local)
        {
            var available=new List<Collection>(local);
            var result=new List<Collection>(rows);
            // Reserve exact versions before matching a different version of the same base UID.
            for (int pass=0;pass<2;pass++)
            for (int i=0;i<rows.Count;i++)
            {
                var row=rows[i];
                if (result[i]!=row) continue;
                HashSet<string> scenes;
                visibleScenes.TryGetValue(i,out scenes);
                int match=available.FindIndex(s=>(pass!=0||s.Version==row.Version)&&Matches(s,row,scenes));
                if (match<0) continue;
                var set=available[match];
                result[i]=scenes==null?set:set.VisibleItems(k=>scenes.Contains(k.Scene));
                available.RemoveAt(match);
            }
            return result;
        }
    }

    public sealed partial class Browser
    {
        CollectionView hostCollections;

        bool FollowCollections(string view)
        {
            if (!Installed) return false;
            var fields=view.Split('|');
            int cursor,kind,slot,total;
            if (fields.Length!=6||!int.TryParse(fields[1],out cursor)||cursor<0||
                !int.TryParse(fields[2],out kind)||kind<0||kind>2||
                !int.TryParse(fields[3],out slot)||slot<0||slot>2||
                !int.TryParse(fields[4],out total)||total< -1) return false;
            bool reuse=watching&&visible&&InDiy&&hostCollections?.Data==fields[5];
            var snapshot=reuse?hostCollections:CollectionView.Decode(fields[5]);
            if (snapshot==null||cursor>=Math.Max(1,snapshot.Count)) return false;
            hostCollections=snapshot;
            hostDiyMode=kind;
            hostDiySlot=slot;
            hostDiyStars=total;
            if (!EnsureGuestPanel()) return false;
            panel.FollowCollection(cursor,reuse);
            seenView=view;
            return true;
        }

        sealed partial class NativePanel
        {
            string encodedCollections;

            internal string CollectionList()
            {
                if (!Diy||dirtyGrid) return "";
                if (openedSet!=null) return openedSet.Source!=null&&TargetKitchen!=null?DiyView(true):"";
                int slot=browser.LocalSlot(15);
                string header=(displayed.Exists(CollectionView.NeedsScenes)?"M|":"L|")+diyIndex+"|"+DiyModeIndex(null)+"|"+slot+"|"+library.StarTotal(null,slot)+"|";
                if (encodedCollections==null)
                    encodedCollections=CollectionView.Encode(displayed,browser.collectionPins);
                return browser.ListPayload(header,encodedCollections);
            }

            internal void FollowCollection(int cursor,bool reuse)
            {
                if (!reuse||dirtyGrid||openedSet!=null)
                {
                    libraryQuery=kitchenQuery="";
                    OpenLibrary();
                    setIndex=cursor;
                    UpdateLibrary();
                    RebuildDiy();
                }
                else if (cursor<diyCards.Count) SelectDiy(cursor,diyCards[cursor]);
            }
        }
    }
}
