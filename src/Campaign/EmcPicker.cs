using System;
using System.Reflection;
using HarmonyLib;

namespace LevelBrowser
{
    // Keep the DIYLevel entry point and all its other patches (including
    // FastInit's failure gate). Only the two EMC picker prefixes opt out
    // while this thread dispatches the browser's selected scene.
    internal static class EmcPicker
    {
        [ThreadStatic] static string browserScene;

        internal static void Select(Harmony hooks,MethodInfo select,string scene)
        {
            var patches=Harmony.GetPatchInfo(select);
            if (patches!=null)
            {
                foreach (var patch in patches.Prefixes)
                {
                    var method=patch.PatchMethod;
                    if (method?.Name!="SelectLevel"||method.ReturnType!=typeof(bool)) continue;
                    var owner=method.DeclaringType?.FullName;
                    if (owner!="EMC.IceCream.SunnyModMaps"&&owner!="EMC.Seafood.SeaJourney") continue;
                    var args=method.GetParameters();
                    if (args.Length!=1||args[0].ParameterType!=typeof(string)) continue;
                    if (Harmony.GetPatchInfo(method)?.Owners.Contains(hooks.Id)==true) continue;
                    hooks.Patch(method,prefix:new HarmonyMethod(typeof(EmcPicker),nameof(BeforePicker)));
                }
            }

            var previous=browserScene;
            browserScene=scene;
            try { select.Invoke(null,new object[]{scene}); }
            finally { browserScene=previous; }
        }

        static bool BeforePicker(string __0,ref bool __result)
        {
            if (browserScene==null||browserScene!=__0) return true;
            // The intercepted method is itself a bool prefix. Returning true
            // from it lets DIYLevel open its standard DLC 15 dialog.
            __result=true;
            return false;
        }
    }
}
