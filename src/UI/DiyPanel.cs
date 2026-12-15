using System;
using System.Collections.Generic;
using HarmonyLib;
using Team17.Online;
using UnityEngine;
using UnityEngine.UI;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        bool InDiy => panel!=null && panel.Diy;
        bool invokingDiy, diyPickerShown;

        // DIYLevel normally opens its picker from the DLC carousel. Supply the
        // active root instead only during our explicit OnLevelSelected call.
        [HarmonyPatch(typeof(SelectSaveDialog),"Show")]
        static class DiyPicker
        {
            [HarmonyPriority(Priority.Last)]
            static void Prefix(SelectSaveDialog __instance,ref GamepadUser __0,ref BaseMenuBehaviour __1)
            {
                var b=instance;
                if (!b||!b.invokingDiy||__instance.DLC!=15) return;
                __0=b.root.CurrentGamepadUser;
                __1=b.root;
                // Removing a menu below the top of the root stack also closes
                // every newer menu, so pop the browser before pushing the picker.
                b.selecting=__instance;
                b.Close();
            }
            static void Postfix(SelectSaveDialog __instance,bool __result)
            {
                var b=instance;
                if (b&&b.invokingDiy&&__instance.DLC==15&&__result) b.diyPickerShown=true;
            }
        }

        sealed partial class NativePanel
        {
            bool HasDiy => Installed;
            internal bool Diy {get;private set;}
            DiyLibrary library => browser.diyCatalog;
            Collection openedSet;
            int diyIndex, setIndex;
            float nextCheck, warningUntil;
            string warning;
            bool dirtyGrid;
            bool resetMedals;
            T17Text shortcut;
            T17Button officialButton,diyButton;
            T17Text officialTitle,diyTitle,backTitle,packageVersions,summary;
            GameObject diyBar;
            readonly List<DiyCard> diyCards=new List<DiyCard>();
            readonly List<Collection> displayed=new List<Collection>();
            T17Text filterTitle;
            int filter;
            string filterSignature;
            Collection SelectedSet => diyCards.Count==0?null:diyCards[diyIndex].set;
            InputField search;
            string libraryQuery="", kitchenQuery="";

            static GameObject ButtonOf(T17Text title) => title.transform.parent.gameObject;

            void CreateSources(Transform board)
            {
                officialTitle=ActionButton(board,"Official",765,77,170,()=>Official(1));
                diyTitle=ActionButton(board,"DIY",947,77,156,OpenLibrary);
                officialButton=ButtonOf(officialTitle).GetComponent<T17Button>();
                diyButton=ButtonOf(diyTitle).GetComponent<T17Button>();
                Label(officialTitle,Words.Get(0));
                Label(diyTitle,Local("DIY 关卡","DIY"));
                diyBar=Box(board,"Library",Left,155,Right-Left,55,14,Rgb(0xb9e4f4)).gameObject;
                var t=diyBar.transform;
                backTitle=ActionButton(t,"Collections",0,0,320,()=>{ if (openedSet==null) Official(1); else Back(); });
                filterTitle=ActionButton(t,"Filter",335,0,320,ChangeFilter);
                summary=TextAt(t,668,0,250,55,25);
                packageVersions=TextAt(t,928,0,350,55,21);
                CreateDiySearch(t);
                CreateVersionTable(heading.transform.parent);
                CreateFavoriteFilters(board);
                var receiver=new GameObject("ThumbnailReceiver",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
                receiver.transform.SetParent(board,false);
                loader=receiver.GetComponent<Image>();
                loader.enabled=false;
                DisplayDiy(false);
            }

            void CreateDiySearch(Transform t)
            {
                var box=Box(t,"DiySearch",1290,0,400,54,14,Ice);
                box.raycastTarget=true;
                var input=TextAt(box.transform,14,0,372,54,23);
                var placeholder=TextAt(box.transform,14,0,372,54,22,Local("搜索关卡、关卡集或作者","Search levels, packs or authors"));
                placeholder.color=Deep;
                input.alignment=placeholder.alignment=TextAnchor.MiddleLeft;
                search=box.gameObject.AddComponent<InputField>();
                search.targetGraphic=box;
                search.textComponent=input;
                search.placeholder=placeholder;
                search.characterLimit=80;
                search.interactable=!browser.watching;
                search.onEndEdit.AddListener(value=>Guard(()=>SearchDiy(value.Trim())));
                Label(ActionButton(t,"Clear",1696,0,56,()=>SearchDiy("")),"×");
            }

            void SearchDiy(string value)
            {
                if (!Diy) return;
                search.text=value;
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
                Diy=value;
                Label(shortcut,value?"Q / E    "+Local("切换分类","Categories")+"       M / Y    "+Local("筛选","Filter"):
                    "Q / E       LB / RB    DLC       F / X    "+Words.Get(1));
                diyBar.SetActive(value);
                for(int i=1;i<packs.Count;i++) packs[i].gameObject.SetActive(!value);
                ButtonOf(slotTitle).SetActive(!value);
                ButtonOf(modeTitle).SetActive(!value);
                ShowVersionTable(value);
                PaintSources();
            }

            void ShowVersionTable(bool show)
            {
                foreach(var tile in tiles) tile.gameObject.SetActive(!show);
                versionTable.SetActive(show);
            }

            void PaintSources()
            {
                var active=Rgb(0xff932e);
                var normal=Rgb(0x358cb3);
                ((PanelGraphic)officialButton.targetGraphic).Fill(!Diy&&browser.group>0?active:normal,!Diy&&browser.group>0?Rust:Deep);
                ((PanelGraphic)diyButton.targetGraphic).Fill(Diy?active:normal,Diy?Rust:Deep);
            }

            void LinkSources()
            {
                var buttons=new[]{packs[0],officialButton,diyButton};
                var down=Diy?(levels.Count==0?null:levels[diyIndex]):packs[Math.Max(1,browser.group)];
                for(int i=0;i<buttons.Length;i++)
                    buttons[i].navigation=new Navigation {mode=Navigation.Mode.Explicit,
                        selectOnLeft=i>0?buttons[i-1]:null,selectOnRight=i<2?buttons[i+1]:null,selectOnDown=down};
                if (Diy) return;
                if (browser.group==0) { LinkFavoriteFilters(); return; }
                for(int i=1;i<packs.Count;i++)
                {
                    var nav=packs[i].navigation;
                    nav.selectOnUp=officialButton;
                    packs[i].navigation=nav;
                }
            }

            void Official(int group)
            {
                if (Diy)
                {
                    CancelPreview();
                    DisplayDiy(false);
                    diyCards.Clear();
                    shownRevision=-1;
                    resetMedals=true;
                    bound=null;
                }
                browser.SelectGroup(group);
            }

            void OpenLibrary()
            {
                Control="DIYLevel catalog";
                if (library==null) browser.diyCatalog=new DiyLibrary();
                library.Refresh();
                openedSet=null;
                favoriteBar.SetActive(false);
                emptyFavorites.gameObject.SetActive(false);
                DisplayDiy(true);
                dirtyGrid=true;
                nextCheck=0;
            }

            void Back()
            {
                if (browser.Frozen) browser.CancelPreparation();
                else if (Diy&&openedSet!=null) OpenLibrary();
                else browser.BackOrExit();
            }

            internal bool HandleDiyKeys()
            {
                if (!diyButton) return false;
                if (search&&search.isFocused) return true;
                bool prev=Input.GetKeyDown(KeyCode.Q),next=Input.GetKeyDown(KeyCode.E);
                if (prev||next)
                {
                    int source=Diy?2:browser.group==0?0:1;
                    source=(source+(prev?2:1))%3;
                    if (source==2) OpenLibrary(); else Official(source);
                    return true;
                }
                if (!Diy) return false;
                if (openedSet!=null&&!dirtyGrid&&diyCards.Count>0&&(Input.GetKeyDown(KeyCode.F)||Input.GetKeyDown(KeyCode.JoystickButton2)))
                    ToggleKitchen(diyCards[diyIndex]);
                if (Input.GetKeyDown(KeyCode.M)||Input.GetKeyDown(KeyCode.JoystickButton3)) ChangeFilter();
                return true;
            }

            void Confirm()
            {
                if (browser.exiting) { browser.ExitBrowser(); return; }
                if (!Diy)
                {
                    var row=browser.SelectedRow;
                    if (row!=null&&row.IsDiy) ConfirmKitchen(row.DiySet,row.Kitchen);
                    else if (row!=null&&!browser.Card(row).Locked) browser.BeginPreparation(row);
                    return;
                }
                if (dirtyGrid||!Host||SelectedSet==null||SelectedSet.Items.Count==0) return;
                if (openedSet==null)
                {
                    setIndex=diyIndex;
                    openedSet=SelectedSet;
                    kitchenQuery=openedSet.MatchesMetadata(libraryQuery)?"":libraryQuery;
                    dirtyGrid=true;
                    return;
                }
                ConfirmKitchen(openedSet,diyCards[diyIndex].item);
            }

            void ConfirmKitchen(Collection set,Kitchen item)
            {
                if (!Host) return;
                if (library.Refresh())
                {
                    if (Diy) OpenLibrary(); else browser.RefreshFavorites();
                    return;
                }
                var report=library.Check(set,library.Context(set),RemotePlayers(),true);
                if (report.Blocked) { Label(note,report.Status); return; }
                string confirm=item.Key+"|"+report.Status+"|"+report.Details;
                if (report.Warn&&(warning!=confirm||Time.unscaledTime>warningUntil))
                {
                    warning=confirm;
                    warningUntil=Time.unscaledTime+5;
                    Label(note,report.Status+Local(" · 再次确认继续"," · Confirm again"));
                    return;
                }
                browser.BeginPreparation(browser.Target);
            }

            internal void LaunchKitchen(Collection set,Kitchen item)
            {
                if (library.Refresh()) { OpenLibrary(); return; }
                var check=library.Check(set,library.Context(set),RemotePlayers(),true);
                if (check.Blocked) { Label(note,check.Status); return; }
                if (browser.mapRoot) { browser.ChangeCampaign(item.Key); return; }
                CancelPreview();
                browser.diyPickerShown=false;
                browser.diyLaunch=item.Key;
                browser.SetPicker(item.Key);
                browser.invokingDiy=true;
                try { library.Launch(item,browser.root); }
                catch
                {
                    browser.diyLaunch=null;
                    browser.selecting=null;
                    browser.RevealPicker();
                    browser.SetPicker("");
                    throw;
                }
                finally { browser.invokingDiy=false; }
                if (!browser.diyPickerShown)
                {
                    browser.diyLaunch=null;
                    browser.selecting=null;
                    browser.SetPicker("");
                    if (!browser.visible) throw new InvalidOperationException("DIYLevel save picker failed to open");
                    browser.Logger.LogWarning("[DIY] Save picker not shown for "+item.Scene);
                    warning="picker";
                    warningUntil=Time.unscaledTime+5;
                    Label(note,Local("选档窗口未打开，请查看日志","Picker did not open. Check log."));
                    return;
                }
                browser.Logger.LogInfo("[DIY] Requested DIYLevel save picker for "+item.Scene);
            }

            sealed class DiyCard
            {
                internal Collection set;
                internal PanelGraphic face,photo,strip,heart;
                internal T17Text title,count,status;
                internal Kitchen item;
            }

            void ChangeFilter()
            {
                if (openedSet!=null||RemotePlayers()==0) return;
                filter=(filter+1)%6;
                setIndex=0;
                dirtyGrid=true;
                nextCheck=0;
            }

            void UpdateLibrary()
            {
                int remote=RemotePlayers();
                if (remote==0) filter=0;
                var labels=Local("本地|全员可玩|缺包|版本异常|待确认|队友独有",
                    "Local|Ready|Missing|Version|Unverified|Team only").Split('|');
                Label(filterTitle,(remote>0?"M / Y   ":"")+labels[filter]);
                var context=library.Sets.Count==0?null:library.Context(library.Sets[0]);
                displayed.Clear();
                if (filter==5)
                {
                    foreach (var set in library.Remote())
                    {
                        var r=library.Check(set,context,remote);
                        r.Status=labels[5];
                        r.Blocked=true;
                        set.Availability=r;
                        displayed.Add(set);
                    }
                }
                else
                {
                    foreach (var set in library.Sets)
                    {
                        var r=set.Availability=library.Check(set,context,remote);
                        if (filter==0||filter==r.Filter) displayed.Add(set);
                    }
                    if (remote>0&&filter==0)
                    {
                        var delayed=displayed.FindAll(s=>s.Availability.Filter!=1);
                        displayed.RemoveAll(s=>s.Availability.Filter!=1);
                        displayed.AddRange(delayed);
                    }
                }
                if (libraryQuery.Length!=0) displayed.RemoveAll(set=>!set.Matches(libraryQuery));
                var signature=filter+"|"+string.Join("|",displayed.ConvertAll(s=>s.Uid??s.Name+" "+s.Author).ToArray());
                if (signature!=filterSignature)
                {
                    if (!dirtyGrid&&SelectedSet!=null) setIndex=Math.Max(0,displayed.IndexOf(SelectedSet));
                    dirtyGrid=true;
                    filterSignature=signature;
                }
                else if (filter==5&&!dirtyGrid)
                    for(int i=0;i<displayed.Count;i++) diyCards[i].set=displayed[i];
            }

            void RebuildDiy()
            {
                CancelPreview();
                Control="DIYLevel cards";
                kitchens.ClearContents();
                levels.Clear();
                cards.Clear();
                diyCards.Clear();
                bool stack=openedSet==null;
                ShowVersionTable(stack);
                Label(shortcut,stack?"Q / E    "+Local("切换分类","Categories")+"       M / Y    "+Local("筛选","Filter"):
                    "Q / E    "+Local("切换分类","Categories")+"       F / X    "+Words.Get(1));
                ButtonOf(filterTitle).SetActive(stack);
                search.text=stack?libraryQuery:kitchenQuery;
                var items=stack?null:openedSet.Search(kitchenQuery);
                int count=stack?displayed.Count:items.Count;
                diyIndex=stack?Mathf.Clamp(setIndex,0,Math.Max(0,count-1)):0;
                for(int i=0;i<count;i++)
                {
                    int n=i;
                    var set=openedSet??displayed[i];
                    var c=new DiyCard {set=set,item=stack?(set.Items.Count==0?null:set.Items[0]):items[i]};
                    diyCards.Add(c);
                    var button=MakeButton(kitchens.m_ContentParent,"DiyCard_"+i,()=>{if (SelectDiy(n,c)) Confirm();});
                    button.OnButtonSelect+=_=>Guard(()=>SelectDiy(n,c));
                    button.OnButtonPointerEnter+=_=>Guard(()=>SelectDiy(n,c));
                    levels.Add(button);
                    var t=button.transform;
                    float y=stack?19:0;
                    c.face=Face(button,CardWidth,CardHeight-y,17,Color.white,Ice,Rgb(0x68a4c4));
                    Place(c.face.transform,0,y,CardWidth,CardHeight-y);
                    Place(t.Find("Depth"),0,y+5,CardWidth,CardHeight-y);
                    if (stack)
                    {
                        for (int j=0;j<2;j++)
                        {
                            var paper=Box(t,"Paper",j==0?13:24,j==0?12:6,j==0?284:262,100,15,
                                j==0?Rgb(0x74bedf):Deep,Ice);
                            paper.transform.localRotation=Quaternion.Euler(0,0,j==0?-2:2);
                            paper.transform.SetAsFirstSibling();
                        }
                    }
                    c.title=Require<T17Text>(t,"Title");
                    Configure(c.title,stack?24:27);
                    Place(c.title.transform,10,stack?154:178,290,stack?32:39);
                    Label(c.title,stack?set.Name:c.item.Name);
                    c.photo=Box(t,"Kitchen",8,y+7,PhotoWidth,stack?126:PhotoHeight,11,Deep);
                    if (!stack)
                    {
                        c.heart=CreateHeart(t,()=>ToggleKitchen(c));
                        PaintHeart(c.heart,browser.pins.Contains(c.item.Key));
                    }
                    var pill=Box(t,"Counter",217,stack?111:135,78,34,12,new Color(.04f,.16f,.24f,.9f));
                    c.count=TextAt(pill.transform,2,0,74,34,19);
                    c.count.color=Color.white;
                    if (c.item==null)
                    {
                        pill.gameObject.SetActive(false);
                        TextAt(t,15,55,280,55,28,Local("仅队友安装","Team only")).color=Color.white;
                    }
                    if (stack)
                    {
                        c.strip=Box(t,"Status",7,186,296,28,9,Ice);
                        c.status=TextAt(c.strip.transform,3,0,290,28,19);
                    }
                    kitchens.AddNewObject(button.gameObject);
                }
                for(int i=0;i<count;i++)
                    levels[i].navigation=new Navigation{mode=Navigation.Mode.Explicit,
                        selectOnUp=i>=Columns?levels[i-Columns]:diyButton,
                        selectOnDown=i+Columns<count?levels[i+Columns]:null,
                        selectOnLeft=i%Columns>0?levels[i-1]:null,
                        selectOnRight=i%Columns<Columns-1&&i+1<count?levels[i+1]:null};
                LayoutRebuilder.ForceRebuildLayoutImmediate(kitchens.m_ContentParent);
                kitchens.ResetPosition();
                kitchens.ResetSelection(true);
                dirtyGrid=false;
                PaintTab(0,false);
                HighlightDiy();
                LinkSources();
                Owner.CachedEventSystem.SetSelectedGameObject(count>0?levels[diyIndex].gameObject:diyButton.gameObject);
                if (count>0) kitchens.ScrollToEntry(levels[diyIndex].gameObject,false);
                Label(backTitle,Words.Get(8)+"  /  "+(stack?Words.Get(0):Local("关卡集","Collections")));
                if (count==0)
                {
                    Label(heading,"DIY");
                    Label(note,!stack?Local("没有匹配的关卡","No matching levels"):
                        filter==0&&library.Sets.Count==0?Local("等待 DIYLevel 加载关卡集","Waiting for DIYLevel"):Local("没有匹配的关卡集","No matching collections"));
                    if (!stack) foreach(var tile in tiles) tile.gameObject.SetActive(false);
                    Label(summary,""); Label(packageVersions,""); Label(enterTitle,"");
                }
            }

            bool SelectDiy(int n,DiyCard card)
            {
                if (!Diy||dirtyGrid||n>=diyCards.Count||card!=diyCards[n]) return false;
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
                    c.face.Fill(i==diyIndex?Amber:Color.white,i==diyIndex?Rgb(0xff8628):Ice);
                    c.title.color=i==diyIndex?Color.white:Ink;
                    Label(c.count,openedSet==null?c.set.Items.Count+Local(" 关"," lv."):Rating(c.item)+" ★");
                }
                if (SelectedSet==null) return;
                Label(summary,(openedSet==null?Local("关卡集","Collections"):openedSet.Name)+"    "+(diyIndex+1)+" / "+diyCards.Count);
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
                var report=openedSet==null?set.Availability:library.Check(set,library.Context(set),RemotePlayers());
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
                    Label(note,set.Author+(active.item==null?"":"    v"+set.Version+"    "+set.Items.Count+Local(" 关"," levels")));
                    Label(packageVersions,report.Details.Replace("\n","    "));
                    Label(enterTitle,active.item==null?Local("房主未安装","Host missing"):Local("浏览关卡","Browse levels"));
                }
                else
                {
                    Label(packageVersions,"");
                    ShowKitchenScores(set,active.item,report);
                }
                bool blocked=active.item==null||openedSet!=null&&report.Blocked;
                PaintEnter(blocked);
            }

            void ShowKitchenScores(Collection set,Kitchen item,Report report)
            {
                Label(heading,item.Name);
                if (warning==null||Time.unscaledTime>warningUntil)
                    Label(note,set.Name+"  ·  "+report.Status);
                Label(enterTitle,report.Blocked?report.Status:Words.Get(7));
                var values=library.Scores(set,item);
                for(int p=0;p<Players;p++)
                for(int s=0;s<3;s++)
                {
                    if (LocalColumn(p)) values[p,s]=library.LocalResults(item)[s];
                    else if (browser.remoteKey==item.Key&&browser.remote[p,s]!=null)
                        values[p,s]=browser.remote[p,s];
                }
                for(int col=0;col<5;col++)
                for(int row=0;row<5;row++)
                {
                    var tile=tiles[col,row];
                    tile.gameObject.SetActive(row<4);
                    if (row==4) continue;
                    var color=col==0||row==0?Deep:Rgb(0xdceff9);
                    tile.Fill(color,color);
                    string value=row==0?(col==0?Words.Get(3):col+"P"):
                        col==0?Words.Get(4)+" "+row:!LocalColumn(col-1)&&browser.peerSlots[col-1]<0?"—":values[col-1,row-1]??"—";
                    var parts=value.Split('\n');
                    Label(cells[col,row],parts[0]);
                    if (medalLabels[col,row])
                    {
                        Label(medalLabels[col,row],parts.Length>1?parts[1]:"");
                        Place(cells[col,row].transform,2,parts.Length>1?3:0,67,parts.Length>1?34:68);
                    }
                }
            }

            void PaintEnter(bool blocked)
            {
                enterFace.Fill(blocked?Rgb(0x82aec0):Rgb(0xffb949),blocked?Rgb(0x6293ae):Rgb(0xf88021));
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
                        else retryAt[loading]=now+10;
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
                if (now>=nextCheck&&library.Refresh()) { openedSet=null; dirtyGrid=true; retryAt.Clear(); }
                if (openedSet==null&&(dirtyGrid||now>=nextCheck)) UpdateLibrary();
                if (dirtyGrid) RebuildDiy();
                if (now>=nextCheck)
                {
                    nextCheck=now+1;
                    RefreshReports();
                }
                if (diyCards.Count==0) return;
                RefreshPictures();
            }
        }
    }
}
