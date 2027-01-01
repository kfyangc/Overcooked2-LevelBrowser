using System;
using System.Collections.Generic;
using Team17.Online;
using UnityEngine;
using UnityEngine.UI;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        sealed partial class NativePanel
        {
            bool HasDiy => Installed;
            internal bool Diy {get;private set;}
            DiyLibrary library => browser.diyCatalog;
            Collection openedSet;
            int diyIndex, setIndex;
            string refocusPin;
            bool CanPinCollection => Diy&&!dirtyGrid&&openedSet==null&&!browser.watching&&SelectedSet?.PinKey!=null;
            float nextCheck, warningUntil;
            string warning;
            bool dirtyGrid;
            bool resetMedals;
            T17Text summary;
            GameObject diyBar;
            readonly List<DiyCard> diyCards=new List<DiyCard>();
            readonly List<Collection> displayed=new List<Collection>();
            string librarySignature;
            Collection SelectedSet => diyCards.Count==0?null:diyCards[diyIndex].set;
            InputField search;
            T17Button searchButton;
            const float SearchX=1120, SearchWidth=Right-SearchX, ClearX=Right-57;
            T17Text searchCaption;
            int searchEnded=-1;
            T17Text clearSearch;
            T17Text searchHint;
            string libraryQuery="", kitchenQuery="";
            float searchAt=float.PositiveInfinity;

            static GameObject ButtonOf(T17Text title) => title.transform.parent.gameObject;

            void CreateLibraryBar(Transform board)
            {
                diyBar=Box(board,"Library",Left,155,Right-Left,55,0,Color.clear).gameObject;
                var t=diyBar.transform;
                summary=TextAt(t,10,0,SearchX-Left-30,55,25);
                summary.alignment=TextAnchor.MiddleLeft;
                CreateDiySearch(board);
                CreateVersionTable(heading.transform.parent);
                var receiver=new GameObject("ThumbnailReceiver",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
                receiver.transform.SetParent(board,false);
                loader=receiver.GetComponent<Image>();
                loader.enabled=false;
                DisplayDiy(false);
            }

            void CreateDiySearch(Transform t)
            {
                const float y=155;
                var box=Box(t,"DiySearch",SearchX,y,SearchWidth,57,28,Color.white);
                box.raycastTarget=true;
                const float inset=62, textWidth=SearchWidth-inset-64;
                Box(box.transform,"Lens",20,14,29,29,0,Deep,null,PanelGraphic.Shape.Search);
                var input=TextAt(box.transform,inset,0,textWidth,57,23);
                var placeholder=searchHint=TextAt(box.transform,inset,0,textWidth,57,23);
                placeholder.color=Deep;
                input.alignment=placeholder.alignment=TextAnchor.MiddleLeft;
                search=box.gameObject.AddComponent<InputField>();
                search.targetGraphic=box;
                search.textComponent=input;
                search.placeholder=placeholder;
                search.characterLimit=0;
                search.interactable=!browser.watching;
                search.onValueChanged.AddListener(_=>{
                    if (Diy&&search.isFocused) searchAt=Time.unscaledTime+.15f;
                });
                search.onEndEdit.AddListener(value=>Guard(()=>{
                    if (!Diy) return;
                    searchEnded=Time.frameCount;
                    SearchDiy(value.Trim());
                    searchButton.gameObject.SetActive(true);
                    if (Selected==search.gameObject) Owner.CachedEventSystem.SetSelectedGameObject(searchButton.gameObject);
                }));
                // Navigating past search must not start typing or swallow the
                // next direction. Activate the text field only on submit.
                searchButton=Tab(t,"Search","",SearchX,y,SearchWidth,true,()=>false,BeginSearch,true);
                searchCaption=Require<T17Text>(searchButton.transform,"Title");
                searchCaption.alignment=TextAnchor.MiddleLeft;
                Place(searchCaption.transform,inset,0,textWidth,57);
                searchCaption.resizeTextMaxSize=23;
                var lens=Box(searchButton.transform,"Lens",20,14,29,29,0,Ink,null,PanelGraphic.Shape.Search);
                paintTabs.Add(()=>lens.Fill(searchCaption.color,searchCaption.color));
                var clear=Tab(t,"Clear","×",ClearX,y,57,true,()=>false,()=>SearchDiy(""),true);
                clearSearch=Require<T17Text>(clear.transform,"Title");
                clearSearch.transform.parent.localScale=Vector3.one*.72f;
                clearSearch.resizeTextMaxSize=32;
                clearSearch.fontSize=32;
            }

            void BeginSearch()
            {
                if (searchEnded==Time.frameCount||search.isFocused) return;
                searchButton.gameObject.SetActive(false);
                Owner.CachedEventSystem.SetSelectedGameObject(search.gameObject);
                search.ActivateInputField();
            }

            void SearchDiy(string value)
            {
                if (!Diy) return;
                searchAt=float.PositiveInfinity;
                if (!search.isFocused) search.text=value;
                Label(searchCaption,value.Length==0?searchHint.text:value);
                if (openedSet==null)
                {
                    if (libraryQuery==value) return;
                    libraryQuery=value;
                    setIndex=0;
                }
                else
                {
                    if (kitchenQuery==value) return;
                    kitchenQuery=value;
                }
                dirtyGrid=true;
            }

            void DisplayDiy(bool value)
            {
                searchAt=float.PositiveInfinity;
                Diy=value;
                diyBar.SetActive(value);
                search.gameObject.SetActive(value);
                searchButton.gameObject.SetActive(value);
                ButtonOf(clearSearch).SetActive(value);
                for(int i=1;i<packs.Count;i++) packs[i].gameObject.SetActive(!value);
                ShowVersionTable(value);
            }

            void ShowVersionTable(bool show)
            {
                foreach(var tile in tiles) tile.gameObject.SetActive(!show);
                versionTable.SetActive(show);
            }

            void ClearDiySearch()
            {
                searchAt=float.PositiveInfinity;
                if (libraryQuery.Length!=0) setIndex=0;
                libraryQuery=kitchenQuery="";
                if (search)
                {
                    if (search.isFocused) search.DeactivateInputField();
                    search.text="";
                }
                if (searchCaption&&searchHint) Label(searchCaption,searchHint.text);
                librarySignature=null;
            }

            void Official(int group)
            {
                keepPackFocus=keepFilterFocus=false;
                if (Diy)
                {
                    CancelPreview();
                    DisplayDiy(false);
                    ClearDiySearch();
                    diyCards.Clear();
                    cardPool.Clear();
                    shownRevision=-1;
                    resetMedals=true;
                    bound=null;
                }
                else if (browser.group==group)
                {
                    Focus();
                    return;
                }
                browser.SelectGroup(group);
            }

            void OpenLibrary()
            {
                Control="DIYLevel catalog";
                browser.RefreshDiyCatalog();
                UpdateFavoriteCount();
                openedSet=null;
                favoriteBar.SetActive(false);
                emptyFavorites.gameObject.SetActive(false);
                DisplayDiy(true);
                dirtyGrid=true;
                nextCheck=0;
            }

            internal bool GoToKitchen(string key,bool collection=false,HashSet<string> allowedScenes=null)
            {
                if (!diyButton) return false;
                bool changed=browser.watching&&openedSet!=null&&(allowedScenes==null?openedSet.Source!=null:
                    openedSet.Items.Count!=allowedScenes.Count||openedSet.Items.Exists(k=>!allowedScenes.Contains(SceneToken(k.Scene))));
                if (!Diy||collection||dirtyGrid||openedSet==null||changed||!openedSet.Items.Exists(k=>k.Key==key))
                {
                    libraryQuery=kitchenQuery="";
                    OpenLibrary();
                    UpdateLibrary();
                    setIndex=displayed.FindIndex(set=>set.Items.Exists(k=>k.Key==key));
                    if (setIndex<0) { setIndex=0; return false; }
                    if (!collection)
                    {
                        openedSet=displayed[setIndex];
                        if (allowedScenes!=null) openedSet=openedSet.VisibleItems(k=>allowedScenes.Contains(SceneToken(k.Scene)));
                    }
                    RebuildDiy();
                }
                if (collection) return true;
                int n=diyCards.FindIndex(c=>c.item?.Key==key);
                if (n<0) return false;
                diyIndex=n;
                HighlightDiy();
                LinkSources();
                if (!InputBlocked) Owner.CachedEventSystem.SetSelectedGameObject(levels[n].gameObject);
                RevealCard(n);
                return true;
            }

            internal Level TargetKitchen => !Diy||dirtyGrid||openedSet==null||diyIndex>=diyCards.Count
                ? null : diyCards[diyIndex].level;

            void OpenSelectedCollection()
            {
                if (dirtyGrid||browser.watching||SelectedSet==null||SelectedSet.Items.Count==0) return;
                setIndex=diyIndex;
                openedSet=SelectedSet;
                kitchenQuery=openedSet.MatchesMetadata(libraryQuery)?"":libraryQuery;
                dirtyGrid=true;
            }

            internal bool CheckCollection(Level level,LaunchRequest launch,bool confirming)
            {
                if (browser.RefreshDiyCatalog())
                {
                    if (Diy) OpenLibrary(); else browser.RefreshFavorites();
                    return false;
                }
                var set=level.DiySet;
                var report=browser.CheckDiyCollection(set,RemotePlayers(),level.Kitchen.Scene);
                if (report.Blocked)
                {
                    warning=null;
                    Label(note,report.Status);
                    return false;
                }
                string detail=report.NeedsConfirmation?level.Key+"|"+report.Status+"|"+report.Details:null;
                bool accepted=confirming&&warning==detail&&Time.unscaledTime<=warningUntil;
                if (!launch.AcceptReport(detail,accepted))
                {
                    warning=detail;
                    warningUntil=Time.unscaledTime+5;
                    Label(note,Words.Format(Word.ConfirmAgain,report.Status));
                    return false;
                }
                warning=null;
                return true;
            }

            sealed class DiyCard
            {
                internal T17Button button;
                internal T17Text counter;
                internal PanelGraphic pin;
                internal Collection set;
                internal Tile tile;
                internal PanelGraphic face,photo,strip;
                internal T17Text title,status,teamOnly;
                internal Kitchen item;
                internal Level level;
            }

            readonly List<DiyCard> cardPool=new List<DiyCard>();
            bool pooledStack,pooledGuest;

            void UpdateLibrary()
            {
                int remote=RemotePlayers();
                if (browser.watching&&browser.hostCollections!=null)
                {
                    // The host already applied search, compatibility sorting and pins.
                    if (dirtyGrid)
                    {
                        displayed.Clear();
                        displayed.AddRange(browser.hostCollections.Resolve(library.Sets));
                        librarySignature=null;
                    }
                    foreach (var set in displayed)
                    {
                        if (set.Items.Count==0) MarkTeamOnly(set,remote);
                        else set.Availability=browser.CheckDiyCollection(set,remote);
                    }
                    return;
                }
                displayed.Clear();
                foreach (var original in library.Sets)
                {
                    var set=browser.visibility.VisibleSet(original,browser.watching);
                    if (set.Items.Count==0) continue;
                    if (libraryQuery.Length!=0&&!set.Matches(libraryQuery)) continue;
                    set.Availability=browser.CheckDiyCollection(set,remote);
                    displayed.Add(set);
                }
                if (remote>0)
                {
                    var delayed=displayed.FindAll(s=>s.Availability.Filter!=1);
                    displayed.RemoveAll(s=>s.Availability.Filter!=1);
                    displayed.AddRange(delayed);
                }
                if (!browser.watching) PinnedFirst(displayed,browser.collectionPins);
                int localCount=displayed.Count;
                if (remote>0)
                {
                    foreach (var set in browser.RemoteOnlyCollections(library))
                    {
                        if (libraryQuery.Length!=0&&!set.Matches(libraryQuery)) continue;
                        MarkTeamOnly(set,remote);
                        displayed.Add(set);
                    }
                }
                if (refocusPin!=null)
                {
                    setIndex=Math.Max(0,displayed.FindIndex(s=>s.PinKey==refocusPin));
                    refocusPin=null;
                }
                var signature=localCount+"|"+string.Join("|",displayed.ConvertAll(s=>s.PinKey??CollectionKey(s.Identity.Key)).ToArray());
                if (signature!=librarySignature)
                {
                    if (!dirtyGrid&&SelectedSet!=null) setIndex=Math.Max(0,displayed.FindIndex(s=>s.PinKey==SelectedSet.PinKey&&s.Identity.Key==SelectedSet.Identity.Key));
                    dirtyGrid=true;
                    librarySignature=signature;
                }
                else if (!dirtyGrid)
                    for(int i=localCount;i<displayed.Count;i++) diyCards[i].set=displayed[i];
            }

            void MarkTeamOnly(Collection set,int remote)
            {
                var r=set.Availability=browser.CheckDiyCollection(set,remote);
                r.Status=Words.Get(Word.FilterTeamOnly);
                r.Blocked=true;
            }

            void ToggleCollection(DiyCard card)
            {
                if (!CanPinCollection||browser.Frozen||card.set.PinKey==null||!diyCards.Contains(card)) return;
                browser.ToggleCollectionPin(card.set.PinKey);
                refocusPin=card.set.PinKey;
                dirtyGrid=true;
            }

            void CreateCollectionCard(T17Button button,DiyCard c)
            {
                var t=button.transform;
                const float y=19;
                c.face=Face(button,CardWidth,CardHeight-y,17,Color.white,Ice,Rgb(0x68a4c4));
                Place(c.face.transform,0,y,CardWidth,CardHeight-y);
                Place(t.Find("Depth"),0,y+5,CardWidth,CardHeight-y);
                for(int j=0;j<2;j++)
                {
                    var paper=Box(t,"Paper",j==0?13:24,j==0?12:6,j==0?284:262,100,15,
                        j==0?Rgb(0x74bedf):Deep,Ice);
                    paper.transform.localRotation=Quaternion.Euler(0,0,j==0?-2:2);
                    paper.transform.SetAsFirstSibling();
                }
                c.title=Require<T17Text>(t,"Title");
                Configure(c.title,24);
                Place(c.title.transform,10,154,290,32);
                c.photo=Box(t,"Kitchen",8,y+7,PhotoWidth,126,11,Deep);
                var pin=c.pin=Box(t,"Pin",256,34,39,39,14,Deep);
                var ink=Color.white;
                Box(pin.transform,"Head",11,7,17,4,2,ink);
                Box(pin.transform,"Body",14,10,11,10,1,ink);
                Box(pin.transform,"Base",9,18,21,5,2,ink);
                Box(pin.transform,"Point",18,22,3,11,1,ink);
                if (!browser.watching)
                {
                    pin.raycastTarget=true;
                    pin.gameObject.AddComponent<PointerAction>().Click=()=>Guard(()=>ToggleCollection(c));
                }
                var pill=Box(t,"Counter",175,111,120,34,12,new Color(.04f,.16f,.24f,.9f));
                c.counter=TextAt(pill.transform,3,0,114,34,19);
                c.counter.color=Color.white;
                c.teamOnly=TextAt(t,15,55,280,55,28,Words.Get(Word.TeamOnlyCard));
                c.teamOnly.color=Color.white;
                c.strip=Box(t,"Status",7,186,296,28,9,Ice);
                c.status=TextAt(c.strip.transform,3,0,290,28,19);
            }

            void BindCollection(DiyCard c,int row)
            {
                Label(c.title,c.set.Name);
                bool local=c.item!=null;
                c.teamOnly.gameObject.SetActive(!local);
                c.counter.transform.parent.gameObject.SetActive(local);
                bool pinned=browser.watching?browser.hostCollections?.Pins.Contains(row)==true:
                    browser.collectionPins.Contains(c.set.PinKey);
                c.pin.gameObject.SetActive(browser.watching?pinned:local);
                c.pin.Fill(pinned?Amber:Rgb(0x539bbf),pinned?Rust:Deep);
                if (!local) return;
                int total=c.set.Items.Count;
                Label(c.counter,libraryQuery.Length==0?Words.Levels(total,false):
                    Words.Format(Word.LevelRatio,c.set.Search(libraryQuery).Count,total));
            }

            void RebuildDiy()
            {
                encodedCollections=null;
                var source=FocusedSource;
                CancelPreview();
                bool editing=search.isFocused||Selected==search.gameObject;
                Control="DIYLevel cards";
                bool stack=openedSet==null;
                // Keep native grid indices fixed. Only the active prefix participates
                // in layout and explicit navigation when search results shrink.
                if (cardPool.Count==0||pooledStack!=stack||pooledGuest!=browser.watching)
                {
                    kitchens.ClearContents();
                    cardPool.Clear();
                    pooledStack=stack;
                    pooledGuest=browser.watching;
                }
                levels.Clear();
                cards.Clear();
                diyCards.Clear();
                ShowVersionTable(stack);
                Label(searchHint,stack?Words.Get(Word.SearchLibraryHint):Words.Get(Word.SearchCollectionHint));
                if (!editing) search.text=stack?libraryQuery:kitchenQuery;
                Label(searchCaption,search.text.Length==0?searchHint.text:search.text);
                var items=stack?null:openedSet.Search(kitchenQuery);
                int count=stack?displayed.Count:items.Count;
                if (!stack)
                {
                    string amount=kitchenQuery.Length==0?Words.Levels(count,true):
                        Words.Format(Word.MatchedLevels,count,openedSet.Items.Count);
                    Label(summary,openedSet.Name+"   ·   "+amount);
                }
                diyIndex=stack?Mathf.Clamp(setIndex,0,Math.Max(0,count-1)):0;
                if (!stack&&restoreKitchen!=null&&count>0)
                {
                    int match=items.FindIndex(k=>k.Key==restoreKitchen);
                    diyIndex=match>=0?match:Math.Min(restoreIndex,count-1);
                }
                restoreKitchen=null;
                for(int i=0;i<count;i++)
                {
                    int n=i;
                    var set=openedSet??displayed[i];
                    bool create=i==cardPool.Count;
                    var c=create?new DiyCard():cardPool[i];
                    var item=stack?(set.Items.Count==0?null:set.Items[0]):items[i];
                    if (!create&&c.item!=item) c.photo.Photo(null);
                    c.set=set;
                    c.item=item;
                    if (!stack) c.level=Level.FromKitchen(set,c.item);
                    diyCards.Add(c);
                    if (create)
                    {
                        var button=c.button=MakeButton(kitchens.m_ContentParent,"DiyCard_"+i,()=>{if (SelectDiy(n,c)) Confirm();});
                        button.OnButtonSelect+=_=>Guard(()=>SelectDiy(n,c));
                        button.OnButtonPointerEnter+=_=>Guard(()=>SelectDiy(n,c));
                        if (stack) CreateCollectionCard(button,c);
                        else
                        {
                            c.tile=CreateKitchenCard(button,c.level,()=>ToggleKitchen(c));
                            c.photo=c.tile.photo;
                        }
                        kitchens.AddNewObject(button.gameObject);
                        cardPool.Add(c);
                    }
                    levels.Add(c.button);
                    c.button.gameObject.SetActive(true);
                    if (stack) BindCollection(c,i);
                    else
                    {
                        Label(c.tile.title,c.level.Name);
                        PaintHeart(c.tile.heart,browser.pins.Contains(c.item.Key));
                    }
                }
                for(int i=count;i<cardPool.Count;i++) cardPool[i].button.gameObject.SetActive(false);
                LayoutRebuilder.ForceRebuildLayoutImmediate(kitchens.m_ContentParent);
                kitchens.ResetPosition();
                if (!InputBlocked&&!editing&&!source&&count>0) kitchens.ResetSelection(true);
                dirtyGrid=false;
                HighlightDiy();
                LinkColumns();
                var focus=count>0?levels[diyIndex].gameObject:searchButton.gameObject;
                if (!InputBlocked&&!editing)
                {
                    var target=source?source.gameObject:focus;
                    if (Selected!=target) Owner.CachedEventSystem.SetSelectedGameObject(target);
                }
                RevealCard(diyIndex,diyIndex/Columns*Pitch);
                if (count==0)
                {
                    Label(heading,"DIY");
                    bool hidden=!browser.watching&&libraryQuery.Length==0&&browser.visibility.Hidden.Count>0;
                    Label(note,Words.Get(!stack?Word.NoMatchingLevels:library.Sets.Count==0?Word.WaitingForDiyLevel:
                        hidden?Word.AllLevelsHidden:Word.NoMatchingCollections));
                    if (!stack) foreach(var tile in tiles) tile.gameObject.SetActive(false);
                    if (stack) Label(summary,"");
                    Label(enterTitle,"");
                    PaintEnter(true);
                }
            }

            bool SelectDiy(int n,DiyCard card)
            {
                if (!Diy||dirtyGrid||n>=diyCards.Count||card!=diyCards[n]) return false;
                RevealCard(n);
                if (n!=diyIndex)
                {
                    diyIndex=n;
                    if (openedSet==null) setIndex=n;
                    HighlightDiy();
                    LinkSources();
                }
                return true;
            }

            void HighlightDiy()
            {
                warning=null;
                nextCheck=0;
                for(int i=0;i<diyCards.Count;i++)
                {
                    var c=diyCards[i];
                    if (c.tile!=null)
                    {
                        c.tile.rating=Rating(c.item);
                        c.tile.Highlight(i==diyIndex);
                        continue;
                    }
                    c.face.Fill(i==diyIndex?Rgb(0xffb841):Color.white,i==diyIndex?Rgb(0xff872a):Ice);
                    c.title.color=i==diyIndex?Color.white:Ink;
                }
                if (SelectedSet==null) return;
                if (openedSet==null) Label(summary,Words.Get(Word.Collections)+"    "+(diyIndex+1)+" / "+diyCards.Count);
            }

            static int RemotePlayers()
            {
                int count=0;
                var users=ClientUserSystem.m_Users;
                for(int i=0;i<users.Count;i++) if (!users._items[i].IsLocal) count++;
                return count;
            }

            void RefreshReports()
            {
                if (openedSet==null) RefreshVersionTable();
                var set=SelectedSet;
                if (set==null) return;
                var active=diyCards[diyIndex];
                var report=openedSet==null?set.Availability:browser.CheckDiyCollection(set,RemotePlayers(),active.item.Scene);
                if (openedSet==null)
                {
                    foreach(var c in diyCards)
                    {
                        var r=c.set.Availability;
                        int done=library.Progress(c.set);
                        Label(c.status,r.Status+(done<0?"":"     "+done+" / "+c.set.Items.Count));
                        PaintAvailability(c.strip,c.status,r);
                    }
                    Label(heading,set.Name);
                    string info=set.Author+(active.item==null?"":"    v"+set.Version+"    "+Words.Levels(set.Items.Count,false));
                    if (RemotePlayers()>0) info+="\n"+report.Details.Replace("\n","    ");
                    Label(note,info);
                    Label(enterTitle,active.item==null?Words.Get(Word.HostMissing):Words.Get(Word.BrowseLevels));
                }
                else
                {
                    ShowKitchenScores(TargetKitchen,report);
                }
                if (openedSet==null) PaintEnter(active.item==null);
            }

            void ShowKitchenScores(Level level,Report report)
            {
                Label(heading,level.Name);
                if (warning==null||Time.unscaledTime>warningUntil)
                {
                    string hint=level.DiySet.Name+"  ·  "+report.Status;
                    Label(note,hint);
                }
                diyBlock=report.Blocked?report.Status:null;
            }

            Image loader;
            Kitchen loading;
            float deadline;
            readonly Dictionary<Kitchen,float> retryAt=new Dictionary<Kitchen,float>();

            internal void CancelPreview()
            {
                if (loading!=null&&loader) library.Cancel(loader);
                loading=null;
            }

            // FastInit has one asynchronous image binding. Serialize requests
            // and never retain ownership of sprites evicted by its LRU cache.
            void RefreshPictures()
            {
                float now=Time.unscaledTime;
                if (loading!=null)
                {
                    if (library.Answered(loader)||now>=deadline)
                    {
                        if (loader.sprite) loading.Image=loader.sprite;
                        if (!loading.Image) retryAt[loading]=now+10;
                        CancelPreview();
                    }
                }
                int selected=Diy?diyIndex:browser.index;
                int count=Diy?diyCards.Count:bound.Count;
                int first=Mathf.Max(0,Mathf.FloorToInt(kitchens.m_ContentParent.anchoredPosition.y/Pitch))*Columns;
                for(int i=-1;i<count;i++)
                {
                    int n=i<0?selected:i;
                    if (i>=0&&(n==selected||n<first||n>=first+(VisibleRows+1)*Columns)) continue;
                    var item=Diy?diyCards[n].item:bound[n].Kitchen;
                    if (item==null) continue;
                    var photo=Diy?diyCards[n].photo:cards[n].photo;
                    float retry;
                    if (!item.Image&&loading==null&&(!retryAt.TryGetValue(item,out retry)||retry<=now))
                    {
                        if (library.Request(loader,item)) { loading=item; deadline=now+3; }
                        else if (!item.Image) retryAt[item]=now+10;
                    }
                    photo.Photo(item.Image);
                    photo.Fill(item.Image?Color.white:Deep,item.Image?Color.white:Ink);
                }
            }

            void RefreshDiy()
            {
                Control="DIYLevel";
                float now=Time.unscaledTime;
                if (!interrupted&&now>=searchAt&&string.IsNullOrEmpty(Input.compositionString)) SearchDiy(search.text.Trim());
                if (now>=nextCheck&&browser.RefreshDiyCatalog())
                {
                    openedSet=null;
                    dirtyGrid=true;
                    retryAt.Clear();
                    UpdateFavoriteCount();
                }
                if (openedSet==null&&(dirtyGrid||now>=nextCheck)) UpdateLibrary();
                if (dirtyGrid) RebuildDiy();
                if (now>=nextCheck)
                {
                    nextCheck=now+1;
                    RefreshReports();
                }
                if (diyCards.Count==0) return;
                FollowScroll(diyIndex);
                RefreshPictures();
            }
        }
    }
}
