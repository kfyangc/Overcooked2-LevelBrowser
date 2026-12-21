#if GUEST_PREVIEW
using Steamworks;
using UnityEngine;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        // Local UI preview only. Never override the game's connection role.
        bool previewGuest;

        internal static bool CanPreviewGuest(bool lobbyActive,bool inSession,int players) =>
            !lobbyActive&&!inSession&&players==1;

        void UpdateGuestPreview()
        {
            bool toggle=(visible||previewGuest)&&Input.GetKeyDown(KeyCode.F8)&&
                (Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl))&&
                (Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift));
            if (!previewGuest&&!toggle) return;
            if (!CanPreviewGuest(HasLobby,DiyModes.IsInSession(),Players)||mapRoot||!FrontendReady)
            {
                if (previewGuest) LeaveView();
                return;
            }
            if (toggle&&!Frozen&&panel!=null&&!panel.ChangingChef&&!T17DialogBoxManager.HasAnyOpenDialogs())
            {
                if (previewGuest)
                {
                    bool reopen=visible;
                    LeaveView();
                    if (reopen) Open();
                    return;
                }
                previewGuest=true;
                latestView=HostListView();
                if (latestView.Length==0) latestView=HostView();
                guestMode=(int)EffectiveMode(Target);
                Close();
            }
            else if (!previewGuest||!restoreGuest) return;
            ApplyGuestView(default(CSteamID),latestView,guestMode.ToString());
        }
    }
}
#endif
