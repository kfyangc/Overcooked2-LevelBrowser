using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        sealed partial class NativePanel
        {
            sealed class HiddenGroup
            {
                internal string Name;
                internal List<Level> Levels;
            }

            GameObject hiddenPrompt;
            T17Button settingsHiddenButton,hiddenButton,hiddenBack,restoreAll,hiddenPrev,hiddenNext,hiddenCancel,hiddenApply;
            T17Text hiddenContext,hiddenPageLabel,hiddenEmpty;
            readonly T17Button[] hiddenTabs=new T17Button[3],hiddenRows=new T17Button[PageSize];
            readonly List<HiddenGroup> hiddenGroups=new List<HiddenGroup>();
            readonly List<Level> hiddenList=new List<Level>();
            HashSet<string> settingsHidden,hiddenDraft;
            HiddenGroup hiddenGroup;
            bool hiddenFromSettings;
            int hiddenTab,hiddenPage;
            string restoreKitchen;
            int restoreIndex;
            bool ChoosingGroup => hiddenTab!=2&&hiddenGroup==null;
            int HiddenCount => ChoosingGroup?hiddenGroups.Count:hiddenList.Count;
            int HiddenPages => Math.Max(1,(HiddenCount+PageSize-1)/PageSize);

            void CreateHiddenPrompt()
            {
                var t=CreatePrompt(Menu.transform.Find("CardBoard"),"HiddenLevels",Words.Get(Word.HideLevels),
                    886,out hiddenPrompt,1200);
                TextAt(t,40,75,1120,45,22,Words.Get(Word.HideLevelsHint)).color=Deep;
                int tabCount=HasDiy?3:2;
                float step=1140f/tabCount;
                for (int i=0;i<tabCount;i++)
                {
                    int tab=i==tabCount-1?2:i;
                    hiddenTabs[tab]=Option(t,"Tab"+tab,Words.Get(tab==0?Word.OfficialLevels:tab==1?Word.DiyLevels:Word.HiddenLevels),
                        36+i*step,131,step-12,()=>SwitchHiddenTab(tab),()=>hiddenTab==tab);
                }
                hiddenBack=Option(t,"Back",Words.Get(Word.Back),36,204,210,LeaveHiddenGroup);
                hiddenContext=TextAt(t,254,204,692,57,26);
                restoreAll=Option(t,"RestoreAll",Words.Get(Word.RestoreAll),954,204,210,()=>{
                    hiddenDraft.Clear();
                    ShowHiddenPage(0);
                });
                hiddenEmpty=TextAt(t,50,404,1100,96,30);
                for (int i=0;i<PageSize;i++)
                {
                    int row=i;
                    var button=hiddenRows[i]=Option(t,"Row"+i,"",36+i%2*570,278+i/2*70,558,
                        ()=>ToggleHiddenRow(row),()=>HiddenRowChecked(row));
                    var text=Require<T17Text>(button.transform,"Title");
                    text.alignment=TextAnchor.MiddleLeft;
                    Place(text.transform,18,0,522,57);
                }
                hiddenPrev=Option(t,"Prev","<",408,709,104,()=>TurnHiddenPage(-1));
                hiddenPageLabel=TextAt(t,512,709,176,57,24);
                hiddenNext=Option(t,"Next",">",688,709,104,()=>TurnHiddenPage(1));
                hiddenCancel=Option(t,"Cancel",Words.Get(Word.Cancel),246,795,340,DismissPrompt);
                hiddenApply=Option(t,"Apply",Words.Get(Word.Select),614,795,340,ConfirmHiddenLevels,()=>true);
            }

            void OpenHiddenLevels()
            {
                if (browser.guestRequest!=null||browser.preparing) return;
                hiddenFromSettings=PromptOpen&&activePrompt==settingsPrompt;
                if (!hiddenPrompt) CreateHiddenPrompt();
                RefreshRandomCatalog();
                hiddenDraft=new HashSet<string>((hiddenFromSettings?settingsHidden:null)??browser.visibility.Hidden);
                if (hiddenFromSettings) settingsPrompt.SetActive(false);
                var target=browser.Target;
                hiddenTab=Diy||target?.IsDiy==true?1:0;
                BuildHiddenGroups();
                int current=target==null?-1:hiddenGroups.FindIndex(g=>g.Levels.Exists(l=>l.Key==target.Key));
                hiddenGroup=current<0?null:hiddenGroups[current];
                int index=hiddenGroup==null?0:hiddenGroup.Levels.FindIndex(l=>l.Key==target.Key);
                ShowHiddenPage(index);
            }

            void BuildHiddenGroups()
            {
                hiddenGroups.Clear();
                if (hiddenTab!=1)
                    foreach (var pack in browser.packs)
                        if (pack.Id!=Pack.FavoritesPackId)
                            hiddenGroups.Add(new HiddenGroup {Name=pack.Name,Levels=pack.Levels});
                if (hiddenTab!=0&&HasDiy&&library!=null)
                {
                    var sets=new List<DiyLibrary.Collection>(library.Sets);
                    PinnedFirst(sets,browser.collectionPins);
                    foreach (var set in sets)
                        hiddenGroups.Add(new HiddenGroup {Name=set.Name,
                            Levels=set.Items.ConvertAll(k=>Level.FromKitchen(set,k))});
                }
            }

            void SwitchHiddenTab(int tab)
            {
                hiddenTab=tab;
                hiddenGroup=null;
                BuildHiddenGroups();
                ShowHiddenPage(0);
            }

            void LeaveHiddenGroup()
            {
                int index=hiddenGroups.IndexOf(hiddenGroup);
                hiddenGroup=null;
                ShowHiddenPage(Math.Max(0,index));
            }

            void ShowHiddenPage(int index)
            {
                hiddenPage=index/PageSize;
                RefreshHiddenLevels();
                var focus=HiddenCount==0?hiddenTabs[hiddenTab]:hiddenRows[Math.Min(HiddenCount-1,index)%PageSize];
                ShowPrompt(hiddenPrompt,focus);
            }

            void TurnHiddenPage(int step)
            {
                hiddenPage=StepTab(hiddenPage,step,HiddenPages);
                RefreshHiddenLevels();
            }

            bool HiddenRowChecked(int row)
            {
                int index=hiddenPage*PageSize+row;
                return !ChoosingGroup&&index<hiddenList.Count&&hiddenDraft.Contains(hiddenList[index].Key);
            }

            void ToggleHiddenRow(int row)
            {
                int index=hiddenPage*PageSize+row;
                if (index>=HiddenCount) return;
                if (ChoosingGroup)
                {
                    hiddenGroup=hiddenGroups[index];
                    ShowHiddenPage(0);
                    return;
                }
                string key=hiddenList[index].Key;
                if (!hiddenDraft.Add(key)) hiddenDraft.Remove(key);
                ShowHiddenPage(index);
            }

            void RefreshHiddenLevels()
            {
                hiddenList.Clear();
                if (hiddenGroup!=null) hiddenList.AddRange(hiddenGroup.Levels);
                if (hiddenTab==2)
                {
                    var seen=new HashSet<string>();
                    foreach (var group in hiddenGroups)
                        foreach (var level in group.Levels)
                            if (hiddenDraft.Contains(level.Key)&&seen.Add(level.Key)) hiddenList.Add(level);
                }
                hiddenPage=Math.Min(hiddenPage,HiddenPages-1);
                hiddenBack.gameObject.SetActive(hiddenGroup!=null);
                restoreAll.gameObject.SetActive(hiddenTab==2&&hiddenDraft.Count>0);
                hiddenEmpty.gameObject.SetActive(HiddenCount==0);
                if (HiddenCount==0) Label(hiddenEmpty,Words.Get(hiddenTab==2&&hiddenDraft.Count==0?
                    Word.NoHiddenLevels:Word.NoMatchingLevelsLoaded));
                Label(hiddenContext,hiddenGroup!=null?hiddenGroup.Name:ChoosingGroup?Words.Get(Word.ChoosePack):
                    Words.Get(Word.HiddenLevels)+"  "+HiddenCount);
                var nav=new List<T17Button[]> {HasDiy?hiddenTabs:new[]{hiddenTabs[0],hiddenTabs[2]}};
                if (hiddenGroup!=null) nav.Add(new[]{hiddenBack});
                if (restoreAll.gameObject.activeSelf) nav.Add(new[]{restoreAll});
                for (int row=0;row<PageSize;row++)
                {
                    int index=hiddenPage*PageSize+row;
                    var button=hiddenRows[row];
                    button.gameObject.SetActive(index<HiddenCount);
                    if (index>=HiddenCount) continue;
                    string title;
                    if (ChoosingGroup)
                    {
                        var group=hiddenGroups[index];
                        int count=group.Levels.FindAll(l=>hiddenDraft.Contains(l.Key)).Count;
                        title=group.Name+"    "+Words.Get(Word.HiddenLevels)+" "+count+" / "+group.Levels.Count+"  ›";
                    }
                    else
                    {
                        var level=hiddenList[index];
                        string pack=hiddenTab==2?(level.IsDiy?level.DiySet.Name:level.Pack.Name)+" · ":"";
                        title=(HiddenRowChecked(row)?"✓  ":"–  ")+pack+level.Name;
                    }
                    Label(Require<T17Text>(button.transform,"Title"),title);
                    if (row%2==0) nav.Add(index+1<HiddenCount?new[]{button,hiddenRows[row+1]}:new[]{button});
                }
                hiddenPrev.gameObject.SetActive(HiddenPages>1);
                hiddenNext.gameObject.SetActive(HiddenPages>1);
                Label(hiddenPageLabel,(hiddenPage+1)+" / "+HiddenPages);
                if (HiddenPages>1) nav.Add(new[]{hiddenPrev,hiddenNext});
                nav.Add(new[]{hiddenCancel,hiddenApply});
                for (int i=0;i<nav.Count;i++)
                    for (int j=0;j<nav[i].Length;j++)
                        nav[i][j].navigation=new Navigation {
                            mode=Navigation.Mode.Explicit,
                            selectOnLeft=j>0?nav[i][j-1]:null,
                            selectOnRight=j+1<nav[i].Length?nav[i][j+1]:null,
                            selectOnUp=i>0?nav[i-1][Math.Min(j,nav[i-1].Length-1)]:null,
                            selectOnDown=i+1<nav.Count?nav[i+1][Math.Min(j,nav[i+1].Length-1)]:null
                        };
            }

            void ConfirmHiddenLevels()
            {
                bool nested=hiddenFromSettings;
                if (nested) settingsHidden=hiddenDraft;
                DismissPrompt();
                if (!nested) ApplyHiddenLevels(hiddenDraft);
            }

            void ApplyHiddenLevels(HashSet<string> keys)
            {
                if (!browser.visibility.Apply(keys)) return;
                quickHide.Clear();
                RefreshVisibleLevels();
            }

            void RefreshVisibleLevels(string restoredKey=null)
            {
                var b=browser;
                b.teamRevision++;
                if (!HasTeam) b.unread=false;
                b.revision++;
                b.pollAfter=0;
                if (b.watching) return;
                if (b.favoriteFilter==TeamFilter&&!HasTeam) b.favoriteFilter=0;
                if (Diy)
                {
                    if (openedSet!=null)
                    {
                        restoreKitchen=restoredKey??TargetKitchen?.Key;
                        restoreIndex=diyIndex;
                        var source=openedSet.Source??openedSet;
                        openedSet=b.visibility.VisibleSet(source,false);
                        if (openedSet.Items.Count==0) { openedSet=null; ClearDiySearch(); }
                    }
                    else
                    {
                        var restored=restoredKey==null?null:library.Sets.Find(s=>s.Items.Exists(k=>k.Key==restoredKey));
                        refocusPin=(restored??SelectedSet)?.PinKey;
                    }
                    dirtyGrid=true;
                    nextCheck=0;
                    UpdateFavoriteCount();
                }
                else
                {
                    string key=restoredKey??b.Target?.Key;
                    int previous=b.index;
                    b.SelectGroup(b.group);
                    int match=b.rows.FindIndex(l=>l.Key==key);
                    b.index=match>=0?match:Math.Max(0,Math.Min(previous,b.rows.Count-1));
                    b.KeepVisible();
                    shownRevision=-1;
                }
            }
        }
    }
}
