using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TextKey=LevelBrowser.ConfigSettings.EntryText;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        sealed partial class NativePanel
        {
            const float GearSize=84, GearInset=12;
            T17Text bannerTitle;
            float BannerWidth => ((RectTransform)bannerTitle.transform.parent).sizeDelta.x;
            float BannerActionWidth => BannerWidth-136-GearSize-2*GearInset;
            T17Button settingsButton,settingsCancel,settingsApply,settingsRangeButton;
            GameObject settingsPrompt;
            readonly List<T17Button> settingsRows=new List<T17Button>();
            EntryFocus settingsFocus;
            bool settingsTop,settingsSkip,settingsAutoStart,settingsStars,rangeFromSettings;
            HashSet<string> settingsRange;

            void CreateSettingsButton()
            {
                Place(bannerTitle.transform,136,4,BannerActionWidth,46);
                bannerTitle.resizeTextMaxSize=38;
                settingsButton=Tab(bannerTitle.transform.parent,"Settings","",BannerWidth-GearSize-GearInset,6,
                    GearSize,true,()=>true,OpenSettings,height:GearSize,radius:22);
                Box(settingsButton.transform,"Gear",17,17,50,50,0,Color.white,null,PanelGraphic.Shape.Gear);
            }

            string RangeCaption(HashSet<string> selection) => Words.Get(Word.RandomRange)+" · "+
                (selection==null?(HasDiy?"DIY "+Words.Get(Word.All):"0"):selection.Count.ToString());

            // Unity can treat an entire Japanese sentence as one unbreakable word.
            internal static string WrapHint(string text,Func<string,bool> fits)
            {
                var lines=new List<string>();
                while (text.Length>1&&!fits(text))
                {
                    int lo=1,hi=text.Length;
                    while (hi-lo>1)
                    {
                        int mid=(lo+hi)/2;
                        if (fits(text.Substring(0,mid))) lo=mid;
                        else hi=mid;
                    }
                    int end=lo;
                    while (end>0&&!char.IsWhiteSpace(text[end])&&text[end]<'\u3000'&&text[end-1]<'\u3000') end--;
                    if (end==0) end=lo;
                    while (end>1&&"、。，．！？）」』".IndexOf(text[end])>=0) end--;
                    lines.Add(text.Substring(0,end).TrimEnd());
                    text=text.Substring(end).TrimStart();
                }
                lines.Add(text);
                return string.Join("\n",lines.ToArray());
            }

            void AddSetting(Transform parent,TextKey name,TextKey description,Action change)
            {
                float y=82+settingsRows.Count*126;
                var heading=TextAt(parent,44,y,960,36,26,ConfigSettings.GetText(Words.Language,name));
                heading.alignment=TextAnchor.MiddleLeft;
                var hint=TextAt(parent,44,y+36,960,84,20);
                hint.alignment=TextAnchor.UpperLeft;
                hint.resizeTextForBestFit=false;
                hint.horizontalOverflow=HorizontalWrapMode.Wrap;
                hint.verticalOverflow=VerticalWrapMode.Overflow;
                var metrics=hint.GetGenerationSettings(Vector2.zero);
                var generator=hint.cachedTextGeneratorForLayout;
                Label(hint,WrapHint(ConfigSettings.GetText(Words.Language,description),
                    line=>generator.GetPreferredWidth(line,metrics)<=948*hint.pixelsPerUnit));
                hint.color=Deep;
                settingsRows.Add(Option(parent,name.ToString(),"",1030,y+21,326,()=>{
                    change();
                    PaintSettings();
                }));
            }

            void CreateSettingsPrompt()
            {
                const float footer=674;
                var t=CreatePrompt(Menu.transform.Find("CardBoard"),"BrowserSettings",
                    Words.Get(Word.Kitchens)+" · "+Words.Get(Word.Settings),footer+94,out settingsPrompt,1400);
                AddSetting(t,TextKey.InitialFocusName,TextKey.InitialFocusDesc,
                    ()=>settingsFocus=(EntryFocus)StepTab((int)settingsFocus,1,4));
                AddSetting(t,TextKey.StoryEntryAtTopName,TextKey.StoryEntryAtTopDesc,()=>settingsTop=!settingsTop);
                AddSetting(t,TextKey.SkipExitConfirmationName,TextKey.SkipExitConfirmationDesc,()=>settingsSkip=!settingsSkip);
                AddSetting(t,TextKey.EarlyFourStarsName,TextKey.EarlyFourStarsDesc,()=>settingsStars=!settingsStars);
                settingsRangeButton=Option(t,"Range","",44,footer-80,646,()=>OpenRange(false));
                settingsHiddenButton=Option(t,"HiddenLevels","",710,footer-80,646,OpenHiddenLevels);
                settingsRows.Add(settingsRangeButton);
                settingsCancel=Option(t,"Cancel",Words.Get(Word.Cancel),350,footer,340,DismissPrompt);
                settingsApply=Option(t,"Apply",Words.Get(Word.Select),710,footer,340,ApplySettings,()=>true);
            }

            void LinkSettings()
            {
                LinkOptions(settingsRows.ToArray(),false);
                var last=settingsRows[settingsRows.Count-1];
                var nav=last.navigation;
                nav.selectOnDown=settingsApply;
                nav.selectOnRight=settingsHiddenButton;
                last.navigation=nav;
                settingsHiddenButton.navigation=new Navigation {mode=Navigation.Mode.Explicit,
                    selectOnUp=settingsRows[settingsRows.Count-2],selectOnLeft=last,selectOnDown=settingsApply};
                var above=settingsRows[settingsRows.Count-2];
                nav=above.navigation;
                nav.selectOnDown=settingsHiddenButton;
                above.navigation=nav;
                settingsCancel.navigation=new Navigation {mode=Navigation.Mode.Explicit,selectOnUp=last,selectOnRight=settingsApply};
                settingsApply.navigation=new Navigation {mode=Navigation.Mode.Explicit,selectOnUp=settingsHiddenButton,selectOnLeft=settingsCancel};
            }

            void OpenSettings()
            {
                if (browser.guestRequest!=null||browser.Frozen) return;
                if (!settingsPrompt) CreateSettingsPrompt();
                settingsFocus=browser.initialFocus.Value;
                settingsTop=browser.storyEntryAtTop.Value;
                settingsSkip=browser.skipExitConfirmation.Value;
                settingsAutoStart=browser.randomAutoStart.Value;
                settingsStars=browser.earlyFourStars.Value;
                settingsRange=browser.randomPool.Selected;
                settingsHidden=null;
                ShowSettings(settingsRows[0]);
            }

            void ShowSettings(T17Button focus)
            {
                PaintSettings();
                LinkSettings();
                ShowPrompt(settingsPrompt,focus);
            }

            static string SwitchText(bool on) => (on?"✓  ":"○  ")+Words.Get(on?Word.Enabled:Word.Disabled);

            void PaintSettings()
            {
                var values=new[]{ConfigSettings.FormatEntryFocus(Words.Language,settingsFocus)+"  ›",
                    SwitchText(settingsTop),SwitchText(settingsSkip),SwitchText(settingsStars)};
                for (int i=0;i<values.Length;i++)
                    Label(Require<T17Text>(settingsRows[i].transform,"Title"),values[i]);
                if (settingsRangeButton)
                    Label(Require<T17Text>(settingsRangeButton.transform,"Title"),RangeCaption(settingsRange)+"  ›");
                Label(Require<T17Text>(settingsHiddenButton.transform,"Title"),Words.Get(Word.HideLevels)+"  ›");
            }

            void ApplySettings()
            {
                browser.initialFocus.Value=settingsFocus;
                browser.storyEntryAtTop.Value=settingsTop;
                browser.skipExitConfirmation.Value=settingsSkip;
                browser.randomAutoStart.Value=settingsAutoStart;
                browser.earlyFourStars.Value=settingsStars;
                browser.randomPool.Selected=settingsRange;
                RefreshRandomActions();
                DismissPrompt();
                if (settingsHidden!=null) ApplyHiddenLevels(settingsHidden);
            }
        }
    }
}
