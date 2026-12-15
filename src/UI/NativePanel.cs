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
                Logger.LogInfo("[NativePanel] Opened " + Info.Metadata.Version +
                    " surface=" + (mapRoot ? "map" : "frontend") + " watching=" + watching);
            }
            catch (Exception error) { PanelFailed("Open",error); }
        }

        void DestroyPanel()
        {
            panel?.CancelPreview();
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

        sealed partial class NativePanel
        {
            static readonly Color Ink=Rgb(0x144565), Deep=Rgb(0x216e98), Ice=Rgb(0xeefaff);
            static readonly Color Amber=Rgb(0xff9b33), Rust=Rgb(0xcc661d);
            static Color Rgb(int hex) => new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,255);
            const float Pitch=235, CardWidth=310, CardHeight=219, WallTop=228;
            const float Left=84, Right=1836, Aside=1414, AsideWidth=Right-Aside;
            const float PhotoWidth=CardWidth-16, PhotoHeight=170;
            const float GridWidth=4*CardWidth+3*16, WallHeight=VisibleRows*Pitch-16;
            readonly List<PanelGraphic> tabs=new List<PanelGraphic>();
            readonly List<T17Text> tabTitles=new List<T17Text>();
            PanelGraphic enterFace;
            int highlighted=-1;

            static PanelGraphic Box(Transform parent,string name,float x,float y,float w,float h,float radius,
                Color top,Color? bottom=null,PanelGraphic.Shape shape=PanelGraphic.Shape.Box)
            {
                var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(PanelGraphic));
                go.layer=parent.gameObject.layer;
                go.transform.SetParent(parent,false);
                Place(go.transform,x,y,w,h);
                var graphic=go.GetComponent<PanelGraphic>();
                graphic.raycastTarget=false;
                graphic.radius=radius;
                graphic.shape=shape;
                graphic.Fill(top,bottom??top);
                return graphic;
            }

            static PanelGraphic Face(T17Button button,float w,float h,float radius,Color top,Color bottom,Color depth)
            {
                var shadow=Box(button.transform,"Depth",0,5,w,h,radius,depth);
                shadow.transform.SetAsFirstSibling();
                var face=Box(button.transform,"Face",0,0,w,h,radius,top,bottom);
                face.transform.SetSiblingIndex(1);
                face.raycastTarget=true;
                button.targetGraphic=face;
                return face;
            }

            RectTransform CreateBoard(RectTransform body)
            {
                body.GetComponent<Image>().enabled=false;
                body.Find("HeaderBacker").gameObject.SetActive(false);
                var stage=new GameObject("CardBoard",typeof(RectTransform));
                stage.layer=body.gameObject.layer;
                var board=(RectTransform)stage.transform;
                board.SetParent(Menu.transform,false);
                board.anchorMin=board.anchorMax=board.pivot=new Vector2(.5f,.5f);
                board.sizeDelta=new Vector2(1920,1080);
                board.anchoredPosition=Vector2.zero;
                Box(board,"Backdrop",-1600,-800,5120,2680,0,Rgb(0x318f93),Rgb(0x00112d)).raycastTarget=true;
                Box(board,"Depth",48,68,1824,888,36,Rgb(0x092e45));
                Box(board,"Rim",48,56,1824,888,36,Rgb(0xf3fdff));
                Box(board,"Panel",55,63,1810,874,30,Rgb(0xe6f8ff),Rgb(0x90cde9));
                float bannerWidth=Words.Get(0).Length<=6?436:560;
                var banner=Box(board,"Banner",30,31,bannerWidth,100,22,Rgb(0x48d0e1),Rgb(0x2099be));
                var lip=Box(board,"BannerDepth",30,38,bannerWidth,100,22,Deep);
                lip.transform.SetSiblingIndex(banner.transform.GetSiblingIndex());
                banner.transform.localRotation=lip.transform.localRotation=Quaternion.Euler(0,0,1);
                var t=banner.transform;
                Box(t,"Hat",48,45,50,32,6,Color.white);
                Box(t,"Hat",33,29,39,39,20,Color.white);
                Box(t,"Hat",50,16,46,47,23,Color.white);
                Box(t,"Hat",74,29,39,39,20,Color.white);
                Box(t,"Seam",48,65,50,4,2,Rgb(0x35acca));
                var title=TextAt(t,136,4,bannerWidth-166,90,52,HasDiy?DiyLibrary.Local("厨房速选","Kitchens"):Words.Get(0));
                title.alignment=TextAnchor.MiddleLeft;
                title.color=Color.white;
                shortcut=TextAt(board,1060,975,776,51,25,"LB / RB    DLC       F / X    "+Words.Get(1));
                shortcut.alignment=TextAnchor.MiddleRight;
                shortcut.color=Ice;
                return board;
            }

            readonly Browser browser;
            readonly BaseMenuBehaviour Owner;
            internal Transform canvas;
            internal FrontendOptionsMenu Menu;
            internal string Control = "GameOptions";
            T17ScrollView kitchens;
            T17Button template;
            T17Text caption, note, modeTitle, slotTitle, heading, enterTitle;
            int drawnRevision, shownRevision=-1, shownPlayers;
            readonly T17Text[,] cells = new T17Text[5,5];
            readonly PanelGraphic[,] tiles = new PanelGraphic[5,5];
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
                text.color=Ink;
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


            FrontendOptionsMenu CloneMapMenu(FrontendOptionsMenu source)
            {
                // The map has its own canvas. The cached template's parent and
                // the frontend Friends overlay have no role in this hierarchy.
                Control = "MapCanvas/Clone GameOptions";
                if (!canvas) throw new InvalidOperationException("Missing map canvas");
                var clone = Instantiate(source.gameObject,canvas,false);
                if (!clone) throw new InvalidOperationException("Could not clone cached GameOptions");
                Control = "MapCanvas/GameOptions (FrontendOptionsMenu)";
                var menu = clone.GetComponent<FrontendOptionsMenu>();
                if (!menu) throw new InvalidOperationException("Missing " + Control);

                // The original adjuster is a sibling in StartScreen, outside
                // the cached hierarchy. Update reads its object's active state
                // and Hide reads enabled even when calibration was never opened.
                Control = "MapCanvas/GameOptions/SafeAreaAdjuster";
                var area = new GameObject("SafeAreaAdjuster",typeof(RectTransform));
                area.SetActive(false);
                area.transform.SetParent(clone.transform,false);
                var adjuster = area.AddComponent<SafeAreaAdjuster>();
                adjuster.enabled = false;
                AccessTools.Field(typeof(FrontendOptionsMenu),"m_SafeAreaAdjuster").SetValue(menu,adjuster);
                return menu;
            }

            FrontendOptionsMenu CloneFrontendMenu(FrontendOptionsMenu source)
            {
                Control = "ScreenSpaceCanvas/Clone GameOptions";
                var parent = source.transform.parent;
                if (!parent) throw new InvalidOperationException("Missing frontend canvas");
                var menu = Instantiate(source,parent,false);
                if (!menu) throw new InvalidOperationException("Could not clone frontend GameOptions");
                Control = "ScreenSpaceCanvas/Friends";
                var friends = parent.Find("Friends");
                if (friends) menu.transform.SetSiblingIndex(friends.GetSiblingIndex());
                return menu;
            }

            internal void Build()
            {
                Control = browser.mapRoot ? "MapCanvas/GameOptions" : "FrontendRootMenu/registered GameOptions";
                var source = browser.mapRoot ? browser.mapTemplate : browser.FrontendOptions();
                if (browser.mapRoot) canvas=browser.MapCanvas();
                template = Require<T17Button>(source.transform,"SettingsBody/ContentPC/Viewport/Content/ScreenAdjuster");
                caption = Require<T17Text>(template.transform,"Title");
                Menu = browser.mapRoot ? CloneMapMenu(source) : CloneFrontendMenu(source);
                Control = "OfficialLevelBrowser/Initialize";
                Menu.name = "OfficialLevelBrowser";
                Menu.gameObject.SetActive(false);

                var body = Require<RectTransform>(Menu.transform,"SettingsBody");
                Control="CardBoard";
                var board=CreateBoard(body);
                foreach (var name in new[] {"ContentConsole","Cancel","Confirm","VersionNumber"})
                {
                    var item = body.Find(name);
                    if (item) item.gameObject.SetActive(false);
                }
                kitchens = Require<T17ScrollView>(body,"ContentPC");
                kitchens.transform.SetParent(board,false);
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
                Menu.NavigateOnUICancel.m_DoThisOnUICancel.AddListener(() => Guard(Back));

                CreateGroups(board);
                CreateLevels(false);
                CreateDetails(board);
                if (HasDiy) CreateSources(board);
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
                const float width=GridWidth+29;
                Place(view.transform,Left,WallTop,width,WallHeight+6);
                view.m_ViewPort.anchorMax=new Vector2(GridWidth/width,1);
                var bar=view.m_VerticalScrollBar;
                ((RectTransform)bar.transform).anchorMin=new Vector2((GridWidth+12)/width,0);
                bar.GetComponent<Image>().color=Rgb(0x98cfe5);
                bar.transition=Selectable.Transition.None;
                // The prefab references the handle rect, not a target graphic.
                var handle=bar.handleRect.GetComponent<Image>();
                handle.color=Deep;
                bar.targetGraphic=handle;
                var content = view.m_ContentParent;
                DestroyImmediate(content.GetComponent<VerticalLayoutGroup>());
                var grid = content.gameObject.AddComponent<T17GridLayoutGroup>();
                grid.ourPadding = new RectOffset();
                grid.constraint = T17GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = grid.m_CellCountX = Columns;
                grid.cellSize = new Vector2(CardWidth,CardHeight);
                grid.spacing = new Vector2(16,Pitch-CardHeight);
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

            T17Text ActionButton(Transform surface,string name,float x,float y,float width,Action click,bool primary=false)
            {
                var button=MakeButton(surface,name,click);
                float h=primary?72:57;
                Place(button.transform,x,y,width,h);
                button.navigation=new Navigation { mode=Navigation.Mode.None };
                var face=primary
                    ? Face(button,width,h,17,Rgb(0xffb745),Amber,Rust)
                    : Face(button,width,h,28,Rgb(0x358cb3),Deep,Rgb(0x17557d));
                if (primary) enterFace=face;
                button.OnButtonPointerEnter+=_=>face.canvasRenderer.SetColor(new Color(.87f,.94f,1f));
                button.OnButtonPointerExit+=_=>face.canvasRenderer.SetColor(Color.white);
                var title=Require<T17Text>(button.transform,"Title");
                Configure(title,primary?32:25);
                title.color=Color.white;
                Place(title.transform,12,0,width-24,h);
                return title;
            }

            readonly T17Text[,] medalLabels=new T17Text[5,5];

            void CreateDetails(Transform surface)
            {
                Control="Scores";
                Box(surface,"Depth",Aside,WallTop+6,AsideWidth,WallHeight,23,Rgb(0x6eaacc));
                var frame=Box(surface,"PlayerProgress",Aside,WallTop,AsideWidth,WallHeight,23,Color.white,Ice);
                var t=frame.transform;
                heading=TextAt(t,20,16,AsideWidth-40,60,36);
                heading.alignment=TextAnchor.MiddleLeft;
                note=TextAt(t,20,79,AsideWidth-40,62,22);
                note.alignment=TextAnchor.MiddleLeft;
                note.color=Rgb(0x427892);
                Box(t,"Divider",20,151,AsideWidth-40,2,1,Rgb(0xcde7f1));
                for (int col=0;col<5;col++)
                for (int row=0;row<5;row++)
                {
                    float w=col==0?88:75;
                    float h=row==0?42:row==4?42:72;
                    bool header=col==0||row==0;
                    var tile=tiles[col,row]=Box(t,"Score",17+(col==0?0:88+(col-1)*75),
                        164+(row==0?0:42+(row-1)*72),w-4,h-4,8,Deep);
                    var cell=cells[col,row]=TextAt(tile.transform,2,0,w-8,h-4,header?22:24);
                    if (header) cell.color=Color.white;
                    else if (row<4)
                    {
                        var medal=medalLabels[col,row]=TextAt(tile.transform,1,37,w-6,26,16);
                        medal.color=Rgb(0xe39813);
                    }
                }
                CreateSaveStrip(t);
                enterTitle=ActionButton(t,"Enter",20,WallHeight-101,AsideWidth-40,Confirm,true);
                var hostSlot=Box(surface,"HostSlot",1120,77,424,57,28,Deep);
                slotTitle=TextAt(hostSlot.transform,10,0,404,57,25);
                slotTitle.color=Color.white;
                modeTitle=ActionButton(surface,"Mode",1562,77,274,browser.CycleMode);
            }

            void ShowScores(Level level)
            {
                bool diy=level?.IsDiy==true;
                var shared=diy?library.SharedScores(level.DiySet,level.Kitchen):null;
                for(int col=0;col<5;col++)
                for(int row=0;row<5;row++)
                {
                    var tile=tiles[col,row];
                    bool show=!diy||row<4;
                    if (tile.gameObject.activeSelf!=show) tile.gameObject.SetActive(show);
                    if (!show) continue;
                    if (row==0||col==0||row==4||level==null)
                    {
                        var fill=row==0||col==0?Deep:row==4?Rgb(0xc9f1e6):Rgb(0xdceff9);
                        tile.Fill(fill,fill);
                    }
                    var text=cells[col,row];
                    if (row==0) Label(text,col==0?Words.Get(3):col+"P");
                    else if (col==0) Label(text,row==4?Words.Get(13):Words.Get(4)+" "+row);
                    else if (row==4) Label(text,level==null?"—":CurrentScore(level,col-1));
                    else
                    {
                        bool empty=level!=null&&LocalColumn(col-1)&&browser.Empty(level,row-1);
                        var score=level==null||empty?null:browser.ScoreAt(level,col-1,row-1,shared);
                        Label(text,empty?DiyLibrary.Local("空档","Empty"):score?.Points??"—");
                        var medals=medalLabels[col,row];
                        string stars=score?.Medals??"";
                        if (stars!=medals.text || resetMedals)
                        {
                            Label(medals,stars);
                            Place(text.transform,2,stars.Length==0?0:3,67,stars.Length==0?68:34);
                        }
                    }
                }
                resetMedals=false;
            }

            void Guard(Action action)
            {
                if (!open || browser.watching || browser.mapLaunching || !browser.visible) return;
                if (browser.Frozen && action!=Back && !(browser.exiting && action==Confirm)) return;
                try { action(); }
                catch (Exception e) { browser.PanelFailed("Event",e); }
            }

            T17Button MakeButton(Transform parent,string name, Action click)
            {
                Control = name;
                var button = Instantiate(template,parent,false);
                button.name = name;
                // Replace the settings row artwork while keeping T17 input and audio.
                button.transition=Selectable.Transition.None;
                var animator=button.GetComponent<Animator>();
                if (animator) animator.enabled=false;
                button.GetComponent<Image>().enabled=false;
                button.m_bShowTooltip = false;
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(() => Guard(click));
                button.SetEventSystem(Owner.CachedEventSystem);
                button.gameObject.SetActive(true);
                return button;
            }

            void CreateGroups(Transform body)
            {
                int first=HasDiy?1:0;
                float width=(Right-Left+10)/(browser.packs.Count-first);
                for (int i=0;i<browser.packs.Count;i++)
                {
                    int n=i;
                    var tab=MakeButton(body,"Pack_"+browser.packs[n].Id,()=>Official(n));
                    packs.Add(tab);
                    bool header=i<first;
                    float w=header?156:width-10;
                    Place(tab.transform,header?597:Left+width*(i-first),header?77:155,w,54);
                    var face=Face(tab,w,54,header?27:13,Ice,Ice,Rgb(0x84bdd6));
                    tabs.Add(face);
                    var title=Require<T17Text>(tab.transform,"Title");
                    Configure(title,24);
                    title.horizontalOverflow=HorizontalWrapMode.Wrap;
                    Place(title.transform,6,2,w-12,50);
                    Label(title,browser.packs[i].Name);
                    tabTitles.Add(title);
                    tab.OnButtonSelect+=_=>PaintTab(n,true);
                    tab.OnButtonDeselect+=_=>PaintTab(n,false);
                    tab.OnButtonPointerEnter+=_=>PaintTab(n,true);
                    tab.OnButtonPointerExit+=_=>PaintTab(n,false);
                }
            }

            void PaintTab(int i,bool hover)
            {
                bool active=!Diy && i==boundGroup;
                tabs[i].Fill(hover?Amber:active?Rgb(0x3188b0):Rgb(0xb9e4f4),
                    hover?Rgb(0xf88329):active?Deep:Rgb(0xa5d8ed));
                tabTitles[i].color=active||hover?Color.white:Ink;
            }

            sealed class Tile
            {
                internal PanelGraphic photo, shade, face, heart, availability;
                internal T17Text badge,title;
                internal PanelGraphic[] stars=new PanelGraphic[4];
                internal int rating;

                internal void Highlight(bool active)
                {
                    face.Fill(active?Rgb(0xffb841):Color.white,active?Rgb(0xff872a):Ice);
                    title.color=active?Color.white:Ink;
                    for (int i=0;i<4;i++)
                    {
                        bool lit=i<rating;
                        stars[i].Fill(lit?Rgb(0xffed6a):active?Rgb(0xffb563):Rgb(0xc5dce8),
                            lit?Rgb(0xffb119):active?Rgb(0xd56e22):Rgb(0x9fc2d8));
                    }
                }
            }
            readonly List<Tile> cards=new List<Tile>();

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
                        if (bound!=browser.rows||Diy) return;
                        Select(n);
                        Confirm();
                    });
                    button.OnButtonSelect += _ => Guard(()=>Select(n));
                    button.OnButtonPointerEnter += _ => Guard(()=>Select(n));
                    levels.Add(button);
                    var card=new Tile();
                    cards.Add(card);
                    card.face=Face(button,CardWidth,CardHeight,18,Color.white,Ice,Rgb(0x68a4c4));
                    var title=card.title=Require<T17Text>(button.transform,"Title");
                    Configure(title,28);
                    Place(title.transform,15,178,153,40);
                    title.alignment=TextAnchor.MiddleLeft;
                    Label(title,level.Name);
                    card.photo=Box(button.transform,"Kitchen",8,8,PhotoWidth,PhotoHeight,12,Color.white);
                    card.shade=Box(button.transform,"Locked",8,8,PhotoWidth,PhotoHeight,12,
                        new Color(.03f,.24f,.35f,.48f),new Color(.02f,.16f,.25f,.83f));
                    if (level.IsDiy)
                    {
                        card.availability=Box(button.transform,"Availability",15,133,178,36,10,Ice);
                        card.badge=TextAt(card.availability.transform,5,0,168,36,20);
                        checkReportsAt=0;
                    }
                    else card.badge=TextAt(button.transform,15,52,280,80,32);
                    card.badge.color=Color.white;
                    for (int j=0;j<4;j++)
                    {
                        float x=174+31*j;
                        Box(button.transform,"StarDepth",x,186,28,28,0,new Color(.42f,.29f,.1f,.26f),null,PanelGraphic.Shape.Star);
                        card.stars[j]=Box(button.transform,"Star",x,184,28,28,0,Ice,null,PanelGraphic.Shape.Star);
                    }
                    if (boundGroup==0) OriginBadge(button.transform,level);
                    card.heart=CreateHeart(button.transform,()=>browser.Pin(level));
                    if (live) kitchens.AddNewObject(button.gameObject);
                }
                UpdateCards();
            }

            void UpdateCards()
            {
                if (officialButton) UpdateFavoriteCount();
                playerCount=Players;
                drawnRevision=browser.revision;
                for (int i=0;i<cards.Count;i++)
                {
                    var level=bound[i];
                    var card=cards[i];
                    PaintHeart(card.heart,browser.ActivePins.Contains(level.Key));
                    if (level.IsDiy)
                    {
                        card.shade.enabled=false;
                        card.rating=Rating(level.Kitchen);
                        card.Highlight(i==browser.index);
                        continue;
                    }
                    var state=browser.Card(level);
                    bool hidden=level.Scene.IsHidden && state.Locked;
                    var sprite=hidden?null:level.Preview(playerCount);
                    card.photo.Photo(sprite);
                    card.photo.enabled=sprite!=null;
                    card.shade.enabled=state.Locked || sprite==null;
                    Label(card.badge,hidden?"?":state.Badge(level));
                    card.rating=state.Stars;
                    card.Highlight(i==browser.index);
                }
                highlighted=browser.index;
                for (int i=0;i<packs.Count;i++) PaintTab(i,false);
            }

            void UpdateHighlight()
            {
                if (highlighted==browser.index) return;
                if (highlighted>=0 && highlighted<cards.Count) cards[highlighted].Highlight(false);
                highlighted=browser.index;
                if (highlighted>=0 && highlighted<cards.Count) cards[highlighted].Highlight(true);
            }

            void Select(int n)
            {
                if (bound!=browser.rows) return;
                browser.index=n;
                LinkTabs();
            }

            void LinkTabs()
            {
                if (Diy) return;
                for (int i=0;i<packs.Count;i++)
                    packs[i].navigation=new Navigation {
                        mode=Navigation.Mode.Explicit,
                        selectOnLeft=i>0?packs[i-1]:null,
                        selectOnRight=i+1<packs.Count?packs[i+1]:null,
                        selectOnDown=levels.Count==0?null:levels[browser.index]
                    };
                if (officialButton) LinkSources();
            }

            void LinkColumns()
            {
                LinkTabs();
                for(int i=0;i<levels.Count;i++)
                    levels[i].navigation=new Navigation {
                        mode=Navigation.Mode.Explicit,
                        selectOnUp=i>=Columns?levels[i-Columns]:FavoriteNavigationTarget(),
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
                    // Track the host immediately, while keeping local slot controls active.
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
                if (Menu && Menu.gameObject.activeSelf)
                {
                    Control = "FrontendOptionsMenu.ResetAndClose";
                    Menu.ResetAndClose();
                }
                if (canvas) canvas.gameObject.SetActive(false);
            }

            void Hidden(BaseMenuBehaviour sender)
            {
                CancelPreview();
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
                RefreshContent();
                if (open) RefreshSlots();
            }

            void RefreshContent()
            {
                var b = browser;
                if (!open) return;
                if (Diy) { RefreshDiy(); return; }
                if (officialButton) PrepareFavorites();
                if (bound != b.rows)
                {
                    if (!b.watching || bound==null || boundGroup != b.group || !bound.SequenceEqual(b.rows)) Rebind();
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
                UpdateHighlight();
                if (officialButton)
                {
                    PaintSources();
                    if (RefreshFavoriteDetails()) return;
                }
                Control="Details";
                var current=b.CampaignLevel;
                var state=current==null?default(CardState):b.Card(current);
                if (shown!=current || shownRevision!=drawnRevision || shownPlayers!=playerCount)
                {
                    shown=current;
                    shownRevision=drawnRevision;
                    shownPlayers=playerCount;
                    Label(heading,current==null?Words.Get(1):current.Pack.Name+"  "+current.Name);
                    Label(note,current==null?"":state.Locked?Hint(current,state):Words.Get(5));
                    Label(slotTitle,current==null?"":DiyLibrary.Local("房主档 ","Host ")+(state.Slot+1)+"    ★ "+state.Total);
                    bool blocked=current==null || state.Locked || b.watching;
                    enterFace.Fill(blocked?Rgb(0x82aec0):Rgb(0xffb949),blocked?Rgb(0x6293ae):Rgb(0xf88021));
                    Label(enterTitle,current==null?"":state.Locked?Words.Get(2):Words.Get(7));
                }
                ShowScores(current);
                Label(modeTitle,"Y   "+Words.Get(10+(int)b.mode));
            }
        }
    }
}
