using GameModes;
using UnityEngine;
using UnityEngine.UI;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        // The official mask and the optional DIY mode provider have separate
        // state. Both use the same mode button above the grid.
        internal static Kind NextMode(int mask,Kind current)
        {
            for(int i=1;i<=3;i++)
            {
                var candidate=(Kind)(((int)current+i)%3);
                if (MaskUtils.HasFlag(mask,candidate)) return candidate;
            }
            return current;
        }

        void CycleMode()
        {
            var level=Target;
            if (watching||Frozen) return;
            if (InDiy||level?.IsDiy==true)
            {
                if (level!=null&&!DiyModes.AllowsVariants(level.Kitchen.Info,Players)) return;
                diyCatalog.Modes?.Cycle();
                panel.RefreshModeScores();
            }
            else if (level!=null) mode=NextMode(level.Scene.m_supportedGameModes,mode);
            pollAfter=0;
        }

        sealed partial class NativePanel
        {
            T17Button modeButton;
            PanelGraphic modeFill;
            Level lastModeTarget;
            int lastModePlayers;
            float refreshModeAt;
            bool diySelectable;
            bool modeEnabled;
            int modeKind=-1;

            internal static void ModePalette(int kind,out Color top,out Color bottom,out Color depth,out Color text)
            {
                if (kind==(int)Kind.Practice)
                {
                    top=Rgb(0xff6977);
                    bottom=Rgb(0xe3394e);
                    depth=Rgb(0xb32034);
                    text=Color.white;
                }
                else if (kind==(int)Kind.Survival)
                {
                    top=Rgb(0xffed6a);
                    bottom=Rgb(0xffb119);
                    depth=Rgb(0xc7800d);
                    text=Ink;
                }
                else
                {
                    top=Rgb(0x3284ad);
                    bottom=Deep;
                    depth=Rgb(0x17557d);
                    text=Color.white;
                }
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
                    diySelectable=library.Modes!=null&&library.Modes.CanChoose&&
                        (level==null||DiyModes.AllowsVariants(level.Kitchen.Info,lastModePlayers));
                }
                return diySelectable?(int)library.Modes.Selection:0;
            }

            void RefreshLevelControls()
            {
                var b=browser;
                var level=b.Target;
                bool active=level!=null||Diy;
                if (slotTitle.gameObject.activeSelf!=active) slotTitle.gameObject.SetActive(active);
                if (ButtonOf(modeTitle).activeSelf!=active) ButtonOf(modeTitle).SetActive(active);
                if (!active) { modeKind=-1; LinkMode(false); return; }

                bool canCycle;
                int kind;
                if (Diy||level.IsDiy)
                {
                    int slot=b.watching?b.hostDiySlot:b.LocalSlot(15);
                    Label(slotTitle,Words.Format(Word.HostSlotSharedDiy,slot<0?"—":(slot+1).ToString()));
                    kind=DiyModeIndex(level);
                    canCycle=diySelectable;
                }
                else
                {
                    var state=b.Card(level);
                    Label(slotTitle,Words.Format(Word.HostSlotStars,state.Slot+1,state.Total));
                    kind=(int)b.mode;
                    canCycle=NextMode(level.Scene.m_supportedGameModes,b.mode)!=b.mode;
                }
                canCycle&=!b.watching&&!b.Frozen;
                modeKind=kind;
                var caption=kind<0?"—":Words.Get(Word.ModeNormal+kind);
                Label(modeTitle,canCycle?Words.Format(Word.ModePrefix,caption):caption);
                LinkMode(canCycle);
            }

            void LinkMode(bool enabled)
            {
                modeEnabled=enabled;
                modeButton.targetGraphic.raycastTarget=enabled;
                var last=sources[sources.Count-1];
                var tab=last.navigation;
                tab.selectOnRight=enabled?modeButton:null;
                last.navigation=tab;
                modeButton.navigation=new Navigation {
                    mode=Navigation.Mode.Explicit,selectOnLeft=last,
                    selectOnDown=Diy?searchButton:FavoriteNavigationTarget()
                };
                if (!enabled&&Selected==modeButton.gameObject) FocusCard();
            }
        }
    }
}
