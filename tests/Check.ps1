param([string]$GameDir = 'D:/Games/Steam Games/steamapps/common/Overcooked! 2',
    [ValidateSet('Debug','Release')][string]$Configuration='Release')
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameDir 'Overcooked2_Data/Managed'
foreach ($name in @('UnityEngine.CoreModule','UnityEngine','UnityEngine.UI','Assembly-CSharp-firstpass','Assembly-CSharp')) {
    $asm = [Reflection.Assembly]::LoadFrom("$managed/$name.dll")
}
$plugin = [Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot/../bin/$Configuration/LevelBrowser.dll"))
$flags = [Reflection.BindingFlags]'NonPublic,Public,Instance,Static'
function Assert-BrowserCheck([bool]$Condition, [string]$Message) {
    if (!$Condition) { throw $Message }
    Write-Output "PASS $Message"
}
# Windows PowerShell resolves framework types against desktop .NET. Inspect
# the actual Unity Mono assemblies without loading them into the host CLR.
[void][Reflection.Assembly]::LoadFrom("$GameDir/BepInEx/core/Mono.Cecil.dll")
$module = [Mono.Cecil.ModuleDefinition]::ReadModule($plugin.Location)
try {
    $browser = $module.GetType('LevelBrowser.Browser')
    $pluginMetadata = $browser.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'BepInEx.BepInPlugin' }
    $advertisedVersion = ($browser.Fields | Where-Object Name -eq 'DisplayVersion').Constant
    Assert-BrowserCheck ($pluginMetadata.ConstructorArguments[2].Value -ceq $advertisedVersion.Split('-')[0]) 'BepInEx reports the numeric part of the displayed version'
    $init = ($browser.Methods | Where-Object Name -eq '.cctor').Body.Instructions
    $assigned = $false
    foreach ($instruction in $init) {
        if ($instruction.Operand -is [Mono.Cecil.FieldReference] -and $instruction.Operand.Name -eq 'Status') {
            if ($instruction.OpCode.Name -eq 'stsfld') { $assigned = $true }
            if ($instruction.OpCode.Name -eq 'ldsfld' -and !$assigned) {
                throw 'ConnectionStatus read before initialization'
            }
        }
    }
    Assert-BrowserCheck $assigned 'ConnectionStatus initialized before lobby lookup'
    $advertise = ($browser.Methods | Where-Object Name -eq 'Advertise').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($advertise -contains 'Token') -and ($advertise -contains 'SetLobbyMemberData')) 'Only revision tokens advertised for room documents'
    $sendDoc = ($browser.Methods | Where-Object Name -eq 'SendDocument').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($sendDoc -contains 'SendP2PPacket') -and ($sendDoc -notcontains 'SetLobbyMemberData')) 'Document payloads use dedicated Steam P2P transport'
    $receiveDoc = ($browser.Methods | Where-Object Name -eq 'ReceiveDocuments').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($receiveDoc -contains 'ReadP2PPacket') -and ($receiveDoc -contains 'TryGetValue') -and ($receiveDoc -contains 'Decode') -and ($receiveDoc -contains 'ApplyTeam')) 'Room peers deliver both catalogs and team history'
    $autoSlot=($browser.NestedTypes | Where-Object Name -like '<AfterSlotsLoaded>*').Methods |
        Where-Object Name -eq 'MoveNext'
    $calls=$autoSlot.Body.Instructions.Operand.Name
    Assert-BrowserCheck (($calls -contains 'OnSlotClicked') -and ($calls -notcontains 'TriggerSlotRoutine')) 'Native save element owns the click coroutine and its cancellation'
    Assert-BrowserCheck ($calls -contains 'SlotUnchanged') 'Recheck storage before submitting a cached native slot'
    Assert-BrowserCheck (!($browser.Methods | Where-Object Name -eq 'Draw')) 'No legacy browser renderer'
    $panel = $module.GetType('LevelBrowser.Browser/NativePanel')
    $openChef = ($panel.Methods | Where-Object Name -eq 'OpenChef').Body.Instructions
    $chefShow = $openChef | Where-Object { $_.Operand.Name -eq 'Show' }
    Assert-BrowserCheck ($chefShow.Previous.Previous.OpCode.Name -eq 'ldnull') 'Closing a chef child cannot reactivate the browser via its invoker'
    $frontendChef = $asm.GetType('FrontendChefMenu')
    Assert-BrowserCheck (($null -ne $frontendChef.GetField('m_tabPanel',$flags)) -and
        ($openChef.Operand -contains 'm_tabPanel') -and ($openChef.Operand.Name -contains 'SetValue')) 'Chef entry clears the tab panel retained from an earlier main menu visit'
    $storyEntry = $module.GetType('LevelBrowser.StoryEntry')
    Assert-BrowserCheck ($null -ne $storyEntry) 'Story menu entry has a dedicated tab controller'
    $refreshEntry=($browser.Methods | Where-Object Name -eq 'RefreshEntry').Body.Instructions
    $awakeConfigStrings=($browser.Methods | Where-Object Name -eq 'Awake').Body.Instructions.Operand
    Assert-BrowserCheck (($refreshEntry.Operand -contains 'DLC') -and ($refreshEntry.Operand.Name -contains 'get_Host') -and
        ($refreshEntry.Operand.Name -contains 'Initialize') -and ($refreshEntry.Operand.Name -contains 'Refresh') -and
        ($refreshEntry.Operand.Name -contains 'storyEntryAtTop') -and
        ($awakeConfigStrings -contains 'StoryEntryAtTop')) 'Story entry clones the bottom DLC row, follows host state, and honors StoryEntryAtTop'
    $entryInit=($storyEntry.Methods | Where-Object Name -eq 'Initialize').Body.Instructions
    $entryPlace=($storyEntry.Methods | Where-Object Name -eq 'Place').Body.Instructions.Operand.Name
    $entryRefresh=($storyEntry.Methods | Where-Object Name -eq 'Refresh').Body.Instructions.Operand.Name
    $entryResize=($storyEntry.Methods | Where-Object Name -eq 'Resize').Body.Instructions.Operand.Name
    $entryLink=($storyEntry.Methods | Where-Object Name -eq 'LinkNavigation').Body.Instructions.Operand.Name
    $entryUnlink=($storyEntry.Methods | Where-Object Name -eq 'UnlinkNavigation').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($entryInit.Operand -contains 'TicketNumber') -and
        ($entryInit.Operand.Name -contains 'Place') -and
        ($entryPlace -contains 'SetSiblingIndex') -and
        ($entryInit.Operand.Name -contains 'DestroyImmediate')) 'Story entry preserves the ticket layout and strips template triggers'
    Assert-BrowserCheck (($entryLink -contains 'NextOption') -and ($entryLink -contains 'PreviousOption') -and
        ($entryLink -contains 'm_BorderSelectables') -and ($entryUnlink -contains 'originalTop') -and
        ($entryUnlink -contains 'm_BorderSelectables') -and ($entryRefresh -contains 'Place')) 'Story entry supports top or bottom placement and restores first menu focus when hidden'
    Assert-BrowserCheck (($entryRefresh -contains 'get_spacing') -and ($entryRefresh -contains 'SetEventSystem') -and
        ($entryResize -contains 'get_ignoreLayout') -and ($entryResize -contains 'set_anchoredPosition') -and
        ($entryResize -contains 'set_offsetMin')) 'Story entry expands the ticket with layout spacing and shifts TicketNumber'
    Assert-BrowserCheck (($entryLink -contains 'set_selectOnUp') -and ($entryLink -contains 'set_selectOnDown') -and
        ($entryUnlink -contains 'set_selectOnUp') -and ($entryUnlink -contains 'set_selectOnDown')) 'Story entry links and unlinks bidirectional navigation'
    $destroyCalls=($browser.Methods | Where-Object Name -eq 'OnDestroy').Body.Instructions.Operand.Name
    Assert-BrowserCheck ($destroyCalls -contains 'Remove') 'Unloading browser cleans up the story entry tab'
    $header=($panel.Methods | Where-Object Name -eq 'RefreshLevelControls').Body.Instructions.Operand.Name
    $view=($panel.Methods | Where-Object Name -eq 'DiyView').Body.Instructions
    Assert-BrowserCheck (($header -contains 'get_Diy') -and ($header -contains 'DiyModeIndex') -and
        ($view.Operand -contains '|@:') -and ($view.Operand -contains ',#:')) 'Collection header shares host mode and save settings with guests'
    # T17StandaloneInputModule.ProcessMousePress only dispatches Click when the
    # object that handled Down is the closest click handler on release.
    $action = $plugin.GetType('LevelBrowser.PointerAction')
    foreach ($factory in 'CreateHeart','CreateCollectionCard','NotifyTeam') {
        $adds = ($panel.Methods | Where-Object Name -eq $factory).Body.Instructions.Operand.FullName
        Assert-BrowserCheck ([bool]($adds -match 'AddComponent<LevelBrowser.PointerAction>')) "$factory uses the nested action"
        $path = @($action,[T17Button])
        $press = $path | Where-Object { [UnityEngine.EventSystems.IPointerDownHandler].IsAssignableFrom($_) } | Select-Object -First 1
        $click = $path | Where-Object { [UnityEngine.EventSystems.IPointerClickHandler].IsAssignableFrom($_) } | Select-Object -First 1
        if (!$press) { $press=$click }
        Assert-BrowserCheck ($press -eq $click -and $click -eq $action) "$factory click dispatch (press=$press, release=$click)"
    }
    $notice=($panel.Methods | Where-Object Name -eq 'NotifyTeam').Body.Instructions.Operand.Name
    $openNotice=($panel.Methods | Where-Object Name -eq 'OpenNotice').Body.Instructions.Operand.Name
    $paintNotice=($panel.Methods | Where-Object Name -eq 'PaintToast').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($panel.Fields | Where-Object Name -eq 'NoticeLimit').Constant -eq 3 -and
        ($notice -contains 'Find') -and ($notice -contains 'RemoveNotice') -and ($notice -contains 'set_raycastTarget')) 'Keep three clickable notices and merge repeat picks'
    Assert-BrowserCheck (($openNotice -contains 'ToggleFollow') -and ($openNotice -contains 'FindIndex') -and
        ($openNotice -contains 'KeepVisible') -and ($openNotice -contains 'Focus') -and
        ($openNotice -notcontains 'Confirm') -and ($openNotice -notcontains 'BeginPreparation')) 'Clicking a notice focuses its kitchen without launching'
    Assert-BrowserCheck (($paintNotice -contains 'get_Frozen') -and ($paintNotice -contains 'TryGetValue') -and
        ($paintNotice -contains 'RemoveNotice')) 'Hide notices behind prompts and prune departed senders'
    $legendCalls=($panel.Methods | Where-Object Name -eq 'BindLegend').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($legendCalls -contains 'm_t17LegendText') -and ($legendCalls -notcontains 'TextAt') -and
        ($legendCalls -notcontains 'set_overrideSorting')) 'Shortcuts share the original legend without an overlay'
    $hintCalls=($panel.Methods | Where-Object Name -eq 'RefreshShortcuts').Body.Instructions.Operand.Name
    $measureCalls=($panel.Methods | Where-Object Name -eq 'MeasureLegend').Body.Instructions.Operand.Name
    $fitCalls=($panel.Methods | Where-Object Name -eq 'FitLegend').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($measureCalls -contains 'GetPreferredWidth') -and ($measureCalls -contains 'Max') -and
        ($measureCalls -contains 'LegendLine') -and ($hintCalls -contains 'LegendLine') -and
        ($measureCalls -notcontains 'set_text')) 'Measure the widest native hint without cycling visible text'
    Assert-BrowserCheck (($fitCalls -contains 'widestLegend') -and ($fitCalls -notcontains 'get_preferredWidth') -and
        ($hintCalls -contains 'measuredActions')) 'Legend fit is independent of the currently focused action'
    Assert-BrowserCheck (($hintCalls -contains 'keyboard') -and ($hintCalls -contains 'CheckMarkup') -and
        ($hintCalls -notcontains 'SetNonLocalizedText')) 'Keep native legend localization and device markup'
    $deviceCalls=($panel.Methods | Where-Object Name -eq 'SyncInput').Body.Instructions.Operand.Name
    $refreshIL=($panel.Methods | Where-Object Name -eq 'Refresh').Body.Instructions
    $refreshOrder=($refreshIL.Operand.Name -join ' ')
    Assert-BrowserCheck ($refreshOrder -match 'SyncInput .*RefreshContent .*ShowScores .*RefreshSlots .*UpdateTeam .*interrupted .*RefreshShortcuts' -and
        $refreshOrder -notmatch 'interrupted .*UpdateTeam') 'Blocked menu input must not skip content, slots or team refresh'
    $sampleIL=($panel.Methods | Where-Object Name -eq 'SamplePad').Body.Instructions
    $blocked=$sampleIL | Where-Object { $_.Operand.Name -eq 'interrupted' }
    $readPad=$sampleIL | Where-Object { $_.Operand.Name -eq 'IsDown' } | Select-Object -First 1
    $gate=$sampleIL | Where-Object { $_.Offset -gt $blocked.Offset -and $_.Offset -lt $readPad.Offset }
    Assert-BrowserCheck (($sampleIL.Operand.Name -join ' ') -match 'SyncInput .*interrupted .*IsDown' -and
        $gate.OpCode.Name -contains 'ldc.i4.0' -and $gate.OpCode.FlowControl -contains 'Cond_Branch') 'Interrupted input stops before pad sampling and keyboard shortcuts'
    $blockKeyCodes = $browser.NestedTypes | Where-Object Name -eq 'SuppressSearchKeyCodes'
    $blockKeyNames = $browser.NestedTypes | Where-Object Name -eq 'SuppressSearchKeyNames'
    $preserveSearch = $browser.NestedTypes | Where-Object Name -eq 'PreserveSearchFocusPatch'
    Assert-BrowserCheck ($null -ne $blockKeyCodes -and $null -ne $blockKeyNames -and $null -ne $preserveSearch) 'DIY search installs Harmony guards for keyboard hotkeys and mouse focus'
    $blockingGetter = ($panel.Methods | Where-Object Name -eq 'get_BlockingKeyboard').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($blockingGetter -contains 'IsDisabled') -and ($blockingGetter -contains 'HasAnyOpenDialogs') -and
        ($blockingGetter -contains 'get_isFocused') -and ($blockingGetter -contains 'searchEnded')) 'Search keyboard block yields to dialogs/disabled input and covers edit end frame'
    $hiddenCalls = ($browser.Methods | Where-Object Name -eq 'PanelHidden').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($hiddenCalls -contains 'Reset') -and ($destroyCalls -contains 'Reset')) 'Closing or unloading the browser clears held search key guards'
    $releaseCalls=($panel.Methods | Where-Object Name -eq 'ReleaseLegend').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($deviceCalls -contains 'RestoreLegendSize') -and ($releaseCalls -contains 'RestoreLegendSize')) 'Native dialogs and closing the browser restore the original legend dimensions'
    foreach ($required in 'HasAnyOpenDialogs','GetPadForPlayer','IsKeyboard','SetEventSystem','LinkColumns',
            'LinkOptions','SetLocalisedTextCatchAll','Convert','ApplyDeviceIcons') {
        Assert-BrowserCheck ($deviceCalls -contains $required) "Switching 1P restores browser input and legend using $required"
    }
    $dialogCalls=($panel.Methods | Where-Object Name -eq 'CreatePrompt').Body.Instructions.Operand.Name
    Assert-BrowserCheck ($dialogCalls -notcontains 'IconLabel') 'Prompts leave confirm and cancel hints to the native legend'
    $favoriteFilterCalls=($panel.Methods | Where-Object Name -eq 'CreateFavoriteFilters').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($favoriteFilterCalls -contains 'IconLabel') -and ($favoriteFilterCalls -contains 'Key')) 'CreateFavoriteFilters uses native inline device icons'
    $saveStripOps=($panel.Methods | Where-Object Name -eq 'CreateSaveStrip').Body.Instructions
    Assert-BrowserCheck ($saveStripOps.Operand -notcontains 'Change') 'CreateSaveStrip removes the inline Change save button'
    $deviceIcons=($panel.Methods | Where-Object Name -eq 'ApplyDeviceIcons').Body.Instructions.Operand.Name
    $createKey=($panel.Methods | Where-Object Name -eq 'CreateFavoriteKey').Body.Instructions.Operand.Name
    $imageOps=@($deviceIcons)+@($createKey)
    Assert-BrowserCheck (($imageOps -notcontains 'Instantiate') -and ($imageOps -notcontains 'CopyTexture')) 'Non-readable keyboard textures are never cloned on input changes'
    Assert-BrowserCheck (($deviceIcons -contains 'RefreshImage') -and ($createKey -contains 'GetIcon')) 'Update inline images after device changes'
    Assert-BrowserCheck (($createKey -contains 'Blit') -and ($createKey -contains 'ReadPixels') -and
        ($createKey -contains 'ReleaseTemporary') -and ($createKey -contains 'Apply')) 'Build F from GPU pixels and release the temporary target'
    $handlers=($panel.Methods | Where-Object Name -eq 'ApplyDeviceIcons').Body.ExceptionHandlers
    Assert-BrowserCheck (($handlers.HandlerType -contains 'Catch') -and ($deviceIcons -contains 'LogWarning')) 'An icon failure is logged without closing the browser'
    foreach ($method in 'Hidden','DestroyPanel') {
        $owner=if ($method -eq 'Hidden') { $panel } else { $browser }
        Assert-BrowserCheck (($owner.Methods | Where-Object Name -eq $method).Body.Instructions.Operand.Name -contains 'ReleaseLegend') "$method releases legend changes"
    }
    foreach ($renderer in @('CreateLevels','RebuildDiy')) {
        $draw = ($panel.Methods | Where-Object Name -eq $renderer).Body.Instructions
        Assert-BrowserCheck (($draw.Operand.Name -contains 'CreateKitchenCard') -and
            ($draw.Operand.Name -contains 'AddNewObject')) "$renderer uses shared kitchen cards in the native grid"
    }
    $createGroups=($panel.Methods | Where-Object Name -eq 'CreateGroups').Body.Instructions
    $rebind=($panel.Methods | Where-Object Name -eq 'Rebind').Body.Instructions.Operand.Name
    $official=($panel.Methods | Where-Object Name -eq 'Official').Body.Instructions.Operand.Name
    $clearDiySearch=($panel.Methods | Where-Object Name -eq 'ClearDiySearch').Body.Instructions.Operand.Name
    $versionTableInit=($panel.Methods | Where-Object Name -eq 'CreateVersionTable').Body.Instructions
    $libraryBar=($panel.Methods | Where-Object Name -eq 'CreateLibraryBar').Body.Instructions
    Assert-BrowserCheck (($createGroups.Operand.Name -contains 'Tab') -and
        ($createGroups.Operand.Name -notcontains 'ActionButton')) 'Categories share one tab renderer'
    Assert-BrowserCheck (($createGroups.Operand.Name -contains 'OnButtonSelect') -and
        ($rebind -contains 'keepPackFocus') -and ($rebind -contains 'RevealCard')) 'Moving focus across official packs updates the grid while keeping pack focus'
    Assert-BrowserCheck (($official -contains 'ClearDiySearch') -and
        ($clearDiySearch -contains 'libraryQuery') -and ($clearDiySearch -contains 'kitchenQuery') -and
        ($clearDiySearch -contains 'DeactivateInputField')) 'Leaving DIY clears the search field and cached filter queries'
    Assert-BrowserCheck (($versionTableInit.Operand -contains 'BepInEx') -and
        ($versionTableInit.Operand -notcontains 'FastInit') -and
        (@($versionTableInit.Operand.Name | Where-Object { $_ -eq 'Get' }).Count -ge 6)) 'Version table uses localized names except BepInEx'
    $localMods=($module.GetType('LevelBrowser.DiyLibrary').Methods | Where-Object Name -eq 'LocalVersions').Body.Instructions.Operand
    Assert-BrowserCheck (($localMods -contains 'oc2.diylevel.fastinit') -and
        ($localMods -contains 'yang.oc2.diylevel.fastinit')) 'Detect current and legacy DIYLevelFastInit plugin IDs'
    $diyRebind=($panel.Methods | Where-Object Name -eq 'RebuildDiy').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($rebind -contains 'get_FocusedSource') -and ($diyRebind -contains 'get_FocusedSource') -and
        (@($createGroups.Operand.Name | Where-Object { $_ -eq 'OnButtonSelect' }).Count -ge 2)) 'Preview sources and packs without forcing selection into the grid'
    Assert-BrowserCheck (($libraryBar.Operand.Name -notcontains 'Back') -and
        ($libraryBar.Operand.Name -notcontains 'Official')) 'Library header has no duplicate return action'
    $rawKeys = foreach ($method in ($browser.Methods + $panel.Methods | Where-Object HasBody)) {
        foreach ($op in $method.Body.Instructions) {
            if ($op.Operand -is [Mono.Cecil.MethodReference] -and $op.Operand.Name -eq 'GetKeyDown') {
                [UnityEngine.KeyCode][int]$op.Previous.Operand
            }
        }
    }
    $expectedKeys='E','F'
    if ($Configuration -eq 'Debug') { $expectedKeys+='F8' }
    Assert-BrowserCheck ((($rawKeys | ForEach-Object { $_.ToString() } | Sort-Object) -join ',') -eq
        ($expectedKeys -join ',')) "$Configuration key-down events match the enabled shortcuts"
    $previewOps=($browser.Methods | Where-Object Name -eq 'UpdateGuestPreview').Body.Instructions
    $updateCalls=($browser.Methods | Where-Object Name -eq 'Update').Body.Instructions.Operand.Name
    if ($Configuration -eq 'Debug') {
        Assert-BrowserCheck ($updateCalls -contains 'UpdateGuestPreview') 'Debug polls the guest preview shortcut'
        foreach ($key in 'F8','LeftControl','RightControl','LeftShift','RightShift') {
            Assert-BrowserCheck ($previewOps.Operand -contains [int][UnityEngine.KeyCode]::$key) "Guest preview chord includes $key"
        }
    } else {
        Assert-BrowserCheck (($browser.Fields.Name -notcontains 'previewGuest') -and
            ($browser.Methods.Name -notcontains 'UpdateGuestPreview') -and
            ($browser.Methods.Name -notcontains 'CanPreviewGuest') -and
            ($updateCalls -notcontains 'UpdateGuestPreview')) 'Release omits the guest preview state, shortcut and implementation'
    }
    $hideOps=($panel.Methods | Where-Object Name -eq 'HideGuest').Body.Instructions.Operand.Name
    $leaveOps=($browser.Methods | Where-Object Name -eq 'LeaveView').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($hideOps -contains 'Close') -and ($hideOps -contains 'MapCanvas') -and
        ($hideOps -notcontains 'ExitBrowser') -and ($leaveOps -contains 'ClearGuestReturn')) 'Hiding pops the native menu while leaving removes the return overlay'
    $padCalls=($panel.Methods | Where-Object Name -eq 'SamplePad').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($padCalls -contains 'IsDown') -and ($padCalls -contains 'Pressed')) 'Pad shortcuts use the engaged game input provider'
    $confirm=($panel.Methods | Where-Object Name -eq 'Confirm').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($confirm -contains 'Approved') -and ($confirm -contains 'OpenSlots') -and
        ($confirm -contains 'BeginPreparation')) 'Card activation routes through slot consent or immediate preparation'
    $submit=($panel.Methods | Where-Object Name -eq 'SubmitSlot').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($submit -contains 'Approve') -and ($submit -contains 'startAfterApproval') -and
        ($submit -contains 'watching') -and ($submit -contains 'BeginPreparation')) 'Slot submission distinguishes guest, manual change and host launch'
    $links=($panel.Methods | Where-Object Name -eq 'LinkMode').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($links -contains 'set_selectOnRight') -and ($links -contains 'set_selectOnLeft') -and
        ($links -notcontains 'set_selectOnUp') -and
        ($links -contains 'searchButton') -and ($links -contains 'FavoriteNavigationTarget')) 'Mode navigates horizontally from the source bar and down to the DIY search field or campaign header'
    Assert-BrowserCheck (!($panel.Fields | Where-Object Name -eq 'slotRows') -and
        !($panel.Methods | Where-Object Name -eq 'FocusSlot')) 'Save rows do not hold navigation focus'
    $pointer=$module.GetType('LevelBrowser.PointerAction')
    Assert-BrowserCheck ($pointer.BaseType.Name -eq 'MonoBehaviour' -and
        $pointer.Interfaces.InterfaceType.Name -contains 'IPointerClickHandler') 'Mouse-only actions cannot become Unity Selectables'
    $details=($panel.Methods | Where-Object Name -eq 'CreateDetails').Body.Instructions
    Assert-BrowserCheck (($details.Operand -notcontains 'HostSlot') -and ($details.Operand.Name -contains 'slotTitle') -and
        ($details.Operand -notcontains 'ModeFill') -and ($details.Operand.Name -contains 'MakeButton')) 'Host slot is a plain label, mode uses a single face, and enter uses a focusable T17Button'
    $linkCols=($panel.Methods | Where-Object Name -eq 'LinkColumns').Body.Instructions.Operand.Name
    $linkEnter=($panel.Methods | Where-Object Name -eq 'LinkEnter').Body.Instructions.Operand.Name
    $manualSave=($panel.Methods | Where-Object Name -eq 'ChooseLocalSave').Body.Instructions
    $manualOpen=$manualSave | Where-Object { $_.Operand.Name -eq 'OpenSlots' }
    Assert-BrowserCheck (($details.Operand.Name -contains 'ChooseLocalSave') -and
        ($manualOpen.Previous.Previous.OpCode.Name -eq 'ldc.i4.0') -and
        ($manualSave.Operand.Name -notcontains 'BeginPreparation')) 'Host choose-save button opens the manual picker without launching'
    Assert-BrowserCheck (($linkCols -contains 'chooseSaveButton') -and ($linkEnter -contains 'chooseSaveButton') -and
        ($linkEnter -contains 'set_selectOnRight')) 'Host can navigate from the card to choose save and then confirm'
    Assert-BrowserCheck (($linkEnter -contains 'FavoriteNavigationTarget') -and ($linkEnter -notcontains 'modeButton')) 'Details navigate up through the visible actions to the secondary navigation row'
    Assert-BrowserCheck (($linkCols -contains 'enterButton') -and ($linkCols -contains 'NextRowIndex') -and ($linkEnter -contains 'set_selectOnLeft') -and
        ($linkEnter -contains 'set_selectOnUp')) 'Card grid navigates down across partial rows, right to the enter button, and back to the current card'
    $launchPrefix = ($browser.NestedTypes | Where-Object Name -eq 'Launch').Methods | Where-Object Name -eq 'Prefix'
    Assert-BrowserCheck ($launchPrefix.Body.Instructions.Operand.Name -contains 'ResolveIndex') 'Campaign launch resolves the latest unlocked Throne Room for the loaded save'
    $finishPostfix = ($browser.NestedTypes | Where-Object Name -eq 'Finish').Methods | Where-Object Name -eq 'Postfix'
    Assert-BrowserCheck ($finishPostfix.Body.Instructions.Operand.Name -contains 'ActiveRound') 'Campaign return matches the actual Throne Room scene entered'
    $redirectReturn = $browser.NestedTypes | Where-Object Name -eq 'RedirectMapReturn'
    $storyFinish = $browser.NestedTypes | Where-Object Name -eq 'SaveOnStoryFinish'
    Assert-BrowserCheck (($null -ne $redirectReturn) -and ($null -ne $storyFinish)) 'Story/Throne Room finishes save and redirect back to browser without loading the world map'
    $selectFromMap = ($browser.Methods | Where-Object Name -eq 'SelectFromMap').Body.Instructions.Operand.Name
    $previewMap = ($browser.Methods | Where-Object Name -eq 'PreviewMap').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($selectFromMap -contains 'ResolveIndex') -and ($previewMap -contains 'ResolveIndex')) 'World map launch and van preview resolve the latest unlocked Throne Room'
    $favBarOps = ($panel.Methods | Where-Object Name -eq 'CreateFavoriteFilters').Body.Instructions.Operand.Name
    Assert-BrowserCheck ($favBarOps -contains 'get_clear') 'Favorite filter bar uses a transparent background'
    $createCardOps = ($panel.Methods | Where-Object Name -eq 'CreateKitchenCard').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($createCardOps -contains 'get_CanFavorite') -and ($createCardOps -contains 'get_IsHorde') -and ($createCardOps -contains 'get_IsThroneGroup')) 'Kitchen cards omit stars/heart on Throne Rooms and render health percent on Horde levels'
    $fileMissingHandlers = ($module.GetType('LevelBrowser.Slots').Methods | Where-Object Name -eq 'FileMissing').Body.ExceptionHandlers
    Assert-BrowserCheck ($fileMissingHandlers.CatchType.Name -contains 'IsolatedStorageException') 'FileMissing handles Unity Mono IsolatedStorageException for empty save slots'
    $showScores=($panel.Methods | Where-Object Name -eq 'ShowScores').Body.Instructions.Operand.Name
    $refreshTable=($panel.Methods | Where-Object Name -eq 'Refresh').Body.Instructions.Operand.Name
    Assert-BrowserCheck ($refreshTable -contains 'ShowScores') 'Score table refreshes independently of the one-second DIY report timer'
    Assert-BrowserCheck ($showScores -contains 'ThemeForMode') 'Score table headers and current row follow the active mode theme'
    $refreshSlots=($panel.Methods | Where-Object Name -eq 'RefreshSlots').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($refreshSlots -contains 'ThemeForMode') -and ($refreshSlots -contains 'PaintVersionTableTheme')) 'Score panel, version table headers, and save cells follow the active mode theme'
    $paintEnter=($panel.Methods | Where-Object Name -eq 'PaintEnterButton').Body.Instructions.Operand.Name
    Assert-BrowserCheck ($paintEnter -contains 'ThemeForMode') 'Enter button follows the active mode theme'
    $favFilters=($panel.Methods | Where-Object Name -eq 'CreateFavoriteFilters').Body.Instructions.Operand.Name
    $rebindFields=($panel.Methods | Where-Object Name -eq 'Rebind').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($favFilters -contains 'OnButtonSelect') -and ($rebindFields -contains 'keepFilterFocus')) 'Moving focus across favorite filters previews results while keeping filter focus'
    $eoRefs = $module.Types | ForEach-Object { $_.Methods } | Where-Object HasBody | ForEach-Object { $_.Body.Instructions } |
        Where-Object { $_.OpCode.Name -eq 'ldstr' -and $_.Operand -like '*OC2DIYLevelSorting*' }
    Assert-BrowserCheck (!$eoRefs) 'No runtime dependency on OC2DIYLevelSorting remains'
    $diyModesType = $module.GetType('LevelBrowser.DiyModes')
    $endOps = ($browser.Methods | Where-Object Name -eq 'EndPicker').Body.Instructions.Operand.Name
    $maskOps = ($browser.Methods | Where-Object Name -eq 'MaskPicker').Body.Instructions.Operand.Name
    $revealOps = ($browser.Methods | Where-Object Name -eq 'RevealPicker').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($maskOps -contains 'ShowLaunchWait') -and ($maskOps -notcontains 'get_DLC') -and
        ($revealOps -contains 'HideLaunchWait') -and ($endOps -notcontains 'HideLaunchWait')) 'Share the wait panel across official and asynchronous DIY launches'
    $wait = $browser.NestedTypes | Where-Object Name -eq 'BrowserWait'
    Assert-BrowserCheck (($null -ne $wait) -and (($wait.Methods | Where-Object Name -eq 'Postfix').Body.Instructions.Operand.Name -contains 'ShowLaunchWait')) 'Browser save flow masks the separate native waiting dialog'
    $started = ($browser.NestedTypes | Where-Object Name -eq 'DiyStarted').Methods | Where-Object Name -eq 'Postfix'
    $endCall = $started.Body.Instructions | Where-Object { $_.Operand.Name -eq 'EndPicker' }
    $dispatchOps = ($diyModesType.Methods | Where-Object Name -eq 'PrepareDispatch').Body.Instructions.Operand.Name
    Assert-BrowserCheck ($endCall.Previous.OpCode.Name -eq 'ldc.i4.1' -and ($endOps -contains 'PickerClosed') -and
        ($dispatchOps -contains 'Take')) 'Successful DIY picker hands off to the actual game dispatch, including delayed kitchen loads'
    $installCalls = ($diyModesType.Methods | Where-Object Name -eq 'Install').Body.Instructions |
        Where-Object { $_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'Install' -and $_.Operand.DeclaringType.FullName -eq 'LevelBrowser.DiyModeSync' }
    Assert-BrowserCheck ([bool]$installCalls) 'DiyModes.Install calls the built-in round sync installer'
    $planOps = ($browser.Methods | Where-Object Name -eq 'SupportsPlan').Body.Instructions
    Assert-BrowserCheck (($planOps.Operand -contains 'oc2.lb.v2.capability') -and ($planOps.Operand.Name -notcontains 'RemotePrereqVersions')) 'Save plans use a protocol capability independent of the mod table'
    $diyModesInstall = ($diyModesType.Methods | Where-Object Name -eq 'Install').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($diyModesInstall -contains 'add_activeSceneChanged') -and ($diyModesInstall -notcontains 'add_sceneLoaded')) 'DIY round mode tracks active scene changes so additive InGameMenu loads do not clear activeMode'
    $saves=($panel.Methods | Where-Object Name -in @('CreateSaveStrip','PersonalButton')).Body.Instructions
    Assert-BrowserCheck (($saves.Operand.Name -notcontains 'SetSelectedGameObject') -and
        ($saves.Operand.Name -notcontains 'set_navigation')) 'Mouse actions in the details panel have no navigation links'
    $input=($panel.Methods | Where-Object Name -eq 'HandleShortcuts').Body.Instructions
    Assert-BrowserCheck (($input.Operand.Name -contains 'get_Typing') -and
        ($input.Operand.Name -contains 'OpenSlots') -and ($input.Operand.Name -contains 'ToggleKitchen') -and
        ($input.Operand.Name -notcontains 'SwitchSource')) 'Text entry suppresses save and favorite shortcuts'
    $searchNav=($panel.Methods | Where-Object Name -eq 'DiyNavigationTarget').Body.Instructions.Operand.Name
    $libraryCalls=($panel.Methods | Where-Object Name -eq 'UpdateLibrary').Body.Instructions.Operand.Name
    $drawCalls=($panel.Methods | Where-Object Name -eq 'DrawKitchen').Body.Instructions.Operand.Name
    $rangeCalls=($panel.Methods | Where-Object Name -eq 'ApplyRange').Body.Instructions.Operand.Name
    $randomBind=($browser.Methods | Where-Object Name -eq 'Awake').Body.Instructions | Where-Object { $_.Operand -eq 'RandomAutoStart' }
    Assert-BrowserCheck ($randomBind.Next.OpCode.Name -eq 'ldc.i4.1') 'Random auto-start defaults to enabled'
    $drawConfirm=($panel.Methods | Where-Object Name -eq 'DrawKitchen').Body.Instructions | Where-Object { $_.Operand.Name -eq 'Confirm' }
    Assert-BrowserCheck (($drawCalls -join ' ') -match 'GoToKitchen .*randomAutoStart get_Value Confirm' -and
        $drawConfirm.Previous.Previous.OpCode.FlowControl -eq 'Cond_Branch') 'Random preview selects the card before the auto-start gate'
    Assert-BrowserCheck (($rangeCalls -contains 'draftAutoStart') -and ($rangeCalls -contains 'set_Value') -and
        (($panel.Methods | Where-Object Name -eq 'DismissPrompt').Body.Instructions.Operand.Name -notcontains 'randomAutoStart')) 'Only applying the range saves the toggle'
    Assert-BrowserCheck (($drawCalls -join ' ') -match 'get_GuestView .*get_Host .*Draw .*GoToKitchen .*get_Target .*Confirm' -and
        $drawCalls -notcontains 'LaunchPrepared') 'Random host start resolves the chosen card then uses normal confirmation'
    Assert-BrowserCheck ($rangeCalls -contains 'set_Selected' -and $rangeCalls -contains 'DismissPrompt' -and
        $rangeCalls -notcontains 'Confirm' -and $rangeCalls -notcontains 'DrawKitchen') 'Applying a random range never launches a level'
    Assert-BrowserCheck ($searchNav -contains 'bannerAction' -and $searchNav -contains 'rangeButton') 'DIY navigation reaches both random controls'
    $listCalls=($panel.Methods | Where-Object Name -eq 'CollectionList').Body.Instructions.Operand.Name
    $followCalls=($browser.Methods | Where-Object Name -eq 'Follow').Body.Instructions.Operand.Name
    $bindCalls=($panel.Methods | Where-Object Name -eq 'BindCollection').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($listCalls -contains 'displayed') -and ($listCalls -contains 'collectionPins') -and
        ($followCalls -contains 'FollowCollections') -and ($libraryCalls -contains 'Resolve') -and
        ($bindCalls -contains 'hostCollections') -and ($bindCalls -contains 'Pins')) 'Host shares displayed order and guest renders host pin markers'
    Assert-BrowserCheck (($panel.Fields.Name -notcontains 'filterTitle') -and ($panel.Fields.Name -notcontains 'filter') -and
        ($libraryCalls -contains 'Sets') -and ($libraryCalls -contains 'RemoteOnlyCollections')) 'DIY library combines local and team-only collections without a compatibility filter'
    Assert-BrowserCheck (
        ($searchNav -contains 'searchButton') -and ($searchNav -contains 'clearSearch') -and
        ($searchNav -contains 'set_selectOnUp') -and ($searchNav -contains 'set_selectOnDown')) 'Collection grid navigates through search to the DIY tab'
    $slotRefresh=($panel.Methods | Where-Object Name -eq 'RefreshSlots').Body.Instructions.Operand.Name
    $enterPaint=($panel.Methods | Where-Object Name -eq 'PaintEnter').Body.Instructions.Operand.Name
    $enterClick=($panel.Methods | Where-Object Name -eq 'BrowseFromEnter').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($slotRefresh -contains 'get_CanStartFreeBrowse') -and
        ($enterPaint -contains 'set_raycastTarget') -and ($enterPaint -contains 'enterBlocked') -and
        ($enterClick -contains 'get_CanStartFreeBrowse') -and ($enterClick -contains 'ToggleFollow') -and
        ($enterClick -contains 'PersonalAction')) 'The guest Browse freely button accepts clicks and switches modes without submitting a level'
    Assert-BrowserCheck (($slotRefresh -contains 'ShouldPromptGuest') -and ($slotRefresh -contains 'OpenSlots') -and
        ($slotRefresh -contains 'automaticRequest')) 'Guest refresh opens the local picker on a new launch request'
    Assert-BrowserCheck (($slotRefresh -contains 'RefreshPrompt') -and ($refreshOrder -match 'UpdateTeam .*RestoreFollowFocus .*PaintCurrentCard') -and
        ($slotRefresh -notcontains 'ButtonOf')) 'Guest and exit focus stay outside the details panel'
    $repair=($panel.Methods | Where-Object Name -eq 'RestoreFollowFocus').Body.Instructions
    $followNav=($panel.Methods | Where-Object Name -eq 'LinkFollowActions').Body.Instructions.Operand.Name
    $focusTest=($panel.Methods | Where-Object Name -eq 'ActionFocused').Body.Instructions.Operand.Name
    $followGate=($panel.Methods | Where-Object Name -eq 'FollowActionAvailable').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($repair.Operand.Name -contains 'LinkFollowActions') -and
        ($followNav -contains 'enterButton') -and ($followNav -contains 'set_selectOnRight') -and
        ($followNav -contains 'settingsButton') -and ($followNav -contains 'bannerAction') -and
        ($followNav -notcontains 'sources')) 'Following links the host card to guest actions and skips read-only tabs'
    Assert-BrowserCheck (($paintEnter -contains 'ActionFocused') -and ($focusTest -contains 'FollowActionAvailable') -and
        ($repair.Operand.Name -contains 'FollowActionAvailable') -and ($followNav -contains 'FollowActionAvailable') -and
        ($followGate -contains 'get_CanStartFreeBrowse') -and ($followGate -contains 'IsInteractable')) 'Guest hover and keyboard focus share action availability'
    $setter=$repair | Where-Object { $_.Operand.Name -eq 'SetSelectedGameObject' }
    Assert-BrowserCheck (($repair.Operand.Name -contains 'followPointer') -and ($setter.Operand.Parameters.Count -eq 2) -and
        ($repair.Operand.Name -contains 'SetLastSelected') -and ($slotRefresh -notcontains 'FocusCard') -and
        ($slotRefresh -notcontains 'SetSelectedGameObject')) 'Repair follow focus with silent pointer selection and preserve keyboard submit'
    $back=($panel.Methods | Where-Object Name -eq 'Back').Body.Instructions.Operand.Name
    $createQuick=($panel.Methods | Where-Object Name -eq 'CreateQuickHide').Body.Instructions.Operand.Name
    $quickLayout=($panel.Methods | Where-Object Name -eq 'RefreshQuickHide').Body.Instructions.Operand.Name
    $hideClick=($panel.Methods | Where-Object Name -eq 'HideCurrentLevel').Body.Instructions.Operand.Name
    $undoClick=($panel.Methods | Where-Object Name -eq 'UndoHide').Body.Instructions.Operand.Name
    $quickGate=($panel.Methods | Where-Object Name -eq 'get_CanHideLocally').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($createQuick -contains 'Tab') -and ($createQuick -contains 'HideCurrentLevel') -and
        ($createQuick -contains 'UndoHide') -and ($slotRefresh -contains 'RefreshQuickHide') -and
        ($quickLayout -contains 'saveBar') -and ($quickLayout -contains 'mine')) 'Quick hide shares the local save strip and leaves the launch buttons in place'
    Assert-BrowserCheck (($linkEnter -contains 'get_HideAction') -and ($linkEnter -contains 'get_UndoAction') -and
        ($quickLayout -contains 'LinkColumns') -and ($back -contains 'get_OnHideAction')) 'Quick hide and undo use native navigation and Back returns to the grid'
    Assert-BrowserCheck (($quickGate -contains 'watching') -and ($quickGate -contains 'get_preparing') -and
        ($quickGate -contains 'guestRequest') -and ($quickGate -notcontains 'get_GuestView') -and
        ($quickLayout -contains 'get_CanHideLocally')) 'Following and launch requests block quick hide but free browse keeps it'
    foreach ($op in 'HideCurrentLevel','UndoHide') {
        $calls=($panel.Methods | Where-Object Name -eq $op).Body.Instructions.Operand.Name
        Assert-BrowserCheck (($calls -contains 'get_CanActLocally') -and ($calls -contains 'get_CanHideLocally') -and
            ($calls -contains 'RefreshVisibleLevels') -and ($calls -notcontains 'Confirm') -and
            ($calls -notcontains 'TogglePin')) "$op refreshes the same filtered grid without confirming or unfavoriting"
    }
    Assert-BrowserCheck (($hideClick -contains 'hideTargetKey') -and ($hideClick -contains 'Hide') -and
        ($undoClick -contains 'Undo')) 'Quick hide checks the rendered target before changing visibility'
    foreach ($patch in 'CancelBrowser','CancelMapPanel') {
        $arrow=(($browser.NestedTypes | Where-Object Name -eq $patch).Methods | Where-Object Name -eq 'Prefix').Body.Instructions.Operand.Name
        $route=if ($patch -eq 'CancelBrowser') { 'InvokeNavigateOnUICancel' } else { 'Back' }
        Assert-BrowserCheck (($arrow -contains $route) -and ($arrow -notcontains 'HideFromBackArrow') -and
            ($arrow -notcontains 'HideGuest')) "$patch shares the contextual cancel action with Esc and B"
    }
    Assert-BrowserCheck (($back -contains 'HideGuest') -and ($back -contains 'ToggleFollow')) 'Follow cancel hides and free browse can resume following'
    Assert-BrowserCheck (($back -join ' ') -match 'watching .*HideGuest .*openedSet .*OpenLibrary .*freeBrowse .*ToggleFollow') 'Free browsing returns to collections before resuming host follow'
    $hideValues=($panel.Methods | Where-Object Name -eq 'HideGuest').Body.Instructions.Operand
    $bannerCreate=($panel.Methods | Where-Object Name -eq 'CreateRandomActions').Body.Instructions.Operand.Name
    $bannerClick=($panel.Methods | Where-Object Name -eq 'InvokeBannerAction').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($bannerCreate -contains 'Tab') -and ($bannerCreate -contains 'InvokeBannerAction') -and
        ($bannerClick -contains 'get_GuestView') -and ($bannerClick -contains 'HideGuest') -and
        ($bannerClick -contains 'DrawKitchen')) 'Guest hide and host random share the same banner button'
    $returnHover=$module.GetType('LevelBrowser.ReturnHover')
    Assert-BrowserCheck (($returnHover.BaseType.Name -eq 'MonoBehaviour') -and
        ($returnHover.Interfaces.InterfaceType.Name -contains 'IPointerEnterHandler') -and
        ($returnHover.Interfaces.InterfaceType.Name -contains 'IPointerExitHandler') -and
        ($returnHover.Methods.Name -contains 'OnDisable') -and
        ($hideValues.FullName -match 'AddComponent<LevelBrowser.ReturnHover>')) 'Return overlay responds to hover without becoming a menu selectable'
    $boardOps=($panel.Methods | Where-Object Name -eq 'CreateBoard').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($hideValues -contains 0x3284ad) -and ($hideValues -contains 0x17557d) -and
        ($hideValues -contains [single]-22) -and ($hideOps -contains 'ChefHat') -and
        ($boardOps -contains 'ChefHat')) 'Return button docks to the left edge and shares the blue palette and chef hat'
    Assert-BrowserCheck (($hideOps -contains 'TextAt') -and ($hideOps -notcontains 'set_fontStyle')) 'Return label keeps the native caption font style'
    $followFav=($browser.Methods | Where-Object Name -eq 'FollowFavorites').Body.Instructions.Operand.Name
    $listFav=($browser.Methods | Where-Object Name -eq 'VisibleLevels').Body.Instructions.Operand.Name
    $countFav=($panel.Methods | Where-Object Name -eq 'UpdateFavoriteCount').Body.Instructions.Operand.Name
    $localFav=($browser.Methods | Where-Object Name -eq 'LocalFavorites').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($countFav -contains 'LocalFavorites') -and ($countFav -notcontains 'pins') -and
        ($localFav -contains 'OrderedFavorites') -and ($localFav -contains 'LoadedFavorites') -and
        ($listFav -contains 'LoadedFavorites')) 'Favorite counts use the same loaded kitchens as the card grid'
    $rating=($panel.Methods | Where-Object Name -eq 'Rating').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($followFav -contains 'DecodeFavorites') -and ($followFav -contains 'SelectGroup') -and
        ($listFav -contains 'sharedFavorites') -and ($listFav -contains 'OrderedFavorites') -and
        ($rating -contains 'sharedFavorites')) 'Following rebuilds ordered favorites and uses host DIY ratings'
    Assert-BrowserCheck (($back -contains 'OpenLibrary') -and ($hintCalls -contains 'openedSet')) 'Cancel returns to collections with a contextual legend'
    $awakeStrings = ($browser.Methods | Where-Object Name -eq 'Awake').Body.Instructions.Operand
    Assert-BrowserCheck (($awakeStrings -contains 'SkipExitConfirmation') -and
        ($back -contains 'DismissPrompt') -and ($back -contains 'ShowPrompt') -and
        ($back -contains 'exitCancel') -and ($back -contains 'skipExitConfirmation') -and
        ($back -contains 'ExitBrowser')) 'Back dismisses prompts, defaults exit to Cancel, and exits immediately when SkipExitConfirmation is enabled'
    $prompts=($panel.Methods | Where-Object Name -eq 'CreatePrompts').Body.Instructions
    Assert-BrowserCheck ((@($prompts | Where-Object { $_.Operand.Name -eq 'CreatePrompt' }).Count -eq 2) -and
        ($prompts.Operand.Name -contains 'ExitBrowser') -and ($prompts.Operand.Name -contains 'DismissPrompt')) 'Exit and slot dialogs share a layout with separate submit and cancel actions'
    $links=($panel.Methods | Where-Object Name -eq 'LinkOptions').Body.Instructions.Operand.Name
    foreach ($direction in 'Left','Right','Up','Down') {
        Assert-BrowserCheck ($links -contains "set_selectOn$direction") "Dialog options link $direction within their own group"
    }
    $dismiss=($panel.Methods | Where-Object Name -eq 'DismissPrompt').Body.Instructions.Operand.Name
    $buildPanel=($panel.Methods | Where-Object Name -eq 'Build').Body.Instructions.Operand.Name
    $gear=($panel.Methods | Where-Object Name -eq 'CreateSettingsButton').Body.Instructions
    $settingsLayout=($panel.Methods | Where-Object Name -eq 'CreateSettingsPrompt').Body.Instructions.Operand.Name
    $settingsPaint=($panel.Methods | Where-Object Name -eq 'PaintSettings').Body.Instructions.Operand.Name
    $rangeLayout=($panel.Methods | Where-Object Name -eq 'CreateRandomPrompt').Body.Instructions.Operand
    Assert-BrowserCheck ((@($settingsLayout | Where-Object {$_ -eq 'AddSetting'}).Count -eq 4) -and
        ($settingsPaint -notcontains 'settingsAutoStart') -and ($rangeLayout -contains 'RandomAutoStart')) 'Auto-start appears only in random range within the browser'
    $loadSettings=($panel.Methods | Where-Object Name -eq 'OpenSettings').Body.Instructions.Operand.Name
    $saveSettings=($panel.Methods | Where-Object Name -eq 'ApplySettings').Body.Instructions.Operand.Name
    $diyActions=($panel.Methods | Where-Object Name -eq 'CreateRandomActions').Body.Instructions.Operand.Name
    $saveHidden=($panel.Methods | Where-Object Name -eq 'ConfirmHiddenLevels').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($settingsLayout -contains 'OpenHiddenLevels') -and ($diyActions -contains 'OpenHiddenLevels') -and
        ($searchNav -contains 'hiddenButton')) 'Gear and DIY navigation reach the same individual level manager'
    Assert-BrowserCheck (($saveSettings -contains 'ApplyHiddenLevels') -and ($saveHidden -contains 'settingsHidden') -and
        ($saveHidden -contains 'ApplyHiddenLevels') -and ($dismiss -notcontains 'ApplyHiddenLevels')) 'Hidden level drafts are applied on confirmation only'
    $startup=($browser.Methods | Where-Object Name -eq 'Awake').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($startup -contains 'BindRange') -and ($rangeCalls -contains 'set_Selected') -and
        ($saveSettings -contains 'set_Selected') -and ($dismiss -notcontains 'set_Selected')) 'Random range loads at startup and saves only on confirmation'
    $refreshPrompt=($panel.Methods | Where-Object Name -eq 'RefreshPrompt').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($buildPanel -contains 'CreateSettingsButton') -and
        ($gear.Operand.Name -contains 'OpenSettings') -and ($gear.Operand -contains 'Gear') -and
        ($gear.Operand -contains [single]84) -and ($loadSettings -notcontains 'get_Host') -and
        ($loadSettings -notcontains 'get_GuestView')) 'Full-height settings gear is available to hosts and guests independently of DIYLevel'
    foreach ($key in 'initialFocus','storyEntryAtTop','skipExitConfirmation','randomAutoStart','earlyFourStars','randomPool') {
        Assert-BrowserCheck (($loadSettings -contains $key) -and ($saveSettings -contains $key) -and
            ($dismiss -notcontains $key)) "Settings load and apply $key locally without committing on cancel"
    }
    Assert-BrowserCheck (($dismiss -contains 'rangeFromSettings') -and ($dismiss -contains 'ShowSettings') -and
        ($refreshPrompt -contains 'settingsPrompt') -and ($refreshPrompt -contains 'rangePrompt') -and
        ($refreshPrompt -contains 'guestRequest') -and ($refreshPrompt -contains 'DismissPrompt')) 'Nested range returns to settings and both yield to a guest save request'
    Assert-BrowserCheck (($dismiss -contains 'FocusCard') -and ($dismiss -notcontains 'Approve') -and
        ($dismiss -notcontains 'BeginPreparation')) 'Cancel restores card focus without committing or starting'
    $openSlots=($panel.Methods | Where-Object Name -eq 'OpenSlots').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($openSlots -contains 'LocalScore') -and ($openSlots -contains 'InitialSaveOption') -and
        ($openSlots -notcontains 'Approve')) 'Opening the picker shows local scores without changing saves'
    $approved=($browser.Methods | Where-Object Name -eq 'Approved').Body.Instructions.Operand.Name
    Assert-BrowserCheck ($approved -contains 'get_ChoosingSlot') 'Pending guest choice withholds the old approval'
    # The cached template can outlive the frontend hierarchy. Only the
    # frontend path may use its parent and Friends for sibling ordering.
    $build = ($panel.Methods | Where-Object Name -eq 'Build').Body.Instructions
    # StartScreen initially contains ScreenSpaceCanvas/GameOptions. The game's
    # FixedAspectRatioCanvas.Start reparents it on a later lifecycle callback.
    $paths = $browser.Methods + $panel.Methods | Where-Object HasBody |
        ForEach-Object { $_.Body.Instructions } | Where-Object { $_.OpCode.Name -eq 'ldstr' -and $_.Operand -like '*FixedAspectRootCanvas*' }
    Assert-BrowserCheck (!$paths) 'Neither guest caching nor host restore depends on the dynamic canvas parent'
    $source = ($browser.Methods | Where-Object Name -eq 'FrontendOptions').Body.Instructions
    Assert-BrowserCheck (($source.Operand.Name -contains 'SearchAllForMenuOfType') -and
        ($build.Operand.Name -contains 'FrontendOptions')) 'Use the registered frontend menu as clone source'
    $update = ($browser.Methods | Where-Object Name -eq 'Update').Body.Instructions
    $gate = $update | Where-Object { $_.Operand.Name -eq 'get_FrontendReady' }
    $restore = $update | Where-Object { $_.Operand.Name -eq 'Restore' }
    Assert-BrowserCheck ($gate -and $restore -and $gate.Offset -lt $restore.Offset) 'Check frontend readiness before consuming a return'
    $mapClone = ($panel.Methods | Where-Object Name -eq 'CloneMapMenu').Body.Instructions
    Assert-BrowserCheck ($mapClone -and ($build.Operand.Name -contains 'CloneMapMenu') -and
        ($build.Operand -notcontains 'Friends') -and ($mapClone.Operand.Name -notcontains 'get_parent') -and
        ($mapClone.Operand -notcontains 'Friends')) 'Map browser does not depend on frontend siblings'
    Assert-BrowserCheck (($mapClone | Where-Object { $_.Operand.Name -eq 'Instantiate' }).Operand.GenericArguments.Name -eq 'GameObject') 'Map browser clones the template object before resolving its menu component'
    # The native menu dereferences this sibling on every Update and on Hide.
    # It disappears with StartScreen, so the map clone needs its own binding.
    $adjuster = $asm.GetType('FrontendOptionsMenu').GetField('m_SafeAreaAdjuster',$flags)
    Assert-BrowserCheck ($adjuster.FieldType.Name -eq 'SafeAreaAdjuster' -and
        ($mapClone.Operand -contains $adjuster.Name) -and ($mapClone.Operand.Name -contains 'SetValue')) 'Map menu rebinds the external safe area reference'
    $addAdjuster = $mapClone | Where-Object { $_.Operand.Name -eq 'AddComponent' -and $_.Operand.GenericArguments.Name -eq 'SafeAreaAdjuster' }
    $disabled = $mapClone | Where-Object { $_.Operand.Name -eq 'set_enabled' -and $_.Previous.OpCode.Name -eq 'ldc.i4.0' }
    $inactive = $mapClone | Where-Object { $_.Operand.Name -eq 'SetActive' -and $_.Previous.OpCode.Name -eq 'ldc.i4.0' }
    Assert-BrowserCheck ($inactive -and $addAdjuster -and $disabled -and
        $inactive.Offset -lt $addAdjuster.Offset -and $addAdjuster.Offset -lt $disabled.Offset) 'Map safe area stays inactive on Update and disabled on Hide'
    $layout = @{}
    foreach ($field in $panel.Fields) {
        if ($field.HasConstant) { $layout[$field.Name] = $field.Constant }
    }
    Assert-BrowserCheck ($layout.PhotoWidth -ge 0.9 * $layout.CardWidth -and
        $layout.PhotoHeight -ge 0.75 * $layout.CardHeight) 'Kitchen fills card width and height'
    Assert-BrowserCheck ($layout.Left + $layout.GridWidth + 29 -lt $layout.Aside) 'Grid and scrollbar clear the score panel'
    Assert-BrowserCheck ($layout.WallTop + 2 * $layout.Pitch + $layout.CardHeight + 6 -lt 937) 'Third row and shadow fit inside panel'
    # T17ScrollView.Show/ResetSelection schedules a scroll five frames later.
    # A restore followed immediately by Down must not leave that old target queued.
    foreach ($method in $panel.Methods | Where-Object HasBody) {
        foreach ($call in $method.Body.Instructions | Where-Object { $_.Operand.Name -eq 'ScrollToEntry' }) {
            Assert-BrowserCheck ($call.Previous.Previous.OpCode.Name -eq 'ldnull') "$($method.Name) never queues a stale card scroll"
        }
    }
    foreach ($name in 'Focus','Select','SelectDiy','RebuildDiy','GoToKitchen') {
        $calls=($panel.Methods | Where-Object Name -eq $name).Body.Instructions.Operand.Name
        Assert-BrowserCheck ($calls -contains 'RevealCard') "$name positions the current card synchronously"
    }
    $setup=($panel.Methods | Where-Object Name -eq 'SetupView').Body.Instructions
    Assert-BrowserCheck ([bool]($setup | Where-Object { $_.Operand.Name -eq 'm_bScrollToSelectedElement' -and
        $_.Previous.OpCode.Name -eq 'ldc.i4.0' })) 'Native selection tween cannot override the card wall'
    Assert-BrowserCheck (($setup.Operand.Name -contains 'set_padding') -and ($setup.Operand.Name -contains 'set_ourPadding') -and
        ($setup.Operand.Name -contains 'set_offsetMin') -and ($setup.Operand.Name -contains 'set_offsetMax')) 'Card grid reserves bottom shadow padding and clears viewport offsets'
    $reveal=($panel.Methods | Where-Object Name -eq 'RevealCard').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($reveal -contains 'ScrollToEntry') -and ($reveal -contains 'CardOffset') -and
        ($reveal -contains 'set_verticalNormalizedPosition')) 'Cancel delayed restore and apply visible offset immediately'
    Assert-BrowserCheck ($module.GetType('LevelBrowser.PanelGraphic').BaseType.Name -eq 'MaskableGraphic') 'Card meshes participate in scroll masking'
    $members = $module.GetMemberReferences() | ForEach-Object { $_.DeclaringType.Name + '.' + $_.Name }
    foreach ($required in @('FrontendOptionsMenu.m_ScrollView','BaseMenuBehaviour.OnShow',
            'BaseMenuBehaviour.OnHide','T17NavigableGrid.m_ContentIsDynamic','T17NavigableGrid.AddNewObject',
            'T17ScrollView.ScrollToEntry','T17Button.OnButtonSelect','T17Button.OnButtonPointerEnter',
            'Button.set_onClick','T17GridLayoutGroup.set_constraintCount','T17GridLayoutGroup.set_cellSize',
            'MetaGameProgress.GetLastSaveSlot','HighScoreRepository.GetScore')) {
        Assert-BrowserCheck ($members -contains $required) "Native browser binding $required"
    }
    foreach ($manual in @('Input.get_mousePosition','Input.get_mouseScrollDelta','Input.GetMouseButtonDown',
            'RectTransformUtility.RectangleContainsScreenPoint','T17Button.OnSubmit','T17Button.OnSelect')) {
        Assert-BrowserCheck ($members -notcontains $manual) "No manual routing via $manual"
    }
    Assert-BrowserCheck (!($module.AssemblyReferences | Where-Object Name -like '*ModSettings*')) 'ConfigSettings keeps zero compile-time dependency on OC2ModSettings'
    $startCalls = ($browser.Methods | Where-Object Name -eq 'Start').Body.Instructions.Operand.Name
    $favCalls = ($browser.Methods | Where-Object Name -eq 'InitFavorites').Body.Instructions.Operand.Name
    $catalogLoad=($browser.Methods | Where-Object Name -eq 'RefreshDiyCatalog').Body.Instructions.Operand.Name
    $preferenceCheck=($browser.Methods | Where-Object Name -eq 'CheckSavedDiyPreferences').Body.Instructions.Operand.Name
    Assert-BrowserCheck (($updateCalls -contains 'CheckSavedDiyPreferences') -and
        ($preferenceCheck -contains 'RefreshDiyCatalog') -and
        (($catalogLoad -join ' ') -match 'Refresh .*IsCatalogLoading .*ApplyDiyPreferences')) 'Stable ID migration checks for a complete local catalog before saving'
    Assert-BrowserCheck (($startCalls -contains 'TryConnectModSettings') -and ($startCalls -contains 'SyncLanguage') -and
        ($destroyCalls -contains 'Dispose') -and ($favCalls -contains 'HiddenTag')) 'Browser wires config i18n lifecycle and hides internal favorite keys'
    foreach ($library in @('mscorlib','System','System.Core')) {
        $runtime = [Mono.Cecil.ModuleDefinition]::ReadModule("$managed/$library.dll")
        try {
            foreach ($reference in $module.GetTypeReferences()) {
                if ($reference.Scope.Name -eq $library -and !$runtime.GetType($reference.FullName)) {
                    throw "Missing Unity Mono type in $library.dll: $($reference.FullName)"
                }
            }
            Write-Output "PASS Unity Mono references in $library.dll"
        } finally { $runtime.Dispose() }
    }
} finally { $module.Dispose() }

