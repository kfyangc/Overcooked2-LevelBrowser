using GameModes;
using UnityEngine;
using UnityEngine.UI;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        // Official and DIY kitchens share one unified mode preference.
        // Kitchens that do not support Practice/Survival fall back to Normal
        // without discarding the player's selected preference.
        internal static Kind NextMode(int mask,Kind current)
        {
            for(int i=1;i<=3;i++)
            {
                var candidate=(Kind)(((int)current+i)%3);
                if (MaskUtils.HasFlag(mask,candidate)) return candidate;
            }
            return current;
        }

        internal Kind EffectiveMode(Level level)
        {
            if (level==null) return DiyModes.CanChoose()?mode:Kind.Campaign;
            if (level.IsDiy)
                return ExternalPicker(level)==null&&DiyModes.CanChoose()&&DiyModes.AllowsVariants(level.Kitchen.Info,Players)?mode:Kind.Campaign;
            return MaskUtils.HasFlag(level.Scene.m_supportedGameModes,mode)?mode:Kind.Campaign;
        }

        void CycleMode()
        {
            var level=Target;
            if (GuestView||Frozen||ExternalPicker(level)!=null) return;
            if (InDiy||level?.IsDiy==true)
            {
                if (!DiyModes.CanChoose()||(level!=null&&!DiyModes.AllowsVariants(level.Kitchen.Info,Players))) return;
                mode=NextMode(7,mode);
                panel.RefreshModeScores();
            }
            else if (level!=null) mode=NextMode(level.Scene.m_supportedGameModes,mode);
            pollAfter=0;
        }

        sealed partial class NativePanel
        {
            T17Button modeButton;
            Level lastModeTarget;
            int lastModePlayers;
            float refreshModeAt;
            bool diySelectable;
            bool modeEnabled;
            int modeKind=-1;

            internal struct ModeTheme
            {
                internal Color Top, Bottom, Depth, Text;
                internal Color MutedTop, MutedBottom, MutedDepth, MutedText;
                internal Color FrameBottom, FrameDepth, Divider;
                internal Color Picked, Local, Remote, Current, Strip;
            }

            internal static ModeTheme ThemeForMode(int kind)
            {
                if (kind==(int)Kind.Practice)
                    return new ModeTheme {
                        Top=Rgb(0xff6977), Bottom=Rgb(0xe3394e), Depth=Rgb(0xb32034), Text=Color.white,
                        MutedTop=Rgb(0xdfa5ac), MutedBottom=Rgb(0xc7808b), MutedDepth=Rgb(0xa15a66), MutedText=Color.white,
                        FrameBottom=Rgb(0xfff0f2), FrameDepth=Rgb(0xd97a86), Divider=Rgb(0xf5ccd2),
                        Picked=Rgb(0xffb5be), Local=Rgb(0xffd6dc), Remote=Rgb(0xffebee),
                        Current=Rgb(0xffc9d0), Strip=Rgb(0xffebee)
                    };
                if (kind==(int)Kind.Survival)
                    return new ModeTheme {
                        Top=Rgb(0xffed6a), Bottom=Rgb(0xffb119), Depth=Rgb(0xc7800d), Text=Ink,
                        MutedTop=Rgb(0xe8d79b), MutedBottom=Rgb(0xd4bc6c), MutedDepth=Rgb(0xb09644), MutedText=Ink,
                        FrameBottom=Rgb(0xfffbe8), FrameDepth=Rgb(0xd4a946), Divider=Rgb(0xf0dea0),
                        Picked=Rgb(0xffe07a), Local=Rgb(0xfff0b8), Remote=Rgb(0xfff8df),
                        Current=Rgb(0xffe89e), Strip=Rgb(0xfff8df)
                    };
                return new ModeTheme {
                    Top=Rgb(0x3284ad), Bottom=Deep, Depth=Rgb(0x17557d), Text=Color.white,
                    MutedTop=Rgb(0x82aec0), MutedBottom=Rgb(0x6293ae), MutedDepth=Rgb(0x417693), MutedText=Color.white,
                    FrameBottom=Ice, FrameDepth=Rgb(0x6eaacc), Divider=Rgb(0xcde7f1),
                    Picked=Rgb(0xa4ead5), Local=Rgb(0xc0e6fa), Remote=Rgb(0xdceff9),
                    Current=Rgb(0xc9f1e6), Strip=Ice
                };
            }

            internal static void ModePalette(int kind,out Color top,out Color bottom,out Color depth,out Color text)
            {
                var theme=ThemeForMode(kind);
                top=theme.Top;
                bottom=theme.Bottom;
                depth=theme.Depth;
                text=theme.Text;
            }

            internal void RefreshModeScores()
            {
                nextCheck=checkScoresAt=0;
            }

            internal int DiyModeIndex(Level level)
            {
                if (browser.watching) return browser.hostDiyMode;
                if (lastModeTarget!=level||lastModePlayers!=Players||Time.unscaledTime>=refreshModeAt)
                {
                    lastModeTarget=level;
                    lastModePlayers=Players;
                    refreshModeAt=Time.unscaledTime+.25f;
                    diySelectable=browser.ExternalPicker(level)==null&&DiyModes.CanChoose()&&
                        (level==null||DiyModes.AllowsVariants(level.Kitchen.Info,lastModePlayers));
                }
                return diySelectable?(int)browser.mode:0;
            }

            void RefreshLevelControls()
            {
                var b=browser;
                var level=b.Target;
                bool active=level!=null||Diy||b.canBrowse;
                if (slotTitle.gameObject.activeSelf!=active) slotTitle.gameObject.SetActive(active);
                if (ButtonOf(modeTitle).activeSelf!=active) ButtonOf(modeTitle).SetActive(active);
                if (!active) { modeKind=-1; LinkMode(false); return; }

                bool canCycle;
                string slotCaption;
                int kind;
                if (level==null&&!Diy)
                {
                    slotCaption="";
                    kind=b.guestMode;
                    canCycle=false;
                }
                else if (b.ExternalPicker(level)!=null)
                {
                    slotCaption="";
                    kind=(int)Kind.Campaign;
                    canCycle=false;
                }
                else if (Diy||level.IsDiy)
                {
                    int slot=b.watching?b.hostDiySlot:b.LocalSlot(15);
                    int stars=b.watching?b.hostDiyStars:library.StarTotal(Diy?openedSet:level.DiySet,slot);
                    slotCaption=Words.Format(b.freeBrowse?Word.LocalStars:Word.HostSlotStars,slot<0?"—":(slot+1).ToString(),
                        stars<0?"—":stars.ToString());
                    kind=DiyModeIndex(level);
                    canCycle=diySelectable;
                }
                else
                {
                    var state=b.Card(level);
                    slotCaption=Words.Format(b.freeBrowse?Word.LocalStars:Word.HostSlotStars,state.Slot+1,state.Total);
                    var activeMode=b.EffectiveMode(level);
                    kind=(int)activeMode;
                    canCycle=NextMode(level.Scene.m_supportedGameModes,activeMode)!=activeMode;
                }
                if (b.GuestView&&b.canBrowse)
                {
                    modeKind=b.guestMode;
                    Label(slotTitle,slotCaption+"    "+Words.Get(Word.ModeNormal+b.guestMode));
                    Label(modeTitle,Words.Get(Word.FollowingHost)+(b.watching?"  ✓":"  ○"));
                    LinkMode(!b.Frozen&&b.guestRequest==null);
                    return;
                }
                Label(slotTitle,slotCaption);
                canCycle&=!b.GuestView&&!b.Frozen;
                modeKind=kind;
                var caption=kind<0?"—":Words.Get(Word.ModeNormal+kind);
                Label(modeTitle,canCycle?Words.Format(Word.ModePrefix,caption):caption);
                LinkMode(canCycle);
            }

            void LinkMode(bool enabled)
            {
                modeEnabled=enabled;
                modeButton.targetGraphic.raycastTarget=enabled;
                if (browser.watching) return;
                var last=sources[sources.Count-1];
                var tab=last.navigation;
                if (chefButton) LinkChef(enabled);
                tab.selectOnRight=chefButton?chefButton:enabled?modeButton:null;
                last.navigation=tab;
                var source=sources[Source];
                modeButton.navigation=new Navigation {
                    mode=Navigation.Mode.Explicit,selectOnLeft=chefButton?chefButton:source,
                    selectOnDown=Diy?searchButton:FavoriteNavigationTarget()
                };
                if (!enabled&&Selected==modeButton.gameObject) FocusCard();
                LinkEnter();
            }
        }
    }
}
