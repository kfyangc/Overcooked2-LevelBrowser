using UnityEngine;
using UnityEngine.UI;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        sealed partial class NativePanel
        {
            const float StripWidth=390, HideWidth=172, SaveLabelWidth=StripWidth-HideWidth-10;
            readonly QuickHide quickHide=new QuickHide();
            T17Button hideLevelButton,undoHideButton;
            GameObject undoStrip;
            T17Text hiddenNotice;
            string hideTargetKey;

            T17Button HideAction => hideLevelButton&&hideLevelButton.gameObject.activeSelf?hideLevelButton:null;
            T17Button UndoAction => undoStrip&&undoStrip.activeSelf?undoHideButton:null;
            bool OnHideAction => Selected==hideLevelButton.gameObject||Selected==undoHideButton.gameObject;
            bool CanHideLocally => !browser.watching&&!browser.preparing&&browser.guestRequest==null;

            void CreateQuickHide(Transform board)
            {
                hideLevelButton=Tab(scoreFrame.transform,"HideLevel",Words.Get(Word.HideLevel),
                    16+StripWidth-HideWidth,476,HideWidth,true,()=>false,HideCurrentLevel,height:51,radius:15);
                var title=Require<T17Text>(hideLevelButton.transform,"Title");
                Place(title.transform,45,0,HideWidth-56,51);
                var eye=Box(hideLevelButton.transform,"EyeOff",17,12,27,27,0,Ink,null,PanelGraphic.Shape.EyeOff);
                paintTabs.Add(()=>eye.Fill(title.color,title.color));
                hideLevelButton.gameObject.SetActive(false);

                // Leave the next kitchen and its save controls usable while undo is offered.
                var strip=Box(board,"HiddenNotice",Aside,963,AsideWidth,56,17,Color.white,Ice);
                hiddenNotice=TextAt(strip.transform,12,0,AsideWidth-144,56,21);
                hiddenNotice.horizontalOverflow=HorizontalWrapMode.Wrap;
                undoHideButton=Tab(strip.transform,"UndoHide",Words.Get(Word.Undo),
                    AsideWidth-121,5,115,true,()=>true,UndoHide,height:41,radius:13);
                undoStrip=strip.gameObject;
                undoStrip.SetActive(false);
            }

            void HideCurrentLevel()
            {
                var b=browser;
                var level=b.Target;
                if (!CanActLocally||!CanHideLocally||!HideAction||level==null||level.Key!=hideTargetKey) return;
                if (!quickHide.Hide(b.visibility,level.Key,Time.unscaledTime)) return;
                hideTargetKey=null;
                Label(hiddenNotice,Words.Format(Word.LevelHidden,level.Name));
                RefreshVisibleLevels();
            }

            void UndoHide()
            {
                if (!CanActLocally||!CanHideLocally||!UndoAction) return;
                string key=quickHide.Undo(browser.visibility,Time.unscaledTime);
                if (key!=null) RefreshVisibleLevels(key);
            }

            void RefreshQuickHide(Level level)
            {
                bool local=CanHideLocally;
                bool show=local&&level!=null;
                bool undo=local&&quickHide.CanUndo(browser.visibility,Time.unscaledTime);
                hideTargetKey=show?level.Key:null;
                bool changeButton=hideLevelButton.gameObject.activeSelf!=show;
                bool changeUndo=undoStrip.activeSelf!=undo;
                if (!changeButton&&!changeUndo) return;
                bool restore=(!show&&Selected==hideLevelButton.gameObject)||(!undo&&Selected==undoHideButton.gameObject);
                if (changeButton)
                {
                    float width=show?SaveLabelWidth:StripWidth;
                    Place(saveBar.transform,16,476,width,56);
                    Place(mine.transform,12,0,width-24,56);
                    hideLevelButton.gameObject.SetActive(show);
                }
                if (changeUndo)
                {
                    undoStrip.SetActive(undo);
                    legendWidth=-1;
                }
                LinkColumns();
                if (restore&&!browser.watching) FocusCard();
            }
        }
    }
}
