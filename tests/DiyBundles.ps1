param($Plugin,$GameDir)
$ErrorActionPreference='Stop'
$flags=[Reflection.BindingFlags]'NonPublic,Public,Instance,Static'
$diy=$Plugin.GetType('LevelBrowser.DiyLibrary',$true)
$native=$diy.GetMethod('UsesNativeBundles',$flags)
foreach ($version in '0.10.0','0.11.1','0.12.0','0.13.1','1.0.0') {
    Assert-BrowserCheck ($native.Invoke($null,@($version)) -eq ([version]$version -ge [version]'0.12')) "FastInit display for DIYLevel $version"
}
if ($Plugin.GetReferencedAssemblies().Name -match 'DIYLevel') { throw 'Hard dependency on DIYLevel or FastInit' }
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
    @("$ns.DIYLevelAssetBundleManager",'get_levelSetInfos','get_IsInitialized','LoadLevelServer'),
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
