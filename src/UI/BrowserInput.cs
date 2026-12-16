using UnityEngine;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        sealed partial class NativePanel
        {
            GamepadUser inputUser;
            T17EventSystem inputEvents;
            GameObject lastFocus;
            ControlPadInput.PadNum inputPad;
            bool keyboard,interrupted,resetPad,padSave,padFavorite;
            int held;

            bool InputBlocked => interrupted||!Owner.CachedEventSystem||
                Owner.CachedEventSystem.IsDisabled()||T17DialogBoxManager.HasAnyOpenDialogs();

            // Use reference identity: a replacement profile can retain the same Steam UID.
            void SyncInput()
            {
                var events=Owner.CachedEventSystem;
                var user=Owner.CurrentGamepadUser;
                var pad=PlayerInputLookup.GetPadForPlayer(PlayerInputLookup.Player.One);
                bool dialog=T17DialogBoxManager.HasAnyOpenDialogs();
                if (!events||user==null||pad==ControlPadInput.PadNum.Count||dialog||events.IsDisabled())
                {
                    if (dialog||legend&&(legend.m_LocalizationTag!=legendTag||legend.text!=renderedLegend))
                        RestoreLegendSize();
                    interrupted=true;
                    return;
                }
                bool keys=PCPadInputProvider.IsKeyboard(pad);
                bool first=inputUser==null;
                bool changed=!ReferenceEquals(user,inputUser)||events!=inputEvents||pad!=inputPad||keys!=keyboard;
                bool lostLegend=legend.m_LocalizationTag=="Text.Menu.LegendAccept"&&legendTag!=legend.m_LocalizationTag;
                if (!changed&&!interrupted&&!lostLegend) return;
                inputUser=user;
                inputPad=pad;
                inputEvents=events;
                keyboard=keys;
                ApplyDeviceIcons();
                resetPad=true;
                bool resume=interrupted||!first||lostLegend;
                interrupted=false;
                if (!resume) return;

                // Controller switching runs UpdateAndConstrainSelectableNavigation on
                // every active menu, replacing explicit neighbors with spatial guesses.
                foreach (var button in Menu.GetComponentsInChildren<T17Button>(true))
                    button.SetEventSystem(events);
                kitchens.m_VerticalScrollBar.SetEventSystem(events);
                // A host may have changed groups while this client was in a
                // dialog. Let the pending rebuild wire the new cards in that case.
                bool rebuilding=Diy?dirtyGrid:bound!=browser.rows;
                if (!rebuilding) LinkColumns();
                LinkOptions(new[]{leave,exitCancel},true);
                LinkOptions(slotOptions,false);
                LinkOptions(clearOptions,true);
                if (PromptOpen) events.SetSelectedGameObject(promptFocus.gameObject);
                else if (!rebuilding)
                {
                    if (!browser.watching&&lastFocus&&lastFocus.activeInHierarchy&&!levels.Exists(b=>b.gameObject==lastFocus))
                        events.SetSelectedGameObject(lastFocus);
                    else FocusCard();
                }

                // A native dialog leaves LegendAccept behind. Convert again even
                // for an unchanged tag so T17 regenerates the keyboard variant.
                legend.SetLocalisedTextCatchAll(legendTag);
                legend.Convert();
                renderedLegend=null;
                browser.Logger.LogInfo("[Input] Resumed device="+(keyboard?"keyboard":"pad")+" slot="+pad);
            }

            static int Pressed(int previous,int current,bool suppress) =>
                suppress?0:current&~previous;

            internal bool SamplePad()
            {
                SyncInput();
                if (interrupted) return false;
                int down=0;
                if (!keyboard)
                {
                    var provider=Singleton<PCPadInputProvider>.Get();
                    if (provider.IsDown(inputPad,ControlPadInput.Button.X)) down|=1;
                    if (provider.IsDown(inputPad,ControlPadInput.Button.Y)) down|=2;
                }
                int pressed=Pressed(held,down,resetPad||browser.Frozen);
                held=down;
                padFavorite=(pressed&1)!=0;
                padSave=(pressed&2)!=0;
                bool ready=!resetPad;
                resetPad=false;
                return ready;
            }
        }
    }
}
