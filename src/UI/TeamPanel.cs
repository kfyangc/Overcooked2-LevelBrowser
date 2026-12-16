using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        sealed partial class NativePanel
        {
            T17Button teamTab,clearTeam,clearCancel;
            T17Button[] clearOptions;
            GameObject teamDot,sourceDot,clearPrompt;
            int displayedRevision=-1;
            CanvasGroup toast;
            T17Text toastTitle,toastDetail;
            float toastStart,toastUntil;
            int toastCount,toastPlayers;
            bool HasTeam => browser.suggestions.Count>0;
            T17Button ActiveFilter => browser.favoriteFilter==TeamFilter?teamTab:favoriteFilters[browser.favoriteFilter];

            internal void ChangeFollow()
            {
                if (PromptOpen) DismissPrompt();
                if (search)
                {
                    search.interactable=!browser.watching;
                    if (browser.watching)
                    {
                        ClearDiySearch();
                        searchButton.gameObject.SetActive(Diy);
                    }
                }
                if (Diy)
                {
                    bool collection=openedSet==null;
                    string key=collection&&SelectedSet!=null&&SelectedSet.Items.Count>0
                        ?SelectedSet.Items[0].Key:browser.Target?.Key;
                    dirtyGrid=true;
                    if (!browser.watching&&key!=null) GoToKitchen(key,collection);
                }
                else bound=null;
                nextCheck=checkScoresAt=0;
                shownRevision=lastRemoteIndex=-1;
                displayedRevision=-1;
            }

            void CreateTeam(Transform board)
            {
                teamTab=Tab(favoriteBar.transform,"Team","",0,0,370,false,
                    ()=>browser.favoriteFilter==TeamFilter,()=>FilterFavorites(TeamFilter));
                teamTab.OnButtonSelect+=_=>Guard(()=>FocusFavoriteFilter(TeamFilter));
                teamDot=Box(teamTab.transform,"Unread",342,6,18,18,9,Rgb(0xf3394d)).gameObject;
                sourceDot=Box(sources[0].transform,"Unread",((RectTransform)sources[0].transform).sizeDelta.x-18,0,18,18,9,Rgb(0xf3394d)).gameObject;
                clearTeam=Option(scoreFrame.transform,"Clear",Words.Get(Word.ClearTeam),62,531,298,
                    ()=>ShowPrompt(clearPrompt,clearCancel));
                clearTeam.transform.localScale=new Vector3(1,.76f,1);
                clearTeam.gameObject.SetActive(false);
                var dialog=CreatePrompt(board,"ClearPrompt",Words.Get(Word.ClearTeam)+"?",188,out clearPrompt);
                var ok=Option(dialog,"Clear",Words.Get(Word.ClearTeam),42,94,258,()=>{
                    DismissPrompt();
                    browser.ClearTeam();
                    toastUntil=0;
                });
                clearCancel=Option(dialog,"Cancel",Words.Get(Word.Cancel),320,94,258,DismissPrompt);
                clearOptions=new[]{ok,clearCancel};
                LinkOptions(clearOptions,true);

                var box=Box(board,"TeamNotice",1300,966,540,94,22,Rgb(0xffc657),Rgb(0xff922c));
                toast=box.gameObject.AddComponent<CanvasGroup>();
                toast.interactable=toast.blocksRaycasts=false;
                toastTitle=TextAt(box.transform,14,4,512,40,26);
                toastDetail=TextAt(box.transform,14,44,512,43,25);
                toast.gameObject.SetActive(false);
            }

            void UpdateTeam()
            {
                bool show=browser.TeamPage&&!browser.GuestView&&HasTeam;
                if (clearTeam.gameObject.activeSelf!=show)
                {
                    clearTeam.gameObject.SetActive(show);
                    status.gameObject.SetActive(!show);
                    if (!show&&activePrompt==clearPrompt) DismissPrompt();
                }
                if (browser.TeamPage&&!PromptOpen) browser.unread=false;
                sourceDot.SetActive(browser.unread);
                teamDot.SetActive(browser.unread);
                if (displayedRevision!=browser.teamRevision)
                {
                    displayedRevision=browser.teamRevision;
                    teamTab.gameObject.SetActive(HasTeam);
                    Label(Require<T17Text>(teamTab.transform,"Title"),Words.Get(Word.TeamPicks)+" "+browser.suggestions.Count);
                    UpdateFavoriteCount();
                    float start=HasTeam?410:0;
                    float pitch=(Right-Left+10-start)/favoriteFilters.Length;
                    for(int i=0;i<favoriteFilters.Length;i++)
                    {
                        var button=favoriteFilters[i];
                        Place(button.transform,start+pitch*i,0,pitch-10,54);
                        Place(button.transform.Find("Face"),0,0,pitch-10,54);
                        Place(button.transform.Find("Depth"),0,5,pitch-10,54);
                        Place(button.transform.Find("Title"),6,1,pitch-22,52);
                    }
                    if (!Diy&&browser.group==0&&bound==browser.rows) LinkColumns();
                }
                if (!show) return;
                clearTeam.navigation=new Navigation {mode=Navigation.Mode.Explicit,
                    selectOnUp=teamTab,selectOnLeft=CurrentCard,selectOnDown=enterFocusable?enterButton:null};
                var nav=enterButton.navigation;
                nav.selectOnUp=clearTeam;
                enterButton.navigation=nav;
                nav=teamTab.navigation;
                nav.selectOnLeft=clearTeam;
                teamTab.navigation=nav;
            }

            static string SeatNames(int mask)
            {
                var names=new List<string>();
                for(int i=0;i<4;i++) if ((mask&(1<<i))!=0) names.Add((i+1)+"P");
                return string.Join(" / ",names.ToArray());
            }

            internal void NotifyTeam(Level level,int seat)
            {
                float now=Time.unscaledTime;
                if (now>=toastUntil)
                {
                    toastCount=toastPlayers=0;
                    toastStart=now;
                    GameUtils.TriggerAudio(GameOneShotAudioTag.UIHighlight,LayerMask.NameToLayer("Administration"));
                }
                toastUntil=now+5;
                toastCount++;
                toastPlayers|=1<<seat;
                Label(toastTitle,Words.Format(Word.SuggestedBy,SeatNames(toastPlayers)));
                Label(toastDetail,toastCount>1?Words.Levels(toastCount,true):
                    level==null?Words.Get(Word.TeamPicks):(level.IsDiy?level.DiySet.Name:level.Pack.Name)+" · "+level.Name);
            }

            void PaintToast()
            {
                float now=Time.unscaledTime;
                bool show=now<toastUntil&&!PromptOpen;
                toast.gameObject.SetActive(show);
                if (!show) return;
                var board=toast.transform.parent;
                float room=720;
                if (legendBackground)
                {
                    var bg=legendBackground;
                    room=1816-board.InverseTransformPoint(bg.TransformPoint(new Vector3(bg.rect.xMax,0))).x;
                }
                float width=Mathf.Clamp(room,300,600);
                float scale=width/540;
                float slide=Mathf.Clamp01(1-(now-toastStart)*5);
                toast.alpha=Mathf.Clamp01((toastUntil-now)*3);
                Place(toast.transform,1836-width/2-270+slide*slide*(width+90),room<300?830:961,540,94);
                toast.transform.localScale=new Vector3(scale,scale,1);
            }
        }
    }
}
