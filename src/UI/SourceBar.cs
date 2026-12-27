using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        internal static int StepTab(int current,int direction,int count) =>
            (current+direction+count)%count;

        internal enum TabState { Idle, Selected, Focused }
        internal static TabState ResolveTab(bool selected,bool focused) =>
            focused?TabState.Focused:selected?TabState.Selected:TabState.Idle;

        sealed partial class NativePanel
        {
            readonly List<T17Button> sources=new List<T17Button>();
            readonly List<Action> paintTabs=new List<Action>();
            T17Text favoriteTitle;
            T17Button diyButton => sources.Count==3?sources[2]:null;
            int Source => Diy?2:browser.group==0?0:1;
            T17Button FocusedSource => !browser.watching && Selected==sources[Source].gameObject ? sources[Source] : null;
            int lastOfficial=1;

            const int TabFontSize=24;
            static readonly Color TabHoverTop=Rgb(0xffb745),TabHoverBottom=Rgb(0xff8628);
            bool headerFocused;
            bool ActionFocused(T17Button button,bool hover)
            {
                var target=Selected;
                if (PromptOpen&&!button.transform.IsChildOf(activePrompt.transform)) return false;
                if (browser.watching&&!PromptOpen)
                    return (hover||target==button.gameObject)&&FollowActionAvailable(button);
                return target==button.gameObject||hover&&
                    (!target||button==bannerAction||button==hideLevelButton||button==undoHideButton);
            }

            T17Button Tab(Transform parent,string name,string label,float x,float y,float width,
                bool primary,Func<bool> active,Action click,bool inline=false,float height=0,float radius=0)
            {
                var button=MakeButton(parent,name,click);
                float h=height>0?height:primary?57:54;
                Place(button.transform,x,y,width,h);
                var face=Face(button,width,h,radius>0?radius:primary?28:13,Ice,Ice,Deep);
                var shadow=button.transform.Find("Depth").GetComponent<PanelGraphic>();
                var title=Require<T17Text>(button.transform,"Title");
                Configure(title,TabFontSize);
                title.horizontalOverflow=HorizontalWrapMode.Wrap;
                Place(title.transform,6,1,width-12,h-2);
                Label(title,label);
                bool hover=false;
                button.OnButtonPointerEnter+=_=>hover=true;
                button.OnButtonPointerExit+=_=>hover=false;
                paintTabs.Add(()=>{
                    if (!button.gameObject.activeInHierarchy) { hover=false; return; }
                    if (button==modeButton)
                    {
                        bool show=modeKind>=0;
                        bool focusMode=modeEnabled&&ActionFocused(button,hover);
                        headerFocused|=focusMode;
                        face.enabled=show;
                        shadow.enabled=show&&modeEnabled;
                        if (!show) { title.color=Ink; hover=false; return; }
                        if (focusMode)
                        {
                            face.Fill(TabHoverTop,TabHoverBottom);
                            shadow.Fill(Rust,Rust);
                            title.color=Color.white;
                            return;
                        }
                        Color top,bottom,modeDepth,ink;
                        ModePalette(modeKind,out top,out bottom,out modeDepth,out ink);
                        face.Fill(top,bottom);
                        shadow.Fill(modeDepth,modeDepth);
                        title.color=ink;
                        return;
                    }
                    bool focus=ActionFocused(button,hover);
                    var state=ResolveTab(active(),focus);
                    headerFocused|=focus;
                    bool orange=state==TabState.Focused;
                    bool blue=state==TabState.Selected;
                    if (button==searchButton&&!orange) face.Fill(Color.white,Color.white);
                    else if (inline&&!orange) face.Fill(Color.clear,Color.clear);
                    else face.Fill(orange?TabHoverTop:blue?Rgb(0x3284ad):Rgb(0xb9e4f4),
                        orange?TabHoverBottom:blue?Deep:Rgb(0xa5d8ed));
                    if (inline) shadow.enabled=false;
                    var depth=orange?Rust:blue?Rgb(0x17557d):Rgb(0x84bdd6);
                    shadow.Fill(depth,depth);
                    title.color=state==TabState.Idle?Ink:Color.white;
                });
                return button;
            }

            void CreateGroups(Transform board)
            {
                int count=HasDiy?3:2;
                var labels=new[]{Words.Get(Word.MyFavorites),Words.Get(Word.OfficialLevels),Words.Get(Word.DiyLevels)};
                float width=(1104-596-12*(count-1))/(float)count;
                for(int i=0;i<count;i++)
                {
                    int n=i;
                    var source=Tab(board,"Source_"+n,labels[n],596+(width+12)*n,77,width,true,
                        ()=>Source==n,()=>ConfirmSource(n));
                    source.OnButtonSelect+=_=>Guard(()=>SwitchSource(n));
                    sources.Add(source);
                }
                favoriteTitle=Require<T17Text>(sources[0].transform,"Title");
                packs.Add(sources[0]);
                float pitch=(Right-Left+10)/(browser.packs.Count-1);
                for(int i=1;i<browser.packs.Count;i++)
                {
                    int n=i;
                    var pack=Tab(board,"Pack_"+browser.packs[i].Id,browser.packs[i].Name,
                        Left+pitch*(i-1),155,pitch-10,false,()=>!Diy&&browser.group==n,()=>Official(n));
                    pack.OnButtonSelect+=_=>Guard(()=>FocusPack(n));
                    packs.Add(pack);
                }
            }

            void FocusPack(int group)
            {
                if (PromptOpen||Diy||browser.group==group) return;
                keepPackFocus=true;
                browser.SelectGroup(group);
            }

            void SwitchSource(int next)
            {
                if (Source==next) return;
                keepPackFocus=keepFilterFocus=false;
                if (Source==1) lastOfficial=browser.group;
                if (next==0&&browser.unread&&HasTeam) browser.favoriteFilter=TeamFilter;
                if (next==2) OpenLibrary();
                else Official(next==0?0:lastOfficial);
            }

            void ConfirmSource(int next)
            {
                if (Source!=next) SwitchSource(next);
                else if (Diy ? !dirtyGrid : bound==browser.rows) FocusCard();
            }

            bool FollowActionAvailable(T17Button button)
            {
                if (!button||!button.isActiveAndEnabled||!button.IsInteractable()||
                    !CanActLocally||browser.guestRequest!=null) return false;
                if (button==enterButton) return !enterBlocked&&browser.CanStartFreeBrowse;
                if (button==modeButton) return modeEnabled&&browser.CanStartFreeBrowse;
                if (button==chefButton) return chefMenu&&Owner.CurrentGamepadUser!=null;
                return button==settingsButton||button==bannerAction;
            }

            readonly List<T17Button> followHeader=new List<T17Button>(4);

            void AddFollowAction(T17Button button)
            {
                if (FollowActionAvailable(button)) followHeader.Add(button);
                else if (button) button.navigation=new Navigation { mode=Navigation.Mode.None };
            }

            // Follow mode skips the host's read-only tabs and grid.
            T17Button LinkFollowActions()
            {
                followHeader.Clear();
                AddFollowAction(bannerAction);
                AddFollowAction(settingsButton);
                AddFollowAction(chefButton);
                AddFollowAction(modeButton);
                var card=CurrentCard;
                var browse=FollowActionAvailable(enterButton)?enterButton:null;
                var first=followHeader.Count>0?followHeader[0]:null;
                var last=followHeader.Count>0?followHeader[followHeader.Count-1]:null;
                for (int i=0;i<followHeader.Count;i++)
                    followHeader[i].navigation=new Navigation {
                        mode=Navigation.Mode.Explicit,
                        selectOnLeft=i>0?followHeader[i-1]:null,
                        selectOnRight=i+1<followHeader.Count?followHeader[i+1]:null,
                        selectOnDown=followHeader[i]==modeButton&&browse?browse:card??browse
                    };
                if (card) card.navigation=new Navigation {
                    mode=Navigation.Mode.Explicit,selectOnRight=browse,
                    selectOnUp=followHeader.Contains(settingsButton)?settingsButton:first
                };
                enterButton.navigation=new Navigation {
                    mode=browse?Navigation.Mode.Explicit:Navigation.Mode.None,
                    selectOnLeft=card,selectOnUp=last
                };
                return card??browse??first;
            }

            void LinkEnter()
            {
                if (!enterButton) return;
                bool split=chooseSaveButton.gameObject.activeSelf;
                var header=Diy?searchButton:FavoriteNavigationTarget();
                var hide=HideAction;
                var undo=UndoAction;
                var up=hide??header;
                var action=enterFocusable?enterButton:split?chooseSaveButton:null;
                if (hide)
                    hide.navigation=new Navigation {
                        mode=Navigation.Mode.Explicit,selectOnLeft=CurrentCard,selectOnUp=header,
                        selectOnDown=action??undo,selectOnRight=undo
                    };
                if (undo)
                    undo.navigation=new Navigation {
                        mode=Navigation.Mode.Explicit,selectOnLeft=CurrentCard??header,
                        selectOnUp=action??hide??header
                    };
                if (split)
                    chooseSaveButton.navigation=new Navigation {
                        mode=Navigation.Mode.Explicit,selectOnLeft=CurrentCard,
                        selectOnRight=enterFocusable?enterButton:null,selectOnUp=up,selectOnDown=undo
                    };
                if (!enterFocusable)
                {
                    enterButton.navigation=new Navigation { mode=Navigation.Mode.None };
                    return;
                }
                enterButton.navigation=new Navigation {
                    mode=Navigation.Mode.Explicit,
                    selectOnLeft=split?chooseSaveButton:CurrentCard,
                    selectOnUp=up,selectOnDown=undo
                };
            }

            void LinkSources()
            {
                if (browser.watching) return;
                var down=Diy?DiyNavigationTarget():FavoriteNavigationTarget();
                settingsButton.navigation=new Navigation {
                    mode=Navigation.Mode.Explicit,selectOnRight=sources[0],
                    selectOnLeft=bannerAction,
                    selectOnDown=down
                };
                if (!Diy||browser.GuestView)
                    bannerAction.navigation=new Navigation {
                        mode=Navigation.Mode.Explicit,selectOnRight=settingsButton,selectOnDown=down
                    };
                for(int i=0;i<sources.Count;i++)
                    sources[i].navigation=new Navigation {
                        mode=Navigation.Mode.Explicit,
                        selectOnLeft=i>0?sources[i-1]:settingsButton,
                        selectOnRight=i+1<sources.Count?sources[i+1]:null,
                        selectOnDown=down
                    };
                LinkEnter();
                if (Diy) return;
                if (browser.group==0) { LinkFavoriteFilters(); return; }
                for(int i=1;i<packs.Count;i++)
                    packs[i].navigation=new Navigation {
                        mode=Navigation.Mode.Explicit,selectOnUp=sources[1],
                        selectOnLeft=i>1?packs[i-1]:null,
                        selectOnRight=i+1<packs.Count?packs[i+1]:null,
                        selectOnDown=levels.Count==0?UndoAction:levels[browser.index]
                    };
            }

            T17Button DiyNavigationTarget()
            {
                var down=levels.Count==0?UndoAction:levels[diyIndex];
                var clear=ButtonOf(clearSearch).GetComponent<T17Button>();
                bool random=!browser.GuestView;
                if (random)
                {
                    bannerAction.navigation=new Navigation {
                        mode=Navigation.Mode.Explicit,selectOnRight=settingsButton,
                        selectOnUp=diyButton,selectOnDown=rangeButton
                    };
                    rangeButton.navigation=new Navigation {
                        mode=Navigation.Mode.Explicit,selectOnLeft=bannerAction,selectOnRight=hiddenButton,
                        selectOnUp=diyButton,selectOnDown=down
                    };
                }
                hiddenButton.navigation=new Navigation {
                    mode=Navigation.Mode.Explicit,selectOnLeft=random?rangeButton:diyButton,selectOnRight=searchButton,
                    selectOnUp=diyButton,selectOnDown=down
                };
                searchButton.navigation=new Navigation {
                    mode=Navigation.Mode.Explicit,selectOnLeft=hiddenButton,
                    selectOnRight=clear,selectOnUp=diyButton,selectOnDown=down
                };
                clear.navigation=new Navigation {
                    mode=Navigation.Mode.Explicit,selectOnLeft=searchButton,
                    selectOnUp=diyButton,selectOnDown=down
                };
                return random?bannerAction:searchButton;
            }

            bool Typing => Diy&&(search.isFocused||Selected==search.gameObject||searchEnded==Time.frameCount);

            internal void HandleShortcuts()
            {
                if (browser.SlotSubmitted||Typing||(!CanPinCollection&&browser.Target==null)) return;
                if (browser.Target!=null&&(keyboard?Input.GetKeyDown(KeyCode.E):padSave))
                {
                    OpenSlots(false);
                    return;
                }
                var selected=Selected;
                bool favorite=keyboard?Input.GetKeyDown(KeyCode.F):padFavorite;
                if (browser.watching)
                {
                    if (browser.Target?.CanFavorite==true&&favorite)
                    {
                        browser.TogglePin(browser.Target.Key);
                        browser.revision++;
                        if (Diy) PaintHeart(diyCards[diyIndex].tile.heart,browser.pins.Contains(browser.Target.Key));
                        UpdateFavoriteCount();
                    }
                    return;
                }
                if (selected?selected!=CurrentCard?.gameObject:headerFocused) return;
                if (favorite)
                {
                    if (CanPinCollection) ToggleCollection(diyCards[diyIndex]);
                    else if (Diy) ToggleKitchen(diyCards[diyIndex]);
                    else if (browser.Target?.CanFavorite==true) browser.Pin(browser.Target);
                }
            }
        }
    }
}