$historyType=$plugin.GetType('LevelBrowser.Recommendations',$true)
$history=[Activator]::CreateInstance($historyType,$true)
$addPick=$historyType.GetMethod('Add',$flags)
$prunePicks=$historyType.GetMethod('Prune',$flags)
$encodePicks=$historyType.GetMethod('Encode',$flags)
$keys=$historyType.GetField('Keys',$flags).GetValue($history)
$seats=[System.Collections.Generic.Dictionary[UInt64,Int32]]::new()
$seats.Add(10,1)
$seats.Add(20,2)
Assert-BrowserCheck ($addPick.Invoke($history,@('-1:1',[uint64]10,[single]0))) 'First recommendation succeeds immediately'
Assert-BrowserCheck (!$addPick.Invoke($history,@('-1:2',[uint64]10,[single]1.99))) 'Host rejects another suggestion within two seconds'
Assert-BrowserCheck ($addPick.Invoke($history,@('diy:YQ==:Yg==',[uint64]20,[single]0))) 'Cooldown is independent per machine'
Assert-BrowserCheck ($addPick.Invoke($history,@('-1:1',[uint64]20,[single]2))) 'Same kitchen can be suggested again after two seconds'
Assert-BrowserCheck ($encodePicks.Invoke($history,@($seats)) -eq '6|-1:1,4|diy:YQ==:Yg==') 'Merge senders and bring repeated kitchen to front without losing history'
$seats.Remove(20) | Out-Null
$seats[[uint64]10]=3
$prunePicks.Invoke($history,@($seats))
Assert-BrowserCheck ($encodePicks.Invoke($history,@($seats)) -eq '8|-1:1') 'Departure removes only the departing player and reassigns remaining seats'
foreach ($i in 1..41) { $null=$addPick.Invoke($history,@("0:$i",[uint64]10,[single]($i*2))) }
Assert-BrowserCheck ($keys.Count -eq 40 -and $keys[0] -eq '0:41' -and $keys[39] -eq '0:2') 'Retain only the latest 40 distinct kitchens'
$seats.Clear()
$prunePicks.Invoke($history,@($seats))
Assert-BrowserCheck ($keys.Count -eq 0) 'Empty room retains no recommendations'

