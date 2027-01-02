param($Plugin,$GameDir)
$ErrorActionPreference='Stop'
$flags=[Reflection.BindingFlags]'NonPublic,Public,Instance,Static'
$diy=$Plugin.GetType('LevelBrowser.DiyLibrary',$true)
$reader=$Plugin.GetType('LevelBrowser.DirectCoverReader',$true).GetMethod('ReadCover',$flags)
$fixture=[IO.Directory]::CreateDirectory([IO.Path]::Combine([IO.Path]::GetTempPath(),[guid]::NewGuid().ToString('N')))
try {
    $info=[IO.Path]::Combine($fixture.FullName,'info_test')
    [IO.File]::WriteAllText("$info.manifest",'ignore')
    [IO.File]::WriteAllText("$info.meta",'ignore')
    $missing=$reader.Invoke($null,@($fixture.FullName,'test_scene',$null))
    $reason=$missing.GetType().GetField('FallbackReason',$flags)
    Assert-BrowserCheck ($reason.GetValue($missing) -eq 'missing path or scene') 'Ignore manifest and meta files when resolving info bundles'
    [IO.File]::WriteAllBytes($info,[byte[]]@(65,0))
    $bad=$reader.Invoke($null,@($fixture.FullName,'test_scene',$null))
    Assert-BrowserCheck ($reason.GetValue($bad) -like '*Unsupported UnityFS header*') 'Locate the info bundle without metadata.json or a resident sprite'
    # The UI must enqueue a cover even when the catalog has no screenshot,
    # metadata object, or loaded DIYLevel plugin.
    $covers=$diy.GetField('Covers',$flags).GetValue($null)
    $kitchenType=$diy.GetNestedType('Kitchen',$flags)
    $kitchen=[Activator]::CreateInstance($kitchenType,$true)
    $kitchenType.GetField('Folder',$flags).SetValue($kitchen,$fixture.FullName)
    $kitchenType.GetField('Scene',$flags).SetValue($kitchen,'test_scene')
    $kitchenType.GetField('CoverKey',$flags).SetValue($kitchen,'test_cover')
    $request=$covers.GetType().GetMethod('Request',$flags)
    $request.Invoke($covers,@($kitchen,1))
    $request.Invoke($covers,@($kitchen,1))
    $reads=$covers.GetType().GetField('reads',$flags).GetValue($covers)
    Assert-BrowserCheck ($reads.Count -eq 1) 'Collection and kitchen cards share one background cover request'
    $data=$reads[0].GetType().GetField('Data',$flags)
    $timer=[Diagnostics.Stopwatch]::StartNew()
    while (!$data.GetValue($reads[0]) -and $timer.ElapsedMilliseconds -lt 5000) { Start-Sleep -Milliseconds 10 }
    Assert-BrowserCheck ($reason.GetValue($data.GetValue($reads[0])) -like '*Unsupported UnityFS header*') 'Background worker reads the info file with only a folder and scene'
    $covers.GetType().GetMethod('CancelReads',$flags).Invoke($covers,@())
    $metadata=$Plugin.GetType('LevelBrowser.DiyMetadata',$true)
    $read=$metadata.GetMethod('Read',$flags)
    $metadataPath=[IO.Path]::Combine($fixture.FullName,'metadata.json')
    $sample=@{metadataVersion=1;infoBundleName='info_test';infoBundleSize=2;
        infoBundleLastWriteTime=[IO.File]::GetLastWriteTimeUtc($info).Ticks
        levelInfosJson=@('{"levelName":"One","sceneName":"s_first"}')}
    function Read-CatalogFixture {
        [IO.File]::WriteAllText($metadataPath,($sample | ConvertTo-Json -Compress))
        $read.Invoke($null,@($metadataPath,$fixture.FullName))
    }
    $valid=Read-CatalogFixture
    Assert-BrowserCheck ($metadata.GetField('Levels',$flags).GetValue($valid)[0].sceneName -eq 's_first') 'Read v1 metadata with a nested level JSON string'
    foreach ($key in 'metadataVersion','infoBundleName','infoBundleSize','infoBundleLastWriteTime') {
        $old=$sample[$key]
        if ($key -eq 'infoBundleName') { $sample[$key]='info_other' } else { $sample[$key]++ }
        Assert-BrowserCheck ($null -eq (Read-CatalogFixture)) "Reject stale metadata for $key"
        $sample[$key]=$old
    }
    $sample.Remove('metadataVersion')
    Assert-BrowserCheck ($null -eq (Read-CatalogFixture)) 'Missing metadata version must trigger regeneration'
} finally {
    if ($metadataPath) { [IO.File]::Delete($metadataPath) }
    foreach ($file in $info,"$info.manifest","$info.meta") { [IO.File]::Delete($file) }
    $fixture.Delete()
}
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
$parseUid=$adapter.GetMethod('ParseUid',$flags)
foreach ($invalid in @($null,'','bad-uid',[guid]::Empty.ToString())) {
    Assert-BrowserCheck ($parseUid.Invoke($null,@($invalid)) -eq [guid]::Empty) 'Missing and malformed map IDs do not throw'
}
$set=[Activator]::CreateInstance($assembly.GetType("$ns.LevelSetMetadata",$true))
$set.levelSetName='BrowserTest'
$localOnly=$adapter.GetMethod('LocalOnly',$flags)
Assert-BrowserCheck (!$localOnly.Invoke($null,@($set,0)) -and $localOnly.Invoke($null,@($set,1))) 'An unidentified map works locally and is blocked with guests'
$set.uid=[guid]::NewGuid().ToString()
Assert-BrowserCheck (!$localOnly.Invoke($null,@($set,1))) 'A valid UID can be checked even when the template ID is absent'
$set.baseUID=[guid]::NewGuid().ToString()
$item=[Activator]::CreateInstance($assembly.GetType("$ns.LevelMetadata",$true))
$item.sceneName='s_browser_test'
$item.levelName='Test'
$set.levelInfos=@($null,$item)
$group=$diy.GetMethod('ReadCollection',$flags).Invoke($null,@($set,$null,'catalog'))
$items=$group.GetType().GetField('Items',$flags).GetValue($group)
Assert-BrowserCheck ($items.Count -eq 1 -and $items[0].GetType().GetField('Set',$flags).GetValue($items[0]) -eq $set) 'Read plain DIY metadata and retain the owning set'
$getPath=$adapter.GetMethod('SavePath',$flags)
$file=$getPath.Invoke($bridge,@($set,1))
$legacy=$adapter.GetMethod('ReadPath',$flags).Invoke($bridge,@($set,1))
Assert-BrowserCheck ($file.Contains($set.baseUID) -and $legacy.EndsWith('DIYLevel_SaveFile_1.save')) 'Native save path and fallback to the shared legacy slot'
foreach ($contract in @(
    @("$ns.DIYLevelAssetBundleManager",'get_levelSetInfos','get_IsInitialized','LoadWorldMapServer','LoadLevelServer'),
    @("$ns.LevelSetLoader",'Select','get_Current','Begin','get_Finished'),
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
