using System;
using UnityEngine;
using UnityEngine.EventSystems;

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
            PanelGraphic saveBar;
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
                saveBar=Box(parent,"MySlot",16,476,390,56,12,Ice);
                saveStrip=saveBar.gameObject;
                var t=saveBar.transform;
                mine=TextAt(t,4,0,182,56,22);
                var change=Box(t,"Change",191,0,199,56,12,Rgb(0x108778));
                IconLabel(change.transform,2,0,195,56,22,
                    Key(ControlPadInput.Button.Y,30)+" "+Words.Get(Word.ChangeSave)).color=Color.white;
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
                var theme=ThemeForMode(level==null||modeKind<0?0:modeKind);
                scoreFrame.Fill(Color.white,theme.FrameBottom);
                scoreDepth.Fill(theme.FrameDepth,theme.FrameDepth);
                scoreDivider.Fill(theme.Divider,theme.Divider);
                saveStrip.SetActive(level!=null);
                if (level==null) { Label(status,""); return; }
                saveBar.Fill(theme.Strip,theme.Strip);
                int dlc=level.StorageId,slot=b.LocalSlot(dlc);
                if (b.watching&&CurrentCard&&Selected!=CurrentCard.gameObject) FocusCard();
                bool approved=b.Approved(level);
                Label(mine,Words.Format(Word.MySave,slot+1));
                string summary="";
                for(int p=0;p<4;p++)
                {
                    bool local=LocalColumn(p);
                    int picked=local?slot:b.peerSlots[p];
                    if (p<Players)
                        summary+=(p+1)+"P "+(picked<0?(b.waitingFor==p+1?Words.Get(Word.PeerUnsynced):Words.Get(Word.PeerNative)):
                            (local?approved:b.peersReady[p])?Words.Get(Word.PeerReady):Words.Get(Word.PeerPending))+"  ";
                    for(int s=0;s<3;s++)
                    {
                        var tile=tiles[p+1,s+1];
                        var fill=picked==s?theme.Picked:local?theme.Local:theme.Remote;
                        tile.Fill(fill,fill);
                    }
                }
                Label(status,summary.TrimEnd());
                string unavailable=level.IsDiy?diyBlock:b.Card(level).Locked?Words.Get(Word.Locked):null;
                if (b.preparing) Label(enterTitle,b.waitingFor==0?Words.Get(Word.Preparing):
                    Words.Format(Word.WaitingForPlayerCancel,b.waitingFor));
                else if (b.watching) Label(enterTitle,b.SlotSubmitted?Words.Get(Word.ReadyWaiting):
                    !approved?Words.Get(Word.ConfirmYourSlot):Words.Get(Word.FollowingHost));
                else Label(enterTitle,!approved?Words.Get(Word.ChooseSave):unavailable??Words.Get(Word.Select));
                PaintEnter(b.preparing||b.watching||(approved&&unavailable!=null));
            }
        }
    }
}