$ready = $plugin.GetType('LevelBrowser.FrontendLoad',$true).GetMethod('Ready',$flags)
# Both recorded returns failed on the StartScreen frame, before Finish.
# Replay those frames with input already available, then simulate the
# transition completing. Finish itself need not clear IsLoading immediately.
foreach ($frame in @(36830,41075)) {
    $nextFrame=$frame+1
    Assert-BrowserCheck (!$ready.Invoke($null,@($frame,$frame,$true,$true))) "Defer early open on frame $frame"
    Assert-BrowserCheck (!$ready.Invoke($null,@($frame,$nextFrame,$true,$true))) "Wait through transition after frame $frame"
    Assert-BrowserCheck ($ready.Invoke($null,@($frame,$nextFrame,$false,$true))) "Restore when transition ends after frame $frame"
}
Assert-BrowserCheck (!$ready.Invoke($null,@(10,11,$false,$false))) 'Wait for a gamepad user and event system'
Assert-BrowserCheck ($ready.Invoke($null,@(10,12,$false,$true))) 'Restore at the first ready frame'
Assert-BrowserCheck (!$ready.Invoke($null,@(10,10,$false,$true))) 'Finish before Show still allows canvas Start to run'
foreach ($spec in @('FrontendOptionsMenu.Show','FrontendOptionsMenu.Hide','FrontendOptionsMenu.ResetOptions',
        'FrontendMenuBehaviour.Show','FrontendRootMenu.SearchAllForMenuOfType','LoadingScreenFlow.get_IsLoading',
        'FrontendRootMenu.OnMenuShow','FrontendRootMenu.OnMenuHide','FrontendRootMenu.DoNavigateOnUICancel',
        'T17ScrollView.Show','T17ScrollView.ScrollToEntry','T17ScrollView.ResetSelection',
        'T17NavigableGrid.ClearContents','T17NavigableGrid.AddNewObject','T17Button.SetEventSystem','T17Button.OnSelect','T17Button.OnDeselect',
        'T17Button.OnSubmit','T17Text.SetNonLocalizedText','T17EventSystem.GetPendingSelectedGameObject',
        'InGameRootMenu.OnMenuShow','InGameRootMenu.OnMenuHide','InGameRootMenu.DoNavigateOnUICancel',
        'ClientWorldMapFlowController.OnGameStateChanged','ClientWorldMapFlowController.UpdateSynchronising',
        'AssetBundles.AssetBundleManager.UnloadAssetBundle','AssetBundles.AssetBundleManager.GetLoadedAssetBundle',
        'ClientFlowControllerBase.OnGameStateChanged','ClientFlowControllerBase.RunLevelEnd','GameUtils.QuitLevel','GameSession.SaveSession',
        'ServerMapAvatarControls.FindNodeForLevel','MapAvatarGroundCast.ForceUpdateNow',
        'MapAvatarControls.CalculateCurrentSelectable','ServerMapAvatarControls.Update_Selection',
        'SelectSaveDialog.ShowSlotElements','T17FrontendFlow.ShowClientSaveDialog','SaveSlotElement.OnSaveGameReady',
        'FrontendRootMenu.Show','SelectSaveDialog.Hide','SaveSlotElement.OnSlotClicked','SaveSlotElement.TriggerSlotRoutine',
        'SaveSlotElement.SaveNewGame','SaveSlotElement.CleanUp',
        'SaveSlotElement.ServerLoadCampaign','ServerCampaignFlowController.GetNextScene',
        'GameModes.Horde.ServerHordeFlowController.GetNextScene','ServerMessenger.SetupCoopSession',
        'ConnectionStatus.IsHost','ConnectionStatus.IsInSession','PCSaveManager.GetFileAddress')) {
    $split = $spec.LastIndexOf('.')
    $type = $asm.GetType($spec.Substring(0,$split),$true)
    Assert-BrowserCheck ($null -ne $type.GetMethod($spec.Substring($split+1),$flags)) $spec
}
$load = $asm.GetType('ServerMessenger').GetMethod('LoadLevel',$flags,$null,
    [Type[]]@([uint32],[uint32],[GameState],[GameState]),$null)
Assert-BrowserCheck ($null -ne $load) 'Load by level index'
foreach ($pair in @('FrontendOptionsMenu:m_SyncOptions','FrontendOptionsMenu:m_ConsoleTopSelectable',
        'SaveSlotElement:m_slotState','SaveSlotElement:m_slotClickedRoutine','ClientWorldMapFlowController:m_popupRoutine','ClientFlowControllerBase:m_outroRoutine',
        'SaveSlotElement:m_bTriggeredLoad','T17FrontendFlow:m_CoopGameSessionPrefabs','T17FrontendFlow:m_ClientSavePayload',
        'Team17.Online.SteamOnlineMultiplayerSessionCoordinator:m_lobbyId',
        'ConnectionStatus:m_iOnlineMultiplayerSessionCoordinator')) {
    $name,$field = $pair.Split(':')
    Assert-BrowserCheck ($null -ne $asm.GetType($name).GetField($field,$flags)) $pair
}

$sceneLoad = $asm.GetType('ServerMessenger').GetMethod('LoadLevel',$flags,$null,
    [Type[]]@([string],[GameState],[bool],[GameState]),$null)
Assert-BrowserCheck ($null -ne $sceneLoad) 'Return via named scene'
foreach ($name in @('BepInEx','0Harmony')) {
    [void][Reflection.Assembly]::LoadFrom("$GameDir/BepInEx/core/$name.dll")
}
& "$PSScriptRoot/DiyBundles.ps1" -Plugin $plugin -GameDir $GameDir
& "$PSScriptRoot/EmcPicker.ps1" -Plugin $plugin
& "$PSScriptRoot/DiyWorldMap.ps1" -Plugin $plugin
# Reproduce the native manager sweeping non-current scene bundles after
# loading the kitchen, InGameMenu, and then WorldMap. A single extra reference
# would be lost on the second sweep. The next StartScreen load adds one.
$leaseType = $plugin.GetType('LevelBrowser.Browser+MapAssets')
Assert-BrowserCheck ($null -ne $leaseType) 'Map template retains its StartScreen scripts across scene unloads'
$lease = [Activator]::CreateInstance($leaseType,$true)
$defer = $leaseType.GetMethod('Defer',$flags)
$finish = $leaseType.GetMethod('Finish',$flags)
Assert-BrowserCheck (!$defer.Invoke($lease,@('startscreen',1,$false))) 'Normal campaign unload stays native'
Assert-BrowserCheck (!$defer.Invoke($lease,@('startscreen_base',1,$true))) 'Other bundles stay native'
Assert-BrowserCheck (!$defer.Invoke($lease,@('startscreen',2,$true))) 'Allow redundant StartScreen references to drain'
foreach ($scene in @('Kitchen','InGameMenu','Loading','WorldMap','InGameMenu','NextKitchen')) {
    Assert-BrowserCheck ($defer.Invoke($lease,@('startscreen',1,($scene -eq 'Kitchen')))) "Keep template scripts through $scene"
}
Assert-BrowserCheck ($finish.Invoke($lease,@(2))) 'Release one deferred reference on frontend reload'
Assert-BrowserCheck (!$finish.Invoke($lease,@(2))) 'Repeated menu show cannot release twice'
Assert-BrowserCheck (!$defer.Invoke($lease,@('startscreen',1,$false))) 'Return restores ordinary scene cleanup'
[void]$defer.Invoke($lease,@('startscreen',1,$true))
Assert-BrowserCheck (!$finish.Invoke($lease,@(1))) 'Never unload the current frontend last reference'
if ($Configuration -eq 'Debug') {
    $previewGate=$plugin.GetType('LevelBrowser.Browser').GetMethod('CanPreviewGuest',$flags)
    Assert-BrowserCheck ($previewGate.Invoke($null,@($false,$false,1))) 'Solo frontend allows local guest preview'
    foreach ($case in @(@($true,$false,1),@($false,$true,1),@($false,$false,2))) {
        Assert-BrowserCheck (!$previewGate.Invoke($null,$case)) "No preview with lobby/session/players $case"
    }
}
$hiddenAction=$plugin.GetType('LevelBrowser.Browser').GetMethod('HiddenGuestAction',$flags)
foreach ($case in @(
    @($false,$true,'next kitchen',$false,'Stay'),
    @($false,$true,'',$false,'Stay'),
    @($false,$false,'legacy view',$false,'Stay'),
    @($false,$true,'next kitchen',$true,'Restore'),
    @($false,$false,'',$true,'Leave'),
    @($true,$true,'next kitchen',$true,'Leave')
)) {
    Assert-BrowserCheck ($hiddenAction.Invoke($null,$case[0..3]).ToString() -eq $case[4]) "Hidden guest picker/browse/view/return $case"
}
$chefGate=$plugin.GetType('LevelBrowser.Browser').GetMethod('SupportsChefGrid',$flags)
foreach ($version in '2.6.0.1','2.99.9','3.0.0','3.0.0.1','4.0.0') {
    Assert-BrowserCheck ($chefGate.Invoke($null,@([version]$version)) -eq ([version]$version -ge [version]'3.0.0')) "Chef grid version gate $version"
}
$entryFocus=$plugin.GetType('LevelBrowser.Browser+EntryFocus',$true)
$initialSource=$plugin.GetType('LevelBrowser.Browser',$true).GetMethod('InitialSource',$flags)
foreach ($case in @(@('Official',1),@('Favorites',0),@('DIY',2),@('FirstCard',-1))) {
    $choice=[Enum]::Parse($entryFocus,$case[0])
    Assert-BrowserCheck ($initialSource.Invoke($null,@($choice,$true,$false)) -eq $case[1]) "Menu entry focuses $choice"
    Assert-BrowserCheck ($initialSource.Invoke($null,@($choice,$true,$true)) -eq -1) "Restoring a kitchen bypasses $choice"
}
Assert-BrowserCheck ($initialSource.Invoke($null,@([Enum]::Parse($entryFocus,'DIY'),$false,$false)) -eq 1) 'Missing DIYLevel selects the official tab'

$decode = $plugin.GetType('LevelBrowser.Browser',$true).GetMethod('DecodeCards',$flags)
$stepTab=$plugin.GetType('LevelBrowser.Browser').GetMethod('StepTab',$flags)
$tabState=$plugin.GetType('LevelBrowser.Browser').GetMethod('ResolveTab',$flags)
$wall=$plugin.GetType('LevelBrowser.Browser+NativePanel')
$showSaveAction=$wall.GetMethod('ShowSaveAction',$flags)
foreach ($guest in $true,$false) {
    foreach ($preparing in $true,$false) {
        foreach ($hasLevel in $true,$false) {
            $split=$showSaveAction.Invoke($null,@($guest,$preparing,$hasLevel))
            Assert-BrowserCheck ($split -eq (!$guest -and !$preparing -and $hasLevel)) "Split host actions guest=$guest preparing=$preparing level=$hasLevel"
        }
    }
}
$fitLegend=$wall.GetMethod('LegendFit',$flags)
foreach ($case in @(@(720,0,1),@(845,0,1),@(1020,175,1),@(1600,755,1),@(2000,755,0.8))) {
    $fit=$fitLegend.Invoke($null,@([single]$case[0],[single]845,[single]1600))
    Assert-BrowserCheck ($fit.x -eq $case[1] -and [Math]::Abs($fit.y-$case[2]) -lt 0.0001) "Legend width $($case[0]) expands the bar before scaling"
}
$stroke=$wall.GetMethod('FavoriteStroke',$flags)
Assert-BrowserCheck ($stroke.Invoke($null,@(50,45)) -and $stroke.Invoke($null,@(84,95)) -and
    $stroke.Invoke($null,@(76,73)) -and !$stroke.Invoke($null,@(84,73))) 'F has a tall stem and a shorter middle arm'
foreach ($y in 38..67) {
    foreach ($x in 57..91) {
        if ($stroke.Invoke($null,@($x,$y))) { throw "Unexpected bottom stroke on F at $x,$y" }
    }
}
Assert-BrowserCheck $true 'F key has no lower arm or residual E pixels'
$edge=$wall.GetMethod('Pressed',$flags)
foreach ($sample in @(@(0,3,$true,0),@(3,3,$false,0),@(3,0,$false,0),@(0,1,$false,1),@(1,3,$false,2),@(3,3,$false,0),@(3,0,$true,0))) {
    $result=$edge.Invoke($null,@($sample[0],$sample[1],$sample[2]))
    Assert-BrowserCheck ($result -eq $sample[3]) "X/Y transition $($sample[0]) to $($sample[1]) suppressed=$($sample[2])"
}
$icon=$wall.GetMethod('Icon',$flags)
$buttons=[ControlPadInput+Button[]]@('A','B','Y','X')
foreach ($button in $buttons) {
    $index=[array]::IndexOf($buttons,$button)
    foreach ($size in 30,35,36) {
        $markup=$icon.Invoke($null,@($buttons,$button,$size))
        Assert-BrowserCheck ($markup -eq "<quad material=$index size=$size />") "Native hint resolves $button at slot $index size $size"
    }
}
$offset=$wall.GetMethod('CardOffset',$flags)
$follow=$wall.GetMethod('VisibleCard',$flags)
$wheel=$wall.GetMethod('WheelSensitivity',$flags)
foreach ($count in 1,12,13,16,45,403) {
    $height=[single]($layout.WallHeight+$layout.CardDepth)
    $limit=[single][Math]::Max(0.0,([Math]::Ceiling($count/4)*$layout.Pitch-16+$layout.CardDepth-$height))
    $sensitivity=$wheel.Invoke($null,@($height,$limit))
    $step=$sensitivity*(1+9*$height/($height+$limit))*$limit
    $expectedStep=if ($limit -gt 0) { $height/6 } else { 0 }
    Assert-BrowserCheck ([Math]::Abs($step-$expectedStep) -lt 0.01) "Wheel step for $count cards is one sixth of the viewport or zero without overflow"
    $y=[single]0
    foreach ($n in @(0,($count-1),0)+@(0..($count-1))+@(($count-1)..0)) {
        $y=$offset.Invoke($null,@([int]$n,$y,$height,$limit))
        $start=[Math]::Floor($n/4)*$layout.Pitch
        if ($y -lt 0 -or $y -gt $limit -or $start -lt $y -or $start+$layout.CardHeight+$layout.CardDepth -gt $y+$height) {
            throw "Card $n outside viewport at $y for $count cards"
        }
    }
    foreach ($fraction in 0,0.17,0.51,0.99,1) {
        $y=[single]($limit*$fraction)
        foreach ($from in 0,($count-1)) {
            $n=$follow.Invoke($null,@([int]$from,[int]$count,$y,$height))
            $start=[Math]::Floor($n/4)*$layout.Pitch
            if ($n -lt 0 -or $n -ge $count -or $start -lt $y -or $start+$layout.CardHeight+$layout.CardDepth -gt $y+$height) {
                throw "Wheel left card $n outside viewport at $y for $count cards"
            }
        }
    }
    Assert-BrowserCheck $true "Restore, rapid navigation and scrollbar jumps keep focus and shadow visible for $count cards"
}
foreach ($selected in @($true,$false)) {
    Assert-BrowserCheck ($tabState.Invoke($null,@($selected,$true)).ToString() -eq 'Focused') "Focus wins over tab selection $selected"
}
Assert-BrowserCheck ($tabState.Invoke($null,@($true,$false)).ToString() -eq 'Selected') 'Active category and filter stay selected away from focus'
Assert-BrowserCheck ($tabState.Invoke($null,@($false,$false)).ToString() -eq 'Idle') 'Inactive tabs use the idle palette'
$initialSlot=$plugin.GetType('LevelBrowser.Browser').GetMethod('InitialSaveOption',$flags)
$askGuest=$plugin.GetType('LevelBrowser.Browser').GetMethod('ShouldPromptGuest',$flags)
Assert-BrowserCheck ($askGuest.Invoke($null,@($true,'first',$null,$false))) 'Unconfirmed guest gets a picker on host launch'
Assert-BrowserCheck (!$askGuest.Invoke($null,@($true,'first','first',$false))) 'Cancel stays dismissed during the same launch'
Assert-BrowserCheck ($askGuest.Invoke($null,@($true,'second','first',$false))) 'Another launch of the same kitchen can prompt again'
Assert-BrowserCheck (!$askGuest.Invoke($null,@($true,'second','first',$true))) 'Already confirmed guest skips picker'
Assert-BrowserCheck (!$askGuest.Invoke($null,@($true,$null,$null,$false)) -and
    !$askGuest.Invoke($null,@($false,'first',$null,$false))) 'Browsing alone never opens a guest picker'
foreach ($slot in 0..2) {
    Assert-BrowserCheck ($initialSlot.Invoke($null,@($slot,$true)) -eq $slot) "Open on selected slot index $slot"
    Assert-BrowserCheck ($initialSlot.Invoke($null,@($slot,$false)) -eq 3) "Unreadable slot index $slot falls back to Cancel"
}
$nextMode=$plugin.GetType('LevelBrowser.Browser').GetMethod('NextMode',$flags)
Assert-BrowserCheck ($nextMode.Invoke($null,@(7,[GameModes.Kind]::Campaign)) -eq [GameModes.Kind]::Practice) 'Normal to practice'
Assert-BrowserCheck ($nextMode.Invoke($null,@(5,[GameModes.Kind]::Campaign)) -eq [GameModes.Kind]::Survival) 'Skip an unsupported official mode'
Assert-BrowserCheck ($nextMode.Invoke($null,@(1,[GameModes.Kind]::Campaign)) -eq [GameModes.Kind]::Campaign) 'Fixed normal mode'
$setting=$plugin.GetType('LevelBrowser.Browser').GetMethod('ReadSetting',$flags)
foreach ($value in 0..2) {
    Assert-BrowserCheck ($setting.Invoke($null,@("@:$value")) -eq $value -and
        $setting.Invoke($null,@("#:$value")) -eq $value) "Guest reads host DIY mode and slot $value"
}
foreach ($invalid in @('@:3','@:','#:10','@:-1','a:0','')) {
    Assert-BrowserCheck ($setting.Invoke($null,@($invalid)) -eq -1) "Ignore malformed DIY setting '$invalid'"
}

# Test built-in DIY game mode variant checks and incompatibility metadata.
Add-Type -ReferencedAssemblies "$managed/Assembly-CSharp.dll" -TypeDefinition @'
public class ModeTestKitchen {
    public string levelType = "Campaign";
    public ModeTestKitchen config_1p, config_2p;
    public int[] scriptedRecipes;
}
'@
$provider=[ModeTestKitchen]::new()
$bridge=$plugin.GetType('LevelBrowser.DiyModes',$true)
$allowed=$bridge.GetMethod('AllowsVariants',$flags)
$provider.config_1p=[ModeTestKitchen]::new()
$provider.config_2p=[ModeTestKitchen]::new()
$provider.config_2p.scriptedRecipes=@(1)
Assert-BrowserCheck ($allowed.Invoke($null,@($provider,1)) -and !$allowed.Invoke($null,@($provider,2))) 'DIY support depends on player-specific recipes'
foreach ($type in @('Horde','Dynamic')) {
    $provider.levelType=$type
    Assert-BrowserCheck (!$allowed.Invoke($null,@($provider,1))) "Do not offer practice for $type"
}
Assert-BrowserCheck (!$allowed.Invoke($null,@($null,1))) 'Null kitchen info does not allow variants'
$incompat = $plugin.GetType('LevelBrowser.Browser',$true).GetCustomAttributesData() |
    Where-Object { $_.AttributeType.Name -eq 'BepInIncompatibility' -and
        $_.ConstructorArguments.Count -gt 0 -and $_.ConstructorArguments[0].Value -eq 'com.ch3ngyz.plugin.diylevel.sorting' }
