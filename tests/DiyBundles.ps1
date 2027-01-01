param($Plugin,$GameDir)
$ErrorActionPreference='Stop'
$flags=[Reflection.BindingFlags]'NonPublic,Public,Instance,Static'
$diy=$Plugin.GetType('LevelBrowser.DiyLibrary',$true)
$reader=$Plugin.GetType('LevelBrowser.DirectCoverReader',$true).GetMethod('ReadCover',$flags)
$bad=$reader.Invoke($null,@($Plugin.Location,'test_scene',$null))
Assert-BrowserCheck ($bad.GetType().GetField('Status',$flags).GetValue($bad).ToString() -eq 'Fallback') 'Non-UnityFS files fall back to the native preview'
if ($Plugin.GetReferencedAssemblies().Name -match 'DIYLevel') { throw 'Hard dependency on DIYLevel or FastInit' }
$block=$Plugin.GetType('LevelBrowser.DirectCoverReader+BlockReader',$true).GetMethod('DecodeLz4Into',$flags)
$literal=[byte[]]@(0x40,1,2,3,4)
$decoded=[byte[]]::new(4)
$block.Invoke($null,@($literal,5,$decoded,4))
Assert-BrowserCheck (($decoded -join ',') -eq '1,2,3,4') 'Read literal LZ4 cover table'
$repeat=[byte[]]@(0x20,1,2,2,0)
$decoded=[byte[]]::new(6)
$block.Invoke($null,@($repeat,5,$decoded,6))
Assert-BrowserCheck (($decoded -join ',') -eq '1,2,1,2,1,2') 'Decode overlapping LZ4 matches'
$badOffset=$false
try { $block.Invoke($null,@([byte[]]@(0,0,0),3,$decoded,6)) }
catch { $badOffset=$_.Exception.GetBaseException() -is [IO.IOException] }
Assert-BrowserCheck $badOffset 'Reject a zero LZ4 offset'
$path=Join-Path $GameDir 'BepInEx/plugins/OC2DIYLevel/OC2DIYLevel.dll'
if (!(Test-Path -LiteralPath $path)) { return }
$assembly=[Reflection.Assembly]::LoadFrom($path)
$ns='OC2DIYLevel.LevelSetBundles'
$manager=$assembly.GetType("$ns.DIYLevelAssetBundleManager")
if (!$manager) {
    $entry=$assembly.GetType('OC2DIYLevel.DIYLevelEntryUI',$true)
    Assert-BrowserCheck ($null -ne $entry.GetMethod('OnLevelSelected',$flags)) 'Legacy DIY picker entry point'
    return
}
$adapter=$Plugin.GetType('LevelBrowser.DiyBundles',$true)
$bridge=$adapter.GetConstructors($flags)[0].Invoke(@($manager))
$set=[Activator]::CreateInstance($assembly.GetType("$ns.LevelSetMetadata",$true))
$set.levelSetName='BrowserTest'
$set.uid=[guid]::NewGuid().ToString()
$set.baseUID=[guid]::NewGuid().ToString()
$item=[Activator]::CreateInstance($assembly.GetType("$ns.LevelMetadata",$true))
$item.sceneName='s_browser_test'
$item.levelName='Test'
$set.levelInfos=@($null,$item)
$group=$diy.GetMethod('ReadCollection',$flags).Invoke($null,@($set))
$items=$group.GetType().GetField('Items',$flags).GetValue($group)
Assert-BrowserCheck ($items.Count -eq 1 -and $items[0].GetType().GetField('Set',$flags).GetValue($items[0]) -eq $set) 'Read plain DIY metadata and retain the owning set'
$getPath=$adapter.GetMethod('SavePath',$flags)
$file=$getPath.Invoke($bridge,@($set,1,$false))
$legacy=$getPath.Invoke($bridge,@($set,1,$true))
Assert-BrowserCheck ($file.Contains($set.baseUID) -and $legacy.EndsWith('DIYLevel_SaveFile_1.save')) 'Native save path and fallback to the shared legacy slot'
foreach ($contract in @(
    @("$ns.DIYLevelAssetBundleManager",'get_levelSetInfos','get_IsInitialized','LoadWorldMapServer','LoadLevelServer'),
    @("$ns.LevelSetLoader",'Select','get_Current','Begin','get_Finished'),
    @("$ns.InfoBundle",'Load','get_Info','Dispose'),
    @('OC2DIYLevel.Networking.DIYLevelCommunication','BeginLevelSetCheck','EndLevelSetCheck','get_levelSetCheck'),
    @('OC2DIYLevel.Extension.ServerMessengerPublicizer','SetupCoopSession')
)) {
    $type=$assembly.GetType($contract[0],$true)
    foreach ($name in $contract[1..($contract.Length-1)]) {
        Assert-BrowserCheck ($null -ne $type.GetMethod($name)) "Native $($type.Name).$name"
    }
}
$module=[Mono.Cecil.ModuleDefinition]::ReadModule($path)
try {
    $picker=$module.GetType('OC2DIYLevel.Patch').Methods | Where-Object Name -eq 'SaveSlotElement_ServerLoadCampaign_Patch'
    $target=$adapter.GetProperty('WorldMap',$flags).GetValue($bridge,$null)
    $calls=@($picker.Body.Instructions | Where-Object {
        $_.OpCode.Name -eq 'call' -and $_.Operand.Name -eq $target.Name -and
        $_.Operand.DeclaringType.FullName -eq $target.DeclaringType.FullName
    })
    Assert-BrowserCheck ($calls.Count -eq 1) 'The installed DIYLevel picker calls the intercepted world map method once'
} finally { $module.Dispose() }
