using System;
using UnityEngine;
using UnityEngine.UI;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        void ExitBrowser()
        {
            CancelPreparation();
            returning=mapReady=mapPending=false;
            continuation=null;
            returnKey=null;
            Close();
            if (mapRoot) GameUtils.QuitLevel();
        }

        sealed partial class NativePanel
        {
            string diyBlock;
            GameObject saveStrip;
            T17Text mine, approveTitle, status;
            readonly T17Button[] slotRows=new T17Button[3];
            string editingKey;
            bool startAfterApproval;

            // T17 queues selection until LateUpdate. Prefer its pending
            // object so a remote grid refresh cannot steal a guest's focus.
            GameObject Selected => Owner.CachedEventSystem.GetPendingSelectedGameObject() ??
                Owner.CachedEventSystem.currentSelectedGameObject;
            T17Button CurrentCard
            {
                get
                {
                    int index=Diy?diyIndex:browser.index;
                    return index>=0&&index<levels.Count?levels[index]:null;
                }
            }

            void FocusCard()
            {
                var button=CurrentCard??(Diy?DiyGridUp():FavoriteNavigationTarget());
                Owner.CachedEventSystem.SetSelectedGameObject(button.gameObject);
            }

            internal void Back()
            {
                if (browser.watching)
                {
                    if (!browser.SlotSubmitted) CancelSlot();
                    return;
                }
                if (browser.Frozen)
                {
                    browser.CancelPreparation();
                    shownRevision=-1;
                    nextCheck=0;
                    FocusCard();
                }
                else if (editingKey!=null||Selected==modeButton.gameObject)
                {
                    CancelSlot();
                    FocusCard();
                }
                else if (Diy&&openedSet!=null) OpenLibrary();
                else browser.exiting=true;
            }

            bool AtRightEdge
            {
                get
                {
                    int index=Diy?diyIndex:browser.index;
                    return levels.Count>0&&(index%Columns==Columns-1||index==levels.Count-1);
                }
            }

            void LinkDetails(int slot)
            {
                var card=CurrentCard;
                var row=slotRows[slot];
                bool guest=browser.watching;
                bool enabled=!guest&&modeButton.targetGraphic.raycastTarget;
                var last=sources[sources.Count-1];
                var tab=last.navigation;
                tab.selectOnRight=enabled?modeButton:null;
                last.navigation=tab;
                modeButton.navigation=new Navigation {
                    mode=Navigation.Mode.Explicit,selectOnLeft=last,selectOnDown=row
                };
                if (card&&!guest&&AtRightEdge)
                {
                    var nav=card.navigation;
                    nav.selectOnRight=row;
                    card.navigation=nav;
                }
                for(int i=0;i<slotRows.Length;i++)
                    slotRows[i].navigation=new Navigation {
                        mode=Navigation.Mode.Explicit,selectOnLeft=guest?null:card,
                        selectOnUp=i>0?slotRows[i-1]:enabled&&!startAfterApproval?modeButton:null,
                        selectOnDown=i+1<slotRows.Length?slotRows[i+1]:null
                    };
                if (guest&&!browser.SlotSubmitted&&(Selected!=row.gameObject||editingKey==null))
                    FocusSlot(slot);
            }

            void Confirm()
            {
                if (browser.exiting) browser.ExitBrowser();
                else if (Diy && openedSet==null) OpenSelectedCollection();
                else
                {
                    var level=browser.Target;
                    if (level==null) return;
                    if (editingKey==level.Key) SubmitSlot();
                    else if (browser.Approved(level)) browser.BeginPreparation();
                    else
                    {
                        FocusSlot(browser.LocalSlot(level.StorageId));
                        startAfterApproval=true;
                    }
                }
            }

            void SlotChanged()
            {
                browser.revision++;
                browser.pollAfter=0;
                if (Diy&&openedSet!=null) HighlightDiy();
            }

            void CancelSlot()
            {
                editingKey=null;
                startAfterApproval=false;
                if (browser.plan.CancelPreview()) SlotChanged();
            }

            void PreviewSlot(int slot)
            {
                var level=browser.Target;
                if (level==null) return;
                if (editingKey!=level.Key) CancelSlot();
                editingKey=level.Key;
                if (browser.LocalSlot(level.StorageId)==slot) return;
                browser.plan.Preview(level.StorageId,slot);
                SlotChanged();
            }

            void FocusSlot(int slot)
            {
                PreviewSlot(slot);
                Owner.CachedEventSystem.SetSelectedGameObject(slotRows[slot].gameObject);
            }

            void MoveSlot(int direction)
            {
                var level=browser.Target;
                if (level!=null) FocusSlot((browser.LocalSlot(level.StorageId)+direction+3)%3);
            }

            void SubmitSlot()
            {
                var level=browser.Target;
                if (level==null||(editingKey!=null&&editingKey!=level.Key)) return;
                bool start=startAfterApproval&&editingKey==level.Key&&!browser.watching;
                if (!browser.Approve()) return;
                CancelSlot();
                if (browser.watching) return;
                FocusCard();
                if (start) browser.BeginPreparation();
            }

            void PersonalAction(Action action)
            {
                if (!open||!browser.visible||browser.mapLaunching||browser.Frozen||browser.SlotSubmitted) return;
                try { action(); }
                catch(Exception e) { browser.PanelFailed("Slot",e); }
            }

            void PersonalButton(PanelGraphic face,Action click)
            {
                face.raycastTarget=true;
                var button=face.gameObject.AddComponent<Button>();
                button.navigation=new Navigation {mode=Navigation.Mode.None};
                button.targetGraphic=face;
                button.onClick.AddListener(()=>PersonalAction(click));
            }

            void CreateSaveStrip(Transform parent)
            {
                // Native focus lives on the row heading. Mouse clicks on a
                // player's own cells only preview, never submit a new save.
                for(int i=0;i<slotRows.Length;i++)
                {
                    int slot=i;
                    var tile=tiles[0,i+1];
                    var button=slotRows[i]=tile.gameObject.AddComponent<T17Button>();
                    button.SetEventSystem(Owner.CachedEventSystem);
                    button.transition=Selectable.Transition.None;
                    button.targetGraphic=tile;
                    button.OnButtonSelect+=_=>PersonalAction(()=>PreviewSlot(slot));
                    button.onClick.AddListener(()=>PersonalAction(()=>{
                        var level=browser.Target;
                        if (level!=null&&editingKey==level.Key&&slot==browser.LocalSlot(level.StorageId)) SubmitSlot();
                    }));
                }
                for(int col=1;col<=4;col++)
                for(int row=1;row<=3;row++)
                {
                    int player=col-1,slot=row-1;
                    PersonalButton(tiles[col,row],()=>{if (LocalColumn(player)) FocusSlot(slot);});
                }
                var bar=Box(parent,"MySlot",16,476,390,56,12,Ice);
                saveStrip=bar.gameObject;
                var t=bar.transform;
                for(int i=0;i<2;i++)
                {
                    int direction=i==0?-1:1;
                    var move=Box(t,"Cycle",i==0?0:158,0,48,56,12,Deep);
                    TextAt(move.transform,0,0,48,56,30,i==0?"<":">").color=Color.white;
                    PersonalButton(move,()=>MoveSlot(direction));
                }
                mine=TextAt(t,49,0,108,56,22);
                var accept=Box(t,"Approve",213,0,177,56,12,Rgb(0x108778));
                approveTitle=TextAt(accept.transform,2,0,173,56,22);
                approveTitle.color=Color.white;
                PersonalButton(accept,SubmitSlot);
                status=TextAt(parent,14,534,394,50,20);
            }

            internal bool PersonalInput()
            {
                return browser.watching||browser.Frozen||editingKey!=null||
                    (search&&search.isFocused)||Selected==modeButton.gameObject;
            }

            void RefreshSlots()
            {
                var b=browser;
                var level=b.Target;
                if (editingKey!=null&&editingKey!=level?.Key) CancelSlot();
                saveStrip.SetActive(level!=null&&!b.exiting);
                if (b.exiting)
                {
                    var exit=ButtonOf(enterTitle);
                    if (Selected!=exit) Owner.CachedEventSystem.SetSelectedGameObject(exit);
                    if (status.transform.GetSiblingIndex()!=status.transform.parent.childCount-1)
                        status.transform.SetAsLastSibling();
                    Label(status,Local("退出选关？  Esc / B 取消","Exit browser?  Esc / B Cancel"));
                    Label(enterTitle,Local("返回餐车","Main menu"));
                    PaintEnter(false);
                    return;
                }
                if (level==null) { Label(status,""); return; }
                int dlc=level.StorageId,slot=b.LocalSlot(dlc);
                LinkDetails(slot);
                bool approved=b.Approved(level);
                bool empty=b.Empty(level,slot);
                bool invalid=!level.IsDiy&&!empty&&b.GetSlots(level.Pack).Saves[slot]==null;
                bool choosing=editingKey!=null&&(!b.watching||!approved);
                Label(mine,Words.Get(4)+" "+(slot+1));
                Label(approveTitle,invalid?Local("不可读取","Unreadable"):approved?Local("已确认","Ready"):
                    startAfterApproval?Local("确认并继续","Continue"):
                    empty?Local("确认新建","Create save"):Local("确认存档","Confirm save"));
                for(int s=0;s<3;s++)
                {
                    bool active=choosing&&slot==s;
                    tiles[0,s+1].Fill(active?Amber:Deep,active?Rust:Deep);
                }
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
                        var fill=picked==s?(local&&choosing?Rgb(0xffdf91):Rgb(0xa4ead5)):
                            local?Rgb(0xc0e6fa):Rgb(0xdceff9);
                        tile.Fill(fill,fill);
                    }
                }
                Label(status,summary.TrimEnd());
                string unavailable=level.IsDiy?diyBlock:b.Card(level).Locked?Words.Get(2):null;
                if (b.preparing) Label(enterTitle,b.waitingFor==0?Local("正在准备","Preparing"):
                    Local("等待 ","Waiting for ")+b.waitingFor+"P · "+Local("B 取消","B Cancel"));
                else if (b.watching) Label(enterTitle,b.SlotSubmitted?Local("已准备，等待房主","Ready · Waiting"):
                    !approved?Local("请确认自己的存档","Confirm your slot"):Local("跟随房主","Following host"));
                else if (editingKey!=null)
                    Label(enterTitle,invalid?Local("不可读取","Unreadable"):
                        !startAfterApproval||unavailable!=null?Local("确认存档","Confirm save"):
                        empty?Local("新建并开始","Create & play"):Local("确认并开始","Confirm & play"));
                else Label(enterTitle,!approved?Local("选择存档","Choose save"):unavailable??Words.Get(7));
                PaintEnter(b.preparing||b.watching||(editingKey!=null?invalid:approved&&unavailable!=null));
            }
        }
    }
}
