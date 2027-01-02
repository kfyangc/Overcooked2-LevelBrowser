# LevelBrowser

Browse the campaign, DLC and custom kitchens in *Overcooked! 2*, compare progress across three save slots and launch a level from the same screen.

[中文说明](README_CN.md) · [Release Notes](docs/releases/) · [Downloads](https://github.com/kfyangc/Overcooked2-LevelBrowser/releases)

## Requirements

- *Overcooked! 2* on Steam for Windows with **BepInEx 5**.
- For custom levels only, install [OC2DIYLevel](https://github.com/gua248/Overcooked2-LevelEditor) and the level sets you want to play.
- From DIYLevel 0.12.0, LevelBrowser uses native set checks. On all supported versions, visible covers load in the background from each set’s `info` bundle. DIYLevelFastInit is no longer required. As in the DIYLevel 0.12 menu, both `uid` and `baseUID` must parse as GUIDs for solo and multiplayer launches.

**Disable OC2DIYLevel-ExperienceOptimization (体验优化) before installing LevelBrowser.** Both plugins change how the game selects and synchronizes modes. BepInEx skips LevelBrowser if it detects the other plugin.

## Features

- **Pick a kitchen by its preview.** Browse official campaigns and DIY sets, check star requirements and see what unlocks a hidden kitchen. Reaching a star threshold never spends stars.
- **Throne Rooms.** Clearing a kitchen in normal mode through LevelBrowser records the connecting Throne Room in the active save. In DLC campaigns this includes the opening after the first clear and the finale required for New Game+. The base campaign ending remains manual. Use the Throne Room card to watch the latest available scene.
- **Keep favorite levels together.** Mix official and DIY levels in one list. Pin whole DIY sets to the top of the DIY library without adding them to favorites. Search by level, set or author.
- **Compare saves.** See each participating player's scores and stars across three slots. In Survival, compare best times instead. The DIY library shows the host's total stars across installed sets, then the selected set's total when you open it.
- **Play together.** Follow the host, browse independently or suggest a level. Check which DIY sets and mod versions your teammates have before starting.
- **Resume browsing.** After a regular round, LevelBrowser tries to return to the card you launched, including inside favorites and DIY sets.
- **Use the game's language.** The interface and button prompts follow the game’s language and active input device. All 12 game languages are supported.

## Installation, Upgrade & Rollback

1. Close the game. If upgrading, back up the previous `LevelBrowser.dll` outside `BepInEx/plugins/`.
2. Download `LevelBrowser.dll` from [GitHub Releases](https://github.com/kfyangc/Overcooked2-LevelBrowser/releases) and put it in the game's `BepInEx/plugins/` directory.
3. Open **Story Mode → Official levels**. With DIYLevel installed, the entry is **Story Mode → Kitchens**.

To uninstall, close the game and remove `LevelBrowser.dll`. To roll back, restore the previous DLL. Keep your configuration and DIY survival files if you want to retain favorites, pinned sets and personal bests.

Let the catalog finish loading once before updating your maps. LevelBrowser migrates matching favorites, pins and random pool choices to stable set IDs. Unmatched entries stay in your configuration. If you already updated a map, loading the old version once can restore the link. A kitchen whose internal scene name changed needs to be favorited again.

## Controls

| Action | Keyboard | Controller |
| --- | --- | --- |
| Move focus | Arrow keys | D-pad or left stick |
| Confirm | Space | A |
| Back | Esc | B |
| Favorite a level or pin a DIY set | F | X |
| Change save slot | E | Y |

Move up from the first row to reach the filters and tabs. Moving between tabs switches views immediately. Orange marks the current focus, dark blue the active selection and light blue the other options.

To search, select the DIY search field or click it, type a query and press Enter. Open a matching set to see the matching levels. Click **×** to see the entire set. Going back restores the outer search.

Solo players and hosts can use **Start random level** below the upper-left title. In the gear menu, open **Level pool** → **Official levels** to select Story Mode and individual owned DLC packs. Official packs start unchecked and local DIY sets start checked. **Select all** and **Clear all** affect only the current tab. Clear the DIY tab for an official-only pool. Confirmed selections are saved locally and persist across restarts.

Each eligible kitchen has an equal chance, excluding the previous draw when alternatives exist. Official kitchens must be playable with the previewed save and current player count. Throne rooms are excluded. Drawing clears the search and by default follows the usual start flow, including any save or version prompts. Missing or syncing DIY kitchens are excluded, and unreported catalogs do not restrict the draw.

To review the pick before starting, turn off **Start after random pick** in **Level pool** and confirm. **Pick random level** then selects a kitchen so you can draw again or start manually. This setting persists across restarts as `RandomAutoStart` in `[Browser]` and defaults to `true`.

## Hiding individual levels

Select a kitchen and click **Hide level** next to **My save** in the right panel. You can also move up from **Choose save** or **Select** and press Space or A. The change takes effect immediately. For five seconds, you can choose **Undo** in the lower right to restore the last level you hid. Guests can use this action in free browse.

Open **Hide levels** from the gear menu or next to **Level pool** on the DIY tab. Choose an official pack or DIY set, check the levels to hide, and confirm. If you opened the manager from settings, confirm there too. Your choices are saved locally across restarts.

Hidden levels disappear from browsing, search, favorites, suggestions and random draws. Your favorites and save progress are preserved. Under **Hidden**, uncheck individual levels or choose **Show all** to restore them, even if you hid every level in a set.

Guests see the host's list when following and use their own settings in free browse. Update LevelBrowser on both devices to sync filtered DIY lists.

## Saves & Game Modes

With a level selected, hosts can use **Choose save** to change slots and return to that level. **Select** starts the level, prompting for a save first if needed.

Each device confirms its own save slot the first time it plays a campaign in a lobby. Local players share a save. Each official campaign has its own slots, while all DIY sets share three slots. Changing slots requires a new confirmation. An empty slot is created only when the game starts loading the level.

The host chooses Normal, Practice or Survival. Unsupported DIY kitchens use Normal. Official progression stays in the game's saves. DIYLevel handles custom levels and their regular scores.

All supported versions use each set’s `metadata.json`. LevelBrowser rebuilds missing or stale metadata from the `info` bundle in the background. Read-only sets can still use in-memory data.

Each player chooses a DIY slot number once per lobby. Choosing slot 1 in set A also selects slot 1 in set B, even when that slot is empty. Changing the number applies to all DIY sets.

DIYLevel 0.12.0 uses a separate save for each set and slot. LevelBrowser follows its fallback to the shared save if the set file is absent. The star total counts each scene once per save file.

When the host runs DIYLevel earlier than 0.12, guests on 0.12 can reuse their confirmed DIY slot number. If the native picker shows “No preview”, guests can still choose a slot manually. DIYLevel loads the save for that set when the kitchen opens.

On all supported versions, LevelBrowser stores the best survival time per scene across all sets in `DIYLevel_SaveFile_Survival_0.save` through `DIYLevel_SaveFile_Survival_2.save`. These correspond to slots 1–3. Include them when backing up or moving your saves.

## Multiplayer

Use the same LevelBrowser version for shared browsing, recommendations and independent save selection. The game host must also own the Steam lobby.

- **Guests** follow the host by default. Click **Browse freely** in the lower right or press **Space / A** to browse independently. Press **Space / A** on a level to suggest it. Press **Esc / B** to back out and resume following. Only the host can start a level.
- **The lower-left back arrow** works like **Esc / B**. It returns free-browsing guests from a DIY kitchen list to the collection list and hides the browser while following the host. Guests can also click **Hide browser** in the upper left and use **Return to kitchens** in the same corner to resume. While hidden, guests use the game's save picker. The button disappears when the host closes the browser or the guest leaves the lobby.
- **Host favorites** shows the host's current filter and order, including both official and DIY kitchens available locally. The heart in the source label marks a host favorite. The upper-right heart and **F / X** still refer to your own favorites. Browse freely to see your own list.
- **DIY collections** follow the host's displayed order, including search results and read-only orange pins. Missing packs keep their positions as team-only cards. Free browsing restores your own catalog and pins.
- **Hosts** can review suggestions under **Favorites & picks → Team picks**. Each guest can suggest a level every two seconds. The lobby keeps up to 40 distinct levels and groups teammates’ votes for the same level.
- **DIY compatibility** is checked for the selected kitchen. A known missing level or an ongoing catalog sync blocks launch. All local packs stay visible even when a teammate has not reported their catalog. Packs available only to teammates appear at the end for reference. If versions differ, confirm again within five seconds to proceed. LevelBrowser shares catalog details and scores for viewed levels through Steam, without transferring level files or complete saves.
- **Mod versions** in the DIY panel include DIYLevelFastInit (Faster Loading) for each player. A question mark means no version was reported. FastInit is optional and its version never blocks launch.
- **DIY version checks** use scene names to distinguish maps that share a template ID. If an older catalog reports only a version ID, LevelBrowser can match that ID against the installed map. Older LevelBrowser builds may combine several maps into one report and lose the link between scenes and versions. Update LevelBrowser on both the host and guests if this causes a version warning.
- **Players without LevelBrowser** use the game's save selection. Their current scores appear only after the game synchronizes them. Mixed lobbies retain the world map. Solo and fully modded sessions can skip it after a regular round once saving is confirmed.

## Configuration

Use the gear on the upper-left title panel to change your local settings and level pool, including while following a host. Confirm to save or cancel to discard changes. A guest's choices do not change the host's settings or pool.

Edit `[Browser]` in `BepInEx/config/oc2.levelbrowser.cfg`. The `InitialFocus` setting applies when opening the browser from the main menu. Returning from a level or following a host preserves the relevant selection.

| Value | Starting focus |
| --- | --- |
| `Official` (default) | Official levels tab |
| `Favorites` | Favorites tab |
| `DIY` | DIY tab, or Official levels if DIYLevel is unavailable |
| `FirstCard` | First card in the story campaign |

`EarlyFourStars` defaults to `false`. Set it to `true` to enable New Game+ on the selected official campaign or DLC save when starting a normal kitchen through LevelBrowser. Fourth stars count toward star requirements. Existing scores, earned stars and prerequisites stay intact. **Once saved, the unlock persists even if you disable the option or remove the plugin.** Back up your save if you want to undo it.

In co-op, the host's save determines the star rating available for the round. Guests who want early four-star credit on their own saves must also enable the option and choose a save slot. DIY levels, practice and survival do not trigger this setting.

`SkipExitConfirmation` defaults to `false`. Set it to `true` to exit the level browser immediately when pressing Back at the top level instead of showing the exit confirmation prompt.

`StoryEntryAtTop` defaults to `false`. Keep it `false` to place the Story Mode menu entry at the bottom, or set it to `true` to place it first above Continue.

## Known Limits & Troubleshooting

Cross-platform play is unverified. Retries, mandatory opening levels and special story sequences may follow the game's original flow. If a save changes after confirmation, the game may ask you to select it again.

If the browser fails to open or return, check `BepInEx/LogOutput.log` for `[NativePanel]` and `[Return]`. For loading or save selection issues, look for `[Launch]`, `[Picker]` and `[Map]`.

## Build & Offline Checks

With the .NET SDK and BepInEx 5 installed, run these commands in PowerShell from the repository root. When prompted, enter the game directory containing `Overcooked2_Data` and `BepInEx`.

```powershell
$gameDir = Read-Host 'Overcooked! 2 installation directory'
dotnet build -c Release "-p:GameDir=$gameDir"
if ($LASTEXITCODE -eq 0) {
    powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File ./tests/Check.ps1 -Configuration Release -GameDir $gameDir
}
```

The plugin is built at `bin/Release/LevelBrowser.dll`. Offline checks cover game interfaces, unlock rules, card data and translations. They do not launch the game or test scene transitions, controller input, network play or save writes.

For local debugging, replace `Release` with `Debug` in both commands and use `bin/Debug/LevelBrowser.dll`. Open the browser from the solo main menu and press Ctrl+Shift+F8 to toggle guest preview. Release builds omit both the shortcut and guest preview code.
