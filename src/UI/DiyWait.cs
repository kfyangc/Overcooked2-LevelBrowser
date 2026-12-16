using UnityEngine;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        sealed partial class NativePanel
        {
            GameObject diyWait;
            RectTransform waitMarker;

            // FastInit holds the native picker and its input suppressors until
            // scene handoff. Its CanvasGroup is transparent, so use a sibling
            // on the frontend canvas. No additional menu or focus target.
            internal void ShowDiyWait(Level level)
            {
                if (diyWait || !Menu || !caption || !Menu.transform.parent) return;
                var backdrop=Box(Menu.transform.parent,"DiyWait",0,0,5120,2680,0,
                    Rgb(0x318f93),Rgb(0x00112d));
                diyWait=backdrop.gameObject;
                var rect=backdrop.rectTransform;
                rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);
                rect.anchoredPosition=Vector2.zero;
                rect.SetSiblingIndex(Menu.transform.GetSiblingIndex()+1);
                backdrop.raycastTarget=true;

                var card=Box(rect,"Kitchen",2170,1220,780,240,32,Color.white,Ice).transform;
                string title=level?.IsDiy==true ? level.Name : Words.Get(Word.DiyLevels);
                TextAt(card,32,24,716,72,44,title);
                TextAt(card,32,99,716,50,27,Words.Get(Word.Preparing)).color=Deep;
                var track=Box(card,"Track",90,181,600,14,7,Rgb(0xc5e6f4));
                waitMarker=Box(track.transform,"Activity",0,0,150,14,7,Amber).rectTransform;
            }

            internal void UpdateDiyWait(CanvasGroup picker)
            {
                if (!diyWait) return;
                if (!picker || !picker.gameObject.activeInHierarchy)
                {
                    HideDiyWait();
                    return;
                }
                bool show=!T17DialogBoxManager.HasAnyOpenDialogs();
                if (diyWait.activeSelf!=show) diyWait.SetActive(show);
                if (show && waitMarker)
                    waitMarker.anchoredPosition=new Vector2(300-225*Mathf.Cos(Time.unscaledTime*4),-7);
            }

            internal void HideDiyWait()
            {
                if (diyWait)
                {
                    diyWait.SetActive(false);
                    Destroy(diyWait);
                }
                diyWait=null;
                waitMarker=null;
            }
        }
    }
}
