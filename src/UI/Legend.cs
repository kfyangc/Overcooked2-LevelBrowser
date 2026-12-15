using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        sealed partial class NativePanel
        {
            T17Text legend;
            EmbeddedDeviceIconTextLookup icons;
            ControlPadInput.Button[] originalButtons,extendedButtons;
            string originalLegend,renderedLegend,legendTag;
            string favoriteIcon,saveIcon;
            enum Hint { None, Waiting, Mode, Host, Guest }
            Hint lastHint;
            bool lastKeyboard;

            void BindLegend(RectTransform board)
            {
                legendTag=Menu.GetLegendText();
                if (!browser.mapRoot) legend=browser.root.m_t17LegendText;
                else
                {
                    // The pause canvas is hidden during map browsing. Bring its
                    // native legend (background, text and icon lookup) into the board.
                    var source=Owner.GetComponentsInChildren<T17Text>(true)
                        .FirstOrDefault(t=>t.name=="Text"&&t.transform.parent.name=="Legend");
                    if (!source) throw new InvalidOperationException("Missing PauseMenuCanvas/Legend/Text");
                    var strip=Instantiate(source.transform.parent.gameObject,board,false);
                    Place(strip.transform,0,974,978,62);
                    strip.SetActive(true);
                    legend=Require<T17Text>(strip.transform,"Text");
                }
                icons=legend.GetComponent<EmbeddedDeviceIconTextLookup>();
                var field=AccessTools.Field(typeof(EmbeddedDeviceIconTextLookup),"m_buttons");
                originalButtons=(ControlPadInput.Button[])field.GetValue(icons);
                var required=new[]{ControlPadInput.Button.X,ControlPadInput.Button.Y};
                extendedButtons=originalButtons.Concat(required.Except(originalButtons)).ToArray();
                favoriteIcon=Icon(extendedButtons,ControlPadInput.Button.X);
                saveIcon=Icon(extendedButtons,ControlPadInput.Button.Y);
                field.SetValue(icons,extendedButtons);
            }

            static string Icon(ControlPadInput.Button[] buttons,ControlPadInput.Button button) =>
                "<quad material="+Array.IndexOf(buttons,button)+" size=35 />";

            void RefreshShortcuts()
            {
                if (!legend||legend.m_LocalizationTag!=legendTag) return;
                bool keyboard=KeyboardUtils.IsKeyboard(PlayerInputLookup.Player.One);
                var state=browser.Frozen||Typing?Hint.None:
                    browser.SlotSubmitted?Hint.Waiting:
                    Selected==modeButton.gameObject?Hint.Mode:
                    headerFocused||browser.Target==null?Hint.None:
                    browser.watching?Hint.Guest:Hint.Host;
                if (legend.text!=renderedLegend) originalLegend=legend.text;
                else if (lastHint==state&&lastKeyboard==keyboard) return;
                lastHint=state;
                lastKeyboard=keyboard;
                string hint="";
                if (state==Hint.Waiting) hint=Local("等待房主","Waiting for host");
                else if (state==Hint.Mode) hint=Local("切换模式","Mode");
                else if (state==Hint.Host||state==Hint.Guest)
                {
                    string first=state==Hint.Guest?Local("跟随房主","Following host"):
                        (keyboard?"[F]":favoriteIcon)+" "+Local("收藏","Favorite");
                    hint=first+"  "+(keyboard?"[E]":saveIcon)+" "+Local("切换存档","Change save");
                }
                renderedLegend=hint.Length==0?originalLegend:originalLegend+"  "+hint;
                // Keep the native localization tag and A/B markup intact.
                legend.text=renderedLegend;
                legend.CheckMarkup();
            }

            internal void ReleaseLegend()
            {
                if (legend&&renderedLegend!=null&&legend.text==renderedLegend)
                {
                    legend.text=originalLegend;
                    legend.CheckMarkup();
                }
                if (icons&&extendedButtons!=null)
                {
                    var field=AccessTools.Field(typeof(EmbeddedDeviceIconTextLookup),"m_buttons");
                    if (ReferenceEquals(field.GetValue(icons),extendedButtons)) field.SetValue(icons,originalButtons);
                }
                legend=null;
                icons=null;
            }
        }
    }
}
