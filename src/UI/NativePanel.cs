using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        NativePanel panel;
        string panelError;
        float errorUntil;

        // Only diagnostics are drawn outside the native frontend.
        void OnGUI()
        {
            if (panelError != null && Time.unscaledTime < errorUntil)
                GUI.Box(new Rect(20,20,Screen.width-40,96),panelError);
            else if (selecting && Time.unscaledTime < deniedUntil)
                GUI.Box(new Rect(Screen.width/2-150,40,300,38),Words.Get(4)+" · "+Words.Get(2));
        }


        void ShowPanel()
        {
            try
            {
                DestroyPanel();
                panel = new NativePanel(this);
                panel.Build();
                panel.Activate();
                panel.Refresh();
                panelError = null;
                Logger.LogInfo("[NativePanel] Opened " + Info.Metadata.Version);
            }
            catch (Exception error) { PanelFailed("Open",error); }
        }

        void DestroyPanel()
        {
            if (panel != null && panel.Menu) Destroy(panel.Menu.gameObject);
            panel = null;
        }

        void PanelFailed(string stage, Exception error)
        {
            string context = "[NativePanel] " + stage + " / " + panel?.Control;
            Logger.LogError(context + " group=" + group + " index=" + index + " watching=" + watching + "\n" + error);
            panelError = "LevelBrowser " + Info.Metadata.Version + "  " + context + "\n" +
                error.GetType().Name + ": " + error.Message + "\nBepInEx/LogOutput.log";
            errorUntil = Time.unscaledTime + 12;
            watching = false;
            try { Close(); }
            catch (Exception cleanup) { Logger.LogError("[NativePanel] Close\n" + cleanup); }
            finally { DestroyPanel(); }
        }

        void LateUpdate()
        {
            if (!visible || panel == null) return;
            try { panel.Refresh(); }
            catch (Exception error) { PanelFailed("Refresh", error); }
        }


        // The stock back arrow enumerates the built-in tab menus only.
        [HarmonyPatch(typeof(FrontendRootMenu), "DoNavigateOnUICancel")]
        static class CancelBrowser
        {
            static bool Prefix(FrontendRootMenu __instance)
            {
                var b = instance;
                if (!b || b.root != __instance || !b.visible || b.panel == null) return true;
                if (!b.watching) b.panel.Menu.InvokeNavigateOnUICancel();
                return false;
            }
        }

        // The menu clone must not reload preferences from disk on Show/Hide.
        [HarmonyPatch(typeof(FrontendOptionsMenu), "ResetOptions")]
        static class PreserveOptions
        {
            static bool Prefix(FrontendOptionsMenu __instance)
            {
                return !instance || instance.panel == null || instance.panel.Menu != __instance;
            }
        }

        sealed class NativePanel
        {
            static readonly Color Blue = new Color32(90,150,188,255);
            static readonly Color Deep = new Color32(55,111,145,255);
            readonly Browser browser;
            readonly FrontendRootMenu Owner;
            internal FrontendOptionsMenu Menu;
            internal string Control = "GameOptions";
            T17ScrollView kitchens, categories;
            T17Button template;
            const float ContentTop = 162f;
            float rowHeight;
            T17Text caption, note, modeTitle;
            Image preview;
            readonly T17Text[,] cells = new T17Text[5,4];
            readonly List<T17Button> packs = new List<T17Button>();
            readonly List<T17Button> levels = new List<T17Button>();
            List<Level> bound;
            Level shown;
            int playerCount, boundGroup = -1, lastRemoteIndex = -1, lastRemoteTop = -1;
            bool open;
            GameObject previousFocus;

            internal NativePanel(Browser owner)
            {
                browser = owner;
                Owner = owner.root;
            }

            static RectTransform Place(Transform t, float x, float y, float w, float h)
            {
                var rect = (RectTransform)t;
                rect.anchorMin = rect.anchorMax = new Vector2(0,1);
                rect.pivot = new Vector2(.5f,.5f);
                rect.sizeDelta = new Vector2(w,h);
                rect.anchoredPosition = new Vector2(x+w/2,-y-h/2);
                return rect;
            }

            static Image ImageAt(Transform parent, string name, Color color, Image source = null)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(T17Image));
                go.layer = parent.gameObject.layer;
                go.transform.SetParent(parent,false);
                var image = go.GetComponent<T17Image>();
                image.color = color;
                if (source)
                {
                    image.sprite = source.sprite;
                    image.type = source.type;
                    image.material = source.material;
                    image.preserveAspect = source.preserveAspect;
                }
                return image;
            }

            static void Label(T17Text label, string value)
            {
                if (label.m_bNeedsLocalization || label.text != value) label.SetNonLocalizedText(value);
            }

            static void Configure(T17Text text, int size)
            {
                text.m_NonLocalizedKeyboardText = "";
                text.alignment = TextAnchor.MiddleCenter;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 10;
                text.resizeTextMaxSize = size;
                text.fontSize = size;
                text.raycastTarget = false;
                text.supportRichText = false;
                text.gameObject.SetActive(true);
            }

            T Require<T>(Transform parent, string path) where T : Component
            {
                Control = parent.name + "/" + path + " (" + typeof(T).Name + ")";
                var child = parent.Find(path);
                var component = child ? child.GetComponent<T>() : null;
                if (!component) throw new InvalidOperationException("Missing " + Control);
                return component;
            }


            internal void Build()
            {
                const string path = "FixedAspectRootCanvas/ScreenSpaceCanvas/GameOptions";
                var source = Require<FrontendOptionsMenu>(Owner.transform,path);
                template = Require<T17Button>(source.transform,"SettingsBody/ContentPC/Viewport/Content/ScreenAdjuster");
                caption = Require<T17Text>(template.transform,"Title");
                rowHeight = ((RectTransform)template.transform).rect.height;
                if (rowHeight <= 0) throw new InvalidOperationException("Invalid ScreenAdjuster row height");
                Menu = Instantiate(source,source.transform.parent,false);
                Menu.name = "OfficialLevelBrowser";
                Menu.gameObject.SetActive(false);
                var friends = source.transform.parent.Find("Friends");
                if (friends) Menu.transform.SetSiblingIndex(friends.GetSiblingIndex());

                var body = Require<RectTransform>(Menu.transform,"SettingsBody");
                Label(Require<T17Text>(body,"HeaderBacker/Header"),Words.Get(0));
                foreach (var name in new[] {"ContentConsole","Cancel","Confirm","VersionNumber"})
                {
                    var item = body.Find(name);
                    if (item) item.gameObject.SetActive(false);
                }
                kitchens = Require<T17ScrollView>(body,"ContentPC");
                Menu.m_ScrollView = kitchens;
                while (kitchens.m_ContentParent.childCount != 0)
                    DestroyImmediate(kitchens.m_ContentParent.GetChild(0).gameObject);

                // Clone the whole scroll view so each column has its own viewport,
                // scrollbar, border links and native navigation state.
                categories = Instantiate(kitchens,body,false);
                categories.name = "CampaignGroups";
                SetupView(categories,70,290,7);
                SetupView(kitchens,386,1149,8);

                Control = "FrontendOptionsMenu";
                Menu.m_bSelectTopElementOnShow = false;
                Menu.DoSingleTimeInitialize();
                AccessTools.Field(typeof(FrontendOptionsMenu),"m_SyncOptions").SetValue(Menu,new ISyncUIWithOption[0]);
                AccessTools.Field(typeof(FrontendOptionsMenu),"m_ConsoleTopSelectable").SetValue(Menu,null);
                Menu.OnShow += RootHandler("OnMenuShow");
                Menu.OnHide += RootHandler("OnMenuHide");
                Menu.OnHide += Hidden;
                Menu.NavigateOnUICancel.m_DoThisOnUICancel = new UnityEvent();
                Menu.NavigateOnUICancel.m_DoThisOnUICancel.AddListener(() => Guard(Back));

                CreateGroups();
                CreateLevels(false);
                var modeButton = MakeButton(body,"Mode",browser.CycleMode);
                Place(modeButton.transform,70,ContentTop+8*rowHeight-46,290,46);
                modeButton.navigation = new Navigation { mode = Navigation.Mode.None };
                modeTitle = Require<T17Text>(modeButton.transform,"Title");
                Configure(modeTitle,24);
                Place(modeTitle.transform,4,0,282,46);
                CreateDetails(body);
            }

            BaseMenuBehaviour.BaseMenuBehaviourEvent RootHandler(string method)
            {
                return (BaseMenuBehaviour.BaseMenuBehaviourEvent)Delegate.CreateDelegate(
                    typeof(BaseMenuBehaviour.BaseMenuBehaviourEvent), Owner,
                    AccessTools.Method(typeof(FrontendRootMenu),method));
            }

            void SetupView(T17ScrollView view,int x,int width,int visibleRows)
            {
                Control = view.name;
                view.gameObject.SetActive(true);
                view.m_ContentIsDynamic = true;
                view.m_bSelectTopElementOnShow = false;
                Place(view.transform,x,ContentTop,width,visibleRows*rowHeight);
                var divider = 1f - 26f/width;
                view.m_ViewPort.anchorMax = new Vector2(divider,1);
                ((RectTransform)view.m_VerticalScrollBar.transform).anchorMin = new Vector2(divider,0);
                // ScreenAdjuster already includes the visual gap in its artwork.
                view.m_ContentParent.GetComponent<VerticalLayoutGroup>().spacing = 0;
                view.DoSingleTimeInitialize();
            }

            void CreateDetails(Transform surface)
            {
                Control = "KitchenPreview";
                const int previewHeight = 190;
                const float scoresTop = ContentTop + previewHeight + 14;
                var frame = ImageAt(surface,"KitchenPreview",new Color(0.15f,0.32f,0.4f,.25f));
                Place(frame.transform,1560,ContentTop,300,previewHeight);
                preview = ImageAt(frame.transform,"Screenshot",Color.white);
                preview.preserveAspect = true;
                Place(preview.transform,10,8,280,previewHeight-16);
                for (int col=0; col<5; col++)
                for (int row=0; row<4; row++)
                {
                    int width = col == 0 ? 72 : 57;
                    int height = row == 0 ? 36 : 58;
                    var tile = ImageAt(surface,"Score",col == 0 || row == 0 ? Deep : Blue);
                    Place(tile.transform,1560+(col == 0 ? 0 : 72+(col-1)*57),
                        scoresTop+(row == 0 ? 0 : 36+(row-1)*58),width-1,height-1);
                    var text = cells[col,row] = Instantiate(caption,tile.transform,false);
                    Configure(text,20);
                    Place(text.transform,1,0,width-3,height-1);
                }
                note = Instantiate(caption,surface,false);
                Configure(note,19);
                Place(note.transform,1560,scoresTop+216,300,42);
            }

            void Guard(Action action)
            {
                if (!open || browser.watching || !browser.visible) return;
                try { action(); }
                catch (Exception e) { browser.PanelFailed("Event",e); }
            }

            T17Button MakeButton(Transform parent,string name, Action click)
            {
                Control = name;
                var button = Instantiate(template,parent,false);
                button.name = name;
                button.m_bShowTooltip = false;
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(() => Guard(click));
                button.SetEventSystem(Owner.CachedEventSystem);
                button.gameObject.SetActive(true);
                return button;
            }

            T17Button AddRow(T17ScrollView view,string name,string label,Action select,Action click)
            {
                var button = MakeButton(view.m_ContentParent,name,click);
                var text = Require<T17Text>(button.transform,"Title");
                Configure(text,view == kitchens ? 32 : 25);
                var area = (RectTransform)text.transform;
                area.anchorMin = Vector2.zero;
                area.anchorMax = Vector2.one;
                area.offsetMin = new Vector2(view == kitchens ? 24 : 5,0);
                area.offsetMax = new Vector2(view == kitchens ? -78 : -5,0);
                if (view == kitchens) text.alignment = TextAnchor.MiddleLeft;
                Label(text,label);
                button.OnButtonSelect += _ => Guard(select);
                button.OnButtonPointerEnter += _ => Guard(select);
                return button;
            }

            void CreateGroups()
            {
                for (int i=0;i<browser.packs.Count;i++)
                {
                    int n = i;
                    packs.Add(AddRow(categories,"Pack_"+browser.packs[n].Id,browser.packs[n].Name,
                        () => browser.groups = true, () => {
                            browser.SelectGroup(n);
                            Rebind();
                        }));
                }
            }

            void CreateLevels(bool live)
            {
                bound = browser.rows;
                boundGroup = browser.group;
                for (int i=0;i<bound.Count;i++)
                {
                    int n = i;
                    var level = bound[i];
                    var button = AddRow(kitchens,"Kitchen_"+level.Key,Title(level),
                        () => Select(n), () => { Select(n); browser.ChooseSave(); });
                    levels.Add(button);
                    var star = Instantiate(caption,button.transform,false);
                    star.name = "Favorite";
                    Configure(star,32);
                    var rect = (RectTransform)star.transform;
                    Place(rect,0,0,66,56);
                    rect.anchorMin = rect.anchorMax = new Vector2(1,.5f);
                    rect.anchoredPosition = new Vector2(-36,0);
                    Label(star,browser.ActivePins.Contains(level.Key) ? "★" : "☆");
                    star.raycastTarget = true;
                    var toggle = star.gameObject.AddComponent<Button>();
                    toggle.navigation = new Navigation { mode = Navigation.Mode.None };
                    toggle.targetGraphic = star;
                    toggle.onClick.AddListener(() => Guard(() => browser.Pin(level)));
                    if (live) kitchens.AddNewObject(button.gameObject);
                }
                for (int i=0;i<packs.Count;i++)
                    packs[i].transform.Find("Title").GetComponent<T17Text>().color =
                        i == boundGroup ? (Color)new Color32(255,231,138,255) : Color.white;
            }

            string Title(Level level)
            {
                bool locked = browser.watching ? browser.hostLocks.Contains(level.Key) : !browser.GetSlots(level.Pack).Allowed(level);
                return (browser.group == 0 ? level.Pack.Name+"   " : "")+level.Name+(locked ? "    ["+Words.Get(2)+"]" : "");
            }

            void Select(int n)
            {
                browser.groups = false;
                browser.index = n;
                LinkGroups();
            }

            void LinkGroups()
            {
                var target = levels.Count == 0 ? null : levels[browser.index];
                foreach (var group in packs)
                {
                    var nav = group.navigation;
                    nav.selectOnRight = target;
                    group.navigation = nav;
                }
            }

            void LinkColumns()
            {
                LinkGroups();
                foreach (var level in levels)
                {
                    var nav = level.navigation;
                    nav.selectOnLeft = packs[boundGroup];
                    nav.selectOnRight = null;
                    level.navigation = nav;
                }
            }

            internal void Activate()
            {
                Control = "FrontendOptionsMenu.Show";
                var user = Owner.CurrentGamepadUser;
                previousFocus = Owner.CachedEventSystem?.currentSelectedGameObject;
                categories.Show(user,null,null,false);
                if (!Menu.Show(user,Owner,Owner.gameObject,false))
                    throw new InvalidOperationException("FrontendOptionsMenu.Show failed");
                open = true;
                LinkColumns();
                Focus();
            }

            void Focus()
            {
                var b = browser;
                b.groups = levels.Count == 0;
                var target = b.groups ? packs[b.group] : levels[b.index];
                var events = Owner.CachedEventSystem;
                if (b.watching)
                {
                    // Spectators suppress local input, so the queued selection in
                    // T17EventSystem.LateUpdate would otherwise never be applied.
                    events.SetSelectedGameObject(target.gameObject,new UnityEngine.EventSystems.BaseEventData(events));
                }
                else events.SetSelectedGameObject(target.gameObject);
                if (b.group >= 7) categories.ScrollToEntry(packs[b.group].gameObject,true);
                if (levels.Count > 0)
                {
                    var first = Mathf.Clamp(b.top,0,Mathf.Max(0,levels.Count-8));
                    kitchens.ScrollToEntry(levels[first].gameObject,false);
                }
            }

            void Back()
            {
                if (browser.groups) browser.Close();
                else
                {
                    browser.groups = true;
                    Owner.CachedEventSystem.SetSelectedGameObject(packs[boundGroup].gameObject);
                }
            }

            internal void Deactivate()
            {
                if (Menu && Menu.gameObject.activeSelf) Menu.ResetAndClose();
            }

            void Hidden(BaseMenuBehaviour sender)
            {
                open = false;
                if (categories && categories.gameObject.activeSelf) categories.Hide(false);
                if (previousFocus && Owner && Owner.CachedEventSystem)
                    Owner.CachedEventSystem.SetSelectedGameObject(previousFocus);
                browser.PanelHidden();
            }

            void Rebind()
            {
                Control = "ContentPC.Rebind";
                kitchens.ClearContents();
                levels.Clear();
                CreateLevels(true);
                LayoutRebuilder.ForceRebuildLayoutImmediate(kitchens.m_ContentParent);
                kitchens.ResetPosition();
                kitchens.ResetSelection(true);
                LinkColumns();
                Focus();
            }

            internal void Refresh()
            {
                var b = browser;
                if (!open) return;
                if (bound != b.rows)
                {
                    if (!b.watching || boundGroup != b.group || !bound.SequenceEqual(b.rows)) Rebind();
                    else bound = b.rows;
                }
                if (b.watching)
                {
                    if (lastRemoteIndex != b.index || lastRemoteTop != b.top)
                    {
                        lastRemoteIndex = b.index;
                        lastRemoteTop = b.top;
                        Focus();
                        for (int i=0;i<levels.Count;i++)
                            Label(levels[i].transform.Find("Title").GetComponent<T17Text>(),Title(bound[i]));
                    }
                }
                else if (levels.Count > 0)
                    b.top = Mathf.Clamp(Mathf.RoundToInt(kitchens.m_ContentParent.anchoredPosition.y/rowHeight),0,Mathf.Max(0,levels.Count-8));
                Control = "Details";
                var current = b.Current;
                if (current != shown || Players != playerCount)
                {
                    shown = current;
                    playerCount = Players;
                    preview.sprite = current?.Preview(playerCount);
                }
                preview.enabled = preview.sprite != null;
                Control = "Scores";
                for (int col=0; col<5; col++)
                for (int row=0; row<4; row++)
                    Label(cells[col,row],b.ScoreText(current,col,row));
                Label(note,current == null ? "" : Words.Get(current.Pack.Owned ? 5 : 6));
                Control = "Actions";
                Label(modeTitle,"Y   "+Words.Get(10+(int)b.mode));
            }
        }
    }
}
