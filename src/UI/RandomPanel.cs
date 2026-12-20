using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        readonly DiyRandom randomPool=new DiyRandom();

        sealed partial class NativePanel
        {
            const int PageSize=14;
            T17Button randomButton,rangeButton,allSets,noSets,previousPage,nextPage,cancelRange,applyRange;
            readonly T17Button[] rangeRows=new T17Button[PageSize];
            readonly T17Text[] rangeLabels=new T17Text[PageSize];
            readonly List<Collection> rangeSets=new List<Collection>();
            readonly HashSet<string> draft=new HashSet<string>();
            GameObject rangePrompt;
            T17Text rangeStatus,pageNumber,autoStartLabel,randomTitle;
            bool draftAutoStart;
            int rangePage;

            void CreateRandomActions(Transform bar)
            {
                randomButton=Tab(bar,"Random",Words.Get(Word.RandomLevel),524,0,215,true,()=>true,DrawKitchen);
                randomTitle=Require<T17Text>(randomButton.transform,"Title");
                rangeButton=Tab(bar,"Range",Words.Get(Word.RandomRange),751,0,265,true,()=>false,()=>OpenRange(false));
            }

            void RefreshRandomActions()
            {
                randomButton.gameObject.SetActive(!browser.GuestView);
                rangeButton.gameObject.SetActive(!browser.GuestView);
                Place(summary.transform,10,0,browser.GuestView?SearchX-Left-30:500,55);
                string suffix=browser.randomPool.Selected==null?Words.Get(Word.All):browser.randomPool.Selected.Count.ToString();
                Label(Require<T17Text>(rangeButton.transform,"Title"),Words.Get(Word.RandomRange)+" · "+suffix);
            }

            void DrawKitchen()
            {
                if (!Diy||browser.GuestView||!Host||browser.Frozen) return;
                var peers=new List<DiyCatalogSnapshot>();
                for (int i=0;i<Players;i++)
                    if (!LocalColumn(i)) peers.Add(browser.RemoteCatalogSnapshot(browser.PeerSteamId(i)));
                if (library.Refresh()) OpenLibrary();
                string key=browser.randomPool.Draw(library.Sets,peers);
                if (key==null) { OpenRange(true); return; }
                ClearDiySearch();
                dirtyGrid=true;
                if (!GoToKitchen(key)||TargetKitchen?.Key!=key) { OpenRange(true); return; }
                browser.pollAfter=0;
                if (browser.randomAutoStart.Value) Confirm();
            }

            void CreateRandomPrompt(Transform board)
            {
                var t=CreatePrompt(board,"RandomRange",Words.Get(Word.RandomRange),898,out rangePrompt,1100);
                rangeStatus=TextAt(t,278,81,544,57,24);
                allSets=Option(t,"All",Words.Get(Word.SelectAll),36,81,224,()=>SetAll(true));
                noSets=Option(t,"None",Words.Get(Word.SelectNone),840,81,224,()=>SetAll(false));
                for (int i=0;i<PageSize;i++)
                {
                    int row=i;
                    var button=rangeRows[i]=Option(t,"Set"+i,"",36+i%2*522,158+i/2*70,506,
                        ()=>ToggleRange(row),()=>RangeSelected(row));
                    rangeLabels[i]=Require<T17Text>(button.transform,"Title");
                    rangeLabels[i].alignment=TextAnchor.MiddleLeft;
                    Place(rangeLabels[i].transform,18,0,470,57);
                }
                previousPage=Option(t,"Previous","<",358,657,104,()=>TurnPage(-1));
                pageNumber=TextAt(t,462,657,176,57,24);
                nextPage=Option(t,"Next",">",638,657,104,()=>TurnPage(1));
                autoStartLabel=ActionButton(t,"RandomAutoStart",196,732,708,()=>{
                    draftAutoStart=!draftAutoStart;
                    PaintAutoStart();
                },()=>draftAutoStart);
                cancelRange=Option(t,"Cancel",Words.Get(Word.Cancel),196,810,340,DismissPrompt);
                applyRange=Option(t,"Apply",Words.Get(Word.Select),564,810,340,ApplyRange,()=>true);
            }

            void PaintAutoStart()
            {
                Label(autoStartLabel,(draftAutoStart?"✓  ":"○  ")+
                    ConfigSettings.GetText(Words.Language,ConfigSettings.EntryText.RandomAutoStartName));
            }

            void OpenRange(bool noMatch)
            {
                if (!Diy||browser.GuestView||!Host||browser.Frozen) return;
                if (!rangePrompt) CreateRandomPrompt(diyBar.transform.parent);
                draftAutoStart=browser.randomAutoStart.Value;
                PaintAutoStart();
                rangeSets.Clear();
                draft.Clear();
                var seen=new HashSet<string>();
                foreach (var set in library.Sets)
                {
                    if (!seen.Add(set.PinKey)) continue;
                    rangeSets.Add(set);
                    if (browser.randomPool.Selected==null||browser.randomPool.Selected.Contains(set.PinKey))
                        draft.Add(set.PinKey);
                }
                PinnedFirst(rangeSets,browser.collectionPins);
                rangePage=0;
                RefreshRange();
                if (noMatch) Label(rangeStatus,Words.Get(Word.NoRandomLevel));
                ShowPrompt(rangePrompt,rangeSets.Count==0?cancelRange:rangeRows[0]);
            }

            void SetAll(bool include)
            {
                draft.Clear();
                if (include) foreach (var set in rangeSets) draft.Add(set.PinKey);
                RefreshRange();
            }

            bool RangeSelected(int row)
            {
                int i=rangePage*PageSize+row;
                return i<rangeSets.Count&&draft.Contains(rangeSets[i].PinKey);
            }

            void ToggleRange(int row)
            {
                string key=rangeSets[rangePage*PageSize+row].PinKey;
                if (!draft.Add(key)) draft.Remove(key);
                RefreshRange();
            }

            void ApplyRange()
            {
                if (draft.Count==0) { Label(rangeStatus,Words.Get(Word.EmptyRange)); return; }
                browser.randomAutoStart.Value=draftAutoStart;
                browser.randomPool.Selected=draft.Count==rangeSets.Count?null:new HashSet<string>(draft);
                RefreshRandomActions();
                DismissPrompt();
                if (!InputBlocked) Owner.CachedEventSystem.SetSelectedGameObject(randomButton.gameObject);
            }

            int RangePages => Math.Max(1,(rangeSets.Count+PageSize-1)/PageSize);

            void TurnPage(int step)
            {
                rangePage=StepTab(rangePage,step,RangePages);
                RefreshRange();
            }

            void RefreshRange()
            {
                Label(rangeStatus,Words.Get(Word.Collections)+"   "+draft.Count+" / "+rangeSets.Count);
                bool pages=RangePages>1;
                previousPage.gameObject.SetActive(pages);
                nextPage.gameObject.SetActive(pages);
                Label(pageNumber,(rangePage+1)+" / "+RangePages);
                var buttons=new List<T17Button>{allSets,noSets};
                for (int i=0;i<PageSize;i++)
                {
                    int n=rangePage*PageSize+i;
                    rangeRows[i].gameObject.SetActive(n<rangeSets.Count);
                    if (n>=rangeSets.Count) continue;
                    var set=rangeSets[n];
                    Label(rangeLabels[i],(RangeSelected(i)?"✓  ":"–  ")+set.Name);
                    buttons.Add(rangeRows[i]);
                }
                if (buttons.Count%2!=0) buttons.Add(null);
                if (pages) { buttons.Add(previousPage); buttons.Add(nextPage); }
                buttons.Add(ButtonOf(autoStartLabel).GetComponent<T17Button>());
                buttons.Add(null);
                buttons.Add(cancelRange);
                buttons.Add(applyRange);
                for (int i=0;i<buttons.Count;i++)
                {
                    if (!buttons[i]) continue;
                    buttons[i].navigation=new Navigation {
                        mode=Navigation.Mode.Explicit,
                        selectOnLeft=i%2==1?buttons[i-1]:null,
                        selectOnRight=i%2==0?buttons[i+1]:null,
                        selectOnUp=i<2?null:buttons[i-2]??buttons[i-3],
                        selectOnDown=i+2>=buttons.Count?null:buttons[i+2]??buttons[i+1]
                    };
                }
            }
        }
    }
}
