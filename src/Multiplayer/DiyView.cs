using System;
using System.Collections.Generic;
using System.Text;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        // A collection may be installed in a completely different order on the
        // other machine. Resolve the host key against the local catalog.
        readonly Dictionary<string,int> diyStars=new Dictionary<string,int>();

        int hostDiyMode=-1,hostDiySlot=-1,hostDiyStars=-1;

        // Scene tokens are base64. Reserved non-base64 markers keep the old
        // three-field message readable by peers that only understand stars.
        internal static int ReadSetting(string entry)
        {
            return entry.Length==3&&(entry[0]=='@'||entry[0]=='#')&&entry[1]==':'&&entry[2]>='0'&&entry[2]<='2'?entry[2]-'0':-1;
        }

        internal static string SceneToken(string scene) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(scene));

        bool FollowDiy(string view)
        {
            if (!Installed) return false;
            var parts=view.Split('|');
            if (parts.Length!=3 || !parts[1].StartsWith("diy:",StringComparison.Ordinal)) return false;
            RefreshDiyCatalog();
            var level=FindKitchen(parts[1]);
            if (level==null) return false;
            diyStars.Clear();
            hostDiyMode=hostDiySlot=hostDiyStars=-1;
            foreach (var entry in parts[2].Split(','))
            {
                if (entry.StartsWith("@:",StringComparison.Ordinal)) { hostDiyMode=ReadSetting(entry); continue; }
                if (entry.StartsWith("#:",StringComparison.Ordinal)) { hostDiySlot=ReadSetting(entry); continue; }
                if (entry.StartsWith("*:",StringComparison.Ordinal))
                {
                    int stars;
                    if (int.TryParse(entry.Substring(2),out stars)&&stars>=0) hostDiyStars=stars;
                    continue;
                }
                int pos=entry.IndexOf(':');
                if (pos<=0||pos!=entry.Length-2) continue;
                int n=entry[pos+1]-'0';
                if (n>=0&&n<=4) diyStars[entry.Substring(0,pos)]=n;
            }
            if (!EnsureGuestPanel()) return false;
            var allowed=parts[0]=="K"?new HashSet<string>(diyStars.Keys):null;
            bool ok=panel.GoToKitchen(level.Key,parts[0]=="C",allowed);
            if (ok) seenView=view;
            return ok;
        }

        bool EnsureGuestPanel()
        {
            if (!watching||!visible)
            {
                ReadCatalog();
                watching=true;
                sharedPins=new HashSet<string>();
                SelectGroup(1);
                Show();
            }
            return visible&&panel!=null;
        }

        sealed partial class NativePanel
        {
            internal string DiyView(bool includeVisibleList=false)
            {
                if (Diy&&dirtyGrid) return "";
                var level=browser.Target;
                int slot=browser.LocalSlot(15);
                if (level==null||!level.IsDiy)
                {
                    var set=SelectedSet;
                    return set==null||set.Items.Count==0?"":"C|"+browser.RoomKitchenKey(set,set.Items[0])+
                        "|@:"+DiyModeIndex(null)+",#:"+slot+",*:"+library.StarTotal(null,slot);
                }
                string header=(includeVisibleList?"K|":"D|")+browser.RoomKitchenKey(level.DiySet,level.Kitchen)+"|";
                var result=new StringBuilder();
                result.Append("@:").Append(DiyModeIndex(level)).Append(",#:").Append(slot)
                    .Append(",*:").Append(library.StarTotal(level.DiySet,slot)).Append(',');
                foreach(var item in level.DiySet.Items)
                {
                    var token=SceneToken(item.Scene);
                    if (!includeVisibleList&&header.Length+result.Length+token.Length+3>7800) break;
                    result.Append(token).Append(':').Append(Rating(item)).Append(',');
                }
                return includeVisibleList?browser.ListPayload(header,result.ToString()):header+result;
            }

            internal int Rating(Kitchen item)
            {
                if (!browser.watching) return library.Stars(item,browser.LocalSlot(15));
                int stars;
                if (!Diy&&browser.sharedFavorites!=null)
                    return browser.sharedFavorites.Stars.TryGetValue(item.Key,out stars)?stars:0;
                return browser.diyStars.TryGetValue(SceneToken(item.Scene),out stars)?stars:0;
            }

            internal void LeaveDiy()
            {
                if (Diy) Official(1);
            }
        }
    }
}
