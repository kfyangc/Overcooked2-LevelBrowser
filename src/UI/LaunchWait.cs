using UnityEngine;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        sealed partial class NativePanel
        {
            GameObject launchWait;
            RectTransform waitMarker;
            T17Text waitCaption;
            internal bool HasLaunchWait => launchWait && waitCaption;

            // The native picker owns input. Keep the visual outside its hidden
            // CanvasGroup, including FastInit's deferred scene preparation.
            internal void ShowLaunchWait(Level level,bool waiting=false)
            {
                if (waiting && waitCaption) Label(waitCaption,Words.Get(Word.WaitingForSaves));
                if (launchWait || !Menu || !caption || !Menu.transform.parent) return;
                var backdrop=Box(Menu.transform.parent,"LaunchWait",0,0,5120,2680,0,
                    Rgb(0x318f93),Rgb(0x00112d));
                launchWait=backdrop.gameObject;
                var rect=backdrop.rectTransform;
                rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);
                rect.anchoredPosition=Vector2.zero;
                if (!browser.mapLaunching) rect.SetSiblingIndex(Menu.transform.GetSiblingIndex()+1);
                backdrop.raycastTarget=true;

                var card=Box(rect,"Kitchen",2170,1220,780,240,32,Color.white,Ice).transform;
                string title=level==null ? Words.Get(Word.Kitchens) :
                    level.IsDiy ? level.Name : level.Pack.Name+"  "+level.Name;
                TextAt(card,32,24,716,72,44,title);
                waitCaption=TextAt(card,32,99,716,50,27,Words.Get(waiting?Word.WaitingForSaves:Word.Preparing));
                waitCaption.color=Deep;
                var track=Box(card,"Track",90,181,600,14,7,Rgb(0xc5e6f4));
                waitMarker=Box(track.transform,"Activity",0,0,150,14,7,Amber).rectTransform;
            }

            internal void UpdateLaunchWait(bool active)
            {
                if (!launchWait) return;
                if (!active)
                {
                    HideLaunchWait();
                    return;
                }
                bool show=!T17DialogBoxManager.HasAnyOpenDialogs();
                if (launchWait.activeSelf!=show) launchWait.SetActive(show);
                if (show && waitMarker)
                    waitMarker.anchoredPosition=new Vector2(300-225*Mathf.Cos(Time.unscaledTime*4),-7);
            }

            internal void HideLaunchWait()
            {
                if (launchWait)
                {
                    launchWait.SetActive(false);
                    Destroy(launchWait);
                }
                waitCaption=null;
                launchWait=null;
                waitMarker=null;
            }
        }
    }
}
