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
            if (panel != null && panel.Menu && !panel.canvas) Destroy(panel.Menu.gameObject);
            if (panel!=null && panel.canvas) Destroy(panel.canvas.gameObject);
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
                if (!b.watching && !b.mapLaunching) b.panel.Menu.InvokeNavigateOnUICancel();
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
            readonly BaseMenuBehaviour Owner;
            internal Transform canvas;
            internal FrontendOptionsMenu Menu;
            internal string Control = "GameOptions";
            T17ScrollView kitchens;
            T17Button template;
            const float Pitch = 164f;
            T17Text caption, note, modeTitle, slotTitle, heading, enterTitle;
            int drawnRevision, shownRevision=-1, shownPlayers;
            readonly T17Text[,] cells = new T17Text[5,5];
            readonly Image[,] tiles = new Image[5,5];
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
                Owner = owner.Owner;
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
                var source = browser.mapRoot ? browser.mapTemplate : Require<FrontendOptionsMenu>(Owner.transform,path);
                if (!browser.mapRoot) browser.CacheTemplate(source);
                else canvas=browser.MapCanvas();
                template = Require<T17Button>(source.transform,"SettingsBody/ContentPC/Viewport/Content/ScreenAdjuster");
                caption = Require<T17Text>(template.transform,"Title");
                Menu = Instantiate(source,canvas?canvas:source.transform.parent,false);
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

                SetupView(kitchens);
                Control = "FrontendOptionsMenu";
                Menu.m_bSelectTopElementOnShow = false;
                Menu.DoSingleTimeInitialize();
                AccessTools.Field(typeof(FrontendOptionsMenu),"m_SyncOptions").SetValue(Menu,new ISyncUIWithOption[0]);
                AccessTools.Field(typeof(FrontendOptionsMenu),"m_ConsoleTopSelectable").SetValue(Menu,null);
                Menu.OnShow += RootHandler("OnMenuShow");
                Menu.OnHide += RootHandler("OnMenuHide");
                Menu.OnHide += Hidden;
                Menu.m_bShouldBlockParentCancelHandler=true;
                Menu.NavigateOnUICancel.m_DoThisOnUICancel = new UnityEvent();
                Menu.NavigateOnUICancel.m_DoThisOnUICancel.AddListener(() => Guard(browser.Close));

                CreateGroups(body);
                CreateLevels(false);
                CreateDetails(body);
            }

            BaseMenuBehaviour.BaseMenuBehaviourEvent RootHandler(string method)
            {
                return (BaseMenuBehaviour.BaseMenuBehaviourEvent)Delegate.CreateDelegate(
                    typeof(BaseMenuBehaviour.BaseMenuBehaviourEvent), Owner,
                    AccessTools.Method(Owner.GetType(),method));
            }

            void SetupView(T17ScrollView view)
            {
                Control = view.name;
                view.gameObject.SetActive(true);
                view.m_ContentIsDynamic = true;
                view.m_bSelectTopElementOnShow = false;
                Place(view.transform,62,214,1324,VisibleRows*Pitch-6);
                float divider = 1f - 28f/1324;
                view.m_ViewPort.anchorMax = new Vector2(divider,1);
                ((RectTransform)view.m_VerticalScrollBar.transform).anchorMin = new Vector2(divider,0);
                var content = view.m_ContentParent;
                DestroyImmediate(content.GetComponent<VerticalLayoutGroup>());
                var grid = content.gameObject.AddComponent<T17GridLayoutGroup>();
                grid.ourPadding = new RectOffset();
                grid.constraint = T17GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = grid.m_CellCountX = Columns;
                grid.cellSize = new Vector2(316,Pitch-6);
                grid.spacing = new Vector2(9,6);
                grid.scalingFactor = Vector2.one;
                var fit = content.GetComponent<ContentSizeFitter>() ?? content.gameObject.AddComponent<ContentSizeFitter>();
                fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                view.DoSingleTimeInitialize();
            }

            T17Text TextAt(Transform parent,float x,float y,float width,float height,int size,string value="")
            {
                var text = Instantiate(caption,parent,false);
                Configure(text,size);
                Place(text.transform,x,y,width,height);
                Label(text,value);
                return text;
            }

            T17Text ActionButton(Transform surface,string name,float x,float y,float width,Action click)
            {
                var button = MakeButton(surface,name,click);
                Place(button.transform,x,y,width,55);
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                var title = Require<T17Text>(button.transform,"Title");
                Configure(title,25);
                Place(title.transform,4,0,width-8,55);
                return title;
            }

            void CreateDetails(Transform surface)
            {
                Control = "Scores";
                const int left=1410;
                var frame = ImageAt(surface,"PlayerProgress",new Color(.14f,.4f,.56f,.4f));
                Place(frame.transform,left,214,450,486);
                heading = TextAt(surface,left+10,222,430,44,32);
                note = TextAt(surface,left+6,267,438,52,21);
                for (int col=0; col<5; col++)
                for (int row=0; row<5; row++)
                {
                    int width = col == 0 ? 98 : 84;
                    int height = row == 0 ? 40 : 62;
                    var tile = tiles[col,row] = ImageAt(surface,"Score",Deep);
                    Place(tile.transform,left+8+(col == 0 ? 0 : 98+(col-1)*84),
                        322+(row == 0 ? 0 : 40+(row-1)*62),width-2,height-2);
                    cells[col,row] = TextAt(tile.transform,1,0,width-4,height-2,23);
                }
                enterTitle = ActionButton(surface,"Enter",left+12,630,426,browser.ChooseSave);
                slotTitle = ActionButton(surface,"PreviewSlot",1120,63,440,browser.NextSlot);
                modeTitle = ActionButton(surface,"Mode",1570,63,286,browser.CycleMode);
            }

            void Guard(Action action)
            {
                if (!open || browser.watching || browser.mapLaunching || !browser.visible) return;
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

            void CreateGroups(Transform body)
            {
                float width = 1800f / browser.packs.Count;
                for (int i=0;i<browser.packs.Count;i++)
                {
                    int n=i;
                    var tab=MakeButton(body,"Pack_"+browser.packs[n].Id,()=>browser.SelectGroup(n));
                    packs.Add(tab);
                    Place(tab.transform,60+width*i,151,width-4,56);
                    var title=Require<T17Text>(tab.transform,"Title");
                    Configure(title,25);
                    Place(title.transform,6,0,width-16,56);
                    Label(title,browser.packs[i].Name);
                }
            }

            sealed class Tile
            {
                internal Image photo, shade;
                internal T17Text badge, stars, pin;
            }
            readonly List<Tile> cards = new List<Tile>();

            void CreateLevels(bool live)
            {
                bound = browser.rows;
                boundGroup = browser.group;
                cards.Clear();
                for (int i=0;i<bound.Count;i++)
                {
                    int n=i;
                    var level=bound[i];
                    var button=MakeButton(kitchens.m_ContentParent,"Kitchen_"+level.Key,()=>{
                        Select(n);
                        browser.ChooseSave();
                    });
                    button.OnButtonSelect += _ => Guard(()=>Select(n));
                    button.OnButtonPointerEnter += _ => Guard(()=>Select(n));
                    levels.Add(button);
                    var title=Require<T17Text>(button.transform,"Title");
                    Configure(title,25);
                    Place(title.transform,11,111,150,34);
                    title.alignment=TextAnchor.MiddleLeft;
                    Label(title,(boundGroup==0?level.Pack.Name+" ":"")+level.Name);
                    var card=new Tile();
                    cards.Add(card);
                    card.photo=ImageAt(button.transform,"Kitchen",Color.white);
                    card.photo.preserveAspect=true;
                    card.photo.raycastTarget=false;
                    Place(card.photo.transform,6,11,304,100);
                    card.shade=ImageAt(button.transform,"Locked",new Color(.05f,.16f,.24f,.67f));
                    card.shade.raycastTarget=false;
                    Place(card.shade.transform,6,11,304,100);
                    card.badge=TextAt(button.transform,13,28,290,64,30);
                    card.stars=TextAt(button.transform,164,111,140,34,24);
                    card.stars.color=new Color32(255,230,113,255);
                    card.pin=TextAt(button.transform,267,9,45,45,33);
                    card.pin.raycastTarget=true;
                    var toggle=card.pin.gameObject.AddComponent<Button>();
                    toggle.navigation=new Navigation { mode=Navigation.Mode.None };
                    toggle.targetGraphic=card.pin;
                    toggle.onClick.AddListener(()=>Guard(()=>browser.Pin(level)));
                    if (live) kitchens.AddNewObject(button.gameObject);
                }
                UpdateCards();
            }

            void UpdateCards()
            {
                playerCount=Players;
                drawnRevision=browser.revision;
                for (int i=0;i<cards.Count;i++)
                {
                    var level=bound[i];
                    var state=browser.Card(level);
                    var card=cards[i];
                    bool hidden=level.Scene.IsHidden && state.Locked;
                    card.photo.sprite=hidden?null:level.Preview(playerCount);
                    card.photo.enabled=card.photo.sprite!=null;
                    card.shade.enabled=state.Locked;
                    Label(card.badge,hidden?"?":state.Badge(level));
                    Label(card.pin,browser.ActivePins.Contains(level.Key)?"★":"☆");
                    Label(card.stars,new string('★',state.Stars)+new string('☆',4-state.Stars));
                }
                for (int i=0;i<packs.Count;i++)
                    packs[i].transform.Find("Title").GetComponent<T17Text>().color =
                        i==boundGroup ? (Color)new Color32(255,231,138,255) : Color.white;
            }

            void Select(int n)
            {
                if (bound!=browser.rows) return;
                browser.index=n;
                LinkTabs();
            }

            void LinkTabs()
            {
                for (int i=0;i<packs.Count;i++)
                    packs[i].navigation=new Navigation {
                        mode=Navigation.Mode.Explicit,
                        selectOnLeft=i>0?packs[i-1]:null,
                        selectOnRight=i+1<packs.Count?packs[i+1]:null,
                        selectOnDown=levels.Count==0?null:levels[browser.index]
                    };
            }

            void LinkColumns()
            {
                LinkTabs();
                for(int i=0;i<levels.Count;i++)
                    levels[i].navigation=new Navigation {
                        mode=Navigation.Mode.Explicit,
                        selectOnUp=i>=Columns?levels[i-Columns]:packs[browser.group],
                        selectOnDown=i+Columns<levels.Count?levels[i+Columns]:null,
                        selectOnLeft=i%Columns>0?levels[i-1]:null,
                        selectOnRight=i%Columns<Columns-1 && i+1<levels.Count?levels[i+1]:null
                    };
            }

            internal void Activate()
            {
                Control = "FrontendOptionsMenu.Show";
                var user = Owner.CurrentGamepadUser;
                previousFocus = Owner.CachedEventSystem?.currentSelectedGameObject;
                if (!Menu.Show(user,Owner,Owner.gameObject,false))
                    throw new InvalidOperationException("FrontendOptionsMenu.Show failed");
                open = true;
                LinkColumns();
                Focus();
            }

            void Focus()
            {
                var b = browser;
                var target = levels.Count == 0 ? packs[b.group] : levels[b.index];
                var events = Owner.CachedEventSystem;
                if (b.watching)
                {
                    // Spectators suppress local input, so the queued selection in
                    // T17EventSystem.LateUpdate would otherwise never be applied.
                    events.SetSelectedGameObject(target.gameObject,new UnityEngine.EventSystems.BaseEventData(events));
                }
                else events.SetSelectedGameObject(target.gameObject);
                if (levels.Count > 0)
                {
                    var first = Mathf.Clamp(b.top,0,b.LastTop)*Columns;
                    kitchens.ScrollToEntry(levels[first].gameObject,false);
                }
            }

            internal void Deactivate()
            {
                if (Menu && Menu.gameObject.activeSelf) Menu.ResetAndClose();
                if (canvas) canvas.gameObject.SetActive(false);
            }

            void Hidden(BaseMenuBehaviour sender)
            {
                open = false;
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
                if (drawnRevision!=b.revision || playerCount!=Players) UpdateCards();
                if (b.watching)
                {
                    if (lastRemoteIndex!=b.index || lastRemoteTop!=b.top)
                    {
                        lastRemoteIndex=b.index;
                        lastRemoteTop=b.top;
                        Focus();
                    }
                }
                else if (levels.Count>0)
                    b.top=Mathf.Clamp(Mathf.RoundToInt(kitchens.m_ContentParent.anchoredPosition.y/Pitch),0,b.LastTop);
                Control="Details";
                var current=b.Current;
                var state=current==null?default(CardState):b.Card(current);
                if (shown!=current || shownRevision!=drawnRevision || shownPlayers!=playerCount)
                {
                    shown=current;
                    shownRevision=drawnRevision;
                    shownPlayers=playerCount;
                    Label(heading,current==null?Words.Get(1):current.Pack.Name+"  "+current.Name);
                    Label(note,current==null?"":state.Locked?Hint(current,state):Words.Get(5));
                    int remembered;
                    bool active=current!=null && !b.watching && b.confirmedSlots.TryGetValue(current.Pack.Id,out remembered) && remembered==state.Slot;
                    Label(slotTitle,current==null?"":"S   "+Words.Get(active?13:16)+"  "+Words.Get(4)+" "+(state.Slot+1)+"    ★ "+state.Total);
                    Label(enterTitle,current==null?"":state.Locked?Words.Get(2):Words.Get(7));
                }
                for (int col=0;col<5;col++)
                for (int row=0;row<5;row++)
                {
                    tiles[col,row].color=row==0||col==0?Deep:row==state.Slot+1?
                        (Color)new Color32(49,139,149,255):Blue;
                    Label(cells[col,row],b.ScoreText(current,col,row));
                }
                Label(modeTitle,"Y   "+Words.Get(10+(int)b.mode));
            }
        }
    }
}
