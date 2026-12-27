using System;
using Steamworks;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        // Preserve the original favorites key for guests that only understand F views.
        const string ListViewKey=Channel+"favorites.p1";
        readonly RoomDocument localList=new RoomDocument();
        string sentList,largeList;

        // Only the displayed list is shared. Keep the cursor separate so scrolling
        // through a long list never invalidates its in-flight document.
        string HostListView()
        {
            string view="";
            if (visible&&Owner)
            {
                if (InDiy) view=panel.CollectionList();
                else if (group==0&&!TeamPage) view=FavoriteView();
            }
            if (localList.Packet!=null&&ListToken(view)==null)
            {
                largeList=localList.Token=null;
                localList.Packet=null;
            }
            return view;
        }

        string ListPayload(string header,string data)
        {
#if GUEST_PREVIEW
            if (previewGuest) return header+data;
#endif
            if (header.Length+data.Length<=7800) return header+data;
            if (largeList!=data)
            {
                largeList=data;
                localList.Set('F',data);
                if (localList.Packet==null) Logger.LogWarning("[RoomTransfer] Host list exceeds room document limit");
            }
            return localList.Packet==null?"":header+localList.Token;
        }

        // M and K add visible scene lists for collection covers and the open kitchen grid.
        // Older peers can still follow the cursor through ViewKey.
        static bool IsListView(string view) => !string.IsNullOrEmpty(view)&&
            (view.StartsWith("F|",StringComparison.Ordinal)||view.StartsWith("L|",StringComparison.Ordinal)||
             view.StartsWith("M|",StringComparison.Ordinal)||view.StartsWith("K|",StringComparison.Ordinal));

        static string ListToken(string view)
        {
            if (!IsListView(view)) return null;
            string token=view.Substring(view.LastIndexOf('|')+1);
            return RoomDocument.Valid(token,'F')?token:null;
        }

        string ReadListView(CSteamID owner)
        {
            string view=SteamMatchmaking.GetLobbyMemberData(lobby,owner,ListViewKey);
            if (!IsListView(view)||view.Length>8000) return null;
            string token=ListToken(view);
            if (token==null) return view;
            TransferPeer peer;
            if (!transferPeers.TryGetValue(owner.m_SteamID,out peer)||peer.HostList.Token!=token||
                !peer.HostList.Complete)
            {
                // Do not briefly expose the unfiltered fallback while the host list is in transit.
                return view[0]=='M'||view[0]=='K'?"":null;
            }
            return view.Substring(0,view.Length-token.Length)+peer.ListData;
        }
    }
}
