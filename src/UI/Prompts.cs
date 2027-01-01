using System;
using UnityEngine;
using UnityEngine.UI;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        // The last option is Cancel. Never default to creating a different
        // save if the player's current file is unreadable.
        internal static int InitialSaveOption(int slot,bool readable) =>
            readable&&slot>=0&&slot<3?slot:3;

        internal static bool ShouldPromptGuest(bool watching,string request,string shown,bool approved) =>
            watching&&!approved&&!string.IsNullOrEmpty(request)&&request!=shown;

        sealed partial class NativePanel
        {
            GameObject activePrompt, exitPrompt, slotPrompt;
            T17Button leave,exitCancel, promptFocus;
            readonly T17Button[] slotOptions=new T17Button[4];
            readonly T17Text[] slotLabels=new T17Text[3];
            T17Text slotContext;
            string slotKey;
            string promptedRequest,automaticRequest;
            bool startAfterApproval;
            int currentSlot;

            internal bool PromptOpen => open&&activePrompt!=null;
            internal bool ChoosingSlot => PromptOpen&&activePrompt==slotPrompt;

            Transform CreatePrompt(Transform board,string name,string title,float height,out GameObject shade,float width=620)
            {
                var backdrop=Box(board,name,0,0,1920,1080,0,new Color(.02f,.11f,.18f,.64f));
                backdrop.raycastTarget=true;
                shade=backdrop.gameObject;
                shade.SetActive(false);
                var dialog=Box(backdrop.transform,"Dialog",(1920-width)/2,(1080-height)/2,width,height,28,Color.white,Ice).transform;
                TextAt(dialog,20,14,width-40,66,34,title);
                return dialog;
            }

            T17Button Option(Transform parent,string name,string text,float x,float y,float width,
                Action click,Func<bool> active=null)
            {
                var title=ActionButton(parent,name,x,y,width,click,active);
                Label(title,text);
                return ButtonOf(title).GetComponent<T17Button>();
            }

            static void LinkOptions(T17Button[] buttons,bool horizontal)
            {
                for(int i=0;i<buttons.Length;i++)
                {
                    var previous=i==0?null:buttons[i-1];
                    var next=i+1==buttons.Length?null:buttons[i+1];
                    buttons[i].navigation=new Navigation {
                        mode=Navigation.Mode.Explicit,
                        selectOnLeft=horizontal?previous:null,selectOnRight=horizontal?next:null,
                        selectOnUp=horizontal?null:previous,selectOnDown=horizontal?null:next
                    };
                }
            }

            void CreatePrompts(Transform board)
            {
                var exit=CreatePrompt(board,"ExitPrompt",Words.Get(Word.ExitBrowserTitle),188,out exitPrompt);
                leave=Option(exit,"Exit",Words.Get(Word.Exit),42,94,258,browser.ExitBrowser);
                exitCancel=Option(exit,"Cancel",Words.Get(Word.Cancel),320,94,258,DismissPrompt);
                LinkOptions(new[]{leave,exitCancel},true);

                var saves=CreatePrompt(board,"SavePrompt",Words.Get(Word.ChooseSave),445,out slotPrompt);
                slotContext=TextAt(saves,26,74,568,38,22);
                for(int i=0;i<3;i++)
                {
                    int slot=i;
                    slotOptions[i]=Option(saves,"Slot"+i,"",42,127+i*73,536,
                        ()=>SubmitSlot(slot),()=>currentSlot==slot);
                    slotLabels[i]=Require<T17Text>(slotOptions[i].transform,"Title");
                }
                slotOptions[3]=Option(saves,"Cancel",Words.Get(Word.Cancel),181,351,258,DismissPrompt);
                LinkOptions(slotOptions,false);
            }

            void ShowPrompt(GameObject prompt,T17Button initial)
            {
                activePrompt=prompt;
                promptFocus=initial;
                activePrompt.SetActive(true);
                Owner.CachedEventSystem.SetSelectedGameObject(initial.gameObject);
            }

            void DismissPrompt()
            {
                if (!PromptOpen) return;
                activePrompt.SetActive(false);
                if (hiddenFromSettings&&activePrompt==hiddenPrompt)
                {
                    hiddenFromSettings=false;
                    ShowSettings(settingsHiddenButton);
                    return;
                }
                if (rangeFromSettings&&activePrompt==rangePrompt)
                {
                    rangeFromSettings=false;
                    ShowSettings(settingsRangeButton);
                    return;
                }
                activePrompt=null;
                promptFocus=null;
                slotKey=null;
                automaticRequest=null;
                startAfterApproval=false;
                browser.pollAfter=0;
                FocusCard();
            }

            void RefreshPrompt(Level level)
            {
                if (browser.guestRequest!=null&&(activePrompt==settingsPrompt||activePrompt==rangePrompt||activePrompt==hiddenPrompt))
                {
                    hiddenFromSettings=false;
                    rangeFromSettings=false;
                    DismissPrompt();
                    return;
                }
                if (ChoosingSlot&&(level?.Key!=slotKey||
                    automaticRequest!=null&&automaticRequest!=browser.guestRequest))
                {
                    DismissPrompt();
                    return;
                }
                // A manual picker already open when the request arrives also counts.
                if (ChoosingSlot&&browser.watching&&browser.guestRequest!=null)
                    promptedRequest=browser.guestRequest;
                // A guest's grid may be rebuilt by host updates. Restore only
                // escaped focus, leaving ordinary direction and pointer input alone.
                if (interrupted) return;
                var selected=Selected;
                if (!selected) return;
                if (selected==promptFocus.gameObject) return;
                var button=selected.GetComponent<T17Button>();
                if (button&&selected.transform.IsChildOf(activePrompt.transform)) promptFocus=button;
                else Owner.CachedEventSystem.SetSelectedGameObject(promptFocus.gameObject);
            }

            void OpenSlots(bool launch,int preferred=-1)
            {
                var level=browser.Target;
                if (level==null||browser.Frozen||browser.SlotSubmitted||browser.ExternalPicker(level)!=null) return;
                slotKey=level.Key;
                startAfterApproval=launch&&!browser.watching;
                currentSlot=browser.LocalSlot(level.StorageId);
                bool survival=browser.Survival(level);
                Label(slotContext,level.Name+"   ·   "+(startAfterApproval?
                    Words.Get(Word.ChooseToPlay):Words.Get(Word.LocalSaves)));
                for(int i=0;i<3;i++)
                {
                    bool empty=browser.Empty(level,i);
                    bool readable=browser.Readable(level,i);
                    slotOptions[i].interactable=readable;
                    var score=empty||!readable?null:browser.LocalScore(level,i,survival);
                    string detail=!readable?Words.Get(Word.Unreadable):
                        empty?Words.Get(Word.EmptyCreate):
                        survival?score?.Points??"—":
                        score==null?Words.Get(Word.NoScore):
                        score.Medals.Length==0?score.Points:score.Points+"   "+score.Medals;
                    string current=i==currentSlot?"  ("+Words.Get(Word.Current)+")":"";
                    Label(slotLabels[i],Words.Get(Word.Save)+" "+(i+1)+current+"      "+detail);
                }
                int slot=preferred<0?currentSlot:preferred;
                int initial=InitialSaveOption(slot,slot>=0&&slot<3&&slotOptions[slot].interactable);
                ShowPrompt(slotPrompt,slotOptions[initial]);
                if (browser.watching&&browser.guestRequest!=null) promptedRequest=browser.guestRequest;
                browser.pollAfter=0;
            }

            void SubmitSlot(int slot)
            {
                if (!ChoosingSlot||browser.Target?.Key!=slotKey||!browser.Approve(slot)) return;
                bool start=startAfterApproval&&!browser.watching;
                DismissPrompt();
                if (Diy&&openedSet!=null) HighlightDiy();
                if (start) browser.BeginPreparation();
            }
        }
    }
}
