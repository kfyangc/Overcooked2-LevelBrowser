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
            readonly PanelGraphic[] versionRowHeaders = new PanelGraphic[BrowserRow + 2];
            readonly T17Text[] versionRowTexts = new T17Text[BrowserRow + 2];
            readonly PanelGraphic[,] versionTiles = new PanelGraphic[4, BrowserRow + 2];
            readonly T17Text[,] versionLabels = new T17Text[4, BrowserRow + 2];
            string[] localVersions;
            int versionColumns;

            const float VersionRowStep = 52, VersionRowHeight = 48;

            void CreateVersionTable(Transform parent)
            {
                localVersions = LocalVersions(browser.Info.Metadata.Version.ToString());
                // Keep a neutral light surface behind semantic status cells so
                // Missing (red) and Mismatch (yellow) stay distinct under any mode theme.
                versionTable = Box(parent, "ModVersions", 14, 166, 394, 409, 12, Rgb(0xf7f9fb)).gameObject;
                var titles = new[]
                {
                    Words.Get(Word.ModDependencies),
                    "BepInEx",
                    Words.Get(Word.ModDiyLevel),
                    Words.Get(Word.ModRuntime),
                    Words.Get(Word.ModFastInit),
                    Words.Get(Word.ModDisconnectFix),
                    Words.Get(Word.ModLevelBrowser)
                };
                var t = versionTable.transform;
                for (int row = 0; row < titles.Length; row++)
                {
                    var label = versionRowHeaders[row] = Box(t, "Mod", 0, row * VersionRowStep, 112, VersionRowHeight, 8, Deep);
                    var text = versionRowTexts[row] = TextAt(label.transform, 4, 0, 104, VersionRowHeight, 19, titles[row]);
                    text.color = Color.white;
                    for (int col = 0; col < 4; col++)
                    {
                        var cell = versionTiles[col, row] = Box(t, "Version", 0, 0, 66, VersionRowHeight, 8, Deep);
                        var cellText = versionLabels[col, row] = TextAt(cell.transform, 1, 0, 64, VersionRowHeight, 20);
                        if (row == 0) { Label(cellText, (col + 1) + "P"); cellText.color = Color.white; }
                    }
                }
                TextAt(t, 0, 374, 394, 30, 17, Words.Get(Word.VersionLegend)).color = Ink;
            }

            void PaintVersionTableTheme(ModeTheme theme)
            {
                for (int row = 0; row < versionRowHeaders.Length; row++)
                {
                    if (versionRowHeaders[row]) versionRowHeaders[row].Fill(theme.Top, theme.Bottom);
                    if (versionRowTexts[row]) versionRowTexts[row].color = theme.Text;
                }
                for (int col = 0; col < 4; col++)
                {
                    if (versionTiles[col, 0]) versionTiles[col, 0].Fill(theme.Top, theme.Bottom);
                    if (versionLabels[col, 0]) versionLabels[col, 0].color = theme.Text;
                }
            }

            void RefreshVersionTable()
            {
                var reports = browser.RemoteVersionReports();
                var users = ClientUserSystem.m_Users;
                int count = Math.Min(4, users.Count);
                int columns = Math.Max(1, count);
                if (versionColumns != columns)
                {
                    versionColumns = columns;
                    float width = 282f / columns;
                    for (int col = 0; col < 4; col++)
                    for (int row = 0; row <= BrowserRow + 1; row++)
                    {
                        var cell = versionTiles[col, row];
                        cell.gameObject.SetActive(col < columns);
                        if (col >= columns) continue;
                        Place(cell.transform, 115 + col * width, row * VersionRowStep, width - 3, VersionRowHeight);
                        Place(versionLabels[col, row].transform, 2, 0, width - 7, VersionRowHeight);
                    }
                }
                for (int col = 0; col < columns; col++)
                {
                    bool local = count == 0 || users._items[col] != null && users._items[col].IsLocal;
                    var values = local ? localVersions : reports[col] ?? new string[BrowserRow + 1];
                    if (!local && users._items[col] != null && values[BrowserRow] == null)
                        values[BrowserRow] = browser.RemoteBrowserVersion(col);
                    for (int row = 0; row <= BrowserRow; row++)
                    {
                        string value = values[row];
                        bool known = value != null, missing = value == "";
                        bool comparable = known && !missing && !string.IsNullOrEmpty(localVersions[row]);
                        bool different = comparable && value != localVersions[row];
                        Color color = missing ? Rgb(0xffdfe0) : different ? Rgb(0xffebbe) :
                            comparable ? Rgb(0xc5f3e6) : Rgb(0xdceaf2);
                        versionTiles[col, row + 1].Fill(color, color);
                        var text = versionLabels[col, row + 1];
                        text.color = missing ? Rgb(0x9e3246) : different ? Rgb(0x8c550d) : comparable ? Rgb(0x116657) : Ink;
                        Label(text, missing ? Words.Get(Word.Missing) : value ?? "?");
                    }
                }
            }
        }
    }
}
