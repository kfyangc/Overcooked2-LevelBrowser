param([string]$GameDir = 'D:/Games/Steam Games/steamapps/common/Overcooked! 2')
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameDir 'Overcooked2_Data/Managed'
foreach ($name in @('UnityEngine.CoreModule','UnityEngine','UnityEngine.UI','Assembly-CSharp-firstpass','Assembly-CSharp')) {
    $asm = [Reflection.Assembly]::LoadFrom("$managed/$name.dll")
}
$plugin = [Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot/../bin/Release/LevelBrowser.dll"))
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
    Assert-BrowserCheck (!($browser.Methods | Where-Object Name -eq 'Draw')) 'No legacy browser renderer'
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

foreach ($spec in @('T17Button.SetEventSystem','T17Button.OnSelect','T17Button.OnDeselect',
        'T17Button.OnSubmit','T17Text.SetNonLocalizedText',
        'FrontendRootMenu.Show','SelectSaveDialog.Hide','SaveSlotElement.OnSlotClicked',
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
foreach ($pair in @('SaveSlotElement:m_bTriggeredLoad','T17FrontendFlow:m_CoopGameSessionPrefabs',
        'Team17.Online.SteamOnlineMultiplayerSessionCoordinator:m_lobbyId',
        'ConnectionStatus:m_iOnlineMultiplayerSessionCoordinator')) {
    $name,$field = $pair.Split(':')
    Assert-BrowserCheck ($null -ne $asm.GetType($name).GetField($field,$flags)) $pair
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
Assert-BrowserCheck (!(Test-BrowserLevel 1)) 'Unpurchased star gate'
$data.Levels[1].Purchased = $true
Assert-BrowserCheck (Test-BrowserLevel 1) 'Purchased and prerequisite complete'
$data.Levels[1].Completed = $true
Assert-BrowserCheck (!(Test-BrowserLevel 2)) 'Hidden objective missing'
$data.Levels[1].ObjectivesCompleted = $true
Assert-BrowserCheck (Test-BrowserLevel 2) 'Hidden objective complete'
Assert-BrowserCheck (!(Test-BrowserLevel 3)) 'Self dependency'
$data.Levels[3].Completed = $true
Assert-BrowserCheck (Test-BrowserLevel 3) 'Replay completed level'
$translations = $plugin.GetType('Words').GetField('Rows',$flags).GetValue($null)
foreach ($row in $translations) {
    if ($row.Count -ne 12 -or $row -contains '') { throw 'Incomplete translations' }
}
Assert-BrowserCheck ($translations.Count -ge 13) 'Language table'
$navigation = $plugin.GetType('LevelBrowser.ListNavigation')
$pointer = $navigation.GetMethod('PointerChanged',$flags)
Assert-BrowserCheck (!$pointer.Invoke($null,@($false,$false,[single]0))) 'Stationary pointer leaves controller focus alone'
Assert-BrowserCheck ($pointer.Invoke($null,@($true,$false,[single]0))) 'Hover without clicking'
Assert-BrowserCheck ($pointer.Invoke($null,@($false,$true,[single]0))) 'Click without prior mouse motion'
Assert-BrowserCheck ($pointer.Invoke($null,@($false,$false,[single]-1))) 'Wheel updates hovered row'
function Test-BrowserPosition($Count,$Scroll,$Target,$First,$Selected,$ExpectedTop,$ExpectedIndex) {
    $values = [object[]]@($Count,8,$Scroll,$Target,$First,$Selected)
    $navigation.GetMethod('Position',$flags).Invoke($null,$values)
    Assert-BrowserCheck ($values[4] -eq $ExpectedTop -and $values[5] -eq $ExpectedIndex) "List top $ExpectedTop selection $ExpectedIndex"
}
Test-BrowserPosition 42 $false 8 0 7 1 8
Test-BrowserPosition 42 $false 6 7 7 6 6
Test-BrowserPosition 42 $true 50 0 2 34 34
Test-BrowserPosition 42 $true 0 32 38 0 7
Test-BrowserPosition 3 $true 1 0 2 0 2
Test-BrowserPosition 0 $false 1 1 1 0 0
