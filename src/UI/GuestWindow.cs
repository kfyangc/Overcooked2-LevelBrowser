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
                var rose=Rgb(0xe83e78);
                var shade=Rgb(0xa51b4d);
                var depth=Box(overlay,"Depth",30,35,290,58,22,shade);
                var face=Box(overlay,"ReturnBrowser",30,30,290,58,22,Color.white);
                var fill=Box(face.transform,"Fill",3,3,284,52,19,rose,Rgb(0xd32a63));
                var label=TextAt(face.transform,12,0,266,58,TabFontSize,Words.Get(Word.ReturnBrowser));
                label.color=Color.white;
                face.raycastTarget=true;
                face.gameObject.AddComponent<ReturnHover>().Paint=hover=>{
                    if (!fill||!depth) return;
                    fill.Fill(hover?TabHoverTop:rose,hover?TabHoverBottom:Rgb(0xd32a63));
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
