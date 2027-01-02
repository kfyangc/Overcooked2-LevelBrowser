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
$readIds=$adapter.GetMethod('TryReadIds',$flags)
$set=[Activator]::CreateInstance($assembly.GetType("$ns.LevelSetMetadata",$true))
$set.levelSetName='BrowserTest'
$base=[guid]::NewGuid()
$id=[guid]::NewGuid()
foreach ($key in 'uid','baseUID') {
    foreach ($invalid in @($null,'','bad-uid')) {
        $set.uid=$id.ToString()
        $set.baseUID=$base.ToString()
        $set.$key=$invalid
        Assert-BrowserCheck (!$readIds.Invoke($null,@($set,$null,$null))) "Reject absent or malformed $key before native selection"
    }
}
$set.uid=$id.ToString()
$set.baseUID=$base.ToString()
$pair=[object[]]@($set,$null,$null)
Assert-BrowserCheck ($readIds.Invoke($null,$pair) -and $pair[1] -eq $id -and $pair[2] -eq $base) 'Preserve both exported IDs for the native set check'
$check=$Plugin.GetType('LevelBrowser.Browser',$true).GetMethod('CheckDiyCollection',$flags)
$bundles=$diy.GetProperty('Bundles',$flags)
$previous=$bundles.GetValue($null,$null)
$item=[Activator]::CreateInstance($assembly.GetType("$ns.LevelMetadata",$true))
$item.sceneName='s_browser_test'
$item.levelName='Test'
$set.levelInfos=@($null,$item)
$group=$diy.GetMethod('ReadCollection',$flags).Invoke($null,@($set,$null,'catalog'))
$items=$group.GetType().GetField('Items',$flags).GetValue($group)
Assert-BrowserCheck ($items.Count -eq 1 -and $items[0].GetType().GetField('Set',$flags).GetValue($items[0]) -eq $set) 'Read plain DIY metadata and retain the owning set'
try {
    $bundles.SetValue($null,$bridge,$null)
    $browser=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($check.DeclaringType)
    foreach ($key in 'uid','baseUID') {
        $original=$set.$key
        $set.$key=''
        foreach ($remote in 0,1) {
            $report=$check.Invoke($browser,@($group,$remote,'s_browser_test'))
            Assert-BrowserCheck ($report.GetType().GetField('Blocked',$flags).GetValue($report)) "No local or multiplayer exception for missing $key with $remote guests"
        }
        $set.$key=$original
    }
    $report=$check.Invoke($browser,@($group,0,'s_browser_test'))
    Assert-BrowserCheck (!$report.GetType().GetField('Blocked',$flags).GetValue($report)) 'Valid native set remains available locally'

    # A legacy host supplies no set until the kitchen loads. The native picker
    # reports NotExist for every slot, including ones with local progress.
    $browserType=$browser.GetType()
    $planField=$browserType.GetField('plan',$flags)
    $plan=[Activator]::CreateInstance($planField.FieldType,$true)
    $planField.SetValue($browser,$plan)
    $guestAuto=$browserType.GetField('guestAuto',$flags)
    $verify=$browserType.GetMethod('SlotUnchanged',$flags)
    $approve=$plan.GetType().GetMethod('ApproveDiy',$flags)
    $approve.Invoke($plan,@(1,'setA',$false))
    Assert-BrowserCheck (!$verify.Invoke($browser,@(15,1,$true,$true))) 'Missing set cannot authorize a host launch'
    $guestAuto.SetValue($browser,$true)
    Assert-BrowserCheck ($verify.Invoke($browser,@(15,1,$true,$true))) 'Legacy host guest submits the approved slot even for an existing save'
    Assert-BrowserCheck (!$verify.Invoke($browser,@(15,0,$true,$true))) 'No automatic substitution of a different DIY slot'
    Assert-BrowserCheck (!$verify.Invoke($browser,@(15,1,$false,$true))) 'Only the native no-preview placeholder can defer loading'
    foreach ($slot in 0..2) {
        Assert-BrowserCheck ($verify.Invoke($browser,@(15,$slot,$true,$false))) "Legacy host guest can manually choose slot $slot"
    }
    Assert-BrowserCheck (!$verify.Invoke($browser,@(15,-1,$true,$false))) 'Do not treat no-save as a deferred DIY slot'
    $plan.GetType().GetMethod('Leave',$flags).Invoke($plan,@())
    Assert-BrowserCheck (!$verify.Invoke($browser,@(15,1,$true,$true))) 'Remembered slot without consent cannot be submitted to a legacy host'
    $selected=$manager.GetField('selectedLevelSet',$flags)
    $previousSet=$selected.GetValue($null)
    try {
        $selected.SetValue($null,$set)
        $target=$adapter.GetMethod('SavePath',$flags).Invoke($bridge,@($set,1))
        $source=$adapter.GetMethod('ReadPath',$flags).Invoke($bridge,@($set,1))
        $empty=![IO.File]::Exists($source)
        $approve.Invoke($plan,@(1,$target,$empty))
        Assert-BrowserCheck ($verify.Invoke($browser,@(15,1,$empty,$true))) 'Known set accepts an unchanged file'
        $approve.Invoke($plan,@(1,$target,(!$empty)))
        Assert-BrowserCheck (!$verify.Invoke($browser,@(15,1,(!$empty),$true))) 'Known set still checks disk even for a confirmed guest slot'
    } finally {
        $selected.SetValue($null,$previousSet)
    }
} finally {
    $bundles.SetValue($null,$previous,$null)
}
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
