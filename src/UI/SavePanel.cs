using System;
using UnityEngine;
using UnityEngine.EventSystems;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    // The native input module remembers the last Selectable under the mouse,
    // even with Navigation.None. Details must never become a submit target.
    internal sealed class PointerAction : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
    {
        internal Action Click;
        // Claim the press before the parent T17Button. Only a matching release invokes Click.
        public void OnPointerDown(PointerEventData data) { }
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
            T17Text mine, status;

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
                if (PromptOpen) { DismissPrompt(); return; }
                if (Typing)
                {
                    search.DeactivateInputField();
                    return;
                }
                if (browser.watching) return;
                if (browser.preparing)
                {
                    browser.CancelPreparation();
                    shownRevision=-1;
                    nextCheck=0;
                    FocusCard();
                }
                else if (Selected==modeButton.gameObject) FocusCard();
                else if (Diy&&openedSet!=null) OpenLibrary();
                else ShowPrompt(exitPrompt,exitCancel);
            }

            void Confirm()
            {
                if (Diy&&openedSet==null) { OpenSelectedCollection(); return; }
                var level=browser.Target;
                if (level==null) return;
                if (browser.Approved(level)) browser.BeginPreparation();
                else OpenSlots(true);
            }

            void PersonalAction(Action action)
            {
                if (!open||!browser.visible||browser.mapLaunching||browser.Frozen||browser.SlotSubmitted||InputBlocked) return;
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
                    PersonalButton(tiles[col,row],()=>{if (LocalColumn(player)) OpenSlots(false,slot);});
                }
                var bar=Box(parent,"MySlot",16,476,390,56,12,Ice);
                saveStrip=bar.gameObject;
                var t=bar.transform;
                mine=TextAt(t,4,0,182,56,22);
                var change=Box(t,"Change",191,0,199,56,12,Rgb(0x108778));
                IconLabel(change.transform,2,0,195,56,22,
                    Key(ControlPadInput.Button.Y,30)+" "+Local("切换存档","Change save")).color=Color.white;
                PersonalButton(change,()=>OpenSlots(false));
                status=TextAt(parent,14,534,394,50,20);
            }

            void RefreshSlots()
            {
                var b=browser;
                var level=b.Target;
                if (PromptOpen)
                {
                    RefreshPrompt(level);
                    if (PromptOpen) return;
                }
                saveStrip.SetActive(level!=null);
                if (level==null) { Label(status,""); return; }
                int dlc=level.StorageId,slot=b.LocalSlot(dlc);
                if (b.watching&&CurrentCard&&Selected!=CurrentCard.gameObject) FocusCard();
                bool approved=b.Approved(level);
                Label(mine,Local("本机存档 ","My save ")+(slot+1));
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
                        var fill=picked==s?Rgb(0xa4ead5):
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
                else Label(enterTitle,!approved?Local("选择存档","Choose save"):unavailable??Words.Get(7));
                PaintEnter(b.preparing||b.watching||(approved&&unavailable!=null));
            }
        }
    }
}
