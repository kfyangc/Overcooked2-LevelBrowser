using System;
using BepInEx.Bootstrap;
using UnityEngine;
using UnityEngine.UI;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        internal static bool SupportsChefGrid(Version version) =>
            version!=null && version>=new Version(3,0,0);

        sealed partial class NativePanel
        {
            T17Button chefButton;
            BaseMenuBehaviour chefMenu;
            CanvasGroup chefCurtain;
            internal bool ChangingChef => chefMenu && chefMenu.isActiveAndEnabled;

            void CreateChefButton(Transform surface)
            {
                BepInEx.PluginInfo plugin;
                if (!Chainloader.PluginInfos.TryGetValue("dev.gua.overcooked.diychef",out plugin) ||
                    !plugin.Instance || !SupportsChefGrid(plugin.Metadata.Version)) return;

                BepInEx.Configuration.ConfigEntry<bool> grid;
                if (plugin.Instance.Config.TryGetEntry("ChefSelection","GridEnabled",out grid)&&!grid.Value) return;

                // DIYChefFastInit attaches its grid to the game's own Show/Hide lifecycle.
                chefMenu=browser.mapRoot
                    ? (BaseMenuBehaviour)Owner.GetComponentInChildren<InGameCustomisation>(true)
                    : Owner.GetComponentInChildren<FrontendChefMenu>(true);
                if (!chefMenu) return;
                Place(slotTitle.transform,1112,77,252,57);
                chefButton=Tab(surface,"ChangeChef",Words.Get(Word.ChangeChef),1374,77,176,true,
                    ()=>false,OpenChef);
            }

            void OpenChef()
            {
                if (!chefMenu || ChangingChef || browser.guestRequest!=null || browser.Frozen ||
                    Owner.CurrentGamepadUser==null) return;
                if (!chefMenu.Show(Owner.CurrentGamepadUser,Menu,Menu.gameObject,false)) return;
                interrupted=true;
                chefCurtain=Menu.gameObject.AddComponent<CanvasGroup>();
                chefCurtain.alpha=0;
                chefCurtain.interactable=chefCurtain.blocksRaycasts=false;
            }

            void RestoreChefFocus()
            {
                if (!chefCurtain) return;
                chefCurtain.alpha=1;
                chefCurtain.interactable=chefCurtain.blocksRaycasts=true;
                Destroy(chefCurtain);
                chefCurtain=null;
                lastFocus=chefButton.gameObject;
                resetPad=true;
            }

            void LinkChef(bool modeActive)
            {
                chefButton.navigation=new Navigation {
                    mode=Navigation.Mode.Explicit,
                    selectOnLeft=sources[Source],
                    selectOnRight=modeActive?modeButton:null,
                    selectOnDown=Diy?searchButton:FavoriteNavigationTarget()
                };
            }
        }
    }
}
