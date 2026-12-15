using System;
using System.Reflection;
using GameModes;

namespace LevelBrowser
{
    // Experience owns the mode at ServerMessenger.LoadLevel, after DIYLevel
    // has reset GameSession.GameModeKind. Use the same control as its menu.
    internal sealed class DiyModes
    {
        readonly Func<bool> canChoose;
        readonly Func<Kind> selection;
        readonly Action cycle;
        const BindingFlags Members=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

        internal DiyModes(object plugin)
        {
            var control=plugin.GetType().GetField("Gameplay",Members)?.GetValue(plugin);
            if (control==null) return;
            var type=control.GetType();
            var get=type.GetProperty("Selection",Members)?.GetGetMethod(true);
            var allowed=type.GetMethod("CanChoose",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
            var next=type.GetMethod("Cycle",Members);
            if (get==null||allowed==null||next==null) return;
            canChoose=(Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>),allowed,false);
            selection=(Func<Kind>)Delegate.CreateDelegate(typeof(Func<Kind>),control,get,false);
            cycle=(Action)Delegate.CreateDelegate(typeof(Action),control,next,false);
        }

        internal bool Available => canChoose!=null&&selection!=null&&cycle!=null;
        internal bool CanChoose => Available&&canChoose();
        internal Kind Selection => selection();

        internal void Cycle()
        {
            if (CanChoose) cycle();
        }

        // FastInit may supply only lightweight metadata. When the full config
        // isn't loaded yet, Experience checks the real kitchen at dispatch.
        internal static bool AllowsVariants(object info,int players)
        {
            var type=info.GetType();
            var kind=type.GetField("levelType",Members)?.GetValue(info);
            if (kind!=null&&kind.ToString()!="Campaign") return false;
            var config=type.GetField("config_"+players+"p",Members)?.GetValue(info);
            if (config==null) return true;
            var scripted=config.GetType().GetField("scriptedRecipes",Members)?.GetValue(config) as Array;
            return scripted==null||scripted.Length==0;
        }
    }
}
