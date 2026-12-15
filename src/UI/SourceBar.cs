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

        sealed partial class NativePanel
        {
            readonly List<T17Button> sources=new List<T17Button>();
            readonly List<Action> paintTabs=new List<Action>();
            T17Text favoriteTitle;
            T17Button diyButton => sources.Count==3?sources[2]:null;
            int Source => Diy?2:browser.group==0?0:1;
            int lastOfficial=1;

            // A category and a filter have separate palettes. Focus must never
            // turn an inactive category into a second selected category.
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
                bool focus=false,hover=false;
                button.OnButtonSelect+=_=>focus=true;
                button.OnButtonDeselect+=_=>focus=false;
                button.OnButtonPointerEnter+=_=>hover=true;
                button.OnButtonPointerExit+=_=>hover=false;
                paintTabs.Add(()=>{
                    if (!button.gameObject.activeInHierarchy) { focus=hover=false; return; }
                    bool selected=active(),hot=focus||hover;
                    bool orange=primary&&selected;
                    bool blue=primary||selected;
                    var top=orange?Rgb(hot?0xffca60:0xffb745):blue?Rgb(hot?0x47b3cf:0x358cb3):Rgb(hot?0xd9f6ff:0xb9e4f4);
                    var bottom=orange?Rgb(0xff8628):blue?Deep:Rgb(0xa5d8ed);
                    var depth=orange?Rust:blue?Rgb(0x17557d):Rgb(0x84bdd6);
                    face.Fill(top,bottom);
                    shadow.Fill(depth,depth);
                    title.color=blue?Color.white:Ink;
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
                if (button==diyButton) return down;
                button.navigation=new Navigation {mode=Navigation.Mode.Explicit,selectOnUp=diyButton,selectOnDown=down};
                return button;
            }

            int shortcutState=-1;
            void RefreshShortcuts()
            {
                bool filter=Diy&&openedSet==null&&RemotePlayers()>0;
                int state=browser.watching?16:Source+(filter?4:0)+(browser.Target!=null?8:0);
                if (shortcutState==state) return;
                shortcutState=state;
                if (browser.watching) { Label(shortcut,Local("跟随房主","Following host")); return; }
                string hint="Q / E  "+Local("分类","Category");
                if (Source==1) hint+="      LB / RB  DLC";
                else if (!Diy || filter) hint+="      LB / RB  "+Local("筛选","Filter");
                if (browser.Target!=null) hint+="      F / X  "+Words.Get(1);
                Label(shortcut,hint);
            }

            internal void HandleShortcuts()
            {
                int step=Input.GetKeyDown(KeyCode.Q)?-1:Input.GetKeyDown(KeyCode.E)?1:0;
                if (step!=0) { SwitchSource(StepTab(Source,step,sources.Count)); return; }
                step=Input.GetKeyDown(KeyCode.JoystickButton4)?-1:Input.GetKeyDown(KeyCode.JoystickButton5)?1:0;
                if (step!=0)
                {
                    if (Diy) ChangeFilter(step);
                    else if (browser.group==0) FilterFavorites(StepTab(browser.favoriteFilter,step,favoriteFilters.Length));
                    else Official(1+StepTab(browser.group-1,step,packs.Count-1));
                    return;
                }
                if (browser.Target==null) return;
                if (Input.GetKeyDown(KeyCode.F)||Input.GetKeyDown(KeyCode.JoystickButton2))
                {
                    if (Diy) ToggleKitchen(diyCards[diyIndex]);
                    else browser.Pin(browser.Target);
                }
                else if (Input.GetKeyDown(KeyCode.M)||Input.GetKeyDown(KeyCode.JoystickButton3)) browser.CycleMode();
            }
        }
    }
}