Assert-BrowserCheck ([bool]$incompat) 'Declare BepInIncompatibility with Experience Optimization'
foreach ($count in @(2,3,6)) {
    Assert-BrowserCheck ($stepTab.Invoke($null,@(0,-1,$count)) -eq $count-1) "Wrap left within $count tabs"
    $lastTab=$count-1
    Assert-BrowserCheck ($stepTab.Invoke($null,@($lastTab,1,$count)) -eq 0) "Wrap right within $count tabs"
}
$planType=$plugin.GetType('LevelBrowser.SavePlan',$true)
$missing=$plugin.GetType('LevelBrowser.Slots',$true).GetMethod('FileMissing',$flags)
Assert-BrowserCheck (!$missing.Invoke($null,@($PSCommandPath))) 'Existing files rule out new slot creation'
Assert-BrowserCheck ($missing.Invoke($null,@("$PSScriptRoot/absent-slot-fixture/unused.save"))) 'Missing file or parent is an empty slot'
$invalidRejected=$false
try { [void]$missing.Invoke($null,@($null)) } catch { $invalidRejected=$true }
Assert-BrowserCheck $invalidRejected 'Invalid paths are not evidence of an empty slot'
$quitMatch = $plugin.GetType('LevelBrowser.Browser').GetMethod('MatchesKitchenQuit',$flags)
Assert-BrowserCheck ($quitMatch.Invoke($null,@('Loading','Kitchen9','Kitchen9','WorldMap'))) 'Quit during an official kitchen load routes to the browser'
Assert-BrowserCheck ($quitMatch.Invoke($null,@('Kitchen9','Kitchen9','StartScreen','WorldMap'))) 'Quit in an active kitchen still matches'
Assert-BrowserCheck (!$quitMatch.Invoke($null,@('Loading','Kitchen9','WorldMap','WorldMap')) -and
    !$quitMatch.Invoke($null,@('Loading','Kitchen9','StartScreen','WorldMap')) -and
    !$quitMatch.Invoke($null,@('WorldMap','Kitchen9','Kitchen9','WorldMap'))) 'Ignore unrelated loads and native map exits'
$mapQuit = $plugin.GetType('LevelBrowser.Browser').GetMethod('PreserveMapTarget',$flags)
Assert-BrowserCheck ($mapQuit.Invoke($null,@($true,$true,$false)) -and
    !$mapQuit.Invoke($null,@($false,$true,$false)) -and !$mapQuit.Invoke($null,@($true,$true,$true))) 'A second external quit on the map preserves the selection but explicit exit and ongoing transfers do not'
$launchType=$plugin.GetType('LevelBrowser.LaunchRequest',$true)
$reuse=$launchType.GetMethod('CanReuseSession',$flags)
Assert-BrowserCheck ($reuse.Invoke($null,@($false,$false,-1,1,-1,1))) 'Same campaign and slot reuse the map session'
Assert-BrowserCheck (!$reuse.Invoke($null,@($false,$false,2,1,-1,1))) 'Switching DLC requires the frontend'
Assert-BrowserCheck (!$reuse.Invoke($null,@($false,$false,2,0,2,1))) 'Switching slots requires the frontend'
Assert-BrowserCheck (!$reuse.Invoke($null,@($false,$true,2,1,2,1))) 'Guest slot change requires the frontend'
Assert-BrowserCheck (!$reuse.Invoke($null,@($true,$false,15,1,15,1))) 'DIYLevel owns DIY session creation'
$acceptReport=$launchType.GetMethod('AcceptReport',$flags)
$message=$launchType.GetProperty('Message',$flags)
$matchesKey=$launchType.GetMethod('Matches',$flags)
$confirmedKey=$launchType.GetMethod('ConfirmedKey',$flags)
foreach ($key in @('-1:1','diy:YWJj:ZGVm')) {
    $first=[Activator]::CreateInstance($launchType,$flags,$null,@($key,"scene",[GameModes.Kind]::Survival,$key),$null)
    $next=[Activator]::CreateInstance($launchType,$flags,$null,@($key,"scene",[GameModes.Kind]::Survival,$key),$null)
    $ack=$message.GetValue($first,$null)
    $newRequest=$message.GetValue($next,$null)
    Assert-BrowserCheck ($confirmedKey.Invoke($null,@($ack,$ack,'')) -eq $key) "Native picker arrives before picker metadata for $key"
    Assert-BrowserCheck ($confirmedKey.Invoke($null,@($ack,'',$ack)) -eq $key) "Picker survives request retirement for $key"
    Assert-BrowserCheck ($null -eq $confirmedKey.Invoke($null,@($ack,$newRequest,$ack))) "Stale picker cannot approve another round of $key"
    Assert-BrowserCheck ($null -eq $confirmedKey.Invoke($null,@($null,$ack,$ack)) -and
        $null -eq $confirmedKey.Invoke($null,@($ack,'',''))) "No automatic choice without matching guest and host consent for $key"
    Assert-BrowserCheck ($message.GetValue($first,$null) -ne $message.GetValue($next,$null)) "Distinct requests for the same kitchen $key"
    $wrongKey=$key+'x'
    Assert-BrowserCheck ($matchesKey.Invoke($null,@($message.GetValue($first,$null),$key)) -and
        !$matchesKey.Invoke($null,@($message.GetValue($first,$null),$wrongKey))) "Bind picker request to kitchen $key"
}
$modeFor = $launchType.GetMethod('ModeFor',$flags)
Assert-BrowserCheck ($modeFor.Invoke($first,@('scene')) -eq [GameModes.Kind]::Survival -and
    $modeFor.Invoke($first,@('other')) -eq [GameModes.Kind]::Campaign) 'DIY mode is scoped to the requested scene'
$dispatchType=$plugin.GetType('LevelBrowser.DiyDispatch')
Assert-BrowserCheck ($null -ne $dispatchType) 'DIY dispatch must retain the requested mode after picker completion'
$dispatch=[Activator]::CreateInstance($dispatchType,$true)
$begin=$dispatchType.GetMethod('Begin',$flags)
$finish=$dispatchType.GetMethod('PickerClosed',$flags)
$take=$dispatchType.GetMethod('Take',$flags)
foreach ($kind in @([GameModes.Kind]::Practice,[GameModes.Kind]::Survival)) {
    $req=[Activator]::CreateInstance($launchType,$flags,$null,@('diy:test','s_test_level',$kind,'diy:test'),$null)
    foreach ($delayed in @($false,$true)) {
        $begin.Invoke($dispatch,@($req))
        if ($delayed) { $finish.Invoke($dispatch,@($true)) }
        Assert-BrowserCheck ($take.Invoke($dispatch,@('s_test_level')) -eq $kind) "DIY $kind reaches dispatch with config delay=$delayed"
        if (!$delayed) { $finish.Invoke($dispatch,@($true)) }
        Assert-BrowserCheck ($take.Invoke($dispatch,@('s_test_level')) -eq [GameModes.Kind]::Campaign) 'Native reentry cannot reuse a consumed mode'
    }
}
$begin.Invoke($dispatch,@($first))
$finish.Invoke($dispatch,@($false))
Assert-BrowserCheck ($take.Invoke($dispatch,@('scene')) -eq [GameModes.Kind]::Campaign) 'Cancelling the picker discards the mode'
$begin.Invoke($dispatch,@($first))
$finish.Invoke($dispatch,@($true))
Assert-BrowserCheck ($take.Invoke($dispatch,@('other')) -eq [GameModes.Kind]::Campaign -and
    $take.Invoke($dispatch,@('scene')) -eq [GameModes.Kind]::Campaign) 'Unrelated dispatch invalidates the deferred mode'
Assert-BrowserCheck ($acceptReport.Invoke($first,@($null,$false))) 'Matching DIY versions require no additional confirmation'
Assert-BrowserCheck (!$acceptReport.Invoke($first,@('mismatch',$false))) 'New version warning during preparation stops launch'
Assert-BrowserCheck ($acceptReport.Invoke($first,@('mismatch',$true)) -and $acceptReport.Invoke($first,@('mismatch',$false))) 'Confirmed warning survives the frontend transition'
Assert-BrowserCheck (!$acceptReport.Invoke($first,@('new version',$false))) 'Different reports require confirmation again'
Assert-BrowserCheck (!$acceptReport.Invoke($next,@('mismatch',$false))) 'Confirmation does not carry over to a new request'
$focusType=$plugin.GetType('LevelBrowser.MapFocus',$true)
$focus=[Activator]::CreateInstance($focusType,$true)
function Test-Focus([string]$Key,[single]$Time) {
    $value=if($Key){$Key}else{$null}
    return $focusType.GetMethod('Tick',$flags).Invoke($focus,@($value,$Time))
}
Assert-BrowserCheck (!(Test-Focus '1-6' 0) -and !(Test-Focus '2-1' 0.8) -and !(Test-Focus '2-1' 1.5)) 'Changing focus resets the one second delay'
Assert-BrowserCheck ((Test-Focus '2-1' 2) -and !(Test-Focus '2-1' 4)) 'Stable target moves the van once'
Assert-BrowserCheck (!(Test-Focus '2-2' 5) -and !(Test-Focus '' 5.5) -and !(Test-Focus '2-2' 7)) 'Leaving active map cancels a pending preview'
$plan=[Activator]::CreateInstance($planType,$true)
function Invoke-SavePlan([string]$Method,[object[]]$Values) {
    $planType.GetMethod($Method,$flags).Invoke($plan,$Values)
}
Assert-BrowserCheck ((Invoke-SavePlan Get @(-1,-1)) -eq 0) 'Invalid last save starts on first slot'
Assert-BrowserCheck (!(Invoke-SavePlan Matches @(-1,0,$false))) 'Preview does not confirm'
Invoke-SavePlan Approve @(-1,0,$false)
Assert-BrowserCheck (!(Invoke-SavePlan Matches @(-1,2,$false))) 'A different slot has no consent'
Assert-BrowserCheck ((Invoke-SavePlan Get @(15,1)) -eq 1) 'Official selection cannot affect DIY selection'
Invoke-SavePlan Approve @(15,2,$true)
Assert-BrowserCheck ((Invoke-SavePlan Get @(15,1)) -eq 2) 'Selecting a dialog option commits its slot'
Assert-BrowserCheck (Invoke-SavePlan Matches @(-1,0,$false)) 'Changing DIY leaves story confirmed'
Assert-BrowserCheck (Invoke-SavePlan Matches @(15,2,$true)) 'Consent for new DIY save'
Assert-BrowserCheck (!(Invoke-SavePlan Matches @(15,2,$false))) 'Refuse changed file after preview'
Invoke-SavePlan Loaded @(15,2)
Assert-BrowserCheck (Invoke-SavePlan Matches @(15,2,$false)) 'Newly created slot reusable'
Invoke-SavePlan Select @(-1,1)
Invoke-SavePlan Select @(-1,0)
Assert-BrowserCheck (!(Invoke-SavePlan Matches @(-1,0,$false))) 'Switching back needs consent'
Invoke-SavePlan Leave @()
Assert-BrowserCheck (!(Invoke-SavePlan Matches @(15,2,$false))) 'Leaving lobby clears consent'
Assert-BrowserCheck ((Invoke-SavePlan Get @(15,0)) -eq 2) 'Leaving lobby remembers slot'
Assert-BrowserCheck (!(Invoke-SavePlan ReadyDiy @(2,'A',$false,$true))) 'Remembering a number alone does not confirm a DIY save'
Invoke-SavePlan ApproveDiy @(0,'A',$false)
Assert-BrowserCheck (!(Invoke-SavePlan MatchesDiy @(0,'B',$false))) 'Native picker requires a preview for the selected set'
Assert-BrowserCheck (Invoke-SavePlan ReadyDiy @(0,'B',$true,$true)) 'A filled slot carries over to an empty slot in another set'
Assert-BrowserCheck (Invoke-SavePlan MatchesDiy @(0,'B',$true)) 'The new set can create its own save'
Assert-BrowserCheck (!(Invoke-SavePlan MatchesDiy @(0,'B',$false))) 'A file appearing after preview stops auto-selection'
Assert-BrowserCheck (!(Invoke-SavePlan ReadyDiy @(0,'A',$true,$true))) 'Switching back detects a disappeared file'
Assert-BrowserCheck (!(Invoke-SavePlan ReadyDiy @(0,'C',$false,$false))) 'An unreadable save cannot inherit confirmation'
Invoke-SavePlan ApproveDiy @(0,'B',$false)
Assert-BrowserCheck (Invoke-SavePlan MatchesDiy @(0,'B',$false)) 'A newly loaded DIY save is reusable'
Invoke-SavePlan ApproveDiy @(1,'B2',$true)
Assert-BrowserCheck ((Invoke-SavePlan Get @(15,0)) -eq 1) 'Changing the DIY number updates all sets'
Assert-BrowserCheck (Invoke-SavePlan ReadyDiy @(1,'A2',$false,$true)) 'An empty slot carries over to a filled slot in another set'
Assert-BrowserCheck (!(Invoke-SavePlan MatchesDiy @(0,'A',$false))) 'Old slot cannot be submitted'
Invoke-SavePlan Leave @()
Assert-BrowserCheck (!(Invoke-SavePlan ReadyDiy @(1,'A2',$false,$true))) 'Leaving clears DIY confirmations'
Invoke-SavePlan ApproveDiy @(2,$null,$false)
Assert-BrowserCheck (Invoke-SavePlan MatchesDiySlot @(2)) 'Native selection without a set confirms the shared number'
Assert-BrowserCheck (!(Invoke-SavePlan MatchesDiy @(2,'A3',$false))) 'Deferred selection does not invent a file state'
Assert-BrowserCheck (Invoke-SavePlan ReadyDiy @(2,'A3',$true,$true)) 'Deferred slot carries over to an empty set'
Assert-BrowserCheck (Invoke-SavePlan ReadyDiy @(2,'B3',$false,$true)) 'Deferred slot carries over to a populated set'
Invoke-SavePlan Select @(15,1)
Assert-BrowserCheck (!(Invoke-SavePlan MatchesDiySlot @(1))) 'Changing the shared number clears deferred consent'
$parse=$plugin.GetType('LevelBrowser.Browser').GetMethod('ReadPlan',$flags)
$sceneToken=$plugin.GetType('LevelBrowser.Browser').GetMethod('SceneToken',$flags)
$encoded=$sceneToken.Invoke($null,@('kit:chen|1,2'))
$scoreType=$plugin.GetType('LevelBrowser.LevelScore',$true)
$formatScore=$scoreType.GetMethod('Create',$flags)
Assert-BrowserCheck ($null -eq $formatScore.Invoke($null,@([int]::MinValue,0))) 'Missing DIY record is not a zero score'
Assert-BrowserCheck ($null -eq $formatScore.Invoke($null,@(500,5))) 'Reject invalid DIY star count'
$encodeScore=$scoreType.GetMethod('Encode',$flags)
$decodeScore=$scoreType.GetMethod('Decode',$flags)
$cacheType=$plugin.GetType('LevelBrowser.ScoreCache',$true)
$cache=[Activator]::CreateInstance($cacheType,$true)
$assign=$cacheType.GetMethod('Assign',$flags)
$storeScore=$cacheType.GetMethod('Store',$flags)
$getScores=$cacheType.GetMethod('Get',$flags)
$assign.Invoke($cache,@([uint64]1))
Assert-BrowserCheck ($storeScore.Invoke($cache,@('Sdiy:a','Sdiy:a|100,1|-|400,4',$true))) 'Remember three DIY slots'
Assert-BrowserCheck ($storeScore.Invoke($cache,@('S1:2','1:2|200,2|-|-',$false))) 'Shared cursor supplies official scores'
Assert-BrowserCheck (!$storeScore.Invoke($cache,@('S1:2','Sdiy:a|100,1|-|-',$true))) 'Late reply cannot overwrite a different kitchen'
$scoresA=$getScores.Invoke($cache,@([uint64]1,'Sdiy:a'))
Assert-BrowserCheck ($scoresA.Length -eq 3 -and $null -eq $scoresA[1] -and $encodeScore.Invoke($scoresA[2],@()) -eq '400,4') 'Return to a kitchen with cached scores immediately'
Assert-BrowserCheck ($null -eq $getScores.Invoke($cache,@([uint64]1,'Tdiy:a')) -and
    !$storeScore.Invoke($cache,@('Tdiy:a','diy:a|100,1|-|-',$false))) 'Survival never reuses normal scores'
Assert-BrowserCheck ($storeScore.Invoke($cache,@('Tdiy:a','Tdiy:a|t:125|-|-',$true)) -and
    $storeScore.Invoke($cache,@('Sdiy:a','Sdiy:a|300,3|-|-',$true))) 'Time and score updates are independent'
