using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        readonly RandomPool randomPool=new RandomPool();

        sealed partial class NativePanel
        {
            const int PageSize=12;
            T17Button officialTab,diyTab;
            T17Button bannerAction,rangeButton,allSets,noSets,previousPage,nextPage,cancelRange,applyRange;
            readonly T17Button[] rangeRows=new T17Button[PageSize];
            readonly T17Text[] rangeLabels=new T17Text[PageSize];
            readonly List<KeyValuePair<string,string>> officialSets=new List<KeyValuePair<string,string>>();
            readonly List<KeyValuePair<string,string>> customSets=new List<KeyValuePair<string,string>>();
            bool officialRange;
            List<KeyValuePair<string,string>> rangeSets => officialRange?officialSets:customSets;
            readonly HashSet<string> draft=new HashSet<string>();
            GameObject rangePrompt;
            T17Text rangeStatus,pageNumber,autoStartLabel,bannerActionTitle;
            bool draftAutoStart;
            int rangePage;

            void CreateRandomActions()
            {
                var bar=bannerTitle.transform.parent;
                bannerAction=Tab(bar,"BannerAction","",136,52,BannerActionWidth,
                    true,()=>true,InvokeBannerAction,height:39,radius:16);
                bannerActionTitle=Require<T17Text>(bannerAction.transform,"Title");
                RefreshBannerAction();
                if (HasDiy)
                {
                    rangeButton=Tab(diyBar.transform,"Range","",538,0,265,true,()=>false,()=>OpenRange(false));
                    hiddenButton=Tab(diyBar.transform,"HideLevels",Words.Get(Word.HideLevels),815,0,201,true,()=>false,OpenHiddenLevels);
                }
                RefreshRandomActions();
            }

            void InvokeBannerAction()
            {
                if (browser.GuestView) HideGuest();
                else DrawKitchen();
            }

            void RefreshBannerAction()
            {
                bool show=!browser.GuestView||browser.guestRequest==null;
                if (bannerAction.gameObject.activeSelf!=show) bannerAction.gameObject.SetActive(show);
                Label(bannerActionTitle,Words.Get(browser.GuestView?Word.HideBrowser:
                    browser.randomAutoStart.Value?Word.RandomLevel:Word.RandomPick));
            }

            void RefreshRandomActions()
            {
                bool show=!browser.GuestView;
                if (!rangeButton) return;
                rangeButton.gameObject.SetActive(show);
                hiddenButton.gameObject.SetActive(!browser.watching);
                Place(summary.transform,10,0,show?512:browser.watching?SearchX-Left-30:790,55);
                Label(Require<T17Text>(rangeButton.transform,"Title"),RangeCaption(browser.randomPool.Selected));
            }

            void RefreshRandomCatalog()
            {
                if (!HasDiy) return;
                if (!browser.RefreshDiyCatalog()) return;
                if (Diy) OpenLibrary();
                else if (browser.group==0) browser.RefreshFavorites();
                else UpdateFavoriteCount();
            }

            void DrawKitchen()
            {
                if (browser.GuestView||!Host||browser.Frozen) return;
                var official=RandomPool.OfficialCandidates(browser.packs,browser.randomPool.Selected,browser.CanLaunchOfficial);
                var peers=new List<DiyCatalogSnapshot>();
                for (int i=0;i<Players;i++)
                    if (!LocalColumn(i)) peers.Add(browser.RemoteCatalogSnapshot(browser.PeerSteamId(i)));
                RefreshRandomCatalog();
                string key=browser.randomPool.Draw(library?.Sets,peers,official,browser.visibility.Hidden);
                if (key==null) { OpenRange(true); return; }
                if (key.StartsWith("diy:",StringComparison.Ordinal))
                {
                    ClearDiySearch();
                    dirtyGrid=true;
                    if (!GoToKitchen(key)) { OpenRange(true); return; }
                }
                else
                {
                    var level=browser.FindKitchen(key);
                    if (level==null) return;
                    lastOfficial=browser.packs.IndexOf(level.Pack);
                    Official(lastOfficial);
                    Rebind();
                    int target=browser.rows.IndexOf(level);
                    if (target<0) { OpenRange(true); return; }
                    browser.index=target;
                    browser.KeepVisible();
                    LinkSources();
                    Focus();
                }
                if (browser.Target?.Key!=key) return;
                browser.pollAfter=0;
                if (browser.randomAutoStart.Value) Confirm();
            }

            void CreateRandomPrompt(Transform board)
            {
                var t=CreatePrompt(board,"RandomRange",Words.Get(Word.RandomRange),898,out rangePrompt,1100);
                officialTab=Option(t,"Official","",36,81,HasDiy?506:1028,()=>SwitchRange(true),()=>officialRange);
                diyTab=Option(t,"DIY","",558,81,506,()=>SwitchRange(false),()=>!officialRange);
                diyTab.gameObject.SetActive(HasDiy);
                rangeStatus=TextAt(t,278,151,544,57,24);
                allSets=Option(t,"All",Words.Get(Word.SelectAll),36,151,224,()=>SetAll(true));
                noSets=Option(t,"None",Words.Get(Word.SelectNone),840,151,224,()=>SetAll(false));
                for (int i=0;i<PageSize;i++)
                {
                    int row=i;
                    var button=rangeRows[i]=Option(t,"Set"+i,"",36+i%2*522,228+i/2*70,506,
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
                bool nested=activePrompt==settingsPrompt&&PromptOpen;
                if (!nested&&(browser.GuestView||!Host||browser.Frozen)) return;
                RefreshRandomCatalog();
                if (!rangePrompt) CreateRandomPrompt(Menu.transform.Find("CardBoard"));
                draftAutoStart=nested?settingsAutoStart:browser.randomAutoStart.Value;
                var selected=nested?settingsRange:browser.randomPool.Selected;
                PaintAutoStart();
                officialSets.Clear();
                customSets.Clear();
                draft.Clear();
                foreach (var pack in browser.packs)
                {
                    if (pack.Id==Pack.FavoritesPackId||!pack.Owned) continue;
                    string key=RandomPool.OfficialKey(pack);
                    var row=new KeyValuePair<string,string>(key,pack.Id==-1?pack.Name:"DLC · "+pack.Name);
                    if (pack.Id==-1) officialSets.Insert(0,row);
                    else officialSets.Add(row);
                    if (selected!=null&&selected.Contains(key)) draft.Add(key);
                }
                var seen=new HashSet<string>();
                var sets=library==null?new List<Collection>():new List<Collection>(library.Sets);
                PinnedFirst(sets,browser.collectionPins);
                foreach (var set in sets)
                {
                    if (!seen.Add(set.PinKey)) continue;
                    customSets.Add(new KeyValuePair<string,string>(set.PinKey,set.Name));
                    if (selected==null||selected.Contains(set.PinKey))
                        draft.Add(set.PinKey);
                }
                officialRange=!Diy||customSets.Count==0;
                rangePage=0;
                RefreshRange();
                if (noMatch) Label(rangeStatus,Words.Get(Word.NoRandomLevel));
                rangeFromSettings=nested;
                if (nested) settingsPrompt.SetActive(false);
                ShowPrompt(rangePrompt,rangeSets.Count==0?officialTab:rangeRows[0]);
            }

            void SwitchRange(bool official)
            {
                officialRange=official;
                rangePage=0;
                RefreshRange();
            }

            void SetAll(bool include)
            {
                foreach (var set in rangeSets)
                    if (include) draft.Add(set.Key); else draft.Remove(set.Key);
                RefreshRange();
            }

            bool RangeSelected(int row)
            {
                int i=rangePage*PageSize+row;
                return i<rangeSets.Count&&draft.Contains(rangeSets[i].Key);
            }

            void ToggleRange(int row)
            {
                string key=rangeSets[rangePage*PageSize+row].Key;
                if (!draft.Add(key)) draft.Remove(key);
                RefreshRange();
            }

            void ApplyRange()
            {
                if (draft.Count==0) { Label(rangeStatus,Words.Get(Word.EmptyRange)); return; }
                var selected=draft.Count==customSets.Count&&customSets.TrueForAll(s=>draft.Contains(s.Key))
                    ?null:new HashSet<string>(draft);
                if (rangeFromSettings)
                {
                    settingsAutoStart=draftAutoStart;
                    settingsRange=selected;
                    DismissPrompt();
                    return;
                }
                browser.randomAutoStart.Value=draftAutoStart;
                browser.randomPool.Selected=selected;
                RefreshRandomActions();
                DismissPrompt();
                if (!InputBlocked) Owner.CachedEventSystem.SetSelectedGameObject(bannerAction.gameObject);
            }

            int RangePages => Math.Max(1,(rangeSets.Count+PageSize-1)/PageSize);

            void TurnPage(int step)
            {
                rangePage=StepTab(rangePage,step,RangePages);
                RefreshRange();
            }

            void RefreshRange()
            {
                int officialCount=officialSets.FindAll(s=>draft.Contains(s.Key)).Count;
                Label(Require<T17Text>(officialTab.transform,"Title"),Words.Get(Word.OfficialLevels)+"   "+officialCount+" / "+officialSets.Count);
                Label(Require<T17Text>(diyTab.transform,"Title"),Words.Get(Word.DiyLevels)+"   "+(draft.Count-officialCount)+" / "+customSets.Count);
                Label(rangeStatus,officialRange?Words.Get(Word.OfficialLevels):Words.Get(Word.Collections));
                bool pages=RangePages>1;
                previousPage.gameObject.SetActive(pages);
                nextPage.gameObject.SetActive(pages);
                Label(pageNumber,(rangePage+1)+" / "+RangePages);
                var buttons=new List<T17Button>{officialTab,HasDiy?diyTab:null,allSets,noSets};
                for (int i=0;i<PageSize;i++)
                {
                    int n=rangePage*PageSize+i;
                    rangeRows[i].gameObject.SetActive(n<rangeSets.Count);
                    if (n>=rangeSets.Count) continue;
                    var set=rangeSets[n];
                    Label(rangeLabels[i],(RangeSelected(i)?"✓  ":"–  ")+set.Value);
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
