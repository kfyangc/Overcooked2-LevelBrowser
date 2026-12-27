using System;
using UnityEngine;
using UnityEngine.UI;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        sealed partial class NativePanel
        {
            GameObject favoriteBar;
            T17Text emptyFavorites,favoriteHelp;
            T17Button[] favoriteFilters;
            Level favoriteKitchen;
            float checkCatalogAt,checkScoresAt,checkReportsAt;

            PanelGraphic CreateHeart(Transform parent,Action click)
            {
                var pin=Box(parent,"Favorite",256,15,39,39,14,Color.white);
                pin.raycastTarget=true;
                var heart=Box(pin.transform,"Heart",7,7,25,25,0,Deep,null,PanelGraphic.Shape.Heart);
                pin.gameObject.AddComponent<PointerAction>().Click=()=>Guard(click);
                return heart;
            }

            static void PaintHeart(PanelGraphic heart,bool favorite)
            {
                heart.Fill(favorite?Rgb(0xff6977):Rgb(0xb8ccd9),favorite?Rgb(0xe3394e):Rgb(0x86a4bb));
            }

            void ToggleKitchen(DiyCard card)
            {
                if (!Diy||dirtyGrid||openedSet==null||card.set!=openedSet) return;
                browser.TogglePin(card.item.Key);
                PaintHeart(card.tile.heart,browser.pins.Contains(card.item.Key));
                UpdateFavoriteCount();
            }

            void OriginBadge(Transform parent,Level level)
            {
                string origin=level.IsDiy?"DIY · "+level.DiySet.Name:level.Pack.Name;
                var badge=Box(parent,"Source",15,15,214,37,11,level.IsDiy?Rgb(0x674c9c):Ink);
                bool hostFavorite=browser.watching&&browser.sharedFavorites!=null;
                if (hostFavorite)
                    Box(badge.transform,"HostFavorite",9,8,21,21,0,Rgb(0xff8793),Rgb(0xff5268),PanelGraphic.Shape.Heart);
                TextAt(badge.transform,hostFavorite?35:7,0,hostFavorite?172:200,37,21,origin).color=Color.white;
            }

            void CreateFavoriteFilters(Transform board)
            {
                favoriteBar=Box(board,"FavoriteFilters",Left,155,Right-Left,54,14,Color.clear).gameObject;
                var t=favoriteBar.transform;
                emptyFavorites=TextAt(board,Left,WallTop+220,GridWidth,100,32);
                favoriteHelp=IconLabel(emptyFavorites.transform,0,0,GridWidth,100,32,
                    Words.Format(Word.FavoriteHelp,Key(ControlPadInput.Button.X,36)));
                emptyFavorites.gameObject.SetActive(false);
                favoriteFilters=new T17Button[sources.Count];
                var names=new[]{Words.Get(Word.All),Words.Get(Word.OfficialLevels),Words.Get(Word.DiyLevels)};
                float pitch=(Right-Left+10)/favoriteFilters.Length;
                for(int i=0;i<favoriteFilters.Length;i++)
                {
                    int n=i;
                    var tab=favoriteFilters[i]=Tab(t,"Filter"+i,names[i],pitch*i,0,pitch-10,false,
                        ()=>browser.favoriteFilter==n,()=>FilterFavorites(n));
                    tab.OnButtonSelect+=_=>Guard(()=>FocusFavoriteFilter(n));
                }
                favoriteBar.SetActive(false);
                UpdateFavoriteCount();
            }

            void FocusFavoriteFilter(int filterIndex)
            {
                if (PromptOpen||Diy||browser.group!=0||browser.favoriteFilter==filterIndex) return;
                keepFilterFocus=true;
                browser.favoriteFilter=filterIndex;
                browser.SelectGroup(0);
            }

            void FilterFavorites(int filterIndex)
            {
                if (Diy||browser.group!=0) return;
                keepFilterFocus=false;
                if (browser.favoriteFilter==filterIndex)
                {
                    if (levels.Count>0) Focus();
                    return;
                }
                browser.favoriteFilter=filterIndex;
                browser.SelectGroup(0);
            }

            void UpdateFavoriteCount()
            {
                if (browser.watching&&browser.sharedFavorites!=null&&!Diy&&browser.group==0)
                {
                    Label(favoriteTitle,Words.Get(Word.HostFavorites));
                    if (favoriteFilters==null) return;
                    for(int i=0;i<favoriteFilters.Length;i++)
                    {
                        var word=i==0?Word.All:i==1?Word.OfficialLevels:Word.DiyLevels;
                        string count=i==browser.favoriteFilter?" "+browser.rows.Count:"";
                        Label(Require<T17Text>(favoriteFilters[i].transform,"Title"),Words.Get(word)+count);
                    }
                    return;
                }
                var loaded=!browser.watching&&!Diy&&browser.group==0&&browser.favoriteFilter==0
                    ?browser.rows:browser.LocalFavorites();
                Label(favoriteTitle,HasTeam?Words.Get(Word.PicksAndFavorites):Words.Get(Word.MyFavorites)+" "+loaded.Count);
                if (favoriteFilters==null) return;
                int diy=0;
                foreach (var level in loaded) if (level.IsDiy) diy++;
                for(int i=0;i<favoriteFilters.Length;i++)
                {
                    var word=i==0?(HasTeam?Word.MyFavorites:Word.All):i==1?Word.OfficialLevels:Word.DiyLevels;
                    int count=i==0?loaded.Count:i==1?loaded.Count-diy:diy;
                    Label(Require<T17Text>(favoriteFilters[i].transform,"Title"),Words.Get(word)+(HasTeam?" "+count:""));
                }
            }

            T17Button FavoriteNavigationTarget() => browser.group==0?
                ActiveFilter:packs[browser.group];

            void LinkFavoriteFilters()
            {
                teamTab.navigation=new Navigation {mode=Navigation.Mode.Explicit,
                    selectOnUp=sources[0],selectOnRight=favoriteFilters[0],
                    selectOnDown=levels.Count==0?UndoAction:levels[browser.index]};
                for(int i=0;i<favoriteFilters.Length;i++)
                {
                    favoriteFilters[i].navigation=new Navigation {mode=Navigation.Mode.Explicit,
                        selectOnUp=sources[0],selectOnLeft=i==0?(HasTeam?teamTab:null):favoriteFilters[i-1],
                        selectOnRight=i+1==favoriteFilters.Length?null:favoriteFilters[i+1],
                        selectOnDown=levels.Count==0?UndoAction:levels[browser.index]};
                }
            }

            void PrepareFavorites()
            {
                bool active=browser.group==0;
                bool empty=browser.rows.Count==0;
                if (emptyFavorites.gameObject.activeSelf!=empty) emptyFavorites.gameObject.SetActive(empty);
                if (empty)
                {
                    bool help=active&&!browser.watching&&!browser.TeamPage&&browser.pins.Count==0&&!TextFavorite;
                    if (favoriteHelp.gameObject.activeSelf!=help) favoriteHelp.gameObject.SetActive(help);
                    bool hidden=!active&&browser.packs[browser.group].Levels.Count>0;
                    Label(emptyFavorites,browser.watching?Words.Get(Word.FollowingHost):
                        hidden?Words.Get(Word.AllLevelsHidden):help?"":active&&!browser.TeamPage&&browser.pins.Count==0?
                        Words.Format(Word.FavoriteHelp,"[F]"):Words.Get(Word.NoMatchingLevelsLoaded));
                }
                if (favoriteBar.activeSelf!=active)
                {
                    favoriteBar.SetActive(active);
                    for(int i=1;i<packs.Count;i++) packs[i].gameObject.SetActive(!active);
                    if (!active) CancelPreview();
                }
                if (Time.unscaledTime>=checkCatalogAt&&library!=null)
                {
                    checkCatalogAt=Time.unscaledTime+1;
                    if ((active||browser.HasDiyFavorites)&&browser.RefreshDiyCatalog())
                    {
                        if (active) { CancelPreview(); retryAt.Clear(); browser.RefreshFavorites(); }
                        else UpdateFavoriteCount();
                    }
                }
            }

            void RefreshFavoriteBadges()
            {
                if (Time.unscaledTime<checkReportsAt) return;
                checkReportsAt=Time.unscaledTime+1;
                int remote=RemotePlayers();
                var first=bound.Find(level=>level.IsDiy);
                if (first==null) return;
                for(int i=0;i<bound.Count;i++)
                {
                    var level=bound[i];
                    if (!level.IsDiy) continue;
                    var card=cards[i];
                    card.availability.gameObject.SetActive(remote>0);
                    if (remote==0) continue;
                    var report=browser.CheckDiyCollection(level.DiySet,remote,level.Kitchen.Scene);
                    Label(card.badge,report.Status);
                    PaintAvailability(card.availability,card.badge,report);
                }
            }

            static void PaintAvailability(PanelGraphic background,T17Text label,Report report)
            {
                var color=report.Blocked?Rgb(0xffdfe0):report.Warn?Rgb(0xffebbe):Rgb(0xc5f3e6);
                background.Fill(color,color);
                label.color=report.Blocked?Rgb(0x9e3246):report.Warn?Rgb(0x8c550d):Rgb(0x116657);
            }

            bool RefreshFavoriteDetails()
            {
                if (browser.group==0&&bound.Count>0&&library!=null)
                {
                    RefreshPictures();
                    RefreshFavoriteBadges();
                }
                var row=browser.SelectedRow;
                if (row==null||!row.IsDiy)
                {
                    if (favoriteKitchen!=null)
                    {
                        favoriteKitchen=null;
                        ShowVersionTable(false);
                        resetMedals=true;
                        shownRevision=-1;
                    }
                    return false;
                }
                if (favoriteKitchen!=row)
                {
                    favoriteKitchen=row;
                    warning=null;
                    checkScoresAt=0;
                }
                if (Time.unscaledTime>=checkScoresAt)
                {
                    checkScoresAt=Time.unscaledTime+1;
                    var report=browser.CheckDiyCollection(row.DiySet,RemotePlayers(),row.Kitchen.Scene);
                    ShowKitchenScores(row,report);
                }
                return true;
            }
        }
    }
}