$scoresA=$getScores.Invoke($cache,@([uint64]1,'Sdiy:a'))
Assert-BrowserCheck ($encodeScore.Invoke($scoresA[0],@()) -eq '300,3' -and $null -eq $scoresA[2]) 'New reply replaces all three slots'
Assert-BrowserCheck ($null -eq $getScores.Invoke($cache,@([uint64]2,'Sdiy:a'))) 'A replacement player cannot see the old seat scores'
$assign.Invoke($cache,@([uint64]0))
$assign.Invoke($cache,@([uint64]1))
Assert-BrowserCheck ($null -eq $getScores.Invoke($cache,@([uint64]1,'Sdiy:a'))) 'Clearing the session discards previous scores'
foreach ($example in @(@('t:1','00:01'),@('t:125','02:05'),@('t:5999','99:59'))) {
    $record=$decodeScore.Invoke($null,@($example[0]))
    Assert-BrowserCheck ($scoreType.GetField('Points',$flags).GetValue($record) -eq $example[1] -and
        $scoreType.GetField('Medals',$flags).GetValue($record) -eq '' -and
        $encodeScore.Invoke($record,@()) -eq $example[0]) "Survival time $($example[1]) has no campaign stars"
}
foreach ($invalid in 't:0','t:-1','t:6000','t:123,4') {
    Assert-BrowserCheck ($null -eq $decodeScore.Invoke($null,@($invalid))) "Ignore invalid time $invalid"
}
$timeStore=$plugin.GetType('LevelBrowser.DiyLibrary',$true)
$writeTime=$timeStore.GetMethod('SaveTime',$flags)
$readTimes=$timeStore.GetMethod('ReadTimes',$flags)
$sampleDir=[IO.Directory]::CreateDirectory((Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N'))))
$sampleSlot=[IO.Path]::Combine($sampleDir.FullName,'DIYLevel_SaveFile_0.save')
$timeFile=[IO.Path]::Combine($sampleDir.FullName,'DIYLevel_SaveFile_Survival_0.save')
$directoryField=$timeStore.GetField('saveDirectory',$flags)
$previousDirectory=$directoryField.GetValue($null)
$directoryField.SetValue($null,$sampleDir.FullName)
try {
    foreach ($slot in 0..2) {
        $expected=[IO.Path]::Combine($sampleDir.FullName,"DIYLevel_SaveFile_Survival_$slot.save")
        Assert-BrowserCheck ($timeStore.GetMethod('SurvivalPath',$flags).Invoke($null,@($slot)) -eq $expected) "Survival file for DIY slot $slot"
    }
    [IO.File]::WriteAllText($sampleSlot,'unchanged')
    $writeTime.Invoke($null,@(0,'other','set/other',$decodeScore.Invoke($null,@('t:90')),'0.11.1'))
    foreach ($seconds in 61,125,30) {
        $writeTime.Invoke($null,@(0,'test|scene','set/"quoted"',$decodeScore.Invoke($null,@("t:$seconds")),'0.11.1'))
    }
    $json=[IO.File]::ReadAllText($timeFile) | ConvertFrom-Json
    Assert-BrowserCheck ($json.version -eq '0.11.1' -and $json.lastLevelEntered -eq 'test|scene') 'Store DIY version and last survival scene'
    Assert-BrowserCheck ($json.levelDataJson.Count -eq 2 -and $json.levelDataJson[1] -is [string]) 'DIY uses a JSON string per scene'
    $item=$json.levelDataJson[1] | ConvertFrom-Json
    Assert-BrowserCheck ($item.sceneName -eq 'test|scene' -and $item.levelName -eq 'set/"quoted"' -and
        $item.survivalModeTime -eq 125) 'Preserve scene, escaped level name and best seconds'
    [IO.File]::SetCreationTimeUtc($sampleSlot,[DateTime]::UtcNow.AddDays(-3))
    $savedTimes=$readTimes.Invoke($null,@($timeFile))
    Assert-BrowserCheck ($savedTimes['test|scene'].survivalModeTime -eq 125 -and
        $savedTimes['other'].survivalModeTime -eq 90) 'Survival progress follows slot and scene regardless of creation time'
    Assert-BrowserCheck ([IO.File]::ReadAllText($sampleSlot) -eq 'unchanged') 'DIY survival does not modify the original slot'
    # Reproduce the effective slot selected by DIYLevel after a set gets its own save.
    function Get-ScopedTime([int]$index,[string]$scene) {
        $library=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($timeStore)
        $field=$timeStore.GetField('timeFiles',$flags)
        $field.SetValue($library,[Activator]::CreateInstance($field.FieldType))
        $kitchenType=$timeStore.GetNestedType('Kitchen',$flags)
        $kitchen=[Activator]::CreateInstance($kitchenType,$true)
        $kitchenType.GetField('Scene',$flags).SetValue($kitchen,$scene)
        $result=$timeStore.GetMethod('BestTime',$flags).Invoke($library,@($kitchen,$index))
        if ($result) { return $scoreType.GetField('Seconds',$flags).GetValue($result) }
    }
    [string]$packSlot=Join-Path $sampleDir.FullName 'DIYLevel_Test_uid_SaveFile_0.save'
    $packTimes=$packSlot.Replace('File_0','File_Survival_0')
    [IO.File]::WriteAllText($packSlot,'unchanged')
    Assert-BrowserCheck ((Get-ScopedTime 0 'test|scene') -eq 125) 'A new set save still shows shared survival times'
    $writeTime.Invoke($null,@(0,'test|scene','set/test',$decodeScore.Invoke($null,@('t:12')),'0.12.0'))
    Assert-BrowserCheck ((Get-ScopedTime 0 'test|scene') -eq 125 -and
        (Get-ScopedTime 0 'other') -eq 90) 'Keep better shared times and other scenes'
    [IO.File]::Delete($sampleSlot)
    $writeTime.Invoke($null,@(0,'test|scene','set/test',$decodeScore.Invoke($null,@('t:150')),'0.12.0'))
    Assert-BrowserCheck ((Get-ScopedTime 0 'test|scene') -eq 150 -and
        $null -eq (Get-ScopedTime 2 'test|scene') -and
        $readTimes.Invoke($null,@($timeFile))['test|scene'].survivalModeTime -eq 150 -and
        ![IO.File]::Exists($packTimes) -and ![IO.File]::Exists($sampleSlot)) 'Update only the shared survival file even without a shared campaign save'
    [IO.File]::WriteAllText($timeFile,'{}')
    $rejected=$false
    try { $writeTime.Invoke($null,@(0,'other','set/other',$decodeScore.Invoke($null,@('t:99')),'0.11.1')) }
    catch { $rejected=$true }
    Assert-BrowserCheck ($rejected -and [IO.File]::ReadAllText($timeFile) -eq '{}') 'Do not overwrite unreadable survival records'
} finally {
    $directoryField.SetValue($null,$previousDirectory)
    foreach ($file in $sampleSlot,$timeFile,"$timeFile.tmp",$packSlot,$packTimes) { if ($file) { [IO.File]::Delete($file) } }
    # Windows can report a just-deleted file as pending while its last handle closes.
    for ($attempt=0; ; $attempt++) {
        try { $sampleDir.Delete(); break }
        catch [IO.IOException] {
            if ($attempt -ge 5) { throw }
            Start-Sleep -Milliseconds 50
        }
    }
}
foreach ($example in @('0,0','1500,4','65534,3')) {
    $record=$decodeScore.Invoke($null,@($example))
    Assert-BrowserCheck ($encodeScore.Invoke($record,@()) -eq $example) "Shared official and DIY score round trip $example"
    Assert-BrowserCheck ($scoreType.GetField('Medals',$flags).GetValue($record).Length -eq [int]$example.Split(',')[1]) "Star count for $example"
}
foreach ($example in @('-','65535,1','400,-1','400,5','-1,2','1,1,1')) {
    Assert-BrowserCheck ($null -eq $decodeScore.Invoke($null,@($example))) "No fabricated result for $example"
}
Assert-BrowserCheck ($encoded -notmatch '[:,|]' -and [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($encoded)) -eq 'kit:chen|1,2') 'DIY view preserves scene identity across catalog ordering'
$reply=[object[]]@('15|2|1|fresh',15,'fresh',0,$false)
Assert-BrowserCheck ($parse.Invoke($null,$reply) -and $reply[3] -eq 2 -and $reply[4]) 'Request matches and requires reload'
foreach ($invalid in @('15|0|0|stale','-1|2|0|fresh','15|4|1|fresh','15|0|0|+','15|2|1','15|2|0|-')) {
    Assert-BrowserCheck (!$parse.Invoke($null,@($invalid,15,'fresh',0,$false))) "Reject invalid confirmation $invalid"
}
$cards = $decode.Invoke($null,@('-1:5:0:18:20,3:2:2:9:24'))
Assert-BrowserCheck ($cards.Count -eq 2) 'Multiple DLCs in shared favorites'
$card = $cards['-1:5']
Assert-BrowserCheck ($card.GetType().GetField('Stars',$flags).GetValue($card) -eq 4) 'Host four-star card'
$card = $cards['3:2']
Assert-BrowserCheck ($card.GetType().GetField('Locked',$flags).GetValue($card)) 'Host locked card'
Assert-BrowserCheck ($card.GetType().GetField('Slot',$flags).GetValue($card) -eq 2) 'Independent DLC slot'
foreach ($bad in @('1:2:3:4:5','1:2:0:12:7','1:2:0:-1:8','1:2:0:3:16,1:2:0:3:16','bad')) {
    Assert-BrowserCheck ($null -eq $decode.Invoke($null,@($bad))) "Reject invalid shared card $bad"
}

# Build an in-memory graph only. No Unity scene, file-backed save or Steam session.
$directory = [Runtime.Serialization.FormatterServices]::GetUninitializedObject([SceneDirectoryData])
$directory.Scenes = @(1..4 | ForEach-Object { [SceneDirectoryData+SceneDirectoryEntry]::new() })
$directory.Scenes[1].PreviousEntriesToUnlock = @(0)
$directory.Scenes[1].StarCost = 3
$directory.Scenes[2].PreviousEntriesToUnlock = @(1)
$directory.Scenes[2].IsHidden = $true
$directory.Scenes[3].PreviousEntriesToUnlock = @(3)
$data = [GameProgress+GameProgressData]::new()
$data.FillOut($directory)
$pack = [Activator]::CreateInstance($plugin.GetType('LevelBrowser.Pack'),$true)
$pack.GetType().GetField('Directory',$flags).SetValue($pack,$directory)
$level = [Activator]::CreateInstance($plugin.GetType('LevelBrowser.Level'),$true)
$level.GetType().GetField('Pack',$flags).SetValue($level,$pack)
$canPlay = $plugin.GetType('LevelBrowser.Slots').GetMethod('CanPlay',$flags)
function Test-BrowserLevel([int]$Index) {
    $level.GetType().GetField('Index',$flags).SetValue($level,$Index)
    return $canPlay.Invoke($null,@($level,$data))
}
Assert-BrowserCheck (Test-BrowserLevel 0) 'First kitchen'
Assert-BrowserCheck (!(Test-BrowserLevel 1)) 'Incomplete prerequisite'
$data.Levels[0].Completed = $true
$data.Levels[0].ScoreStars = 2
Assert-BrowserCheck (!(Test-BrowserLevel 1)) 'Below star threshold'
$data.Levels[0].ScoreStars = 3
Assert-BrowserCheck (Test-BrowserLevel 1) 'Exact star threshold without map visit'
Assert-BrowserCheck (!$data.Levels[1].Purchased -and $data.GetStarTotal() -eq 3) 'Preview does not alter stars or flags'
$data.Levels[0].Completed = $false
Assert-BrowserCheck (!(Test-BrowserLevel 1)) 'Incomplete prerequisite stays locked'
$data.Levels[0].Completed = $true
$data.Levels[0].ScoreStars = 0
$data.Levels[1].Purchased = $true
Assert-BrowserCheck (Test-BrowserLevel 1) 'Purchased and prerequisite complete'
$data.Levels[1].Completed = $true
Assert-BrowserCheck (!(Test-BrowserLevel 2)) 'Hidden objective missing'
$data.Levels[1].ObjectivesCompleted = $true
Assert-BrowserCheck (Test-BrowserLevel 2) 'Hidden objective complete'
Assert-BrowserCheck (!(Test-BrowserLevel 3)) 'Self dependency'
$data.Levels[3].Completed = $true
Assert-BrowserCheck (Test-BrowserLevel 3) 'Replay completed level'

# Kitchen 0 -> story 3 -> kitchen 1 -> kitchen 2 -> ending 4.
$story = [Runtime.Serialization.FormatterServices]::GetUninitializedObject([SceneDirectoryData])
$story.Scenes = @(1..5 | ForEach-Object { [SceneDirectoryData+SceneDirectoryEntry]::new() })
foreach ($i in 3,4) {
    $story.Scenes[$i].Label = "Text.Menu.ThroneRoom0$i"
    $story.Scenes[$i].UseKitchenLoadingScreen = $false
    $story.Scenes[$i].HasScoreBoundaries = $false
}
$story.Scenes[3].PreviousEntriesToUnlock = @(0)
$story.Scenes[1].PreviousEntriesToUnlock = @(3)
$story.Scenes[1].StarCost = 3
$story.Scenes[2].PreviousEntriesToUnlock = @(1)
$story.Scenes[4].PreviousEntriesToUnlock = @(2)
$storyData = [GameProgress+GameProgressData]::new()
$storyData.FillOut($story)
$storyPack = [Activator]::CreateInstance($pack.GetType(),$true)
$pack.GetType().GetField('Directory',$flags).SetValue($storyPack,$story)
$gateCheck = $plugin.GetType('LevelBrowser.Slots').GetMethod('CanPlayIndex',$flags)
$pendingRoom = $plugin.GetType('LevelBrowser.Slots').GetMethod('PendingRoom',$flags)
function Test-StoryKitchen { $gateCheck.Invoke($null,@($storyPack,1,$storyData)) }
function Get-PendingStoryRoom([int]$Index) { $pendingRoom.Invoke($null,@($story,$storyData,$Index)) }
Assert-BrowserCheck ((Get-PendingStoryRoom 0) -eq -1) 'No room after an incomplete kitchen'
$storyData.Levels[0].Completed = $true
Assert-BrowserCheck ((Get-PendingStoryRoom 0) -eq 3) 'Kitchen clear advances its connecting room'
Assert-BrowserCheck (!(Test-StoryKitchen)) 'Story shortcut still requires stars'
$storyData.Levels[0].ScoreStars = 3
Assert-BrowserCheck ((Test-StoryKitchen) -and !$storyData.Levels[3].Completed) 'Pending room permits preview without save mutation'
$story.Scenes[1].IsHidden = $true
Assert-BrowserCheck (!(Test-StoryKitchen)) 'Hidden objectives cannot use story shortcut'
$story.Scenes[1].IsHidden = $false
$story.Scenes[1].StarCost = 0
$storyData.Levels[0].Completed = $false
Assert-BrowserCheck (!(Test-StoryKitchen)) 'Missing previous kitchen blocks the shortcut'
$storyData.Levels[1].Completed = $true
Assert-BrowserCheck ((Get-PendingStoryRoom 1) -eq -1) 'Guest missing a prerequisite does not gain the host room'
$story.Scenes[3].PreviousEntriesToUnlock = @()
$storyData.Levels[1].Completed = $false
Assert-BrowserCheck (Test-StoryKitchen) 'DLC opening permits first kitchen on a new slot'
$storyData.Levels[1].Completed = $true
Assert-BrowserCheck ((Get-PendingStoryRoom 1) -eq 3) 'First clear records DLC opening'
$storyData.Levels[3].Completed = $true
Assert-BrowserCheck ((Get-PendingStoryRoom 1) -eq -1) 'Completed room is not recorded twice'
$storyData.Levels[2].Completed = $true
Assert-BrowserCheck ((Get-PendingStoryRoom 2) -eq -1) 'Optional story ending remains manual'
$story.Scenes[4].LevelChainEnd = $true
Assert-BrowserCheck ((Get-PendingStoryRoom 2) -eq 4) 'DLC finale completes the New Game Plus chain'

$four = $plugin.GetType('LevelBrowser.EarlyFourStars',$true)
$eligible = $four.GetMethod('Eligible',$flags)
$normal = [GameModes.Kind]::Campaign
Assert-BrowserCheck (!$eligible.Invoke($null,@($false,-1,0,$normal,$true))) 'Four-star opt-in required'
Assert-BrowserCheck ($eligible.Invoke($null,@($true,-1,0,$normal,$true))) 'Story supports early four stars'
Assert-BrowserCheck ($eligible.Invoke($null,@($true,7,2,$normal,$true))) 'DLC supports early four stars'
Assert-BrowserCheck (!$eligible.Invoke($null,@($true,15,0,$normal,$true))) 'DIY excluded from early four stars'
Assert-BrowserCheck (!$eligible.Invoke($null,@($true,-1,-1,$normal,$true))) 'No-save sessions excluded'
Assert-BrowserCheck (!$eligible.Invoke($null,@($true,-1,0,$normal,$false))) 'Throne Room does not activate four stars'
foreach ($mode in @([GameModes.Kind]::Practice,[GameModes.Kind]::Survival)) {
    Assert-BrowserCheck (!$eligible.Invoke($null,@($true,-1,0,$mode,$true))) "$mode does not activate four stars"
}
$nativeChain = $four.GetField('UnlockChain',$flags).GetValue($null)
Assert-BrowserCheck ($nativeChain.DeclaringType -eq [GameProgress] -and $nativeChain.Name -eq 'UnlockNewGamePlusChain') 'Native New Game Plus traversal resolves'
$applyStars = $four.GetMethod('Apply',$flags)
$starSave = [GameProgress+GameProgressData]::new()
$starSave.FillOut($directory)
$starSave.Levels[0].Completed = $true
$starSave.Levels[0].ScoreStars = 3
$starSave.Levels[0].HighScore = 1100
$starSave.Levels[2].NGPEnabled = $true
$unlockedEnds = [Collections.Generic.List[int]]::new()
# Substitute only the Unity component's traversal. Use native progress records and totals.
$unlock = [Action[int]]{param($end) $unlockedEnds.Add($end); $starSave.GetLevelProgress($end).NGPEnabled = $true}
Assert-BrowserCheck (!$applyStars.Invoke($null,@($starSave,[int[]]@(),$unlock)) -and !$starSave.NewGamePlusDialogShown) 'No chain ends leaves the save untouched'
$starArgs = @($starSave,[int[]]@(0,2),$unlock)
Assert-BrowserCheck ($applyStars.Invoke($null,$starArgs) -and $starSave.NewGamePlusEnabled -and $starSave.NewGamePlusDialogShown) 'Four-star eligibility and dialog state saved together'
Assert-BrowserCheck ($unlockedEnds.Count -eq 1 -and $unlockedEnds[0] -eq 0) 'Only missing chains are enabled'
Assert-BrowserCheck ($starSave.GetStarTotal() -eq 3 -and $starSave.Levels[0].HighScore -eq 1100 -and !$starSave.Levels[2].Completed) 'No retroactive ratings or cleared prerequisites'
Assert-BrowserCheck (!$applyStars.Invoke($null,$starArgs) -and $unlockedEnds.Count -eq 1) 'Repeated launch is idempotent'
$starSave.Levels[0].ScoreStars = 4
Assert-BrowserCheck ($starSave.GetStarTotal() -eq 4) 'Native total includes earned fourth star'
$restoredStar = [GameProgress+GameProgressData+LevelProgress]::new()
Assert-BrowserCheck ($restoredStar.SetData($starSave.Levels[0].GetSaveableData()) -and $restoredStar.NGPEnabled -and $restoredStar.ScoreStars -eq 4) 'Native level record retains four-star eligibility and rating'
$wordType = $plugin.GetType('Word',$true)
$wordsType = $plugin.GetType('Words',$true)
$translations = $wordsType.GetField('Rows',$flags).GetValue($null)
$wordCount = [int][Enum]::Parse($wordType,'Count')
Assert-BrowserCheck ($translations.Count -eq $wordCount) "Language table matches Word enum ($wordCount entries)"
$getWord = $wordsType.GetMethod('Get',$flags,$null,[Type[]]@([int],$wordType),$null)
$formatWord = $wordsType.GetMethod('Format',$flags,$null,[Type[]]@([int],$wordType,[object[]]),$null)
$placeholderPattern = [regex]'\{(\d+)\}'
$distinctChinese = 0
for ($rowIndex = 0; $rowIndex -lt $translations.Count; $rowIndex++) {
    $row = $translations[$rowIndex]
    $key = [Enum]::ToObject($wordType,$rowIndex)
    if ($row.Count -ne 12) { throw "Incomplete language row for $key ($($row.Count))" }
    $expectedTokens = ($placeholderPattern.Matches($row[0]) | ForEach-Object { [int]$_.Groups[1].Value } | Sort-Object -Unique) -join ','
    for ($lang = 0; $lang -lt 12; $lang++) {
        $text = $row[$lang]
        if ([string]::IsNullOrWhiteSpace($text)) { throw "Empty translation for $key at language $lang" }
        $tokens = ($placeholderPattern.Matches($text) | ForEach-Object { [int]$_.Groups[1].Value } | Sort-Object -Unique) -join ','
        if ($tokens -ne $expectedTokens) { throw "Placeholder mismatch for $key at language $lang ('$text' vs '$($row[0])')" }
        if ($expectedTokens) {
            $sampleArgs = [object[]]@('A','B')
            $formatted = $formatWord.Invoke($null,@($lang,$key,$sampleArgs))
            if ([string]::IsNullOrWhiteSpace($formatted)) { throw "Format returned empty for $key at language $lang" }
        }
    }
    if ($row[8] -ne $row[11]) { $distinctChinese++ }
}
Assert-BrowserCheck ($distinctChinese -ge 40) "Simplified and Traditional Chinese are maintained separately ($distinctChinese distinct entries)"
Assert-BrowserCheck ($getWord.Invoke($null,@(-1,[Enum]::Parse($wordType,'Kitchens'))) -eq 'Kitchens' -and
    $getWord.Invoke($null,@(99,[Enum]::Parse($wordType,'Kitchens'))) -eq 'Kitchens') 'Out-of-range language falls back to English'
$levels = $wordsType.GetMethod('Levels',$flags)
Assert-BrowserCheck ($levels.Invoke($null,@(1,$true)) -eq '1 level' -and $levels.Invoke($null,@(2,$false)) -eq '2 levels') 'English level counts use singular and plural'
Assert-BrowserCheck (!($translations[[int][Enum]::Parse($wordType,'WaitingForPlayer')] -match ' · B ')) 'Waiting label leaves device prompts to the legend'
$replaceCancel = $wall.GetMethod('ReplaceCancelLabel',$flags)
foreach ($sample in @(
    @('<quad material=0 size=35 /> Select  <quad material=1 size=35 /> Cancel', 0),
    @('<quad material=0 size=35 /> Sélectionner  <quad material=1 size=35 /> Annuler', 1),
    @('<quad material=0 size=35 /> 确认  <quad material=1 size=35 /> 取消', 8),
    @('<quad material=0 size=35 /> 決定  <quad material=1 size=35 /> キャンセル', 9),
    @('<quad material=0 size=35 /> 선택  <quad material=1 size=35 /> 취소', 10),
    @('<quad material=0 size=35 /> 確認  <quad material=1 size=35 /> 取消', 11)
)) {
    $replacement = $getWord.Invoke($null,@($sample[1],[Enum]::Parse($wordType,'BackToCollections')))
    $replaced = $replaceCancel.Invoke($null,@($sample[0],$replacement))
    Assert-BrowserCheck ($replaced.EndsWith("/> $replacement") -and $replaced.Contains('<quad material=0 size=35 />') -and
        $replaced.Contains('<quad material=1 size=35 />')) "Collection back label replaces localized Cancel for language $($sample[1])"
}
Assert-BrowserCheck ($replaceCancel.Invoke($null,@('<quad material=0 size=35 /> Select','Back')) -eq '<quad material=0 size=35 /> Select') 'Single-action legend stays unchanged'
Assert-BrowserCheck ($null -eq $plugin.GetType('LevelBrowser.DiyLibrary',$true).GetMethod('Local',$flags)) 'Legacy bilingual DiyLibrary.Local helper removed'

$diy = $plugin.GetType('LevelBrowser.DiyLibrary',$true)
$browserRow = $diy.GetField('BrowserRow',$flags).GetValue($null)
$widthMethod=$wall.GetMethod('PlayerWidth',$flags)
$cellVisible=$wall.GetMethod('ScoreCellVisible',$flags)
foreach ($count in 1..4) {
    $width=$widthMethod.Invoke($null,@($count))
    Assert-BrowserCheck ($width*$count -eq 300) "Score and time columns fill the table for $count players"
    foreach ($custom in @($false,$true)) {
        foreach ($row in 0..4) {
            $visibleCols=@(foreach ($column in 1..4) {
                if ($cellVisible.Invoke($null,@($column,$row,$count,$custom))) { $column }
            })
            $expected=if ($custom -and $row -eq 4) { '' } else { (1..$count) -join ',' }
            Assert-BrowserCheck (($visibleCols -join ',') -eq $expected) "Visible score columns follow $count players for DIY=$custom row=$row"
        }
    }
}
$testLibrary=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($diy)
foreach ($fieldName in @('slots','Sets')) {
    $field=$diy.GetField($fieldName,$flags)
    $field.SetValue($testLibrary,[Activator]::CreateInstance($field.FieldType))
}
$sets=$diy.GetField('Sets',$flags).GetValue($testLibrary)
$slots=$diy.GetField('slots',$flags).GetValue($testLibrary)
$slotType=$plugin.GetType('LevelBrowser.DiyLibrary+Slot',$true)
$group=[Array]::CreateInstance($slotType,3)
foreach ($i in 0..2) { $group[$i]=[Activator]::CreateInstance($slotType,$true) }
$slots.Add($testLibrary,$group)
foreach ($groupScenes in @('A,B','B,C')) {
    $testSet=[Activator]::CreateInstance($plugin.GetType('LevelBrowser.DiyLibrary+Collection'),$true)
    $sets.Add($testSet)
    foreach ($scene in $groupScenes.Split(',')) {
        $testItem=[Activator]::CreateInstance($plugin.GetType('LevelBrowser.DiyLibrary+Kitchen'),$true)
        $testItem.GetType().GetField('Scene',$flags).SetValue($testItem,$scene)
        $testSet.GetType().GetField('Items',$flags).GetValue($testSet).Add($testItem)
        $results=[Array]::CreateInstance($scoreType,3)
        $results[0]=$formatScore.Invoke($null,@(500,4))
        $results[1]=$formatScore.Invoke($null,@(100,1))
        foreach ($i in 0..1) { $slotType.GetField('Scores',$flags).GetValue($group[$i])[$scene]=$results[$i] }
    }
}
$total=$diy.GetMethod('StarTotal',$flags)
Assert-BrowserCheck ($total.Invoke($testLibrary,@($null,0)) -eq 12 -and
    $total.Invoke($testLibrary,@($sets[0],0)) -eq 8) 'Library and collection totals count each installed scene once'
Assert-BrowserCheck ($total.Invoke($testLibrary,@($null,1)) -eq 3 -and
    $total.Invoke($testLibrary,@($sets[1],2)) -eq 0) 'DIY star totals follow the active slot including empty saves'
# Different logical keys can resolve to the very same file for one slot only.
$second=[Array]::CreateInstance($slotType,3)
$second[0]=$group[0]
$second[1]=[Activator]::CreateInstance($slotType,$true)
$second[2]=$group[2]
$slotType.GetField('Scores',$flags).GetValue($second[1])['B']=$formatScore.Invoke($null,@(500,4))
$slotType.GetField('Scores',$flags).GetValue($second[1])['C']=$formatScore.Invoke($null,@(100,1))
$seenType=$diy.GetMethod('AddStars',$flags).GetParameters()[1].ParameterType
$seenFiles=[Activator]::CreateInstance($seenType)
$combined=[int[]]@(0,0,0)
$diy.GetMethod('AddStars',$flags).Invoke($testLibrary,@($sets[0],$seenFiles,$combined))
$slots[$testLibrary]=$second
$diy.GetMethod('AddStars',$flags).Invoke($testLibrary,@($sets[1],$seenFiles,$combined))
Assert-BrowserCheck ($combined[0] -eq 12 -and $combined[1] -eq 7) 'Deduplicate a shared fallback per scene but count distinct set saves separately'
Assert-BrowserCheck ($getWord.Invoke($null,@(8,[Enum]::Parse($wordType,'ModFastInit'))) -eq '快速载入') 'Chinese version table uses a localized FastInit label'
Assert-BrowserCheck (($view.Operand.Name -contains 'StarTotal') -and ($header -contains 'hostDiyStars')) 'Share the host star total even when guest catalogs differ'
Assert-BrowserCheck ($browserRow -eq 5) 'Keep six wire fields for older browsers'
Assert-BrowserCheck (!([Enum]::GetNames($wordType) -contains 'ModExperience') -and
    !([Enum]::GetNames($wordType) -contains 'ModesRequireExperience')) 'Experience Optimization labels removed from language enum'
$encVer = $diy.GetMethod('EncodeLocalVersions',$flags)
$decVer = $diy.GetMethod('DecodeRemoteVersions',$flags)
$modern = $decVer.Invoke($null,@('5.4.23.2|0.12.0|4.2.0|1.11.1|0.2.3|1.1.4'))
$legacy = $decVer.Invoke($null,@('5.4.23.2|0.12.0|4.2.0|?|0.2.3|1.1.3'))
$absent = $decVer.Invoke($null,@('5.4.23.2|0.12.0|4.2.0|-|0.2.3|1.1.4'))
Assert-BrowserCheck ($modern[3] -eq '1.11.1' -and $null -eq $legacy[3] -and $absent[3] -ceq '' -and
    $legacy[4] -eq '0.2.3' -and $legacy[5] -eq '1.1.3') 'FastInit reports distinguish installed, unreported and missing without shifting later columns'
$sampleVers = [Array]::CreateInstance([string],6)
$sampleVers.SetValue('5.4.23.2',0); $sampleVers.SetValue('0.11.1',1); $sampleVers.SetValue('',2)
$sampleVers.SetValue('1.10.1',3); $sampleVers.SetValue($null,4); $sampleVers.SetValue('0.1.0.48',5)
$encoded = $encVer.Invoke($null,[object[]]@(,$sampleVers))
Assert-BrowserCheck ($encoded -eq '5.4.23.2|0.11.1|-|1.10.1|?|0.1.0.48') 'Encode local prerequisite versions for Steam Lobby'
$decoded = $decVer.Invoke($null,@($encoded))
Assert-BrowserCheck ($decoded.Count -eq 6 -and $decoded[0] -eq '5.4.23.2' -and $decoded[2] -eq '' -and $null -eq $decoded[4] -and $decoded[5] -eq '0.1.0.48') 'Decode remote prerequisite versions preserving missing and unknown states'
Assert-BrowserCheck ($null -eq $decVer.Invoke($null,@('bad'))) 'Reject malformed prerequisite version payload'
$displayVersion = $plugin.GetType('LevelBrowser.Browser').GetField('DisplayVersion',$flags).GetRawConstantValue()
$product = $plugin.GetCustomAttributes([Reflection.AssemblyInformationalVersionAttribute],$false)[0].InformationalVersion
Assert-BrowserCheck ($displayVersion -ceq $product) 'Browser display version matches DLL product version'
$displayVersion=$plugin.GetType('LevelBrowser.Browser').GetField('DisplayVersion',$flags).GetRawConstantValue()
Assert-BrowserCheck ($displayVersion -ceq [Diagnostics.FileVersionInfo]::GetVersionInfo($plugin.Location).ProductVersion) 'Display version matches the DLL product version'
$decoded = $decVer.Invoke($null,@("5.4.23.2|0.11.1|-|1.10.1|?|$displayVersion"))
Assert-BrowserCheck ($decoded[5] -ceq $displayVersion) 'Preserve the LevelBrowser display version on remote clients'

$idType = $plugin.GetType('LevelBrowser.DiyMapIdentity',$true)
$entryType = $plugin.GetType('LevelBrowser.DiyCatalogEntry',$true)
$snapType = $plugin.GetType('LevelBrowser.DiyCatalogSnapshot',$true)
$presType = $plugin.GetType('LevelBrowser.DiyMapPresence',$true)
$id1 = [Activator]::CreateInstance($idType,$flags,$null,@('测试合集','Test Pack','Chef','pack','v1'),$null)
$id2 = [Activator]::CreateInstance($idType,$flags,$null,@('改名','Renamed','Another','pack','v2'),$null)
Assert-BrowserCheck ($id1.Equals($id2)) 'Base UID survives metadata and version changes'
$fallback = [Activator]::CreateInstance($idType,$flags,$null,@('中文','English','Chef','',''),$null)
Assert-BrowserCheck ($idType.GetField('Key',$flags).GetValue($fallback) -ceq "English`n中文`nChef") 'Metadata fallback preserves existing favorite and pin keys'
$e1 = [Activator]::CreateInstance($entryType,$flags,$null,@($id1),$null)
[void]$entryType.GetMethod('AddVersion',$flags).Invoke($e1,@('1.2'))
$eMulti = [Activator]::CreateInstance($entryType,$flags,$null,@([Activator]::CreateInstance($idType,$flags,$null,@('多版本','Multi','Chef','','multi'),$null)),$null)
[void]$entryType.GetMethod('AddVersion',$flags).Invoke($eMulti,@('1.0'))
[void]$entryType.GetMethod('AddVersion',$flags).Invoke($eMulti,@('2.0'))
$eEmpty = [Activator]::CreateInstance($entryType,$flags,$null,@([Activator]::CreateInstance($idType,$flags,$null,@('无版本','NoVer','Chef','','empty'),$null)),$null)
[void]$entryType.GetMethod('AddVersion',$flags).Invoke($eEmpty,@(''))
$entryList = [Activator]::CreateInstance([System.Collections.Generic.List`1].MakeGenericType($entryType))
foreach ($entry in @($e1,$eMulti,$eEmpty)) {
    [void]$entryType.GetField('Scenes',$flags).GetValue($entry).Add("scene`t1,`n")
}
$entryList.Add($e1); $entryList.Add($eMulti); $entryList.Add($eEmpty)
$snap = [Activator]::CreateInstance($snapType,$flags,$null,@($false,$entryList),$null)
$payload = $snapType.GetField('Payload',$flags).GetValue($snap)
$roundTrip = $snapType.GetMethod('Decode',$flags).Invoke($null,@($false,$payload))
$resolve = $presType.GetMethod('Resolve',$flags)
$pLoaded = $resolve.Invoke($null,@($roundTrip,$id2,"scene`t1,`n"))
$pMissingKitchen = $resolve.Invoke($null,@($roundTrip,$id2,'other'))
$pMulti = $resolve.Invoke($null,@($roundTrip,$eMulti.GetType().GetField('Identity',$flags).GetValue($eMulti),$null))
$pNoVer = $resolve.Invoke($null,@($roundTrip,$eEmpty.GetType().GetField('Identity',$flags).GetValue($eEmpty),$null))
$pMissing = $resolve.Invoke($null,@($roundTrip,[Activator]::CreateInstance($idType,$flags,$null,@('测试合集','Test Pack','Chef','other','v1'),$null),$null))
$pLoading = $resolve.Invoke($null,@([Activator]::CreateInstance($snapType,$flags,$null,@($true,$null),$null),$id1,$null))
$pUnrep = $resolve.Invoke($null,@($null,$id1,$null))

# Unrelated collections can share the editor template's baseUID. Exercise the actual wire round trip.
function Test-CatalogMatching {
    $browserType=$plugin.GetType('LevelBrowser.Browser',$true)
    $room=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($browserType)
    function New-MapEntry([string]$name,[string]$baseId,[string]$versionId,[string]$version,[string[]]$scenes) {
        $identity=[Activator]::CreateInstance($idType,$flags,$null,@($name,$name,'Chef',$baseId,$versionId),$null)
        $entry=[Activator]::CreateInstance($entryType,$flags,$null,@($identity),$null)
        [void]$entryType.GetMethod('AddVersion',$flags).Invoke($entry,@($version))
        $entryType.GetField('Scenes',$flags).GetValue($entry).UnionWith($scenes)
        return $entry
    }
    function Send-Catalog($records) {
        $list=[Activator]::CreateInstance($entryList.GetType())
        foreach($record in $records) { $list.Add($record) }
        $local=[Activator]::CreateInstance($snapType,$flags,$null,@($false,$list),$null)
        $data=$snapType.GetField('Payload',$flags).GetValue($local)
        $doc=$plugin.GetType('LevelBrowser.RoomDocument',$true)
        $tx=[Activator]::CreateInstance($doc,$true)
        $rx=[Activator]::CreateInstance($doc,$true)
        [void]$doc.GetMethod('Set',$flags).Invoke($tx,@([char]'C',$data))
        [void]$doc.GetMethod('Observe',$flags).Invoke($rx,@($doc.GetField('Token',$flags).GetValue($tx),[single]0))
        $browserType.GetField('localCatalog',$flags).SetValue($room,$tx)
        $bytes=$doc.GetField('Packet',$flags).GetValue($tx)
        $wire=$doc.GetMethod('Read',$flags).Invoke($rx,@($bytes,$bytes.Length))
        if(!$wire){throw 'Catalog did not survive the room document round trip'}
        return $snapType.GetMethod('Decode',$flags).Invoke($null,@($false,$wire))
    }
    function New-MapSet($map) {
        $set=[Activator]::CreateInstance($plugin.GetType('LevelBrowser.DiyLibrary+Collection'),$true)
        $id=$entryType.GetField('Identity',$flags).GetValue($map)
        $set.GetType().GetField('Identity',$flags).SetValue($set,$id)
        $set.GetType().GetField('Name',$flags).SetValue($set,$idType.GetField('EnglishName',$flags).GetValue($id))
        $set.GetType().GetField('Author',$flags).SetValue($set,'Chef')
        $set.GetType().GetField('Version',$flags).SetValue($set,$entryType.GetField('Versions',$flags).GetValue($map)[0])
        $items=$set.GetType().GetField('Items',$flags).GetValue($set)
        foreach($scene in $entryType.GetField('Scenes',$flags).GetValue($map)) {
            $item=[Activator]::CreateInstance($plugin.GetType('LevelBrowser.DiyLibrary+Kitchen'),$true)
            $item.GetType().GetField('Scene',$flags).SetValue($item,$scene)
            [void]$item.GetType().GetMethod('SetKeys',$flags).Invoke($item,@($id))
            $items.Add($item)
        }
        return $set
    }
    function Get-MapStatus($received,$map,$scene) {
        $set=New-MapSet $map
        $presence=$presType.GetMethod('ForCollection',$flags).Invoke($null,@($received,$set,$scene))
        $status=$presType.GetField('State',$flags).GetValue($presence)
        $version=$presType.GetField('Version',$flags).GetValue($presence)
        return "$status $version".Trim()
    }
    $kx=New-MapEntry 'kx' 'shared' 'kx-v1' '1.15.0' @('s_kx1','s_kx2')
    $grand=New-MapEntry 'grand' 'shared' 'grand-v1' '0.5' @('s_grand_chefs')
    $oldKx=New-MapEntry 'kx' '' 'kx-v1' '1.15.0' @('s_kx1','s_kx2')
    $together=Send-Catalog @($grand,$kx)
    $legacy=Send-Catalog @($oldKx)
    $summary=Get-MapStatus $together $kx $null
    $single=Get-MapStatus $together $kx 's_kx1'
    $older=Get-MapStatus $legacy $kx 's_kx1'
    Assert-BrowserCheck ($summary -eq 'Loaded 1.15.0' -and $single -eq 'Loaded 1.15.0' -and
        $older -eq 'Loaded 1.15.0') "kx 1.15.0 template and legacy UID match (collection=$summary, kitchen=$single, legacy=$older)"
    Assert-BrowserCheck ((Get-MapStatus $together $grand $null) -eq 'Loaded 0.5' -and
        (Get-MapStatus (Send-Catalog @($kx,$grand)) $grand 's_grand_chefs') -eq 'Loaded 0.5') 'Shared base IDs keep separate versions in either catalog order'
    Assert-BrowserCheck ((Get-MapStatus $together $kx 's_grand_chefs') -ne 'Loaded 0.5' -and
        (Get-MapStatus $legacy $kx 's_absent') -eq 'MissingKitchen') 'A sibling or missing scene must not inherit another kitchen'
    $kxOnly=Send-Catalog @($kx)
    Assert-BrowserCheck ((Get-MapStatus $kxOnly $grand $null) -eq 'Missing' -and
        (Get-MapStatus $kxOnly $grand 's_grand_chefs') -eq 'Missing') 'An absent sibling stays missing despite a shared base UID'
    $partial=New-MapEntry 'kx' 'shared' 'kx-v1' '1.15.0' @('s_kx1')
    $incomplete=Send-Catalog @($grand,$partial)
    Assert-BrowserCheck ((Get-MapStatus $incomplete $kx $null) -eq 'MissingKitchen 1.15.0' -and
        (Get-MapStatus $incomplete $kx 's_kx1') -eq 'Loaded 1.15.0' -and
        (Get-MapStatus $incomplete $kx 's_kx2') -eq 'MissingKitchen') 'Shared base IDs preserve full-set checks and allow only installed scenes'
    Assert-BrowserCheck ((Get-MapStatus (Send-Catalog @($grand,$oldKx)) $kx 's_kx1') -eq 'Loaded 1.15.0') 'A template sibling cannot mask an exact legacy UID in a partially cached catalog'

    $set=New-MapSet $kx
    $items=$set.GetType().GetField('Items',$flags).GetValue($set)
    $item=$items[0]
    $stableKey=$item.GetType().GetField('Key',$flags).GetValue($item)
    $versionKey=$item.GetType().GetField('VersionKey',$flags).GetValue($item)
    $peers=$browserType.GetField('transferPeers',$flags)
    $members=[Activator]::CreateInstance($peers.FieldType)
    $peers.SetValue($room,$members)
    $wireKey=$browserType.GetMethod('RoomKitchenKey',$flags)
    foreach($snapshot in $together,$legacy){
        $peer=[Activator]::CreateInstance($peers.FieldType.GetGenericArguments()[1],$true)
        $peer.GetType().GetField('Snapshot',$flags).SetValue($peer,$snapshot)
        $members.Add([uint64]$members.Count,$peer)
        $expected=if($members.Count -eq 1){$stableKey}else{$versionKey}
        Assert-BrowserCheck ($wireKey.Invoke($room,@($set,$item)) -ceq $expected) "Follow a kitchen with $($members.Count) catalog peers using its reported ID"
    }
    $makeLevel=$plugin.GetType('LevelBrowser.Level').GetMethod('FromKitchen',$flags)
    $target=$makeLevel.Invoke($null,@($set,$item))
    $other=$makeLevel.Invoke($null,@($set,$items[1]))
    $matchesLevel=$launchType.GetMethod('MatchesLevel',$flags)
    $req=[Activator]::CreateInstance($launchType,$flags,$null,@($stableKey,'s_kx1',[GameModes.Kind]::Campaign,$versionKey),$null)
    $msg=$message.GetValue($req,$null)
    $browserType.GetField('request',$flags).SetValue($room,$req)
    $members.Clear()
    Assert-BrowserCheck ($wireKey.Invoke($room,@($set,$item)) -ceq $versionKey -and
        $launchType.GetField('Key',$flags).GetValue($req) -ceq $stableKey -and
        $matchesLevel.Invoke($null,@($msg,$target)) -and !$matchesLevel.Invoke($null,@($msg,$other)) -and
        $confirmedKey.Invoke($null,@($msg,$msg,'')) -ceq $versionKey -and
        $null -eq $confirmedKey.Invoke($null,@($msg,($msg.Substring(0,33)+$stableKey),''))) 'Legacy UID binds cursor and consent to the exact scene, request and round'
    $sameEntry=$entryType.GetMethod('Matches',$flags)
    Assert-BrowserCheck ($sameEntry.Invoke($oldKx,@((New-MapSet $kx))) -and
        !$sameEntry.Invoke($grand,@((New-MapSet $kx)))) 'Only a genuine sibling remains a team-only map when IDs collide'
    $merged=New-MapEntry 'grand' 'shared' '' '0.5' @('s_grand_chefs','s_kx1','s_kx2')
    [void]$entryType.GetMethod('AddVersion',$flags).Invoke($merged,@('1.15.0'))
    Assert-BrowserCheck ((Get-MapStatus (Send-Catalog @($merged)) $kx 's_kx1') -eq 'MultipleVersions') 'Keep an ambiguous warning for an already merged legacy catalog'
    $sameName=New-MapEntry 'kx' 'shared' 'distinct' '3.0' @('s_other')
    $both=Send-Catalog @($sameName,$kx)
    Assert-BrowserCheck ((Get-MapStatus $both $sameName $null) -eq 'Loaded 3.0' -and
        (Get-MapStatus $both $kx $null) -eq 'Loaded 1.15.0') 'Scenes distinguish template siblings with the same title and author'
    $otherVersion=New-MapEntry 'renamed' 'shared' 'kx-v2' '1.16.0' @('s_kx1','s_kx3')
    Assert-BrowserCheck ((Get-MapStatus (Send-Catalog @($kx,$otherVersion,$grand)) $kx 's_kx1') -eq 'MultipleVersions' -and
        (Get-MapStatus (Send-Catalog @($otherVersion)) $kx 's_kx1') -eq 'Loaded 1.16.0') 'Keep warnings for real versions of one map and preserve remote version differences'
    $impostor=New-MapEntry 'kx' 'unrelated' 'unrelated-v1' '1.15.0' @('s_kx1','s_kx2')
    Assert-BrowserCheck ((Get-MapStatus (Send-Catalog @($impostor)) $kx 's_kx1') -eq 'Missing') 'Matching names and scenes alone never override different map identities'

    $viewType=$plugin.GetType('LevelBrowser.CollectionView')
    $encode=$viewType.GetMethod('Encode',$flags)
    $hostRows=[Activator]::CreateInstance($encode.GetParameters()[0].ParameterType)
    $localRows=[Activator]::CreateInstance($hostRows.GetType())
    $pins=[Activator]::CreateInstance($encode.GetParameters()[1].ParameterType)
    $hostRows.Add($set)
    $hostRows.Add((New-MapSet $oldKx))
    $localRows.Add((New-MapSet $grand))
    $snapshot=$viewType.GetMethod('Decode',$flags).Invoke($null,@($encode.Invoke($null,@($hostRows,$pins))))
    $follow=$viewType.GetMethod('Resolve',$flags)
    $rows=$follow.Invoke($snapshot,(,$localRows))
    Assert-BrowserCheck ($set.GetType().GetField('Items',$flags).GetValue($rows[0]).Count -eq 0) 'Following a missing collection cannot substitute a template sibling'
    $hostRows.RemoveAt(0)
    $localRows.Add($set)
    $snapshot=$viewType.GetMethod('Decode',$flags).Invoke($null,@($encode.Invoke($null,@($hostRows,$pins))))
    Assert-BrowserCheck ($follow.Invoke($snapshot,(,$localRows))[0] -eq $set) 'Follow a legacy collection by its exact version ID'
}
Test-CatalogMatching
$randomType=$plugin.GetType('LevelBrowser.RandomPool',$true)
$randomPool=[Activator]::CreateInstance($randomType,$true)
$candidates=$randomType.GetMethod('Candidates',$flags)
$draw=$randomType.GetMethod('Draw',$flags)
$selection=$randomType.GetProperty('Selected',$flags)
$peers=[Activator]::CreateInstance($candidates.GetParameters()[2].ParameterType)
$chosen=[Activator]::CreateInstance($selection.PropertyType)
$officialCandidates=$randomType.GetMethod('OfficialCandidates',$flags)
$officialPacks=[Activator]::CreateInstance($officialCandidates.GetParameters()[0].ParameterType)
$poolLevelType=$level.GetType()
$poolPackType=$pack.GetType()
foreach ($dlc in -2,-1,2,5,9) {
    $poolPack=[Activator]::CreateInstance($poolPackType,$true)
    $poolPackType.GetField('Id',$flags).SetValue($poolPack,$dlc)
    $poolPackType.GetField('Owned',$flags).SetValue($poolPack,($dlc -ne 9))
    foreach ($n in 0,1,2) {
        $kitchen=[Activator]::CreateInstance($poolLevelType,$true)
        $poolLevelType.GetField('Key',$flags).SetValue($kitchen,"$dlc`:$n")
        $poolLevelType.GetField('Index',$flags).SetValue($kitchen,$n)
        if ($n -eq 0) { $poolLevelType.GetField('ThroneIndices',$flags).SetValue($kitchen,[int[]]@(0)) }
        $poolPackType.GetField('Levels',$flags).GetValue($poolPack).Add($kitchen)
    }
    $officialPacks.Add($poolPack)
}
$playable=[Predicate[object]]{param($k) $poolLevelType.GetField('Index',$flags).GetValue($k) -ne 2}
$noOfficial=$officialCandidates.Invoke($null,@($officialPacks,$null,$playable))
Assert-BrowserCheck ($noOfficial.Count -eq 0) 'Official kitchens are opt-in by default'
$officialChoice=[Activator]::CreateInstance($selection.PropertyType)
[void]$officialChoice.Add('official:-1')
$storyOnly=$officialCandidates.Invoke($null,@($officialPacks,$officialChoice,$playable))
Assert-BrowserCheck (($storyOnly -join ',') -eq '-1:1') 'Story excludes DLC, cutscenes and locked kitchens'
$officialChoice.Clear()
foreach ($id in -2,2,9) { [void]$officialChoice.Add("official:$id") }
$oneDlc=$officialCandidates.Invoke($null,@($officialPacks,$officialChoice,$playable))
Assert-BrowserCheck (($oneDlc -join ',') -eq '2:1') 'Individual DLC excludes story, favorites, unchecked and unowned DLC'
foreach ($i in 0,1) {
    $group=$sets[$i]
    $identity=if ($i -eq 0) { $id1 } else { $fallback }
    $group.GetType().GetField('Identity',$flags).SetValue($group,$identity)
    $group.GetType().GetField('PinKey',$flags).SetValue($group,"set$i")
    foreach ($item in $group.GetType().GetField('Items',$flags).GetValue($group)) {
        $scene=$item.GetType().GetField('Scene',$flags).GetValue($item)
        $item.GetType().GetField('Key',$flags).SetValue($item,"set$i/$scene")
    }
}
$poolKeys=$candidates.Invoke($null,@($sets,$null,$peers))
Assert-BrowserCheck ($null -eq $selection.GetValue($randomPool) -and
    ($poolKeys -join ',') -ceq 'set0/A,set0/B,set1/B,set1/C') 'Random pool defaults to every kitchen across all sets'
Assert-BrowserCheck ($candidates.Invoke($null,@($sets,$chosen,$peers)).Count -eq 0) 'Empty random range never silently selects everything'
[void]$chosen.Add('set1')
$selection.SetValue($randomPool,$chosen)
$firstDraw=$draw.Invoke($randomPool,@($sets,$peers,$noOfficial,$null))
$secondDraw=$draw.Invoke($randomPool,@($sets,$peers,$noOfficial,$null))
Assert-BrowserCheck ($firstDraw -ne $secondDraw -and $firstDraw -like 'set1/*' -and $secondDraw -like 'set1/*') 'Random draws stay inside the chosen set and avoid immediate repeats'
$peers.Add($null)
Assert-BrowserCheck ($candidates.Invoke($null,@($sets,$null,$peers)).Count -eq 4) 'Unreported guests do not empty the random pool'
$peers.Add([Activator]::CreateInstance($snapType,$flags,$null,@($true,$null),$null))
Assert-BrowserCheck ($null -eq $draw.Invoke($randomPool,@($sets,$peers,$noOfficial,$null))) 'Pending guest catalogs prevent random launch'
$peers.Clear()
[void]$entryType.GetField('Scenes',$flags).GetValue($e1).Add('B')
$peers.Add([Activator]::CreateInstance($snapType,$flags,$null,@($false,$entryList),$null))
Assert-BrowserCheck ($null -eq $draw.Invoke($randomPool,@($sets,$peers,$noOfficial,$null))) 'Known missing pack never causes a random draw outside the chosen range'
$selection.SetValue($randomPool,$null)
Assert-BrowserCheck ($draw.Invoke($randomPool,@($sets,$peers,$noOfficial,$null)) -ceq 'set0/B' -and
    $draw.Invoke($randomPool,@($sets,$peers,$noOfficial,$null)) -ceq 'set0/B') 'Single compatible kitchen remains drawable when the rest of the pack is missing'
Assert-BrowserCheck ($draw.Invoke($randomPool,@($sets,$peers,$storyOnly,$null)) -ceq '-1:1' -and
    $draw.Invoke($randomPool,@($sets,$peers,$storyOnly,$null)) -ceq 'set0/B') 'Mixed pool avoids repeats across story and DIY'
Assert-BrowserCheck ($draw.Invoke($randomPool,@($null,$peers,$oneDlc,$null)) -ceq '2:1') 'Official draw works without DIYLevel'
$exclude=[Collections.Generic.HashSet[string]]::new([string[]]@('set0/B','2:1'))
Assert-BrowserCheck ($draw.Invoke($randomPool,@($sets,$peers,$storyOnly,$exclude)) -ceq '-1:1' -and
    $null -eq $draw.Invoke($randomPool,@($sets,$peers,$oneDlc,$exclude))) 'Mixed random draws skip hidden kitchens and never widen an empty pool'
[void]$exclude.Add('-1:1')
[void]$exclude.Remove('set0/B')
Assert-BrowserCheck ($draw.Invoke($randomPool,@($sets,$peers,$storyOnly,$exclude)) -ceq 'set0/B') 'A hidden story kitchen stays excluded when DIY is available'
$visibilityType=$plugin.GetType('LevelBrowser.LevelVisibility',$true)
$visibility=[Activator]::CreateInstance($visibilityType,$true)
$visibleSet=$visibilityType.GetMethod('VisibleSet',$flags)
$changeVisibility=$visibilityType.GetMethod('Apply',$flags)
[void]$exclude.Add('set0/A')
[void]$changeVisibility.Invoke($visibility,(,$exclude))
$filtered=$visibleSet.Invoke($visibility,@($sets[0],$false))
$fixtureItems=$sets[0].GetType().GetField('Items',$flags)
Assert-BrowserCheck ($fixtureItems.GetValue($filtered).Count -eq 1 -and
    $fixtureItems.GetValue($filtered)[0] -eq $fixtureItems.GetValue($sets[0])[1] -and
    $fixtureItems.GetValue($sets[0]).Count -eq 2) 'A hidden DIY cover is replaced without removing the installed kitchen'
Assert-BrowserCheck ($total.Invoke($testLibrary,@($filtered,0)) -eq 8) 'Hidden kitchens still count toward earned stars'
Assert-BrowserCheck ($visibleSet.Invoke($visibility,@($sets[0],$true)) -eq $sets[0]) 'Following ignores the local hidden list'
[void]$exclude.Add('set0/B')
[void]$changeVisibility.Invoke($visibility,(,$exclude))
Assert-BrowserCheck ($fixtureItems.GetValue($visibleSet.Invoke($visibility,@($sets[0],$false))).Count -eq 0 -and
    $fixtureItems.GetValue($visibleSet.Invoke($visibility,@($sets[1],$false))).Count -eq 2) 'All-hidden collection is empty while a same-named kitchen in another set stays visible'
$exclude.Clear()
[void]$changeVisibility.Invoke($visibility,(,$exclude))
Assert-BrowserCheck ($visibleSet.Invoke($visibility,@($sets[0],$false)) -eq $sets[0]) 'Restoring kitchens invalidates cached filtered sets'
$presState = $presType.GetField('State',$flags)
$presVer = $presType.GetField('Version',$flags)
Assert-BrowserCheck ($presState.GetValue($pMissingKitchen).ToString() -eq 'MissingKitchen') 'Reject a missing scene even when the package and version match'
Assert-BrowserCheck ($presState.GetValue($pLoaded).ToString() -eq 'Loaded' -and $presVer.GetValue($pLoaded) -eq '1.2') 'Catalog snapshot round-trip resolves Loaded version'
Assert-BrowserCheck ($presState.GetValue($pMulti).ToString() -eq 'MultipleVersions' -and $presState.GetValue($pNoVer).ToString() -eq 'VersionUnknown') 'Catalog presence distinguishes MultipleVersions and VersionUnknown'
Assert-BrowserCheck ($presState.GetValue($pMissing).ToString() -eq 'Missing' -and $presState.GetValue($pLoading).ToString() -eq 'Loading' -and $presState.GetValue($pUnrep).ToString() -eq 'Unreported') 'Catalog presence distinguishes Missing, Loading, and Unreported'
$doc = $plugin.GetType('LevelBrowser.RoomDocument',$true)
$sender = [Activator]::CreateInstance($doc,$true)
$receiver = [Activator]::CreateInstance($doc,$true)
$setDoc = $doc.GetMethod('Set',$flags)
$observe = $doc.GetMethod('Observe',$flags)
$request = $doc.GetMethod('Request',$flags)
$readDoc = $doc.GetMethod('Read',$flags)
$validDoc = $doc.GetMethod('Valid',$flags)
foreach ($kind in 'C','T','F') {
    $payload = if ($kind -eq 'C') { '中文地图集测试' * 6000 } elseif ($kind -eq 'F') { 'diy:YWJj:ZGVm,' * 1000 } else { ';1|1:2,2|2:3' }
    $setDoc.Invoke($sender,@([char]$kind,$payload))
    $token = $doc.GetField('Token',$flags).GetValue($sender)
    if ($kind -eq 'F') {
        $readListToken=$plugin.GetType('LevelBrowser.Browser').GetMethod('ListToken',$flags)
        Assert-BrowserCheck ($readListToken.Invoke($null,@("F|2|0|0|5|$token")) -ceq $token -and
            $readListToken.Invoke($null,@("F|9|0|2|1|$token")) -ceq $token -and
            $null -eq $readListToken.Invoke($null,@('F|0|0|0|-1|0|0|||'))) 'Cursor moves reuse a large favorites document and inline lists require no transfer'
        Assert-BrowserCheck ($readListToken.Invoke($null,@("L|3|0|0|10|$token")) -ceq $token -and
            $null -eq $readListToken.Invoke($null,@('L|0|0|0|0|'))) 'Collection order can use the same document transfer as favorites'
        Assert-BrowserCheck ($readListToken.Invoke($null,@("M|0|0|1|10|$token")) -ceq $token -and
            $readListToken.Invoke($null,@("K|diy:YQ==:Yg==|$token")) -ceq $token -and
            $null -eq $readListToken.Invoke($null,@('K|diy:YQ==:Yg==|@:0,#:1,*:5,Yg==:0,'))) 'Filtered DIY lists and open sets support large transfers and inline ratings'
    }
    $packet = $doc.GetField('Packet',$flags).GetValue($sender)
    Assert-BrowserCheck ($token.Length -eq 33 -and $validDoc.Invoke($null,@($token,[char]$kind))) "$kind advertises only a fixed-size revision"
    Assert-BrowserCheck ($observe.Invoke($receiver,@($token,[single]0))) "$kind new revision resets receiver"
    $query = $request.Invoke($receiver,@([single]0))
    Assert-BrowserCheck ($doc.GetMethod('Matches',$flags).Invoke($null,@($query,$query.Length,$token))) "$kind query matches publisher revision"
    Assert-BrowserCheck ($null -eq $request.Invoke($receiver,@([single]1)) -and $null -ne $request.Invoke($receiver,@([single]2))) "$kind retry after dropped request"
    Assert-BrowserCheck ($null -eq $readDoc.Invoke($receiver,@($packet,33))) "$kind request cannot be accepted as data"
    Assert-BrowserCheck ($readDoc.Invoke($receiver,@($packet,$packet.Length)) -ceq $payload) "$kind reliable payload round trip"
    $doc.GetField('Complete',$flags).SetValue($receiver,$true)
    Assert-BrowserCheck ($null -eq $request.Invoke($receiver,@([single]12)) -and $null -eq $readDoc.Invoke($receiver,@($packet,$packet.Length))) "$kind no retries or duplicate deliveries after success"
    $setDoc.Invoke($sender,@([char]$kind,''))
    [void]$observe.Invoke($receiver,@($doc.GetField('Token',$flags).GetValue($sender),[single]13))
    Assert-BrowserCheck ($null -eq $readDoc.Invoke($receiver,@($packet,$packet.Length))) "$kind ignore previous room or revision"
    $emptyPacket = $doc.GetField('Packet',$flags).GetValue($sender)
    Assert-BrowserCheck ('' -ceq $readDoc.Invoke($receiver,@($emptyPacket,$emptyPacket.Length))) "$kind empty document clears previous data"
}
$setDoc.Invoke($sender,@([char]'C',('x' * 262145)))
Assert-BrowserCheck ($doc.GetField('Token',$flags).GetValue($sender) -eq 'U' -and $null -eq $doc.GetField('Packet',$flags).GetValue($sender)) 'Oversized catalog is unavailable and never placed in lobby data'
$modePalette = $wall.GetMethod('ModePalette',$flags)
$hexColor = { param([UnityEngine.Color]$c) ('{0:x2}{1:x2}{2:x2}' -f [int][Math]::Round($c.r*255),[int][Math]::Round($c.g*255),[int][Math]::Round($c.b*255)) }
foreach ($spec in @(
    @(0,'3284ad','216e98','ffffff','Normal blue'),
    @(1,'ff6977','e3394e','ffffff','Practice favorite red'),
    @(2,'ffed6a','ffb119','144565','Survival star yellow')
)) {
    $args = [object[]]@([int]$spec[0],[UnityEngine.Color]::clear,[UnityEngine.Color]::clear,[UnityEngine.Color]::clear,[UnityEngine.Color]::clear)
    [void]$modePalette.Invoke($null,$args)
    Assert-BrowserCheck ((& $hexColor $args[1]) -eq $spec[1] -and (& $hexColor $args[2]) -eq $spec[2] -and (& $hexColor $args[4]) -eq $spec[3]) "Mode color $($spec[4])"
}
$themeForMode = $wall.GetMethod('ThemeForMode',$flags)
$themes = @(0,1,2 | ForEach-Object { $themeForMode.Invoke($null,@([int]$_)) })
foreach ($field in 'Picked','Local','Remote','Current','FrameBottom','FrameDepth','Divider','Strip','MutedTop','MutedBottom','MutedDepth') {
    $vals = @($themes | ForEach-Object { & $hexColor ($_.GetType().GetField($field,$flags).GetValue($_)) })
    Assert-BrowserCheck ($vals[0] -ne $vals[1] -and $vals[1] -ne $vals[2] -and $vals[0] -ne $vals[2]) "Distinct mode score palette for $field ($($vals -join ', '))"
}
$decodeVersion = $diy.GetMethod('DecodeVersion',$flags)
Assert-BrowserCheck ($decodeVersion.Invoke($null,@('Present','5.4.23.4')) -eq '5.4.23.4') 'Runtime version preserved'
Assert-BrowserCheck ($decodeVersion.Invoke($null,@('Present','0.1.0.12')) -eq '0.1.0.12') 'Four-part browser version'
Assert-BrowserCheck ($decodeVersion.Invoke($null,@('Missing','')) -ceq '') 'Explicit missing report'
foreach ($invalid in @('', '1', '2..3', '1.2.', 'v1.0', '1.2.3.4.5', '1.0|2.0', ('2' * 33))) {
    Assert-BrowserCheck ($null -eq $decodeVersion.Invoke($null,@('Present',$invalid))) 'Invalid or absent report remains unknown'
}
Assert-BrowserCheck ($null -eq $decodeVersion.Invoke($null,@('Unknown','1.0'))) 'Unknown state does not infer installation'
$reportType=$diy.GetNestedType('Report',[Reflection.BindingFlags]'NonPublic')
$report=[Activator]::CreateInstance($reportType,$true)
$confirmReport=$reportType.GetProperty('NeedsConfirmation',$flags)
foreach ($filter in 1,2,3,4) {
    $reportType.GetField('Filter',$flags).SetValue($report,$filter)
    Assert-BrowserCheck ($confirmReport.GetValue($report,$null) -eq ($filter -eq 3)) "Only version conflict requests a second click (category $filter)"
}
$category = $diy.GetMethod('Category',$flags)
Assert-BrowserCheck ($category.Invoke($null,@(3,3,$false,$false,$false)) -eq 1) 'All remote players confirmed'
Assert-BrowserCheck ($category.Invoke($null,@(3,2,$false,$false,$false)) -eq 4) 'Unreported player prevents ready status'
Assert-BrowserCheck ($category.Invoke($null,@(3,1,$true,$true,$true)) -eq 2) 'Missing package takes priority'
Assert-BrowserCheck ($category.Invoke($null,@(3,3,$false,$true,$false)) -eq 3) 'Version mismatch prevents ready status'
Assert-BrowserCheck ($category.Invoke($null,@(3,2,$false,$false,$true)) -eq 4) 'Loading catalog remains pending'

$browserType = $plugin.GetType('LevelBrowser.Browser',$true)
$keyMethod = $browserType.GetMethod('KitchenKey',$flags)
$k1 = $keyMethod.Invoke($null,@('pack,a','scene/1'))
$k2 = $keyMethod.Invoke($null,@('pack,b','scene/1'))
Assert-BrowserCheck ($k1 -ne $k2 -and !$k1.Contains(',')) 'Same scene in different packs has distinct config-safe keys'
Assert-BrowserCheck ($k1 -ne $keyMethod.Invoke($null,@('pack,a','scene/2'))) 'Individual kitchens in one pack are distinct'
$levelType = $level.GetType()
$levelType.GetField('Key',$flags).SetValue($level,'-1:1')
$pack.GetType().GetField('Name',$flags).SetValue($pack,'Story')
$lookup = $browserType.GetMethod('OrderedFavorites',$flags)
$loadedFav=$browserType.GetMethod('LoadedFavorites',$flags)
$savedKeys=[string[]]@('-1:1','set0/A','set1/B','set0/deleted','-1:0')
$savedPins=[Collections.Generic.HashSet[string]]::new($savedKeys)
$loadedSets=$sets.GetRange(0,1)
$loadedRows=$loadedFav.Invoke($null,@($officialPacks,$loadedSets,$savedPins,$false))
Assert-BrowserCheck ($lookup.Invoke($null,@($savedKeys,$loadedRows,0)).Count -eq 2 -and
     $lookup.Invoke($null,@($savedKeys,$loadedRows,1)).Count -eq 1 -and
     $lookup.Invoke($null,@($savedKeys,$loadedRows,2)).Count -eq 1) 'Favorite counts skip deleted sets, missing kitchens and throne rooms'
$loadedRows=$loadedFav.Invoke($null,@($officialPacks,$null,$savedPins,$false))
Assert-BrowserCheck ($loadedRows.Count -eq 1) 'Only official favorites count without DIYLevel'
$loadedRows=$loadedFav.Invoke($null,@($officialPacks,$sets,$savedPins,$false))
Assert-BrowserCheck ($savedPins.Count -eq 5 -and $lookup.Invoke($null,@($savedKeys,$loadedRows,0)).Count -eq 3) 'Reinstalled DIY sets count again without deleting stored favorites'
$available = [Activator]::CreateInstance($lookup.ReturnType)
$available.Add($level)
foreach ($k in @($k1,$k2)) {
    $entry = [Activator]::CreateInstance($levelType,$true)
    $entrySet = [Activator]::CreateInstance($plugin.GetType('LevelBrowser.DiyLibrary+Collection'),$true)
    $entrySet.GetType().GetField('Author',$flags).SetValue($entrySet,'Chef')
    $entrySet.GetType().GetField('Name',$flags).SetValue($entrySet,'Cafe')
    $levelType.GetField('Key',$flags).SetValue($entry,$k)
    $levelType.GetField('DiySet',$flags).SetValue($entry,$entrySet)
    $levelType.GetField('Kitchen',$flags).SetValue($entry,[Activator]::CreateInstance($plugin.GetType('LevelBrowser.DiyLibrary+Kitchen'),$true))
    $available.Add($entry)
}
$order = [string[]]@($k2,'-1:1',$k1)
$decodeFavorites=$browserType.GetMethod('DecodeFavorites',$flags)
Assert-BrowserCheck ($null -ne $decodeFavorites) 'Host favorites have an ordered mixed view independent of the selected kitchen'
$snapshot="0|1|$($order -join ',')|403|-1:1:0:10:16"
$mixedView=$decodeFavorites.Invoke($null,@($snapshot))
Assert-BrowserCheck ($decodeFavorites.Invoke($null,@('0|0|||')).Order.Length -eq 0) 'Empty host favorites clear the list'
Assert-BrowserCheck ($decodeFavorites.Invoke($null,@('1|0|-1:1|0|-1:1:0:2:16')).Filter -eq 1 -and
    $decodeFavorites.Invoke($null,@("2|0|$k1|4|")).Filter -eq 2) 'Both official-only and DIY-only filters survive synchronization'
Assert-BrowserCheck (($mixedView.Order -join ',') -ceq ($order -join ',') -and
    $mixedView.Stars[$k2] -eq 4 -and $mixedView.Stars[$k1] -eq 3) 'Guest keeps host order and distinct ratings for matching scene names'
foreach ($bad in @("0|1|$k1,$k1|44|","0|1|$k1|5|","0|1|-1:1|0|","0|1|$k1||","1|1|$k1|3|")) {
    Assert-BrowserCheck ($null -eq $decodeFavorites.Invoke($null,@($bad))) 'Reject inconsistent host favorites'
}
$mixed = $lookup.Invoke($null,@($order,$available,0))
$partial = $lookup.Invoke($null,@($mixedView.Order,$available.GetRange(0,2),0))
Assert-BrowserCheck ($partial.Count -eq 2 -and $partial[0] -eq $level -and $partial[1] -eq $available[1]) 'Missing DIY favorite is skipped without moving remaining host favorites'
Assert-BrowserCheck ($mixed.Count -eq 3 -and $mixed[0] -eq $entry -and $mixed[1] -eq $level) 'Favorites preserve mixed insertion order'
[void]$changeVisibility.Invoke($visibility,(,[Collections.Generic.HashSet[string]]::new([string[]]@($k1,'-1:1'))))
$filterRows=$visibilityType.GetMethod('Filter',$flags)
$localFavorites=$filterRows.Invoke($visibility,@($mixed.GetRange(0,3),$false))
Assert-BrowserCheck ($localFavorites.Count -eq 1 -and $localFavorites[0] -eq $entry -and
    $filterRows.Invoke($visibility,@($mixed,$true)).Count -eq 3 -and $order.Length -eq 3) 'Hidden official and DIY favorites stay saved and can still appear in host favorites'
Assert-BrowserCheck ($lookup.Invoke($null,@($order,$available,1)).Count -eq 1) 'Official favorites filter'
Assert-BrowserCheck ($lookup.Invoke($null,@($order,$available,2)).Count -eq 2) 'DIY favorites filter'
$collectionKey = $browserType.GetMethod('CollectionKey',$flags)
$pinFirst = $browserType.GetMethod('PinnedFirst',$flags)
$collections = [Activator]::CreateInstance($pinFirst.GetParameters()[0].ParameterType)
$pinnedSets = [Activator]::CreateInstance($pinFirst.GetParameters()[1].ParameterType)
foreach ($id in 'pack,a','pack,b','pack,c','pack,d') {
    $set = [Activator]::CreateInstance($entrySet.GetType(),$true)
    $token = $collectionKey.Invoke($null,@($id))
    $identity=[Activator]::CreateInstance($idType,$flags,$null,@('',$id,'Chef',$id,''),$null)
    $set.GetType().GetField('Identity',$flags).SetValue($set,$identity)
    $set.GetType().GetField('Name',$flags).SetValue($set,$id)
    $set.GetType().GetField('PinKey',$flags).SetValue($set,$token)
    $collections.Add($set)
}
$original = $collections.ToArray()
$packKey = $collectionKey.Invoke($null,@('pack,a'))
Assert-BrowserCheck (!$packKey.Contains(',') -and $k1.StartsWith($packKey+':')) 'Pack identity is config safe and independent of its cover'
Assert-BrowserCheck ($lookup.Invoke($null,@([string[]]@($packKey),$available,0)).Count -eq 0) 'Collection pins do not select any favorite kitchen'
[void]$pinnedSets.Add($collectionKey.Invoke($null,@('pack,d')))
[void]$pinnedSets.Add($collectionKey.Invoke($null,@('pack,b')))
$pinFirst.Invoke($null,@($collections,$pinnedSets))
Assert-BrowserCheck ($collections[0] -eq $original[1] -and $collections[1] -eq $original[3] -and
    $collections[2] -eq $original[0] -and $collections[3] -eq $original[2]) 'Pinning preserves relative availability order within both groups'
$libraryView=$plugin.GetType('LevelBrowser.CollectionView')
Assert-BrowserCheck ($null -ne $libraryView) 'Collection view shares both host order and pins'
$encodeCollections=$libraryView.GetMethod('Encode',$flags)
$decodeCollections=$libraryView.GetMethod('Decode',$flags)
$resolveCollections=$libraryView.GetMethod('Resolve',$flags)
$hostSubset=$sets.GetRange(0,1)
$hostSubset[0]=$filtered
$filteredPayload=$encodeCollections.Invoke($null,@($hostSubset,$pinnedSets))
$filteredSnapshot=$decodeCollections.Invoke($null,@($filteredPayload))
$followFiltered=$resolveCollections.Invoke($filteredSnapshot,(,$sets))
Assert-BrowserCheck ($followFiltered.Count -eq 1 -and $fixtureItems.GetValue($followFiltered[0]).Count -eq 1 -and
    $fixtureItems.GetValue($followFiltered[0])[0] -eq $fixtureItems.GetValue($sets[0])[1] -and
    $fixtureItems.GetValue($sets[0]).Count -eq 2) 'Guest sees the host DIY cover and count without changing its own catalog'
Assert-BrowserCheck ($null -eq $decodeCollections.Invoke($null,@($filteredPayload+'.!'))) 'Reject malformed host kitchen filters'
$payload=$encodeCollections.Invoke($null,@($collections,$pinnedSets))
$hostList=$decodeCollections.Invoke($null,@($payload))
$guestSets=[Activator]::CreateInstance($collections.GetType())
foreach ($i in 2,0,1) { $guestSets.Add($original[$i]) }
$followed=$resolveCollections.Invoke($hostList,(,$guestSets))
Assert-BrowserCheck ($followed.Count -eq 4 -and $followed[0] -eq $original[1] -and
    $followed[2] -eq $original[0] -and $followed[3] -eq $original[2]) 'Guest follows pinned and unpinned rows despite reversed local load order'
Assert-BrowserCheck ($followed[1].GetType().GetField('Name',$flags).GetValue($followed[1]) -ceq 'pack,d' -and
    $followed[1].GetType().GetField('Items',$flags).GetValue($followed[1]).Count -eq 0) 'Missing host pack keeps its exact position as a read-only card'
Assert-BrowserCheck ($guestSets.Count -eq 3 -and $guestSets[0] -eq $original[2] -and
    $hostList.Pins.Count -eq 2 -and $hostList.Pins.Contains(1)) 'Host pins remain separate from local catalog and include missing packs'
Assert-BrowserCheck ($null -eq $decodeCollections.Invoke($null,@('bad data'))) 'Malformed collection view is rejected'
$emptyView=$decodeCollections.Invoke($null,@(''))
Assert-BrowserCheck ($resolveCollections.Invoke($emptyView,(,$guestSets)).Count -eq 0) 'Empty host search stays empty even when the guest has local packs'
$subset=$collections.GetRange(0,1)
$searchView=$decodeCollections.Invoke($null,@($encodeCollections.Invoke($null,@($subset,$pinnedSets))))
$searchRows=$resolveCollections.Invoke($searchView,(,$guestSets))
Assert-BrowserCheck ($searchRows.Count -eq 1 -and $searchRows[0] -eq $original[1]) 'Host search controls the followed collection list'
$versionField=$entrySet.GetType().GetField('Version',$flags)
$versionField.SetValue($original[1],'2')
$second=[Activator]::CreateInstance($entrySet.GetType(),$true)
foreach ($name in 'Identity','PinKey','Name') {
    $field=$entrySet.GetType().GetField($name,$flags)
    $field.SetValue($second,$field.GetValue($original[1]))
}
$versionField.SetValue($second,'1')
$subset.Insert(0,$second)
$versionView=$decodeCollections.Invoke($null,@($encodeCollections.Invoke($null,@($subset,$pinnedSets))))
$versionRows=$resolveCollections.Invoke($versionView,(,$guestSets))
Assert-BrowserCheck ($versionRows.Count -eq 2 -and $versionRows[0] -ne $original[1] -and
    $versionRows[1] -eq $original[1]) 'Multiple versions reserve exact matches before matching a shared UID'
$collections.Clear()
$collections.Add($original[0])
$collections.Add($original[1])
[void]$pinnedSets.Remove($collectionKey.Invoke($null,@('pack,b')))
$unpinnedView=$decodeCollections.Invoke($null,@($encodeCollections.Invoke($null,@($collections,$pinnedSets))))
Assert-BrowserCheck ($unpinnedView.Pins.Count -eq 0 -and $hostList.Pins.Count -eq 2) 'Unpin replaces the shared markers without mutating previous views'
$pinFirst.Invoke($null,@($collections,$pinnedSets))
Assert-BrowserCheck ($collections.Count -eq 2 -and $collections[0] -eq $original[0]) 'Unpin restores catalog order and hidden pinned packs stay filtered out'
function New-TestPreferences([string]$path) {
    $cfg=[BepInEx.Configuration.ConfigFile]::new($path,$false)
    $instance=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($browserType)
    $browserType.BaseType.GetField('<Config>k__BackingField',$flags).SetValue($instance,$cfg.PSObject.BaseObject)
    $pool=[Activator]::CreateInstance($randomType,$true)
    $vis=[Activator]::CreateInstance($visibilityType,$true)
    [void]$visibilityType.GetMethod('Bind',$flags).Invoke($vis,(,$cfg.PSObject.BaseObject))
    $browserType.GetField('visibility',$flags).SetValue($instance,$vis)
    [void]$randomType.GetMethod('BindRange',$flags).Invoke($pool,(,$cfg.PSObject.BaseObject))
    $browserType.GetField('randomPool',$flags).SetValue($instance,$pool)
    $browserType.GetField('pinOrder',$flags).SetValue($instance,[Collections.Generic.List[string]]::new())
    [void]$browserType.GetMethod('InitFavorites',$flags).Invoke($instance,$null)
    return $instance
}
function Test-QuickHide($owner,$prefPath,$newMap,$missing,$packLevels) {
    $savedVis=$browserType.GetField('visibility',$flags).GetValue($owner)
    $hiddenKeys=$visibilityType.GetField('Hidden',$flags).GetValue($savedVis)
    $visibleLevels=$browserType.GetMethod('VisibleLevels',$flags)
    $testPanel=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($wall)
    $wall.GetField('browser',$flags).SetValue($testPanel,$owner)
    $browserType.GetField('suggestions',$flags).SetValue($owner,[Collections.Generic.List[string]]::new())
    $browserType.GetMethod('SelectGroup',$flags).Invoke($owner,@(2))
    $refreshGrid=$wall.GetMethod('RefreshVisibleLevels',$flags)
    $mayHide=$wall.GetProperty('CanHideLocally',$flags)
    $target=$browserType.GetProperty('Target',$flags)
    $browserType.GetField('freeBrowse',$flags).SetValue($owner,$true)
    Assert-BrowserCheck ($mayHide.GetValue($testPanel,$null)) 'A free-browsing guest can hide a kitchen'
    $browserType.GetField('freeBrowse',$flags).SetValue($owner,$false)
    $browserType.GetField('watching',$flags).SetValue($owner,$true)
    Assert-BrowserCheck (!$mayHide.GetValue($testPanel,$null)) 'A following guest cannot quick-hide the host selection'
    $browserType.GetField('watching',$flags).SetValue($owner,$false)
    $browserType.GetField('guestRequest',$flags).SetValue($owner,'request')
    Assert-BrowserCheck (!$mayHide.GetValue($testPanel,$null)) 'A pending guest save request takes priority over quick hide'
    $browserType.GetField('guestRequest',$flags).SetValue($owner,$null)
    $quickType=$plugin.GetType('LevelBrowser.QuickHide',$true)
    $quick=[Activator]::CreateInstance($quickType,$true)
    $hide=$quickType.GetMethod('Hide',$flags)
    $undo=$quickType.GetMethod('Undo',$flags)
    $canUndo=$quickType.GetMethod('CanUndo',$flags)
    $clear=$quickType.GetMethod('Clear',$flags)
    Assert-BrowserCheck (!$hide.Invoke($quick,@($savedVis,'',[single]10)) -and
        !$hide.Invoke($quick,@($savedVis,$newMap,[single]10)) -and
        !$canUndo.Invoke($quick,@($savedVis,[single]10))) 'Quick hide ignores empty and already hidden keys'
    [void]$hide.Invoke($quick,@($savedVis,'2:0',[single]10))
    $refreshGrid.Invoke($testPanel,(,$null))
    Assert-BrowserCheck ($target.GetValue($owner,$null) -eq $packLevels[2]) 'Quick hide selects the next visible kitchen, skipping earlier hidden ones'
    [void]$hide.Invoke($quick,@($savedVis,'2:2',[single]11))
    $refreshGrid.Invoke($testPanel,(,$null))
    Assert-BrowserCheck ($null -eq $target.GetValue($owner,$null) -and
        $visibleLevels.Invoke($owner,@(2)).Count -eq 0) 'Consecutive quick hides remove the final official card'
    $reloaded=$browserType.GetField('visibility',$flags).GetValue((New-TestPreferences $prefPath))
    Assert-BrowserCheck ($visibilityType.GetField('Hidden',$flags).GetValue($reloaded).SetEquals($hiddenKeys)) 'Quick hide immediately persists without opening settings'
    Assert-BrowserCheck ($canUndo.Invoke($quick,@($savedVis,[single]15.99))) 'Undo remains available just before the five-second cutoff'
    $undone=$undo.Invoke($quick,@($savedVis,[single]15.99))
    $refreshGrid.Invoke($testPanel,@($undone))
    Assert-BrowserCheck ($undone -ceq '2:2' -and $target.GetValue($owner,$null) -eq $packLevels[2] -and
        $null -eq $undo.Invoke($quick,@($savedVis,[single]15.99)) -and
        $hiddenKeys.SetEquals([string[]]@($newMap,'2:1','2:0',$missing))) 'Undo restores and refocuses only the most recent hidden key once'
    $reloaded=$browserType.GetField('visibility',$flags).GetValue((New-TestPreferences $prefPath))
    Assert-BrowserCheck ($visibilityType.GetField('Hidden',$flags).GetValue($reloaded).SetEquals($hiddenKeys)) 'Quick undo also persists and preserves unavailable maps'
    Assert-BrowserCheck ($hide.Invoke($quick,@($savedVis,'set0/B',[single]20)) -and
        $fixtureItems.GetValue($visibleSet.Invoke($savedVis,@($sets[0],$false))).Count -eq 1 -and
        $null -eq $draw.Invoke($randomPool,@($sets,$peers,$noOfficial,$hiddenKeys)) -and
        $null -eq $undo.Invoke($quick,@($savedVis,[single]25)) -and
        $hiddenKeys.Contains('set0/B')) 'A quick-hidden DIY level is excluded from browsing and random draws after the undo timeout'
    Assert-BrowserCheck ($hide.Invoke($quick,@($savedVis,'set0/A',[single]26)) -and
        $fixtureItems.GetValue($visibleSet.Invoke($savedVis,@($sets[0],$false))).Count -eq 0 -and
        $undo.Invoke($quick,@($savedVis,[single]27)) -ceq 'set0/A' -and
        $fixtureItems.GetValue($visibleSet.Invoke($savedVis,@($sets[0],$false))).Count -eq 1) 'Undo brings back the last hidden DIY kitchen and invalidates the filtered cover'
    [void]$hide.Invoke($quick,@($savedVis,'set0/A',[single]30))
    [void]$clear.Invoke($quick,$null)
    Assert-BrowserCheck ($null -eq $undo.Invoke($quick,@($savedVis,[single]31)) -and
        $hiddenKeys.Contains('set0/A')) 'Leaving free browse discards the undo offer without changing hidden levels'
}

function Test-DiyPreferenceUpgrade {
    $migrationType=$plugin.GetType('LevelBrowser.DiyPreferenceMigration')
    Assert-BrowserCheck ($null -ne $migrationType) 'Stable ID migration is available for local DIY preferences'
    $migratePins=$migrationType.GetMethod('MigrateCollections',$flags)
    $migrateFavorites=$migrationType.GetMethod('MigrateFavorites',$flags)
    $local=[Activator]::CreateInstance($collections.GetType())
    function Add-TestPack([string]$stable,[string]$uid,[string]$scene) {
        $set=[Activator]::CreateInstance($entrySet.GetType(),$true)
        $mapId=[Activator]::CreateInstance($idType,$flags,$null,@('Same','Same','Chef',$stable,$uid),$null)
        $set.GetType().GetField('Identity',$flags).SetValue($set,$mapId)
        $item=[Activator]::CreateInstance($plugin.GetType('LevelBrowser.DiyLibrary+Kitchen'),$true)
        $item.GetType().GetField('Scene',$flags).SetValue($item,$scene)
        $set.GetType().GetField('Items',$flags).GetValue($set).Add($item)
        $local.Add($set)
        return $set
    }
    $old=$collectionKey.Invoke($null,@('version,1'))
    $stable=$collectionKey.Invoke($null,@('base'))
    $oldMap=$keyMethod.Invoke($null,@('version,1','scene:1,2'))
    $newMap=$keyMethod.Invoke($null,@('base','scene:1,2'))
    $missing=$keyMethod.Invoke($null,@('uninstalled','scene:1,2'))
    $ordered=[Collections.Generic.List[string]]::new([string[]]@('-1:1',$oldMap,$missing,$newMap,'2:1'))
    $hearts=[Collections.Generic.HashSet[string]]::new($ordered)
    $pinned=[Collections.Generic.HashSet[string]]::new([string[]]@($old,'unknown'))
    $range=[Collections.Generic.HashSet[string]]::new([string[]]@($old,'official:-1'))
    $one=Add-TestPack 'base' 'version,1' 'scene:1,2'
    $other=Add-TestPack 'other' 'v2' 'scene:1,2'
    $prefPath=Join-Path ([IO.Path]::GetTempPath()) ("levelbrowser-pins-" + [guid]::NewGuid().ToString('N') + ".cfg")
    try {
        [IO.File]::WriteAllLines($prefPath,[string[]]@('[Browser]',"Pinned = -1:1,$oldMap,$missing,$newMap,2:1",
            "PinnedCollections = $old,unknown","RandomRange = $old,official:-1","HiddenLevels = $oldMap,2:1,$missing"))
        $owner=New-TestPreferences $prefPath
        $apply=$browserType.GetMethod('ApplyDiyPreferences',$flags)
        [void]$apply.Invoke($owner,(,$local))
        $owner=New-TestPreferences $prefPath
        $savedOrder=$browserType.GetField('pinOrder',$flags).GetValue($owner)
        $savedSets=$browserType.GetField('collectionPins',$flags).GetValue($owner)
        $savedPool=$browserType.GetField('randomPool',$flags).GetValue($owner)
        $savedVis=$browserType.GetField('visibility',$flags).GetValue($owner)
        $hiddenKeys=$visibilityType.GetField('Hidden',$flags).GetValue($savedVis)
        Assert-BrowserCheck ($hiddenKeys.SetEquals([string[]]@($newMap,'2:1',$missing)) -and
            $visibilityType.GetField('setting',$flags).GetValue($savedVis).Description.Tags[0].Browsable -eq $false) 'Hidden levels survive config reload and map ID migration, without exposing the raw setting'
        $browserType.GetField('packs',$flags).SetValue($owner,$officialPacks)
        $visibleLevels=$browserType.GetMethod('VisibleLevels',$flags)
        $packLevels=$poolPackType.GetField('Levels',$flags).GetValue($officialPacks[2])
        $localRows=$visibleLevels.Invoke($owner,@(2))
        Assert-BrowserCheck ($localRows.Count -eq 2 -and !$localRows.Contains($packLevels[1]) -and $packLevels.Count -eq 3) 'Hiding an official level leaves the underlying pack and save indices intact'
        $hostVisibility=[Activator]::CreateInstance($visibilityType,$true)
        [void]$changeVisibility.Invoke($hostVisibility,(,[Collections.Generic.HashSet[string]]::new([string[]]@('2:2'))))
        $wirePins=[Collections.Generic.List[string]]::new()
        [void]$visibilityType.GetMethod('AppendHostMask',$flags).Invoke($hostVisibility,@($wirePins,$packLevels))
        $browserType.GetField('watching',$flags).SetValue($owner,$true)
        $hostRows=$visibleLevels.Invoke($owner,@(2))
        [void]$visibilityType.GetMethod('ApplyHostMask',$flags).Invoke($null,@($hostRows,[Collections.Generic.HashSet[string]]::new($wirePins)))
        Assert-BrowserCheck ($hostRows.Count -eq 2 -and $hostRows.Contains($packLevels[1]) -and
            !$hostRows.Contains($packLevels[2]) -and $hiddenKeys.Contains('2:1')) 'Host mask overrides guest visibility only while following'
        $browserType.GetField('watching',$flags).SetValue($owner,$false)
        Assert-BrowserCheck ($visibleLevels.Invoke($owner,@(2)).Contains($packLevels[2])) 'Free browse resumes local visibility'
        $listed=$visibilityType.GetMethod('Filter',$flags).Invoke($savedVis,@($available.GetRange(0,$available.Count),$false))
        Assert-BrowserCheck ($listed.Count -eq $available.Count) 'Unrelated favorites survive hidden level filtering'
        Test-QuickHide $owner $prefPath $newMap $missing $packLevels
        [void]$changeVisibility.Invoke($savedVis,(,[Collections.Generic.HashSet[string]]::new([string[]]@('2:0','2:1','2:2'))))
        Assert-BrowserCheck ($visibleLevels.Invoke($owner,@(2)).Count -eq 0) 'An all-hidden official pack has zero visible rows'
        [void]$changeVisibility.Invoke($savedVis,(,[Collections.Generic.HashSet[string]]::new()))
        $restored=New-TestPreferences $prefPath
        $restoredVis=$browserType.GetField('visibility',$flags).GetValue($restored)
        Assert-BrowserCheck ($visibilityType.GetField('Hidden',$flags).GetValue($restoredVis).Count -eq 0) 'Restoring hidden levels persists after restart'
        Assert-BrowserCheck (($savedOrder -join '|') -ceq "-1:1|$newMap|$missing|2:1" -and
            $savedSets.SetEquals([string[]]@($stable,'unknown')) -and
            $selection.GetValue($savedPool).SetEquals([string[]]@($stable,'official:-1'))) 'All three stable ID changes survive a real BepInEx config reload'
    }
    finally { if (Test-Path -LiteralPath $prefPath) { Remove-Item -LiteralPath $prefPath } }
    $m=[Activator]::CreateInstance($migrationType,$flags,$null,@($local,$pinned,$range),$null)
    Assert-BrowserCheck ($migrateFavorites.Invoke($m,@($ordered,$hearts)) -and
        ($ordered -join '|') -ceq "-1:1|$newMap|$missing|2:1" -and $hearts.SetEquals($ordered)) 'Favorite migration keeps order, drops duplicates and leaves missing and official keys alone'
    Assert-BrowserCheck ($migratePins.Invoke($m,(,$pinned)) -and $pinned.SetEquals([string[]]@($stable,'unknown')) -and
        $migratePins.Invoke($m,(,$range)) -and $range.SetEquals([string[]]@($stable,'official:-1'))) 'Pin and range migration keeps official packs and uninstalled records'
    Assert-BrowserCheck (!$migratePins.Invoke($m,(,$null)) -and !$migratePins.Invoke($m,(,$range)) -and
        !$migrateFavorites.Invoke($m,@($ordered,$hearts))) 'Stable ID migration is idempotent and preserves the default range'
    $local.Clear()
    $updated=Add-TestPack 'base' 'version,2' 'scene:1,2'
    $m=[Activator]::CreateInstance($migrationType,$flags,$null,@($local,$pinned,$range),$null)
    $pinField=$updated.GetType().GetField('PinKey',$flags)
    Assert-BrowserCheck ($pinned.Contains($pinField.GetValue($updated)) -and $range.Contains($pinField.GetValue($updated)) -and
        $hearts.Contains($newMap) -and !$migrateFavorites.Invoke($m,@($ordered,$hearts))) 'Changed version ID retains all three preferences'
    $local.Clear()
    $a=Add-TestPack 'template' 'version,1' 'kitchen-a'
    $b=Add-TestPack 'template' 'another' 'kitchen-b'
    $pinned.Clear()
    [void]$pinned.Add($old)
    $range.Clear()
    [void]$range.Add($collectionKey.Invoke($null,@('another')))
    $m=[Activator]::CreateInstance($migrationType,$flags,$null,@($local,$pinned,$range),$null)
    $keyA=$pinField.GetValue($a)
    $keyB=$pinField.GetValue($b)
    Assert-BrowserCheck ($keyA -cne $keyB -and $migratePins.Invoke($m,(,$pinned)) -and
        $migratePins.Invoke($m,(,$range)) -and $pinned.Contains($keyA) -and !$pinned.Contains($keyB) -and
        !$range.Contains($keyA) -and $range.Contains($keyB)) 'Independent maps with a shared base ID retain distinct pins and range selection'
    $viewWithPins=$decodeCollections.Invoke($null,@($encodeCollections.Invoke($null,@($local,$pinned))))
    Assert-BrowserCheck ($viewWithPins.Pins.Contains(0) -and !$viewWithPins.Pins.Contains(1)) 'Guest pin markers remain independent on shared base ID rows'
    $local.Clear()
    $a=Add-TestPack 'template' 'version,3' 'kitchen-a'
    $anotherScene=[Activator]::CreateInstance($plugin.GetType('LevelBrowser.DiyLibrary+Kitchen'),$true)
    $anotherScene.GetType().GetField('Scene',$flags).SetValue($anotherScene,'new-first-scene')
    $a.GetType().GetField('Items',$flags).GetValue($a).Insert(0,$anotherScene)
    $m=[Activator]::CreateInstance($migrationType,$flags,$null,@($local,$pinned,$range),$null)
    Assert-BrowserCheck ($pinField.GetValue($a) -ceq $keyA -and !$range.Contains($keyA)) 'Reordering scenes and removing a sibling with the same base preserves selection'
    $local.Clear()
    $oldVersion=Add-TestPack 'stable' 'v1' 'common-scene'
    $newVersion=Add-TestPack 'stable' 'v2' 'common-scene'
    $m=[Activator]::CreateInstance($migrationType,$flags,$null,@($local,$pinned,$null),$null)
    Assert-BrowserCheck ($pinField.GetValue($oldVersion) -ceq $pinField.GetValue($newVersion)) 'Versions of one collection sharing a scene retain the same stable ID'
    $local.Clear()
    $fallback=Add-TestPack '' 'only-uid' 'scene'
    $m=[Activator]::CreateInstance($migrationType,$flags,$null,@($local,$pinned,$null),$null)
    Assert-BrowserCheck ($pinField.GetValue($fallback) -ceq $collectionKey.Invoke($null,@('only-uid'))) 'Map without a stable ID keeps its UID fallback'
    $local.Clear()
    [void](Add-TestPack 'base' 'version,1' 'scene')
    [void](Add-TestPack 'other' 'version,1' 'scene')
    $pinned.Clear()
    [void]$pinned.Add($old)
    $m=[Activator]::CreateInstance($migrationType,$flags,$null,@($local,$pinned,$null),$null)
    Assert-BrowserCheck (!$migratePins.Invoke($m,(,$pinned)) -and $pinned.Contains($old)) 'An ambiguous legacy ID is never guessed from matching names'
}
Test-DiyPreferenceUpgrade
$items = $entrySet.GetType().GetField('Items',$flags).GetValue($entrySet)
foreach ($name in @('Morning','Midnight')) {
    $item = [Activator]::CreateInstance($plugin.GetType('LevelBrowser.DiyLibrary+Kitchen'),$true)
    $item.GetType().GetField('Name',$flags).SetValue($item,$name)
    $items.Add($item)
}
$match = $entrySet.GetType().GetMethod('Matches',$flags)
$search = $entrySet.GetType().GetMethod('Search',$flags)
Assert-BrowserCheck ($match.Invoke($entrySet,@('chef')) -and $match.Invoke($entrySet,@('Cafe'))) 'DIY library matches author and pack'
Assert-BrowserCheck ($match.Invoke($entrySet,@('NIGHT'))) 'DIY library finds a non-cover kitchen'
Assert-BrowserCheck (!$match.Invoke($entrySet,@('absent'))) 'Hide nonmatching collections'
Assert-BrowserCheck ($search.Invoke($entrySet,@('night'))[0] -eq $items[1]) 'Filtered kitchen keeps its original identity'
Assert-BrowserCheck ($search.Invoke($entrySet,@('absent')).Count -eq 0) 'Empty kitchen search'
Assert-BrowserCheck ($search.Invoke($entrySet,@('CHEF')).Count -eq 2) 'Author match preserves whole collection'
Assert-BrowserCheck ($search.Invoke($entrySet,@('')).Count -eq 2) 'Clear restores all kitchens'
$zhPack = [string][char]0x732b
$zhLevel = [string][char]0x706b + [char]0x9505
$entrySet.GetType().GetField('Chinese',$flags).SetValue($entrySet,$zhPack)
$entrySet.GetType().GetField('English',$flags).SetValue($entrySet,'Cafe')
$items[1].GetType().GetField('OtherName',$flags).SetValue($items[1],$zhLevel)
$found = $search.Invoke($entrySet,@("  CHEF  $zhPack $zhLevel  "))
Assert-BrowserCheck ($found.Count -eq 1 -and $found[0] -eq $items[1]) 'Combine author, Chinese pack and alternate kitchen title'
Assert-BrowserCheck ($search.Invoke($entrySet,@("cafe $zhLevel NIGHT")).Count -eq 1) 'Search across both kitchen languages'
Assert-BrowserCheck (!$match.Invoke($entrySet,@('morning midnight'))) 'Terms must match the same kitchen'
Assert-BrowserCheck (!$match.Invoke($entrySet,@('huoguo')) -and !$match.Invoke($entrySet,@('hg'))) 'Match literal names only'
Assert-BrowserCheck ($search.Invoke($entrySet,@('')).Count -eq 2) 'Combined searches preserve the source collection'
$items[1].GetType().GetField('Key',$flags).SetValue($items[1],$k1)
$visibleSearch=$visibleSet.Invoke($visibility,@($entrySet,$false))
Assert-BrowserCheck (!$match.Invoke($visibleSearch,@('night')) -and $search.Invoke($visibleSearch,@($zhLevel)).Count -eq 0 -and
    $search.Invoke($visibleSearch,@('chef')).Count -eq 1 -and $search.Invoke($entrySet,@('night')).Count -eq 1) 'Hidden DIY kitchens are excluded before collecting bilingual search results'
[void]$available.Remove($entry)
Assert-BrowserCheck ($lookup.Invoke($null,@($order,$available,0)).Count -eq 2) 'Hide unloaded kitchens'
$available.Insert(0,$entry)
Assert-BrowserCheck ($lookup.Invoke($null,@($order,$available,0))[0] -eq $entry) 'Restore reinstalled kitchen after catalog reorder'
$remaining = [string[]]@('-1:1',$k1)
Assert-BrowserCheck ($lookup.Invoke($null,@($remaining,$available,2)).Count -eq 1) 'Removing a favorite leaves the other pack intact'

$nextRow = $wall.GetMethod('NextRowIndex',$flags)
Assert-BrowserCheck ($nextRow.Invoke($null,@(7,11,4)) -eq 10) 'Partial last row: rightmost column moves down to the last card'
Assert-BrowserCheck ($nextRow.Invoke($null,@(6,11,4)) -eq 10) 'Partial last row: occupied column moves straight down'
Assert-BrowserCheck ($nextRow.Invoke($null,@(5,9,4)) -eq 8 -and $nextRow.Invoke($null,@(7,9,4)) -eq 8) 'Single-card last row: every trailing column on the row above lands on the last card'
Assert-BrowserCheck ($nextRow.Invoke($null,@(8,11,4)) -eq -1 -and $nextRow.Invoke($null,@(10,11,4)) -eq -1) 'Last row cards do not move further down'
Assert-BrowserCheck ($nextRow.Invoke($null,@(4,8,4)) -eq -1 -and $nextRow.Invoke($null,@(3,8,4)) -eq 7) 'Full last row keeps normal column navigation'

$packType = $plugin.GetType('LevelBrowser.Pack',$true)
$isThrone = $packType.GetMethod('IsThroneRoom',$flags)
$sceneEntryType = $asm.GetType('SceneDirectoryData+SceneDirectoryEntry',$true)
$throneEntry = [Activator]::CreateInstance($sceneEntryType)
$throneEntry.UseKitchenLoadingScreen = $false
$throneEntry.HasScoreBoundaries = $false
$kitchenEntry = [Activator]::CreateInstance($sceneEntryType)
$kitchenEntry.UseKitchenLoadingScreen = $true
$kitchenEntry.HasScoreBoundaries = $true
Assert-BrowserCheck ($isThrone.Invoke($null,[object[]]@($throneEntry)) -and !$isThrone.Invoke($null,[object[]]@($kitchenEntry)) -and !$isThrone.Invoke($null,[object[]]@($null))) 'Identify Throne Rooms solely by non-kitchen, scoreless scene entries'

$seasonalKey = $packType.GetMethod('SeasonalBranchKey',$flags)
$formatSeasonal = $packType.GetMethod('FormatSeasonalLabel',$flags)
$expectedBranches = @{
    ([SceneDirectoryData+World]::DLC3_One)  = 'Text.Theme.Wonderland'
    ([SceneDirectoryData+World]::DLC4_One)  = 'Text.Theme.Lunar'
    ([SceneDirectoryData+World]::DLC9_One)  = 'Text.Theme.DLC09Theme01'
    ([SceneDirectoryData+World]::DLC10_One) = 'Text.Theme.Lunar2'
    ([SceneDirectoryData+World]::DLC11_One) = 'Text.Theme.Summer'
    ([SceneDirectoryData+World]::DLC13_One) = 'Text.Theme.MoonFestival'
}
foreach ($world in $expectedBranches.Keys) {
    Assert-BrowserCheck ($seasonalKey.Invoke($null,@($world)) -eq $expectedBranches[$world]) "Seasonal branch $world maps to native key $($expectedBranches[$world])"
}
Assert-BrowserCheck ($null -eq $seasonalKey.Invoke($null,@([SceneDirectoryData+World]::One))) 'Non-seasonal worlds keep bare level labels'
$mockLoc = [Func[string,string]]{ param($k) if ($k -eq 'Text.Theme.Wonderland') { '  Festive Feast  ' } else { '' } }
Assert-BrowserCheck ($formatSeasonal.Invoke($null,@([SceneDirectoryData+World]::DLC3_One,'1-1',$mockLoc)) -eq 'Festive Feast 1-1') 'Prefix seasonal level label with trimmed native theme name'
Assert-BrowserCheck ($formatSeasonal.Invoke($null,@([SceneDirectoryData+World]::DLC4_One,'1-1',$mockLoc)) -eq '1-1') 'Fall back to bare label if native theme lookup is empty'
Assert-BrowserCheck ($formatSeasonal.Invoke($null,@([SceneDirectoryData+World]::One,'1-1',$mockLoc)) -eq '1-1') 'Keep official campaign level label unchanged'

$resolveThrone = $levelType.GetMethod('ResolveThroneIndex',$flags)
$storyThrones = [int[]]@(45,46,47,48,49,50,51)
$noneUnlocked = [Func[int,bool]]{ param($i) $false }
$midUnlocked = [Func[int,bool]]{ param($i) $i -eq 45 -or $i -eq 46 -or $i -eq 48 }
$allUnlocked = [Func[int,bool]]{ param($i) $true }
Assert-BrowserCheck ($resolveThrone.Invoke($null,@($storyThrones,$noneUnlocked)) -eq 45) 'Throne Room falls back to the first entry when none is unlocked'
Assert-BrowserCheck ($resolveThrone.Invoke($null,@($storyThrones,$midUnlocked)) -eq 48) 'Throne Room resolves to the highest unlocked progress entry'
Assert-BrowserCheck ($resolveThrone.Invoke($null,@($storyThrones,$allUnlocked)) -eq 51) 'Throne Room resolves to the final entry when all are unlocked'

$insertIndex = $packType.GetMethod('ThroneInsertIndex',$flags)
$storyList = [Activator]::CreateInstance($insertIndex.GetParameters()[0].ParameterType)
Assert-BrowserCheck ($insertIndex.Invoke($null,[object[]]@(,$storyList)) -eq 0) 'Unified Throne Room entry is always placed first'

$throneCard = [Activator]::CreateInstance($levelType,$true)
$levelType.GetField('ThroneIndices',$flags).SetValue($throneCard,$storyThrones)
$canFav = $levelType.GetProperty('CanFavorite',$flags)
Assert-BrowserCheck (!$canFav.GetValue($throneCard,$null) -and $canFav.GetValue($level,$null)) 'Throne Rooms cannot be favorited while regular levels can'

$scoreType = $plugin.GetType('LevelBrowser.LevelScore',$true)
$hordePct = $scoreType.GetMethod('HordePercent',$flags)
Assert-BrowserCheck ($hordePct.Invoke($null,@(16384)) -eq 100 -and $hordePct.Invoke($null,@(8192)) -eq 50 -and $hordePct.Invoke($null,@(0)) -eq 0) 'Decode Horde unorm high scores (16384 -> 100%) to remaining health percentages'
$healthRec = $scoreType.GetMethod('HealthRecord',$flags).Invoke($null,@(100))
$encHealth = $scoreType.GetMethod('Encode',$flags).Invoke($healthRec,$null)
$decHealth = $scoreType.GetMethod('Decode',$flags).Invoke($null,@($encHealth))
Assert-BrowserCheck ($encHealth -eq 'h:100' -and $scoreType.GetField('Points',$flags).GetValue($decHealth) -eq '100%' -and $scoreType.GetField('Medals',$flags).GetValue($decHealth) -eq '') 'Horde health score encodes, decodes, and formats as percentage without stars'

$matchesRound = $browserType.GetMethod('MatchesRoundToken',$flags)
$tok = '-1:48|' + ('a' * 32)
Assert-BrowserCheck ($matchesRound.Invoke($null,@($tok,'-1:48')) -and !$matchesRound.Invoke($null,@($tok,'-1:45'))) 'Round token matches the actual resolved Throne Room index'

$keyBlockType = $plugin.GetType('LevelBrowser.SearchKeyBlock',$true)
$keyBlock = [Activator]::CreateInstance($keyBlockType,$true)
$suppressCode = $keyBlockType.GetMethod('Suppress',$flags,$null,@([UnityEngine.KeyCode],[bool],[int],[Func[UnityEngine.KeyCode,bool]],[Func[UnityEngine.KeyCode,bool]]),$null)
$suppressName = $keyBlockType.GetMethod('Suppress',$flags,$null,@([string],[bool],[int],[Func[UnityEngine.KeyCode,bool]],[Func[UnityEngine.KeyCode,bool]]),$null)
$resetKeys = $keyBlockType.GetMethod('Reset',$flags)
$heldSet = [System.Collections.Generic.HashSet[UnityEngine.KeyCode]]::new()
$upSet = [System.Collections.Generic.HashSet[UnityEngine.KeyCode]]::new()
$rawHeld = [Func[UnityEngine.KeyCode,bool]]{ param($k) $heldSet.Contains($k) }
$rawUp = [Func[UnityEngine.KeyCode,bool]]{ param($k) $upSet.Contains($k) }

Assert-BrowserCheck (!$suppressCode.Invoke($keyBlock,@([UnityEngine.KeyCode]::P,$false,1,$rawHeld,$rawUp))) 'Idle browser allows keyboard shortcuts'
Assert-BrowserCheck ($suppressCode.Invoke($keyBlock,@([UnityEngine.KeyCode]::P,$true,2,$rawHeld,$rawUp)) -and
    $suppressName.Invoke($keyBlock,@('p',$true,2,$rawHeld,$rawUp))) 'Active DIY search suppresses keyboard hotkeys by KeyCode and name'
Assert-BrowserCheck (!$suppressCode.Invoke($keyBlock,@([UnityEngine.KeyCode]::Mouse0,$true,2,$rawHeld,$rawUp)) -and
    !$suppressCode.Invoke($keyBlock,@([UnityEngine.KeyCode]::JoystickButton1,$true,2,$rawHeld,$rawUp)) -and
    !$suppressName.Invoke($keyBlock,@('mouse 0',$true,2,$rawHeld,$rawUp)) -and
    !$suppressName.Invoke($keyBlock,@('joystick button 1',$true,2,$rawHeld,$rawUp))) 'Active DIY search never suppresses mouse or gamepad buttons'

[void]$heldSet.Add([UnityEngine.KeyCode]::Return)
Assert-BrowserCheck ($suppressCode.Invoke($keyBlock,@([UnityEngine.KeyCode]::Return,$false,3,$rawHeld,$rawUp)) -and
    !$suppressCode.Invoke($keyBlock,@([UnityEngine.KeyCode]::DownArrow,$false,3,$rawHeld,$rawUp))) 'Exiting DIY search suppresses still-held Return without blocking navigation keys'
[void]$heldSet.Remove([UnityEngine.KeyCode]::Return)
Assert-BrowserCheck ($suppressCode.Invoke($keyBlock,@([UnityEngine.KeyCode]::Return,$false,4,$rawHeld,$rawUp))) 'Releasing Return stays suppressed on the release frame to drop orphan KeyUp'
Assert-BrowserCheck (!$suppressCode.Invoke($keyBlock,@([UnityEngine.KeyCode]::Return,$false,5,$rawHeld,$rawUp))) 'Return resumes normally on the frame after release'

Assert-BrowserCheck ($suppressCode.Invoke($keyBlock,@([UnityEngine.KeyCode]::Escape,$true,6,$rawHeld,$rawUp))) 'Re-entering DIY search blocks Escape again'
[void]$upSet.Add([UnityEngine.KeyCode]::Escape)
Assert-BrowserCheck ($suppressCode.Invoke($keyBlock,@([UnityEngine.KeyCode]::Escape,$false,7,$rawHeld,$rawUp))) 'Escape released on the first post-edit frame is suppressed for that frame'
[void]$upSet.Remove([UnityEngine.KeyCode]::Escape)
Assert-BrowserCheck (!$suppressCode.Invoke($keyBlock,@([UnityEngine.KeyCode]::Escape,$false,8,$rawHeld,$rawUp))) 'Escape resumes on the following frame'

[void]$heldSet.Add([UnityEngine.KeyCode]::P)
Assert-BrowserCheck ($suppressCode.Invoke($keyBlock,@([UnityEngine.KeyCode]::P,$true,9,$rawHeld,$rawUp))) 'Holding P while editing is suppressed'
Assert-BrowserCheck ($suppressCode.Invoke($keyBlock,@([UnityEngine.KeyCode]::P,$false,10,$rawHeld,$rawUp))) 'Holding P past edit end remains suppressed until released'
[void]$resetKeys.Invoke($keyBlock,$null)
Assert-BrowserCheck (!$suppressCode.Invoke($keyBlock,@([UnityEngine.KeyCode]::P,$false,11,$rawHeld,$rawUp))) 'Reset clears any lingering held search key blocks'

$keyCodeTargets = $browserType.GetNestedType('SuppressSearchKeyCodes',$flags).GetMethod('TargetMethods',$flags).Invoke($null,$null)
$keyNameTargets = $browserType.GetNestedType('SuppressSearchKeyNames',$flags).GetMethod('TargetMethods',$flags).Invoke($null,$null)
Assert-BrowserCheck (@($keyCodeTargets | Where-Object { $_ -ne $null }).Count -eq 3 -and
    @($keyNameTargets | Where-Object { $_ -ne $null }).Count -eq 3) 'Search key patches resolve all six UnityEngine.Input.GetKey* overloads'

$storyEntryType = $plugin.GetType('LevelBrowser.StoryEntry',$true)
$targetSibling = $storyEntryType.GetMethod('TargetSiblingIndex',$flags)
Assert-BrowserCheck ($targetSibling.Invoke($null,@(5,1)) -eq 1 -and
    $targetSibling.Invoke($null,@(1,2)) -eq 1 -and
    $targetSibling.Invoke($null,@(1,6)) -eq 5 -and
    $targetSibling.Invoke($null,@(5,6)) -eq 5 -and
    $targetSibling.Invoke($null,@(7,6)) -eq 6) 'StoryEntry sibling placement accounts for self-shift in both directions'

$cfgType = $plugin.GetType('LevelBrowser.ConfigSettings',$true)
$entryTextType = $cfgType.GetNestedType('EntryText',$flags)
$cfgRows = $cfgType.GetField('Rows',$flags).GetValue($null)
$wrapHint=$wall.GetMethod('WrapHint',$flags)
$fits=[Func[string,bool]]{param($line) $line.Length -le 38}
foreach ($desc in 'StoryEntryAtTopDesc','EarlyFourStarsDesc','InitialFocusDesc') {
    $jp=$cfgRows[[int][Enum]::Parse($entryTextType,$desc)][9]
    $lines=$wrapHint.Invoke($null,@($jp,$fits)).Split("`n")
    Assert-BrowserCheck ($lines.Count -gt 1 -and !($lines | Where-Object { $_.Length -gt 38 }) -and
        (($lines -join '') -replace ' ','') -ceq ($jp -replace ' ','')) "Japanese $desc wraps without dropping characters"
}
$cfgLocales = $cfgType.GetField('Locales',$flags).GetValue($null)
$entryTextCount = [int][Enum]::Parse($entryTextType,'Count')
$allCfgComplete = ($cfgRows.Length -eq $entryTextCount) -and ($cfgLocales.Length -eq 12)
if ($allCfgComplete) {
    foreach ($row in $cfgRows) {
        if ($row.Length -ne 12) { $allCfgComplete = $false; break }
        foreach ($cell in $row) {
            if ([string]::IsNullOrEmpty($cell) -or $cell.Trim().Length -eq 0) { $allCfgComplete = $false; break }
        }
        if (!$allCfgComplete) { break }
    }
}
Assert-BrowserCheck $allCfgComplete 'ConfigSettings translations cover all 12 languages with non-empty entries'

$hiddenTag = $cfgType.GetField('HiddenTag',$flags).GetValue($null)
Assert-BrowserCheck ($hiddenTag.Browsable -eq $false) 'Internal config entries are marked Browsable=false'

$entryFocusType = $browserType.GetNestedType('EntryFocus',$flags)
$formatFocus = $cfgType.GetMethod('FormatEntryFocus',$flags,$null,@([int],[object]),$null)
$parseFocus = $cfgType.GetMethod('ParseEntryFocus',$flags)
$focusRoundTrip = $true
foreach ($focusValue in [Enum]::GetValues($entryFocusType)) {
    if ($parseFocus.Invoke($null,@($focusValue.ToString())) -ne $focusValue) { $focusRoundTrip = $false; break }
    for ($lang = 0; $lang -lt 12; $lang++) {
        $label = $formatFocus.Invoke($null,@($lang,$focusValue))
        if ([string]::IsNullOrEmpty($label) -or ($parseFocus.Invoke($null,@($label)) -ne $focusValue)) {
            $focusRoundTrip = $false
            break
        }
    }
    if (!$focusRoundTrip) { break }
}
Assert-BrowserCheck $focusRoundTrip 'EntryFocus labels round-trip across all 12 languages and raw enum names'

$tempCfgPath = Join-Path ([IO.Path]::GetTempPath()) ("levelbrowser-check-" + [Guid]::NewGuid().ToString('N') + ".cfg")
try {
    $tempCfg = [BepInEx.Configuration.ConfigFile]::new($tempCfgPath, $false)
    $cfgObj = [Activator]::CreateInstance($cfgType,$flags,$null,@($null),$null)
    $bindMethod = $cfgType.GetMethod('Bind',$flags)
    $bindBool = $bindMethod.MakeGenericMethod([bool])
    $bindFocus = $bindMethod.MakeGenericMethod($entryFocusType)
    $groupBrowser = [Enum]::Parse($entryTextType,'GroupBrowser')
    $invokeBind = {
        param($method, $keyName, $defaultVal, $nameEnum, $descEnum, $order)
        $bindArgs = [object[]]::new(10)
        $bindArgs[0] = $tempCfg.PSObject.BaseObject
        $bindArgs[1] = 'Browser'
        $bindArgs[2] = $keyName
        $bindArgs[3] = $defaultVal
        $bindArgs[4] = $groupBrowser
        $bindArgs[5] = [Enum]::Parse($entryTextType,$nameEnum)
        $bindArgs[6] = [Enum]::Parse($entryTextType,$descEnum)
        $bindArgs[7] = $order
        $bindArgs[8] = $null
        $bindArgs[9] = $null
        return $method.Invoke($cfgObj,$bindArgs)
    }
    $focusEntry = & $invokeBind $bindFocus 'InitialFocus' ([Enum]::Parse($entryFocusType,'Official')) 'InitialFocusName' 'InitialFocusDesc' 40
    $topEntry = & $invokeBind $bindBool 'StoryEntryAtTop' $false 'StoryEntryAtTopName' 'StoryEntryAtTopDesc' 30
    $skipEntry = & $invokeBind $bindBool 'SkipExitConfirmation' $false 'SkipExitConfirmationName' 'SkipExitConfirmationDesc' 20
    $autoEntry = & $invokeBind $bindBool 'RandomAutoStart' $true 'RandomAutoStartName' 'RandomAutoStartDesc' 15
    $autoEntry.Value=$false
    $bindRange=$randomType.GetMethod('BindRange',$flags)
    $bindRange.Invoke($randomPool,(,$tempCfg.PSObject.BaseObject))
    $rangeEntry=$randomType.GetField('rangeConfig',$flags).GetValue($randomPool)
    Assert-BrowserCheck ($null -eq $selection.GetValue($randomPool) -and
        $rangeEntry.Description.Tags[0].Browsable -eq $false) 'Random range defaults to all DIY only and stays hidden in config managers'
    $mixedRange=[Activator]::CreateInstance($selection.PropertyType)
    foreach ($key in 'official:-1','official:2','diy:YWJjZA==') { [void]$mixedRange.Add($key) }
    $selection.SetValue($randomPool,$mixedRange)
    $tempCfg.Save()
    $reloaded=[BepInEx.Configuration.ConfigFile]::new($tempCfgPath,$false)
    $autoReloaded=$bindBool.Invoke($cfgObj,@($reloaded.PSObject.BaseObject,'Browser','RandomAutoStart',$true,$groupBrowser,
        [Enum]::Parse($entryTextType,'RandomAutoStartName'),[Enum]::Parse($entryTextType,'RandomAutoStartDesc'),15,$null,$null))
    Assert-BrowserCheck ($autoReloaded.Value -eq $false) 'Disabled random auto-start survives config reload'
    $loadedPool=[Activator]::CreateInstance($randomType,$true)
    $bindRange.Invoke($loadedPool,(,$reloaded.PSObject.BaseObject))
    Assert-BrowserCheck ($mixedRange.SetEquals($selection.GetValue($loadedPool))) 'Random range restores story, DLC and DIY keys from disk'
    $selection.SetValue($loadedPool,$null)
    $reloaded.Save()
    $resetCfg=[BepInEx.Configuration.ConfigFile]::new($tempCfgPath,$false)
    $bindRange.Invoke($loadedPool,(,$resetCfg.PSObject.BaseObject))
    Assert-BrowserCheck ($null -eq $selection.GetValue($loadedPool)) 'Random range reset survives restart and follows newly installed DIY sets'
    $starsEntry = & $invokeBind $bindBool 'EarlyFourStars' $false 'EarlyFourStarsName' 'EarlyFourStarsDesc' 10
    $translations = $cfgType.GetMethod('BuildModSettingsTranslations',$flags).Invoke($cfgObj,$null)
    $expectedKeys = @(
        'mod','group/Browser',
        'config/Browser/InitialFocus','config/Browser/InitialFocus/description',
        'config/Browser/StoryEntryAtTop','config/Browser/StoryEntryAtTop/description',
        'config/Browser/SkipExitConfirmation','config/Browser/SkipExitConfirmation/description',
        'config/Browser/RandomAutoStart','config/Browser/RandomAutoStart/description',
        'config/Browser/EarlyFourStars','config/Browser/EarlyFourStars/description'
    )
    $tableValid = ($translations.Count -eq 12) -and
        ($translations['en']['mod'] -eq 'Level Browser') -and
        ($translations['zh-CN']['mod'] -eq '厨房速选')
    if ($tableValid) {
        foreach ($locale in $cfgLocales) {
            if (!$translations.ContainsKey($locale)) { $tableValid = $false; break }
            $locMap = $translations[$locale]
            foreach ($k in $expectedKeys) {
                if (!$locMap.ContainsKey($k) -or [string]::IsNullOrEmpty($locMap[$k])) { $tableValid = $false; break }
            }
            if (!$tableValid) { break }
        }
    }
    Assert-BrowserCheck $tableValid 'OC2ModSettings translation dictionary exports all 12 locales and config keys with pure localized mod name'
    $syncLang = $cfgType.GetMethod('SyncLanguage',$flags,$null,@([int]),$null)
    [void]$syncLang.Invoke($cfgObj,@(8))
    $skipAttrs = $skipEntry.Description.Tags[0]
    Assert-BrowserCheck (($skipAttrs.DispName -eq '跳过退出确认') -and ($skipAttrs.Category -eq '选关器') -and ($skipEntry.Description.Description -like 'Exit the level browser*')) 'ConfigurationManagerAttributes localize in-memory labels while keeping English .cfg comments'
    $cfgObj.Dispose()
} finally {
    if (Test-Path $tempCfgPath) { Remove-Item $tempCfgPath -Force }
}
