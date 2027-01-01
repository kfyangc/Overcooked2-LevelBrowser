using System;
using System.Reflection;
using HarmonyLib;

namespace LevelBrowser
{
    // HarmonyX runs DIYLevel's ServerLoadCampaign prefix even if another
    // prefix skips the original. Intercept its map call, preserving the rest
    // of the native picker (waiting dialog and triggered-load flag).
    internal static class DiyWorldMap
    {
        static object selected;
        static Action launch;

        internal static void Arm(Harmony hooks,MethodInfo map,object set,Action kitchen)
        {
            if (Harmony.GetPatchInfo(map)?.Owners.Contains(hooks.Id)!=true)
                hooks.Patch(map,prefix:new HarmonyMethod(typeof(DiyWorldMap),nameof(BeforeMap)));
            selected=set;
            launch=kitchen;
        }

        internal static void Clear()
        {
            selected=null;
            launch=null;
        }

        static bool BeforeMap(object __0)
        {
            if (launch==null || !ReferenceEquals(selected,__0)) return true;
            var kitchen=launch;
            Clear();
            kitchen();
            return false;
        }
    }
}
