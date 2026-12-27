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
            const int NoticeLimit=3;
            const float NoticeWidth=420,NoticeHeight=32;
            sealed class Notice
            {
                internal string Key,Title;
                internal int Authors;
                internal float Until;
                internal CanvasGroup Group;
                internal T17Text Text;
            }
            Transform noticeBoard;
            readonly List<Notice> notices=new List<Notice>(NoticeLimit);
            bool HasTeam => browser.VisibleSuggestions>0;
            T17Button ActiveFilter => browser.favoriteFilter==TeamFilter?teamTab:favoriteFilters[browser.favoriteFilter];

            internal void ChangeFollow()
            {
                quickHide.Clear();
                RefreshRandomActions();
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
                });
                clearCancel=Option(dialog,"Cancel",Words.Get(Word.Cancel),320,94,258,DismissPrompt);
                clearOptions=new[]{ok,clearCancel};
                LinkOptions(clearOptions,true);

                noticeBoard=board;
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
                    Label(Require<T17Text>(teamTab.transform,"Title"),Words.Get(Word.TeamPicks)+" "+browser.VisibleSuggestions);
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
                    selectOnUp=HideAction??teamTab,selectOnLeft=CurrentCard,selectOnDown=chooseSaveButton.gameObject.activeSelf?
                        chooseSaveButton:enterFocusable?enterButton:null};
                if (HideAction)
                {
                    var hideNav=hideLevelButton.navigation;
                    hideNav.selectOnDown=clearTeam;
                    hideLevelButton.navigation=hideNav;
                }
                if (chooseSaveButton.gameObject.activeSelf)
                {
                    var saveNav=chooseSaveButton.navigation;
                    saveNav.selectOnUp=clearTeam;
                    chooseSaveButton.navigation=saveNav;
                }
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

            void RemoveNotice(int index)
            {
                var group=notices[index].Group;
                notices.RemoveAt(index);
                group.gameObject.SetActive(false);
                Destroy(group.gameObject);
            }

            void OpenNotice(Notice notice)
            {
                var b=browser;
                if (Time.unscaledTime>=notice.Until||!b.authors.ContainsKey(notice.Key)||b.Frozen||
                    b.visibility.Hidden.Contains(notice.Key)||b.FindKitchen(notice.Key)==null) return;
                if (b.watching) b.ToggleFollow();
                if (b.watching) return;
                b.favoriteFilter=TeamFilter;
                if (Source!=0) SwitchSource(0);
                else b.SelectGroup(0);
                keepPackFocus=keepFilterFocus=false;
                int target=b.rows.FindIndex(l=>l.Key==notice.Key);
                if (target<0) return;
                b.index=target;
                b.KeepVisible();
                Rebind();
                if (CurrentCard) Focus();
                int index=notices.IndexOf(notice);
                if (index>=0) RemoveNotice(index);
            }

            internal void NotifyTeam(Level level)
            {
                if (level==null||browser.visibility.Hidden.Contains(level.Key)) return;
                float now=Time.unscaledTime;
                var item=notices.Find(n=>n.Key==level.Key);
                if (item!=null) notices.Remove(item);
                else
                {
                    if (notices.Count==0)
                        GameUtils.TriggerAudio(GameOneShotAudioTag.UIHighlight,LayerMask.NameToLayer("Administration"));
                    if (notices.Count==NoticeLimit) RemoveNotice(notices.Count-1);
                    var box=Box(noticeBoard,"TeamNotice",0,0,NoticeWidth,NoticeHeight,14,Rgb(0xffce68),Rgb(0xffa53b));
                    item=new Notice {
                        Key=level.Key,
                        Title=(level.IsDiy?level.DiySet.Name:level.Pack.Name)+" · "+level.Name,
                        Group=box.gameObject.AddComponent<CanvasGroup>(),
                        Text=TextAt(box.transform,12,0,NoticeWidth-46,NoticeHeight,20)
                    };
                    item.Text.alignment=TextAnchor.MiddleLeft;
                    item.Text.horizontalOverflow=HorizontalWrapMode.Wrap;
                    TextAt(box.transform,NoticeWidth-33,0,26,NoticeHeight,22,">");
                    box.raycastTarget=true;
                    box.gameObject.AddComponent<PointerAction>().Click=()=>PersonalAction(()=>OpenNotice(item));
                    box.gameObject.SetActive(false);
                }
                item.Until=now+5;
                item.Authors=0;
                notices.Insert(0,item);
            }

            void PaintToast()
            {
                float now=Time.unscaledTime;
                if (notices.Count==0) return;
                bool show=!browser.Frozen&&(!browser.watching||browser.canBrowse&&browser.guestRequest==null);
                float room=720;
                if (legendBackground)
                {
                    var bg=legendBackground;
                    room=1816-noticeBoard.InverseTransformPoint(bg.TransformPoint(new Vector3(bg.rect.xMax,0))).x;
                }
                float width=Mathf.Clamp(room,300,NoticeWidth);
                for(int i=notices.Count-1;i>=0;i--)
                {
                    var item=notices[i];
                    int mask;
                    if (now>=item.Until||browser.visibility.Hidden.Contains(item.Key)||!browser.authors.TryGetValue(item.Key,out mask))
                    {
                        RemoveNotice(i);
                        continue;
                    }
                    var group=item.Group;
                    bool visible=show&&(!UndoAction||i==0);
                    group.gameObject.SetActive(visible);
                    if (!visible) continue;
                    if (item.Authors!=mask)
                    {
                        item.Authors=mask;
                        Label(item.Text,Words.Format(Word.SuggestedBy,SeatNames(mask))+"   "+item.Title);
                    }
                    group.alpha=Mathf.Clamp01((item.Until-now)*4);
                    Place(group.transform,Right-(width+NoticeWidth)/2,1028-i*36,NoticeWidth,NoticeHeight);
                    group.transform.localScale=new Vector3(width/NoticeWidth,1,1);
                }
            }
        }
    }
}
