using System;
using System.Collections.Generic;
using System.Text;
using GameModes;
using Steamworks;
using UnityEngine;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        const string FavoriteViewKey=Channel+"favorites.p1";
        readonly RoomDocument localFavorites=new RoomDocument();
        string sentFavorites,largeFavorites;
        FavoriteSnapshot sharedFavorites;
        bool MissingHostFavorite => watching&&group==0&&sharedFavorites!=null&&
            sharedFavorites.SelectedKey!=null&&(rows.Count==0||rows[index].Key!=sharedFavorites.SelectedKey);

        sealed class FavoriteSnapshot
        {
            public string[] Order;
            public string Data,SelectedKey;
            public readonly Dictionary<string,int> Stars=new Dictionary<string,int>();
            public int Filter,Slot;
            public Dictionary<string,CardState> Cards;
        }

        // Only the displayed list is shared. Keep the cursor separate so scrolling
        // through a long list never invalidates its in-flight document.
        string FavoriteView(bool preview)
        {
            if (!visible||!Owner||group!=0||InDiy||TeamPage)
            {
                largeFavorites=localFavorites.Token=null;
                localFavorites.Packet=null;
                return "";
            }
            int slot=rows.Exists(l=>l.IsDiy)?LocalSlot(15):0;
            int total=Target?.IsDiy==true?diyCatalog.StarTotal(Target.DiySet,slot):-1;
            string header="F|"+index+"|"+(int)EffectiveMode(Target)+"|"+top+"|"+total+"|";
            var stars=new StringBuilder(rows.Count);
            foreach (var row in rows)
                stars.Append(row.IsDiy?diyCatalog.Stars(row.Kitchen,slot):0);
            string data=favoriteFilter+"|"+slot+"|"+string.Join(",",rows.ConvertAll(l=>l.Key).ToArray())+
                "|"+stars+"|"+EncodeCards();
            if (preview||header.Length+data.Length<=7800) return header+data;
            if (largeFavorites!=data)
            {
                largeFavorites=data;
                localFavorites.Set('F',data);
                if (localFavorites.Packet==null) Logger.LogWarning("[Favorites] List exceeds room document limit");
            }
            return localFavorites.Packet==null?"":header+localFavorites.Token;
        }

        static string FavoriteToken(string view)
        {
            if (string.IsNullOrEmpty(view)||!view.StartsWith("F|",StringComparison.Ordinal)) return null;
            string token=view.Substring(view.LastIndexOf('|')+1);
            return RoomDocument.Valid(token,'F')?token:null;
        }

        string ReadFavoriteView(CSteamID owner)
        {
            string view=SteamMatchmaking.GetLobbyMemberData(lobby,owner,FavoriteViewKey);
            if (string.IsNullOrEmpty(view)||view.Length>8000||!view.StartsWith("F|",StringComparison.Ordinal)) return null;
            string token=FavoriteToken(view);
            if (token==null) return view;
            TransferPeer peer;
            if (!transferPeers.TryGetValue(owner.m_SteamID,out peer)||peer.Favorites.Token!=token||
                !peer.Favorites.Complete) return null;
            return view.Substring(0,view.Length-token.Length)+peer.FavoriteData;
        }

        static FavoriteSnapshot DecodeFavorites(string data)
        {
            var fields=data.Split('|');
            var result=new FavoriteSnapshot { Data=data };
            if (fields.Length!=5||!int.TryParse(fields[0],out result.Filter)||result.Filter<0||result.Filter>2||
                !int.TryParse(fields[1],out result.Slot)||result.Slot<0||result.Slot>2) return null;
            result.Order=fields[2].Length==0?new string[0]:fields[2].Split(',');
            if (fields[3].Length!=result.Order.Length) return null;
            result.Cards=DecodeCards(fields[4]);
            if (result.Cards==null) return null;
            var unique=new HashSet<string>();
            for (int i=0;i<result.Order.Length;i++)
            {
                string key=result.Order[i];
                if (!unique.Add(key)) return null;
                int stars=fields[3][i]-'0';
                if (key.StartsWith("diy:",StringComparison.Ordinal))
                {
                    if (result.Filter==1||stars<0||stars>4) return null;
                    result.Stars.Add(key,stars);
                }
                else if (result.Filter==2||stars!=0||!result.Cards.ContainsKey(key)) return null;
            }
            return result;
        }

        bool FollowFavorites(string view)
        {
            var parts=view.Split(new[]{'|'},6);
            int cursor,kind,scroll,total;
            if (parts.Length!=6||!int.TryParse(parts[1],out cursor)||cursor<0||
                !int.TryParse(parts[2],out kind)||kind<0||kind>2||
                !int.TryParse(parts[3],out scroll)||scroll<0||
                !int.TryParse(parts[4],out total)||total< -1) return false;
            bool reuse=watching&&visible&&group==0&&sharedFavorites?.Data==parts[5];
            var snapshot=reuse?sharedFavorites:DecodeFavorites(parts[5]);
            if (snapshot==null||cursor>=Math.Max(1,snapshot.Order.Length)) return false;
            if (!watching||!visible) ReadCatalog();
            watching=true;
            sharedFavorites=snapshot;
            snapshot.SelectedKey=snapshot.Order.Length==0?null:snapshot.Order[cursor];
            if (!reuse)
            {
                sharedPins=new HashSet<string>(snapshot.Order);
                hostCards.Clear();
                foreach (var pair in snapshot.Cards) hostCards.Add(pair.Key,pair.Value);
                favoriteFilter=DiyLibrary.Installed?snapshot.Filter:0;
                SelectGroup(0);
            }
            hostDiyMode=kind;
            hostDiySlot=snapshot.Slot;
            hostDiyStars=total;
            index=Math.Max(0,rows.FindIndex(l=>l.Key==snapshot.SelectedKey));
            top=Mathf.Clamp(scroll,0,LastTop);
            KeepVisible();
            mode=(Kind)kind;
            revision++;
            seenView=view;
            if (!visible) Show();
            return true;
        }
    }
}
