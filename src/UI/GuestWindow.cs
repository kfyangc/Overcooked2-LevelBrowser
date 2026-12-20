using UnityEngine;
using UnityEngine.EventSystems;

namespace LevelBrowser
{
    // This overlay outlives the menu. Keep native menu selection and submit untouched.
    internal sealed class ReturnHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal System.Action<bool> Paint;
        public void OnPointerEnter(PointerEventData data) => Paint(true);
        public void OnPointerExit(PointerEventData data) => Paint(false);
        void OnDisable() => Paint?.Invoke(false);
    }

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
            void HideGuest()
            {
                if (!browser.GuestView||(Host&&!browser.previewGuest)||browser.guestRequest!=null||browser.guestReturn) return;
                // Pop the cloned options menu so native menus own focus and cancel input.
                browser.Close();
                browser.submitted=null;
                browser.pollAfter=0;
                var overlay=browser.guestReturn=browser.MapCanvas();
                overlay.name="LevelBrowserGuestReturn";
                var title=Words.Get(Word.ReturnBrowser);
                float width=title.Length<=6?216:300;
                const float radius=22,top=36;
                var blue=Rgb(0x3284ad);
                var shade=Rgb(0x17557d);
                // Extend the left corners beyond the canvas for a flush screen edge.
                var depth=Box(overlay,"Depth",-radius,top+5,width+radius,58,radius,shade);
                var face=Box(overlay,"ReturnBrowser",-radius,top,width+radius,58,radius,blue,Deep);
                ChefHat(face.transform,radius+16,12,.56f);
                var label=TextAt(face.transform,radius+68,0,width-86,58,30,title);
                label.color=Color.white;
                face.raycastTarget=true;
                face.gameObject.AddComponent<ReturnHover>().Paint=hover=>{
                    if (!face||!depth) return;
                    face.Fill(hover?TabHoverTop:blue,hover?TabHoverBottom:Deep);
                    depth.Fill(hover?Rust:shade,hover?Rust:shade);
                };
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
