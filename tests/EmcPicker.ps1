# Exercise Harmony's nested prefix behavior without loading a game or EMC plugin.
param([Reflection.Assembly]$Plugin)
$ErrorActionPreference='Stop'
$dispatch=$Plugin.GetType('LevelBrowser.EmcPicker',$true).GetMethod('Select',[Reflection.BindingFlags]'Static,NonPublic')
Add-Type -TypeDefinition @'
using System;
using System.Runtime.CompilerServices;
public static class PickerFixture {
    public static string Output;
    public static bool Block;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Select(string scene) { if (scene=="fail") throw new InvalidOperationException(); Output="DIY"; }
    public static bool Guard() { if (Block) Output="blocked"; return !Block; }
}
namespace EMC.IceCream {
    public static class SunnyModMaps {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool SelectLevel(string __0) { if (__0!="bay") return true; PickerFixture.Output="Sunny"; return false; }
    }
}
namespace EMC.Seafood {
    public static class SeaJourney {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool SelectLevel(string __0) { if (__0!="sea") return true; PickerFixture.Output="Seafood"; return false; }
    }
}
'@
$packs=[HarmonyLib.Harmony]::new('test.packs')
$hooks=[HarmonyLib.Harmony]::new('test.browser')
$select=[PickerFixture].GetMethod('Select')
try {
    foreach ($method in @([PickerFixture].GetMethod('Guard'),
            [EMC.IceCream.SunnyModMaps].GetMethod('SelectLevel'),
            [EMC.Seafood.SeaJourney].GetMethod('SelectLevel'))) {
        [void]$packs.Patch($select,[HarmonyLib.HarmonyMethod]::new($method),$null,$null,$null)
    }
    $expected=@{bay='Sunny';sea='Seafood';other='DIY'}
    foreach ($scene in @('bay','sea','other','bay')) {
        [PickerFixture]::Output=''
        $dispatch.Invoke($null,@($hooks,$select,$scene))
        Assert-BrowserCheck ([PickerFixture]::Output -eq 'DIY') "Browser uses DIYLevel picker for $scene"
        [PickerFixture]::Output=''
        $select.Invoke($null,@($scene))
        Assert-BrowserCheck ([PickerFixture]::Output -eq $expected[$scene]) "Native menu keeps its picker for $scene"
    }
    [PickerFixture]::Block=$true
    $dispatch.Invoke($null,@($hooks,$select,'sea'))
    Assert-BrowserCheck ([PickerFixture]::Output -eq 'blocked') 'Other DIYLevel selection guards still run'
    [PickerFixture]::Block=$false
    $failed=$false
    try { $dispatch.Invoke($null,@($hooks,$select,'fail')) } catch { $failed=$true }
    $scope=$dispatch.DeclaringType.GetField('browserScene',[Reflection.BindingFlags]'Static,NonPublic')
    Assert-BrowserCheck ($failed -and $null -eq $scope.GetValue($null)) 'A failed launch clears the picker override'
}
finally {
    $hooks.UnpatchSelf()
    $packs.UnpatchSelf()
}
