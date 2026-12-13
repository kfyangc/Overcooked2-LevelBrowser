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
            bool HasDiy => !browser.watching&&!browser.mapRoot&&Installed;
            internal bool Diy {get;private set;}
            DiyLibrary library;
            Collection openedSet;
            int diyIndex, setIndex, slide;
            float nextSlide, nextCheck, warningUntil;
            string warning;
            bool paused, dirtyGrid;
            bool resetMedals;
            T17Text shortcut;
            T17Button officialButton,diyButton;
            T17Text officialTitle,diyTitle,backTitle,playTitle,previewTitle,versions,summary;
            GameObject diyBar;
            PanelGraphic large;
            readonly List<DiyCard> diyCards=new List<DiyCard>();
            readonly List<Collection> displayed=new List<Collection>();
            T17Text filterTitle;
            int filter;
            string filterSignature;
            Collection SelectedSet => openedSet??(diyCards.Count==0?null:diyCards[diyIndex].set);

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
                summary=TextAt(t,668,0,580,55,25);
                Label(ActionButton(t,"Previous",1260,0,130,()=>Advance(-1)),Local("上一张","Prev"));
                playTitle=ActionButton(t,"Pause",1402,0,184,TogglePause);
                Label(ActionButton(t,"Next",1598,0,154,()=>Advance(1)),Local("下一张","Next"));
                var side=heading.transform.parent;
                large=Box(side,"Preview",17,170,388,223,14,Ice);
                previewTitle=TextAt(side,17,398,388,47,25);
                versions=TextAt(side,17,448,388,130,23);
                var receiver=new GameObject("ThumbnailReceiver",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
                receiver.transform.SetParent(board,false);
                loader=receiver.GetComponent<Image>();
                loader.enabled=false;
                DisplayDiy(false);
            }

            void DisplayDiy(bool value)
            {
                Diy=value;
                Label(shortcut,value?"Q / E    LB / RB    "+Words.Get(16)+"       F / X    "+Local("暂停","Pause"):
                    "Q / E       LB / RB    DLC       F / X    "+Words.Get(1));
                diyBar.SetActive(value);
                for(int i=1;i<packs.Count;i++) packs[i].gameObject.SetActive(!value);
                ButtonOf(slotTitle).SetActive(!value);
                ButtonOf(modeTitle).SetActive(!value);
                SetPreviewArea(value);
                PaintSources();
            }

            void SetPreviewArea(bool show)
            {
                foreach(var tile in tiles) tile.gameObject.SetActive(!show);
                large.gameObject.SetActive(show);
                previewTitle.gameObject.SetActive(show);
                versions.gameObject.SetActive(show);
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
                if (library==null) library=new DiyLibrary();
                library.Refresh();
                openedSet=null;
                DisplayDiy(true);
                dirtyGrid=true;
                nextCheck=0;
            }

            void Back()
            {
                if (Diy&&openedSet!=null) OpenLibrary();
                else browser.Close();
            }

            internal bool HandleDiyKeys()
            {
                if (!diyButton) return false;
                bool prev=Input.GetKeyDown(KeyCode.Q),next=Input.GetKeyDown(KeyCode.E);
                if (prev||next)
                {
                    int source=Diy?2:browser.group==0?0:1;
                    source=(source+(prev?2:1))%3;
                    if (source==2) OpenLibrary(); else Official(source);
                    return true;
                }
                if (!Diy) return false;
                if (Input.GetKeyDown(KeyCode.JoystickButton4)) Advance(-1);
                if (Input.GetKeyDown(KeyCode.JoystickButton5)) Advance(1);
                if (!dirtyGrid&&(Input.GetKeyDown(KeyCode.F)||Input.GetKeyDown(KeyCode.JoystickButton2))) TogglePause();
                if (Input.GetKeyDown(KeyCode.M)||Input.GetKeyDown(KeyCode.JoystickButton3)) ChangeFilter();
                return true;
            }

            void Confirm()
            {
                if (!Diy) { browser.ChooseSave(); return; }
                if (dirtyGrid||!Host||SelectedSet==null||SelectedSet.Items.Count==0) return;
                if (openedSet==null)
                {
                    setIndex=diyIndex;
                    openedSet=SelectedSet;
                    dirtyGrid=true;
                    return;
                }
                if (library.Refresh()) { OpenLibrary(); return; }
                var report=library.Check(openedSet,library.Context(openedSet),RemotePlayers(),true);
                if (report.Blocked) { Label(note,report.Status); return; }
                var item=openedSet.Items[diyIndex];
                string confirm=item.Scene+"|"+report.Status+"|"+report.Details;
                if (report.Warn&&(warning!=confirm||Time.unscaledTime>warningUntil))
                {
                    warning=confirm;
                    warningUntil=Time.unscaledTime+5;
                    Label(note,report.Status+Local(" · 再次确认继续"," · Confirm again"));
                    return;
                }
                CancelPreview();
                browser.diyPickerShown=false;
                browser.invokingDiy=true;
                try { library.Launch(item,browser.root); }
                finally { browser.invokingDiy=false; }
                if (!browser.diyPickerShown)
                {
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
                internal PanelGraphic face,photo,strip;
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
                SetPreviewArea(stack);
                ButtonOf(filterTitle).SetActive(stack);
                int count=stack?displayed.Count:openedSet.Items.Count;
                diyIndex=stack?Mathf.Clamp(setIndex,0,Math.Max(0,count-1)):0;
                for(int i=0;i<count;i++)
                {
                    int n=i;
                    var set=openedSet??displayed[i];
                    var c=new DiyCard {set=set,item=set.Items.Count==0?null:set.Items[stack?0:i]};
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
                ResetSlide();
                LinkSources();
                Owner.CachedEventSystem.SetSelectedGameObject(count>0?levels[diyIndex].gameObject:diyButton.gameObject);
                if (count>0) kitchens.ScrollToEntry(levels[diyIndex].gameObject,false);
                Label(backTitle,Words.Get(8)+"  /  "+(stack?Words.Get(0):Local("关卡集","Collections")));
                if (count==0)
                {
                    Label(heading,"DIY");
                    Label(note,filter==0?Local("等待 DIYLevel 加载关卡集","Waiting for DIYLevel"):Local("没有匹配的关卡集","No matches"));
                    Label(summary,""); Label(versions,""); Label(previewTitle,""); Label(enterTitle,"");
                    large.Photo(null);
                }
            }

            bool SelectDiy(int n,DiyCard card)
            {
                if (!Diy||dirtyGrid||n>=diyCards.Count||card!=diyCards[n]) return false;
                if (n!=diyIndex)
                {
                    diyIndex=n;
                    if (openedSet==null) setIndex=n;
                    ResetSlide();
                    LinkSources();
                }
                return true;
            }

            void ResetSlide()
            {
                slide=0;
                warning=null;
                nextSlide=Time.unscaledTime+1;
                nextCheck=0;
                for(int i=0;i<diyCards.Count;i++)
                {
                    var c=diyCards[i];
                    c.face.Fill(i==diyIndex?Amber:Color.white,i==diyIndex?Rgb(0xff8628):Ice);
                    c.title.color=i==diyIndex?Color.white:Ink;
                    if (openedSet==null&&c.set.Items.Count!=0) c.item=c.set.Items[0];
                    Label(c.count,openedSet==null?c.set.Items.Count+Local(" 关"," lv."):(i+1)+" / "+c.set.Items.Count);
                }
                UpdateSlide();
            }

            void UpdateSlide()
            {
                bool canPlay=openedSet==null&&SelectedSet!=null&&SelectedSet.Items.Count>1;
                Label(playTitle,paused?Local("继续","Play"):Local("暂停","Pause"));
                ButtonOf(playTitle).SetActive(canPlay);
                diyBar.transform.Find("Previous").gameObject.SetActive(canPlay);
                diyBar.transform.Find("Next").gameObject.SetActive(canPlay);
                if (SelectedSet==null) return;
                var c=diyCards[diyIndex];
                if (openedSet==null&&c.item!=null)
                {
                    c.item=c.set.Items[slide];
                    Label(c.count,(slide+1)+" / "+c.set.Items.Count);
                    Label(previewTitle,c.item.Name);
                }
                Label(summary,(openedSet==null?Local("关卡集","Collections"):openedSet.Name)+"    "+(diyIndex+1)+" / "+diyCards.Count);
            }

            void TogglePause()
            {
                paused=!paused;
                nextSlide=Time.unscaledTime+2;
                UpdateSlide();
            }

            void Advance(int step)
            {
                if (dirtyGrid||openedSet!=null||SelectedSet==null||SelectedSet.Items.Count<2) return;
                int count=SelectedSet.Items.Count;
                slide=MoveSlide(slide,count,step);
                nextSlide=Time.unscaledTime+2;
                UpdateSlide();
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
                        var color=r.Blocked?Rgb(0xffdfe0):r.Warn?Rgb(0xffebbe):Rgb(0xc5f3e6);
                        c.strip.Fill(color,color);
                        c.status.color=r.Blocked?Rgb(0x9e3246):r.Warn?Rgb(0x8c550d):Rgb(0x116657);
                    }
                    Label(heading,set.Name);
                    Label(note,set.Author+(active.item==null?"":"    v"+set.Version+"    "+set.Items.Count+Local(" 关"," levels")));
                    Label(versions,report.Details);
                    Label(enterTitle,active.item==null?Local("房主未安装","Host missing"):Local("浏览关卡","Browse levels"));
                    if (active.item==null) { large.Photo(null); Label(previewTitle,Local("暂无本地预览","No local preview")); }
                }
                else
                {
                    Label(heading,active.item.Name);
                    if (warning==null||Time.unscaledTime>warningUntil)
                        Label(note,set.Name+"  ·  "+report.Status);
                    Label(enterTitle,report.Blocked?report.Status:Words.Get(7));
                    var values=library.Scores(set,active.item);
                    for(int col=0;col<5;col++)
                    for(int row=0;row<5;row++)
                    {
                        var tile=tiles[col,row];
                        tile.gameObject.SetActive(row<4);
                        if (row==4) continue;
                        var color=col==0||row==0?Deep:Rgb(0xdceff9);
                        tile.Fill(color,color);
                        string value=row==0?(col==0?Words.Get(3):col+"P"):
                            col==0?Words.Get(4)+" "+row:values[col-1,row-1]??"—";
                        var parts=value.Split('\n');
                        Label(cells[col,row],parts[0]);
                        if (medalLabels[col,row])
                        {
                            Label(medalLabels[col,row],parts.Length>1?parts[1]:"");
                            Place(cells[col,row].transform,2,parts.Length>1?6:0,67,parts.Length>1?43:87);
                        }
                    }
                }
                bool blocked=active.item==null||openedSet!=null&&report.Blocked;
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
                var selected=diyCards[diyIndex].item;
                if (selected==null) return;
                int first=Mathf.Max(0,Mathf.FloorToInt(kitchens.m_ContentParent.anchoredPosition.y/Pitch))*Columns;
                for(int i=-1;i<diyCards.Count;i++)
                {
                    int n=i<0?diyIndex:i;
                    if (i>=0&&(n==diyIndex||n<first||n>=first+(VisibleRows+1)*Columns)) continue;
                    var c=diyCards[n];
                    var item=c.item;
                    float retry;
                    if (!item.Image&&loading==null&&(!retryAt.TryGetValue(item,out retry)||retry<=now))
                    {
                        if (library.Request(loader,item)) { loading=item; deadline=now+3; }
                        else if (!item.Image) retryAt[item]=now+10;
                    }
                    c.photo.Photo(item.Image);
                    c.photo.Fill(item.Image?Color.white:Deep,item.Image?Color.white:Ink);
                }
                if (openedSet==null)
                {
                    large.Photo(selected.Image);
                    large.Fill(selected.Image?Color.white:Deep,selected.Image?Color.white:Ink);
                    if (!selected.Image)
                    {
                        Label(previewTitle,retryAt.ContainsKey(selected)?Local("无预览图","No preview"):Local("加载中…","Loading…"));
                    }
                    else Label(previewTitle,selected.Name);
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
                if (!paused&&openedSet==null&&SelectedSet.Items.Count>1&&now>=nextSlide)
                {
                    var item=diyCards[diyIndex].item;
                    if (item.Image||retryAt.ContainsKey(item)) Advance(1);
                }
            }
        }
    }
}
