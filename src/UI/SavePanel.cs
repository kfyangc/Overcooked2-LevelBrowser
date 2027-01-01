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
                if (InputBlocked) return;
                var button=CurrentCard??(Diy?searchButton:FavoriteNavigationTarget());
                Owner.CachedEventSystem.SetSelectedGameObject(button.gameObject);
            }

            T17EventSystem followEvents;
            PointerEventData followPointer;

            void RestoreFollowFocus()
            {
                if (InputBlocked||PromptOpen) return;
                var target=LinkFollowActions();
                var selected=Selected;
                if (!target||selected==target.gameObject||
                    (selected&&FollowActionAvailable(selected.GetComponent<T17Button>()))) return;
                // Mouse motion clears native selection. The queued setter would
                // replay T17Button's navigation sound on every LateUpdate.
                var events=Owner.CachedEventSystem;
                if (events.alreadySelecting) return;
                if (followEvents!=events)
                {
                    followEvents=events;
                    followPointer=new PointerEventData(events);
                }
                followPointer.Reset();
                events.SetSelectedGameObject(target.gameObject,followPointer);
                // Mirror T17EventSystem.LateUpdate for the next keyboard/pad submit.
                var input=events.currentInputModule as T17StandaloneInputModule;
                if (input) input.SetLastSelected(target.gameObject);
            }

            internal void Back()
            {
                if (PromptOpen&&activePrompt==hiddenPrompt&&hiddenGroup!=null) { LeaveHiddenGroup(); return; }
                if (PromptOpen) { DismissPrompt(); return; }
                if (Typing)
                {
                    search.DeactivateInputField();
                    return;
                }
                if (Selected==settingsButton.gameObject) { FocusCard(); return; }
                if (browser.watching) { HideGuest(); return; }
                if (browser.preparing)
                {
                    browser.CancelPreparation();
                    shownRevision=-1;
                    nextCheck=0;
                    FocusCard();
                }
                else if (Selected==modeButton.gameObject||Selected==enterButton.gameObject||Selected==chooseSaveButton.gameObject||OnHideAction) FocusCard();
                else if (Diy&&openedSet!=null) OpenLibrary();
                else if (browser.freeBrowse) browser.ToggleFollow();
                else if (browser.skipExitConfirmation.Value) browser.ExitBrowser();
                else ShowPrompt(exitPrompt,exitCancel);
            }

            void ChooseLocalSave() => OpenSlots(false);

            internal static bool ShowSaveAction(bool guest,bool preparing,bool hasLevel) =>
                !guest&&!preparing&&hasLevel;

            void RefreshSaveAction(bool split)
            {
                if (chooseSaveButton.gameObject.activeSelf==split) return;
                bool restore=!split&&Selected==chooseSaveButton.gameObject;
                chooseSaveButton.gameObject.SetActive(split);
                LayoutEnter(split);
                LinkColumns();
                if (restore) FocusCard();
            }

            void Confirm()
            {
                if (Diy&&openedSet==null) { OpenSelectedCollection(); return; }
                var level=browser.Target;
                if (level==null) return;
                if (browser.freeBrowse) { browser.Suggest(level); return; }
                if (browser.Approved(level)) browser.BeginPreparation();
                else OpenSlots(true);
            }

            bool CanActLocally => open&&browser.visible&&!browser.mapLaunching&&!browser.Frozen&&!browser.SlotSubmitted&&!InputBlocked;

            void PersonalAction(Action action)
            {
                if (!CanActLocally) return;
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
                saveBar=Box(parent,"MySlot",16,476,StripWidth,56,12,Ice);
                saveStrip=saveBar.gameObject;
                mine=TextAt(saveBar.transform,12,0,StripWidth-24,56,22);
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
                bool external=b.ExternalPicker(level)!=null;
                RefreshSaveAction(ShowSaveAction(b.GuestView,b.preparing,level!=null&&!external));
                RefreshQuickHide(level);
                var theme=ThemeForMode(modeKind<0?0:modeKind);
                scoreFrame.Fill(Color.white,theme.FrameBottom);
                scoreDepth.Fill(theme.FrameDepth,theme.FrameDepth);
                scoreDivider.Fill(theme.Divider,theme.Divider);
                if (versionTable&&versionTable.activeSelf) PaintVersionTableTheme(theme);
                saveStrip.SetActive(level!=null&&!external);
                if (b.watching&&level==null)
                {
                    Label(enterTitle,Words.Get(b.CanStartFreeBrowse?Word.BrowseFree:Word.FollowingHost));
                    PaintEnter(!b.CanStartFreeBrowse);
                }
                if (level==null) { Label(status,""); return; }
                bool approved=b.Approved(level);
                if (!interrupted&&ShouldPromptGuest(b.watching,b.guestRequest,promptedRequest,approved))
                {
                    OpenSlots(false);
                    if (ChoosingSlot)
                    {
                        automaticRequest=b.guestRequest;
                        return;
                    }
                }
                saveBar.Fill(theme.Strip,theme.Strip);
                int dlc=level.StorageId,slot=b.LocalSlot(dlc);
                Label(mine,Words.Format(Word.MySave,slot+1));
                string summary="";
                for(int p=0;p<4;p++)
                {
                    bool local=LocalColumn(p);
                    int picked=external?-1:local?slot:b.peerSlots[p];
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
                if (b.freeBrowse)
                {
                    var reason=b.SuggestBlock(level);
                    Label(enterTitle,reason??Words.Get(Word.Suggest));
                    PaintEnter(reason!=null);
                    return;
                }
                if (b.preparing) Label(enterTitle,b.waitingFor==0?Words.Get(Word.Preparing):
                    Words.Format(Word.WaitingForPlayer,b.waitingFor));
                else if (b.watching) Label(enterTitle,b.SlotSubmitted?Words.Get(Word.ReadyWaiting):
                    b.CanStartFreeBrowse?Words.Get(Word.BrowseFree):
                    !approved?Words.Get(Word.ConfirmYourSlot):Words.Get(Word.FollowingHost));
                else Label(enterTitle,approved&&unavailable!=null?unavailable:Words.Get(Word.Select));
                PaintEnter(b.watching?!b.CanStartFreeBrowse:b.preparing||(approved&&unavailable!=null));
            }
        }
    }
}
