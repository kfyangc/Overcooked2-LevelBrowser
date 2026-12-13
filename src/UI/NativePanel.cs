using System;
using UnityEngine;
using UnityEngine.EventSystems;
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
            string stage = "Build";
            try
            {
                if (panel == null || !panel.Container || panel.Owner != root)
                {
                    DestroyPanel();
                    panel = new NativePanel(this);
                    panel.Build();
                }
                stage = "Activate";
                panel.Activate();
                stage = "InitialRefresh";
                panel.Refresh();
                panelError = null;
                Logger.LogInfo("[NativePanel] Opened " + Info.Metadata.Version);
            }
            catch (Exception error) { PanelFailed(stage, error); }
        }

        void DestroyPanel()
        {
            if (panel != null && panel.Container)
            {
                panel.Container.gameObject.SetActive(false);
                Destroy(panel.Container.gameObject);
            }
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
            Close();
            DestroyPanel();
        }

        void LateUpdate()
        {
            if (!visible || panel == null) return;
            try { panel.Refresh(); }
            catch (Exception error) { PanelFailed("Refresh", error); }
        }

        // Reuse the frontend graphics and controls without running the settings
        // menu's ResetOptions / SyncAllOptions / SaveOptions lifecycle.
        sealed class NativePanel
        {
            static readonly Color Blue = new Color32(90,150,188,255);
            static readonly Color Deep = new Color32(55,111,145,255);
            internal string Control = "GameOptions";
            readonly Browser browser;
            internal readonly FrontendRootMenu Owner;
            internal RectTransform Container;
            T17Button template;
            T17Text caption, heading, note;
            T17Scrollbar scroll;
            Image preview;
            Camera camera;
            BaseEventData input;
            readonly Row[] packs = new Row[7], levels = new Row[8];
            readonly Row[] actions = new Row[4];
            readonly T17Text[,] cells = new T17Text[5,4];
            Row focused;
            int focusedIndex = -1;
            Level shown;
            int playerCount;
            bool dragging;
            Vector2 previousPointer;
            GameObject legend;
            bool restoreLegend;

            internal void Activate()
            {
                focused = null;
                focusedIndex = -1;
                dragging = false;
                previousPointer = Input.mousePosition;
                restoreLegend = legend && legend.activeSelf;
                if (restoreLegend) legend.SetActive(false);
                Container.gameObject.SetActive(true);
            }

            internal void Deactivate()
            {
                if (restoreLegend && legend) legend.SetActive(true);
                restoreLegend = false;
                if (Container) Container.gameObject.SetActive(false);
            }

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
                var canvas = Require<Canvas>(Owner.transform,"FixedAspectRootCanvas/ScreenSpaceCanvas");
                legend = Require<Transform>(canvas.transform,"Legend").gameObject;
                var backdrop = Require<Image>(canvas.transform,"GameOptions");
                var options = backdrop.transform;
                var background = Require<Image>(options,"SettingsBody");
                var body = background.transform;
                template = Require<T17Button>(body,"ContentPC/Viewport/Content/ScreenAdjuster");
                caption = Require<T17Text>(template.transform,"Title");
                Control = "ScreenSpaceCanvas/GameOptions";
                camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                input = new BaseEventData(Owner.CachedEventSystem);

                var overlay = ImageAt(options.parent,"OfficialLevelBrowser",backdrop.color,backdrop);
                Container = overlay.rectTransform;
                Container.gameObject.SetActive(false);
                Container.anchorMin = Vector2.zero;
                Container.anchorMax = Vector2.one;
                Container.offsetMin = Container.offsetMax = Vector2.zero;
                var friends = options.parent.Find("Friends");
                if (friends) Container.SetSiblingIndex(friends.GetSiblingIndex());
                var surface = ImageAt(Container,"SettingsBody",background.color,background).rectTransform;
                surface.sizeDelta = ((RectTransform)body).sizeDelta;
                surface.anchoredPosition = ((RectTransform)body).anchoredPosition;
                var header = Instantiate(Require<Transform>(body,"HeaderBacker"),surface,false);
                header.gameObject.SetActive(true);
                heading = Require<T17Text>(header,"Header");
                heading.m_NonLocalizedKeyboardText = "";

                for (int i=0; i<packs.Length; i++)
                    packs[i] = ButtonAt(surface,"Group",70,210+i*68,290,56,28);
                for (int i=0; i<levels.Length; i++)
                {
                    var row = levels[i] = ButtonAt(surface,"Kitchen",386,210+i*66,1108,56,32);
                    Place(row.Title.transform,24,0,1000,56);
                    row.Title.alignment = TextAnchor.MiddleLeft;
                    row.Pin = Instantiate(caption,row.Rect,false);
                    Configure(row.Pin,32);
                    Place(row.Pin.transform,1038,0,70,56);
                }
                scroll = Instantiate(Require<T17Scrollbar>(body,"ContentPC/T17Scrollbar"),surface,false);
                scroll.onValueChanged = new Scrollbar.ScrollEvent();
                scroll.direction = Scrollbar.Direction.BottomToTop;
                scroll.navigation = new Navigation { mode = Navigation.Mode.None };
                Place(scroll.transform,1505,210,30,518);
                scroll.gameObject.SetActive(true);

                Control = "KitchenPreview";
                var frame = ImageAt(surface,"KitchenPreview",new Color(0.15f,0.32f,0.4f,.25f));
                Place(frame.transform,1560,210,300,246);
                preview = ImageAt(frame.transform,"Screenshot",Color.white);
                preview.preserveAspect = true;
                Place(preview.transform,10,8,280,230);
                for (int col=0; col<5; col++)
                for (int row=0; row<4; row++)
                {
                    int width = col == 0 ? 72 : 57;
                    int height = row == 0 ? 36 : 58;
                    var tile = ImageAt(surface,"Score",col == 0 || row == 0 ? Deep : Blue);
                    Place(tile.transform,1560+(col == 0 ? 0 : 72+(col-1)*57),
                        470+(row == 0 ? 0 : 36+(row-1)*58),width-1,height-1);
                    var text = cells[col,row] = Instantiate(caption,tile.transform,false);
                    Configure(text,20);
                    Place(text.transform,1,0,width-3,height-1);
                }
                note = Instantiate(caption,surface,false);
                Configure(note,19);
                Place(note.transform,1560,686,300,42);
                var strip = Require<Image>(legend.transform,"Background");
                var footer = ImageAt(surface,"BrowserLegend",strip.color,strip);
                Place(footer.transform,0,858,1100,62);
                actions[0] = ButtonAt(footer.transform,"Accept",110,4,220,54,28);
                actions[1] = ButtonAt(footer.transform,"Back",340,4,220,54,28);
                actions[2] = ButtonAt(footer.transform,"Favorite",570,4,430,54,28);
                for (int i=0; i<3; i++) actions[i].Button.GetComponent<Image>().enabled = false;
                actions[3] = ButtonAt(surface,"Mode",70,691,290,46,24);
            }

            sealed class Row
            {
                internal T17Button Button;
                internal RectTransform Rect;
                internal T17Text Title, Pin;
            }

            Row ButtonAt(Transform surface, string name, int x, int y, int w, int h, int size)
            {
                Control = name;
                var button = Instantiate(template,surface,false);
                button.name = name;
                button.onClick = new Button.ButtonClickedEvent();
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.m_bShowTooltip = false;
                button.SetEventSystem(Owner.CachedEventSystem);
                var title = Require<T17Text>(button.transform,"Title");
                Configure(title,size);
                Place(title.transform,8,0,w-16,h);
                button.gameObject.SetActive(true);
                return new Row { Button=button, Rect=Place(button.transform,x,y,w,h), Title=title };
            }

            static bool BindRow(Row row, int index, int count)
            {
                bool active = index >= 0 && index < count;
                if (row.Button.gameObject.activeSelf != active) row.Button.gameObject.SetActive(active);
                return active;
            }

            internal void Refresh()
            {
                var b = browser;
                Control = "HeaderBacker/Header";
                Label(heading,Words.Get(0));
                Control = "Groups";
                Row next = null;
                for (int i=0; i<packs.Length; i++)
                {
                    var row = packs[i];
                    int n = b.groupTop+i;
                    if (!BindRow(row,n,b.packs.Count)) continue;
                    Label(row.Title,b.packs[n].Name);
                    row.Title.color = n == b.group ? (Color)new Color32(255,231,138,255) : Color.white;
                    if (b.groups && n == b.cursor) next = row;
                }
                Control = "Kitchens";
                for (int i=0; i<levels.Length; i++)
                {
                    var row = levels[i];
                    int n = b.top+i;
                    if (!BindRow(row,n,b.rows.Count)) continue;
                    var level = b.rows[n];
                    bool locked = b.watching ? b.hostLocks.Contains(level.Key) : !b.GetSlots(level.Pack).Allowed(level);
                    string title = b.group == 0 ? level.Pack.Name+"   "+level.Name : level.Name;
                    Label(row.Title,locked ? title+"    ["+Words.Get(2)+"]" : title);
                    bool hover = !b.watching && RectTransformUtility.RectangleContainsScreenPoint(row.Rect,Input.mousePosition,camera);
                    Label(row.Pin,b.ActivePins.Contains(level.Key) ? "★" : n == b.index || hover ? "☆" : "");
                    if (!b.groups && n == b.index) next = row;
                }
                // At the end of a page the same button is rebound to a different level.
                int selected = b.groups ? b.cursor : b.index;
                if (next != focused || selected != focusedIndex)
                {
                    if (focused != null) focused.Button.OnDeselect(input);
                    focused = next;
                    focusedIndex = selected;
                    if (next != null) next.Button.OnSelect(input);
                }
                Control = "ContentPC/T17Scrollbar";
                int count = b.rows.Count;
                scroll.size = Mathf.Min(1,8f/Mathf.Max(1,count));
                scroll.value = count <= 8 ? 1 : 1-b.top/(float)(count-8);
                Control = "KitchenPreview";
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
                Label(actions[0].Title,"A   "+Words.Get(7));
                Label(actions[1].Title,"B   "+Words.Get(8));
                Label(actions[2].Title,"X   "+Words.Get(9));
                Label(actions[3].Title,"Y   "+Words.Get(10+(int)b.mode));
            }

            internal void Submit()
            {
                if (focused != null && focused.Button.isActiveAndEnabled) focused.Button.OnSubmit(input);
                browser.Accept();
            }

            // The browser suppresses the root event system while open. Route only
            // hits on our own controls so the underlying story menu never submits.
            internal bool Pointer()
            {
                Control = "Pointer";
                var b = browser;
                Vector2 point = Input.mousePosition;
                bool moved = point != previousPointer;
                previousPointer = point;
                bool click = Input.GetMouseButtonDown(0);
                var track = (RectTransform)scroll.transform;
                if (click) dragging = RectTransformUtility.RectangleContainsScreenPoint(track,point,camera);
                if (!Input.GetMouseButton(0)) dragging = false;
                if (dragging)
                {
                    Vector2 local;
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(track,point,camera,out local))
                        b.ScrollLevels(Mathf.RoundToInt((.5f-local.y/track.rect.height)*b.rows.Count-4));
                    return true;
                }
                float wheel = Input.mouseScrollDelta.y;
                if (wheel != 0)
                {
                    int step = wheel > 0 ? -1 : 1;
                    Vector2 local;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(packs[0].Rect,point,camera,out local);
                    if (local.x < packs[0].Rect.rect.xMax)
                        ListNavigation.Position(b.packs.Count,7,true,b.groupTop+step,ref b.groupTop,ref b.cursor);
                    else b.ScrollLevels(b.top+step);
                }
                if (!ListNavigation.PointerChanged(moved,click,wheel)) return false;
                for (int i=0; i<packs.Length; i++)
                {
                    if (!Contains(packs[i],point) || b.groupTop+i >= b.packs.Count) continue;
                    b.groups = true;
                    b.cursor = b.groupTop+i;
                    if (click)
                    {
                        packs[i].Button.OnSubmit(input);
                        b.SelectGroup(b.cursor);
                    }
                    return click;
                }
                for (int i=0; i<levels.Length; i++)
                {
                    var row = levels[i];
                    if (!Contains(row,point)) continue;
                    int n = b.top+i;
                    if (n >= b.rows.Count) continue;
                    b.groups = false;
                    b.index = n;
                    if (!click) return false;
                    row.Button.OnSubmit(input);
                    if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)row.Pin.transform,point,camera))
                        b.Pin(b.rows[n]);
                    else b.Accept();
                    return true;
                }
                if (!click) return false;
                if (Hit(actions[0],point)) b.Accept();
                else if (Hit(actions[1],point)) b.Back();
                else if (Hit(actions[2],point)) b.Pin(b.Current);
                else if (Hit(actions[3],point)) b.CycleMode();
                return true;
            }

            bool Contains(Row row, Vector2 point)
            {
                return row.Button.isActiveAndEnabled && RectTransformUtility.RectangleContainsScreenPoint(row.Rect,point,camera);
            }

            bool Hit(Row row, Vector2 point)
            {
                if (!Contains(row,point)) return false;
                row.Button.OnSubmit(input);
                return true;
            }
        }
    }
}
