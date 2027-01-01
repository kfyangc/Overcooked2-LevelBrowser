using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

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
            enum Hint { None, Waiting, Host, HostSaveOnly, Guest, Browse, BrowseOnly, Pin, Unpin }
            Hint lastHint;
            bool lastExternal;
            bool lastKeyboard,lastCollectionBack;
            RectTransform legendBackground;
            float originalRight,originalPivot;
            Vector3 originalScale;
            int legendWidth,legendHeight;
            float widestLegend;
            string measuredActions;
            bool measuredKeyboard,measuredGuest;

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
                var holder=legend.transform.parent;
                legendBackground=(holder.name=="Holder"?holder.parent:holder).Find("Background") as RectTransform;
                if (legendBackground) originalRight=legendBackground.offsetMax.x;
                originalScale=legend.rectTransform.localScale;
                originalPivot=legend.rectTransform.pivot.x;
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

            // Coordinates start at the bottom left of the 128px keycap.
            static bool FavoriteStroke(int x,int y) =>
                x>=46&&y>=44&&y<100&&(x<57||y>=90&&x<86||y>=68&&y<78&&x<78);

            void CreateFavoriteKey()
            {
                var lookup=GameUtils.RequireManager<ControllerIconLookup>();
                var e=lookup.GetIcon(ControlPadInput.Button.Y,ControllerIconLookup.IconContext.Bordered,
                    ControllerIconLookup.DeviceContext.Keyboard);
                if (!e||!e.texture||e.texture.name!="Keyboard_E"&&e.name!="Keyboard_E")
                    throw new InvalidOperationException("Keyboard_E is unavailable");

                // Keep the native rim and sample both colors before replacing
                // the entire glyph, including the antialiased edge of the E.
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
                    var pixels=keyTexture.GetPixels32();
                    var ink=pixels[73*size+49];
                    var face=pixels[73*size+94];
                    for (int y=38;y<106;y++)
                    for (int x=36;x<92;x++)
                        pixels[y*size+x]=FavoriteStroke(x,y)?ink:face;
                    keyTexture.SetPixels32(pixels);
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

            // Both widths are measured from the text's left edge, after the back arrow.
            static Vector2 LegendFit(float width,float available,float limit)
            {
                float extra=Math.Max(0,Math.Min(width,limit)-available);
                float scale=width>limit&&limit>0?limit/width:1;
                return new Vector2(extra,scale);
            }

            void SizeLegend(float extra,float scale)
            {
                if (legendBackground)
                {
                    var edge=legendBackground.offsetMax;
                    edge.x=originalRight+extra;
                    legendBackground.offsetMax=edge;
                }
                var text=legend.rectTransform;
                // The stock horizontal layout uses the pivot to position its children.
                // Keep the left edge fixed when scaling the text and its icon children.
                float pivot=scale<1?0:originalPivot;
                if (text.pivot.x!=pivot)
                {
                    float shift=(pivot-text.pivot.x)*text.rect.width;
                    text.pivot=new Vector2(pivot,text.pivot.y);
                    text.anchoredPosition+=Vector2.right*shift;
                }
                text.localScale=new Vector3(originalScale.x*scale,originalScale.y*scale,originalScale.z);
            }

            float MeasureLegend()
            {
                // Match Unity Text.preferredWidth without displaying candidate strings.
                var settings=legend.GetGenerationSettings(Vector2.zero);
                var generator=legend.cachedTextGeneratorForLayout;
                float width=0;
                foreach(Hint hint in Enum.GetValues(typeof(Hint)))
                {
                    bool guestHint=hint==Hint.Waiting||hint==Hint.Guest||hint==Hint.Browse||hint==Hint.BrowseOnly;
                    if (hint!=Hint.None&&browser.watching!=guestHint) continue;
                    if (!HasDiy&&(hint==Hint.Pin||hint==Hint.Unpin)) continue;
                    width=Math.Max(width,generator.GetPreferredWidth(LegendLine(hint,false),settings));
                    if (HasDiy&&!browser.watching&&(hint==Hint.None||hint==Hint.Host))
                        width=Math.Max(width,generator.GetPreferredWidth(LegendLine(hint,true),settings));
                }
                return width/legend.pixelsPerUnit;
            }

            void FitLegend()
            {
                var text=legend.rectTransform;
                float available=text.rect.width,limit=available;
                if (legendBackground&&legend.canvas)
                {
                    var bg=legendBackground;
                    var root=(RectTransform)legend.canvas.rootCanvas.transform;
                    float left=bg.InverseTransformPoint(text.TransformPoint(new Vector3(text.rect.xMin,0,0))).x;
                    float right=bg.InverseTransformPoint(root.TransformPoint(new Vector3(root.rect.xMax,0,0))).x;
                    float existing=bg.offsetMax.x-originalRight;
                    available=bg.rect.xMax-existing-left-32;
                    limit=right-left-32-48-(UndoAction?470:browser.HasLobby?430:0);
                }
                var fit=LegendFit(widestLegend,available,limit);
                SizeLegend(fit.x,fit.y);
                legendWidth=Screen.width;
                legendHeight=Screen.height;
            }

            void RefreshShortcuts()
            {
                if (!legend) return;
                if (legend.m_LocalizationTag!=legendTag) { RestoreLegendSize(); return; }
                var state=browser.Frozen||Typing?Hint.None:
                    browser.SlotSubmitted?Hint.Waiting:
                    browser.watching&&browser.canBrowse&&browser.guestRequest==null?
                        (browser.Target==null?Hint.BrowseOnly:Hint.Browse):
                    Selected==modeButton.gameObject?Hint.None:
                    headerFocused?Hint.None:
                    CanPinCollection?(browser.collectionPins.Contains(SelectedSet.PinKey)?Hint.Unpin:Hint.Pin):
                    browser.Target==null?Hint.None:
                    browser.watching?Hint.Guest:
                    browser.Target.CanFavorite?Hint.Host:Hint.HostSaveOnly;
                bool collectionBack=Diy&&openedSet!=null&&!browser.watching&&!browser.Frozen&&!Typing&&
                    Selected!=modeButton.gameObject&&Selected!=enterButton.gameObject&&Selected!=chooseSaveButton.gameObject&&!OnHideAction;
                bool changed=legend.text!=renderedLegend;
                if (changed) originalLegend=legend.text;
                bool resize=legendWidth!=Screen.width||legendHeight!=Screen.height;
                if (measuredActions!=originalLegend||measuredKeyboard!=keyboard||measuredGuest!=browser.watching||resize)
                {
                    widestLegend=MeasureLegend();
                    measuredActions=originalLegend;
                    measuredKeyboard=keyboard;
                    measuredGuest=browser.watching;
                    FitLegend();
                }
                bool external=browser.ExternalPicker(browser.Target)!=null;
                if (!changed&&lastExternal==external&&lastHint==state&&lastKeyboard==keyboard&&lastCollectionBack==collectionBack) return;
                lastCollectionBack=collectionBack;
                lastHint=state;
                lastExternal=external;
                lastKeyboard=keyboard;
                renderedLegend=LegendLine(state,collectionBack,external);
                // Keep the native localization tag and A/B markup intact.
                legend.text=renderedLegend;
                legend.CheckMarkup();
            }

            static string ReplaceCancelLabel(string text,string replacement)
            {
                if (string.IsNullOrEmpty(text)) return text;
                int first=text.IndexOf("/>",StringComparison.Ordinal);
                int last=text.LastIndexOf("/>",StringComparison.Ordinal);
                return first>=0&&last>first?text.Substring(0,last+2)+" "+replacement:text;
            }

            string LegendLine(Hint state,bool collectionBack,bool external=false)
            {
                string hint="";
                if (state==Hint.Waiting) hint=Words.Get(Word.WaitingForHost);
                else if (state==Hint.Pin||state==Hint.Unpin)
                    hint=(TextFavorite?"[F]":favoriteIcon)+" "+(state==Hint.Pin?
                        Words.Get(Word.PinCollection):Words.Get(Word.Unpin));
                else if (state==Hint.HostSaveOnly)
                    hint=saveIcon+" "+Words.Get(Word.ChangeSave);
                else if (state==Hint.Host||state==Hint.Guest||state==Hint.Browse)
                {
                    string first=state==Hint.Guest&&!browser.canBrowse?Words.Get(Word.FollowingHost):
                        (TextFavorite?"[F]":favoriteIcon)+" "+Words.Get(Word.FavoriteAction);
                    hint=external?first:first+"  "+saveIcon+" "+Words.Get(Word.ChangeSave);
                }
                var actions=collectionBack?ReplaceCancelLabel(originalLegend,Words.Get(Word.BackToCollections)):originalLegend;
                if (state==Hint.Browse||state==Hint.BrowseOnly)
                    actions=Key(ControlPadInput.Button.A,35)+" "+Words.Get(Word.BrowseFree)+"  "+
                        Key(ControlPadInput.Button.B,35)+" "+Words.Get(Word.HideBrowser);
                if (browser.freeBrowse&&!collectionBack&&!browser.Frozen&&!Typing&&
                    Selected!=modeButton.gameObject&&Selected!=enterButton.gameObject&&!OnHideAction)
                    actions=ReplaceCancelLabel(originalLegend,Words.Get(Word.FollowingHost));
                return hint.Length==0?actions:actions+"  "+hint;
            }

            void RestoreLegendSize()
            {
                if (!legend||legendWidth==0) return;
                SizeLegend(0,1);
                legendWidth=0;
            }

            internal void ReleaseLegend()
            {
                RestoreLegendSize();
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
