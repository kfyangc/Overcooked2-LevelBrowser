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
                GUI.Box(new Rect(Screen.width/2-150,40,300,38),Words.Get(Word.Save)+" · "+Words.Get(Word.Locked));
        }


        void ShowPanel(int initialSource)
        {
            try
            {
                Words.Refresh();
                DestroyPanel();
                panel = new NativePanel(this);
                panel.Build();
                panel.Activate(initialSource);
                panel.Refresh();
                panelError = null;
                Logger.LogInfo("[NativePanel] Opened " + DisplayVersion +
                    " surface=" + (mapRoot ? "map" : "frontend") + " watching=" + watching);
            }
            catch (Exception error) { PanelFailed("Open",error); }
        }

        void DestroyPanel()
        {
            ClearGuestReturn();
            panel?.HideLaunchWait();
            panel?.ReleaseLegend();
            panel?.CancelPreview();
            if (panel != null && panel.Menu && !panel.canvas) Destroy(panel.Menu.gameObject);
            if (panel!=null && panel.canvas) Destroy(panel.canvas.gameObject);
            panel = null;
        }

        void PanelFailed(string stage, Exception error)
        {
            string context = "[NativePanel] " + stage + " / " + panel?.Control;
            Logger.LogError(context + " group=" + group + " index=" + index + " watching=" + watching + "\n" + error);
            panelError = "LevelBrowser " + DisplayVersion + "  " + context + "\n" +
                error.GetType().Name + ": " + error.Message + "\nBepInEx/LogOutput.log";
            errorUntil = Time.unscaledTime + 12;
#if GUEST_PREVIEW
            previewGuest=false;
#endif
            freeBrowse=canBrowse=watching=false;
            try { Close(); }
            catch (Exception cleanup) { Logger.LogError("[NativePanel] Close\n" + cleanup); }
            finally { DestroyPanel(); }
        }

        void LateUpdate()
        {
            if (guestReturn) guestReturn.gameObject.SetActive(CanReturnToBrowser());
            if (waitMask&&!waitMask.gameObject.activeInHierarchy) ClearWaitMask();
            panel?.UpdateLaunchWait((checkingSet && !selecting) || mapLaunching || waitMask || (masked && masked.gameObject.activeInHierarchy));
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
                if (!b || b.root != __instance || !b.visible || b.panel == null || b.panel.ChangingChef) return true;
                if (!b.mapLaunching) b.panel.Menu.InvokeNavigateOnUICancel();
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
            static readonly Color BackdropTop=Rgb(0x061018,125), BackdropBottom=Rgb(0x03080e,158);
            static Color Rgb(int hex,byte alpha=255) => new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,alpha);
            const float Pitch=235, CardWidth=310, CardHeight=219, WallTop=228;
            const int CardDepth=6;
            const float Left=84, Right=1836, Aside=1414, AsideWidth=Right-Aside;
            const float PhotoWidth=CardWidth-16, PhotoHeight=170;
            const float GridWidth=4*CardWidth+3*16, WallHeight=VisibleRows*Pitch-16;
            PanelGraphic enterFace,enterDepth,scoreFrame,scoreDepth,scoreDivider;
            T17Button enterButton,chooseSaveButton;
            const float ActionWidth=AsideWidth-40, SaveWidth=148, ActionGap=12;
            bool enterBlocked,enterFocusable;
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

            static void ChefHat(Transform parent,float x,float y,float scale)
            {
                Box(parent,"Hat",x+15*scale,y+29*scale,50*scale,32*scale,6*scale,Color.white);
                Box(parent,"Hat",x,y+13*scale,39*scale,39*scale,20*scale,Color.white);
                Box(parent,"Hat",x+17*scale,y,46*scale,47*scale,23*scale,Color.white);
                Box(parent,"Hat",x+41*scale,y+13*scale,39*scale,39*scale,20*scale,Color.white);
                Box(parent,"Seam",x+15*scale,y+49*scale,50*scale,4*scale,2*scale,Rgb(0x35acca));
            }

            RectTransform CreateBoard(RectTransform body)
            {
                // The cloned GameOptions root has its own full-screen scrim.
                // Backdrop below owns both dimming and outside clicks.
                var nativeBackdrop=Menu.GetComponent<Graphic>();
                if (nativeBackdrop) nativeBackdrop.enabled=false;
                body.GetComponent<Image>().enabled=false;
                body.Find("HeaderBacker").gameObject.SetActive(false);
                var stage=new GameObject("CardBoard",typeof(RectTransform));
                stage.layer=body.gameObject.layer;
                var board=(RectTransform)stage.transform;
                board.SetParent(Menu.transform,false);
                board.anchorMin=board.anchorMax=board.pivot=new Vector2(.5f,.5f);
                board.sizeDelta=new Vector2(1920,1080);
                board.anchoredPosition=Vector2.zero;
                Box(board,"Backdrop",-1600,-800,5120,2680,0,BackdropTop,BackdropBottom).raycastTarget=true;
                Box(board,"Depth",48,68,1824,888,36,Rgb(0x092e45));
                Box(board,"Rim",48,56,1824,888,36,Rgb(0xf3fdff));
                Box(board,"Panel",55,63,1810,874,30,Rgb(0xe6f8ff),Rgb(0x90cde9));
                string bannerText=Words.Get(Word.Kitchens);
                float bannerWidth=bannerText.Length<=6?436:560;
                var banner=Box(board,"Banner",30,31,bannerWidth,100,22,Rgb(0x48d0e1),Rgb(0x2099be));
                var lip=Box(board,"BannerDepth",30,38,bannerWidth,100,22,Deep);
                lip.transform.SetSiblingIndex(banner.transform.GetSiblingIndex());
                banner.transform.localRotation=lip.transform.localRotation=Quaternion.Euler(0,0,1);
                var t=banner.transform;
                ChefHat(t,33,16,1);
                bannerTitle=TextAt(t,136,4,200,90,52,bannerText);
                bannerTitle.alignment=TextAnchor.MiddleLeft;
                bannerTitle.color=Color.white;
                BindLegend(board);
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
            bool open, keepPackFocus, keepFilterFocus;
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

                CreateSettingsButton();
                CreateGroups(board);
                CreateLevels(false);
                CreateDetails(board);
                CreateFavoriteFilters(board);
                if (HasDiy) CreateLibraryBar(board);
                CreateRandomActions();
                CreateTeam(board);
                CreateQuickHide(board);
                CreatePrompts(board);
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
                // The native tween accumulates row deltas against the previous target.
                // The card wall owns positioning, while T17 still handles wheel and drag.
                view.m_bScrollToSelectedElement = false;
                const float width=GridWidth+29;
                Place(view.transform,Left,WallTop,width,WallHeight+CardDepth);
                view.m_ViewPort.anchorMin=Vector2.zero;
                view.m_ViewPort.anchorMax=new Vector2(GridWidth/width,1);
                view.m_ViewPort.offsetMin=view.m_ViewPort.offsetMax=Vector2.zero;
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
                grid.padding = new RectOffset(0,0,0,CardDepth);
                grid.ourPadding = new RectOffset(0,0,0,CardDepth);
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

            T17Text ActionButton(Transform surface,string name,float x,float y,float width,Action click,Func<bool> active=null)
            {
                var button=Tab(surface,name,"",x,y,width,true,active??(()=>false),click);
                button.navigation=new Navigation { mode=Navigation.Mode.None };
                return Require<T17Text>(button.transform,"Title");
            }

            readonly T17Text[,] medalLabels=new T17Text[5,5];
            int scoreColumns;

            internal static float PlayerWidth(int players) => 300f/Math.Max(1,Math.Min(4,players));
            internal static bool ScoreCellVisible(int col,int row,int players,bool diy) =>
                col<=players && (!diy || row<4);

            void CreateDetails(Transform surface)
            {
                Control="Scores";
                scoreDepth=Box(surface,"Depth",Aside,WallTop+6,AsideWidth,WallHeight,23,Rgb(0x6eaacc));
                scoreFrame=Box(surface,"PlayerProgress",Aside,WallTop,AsideWidth,WallHeight,23,Color.white,Ice);
                var t=scoreFrame.transform;
                heading=TextAt(t,20,16,AsideWidth-40,60,36);
                heading.alignment=TextAnchor.MiddleLeft;
                note=TextAt(t,20,79,AsideWidth-40,62,22);
                note.alignment=TextAnchor.MiddleLeft;
                note.color=Rgb(0x427892);
                scoreDivider=Box(t,"Divider",20,151,AsideWidth-40,2,1,Rgb(0xcde7f1));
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
                chooseSaveButton=Tab(t,"ChooseSave",Words.Get(Word.ChooseSave),20,WallHeight-101,SaveWidth,
                    true,()=>false,ChooseLocalSave,height:72,radius:17);
                chooseSaveButton.gameObject.SetActive(false);
                enterButton=MakeButton(t,"Enter",Confirm);
                enterFace=Face(enterButton,ActionWidth,72,17,Rgb(0x3284ad),Deep,Rgb(0x17557d));
                enterDepth=enterButton.transform.Find("Depth").GetComponent<PanelGraphic>();
                enterTitle=Require<T17Text>(enterButton.transform,"Title");
                Configure(enterTitle,32);
                LayoutEnter(false);
                enterTitle.color=Color.white;
                bool enterHover=false;
                enterButton.OnButtonPointerEnter+=_=>enterHover=true;
                enterButton.OnButtonPointerExit+=_=>enterHover=false;
                paintTabs.Add(()=>{
                    if (!enterButton.gameObject.activeInHierarchy) { enterHover=false; return; }
                    PaintEnterButton(enterHover);
                });
                slotTitle=TextAt(surface,1120,77,424,57,25);
                CreateChefButton(surface);
                modeTitle=ActionButton(surface,"Mode",1562,77,274,()=>{if (browser.GuestView) browser.ToggleFollow(); else browser.CycleMode();},()=>modeEnabled);
                modeButton=ButtonOf(modeTitle).GetComponent<T17Button>();
            }

            void LayoutEnter(bool split)
            {
                float offset=split?SaveWidth+ActionGap:0;
                float width=ActionWidth-offset;
                Place(enterButton.transform,20+offset,WallHeight-101,width,72);
                Place(enterFace.transform,0,0,width,72);
                Place(enterDepth.transform,0,5,width,72);
                Place(enterTitle.transform,12,0,width-24,72);
            }

            void PaintEnterButton(bool hover)
            {
                bool focus=!enterBlocked&&ActionFocused(enterButton,hover);
                headerFocused|=focus;
                var theme=ThemeForMode(modeKind<0?0:modeKind);
                if (enterBlocked)
                {
                    enterFace.Fill(theme.MutedTop,theme.MutedBottom);
                    enterDepth.Fill(theme.MutedDepth,theme.MutedDepth);
                    enterTitle.color=theme.MutedText;
                }
                else if (focus)
                {
                    enterFace.Fill(Rgb(0xffb745),Rgb(0xff8628));
                    enterDepth.Fill(Rust,Rust);
                    enterTitle.color=Color.white;
                }
                else
                {
                    enterFace.Fill(theme.Top,theme.Bottom);
                    enterDepth.Fill(theme.Depth,theme.Depth);
                    enterTitle.color=theme.Text;
                }
            }

            void ShowScores(Level level)
            {
                int columns=Players;
                bool resize=columns!=scoreColumns;
                scoreColumns=columns;
                float width=PlayerWidth(columns);
                bool diy=level?.IsDiy==true;
                bool survival=browser.Survival(level);
                string query=level==null?null:(survival?"T":"S")+level.Key;
                int kind=level==null?0:diy?DiyModeIndex(level):(int)browser.EffectiveMode(level);
                if (kind<0) kind=0;
                var theme=ThemeForMode(kind);
                for(int col=0;col<5;col++)
                for(int row=0;row<5;row++)
                {
                    var tile=tiles[col,row];
                    bool show=ScoreCellVisible(col,row,columns,diy);
                    if (tile.gameObject.activeSelf!=show) tile.gameObject.SetActive(show);
                    var text=cells[col,row];
                    if (resize&&col>0&&col<=columns)
                    {
                        float h=row==0||row==4?38:68;
                        Place(tile.transform,105+(col-1)*width,164+(row==0?0:42+(row-1)*72),width-4,h);
                        Place(text.transform,2,0,width-8,h);
                        if (medalLabels[col,row]) Place(medalLabels[col,row].transform,1,37,width-6,26);
                    }
                    if (!show) continue;
                    if (row==0||col==0)
                    {
                        tile.Fill(theme.Top,theme.Bottom);
                        text.color=theme.Text;
                    }
                    else if (row==4||level==null)
                    {
                        var fill=row==4?theme.Current:theme.Remote;
                        tile.Fill(fill,fill);
                    }
                    if (row==0) Label(text,col>0?col+"P":survival?Words.Get(Word.Time):Words.Get(Word.Score));
                    else if (col==0) Label(text,row==4?Words.Get(Word.Current):Words.Get(Word.Save)+" "+row);
                    else if (row==4) Label(text,level==null?"—":CurrentScore(level,col-1,survival));
                    else
                    {
                        bool empty=level!=null&&LocalColumn(col-1)&&browser.Empty(level,row-1);
                        var score=level==null||empty?null:browser.ScoreAt(level,col-1,row-1,survival,query);
                        Label(text,empty?Words.Get(Word.Empty):score?.Points??"—");
                        var medals=medalLabels[col,row];
                        string stars=score?.Medals??"";
                        if (resize || stars!=medals.text || resetMedals)
                        {
                            Label(medals,stars);
                            Place(text.transform,2,stars.Length==0?0:3,width-8,stars.Length==0?68:34);
                        }
                    }
                }
                resetMedals=false;
            }

            void Guard(Action action,bool promptAction=false)
            {
                if (!open || browser.mapLaunching || !browser.visible || InputBlocked) return;
                if (!promptAction&&action!=Back&&(browser.watching||browser.Frozen)) return;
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
                button.onClick.AddListener(()=>{
                    if (PromptOpen)
                    {
                        if (button.transform.IsChildOf(activePrompt.transform)) Guard(click,true);
                        return;
                    }
                    if (browser.watching&&button!=CurrentCard&&!FollowActionAvailable(button)) return;
                    if (button==chefButton||button==settingsButton||button==bannerAction) { PersonalAction(click); return; }
                    if (button==enterButton&&browser.watching) { BrowseFromEnter(); return; }
                    if (browser.watching&&(button==CurrentCard||button==modeButton))
                        PersonalAction(()=>{
                            if (browser.guestRequest!=null||!browser.canBrowse) OpenSlots(false);
                            else browser.ToggleFollow();
                        });
                    else Guard(click);
                });
                button.SetEventSystem(Owner.CachedEventSystem);
                button.gameObject.SetActive(true);
                return button;
            }

            sealed class Tile
            {
                internal PanelGraphic photo, shade, face, heart, availability, hordePill;
                internal T17Text badge,title,hordeScore;
                internal PanelGraphic[] stars=new PanelGraphic[4];
                internal int rating;

                internal void Highlight(bool active,bool focused=true)
                {
                    face.Fill(active?(focused?Rgb(0xffb841):Rgb(0x3284ad)):Color.white,active?(focused?Rgb(0xff872a):Deep):Ice);
                    title.color=active?Color.white:Ink;
                    for (int i=0;i<4;i++)
                    {
                        if (!stars[i]) continue;
                        bool lit=i<rating;
                        stars[i].Fill(lit?Rgb(0xffed6a):new Color(.42f,.56f,.66f,.55f),
                            lit?Rgb(0xffb119):new Color(.31f,.44f,.54f,.55f));
                    }
                }
            }
            readonly List<Tile> cards=new List<Tile>();

            Tile CreateKitchenCard(T17Button button,Level level,Action favorite)
            {
                var t=button.transform;
                var card=new Tile();
                card.face=Face(button,CardWidth,CardHeight,18,Color.white,Ice,Rgb(0x68a4c4));
                card.title=Require<T17Text>(t,"Title");
                Configure(card.title,28);
                Place(card.title.transform,15,178,CardWidth-30,40);
                card.title.alignment=TextAnchor.MiddleLeft;
                Label(card.title,level.Name);
                card.photo=Box(t,"Kitchen",8,8,PhotoWidth,PhotoHeight,12,Color.white);
                bool showStars=!level.IsThroneGroup && !level.IsHorde;
                if (showStars)
                {
                    var pill=Box(t,"Stars",177,137,118,34,12,new Color(.04f,.16f,.24f,.86f));
                    for(int j=0;j<4;j++)
                    {
                        float x=8+26*j;
                        Box(pill.transform,"StarDepth",x,7,24,24,0,new Color(.02f,.08f,.12f,.45f),null,PanelGraphic.Shape.Star);
                        card.stars[j]=Box(pill.transform,"Star",x,5,24,24,0,Ice,null,PanelGraphic.Shape.Star);
                    }
                }
                else if (level.IsHorde)
                {
                    card.hordePill=Box(t,"HordeHealth",213,137,82,34,12,new Color(.04f,.16f,.24f,.86f));
                    card.hordeScore=TextAt(card.hordePill.transform,4,0,74,34,21);
                    card.hordeScore.color=Color.white;
                    card.hordePill.gameObject.SetActive(false);
                }
                if (!level.IsDiy)
                {
                    card.shade=Box(t,"Locked",8,8,PhotoWidth,PhotoHeight,12,
                        new Color(.03f,.24f,.35f,.48f),new Color(.02f,.16f,.25f,.83f));
                    card.badge=TextAt(t,15,52,280,80,32);
                    card.badge.color=Color.white;
                }
                if (level.CanFavorite) card.heart=CreateHeart(t,favorite);
                return card;
            }

            void BrowseFromEnter()
            {
                if (browser.CanStartFreeBrowse) PersonalAction(browser.ToggleFollow);
            }

            void PaintEnter(bool blocked)
            {
                enterBlocked=blocked;
                bool canFocus=!enterBlocked;
                if (enterButton) enterButton.targetGraphic.raycastTarget=!enterBlocked;
                if (enterFocusable!=canFocus)
                {
                    enterFocusable=canFocus;
                    if (open) LinkColumns();
                }
                if (!canFocus&&!browser.watching&&open&&enterButton&&Selected==enterButton.gameObject) FocusCard();
            }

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
                    var card=CreateKitchenCard(button,level,()=>browser.Pin(level));
                    cards.Add(card);
                    if (boundGroup==0)
                    {
                        OriginBadge(button.transform,level);
                        int mask;
                        if (browser.TeamPage&&browser.authors.TryGetValue(level.Key,out mask))
                        {
                            var name=Box(button.transform,"By",15,57,184,32,10,Deep);
                            TextAt(name.transform,4,0,176,32,20,Words.Format(Word.SuggestedBy,SeatNames(mask))).color=Color.white;
                        }
                    }
                    if (level.IsDiy)
                    {
                        card.availability=Box(button.transform,"Availability",15,137,154,34,12,Ice);
                        card.badge=TextAt(card.availability.transform,5,0,144,34,20);
                        checkReportsAt=0;
                    }
                    if (live) kitchens.AddNewObject(button.gameObject);
                }
                UpdateCards();
            }

            void UpdateCards()
            {
                UpdateFavoriteCount();
                playerCount=Players;
                drawnRevision=browser.revision;
                for (int i=0;i<cards.Count;i++)
                {
                    var level=bound[i];
                    var card=cards[i];
                    if (card.heart) PaintHeart(card.heart,browser.pins.Contains(level.Key));
                    if (level.IsDiy)
                    {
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
                    if (card.hordeScore)
                    {
                        string hp=browser.watching?"":browser.LocalScore(level,state.Slot,false)?.Points??"";
                        Label(card.hordeScore,hp);
                        if (card.hordePill) card.hordePill.gameObject.SetActive(hp.Length>0);
                    }
                    card.rating=level.IsThroneGroup||level.IsHorde?0:state.Stars;
                    card.Highlight(i==browser.index);
                }
                highlighted=browser.index;
            }

            // Keep the current kitchen visible while reserving orange for
            // the one control that will receive the next submit.
            void PaintCurrentCard()
            {
                if (!CurrentCard) return;
                if (!Diy) cards[browser.index].Highlight(!browser.MissingHostFavorite,!headerFocused);
                else
                {
                    var card=diyCards[diyIndex];
                    if (card.tile!=null) card.tile.Highlight(true,!headerFocused);
                    else card.face.Fill(headerFocused?Rgb(0x3284ad):Rgb(0xffb841),headerFocused?Deep:Rgb(0xff872a));
                }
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
                if (Diy||bound!=browser.rows) return;
                browser.index=n;
                RevealCard(n);
                LinkSources();
            }

            internal static int NextRowIndex(int index,int count,int columns)
            {
                if (index<0 || index>=count || columns<=0) return -1;
                int next=index+columns;
                if (next<count) return next;
                int nextRowStart=(index/columns+1)*columns;
                return nextRowStart<count ? count-1 : -1;
            }

            void LinkColumns()
            {
                LinkSources();
                var up=Diy?searchButton:FavoriteNavigationTarget();
                var right=chooseSaveButton.gameObject.activeSelf?chooseSaveButton:
                    enterFocusable?enterButton:HideAction??UndoAction;
                for(int i=0;i<levels.Count;i++)
                {
                    int down=NextRowIndex(i,levels.Count,Columns);
                    levels[i].navigation=browser.watching?new Navigation { mode=Navigation.Mode.None }:new Navigation {
                        mode=Navigation.Mode.Explicit,
                        selectOnUp=i>=Columns?levels[i-Columns]:up,
                        selectOnDown=down>=0?levels[down]:UndoAction,
                        selectOnLeft=i%Columns>0?levels[i-1]:null,
                        selectOnRight=i%Columns<Columns-1 && i+1<levels.Count?levels[i+1]:right
                    };
                }
            }

            internal void Activate(int initialSource)
            {
                Control = "FrontendOptionsMenu.Show";
                var user = Owner.CurrentGamepadUser;
                previousFocus = Owner.CachedEventSystem?.currentSelectedGameObject;
                if (!Menu.Show(user,Owner,Owner.gameObject,false))
                    throw new InvalidOperationException("FrontendOptionsMenu.Show failed");
                open = true;
                if (browser.group==0) PrepareFavorites();
                UpdateTeam();
                LinkColumns();
                if (initialSource<0) Focus();
                else
                {
                    SwitchSource(initialSource);
                    Owner.CachedEventSystem.SetSelectedGameObject(sources[initialSource].gameObject);
                }
            }

            void Focus()
            {
                var b = browser;
                RevealCard(b.index,b.top*Pitch);
                if (InputBlocked) return;
                var target = levels.Count == 0 ? FavoriteNavigationTarget() : levels[b.index];
                var events = Owner.CachedEventSystem;
                if (b.watching)
                {
                    // Track the host immediately, while keeping local slot controls active.
                    events.SetSelectedGameObject(target.gameObject,new UnityEngine.EventSystems.BaseEventData(events));
                }
                else events.SetSelectedGameObject(target.gameObject);
            }

            internal void Deactivate()
            {
                RestoreChefFocus();
                if (Menu && Menu.gameObject.activeSelf)
                {
                    Control = "FrontendOptionsMenu.ResetAndClose";
                    Menu.ResetAndClose();
                }
                if (canvas) canvas.gameObject.SetActive(false);
            }

            void Hidden(BaseMenuBehaviour sender)
            {
                ReleaseLegend();
                CancelPreview();
                open = false;
                if (previousFocus && Owner && Owner.CachedEventSystem)
                    Owner.CachedEventSystem.SetSelectedGameObject(previousFocus);
                browser.PanelHidden();
            }

            void Rebind()
            {
                Control = "ContentPC.Rebind";
                var keep = FocusedSource ?? (keepPackFocus && !Diy && !browser.watching && browser.group > 0 && browser.group < packs.Count
                    ? packs[browser.group]
                    : keepFilterFocus && !Diy && !browser.watching && browser.group == 0 &&
                      browser.favoriteFilter >= 0
                        ? ActiveFilter : null);
                keepPackFocus = keepFilterFocus = false;
                kitchens.ClearContents();
                levels.Clear();
                CreateLevels(true);
                LayoutRebuilder.ForceRebuildLayoutImmediate(kitchens.m_ContentParent);
                kitchens.ResetPosition();
                if (keep == null && levels.Count>0 && !InputBlocked) kitchens.ResetSelection(true);
                LinkColumns();
                if (keep != null)
                {
                    if (!InputBlocked && Selected != keep.gameObject) Owner.CachedEventSystem.SetSelectedGameObject(keep.gameObject);
                    RevealCard(browser.index, browser.top * Pitch);
                }
                else Focus();
            }

            internal void Refresh()
            {
                if (!open || !Owner.CachedEventSystem) return;
                if (ChangingChef) return;
                RefreshBannerAction();
                RestoreChefFocus();
                // Chat can disable menu input while the host keeps navigating.
                SyncInput();
                if (scoreColumns!=Players && browser.Target!=null) nextCheck=checkScoresAt=0;
                RefreshContent();
                if (!open) return;
                if (!Diy||openedSet!=null) ShowScores(browser.Target);
                RefreshLevelControls();
                RefreshSlots();
                UpdateTeam();
                if (browser.watching) RestoreFollowFocus();
                headerFocused=PromptOpen||Typing;
                foreach (var paint in paintTabs) paint();
                PaintCurrentCard();
                PaintToast();
                if (interrupted) return;
                RefreshShortcuts();
                var selected=Selected;
                if (selected&&selected.transform.IsChildOf(Menu.transform)) lastFocus=selected;
            }

            void RefreshContent()
            {
                var b = browser;
                if (!open) return;
                if (Diy) { RefreshDiy(); return; }
                PrepareFavorites();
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
                {
                    FollowScroll(b.index);
                    b.top=Mathf.Clamp(Mathf.RoundToInt(wallOffset/Pitch),0,b.LastTop);
                }
                UpdateHighlight();
                if (RefreshFavoriteDetails()) return;
                Control="Details";
                var current=b.CampaignLevel;
                var state=current==null?default(CardState):b.Card(current);
                if (shown!=current || shownRevision!=drawnRevision || shownPlayers!=playerCount)
                {
                    shown=current;
                    shownRevision=drawnRevision;
                    shownPlayers=playerCount;
                    Label(heading,current==null?b.packs[b.group].Name:current.Pack.Name+"  "+current.Name);
                    Label(note,b.MissingHostFavorite?Words.Get(Word.MissingKitchen):
                        current==null?"":state.Locked?Hint(current,state):Words.Get(Word.SharedLocalSaves));
                    if (!b.watching) PaintEnter(current==null||state.Locked);
                    Label(enterTitle,current==null?"":state.Locked?Words.Get(Word.Locked):Words.Get(Word.Select));
                }
            }
        }
    }
}
