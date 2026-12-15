using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static LevelBrowser.DiyLibrary;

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
            int lastOfficial=1;

            bool headerFocused;
            T17Button Tab(Transform parent,string name,string label,float x,float y,float width,
                bool primary,Func<bool> active,Action click)
            {
                var button=MakeButton(parent,name,click);
                float h=primary?57:54;
                Place(button.transform,x,y,width,h);
                var face=Face(button,width,h,primary?28:13,Ice,Ice,Deep);
                var shadow=button.transform.Find("Depth").GetComponent<PanelGraphic>();
                var title=Require<T17Text>(button.transform,"Title");
                Configure(title,24);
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
                        face.enabled=shadow.enabled=modeEnabled;
                        if (!modeEnabled) { title.color=Ink; hover=false; return; }
                    }
                    var target=Selected;
                    bool focus=target==button.gameObject||(!target&&hover);
                    var state=ResolveTab(active(),focus);
                    headerFocused|=focus;
                    bool orange=state==TabState.Focused;
                    bool blue=state==TabState.Selected;
                    face.Fill(orange?Rgb(0xffb745):blue?Rgb(0x3284ad):Rgb(0xb9e4f4),
                        orange?Rgb(0xff8628):blue?Deep:Rgb(0xa5d8ed));
                    var depth=orange?Rust:blue?Rgb(0x17557d):Rgb(0x84bdd6);
                    shadow.Fill(depth,depth);
                    title.color=state==TabState.Idle?Ink:Color.white;
                });
                return button;
            }

            void CreateGroups(Transform board)
            {
                int count=HasDiy?3:2;
                var labels=new[]{Local("我的收藏","Favorites"),Words.Get(0),Local("DIY 关卡","DIY")};
                float width=(1104-596-12*(count-1))/(float)count;
                for(int i=0;i<count;i++)
                {
                    int n=i;
                    sources.Add(Tab(board,"Source_"+n,labels[n],596+(width+12)*n,77,width,true,
                        ()=>Source==n,()=>SwitchSource(n)));
                }
                favoriteTitle=Require<T17Text>(sources[0].transform,"Title");
                packs.Add(sources[0]);
                float pitch=(Right-Left+10)/(browser.packs.Count-1);
                for(int i=1;i<browser.packs.Count;i++)
                {
                    int n=i;
                    packs.Add(Tab(board,"Pack_"+browser.packs[i].Id,browser.packs[i].Name,
                        Left+pitch*(i-1),155,pitch-10,false,()=>!Diy&&browser.group==n,()=>Official(n)));
                }
            }

            void SwitchSource(int next)
            {
                if (Source==next) return;
                CancelSlot();
                if (Source==1) lastOfficial=browser.group;
                if (next==2) OpenLibrary();
                else Official(next==0?0:lastOfficial);
            }

            void LinkSources()
            {
                var down=Diy?DiyNavigationTarget():packs[browser.group];
                for(int i=0;i<sources.Count;i++)
                    sources[i].navigation=new Navigation {
                        mode=Navigation.Mode.Explicit,
                        selectOnLeft=i>0?sources[i-1]:null,
                        selectOnRight=i+1<sources.Count?sources[i+1]:null,
                        selectOnDown=down
                    };
                if (Diy) return;
                if (browser.group==0) { LinkFavoriteFilters(); return; }
                for(int i=1;i<packs.Count;i++)
                    packs[i].navigation=new Navigation {
                        mode=Navigation.Mode.Explicit,selectOnUp=sources[1],
                        selectOnLeft=i>1?packs[i-1]:null,
                        selectOnRight=i+1<packs.Count?packs[i+1]:null,
                        selectOnDown=levels.Count==0?null:levels[browser.index]
                    };
            }

            T17Button DiyGridUp()
            {
                var control=openedSet!=null?backTitle:filterTitle;
                var obj=ButtonOf(control);
                return obj.activeSelf?obj.GetComponent<T17Button>():diyButton;
            }

            T17Button DiyNavigationTarget()
            {
                var button=DiyGridUp();
                var down=levels.Count==0?null:levels[diyIndex];
                var clear=ButtonOf(clearSearch).GetComponent<T17Button>();
                searchButton.navigation=new Navigation {
                    mode=Navigation.Mode.Explicit,selectOnLeft=openedSet==null?diyButton:button,
                    selectOnRight=clear,selectOnUp=openedSet==null?null:diyButton,selectOnDown=down??button
                };
                clear.navigation=new Navigation {
                    mode=Navigation.Mode.Explicit,selectOnLeft=searchButton,
                    selectOnUp=openedSet==null?null:diyButton,selectOnDown=down??button
                };
                if (button==diyButton) return down;
                button.navigation=new Navigation {mode=Navigation.Mode.Explicit,selectOnUp=diyButton,
                    selectOnRight=searchButton,selectOnDown=down};
                return button;
            }

            void RefreshShortcuts()
            {
                string hint;
                if (browser.Frozen||Typing) hint="";
                else if (browser.SlotSubmitted) hint=Local("等待房主","Waiting for host");
                else if (Selected==modeButton.gameObject) hint=Local("空格 / A  切换模式","Space / A  Mode");
                else if (headerFocused) hint=Local("方向键移动     空格 / A  确认","Move     Space / A  Confirm");
                else if (browser.Target==null) hint="";
                else if (editingStorage!=null||browser.watching)
                    hint=Local("E / Y  切换存档     空格 / A  确认存档","E / Y  Change save     Space / A  Confirm save");
                else hint=Local("F / X  收藏     E / Y  切换存档","F / X  Favorite     E / Y  Change save");
                Label(shortcut,hint);
            }

            bool Typing => Diy&&(search.isFocused||Selected==search.gameObject||searchEnded==Time.frameCount);

            internal void HandleShortcuts()
            {
                if (browser.Target==null||browser.SlotSubmitted||Typing) return;
                var selected=Selected;
                if (!browser.watching&&(selected?selected!=CurrentCard?.gameObject:headerFocused)) return;
                if (Input.GetKeyDown(KeyCode.E)||Input.GetKeyDown(KeyCode.JoystickButton3))
                    MoveSlot(1);
                else if (!browser.watching&&(Input.GetKeyDown(KeyCode.F)||Input.GetKeyDown(KeyCode.JoystickButton2)))
                {
                    if (Diy) ToggleKitchen(diyCards[diyIndex]);
                    else browser.Pin(browser.Target);
                }
            }
        }
    }
}
