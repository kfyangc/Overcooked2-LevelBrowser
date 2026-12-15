using System;
using UnityEngine;
using UnityEngine.EventSystems;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    // The native input module remembers the last Selectable under the mouse,
    // even with Navigation.None. Details must never become a submit target.
    internal sealed class PointerAction : MonoBehaviour, IPointerClickHandler
    {
        internal Action Click;
        public void OnPointerClick(PointerEventData data)
        {
            if (data.button==PointerEventData.InputButton.Left) Click?.Invoke();
        }
    }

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
            GameObject exitPrompt;
            T17Button exitConfirm;
            int? editingStorage;
            string startAfterApproval;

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
                if (Typing)
                {
                    search.DeactivateInputField();
                    return;
                }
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
                else if (editingStorage!=null||Selected==modeButton.gameObject)
                {
                    CancelSlot();
                    FocusCard();
                }
                else if (Diy&&openedSet!=null) OpenLibrary();
                else browser.exiting=true;
            }

            void CreateExitPrompt(Transform board)
            {
                var shade=Box(board,"ExitPrompt",0,0,1920,1080,0,new Color(.02f,.11f,.18f,.64f));
                shade.raycastTarget=true;
                exitPrompt=shade.gameObject;
                var dialog=Box(shade.transform,"Dialog",670,416,580,248,28,Color.white,Ice).transform;
                TextAt(dialog,20,14,540,70,34,Local("退出选关？","Exit browser?"));
                var title=ActionButton(dialog,"Exit",104,90,372,Confirm);
                exitConfirm=ButtonOf(title).GetComponent<T17Button>();
                Label(title,Local("返回餐车","Main menu"));
                TextAt(dialog,20,170,540,54,22,Local("空格 / A 确认     Esc / B 取消","Space / A Confirm     Esc / B Cancel"));
                exitPrompt.SetActive(false);
            }

            void Confirm()
            {
                if (browser.exiting) browser.ExitBrowser();
                else if (Diy && openedSet==null) OpenSelectedCollection();
                else
                {
                    var level=browser.Target;
                    if (level==null) return;
                    if (editingStorage==level.StorageId) SubmitSlot();
                    else if (browser.Approved(level)) browser.BeginPreparation();
                    else
                    {
                        PreviewSlot(browser.LocalSlot(level.StorageId));
                        startAfterApproval=level.Key;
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
                editingStorage=null;
                startAfterApproval=null;
                if (browser.plan.CancelPreview()) SlotChanged();
            }

            void PreviewSlot(int slot)
            {
                var level=browser.Target;
                if (level==null) return;
                if (editingStorage!=level.StorageId) CancelSlot();
                editingStorage=level.StorageId;
                if (browser.LocalSlot(level.StorageId)==slot) return;
                browser.plan.Preview(level.StorageId,slot);
                SlotChanged();
            }

            void MoveSlot(int direction)
            {
                var level=browser.Target;
                if (level!=null) PreviewSlot(StepTab(browser.LocalSlot(level.StorageId),direction,3));
            }

            void SubmitSlot()
            {
                var level=browser.Target;
                if (level==null||(editingStorage!=null&&editingStorage!=level.StorageId)) return;
                bool start=startAfterApproval==level.Key&&!browser.watching;
                if (!browser.Approve()) return;
                CancelSlot();
                if (browser.watching) return;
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
                face.gameObject.AddComponent<PointerAction>().Click=()=>PersonalAction(click);
            }

            void CreateSaveStrip(Transform parent)
            {
                for(int col=1;col<=4;col++)
                for(int row=1;row<=3;row++)
                {
                    int player=col-1,slot=row-1;
                    PersonalButton(tiles[col,row],()=>{if (LocalColumn(player)) PreviewSlot(slot);});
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

            void RefreshSlots()
            {
                var b=browser;
                var level=b.Target;
                if (editingStorage!=null&&editingStorage!=level?.StorageId) CancelSlot();
                // Carry a preview across the same pack, never an intent to launch a different kitchen.
                if (startAfterApproval!=level?.Key) startAfterApproval=null;
                saveStrip.SetActive(level!=null);
                if (exitPrompt.activeSelf!=b.exiting) exitPrompt.SetActive(b.exiting);
                if (b.exiting)
                {
                    if (Selected!=exitConfirm.gameObject) Owner.CachedEventSystem.SetSelectedGameObject(exitConfirm.gameObject);
                    return;
                }
                if (level==null) { Label(status,""); return; }
                int dlc=level.StorageId,slot=b.LocalSlot(dlc);
                if (b.watching&&CurrentCard&&Selected!=CurrentCard.gameObject) FocusCard();
                bool approved=b.Approved(level);
                bool empty=b.Empty(level,slot);
                bool invalid=!level.IsDiy&&!empty&&b.GetSlots(level.Pack).Saves[slot]==null;
                bool choosing=editingStorage!=null&&(!b.watching||!approved);
                Label(mine,Words.Get(4)+" "+(slot+1));
                Label(approveTitle,invalid?Local("不可读取","Unreadable"):approved?Local("已确认","Ready"):
                    startAfterApproval!=null?Local("确认并继续","Continue"):
                    empty?Local("确认新建","Create save"):Local("确认存档","Confirm save"));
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
                        var fill=picked==s?(local&&choosing?Rgb(0x86d5f5):Rgb(0xa4ead5)):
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
                else if (editingStorage!=null)
                    Label(enterTitle,invalid?Local("不可读取","Unreadable"):
                        startAfterApproval==null||unavailable!=null?Local("确认存档","Confirm save"):
                        empty?Local("新建并开始","Create & play"):Local("确认并开始","Confirm & play"));
                else Label(enterTitle,!approved?Local("选择存档","Choose save"):unavailable??Words.Get(7));
                PaintEnter(b.preparing||b.watching||(editingStorage!=null?invalid:approved&&unavailable!=null));
            }
        }
    }
}
