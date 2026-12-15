using System;
using UnityEngine;
using UnityEngine.UI;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        void BackOrExit()
        {
            if (watching||mapLaunching) return;
            if (Frozen) { CancelPreparation(); return; }
            exiting=true;
        }

        void ExitBrowser()
        {
            CancelPreparation();
            returning=chooseAfterReturn=mapReady=mapPending=false;
            returnKey=null;
            Close();
            if (mapRoot) GameUtils.QuitLevel();
        }

        sealed partial class NativePanel
        {
            GameObject saveStrip;
            T17Text mine, approveTitle, status;
            Level focusedKitchen;
            internal Level TargetKitchen
            {
                get
                {
                    if (!Diy||dirtyGrid||openedSet==null||diyIndex>=diyCards.Count) return null;
                    var card=diyCards[diyIndex];
                    if (focusedKitchen?.Kitchen!=card.item)
                        focusedKitchen=new Level {Key=card.item.Key,Name=card.item.Name,DiySet=card.set,Kitchen=card.item};
                    return focusedKitchen;
                }
            }

            internal void SlotChanged()
            {
                if (Diy&&openedSet!=null) HighlightDiy();
            }

            void PersonalButton(PanelGraphic face,Action click)
            {
                face.raycastTarget=true;
                var button=face.gameObject.AddComponent<Button>();
                button.navigation=new Navigation {mode=Navigation.Mode.None};
                button.targetGraphic=face;
                button.onClick.AddListener(()=>{
                    if (!open||!browser.visible||browser.mapLaunching||browser.Frozen||browser.SlotSubmitted) return;
                    try { click(); }
                    catch(Exception e) { browser.PanelFailed("Slot",e); }
                });
            }

            void CreateSaveStrip(Transform parent)
            {
                for(int col=1;col<=4;col++)
                for(int row=1;row<=3;row++)
                {
                    int player=col-1,slot=row-1;
                    PersonalButton(tiles[col,row],()=>{if (LocalColumn(player)) browser.Pick(slot);});
                }
                var bar=Box(parent,"MySlot",16,476,390,56,12,Ice);
                saveStrip=bar.gameObject;
                var t=bar.transform;
                for(int i=0;i<2;i++)
                {
                    int direction=i==0?-1:1;
                    var move=Box(t,"Cycle",i==0?0:158,0,48,56,12,Deep);
                    TextAt(move.transform,0,0,48,56,30,i==0?"<":">").color=Color.white;
                    PersonalButton(move,()=>browser.StepSlot(direction));
                }
                mine=TextAt(t,49,0,108,56,22);
                var accept=Box(t,"Approve",213,0,177,56,12,Rgb(0x108778));
                approveTitle=TextAt(accept.transform,2,0,173,56,22);
                approveTitle.color=Color.white;
                PersonalButton(accept,browser.Approve);
                status=TextAt(parent,14,534,394,50,20);
            }

            internal bool PersonalInput()
            {
                if (search&&search.isFocused) return true;
                if (browser.SlotSubmitted) return true;
                if (browser.Frozen)
                {
                    if (browser.exiting&&(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.Space)||Input.GetKeyDown(KeyCode.JoystickButton0)))
                        browser.ExitBrowser();
                    return true;
                }
                if (Input.GetKeyDown(KeyCode.R)||Input.GetKeyDown(KeyCode.JoystickButton9))
                { browser.Approve(); return true; }
                if (Input.GetKeyDown(KeyCode.S)||Input.GetKeyDown(KeyCode.JoystickButton8))
                { browser.NextSlot(); return true; }
                return browser.watching;
            }

            void RefreshSlots()
            {
                var b=browser;
                var level=b.Target;
                saveStrip.SetActive(level!=null&&!b.exiting);
                if (b.exiting)
                {
                    if (status.transform.GetSiblingIndex()!=status.transform.parent.childCount-1)
                        status.transform.SetAsLastSibling();
                    Label(status,Local("退出选关？  B 取消","Exit browser?  B Cancel"));
                    Label(enterTitle,Local("返回餐车","Main menu"));
                    PaintEnter(false);
                    return;
                }
                if (level==null) { Label(status,""); return; }
                int dlc=Storage(level),slot=b.LocalSlot(dlc);
                bool approved=b.Approved(level);
                bool empty=b.Empty(level,slot);
                bool invalid=!level.IsDiy&&!empty&&b.GetSlots(level.Pack).Saves[slot]==null;
                Label(mine,Words.Get(4)+" "+(slot+1));
                Label(approveTitle,invalid?Local("不可读取","Unreadable"):approved?Local("已确认","Ready"):
                    empty?Local("R 确认新建","R Create"):Local("R 确认存档","R Confirm"));
                string summary="";
                for(int p=0;p<4;p++)
                {
                    bool local=LocalColumn(p);
                    int picked=local?slot:b.peerSlots[p];
                    if (p<Players)
                        summary+=(p+1)+"P "+(picked<0?(b.waitingFor==p+1?Local("未同步","Sync?"):Local("原版","Native")):
                            (local?approved:b.peersReady[p])?Local("就绪","OK"):Local("待定","…"))+"  ";
                    for(int s=0;s<3;s++)
                    {
                        var tile=tiles[p+1,s+1];
                        var fill=picked==s?Rgb(0xa4ead5):local?Rgb(0xc0e6fa):Rgb(0xdceff9);
                        tile.Fill(fill,fill);
                        if (level.IsDiy&&local&&b.Empty(level,s)) Label(cells[p+1,s+1],Local("空档","Empty"));
                    }
                }
                Label(status,summary.TrimEnd());
                if (b.preparing) Label(enterTitle,b.waitingFor==0?Local("正在准备","Preparing"):
                    Local("等待 ","Waiting for ")+b.waitingFor+"P · "+Local("B 取消","B Cancel"));
                else if (b.watching) Label(enterTitle,b.SlotSubmitted?Local("已准备，等待房主","Ready · Waiting"):
                    !approved?Local("请确认自己的存档","Confirm your slot"):Local("跟随房主","Following host"));
                else if (!approved) Label(enterTitle,Local("请先确认存档","Confirm slot first"));
                else if (!level.IsDiy) Label(enterTitle,b.Card(level).Locked?Words.Get(2):Words.Get(7));
                if (b.preparing||b.watching||!approved) PaintEnter(true);
                else if (!level.IsDiy) PaintEnter(b.Card(level).Locked);
            }
        }
    }
}
