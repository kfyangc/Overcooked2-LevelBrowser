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
            T17Text emptyFavorites;
            readonly T17Button[] favoriteFilters=new T17Button[3];
            InputField search;
            Level favoriteKitchen;
            float checkCatalogAt,checkScoresAt,checkReportsAt;

            PanelGraphic CreateHeart(Transform parent,Action click)
            {
                var pin=Box(parent,"Favorite",256,15,39,39,14,Color.white);
                pin.raycastTarget=true;
                var heart=Box(pin.transform,"Heart",7,7,25,25,0,Deep,null,PanelGraphic.Shape.Heart);
                var toggle=pin.gameObject.AddComponent<Button>();
                toggle.navigation=new Navigation { mode=Navigation.Mode.None };
                toggle.targetGraphic=pin;
                toggle.onClick.AddListener(()=>Guard(click));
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
                PaintHeart(card.heart,browser.pins.Contains(card.item.Key));
                UpdateFavoriteCount();
            }

            void OriginBadge(Transform parent,Level level)
            {
                string origin=level.IsDiy?"DIY · "+level.DiySet.Name:level.Pack.Name;
                var badge=Box(parent,"Source",15,15,214,37,11,level.IsDiy?Rgb(0x674c9c):Ink);
                TextAt(badge.transform,7,0,200,37,21,origin).color=Color.white;
            }

            void CreateFavoriteFilters(Transform board)
            {
                favoriteBar=Box(board,"FavoriteFilters",Left,155,Right-Left,54,14,Rgb(0xb9e4f4)).gameObject;
                var t=favoriteBar.transform;
                emptyFavorites=TextAt(board,Left,WallTop+220,GridWidth,100,32);
                emptyFavorites.gameObject.SetActive(false);
                var names=new[]{Local("全部","All"),Words.Get(0),Local("DIY 关卡","DIY")};
                for(int i=0;i<3;i++)
                {
                    int filterIndex=i;
                    var text=ActionButton(t,"Filter"+i,430*i,0,418,()=>FilterFavorites(filterIndex));
                    Label(text,names[i]);
                    favoriteFilters[i]=ButtonOf(text).GetComponent<T17Button>();
                }
                var box=Box(t,"FavoriteSearch",1290,0,400,54,14,Ice);
                box.raycastTarget=true;
                var input=TextAt(box.transform,14,0,372,54,23);
                var placeholder=TextAt(box.transform,14,0,372,54,22,Local("搜索关卡、关卡集或作者","Search levels, packs or authors"));
                placeholder.color=Deep;
                input.alignment=placeholder.alignment=TextAnchor.MiddleLeft;
                search=box.gameObject.AddComponent<InputField>();
                search.targetGraphic=box;
                search.textComponent=input;
                search.placeholder=placeholder;
                search.characterLimit=80;
                search.text=browser.favoriteQuery;
                search.onEndEdit.AddListener(value=>Guard(()=>{
                    if (Diy||browser.group!=0||value.Trim()==browser.favoriteQuery) return;
                    browser.favoriteQuery=value.Trim();
                    browser.RefreshFavorites();
                }));
                Label(ActionButton(t,"Clear",1696,0,56,()=>{
                    search.text=browser.favoriteQuery="";
                    browser.RefreshFavorites();
                }),"×");
                favoriteBar.SetActive(false);
                UpdateFavoriteCount();
            }

            void FilterFavorites(int filterIndex)
            {
                if (Diy||browser.group!=0) return;
                browser.favoriteFilter=filterIndex;
                browser.SelectGroup(0);
            }

            void UpdateFavoriteCount()
            {
                Label(tabTitles[0],Local("我的收藏","Favorites")+" "+browser.pins.Count);
            }

            T17Button FavoriteNavigationTarget() => officialButton&&browser.group==0?
                favoriteFilters[browser.favoriteFilter]:packs[browser.group];

            void LinkFavoriteFilters()
            {
                for(int i=0;i<3;i++)
                {
                    var tab=i==0?packs[0]:i==1?officialButton:diyButton;
                    var nav=tab.navigation;
                    nav.selectOnDown=favoriteFilters[i];
                    tab.navigation=nav;
                    favoriteFilters[i].navigation=new Navigation {mode=Navigation.Mode.Explicit,
                        selectOnUp=tab,selectOnLeft=i==0?null:favoriteFilters[i-1],
                        selectOnRight=i==2?null:favoriteFilters[i+1],
                        selectOnDown=levels.Count==0?null:levels[browser.index]};
                }
            }

            void PrepareFavorites()
            {
                bool active=browser.group==0;
                bool empty=active&&browser.rows.Count==0;
                if (emptyFavorites.gameObject.activeSelf!=empty) emptyFavorites.gameObject.SetActive(empty);
                if (empty) Label(emptyFavorites,browser.pins.Count==0?
                    Local("点击爱心或按 F / X 收藏关卡","Click a heart or press F / X to add a level"):
                    Local("没有匹配的已加载关卡","No matching levels loaded"));
                if (favoriteBar.activeSelf!=active)
                {
                    favoriteBar.SetActive(active);
                    for(int i=1;i<packs.Count;i++) packs[i].gameObject.SetActive(!active);
                    if (!active) CancelPreview();
                }
                if (!active) return;
                if (Time.unscaledTime>=checkCatalogAt&&library!=null)
                {
                    checkCatalogAt=Time.unscaledTime+1;
                    if (library.Refresh()) { CancelPreview(); retryAt.Clear(); browser.RefreshFavorites(); }
                }
                for(int i=0;i<3;i++)
                {
                    var face=(PanelGraphic)favoriteFilters[i].targetGraphic;
                    bool on=i==browser.favoriteFilter;
                    face.Fill(on?Amber:Rgb(0x358cb3),on?Rust:Deep);
                }
            }

            void RefreshFavoriteBadges()
            {
                if (Time.unscaledTime<checkReportsAt) return;
                checkReportsAt=Time.unscaledTime+1;
                int remote=RemotePlayers();
                var first=bound.Find(level=>level.IsDiy);
                if (first==null) return;
                var context=remote==0?null:library.Context(first.DiySet);
                for(int i=0;i<bound.Count;i++)
                {
                    var level=bound[i];
                    if (!level.IsDiy) continue;
                    var card=cards[i];
                    card.availability.gameObject.SetActive(remote>0);
                    if (remote==0) continue;
                    var report=library.Check(level.DiySet,context,remote);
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
                        ButtonOf(slotTitle).SetActive(true);
                        ButtonOf(modeTitle).SetActive(true);
                    }
                    return false;
                }
                if (favoriteKitchen!=row)
                {
                    favoriteKitchen=row;
                    warning=null;
                    checkScoresAt=0;
                    ButtonOf(slotTitle).SetActive(false);
                    ButtonOf(modeTitle).SetActive(false);
                }
                if (Time.unscaledTime>=checkScoresAt)
                {
                    checkScoresAt=Time.unscaledTime+1;
                    var report=library.Check(row.DiySet,library.Context(row.DiySet),RemotePlayers());
                    ShowKitchenScores(row.DiySet,row.Kitchen,report);
                    PaintEnter(report.Blocked);
                }
                return true;
            }
        }
    }
}
