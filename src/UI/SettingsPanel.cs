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

            void LayoutBanner(bool random)
            {
                bool split=random||browser.GuestView;
                Place(bannerTitle.transform,136,4,BannerActionWidth,split?46:90);
                bannerTitle.resizeTextMaxSize=split?38:52;
            }

            void CreateSettingsButton()
            {
                settingsButton=Tab(bannerTitle.transform.parent,"Settings","",BannerWidth-GearSize-GearInset,6,
                    GearSize,true,()=>true,OpenSettings,height:GearSize,radius:22);
                Box(settingsButton.transform,"Gear",17,17,50,50,0,Color.white,null,PanelGraphic.Shape.Gear);
            }

            static string RangeCaption(HashSet<string> selection) => Words.Get(Word.RandomRange)+" · "+
                (selection==null?Words.Get(Word.All):selection.Count.ToString());

            void AddSetting(Transform parent,TextKey name,TextKey description,Action change)
            {
                float y=82+settingsRows.Count*116;
                var heading=TextAt(parent,44,y,800,36,26,ConfigSettings.GetText(Words.Language,name));
                heading.alignment=TextAnchor.MiddleLeft;
                var hint=TextAt(parent,44,y+36,800,68,20,ConfigSettings.GetText(Words.Language,description));
                hint.alignment=TextAnchor.UpperLeft;
                hint.horizontalOverflow=HorizontalWrapMode.Wrap;
                hint.color=Deep;
                settingsRows.Add(Option(parent,name.ToString(),"",868,y+21,328,()=>{
                    change();
                    PaintSettings();
                }));
            }

            void CreateSettingsPrompt()
            {
                float footer=HasDiy?760:674;
                var t=CreatePrompt(Menu.transform.Find("CardBoard"),"BrowserSettings",
                    Words.Get(Word.Kitchens)+" · "+Words.Get(Word.Settings),footer+94,out settingsPrompt,1240);
                AddSetting(t,TextKey.InitialFocusName,TextKey.InitialFocusDesc,
                    ()=>settingsFocus=(EntryFocus)StepTab((int)settingsFocus,1,4));
                AddSetting(t,TextKey.StoryEntryAtTopName,TextKey.StoryEntryAtTopDesc,()=>settingsTop=!settingsTop);
                AddSetting(t,TextKey.SkipExitConfirmationName,TextKey.SkipExitConfirmationDesc,()=>settingsSkip=!settingsSkip);
                AddSetting(t,TextKey.RandomAutoStartName,TextKey.RandomAutoStartDesc,()=>settingsAutoStart=!settingsAutoStart);
                AddSetting(t,TextKey.EarlyFourStarsName,TextKey.EarlyFourStarsDesc,()=>settingsStars=!settingsStars);
                if (HasDiy)
                {
                    settingsRangeButton=Option(t,"Range","",44,670,1152,()=>OpenRange(false));
                    settingsRows.Add(settingsRangeButton);
                }
                settingsCancel=Option(t,"Cancel",Words.Get(Word.Cancel),270,footer,340,DismissPrompt);
                settingsApply=Option(t,"Apply",Words.Get(Word.Select),630,footer,340,ApplySettings,()=>true);
            }

            void LinkSettings()
            {
                LinkOptions(settingsRows.ToArray(),false);
                var last=settingsRows[settingsRows.Count-1];
                var nav=last.navigation;
                nav.selectOnDown=settingsApply;
                last.navigation=nav;
                settingsCancel.navigation=new Navigation {mode=Navigation.Mode.Explicit,selectOnUp=last,selectOnRight=settingsApply};
                settingsApply.navigation=new Navigation {mode=Navigation.Mode.Explicit,selectOnUp=last,selectOnLeft=settingsCancel};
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
                    SwitchText(settingsTop),SwitchText(settingsSkip),SwitchText(settingsAutoStart),SwitchText(settingsStars)};
                for (int i=0;i<values.Length;i++)
                    Label(Require<T17Text>(settingsRows[i].transform,"Title"),values[i]);
                if (settingsRangeButton)
                    Label(Require<T17Text>(settingsRangeButton.transform,"Title"),RangeCaption(settingsRange)+"  ›");
            }

            void ApplySettings()
            {
                browser.initialFocus.Value=settingsFocus;
                browser.storyEntryAtTop.Value=settingsTop;
                browser.skipExitConfirmation.Value=settingsSkip;
                browser.randomAutoStart.Value=settingsAutoStart;
                browser.earlyFourStars.Value=settingsStars;
                browser.randomPool.Selected=settingsRange;
                if (HasDiy) RefreshRandomActions();
                DismissPrompt();
            }
        }
    }
}
