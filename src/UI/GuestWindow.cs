using UnityEngine;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        Transform guestReturn;
        bool restoreGuest;

        internal enum HiddenAction { Stay, Restore, Leave }

        internal static HiddenAction HiddenGuestAction(bool picker,bool browsing,string view,bool requested)
        {
            if (picker||(!browsing&&string.IsNullOrEmpty(view))) return HiddenAction.Leave;
            return requested?HiddenAction.Restore:HiddenAction.Stay;
        }

        bool CanReturnToBrowser() =>
            Owner && Owner.isActiveAndEnabled && Owner.CurrentGamepadUser!=null &&
            Owner.CachedEventSystem && !Owner.CachedEventSystem.IsDisabled() &&
            !guestPickerOpen && !LoadingScreenFlow.IsLoading && !T17DialogBoxManager.HasAnyOpenDialogs() &&
            (mapRoot ? !mapRoot.GetCurrentOpenMenu() : FrontendReady);

        void ClearGuestReturn()
        {
            restoreGuest=false;
            if (guestReturn)
            {
                guestReturn.gameObject.SetActive(false);
                Destroy(guestReturn.gameObject);
            }
            guestReturn=null;
        }

        sealed partial class NativePanel
        {
            internal bool HideFromBackArrow()
            {
                if (!browser.GuestView||PromptOpen||Typing) return false;
                PersonalAction(HideGuest);
                return true;
            }

            void CreateGuestHide(Transform banner,float width)
            {
                var hide=Box(banner,"HideBrowser",136,54,width,38,16,Deep);
                TextAt(hide.transform,6,0,width-12,38,23,Words.Get(Word.HideBrowser)).color=Color.white;
                PersonalButton(hide,HideGuest);
                paintTabs.Add(()=>hide.gameObject.SetActive(browser.guestRequest==null));
            }

            void HideGuest()
            {
                if (!browser.GuestView||(Host&&!browser.previewGuest)||browser.guestRequest!=null||browser.guestReturn) return;
                // Pop the cloned options menu so native menus own focus and cancel input.
                browser.Close();
                browser.submitted=null;
                browser.pollAfter=0;
                var overlay=browser.guestReturn=browser.MapCanvas();
                overlay.name="LevelBrowserGuestReturn";
                Box(overlay,"Depth",30,35,290,58,22,Rgb(0xa51b4d));
                var face=Box(overlay,"ReturnBrowser",30,30,290,58,22,Color.white);
                Box(face.transform,"Fill",3,3,284,52,19,Rgb(0xe83e78));
                var label=TextAt(face.transform,12,0,266,58,27,Words.Get(Word.ReturnBrowser));
                label.color=Color.white;
                label.fontStyle=FontStyle.Bold;
                face.raycastTarget=true;
                // Recheck the current owner and view in Poll before opening anything.
                face.gameObject.AddComponent<PointerAction>().Click=()=>{
                    browser.restoreGuest=true;
                    browser.pollAfter=0;
                };
            }

            internal void RestoreLibrary(NativePanel previous)
            {
                if (!previous.Diy||!HasDiy) return;
                bool collection=previous.openedSet==null;
                var set=previous.SelectedSet;
                string key=collection&&set!=null&&set.Items.Count>0
                    ?set.Items[0].Key:previous.TargetKitchen?.Key;
                if (key==null||!GoToKitchen(key,collection)) OpenLibrary();
            }
        }
    }
}
