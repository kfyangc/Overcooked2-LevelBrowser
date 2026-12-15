using GameModes;
using UnityEngine;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        // The official mask and the optional DIY mode provider have separate
        // state. The same affordance and shortcuts operate on the focused level.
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
            if (level==null||watching||Frozen) return;
            if (level.IsDiy)
            {
                if (!DiyModes.AllowsVariants(level.Kitchen.Info,Players)) return;
                diyCatalog.Modes?.Cycle();
                pollAfter=0;
            }
            else mode=NextMode(level.Scene.m_supportedGameModes,mode);
        }

        sealed partial class NativePanel
        {
            T17Button modeButton;
            Level lastModeTarget;
            int lastModePlayers;
            float refreshModeAt;
            bool diySelectable;

            internal int DiyModeIndex(Level level)
            {
                if (browser.watching) return browser.hostDiyMode;
                if (lastModeTarget!=level||lastModePlayers!=Players||Time.unscaledTime>=refreshModeAt)
                {
                    lastModeTarget=level;
                    lastModePlayers=Players;
                    refreshModeAt=Time.unscaledTime+.25f;
                    diySelectable=library.Modes!=null&&library.Modes.CanChoose&&
                        DiyModes.AllowsVariants(level.Kitchen.Info,lastModePlayers);
                }
                return diySelectable?(int)library.Modes.Selection:0;
            }

            void RefreshLevelControls()
            {
                var b=browser;
                var level=b.Target;
                bool active=level!=null;
                if (ButtonOf(slotTitle).activeSelf!=active) ButtonOf(slotTitle).SetActive(active);
                if (ButtonOf(modeTitle).activeSelf!=active) ButtonOf(modeTitle).SetActive(active);
                if (!active) return;

                bool canCycle;
                int kind;
                if (level.IsDiy)
                {
                    int slot=b.watching?b.hostDiySlot:b.LocalSlot(level.StorageId);
                    Label(slotTitle,DiyLibrary.Local("房主档 ","Host ")+(slot<0?"—":(slot+1).ToString())+
                        DiyLibrary.Local("    ·    DIY 共用","    ·    Shared DIY"));
                    kind=DiyModeIndex(level);
                    canCycle=diySelectable;
                }
                else
                {
                    var state=b.Card(level);
                    Label(slotTitle,DiyLibrary.Local("房主档 ","Host ")+(state.Slot+1)+"    ★ "+state.Total);
                    kind=(int)b.mode;
                    canCycle=NextMode(level.Scene.m_supportedGameModes,b.mode)!=b.mode;
                }
                canCycle&=!b.watching&&!b.Frozen;
                var caption=kind<0?"—":Words.Get(10+kind);
                Label(modeTitle,canCycle?DiyLibrary.Local("模式  ","Mode  ")+caption:caption);
                var face=(PanelGraphic)modeButton.targetGraphic;
                face.raycastTarget=canCycle;
                bool focused=canCycle&&Selected==modeButton.gameObject;
                face.Fill(focused?Rgb(0xffb949):canCycle?Rgb(0x358cb3):Rgb(0x82aec0),
                    focused?Rgb(0xf88021):canCycle?Deep:Rgb(0x6293ae));
            }
        }
    }
}
