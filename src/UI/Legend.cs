using System;
using System.Collections.Generic;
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
            readonly List<EmbeddedDeviceIconTextLookup> hints=new List<EmbeddedDeviceIconTextLookup>();
            static readonly System.Reflection.FieldInfo Overrides=AccessTools.Field(typeof(EmbeddedDeviceIconTextLookup),"m_iconOverridesPC");
            Sprite[] originalOverrides,keyOverrides;
            Sprite keyF;
            Texture2D keyTexture;
            bool keyFailed;
            bool TextFavorite => keyboard&&keyFailed;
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
                favoriteIcon=Key(ControlPadInput.Button.X,35);
                saveIcon=Key(ControlPadInput.Button.Y,35);
                field.SetValue(icons,extendedButtons);
                originalOverrides=(Sprite[])Overrides.GetValue(icons);
                hints.Add(icons);
            }

            static string Icon(ControlPadInput.Button[] buttons,ControlPadInput.Button button,int size) =>
                "<quad material="+Array.IndexOf(buttons,button)+" size="+size+" />";

            string Key(ControlPadInput.Button button,int size) =>
                Icon(extendedButtons,button,size);

            T17Text IconLabel(Transform parent,float x,float y,float width,float height,int size,string value)
            {
                var text=TextAt(parent,x,y,width,height,size);
                text.supportRichText=true;
                var lookup=text.gameObject.AddComponent<EmbeddedDeviceIconTextLookup>();
                lookup.Text=text;
                AccessTools.Field(typeof(EmbeddedDeviceIconTextLookup),"m_buttons").SetValue(lookup,extendedButtons);
                AccessTools.Field(typeof(EmbeddedTextImageLookupBase),"m_offset").SetValue(lookup,new Vector2(0,-5));
                hints.Add(lookup);
                Label(text,value);
                return text;
            }

            void CreateFavoriteKey()
            {
                var lookup=GameUtils.RequireManager<ControllerIconLookup>();
                var e=lookup.GetIcon(ControlPadInput.Button.Y,ControllerIconLookup.IconContext.Bordered,
                    ControllerIconLookup.DeviceContext.Keyboard);
                if (!e||!e.texture||e.texture.name!="Keyboard_E"&&e.name!="Keyboard_E")
                    throw new InvalidOperationException("Keyboard_E is unavailable");

                // The native E texture has no CPU copy. Render its keycap to a
                // small readable surface, replacing the bottom stroke with the
                // strip of blank keycap directly above it.
                const int size=128;
                var previous=RenderTexture.active;
                var target=RenderTexture.GetTemporary(size,size,0,RenderTextureFormat.ARGB32);
                try
                {
                    Graphics.Blit(e.texture,target);
                    RenderTexture.active=target;
                    keyTexture=new Texture2D(size,size,TextureFormat.RGBA32,false);
                    var bounds=new Rect(0,0,size,size);
                    keyTexture.ReadPixels(bounds,0,0,false);
                    keyTexture.ReadPixels(new Rect(55,56,32,12),55,44,false);
                    keyTexture.Apply(false,true);
                    keyF=Sprite.Create(keyTexture,bounds,new Vector2(.5f,.5f),e.pixelsPerUnit,0,SpriteMeshType.FullRect);
                    if (!keyF) throw new InvalidOperationException("Could not create F key sprite");
                }
                finally
                {
                    RenderTexture.active=previous;
                    RenderTexture.ReleaseTemporary(target);
                }
                var overrides=new Sprite[extendedButtons.Length];
                Array.Copy(originalOverrides,overrides,Math.Min(originalOverrides.Length,overrides.Length));
                overrides[Array.IndexOf(extendedButtons,ControlPadInput.Button.X)]=keyF;
                keyOverrides=overrides;
            }

            void ApplyDeviceIcons()
            {
                if (keyboard&&keyOverrides==null&&!keyFailed)
                {
                    try { CreateFavoriteKey(); }
                    catch (Exception error)
                    {
                        keyFailed=true;
                        browser.Logger.LogWarning("[Input] Using text for the F key. "+error);
                    }
                }
                foreach (var hint in hints)
                {
                    Overrides.SetValue(hint,keyboard&&keyOverrides!=null?keyOverrides:originalOverrides);
                    hint.RefreshImage();
                }
            }

            void RefreshShortcuts()
            {
                if (!legend||legend.m_LocalizationTag!=legendTag) return;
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
                        (TextFavorite?"[F]":favoriteIcon)+" "+Local("收藏","Favorite");
                    hint=first+"  "+saveIcon+" "+Local("切换存档","Change save");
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
                    if (ReferenceEquals(Overrides.GetValue(icons),keyOverrides)) Overrides.SetValue(icons,originalOverrides);
                }
                if (keyF) Destroy(keyF);
                if (keyTexture) Destroy(keyTexture);
                keyF=null;
                keyTexture=null;
                hints.Clear();
                legend=null;
                icons=null;
            }
        }
    }
}
