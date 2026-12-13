using System;
using Team17.Online;
using UnityEngine;
using static LevelBrowser.DiyLibrary;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        sealed partial class NativePanel
        {
            GameObject versionTable;
            readonly PanelGraphic[,] versionTiles=new PanelGraphic[4,BrowserRow+2];
            readonly T17Text[,] versionLabels=new T17Text[4,BrowserRow+2];
            string[] localVersions;
            int versionColumns;

            void CreateVersionTable(Transform parent)
            {
                localVersions=LocalVersions(browser.Info.Metadata.Version.ToString());
                versionTable=Box(parent,"ModVersions",14,166,394,409,12,Ice).gameObject;
                var titles=new[]{"Mod", "BepInEx","DIYLevel","Runtime","FastInit",
                    Local("长消息修复","Message fix"),Local("体验优化","Experience"),"LevelBrowser"};
                var t=versionTable.transform;
                for(int row=0;row<titles.Length;row++)
                {
                    var label=Box(t,"Mod",0,row*47,112,44,8,Deep);
                    TextAt(label.transform,4,0,104,44,19,titles[row]).color=Color.white;
                    for(int col=0;col<4;col++)
                    {
                        var cell=versionTiles[col,row]=Box(t,"Version",0,0,66,44,8,Deep);
                        var text=versionLabels[col,row]=TextAt(cell.transform,1,0,64,44,20);
                        if (row==0) { Label(text,(col+1)+"P"); text.color=Color.white; }
                    }
                }
                TextAt(t,0,378,394,30,17,Local("黄色  版本不同     红色  未安装     ?  未上报",
                    "Amber = different    Red = missing    ? = unknown")).color=Ink;
            }

            void RefreshVersionTable()
            {
                var reports=library.VersionReports();
                var users=ClientUserSystem.m_Users;
                int count=Math.Min(4,users.Count);
                int columns=Math.Max(1,count);
                if (versionColumns!=columns)
                {
                    versionColumns=columns;
                    float width=282f/columns;
                    for(int col=0;col<4;col++)
                    for(int row=0;row<=BrowserRow+1;row++)
                    {
                        var cell=versionTiles[col,row];
                        cell.gameObject.SetActive(col<columns);
                        if (col>=columns) continue;
                        Place(cell.transform,115+col*width,row*47,width-3,44);
                        Place(versionLabels[col,row].transform,2,0,width-7,44);
                    }
                }
                for(int col=0;col<columns;col++)
                {
                    bool local=count==0||users._items[col]!=null&&users._items[col].IsLocal;
                    var values=local?localVersions:reports[col]??new string[BrowserRow+1];
                    if (!local&&users._items[col]!=null) values[BrowserRow]=browser.RemoteBrowserVersion(col);
                    for(int row=0;row<=BrowserRow;row++)
                    {
                        string value=values[row];
                        bool known=value!=null, missing=value=="";
                        bool comparable=known&&!missing&&!string.IsNullOrEmpty(localVersions[row]);
                        bool different=comparable&&value!=localVersions[row];
                        Color color=missing?Rgb(0xffdfe0):different?Rgb(0xffebbe):
                            comparable?Rgb(0xc5f3e6):Rgb(0xdceaf2);
                        versionTiles[col,row+1].Fill(color,color);
                        var text=versionLabels[col,row+1];
                        text.color=missing?Rgb(0x9e3246):different?Rgb(0x8c550d):comparable?Rgb(0x116657):Ink;
                        Label(text,missing?Local("未安装","Missing"):value??"?");
                    }
                }
            }
        }
    }
}
