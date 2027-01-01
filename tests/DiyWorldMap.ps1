param([Reflection.Assembly]$Plugin)
$ErrorActionPreference='Stop'
$flags=[Reflection.BindingFlags]'NonPublic,Public,Static'
Add-Type -TypeDefinition @'
using System;
using System.Runtime.CompilerServices;
public static class MapFixture {
    public static string Log;
    public static object Set;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Campaign() { Log+="game "; }
    public static bool NativePicker() { WorldMap(Set); Log+="ready "; return false; }
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void WorldMap(object set) { Log+="map "; }
    public static void Kitchen() { Log+="kitchen "; }
}
'@
$native=[HarmonyLib.Harmony]::new('test.native')
$hooks=[HarmonyLib.Harmony]::new('test.browser.map')
$campaign=[MapFixture].GetMethod('Campaign')
try {
    [void]$native.Patch($campaign,[HarmonyLib.HarmonyMethod]::new([MapFixture].GetMethod('NativePicker')),$null,$null,$null)
    $gate=$Plugin.GetType('LevelBrowser.DiyWorldMap',$true)
    $arm=$gate.GetMethod('Arm',$flags)
    $cancel=$gate.GetMethod('Clear',$flags)
    $map=[MapFixture].GetMethod('WorldMap')
    $dispatch=[Delegate]::CreateDelegate([Action],[MapFixture].GetMethod('Kitchen'))
    $set=[object]::new()
    [MapFixture]::Set=$set
    $arm.Invoke($null,@($hooks,$map,$set,$dispatch))
    $campaign.Invoke($null,@())
    Assert-BrowserCheck ([MapFixture]::Log -ceq 'kitchen ready ') 'Only the kitchen loads and the native picker still finishes'
    [MapFixture]::Log=''
    $campaign.Invoke($null,@())
    Assert-BrowserCheck ([MapFixture]::Log -ceq 'map ready ') 'The next native launch keeps its world map'
    [MapFixture]::Log=''
    $arm.Invoke($null,@($hooks,$map,$set,$dispatch))
    [MapFixture]::Set=[object]::new()
    $campaign.Invoke($null,@())
    Assert-BrowserCheck ([MapFixture]::Log -ceq 'map ready ') 'Unrelated sets keep their map'
    $cancel.Invoke($null,@())
    [MapFixture]::Set=$set
    [MapFixture]::Log=''
    $campaign.Invoke($null,@())
    Assert-BrowserCheck ([MapFixture]::Log -ceq 'map ready ') 'Cancelled picker leaves no kitchen override'
} finally {
    $hooks.UnpatchSelf()
    $native.UnpatchSelf()
}
