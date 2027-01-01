using System;
using System.Reflection;
using HarmonyLib;

namespace LevelBrowser
{
    // Both packs intercept DIYLevel's selection method. Older releases can
    // contain the same scenes and save classes without installing that hook.
    internal sealed class EmcPicker
    {
        internal readonly Assembly Assembly;
        readonly FieldInfo current;
        internal readonly bool Sunny;

        EmcPicker(Assembly assembly, FieldInfo current, bool sunny)
        {
            Assembly=assembly;
            this.current=current;
            Sunny=sunny;
        }

        internal object Current => current.GetValue(null);

        internal static EmcPicker Find(MethodInfo select,string scene)
        {
            if (select==null||string.IsNullOrEmpty(scene)) return null;
            var patches=Harmony.GetPatchInfo(select);
            if (patches==null) return null;
            foreach (var patch in patches.Prefixes)
            {
                var match=Match(patch.PatchMethod,scene);
                if (match!=null) return match;
            }
            return null;
        }

        internal static EmcPicker Match(MethodInfo method,string scene)
        {
            if (method?.Name!="SelectLevel") return null;
            var type=method.DeclaringType;
            bool sunny=type?.FullName=="EMC.IceCream.SunnyModMaps";
            if (!sunny&&type?.FullName!="EMC.Seafood.SeaJourney") return null;
            var assembly=type.Assembly;
            var stages=assembly.GetType(sunny?"EMC.IceCream.BayStage":"EMC.Seafood.SeaRecord");
            var menu=assembly.GetType(sunny?"EMC.IceCream.BaySaveMenu":"EMC.Seafood.SeaPicker");
            const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
            var stage=stages?.GetMethod(sunny?"FromScene":"StageOf",flags,null,new[]{typeof(string)},null);
            var current=menu?.GetField("current",flags);
            if (stage?.ReturnType!=typeof(int)||current==null) return null;
            if ((int)stage.Invoke(null,new object[]{scene})>0)
                return new EmcPicker(assembly,current,sunny);
            return null;
        }

    }

    public sealed partial class Browser
    {
        EmcPicker ExternalPicker(Level level) =>
            level?.Kitchen==null ? null : diyCatalog?.PickerFor(level.Kitchen);

        void OpenEmcPicker(EmcPicker picker,DiyLibrary.Kitchen kitchen)
        {
            var dlc=root.SearchAllForMenuOfType<FrontendDLCMenu>();
            if (!dlc||picker.Current!=null) throw new InvalidOperationException("EMC menu unavailable");
            if (picker.Sunny) InstallSunnyReturn(picker.Assembly);
            // Match IslandSession.ResumeDlc. The picker needs an active parent
            // until the slot is accepted, including on the frame it closes.
            if ((!dlc.isActiveAndEnabled||dlc.CurrentGamepadUser==null)&&
                !dlc.Show(root.CurrentGamepadUser,root,root.gameObject,false))
                throw new InvalidOperationException("DLC menu refused focus");
            diyCatalog.Launch(kitchen,root);
            var opened=picker.Current;
            if (opened==null)
            {
                Logger.LogWarning("[EMC] Selection declined for "+kitchen.Scene);
                return;
            }
            if (picker.Sunny&&sunnyReturn!=null) sunnyPicker=new WeakReference(opened);
            Logger.LogInfo("[EMC] Native picker opened for "+kitchen.Scene);
        }

        // Track the actual picker instance, not the scene. Cancelling and
        // selecting the same stage from the DLC carousel must keep its map.
        static WeakReference sunnyPicker;
        static bool sunnyTrip;
        static MethodInfo sunnyReturn;
        static Func<bool> tripActive;
        bool triedSunnyReturn;

        void InstallSunnyReturn(Assembly assembly)
        {
            if (triedSunnyReturn) return;
            triedSunnyReturn=true;
            try
            {
                var menu=assembly.GetType("EMC.IceCream.BaySaveMenu",true);
                var trip=assembly.GetType("EMC.IceCream.BayTrip",true);
                var session=assembly.GetType("EMC.IceCream.IslandSession",true);
                var leave=AccessTools.DeclaredMethod(session,"ReturnToMenu",Type.EmptyTypes);
                if (leave==null) return;
                tripActive=(Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>),AccessTools.PropertyGetter(trip,"Active"));
                hooks.Patch(AccessTools.DeclaredMethod(menu,"Accept",new[]{typeof(int),typeof(bool)}),
                    postfix:new HarmonyMethod(typeof(Browser),nameof(SunnyAccepted)));
                hooks.Patch(AccessTools.DeclaredMethod(trip,"Release",Type.EmptyTypes),
                    postfix:new HarmonyMethod(typeof(Browser),nameof(SunnyReleased)));
                hooks.Patch(AccessTools.DeclaredMethod(session,"BackToMap",Type.EmptyTypes),
                    prefix:new HarmonyMethod(typeof(Browser),nameof(BeforeSunnyMap)));
                sunnyReturn=leave;
            }
            catch (Exception e) { Logger.LogWarning("[EMC] Keeping native Sunny Bay return: "+e); }
        }

        static void SunnyAccepted(object __instance)
        {
            if (!ReferenceEquals(sunnyPicker?.Target,__instance)) return;
            sunnyTrip=tripActive();
        }

        static void SunnyReleased()
        {
            sunnyTrip=false;
            sunnyPicker=null;
        }

        static bool BeforeSunnyMap()
        {
            if (!sunnyTrip||sunnyReturn==null) return true;
            sunnyReturn.Invoke(null,null);
            return false;
        }
    }
}
