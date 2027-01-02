using System;
using System.Collections;

namespace LevelBrowser
{
    // DIYLevel 0.12 exposes metadata until the chosen set is loaded.
    internal sealed class DiyBundles
    {
        readonly Type manager, network, loader;
        internal readonly Type SaveManager;

        internal DiyBundles(Type manager)
        {
            this.manager=manager;
            var assembly=manager.Assembly;
            network=assembly.GetType("OC2DIYLevel.Networking.DIYLevelCommunication",true);
            loader=assembly.GetType("OC2DIYLevel.LevelSetBundles.LevelSetLoader",true);
            SaveManager=assembly.GetType("OC2DIYLevel.LevelSetBundles.DIYLevelSaveManager",true);
        }

        static object Get(Type type,string name) => type.GetProperty(name).GetValue(null,null);
        static object Field(object obj,string name) => obj.GetType().GetField(name).GetValue(obj);
        internal System.Reflection.MethodInfo WorldMap => manager.GetMethod("LoadWorldMapServer");
        internal bool Ready => (bool)Get(manager,"IsInitialized");
        internal IList Catalog => (IList)Get(manager,"levelSetInfos");
        internal object SessionSet => manager.GetField("sessionLevelSet").GetValue(null);
        internal object Selected
        {
            get => manager.GetField("selectedLevelSet").GetValue(null);
            private set => manager.GetField("selectedLevelSet").SetValue(null,value);
        }

        internal string SavePath(object set,int slot) =>
            (string)SaveManager.GetMethod("GetFileAddress").Invoke(null,new object[]{set,slot});

        internal string ReadPath(object set,int slot)
        {
            string file=SavePath(set,slot);
            return set!=null && Slots.FileMissing(file) ? SavePath(null,slot) : file;
        }

        // The native request also selects the matching set on each guest before
        // the game sends its save RPC. Keep the check alive through the picker.
        object Check => Get(network,"levelSetCheck");
        Action owner;
        internal bool Checking => owner!=null;
        internal bool Accepted { get; private set; }

        // Mirror DIYLevelEntryUI.RunLevelSetCheck for both solo and online play.
        // The editor derives uid from baseUID and version. Use the exported pair unchanged.
        internal static bool TryReadIds(object set,out Guid uid,out Guid baseUid)
        {
            uid=baseUid=Guid.Empty;
            string id=(string)Field(set,"uid"), template=(string)Field(set,"baseUID");
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(template)) return false;
            try
            {
                uid=new Guid(id);
                baseUid=new Guid(template);
                return true;
            }
            catch (FormatException) { return false; }
            catch (OverflowException) { return false; }
        }

        internal void BeginCheck(object set)
        {
            if (Check!=null) throw new InvalidOperationException("DIYLevel check already active");
            Accepted=false;
            if (!TryReadIds(set,out var uid,out var baseUid))
                throw new InvalidOperationException("Invalid DIYLevel uid or baseUID");
            Selected=set;
            owner=()=>owner=null;
            Func<bool> complete=()=>
            {
                Accepted=(bool)GetInstance(Check,"AllInstalled");
                return Accepted;
            };
            try
            {
                network.GetMethod("BeginLevelSetCheck").Invoke(null,new object[]{uid,baseUid,complete,owner});
                if (Check==null) owner=null;
            }
            catch
            {
                EndCheck(false);
                throw;
            }
        }

        internal void EndCheck(bool started)
        {
            var check=Check;
            if (owner!=null && check!=null && ReferenceEquals(Field(check,"OnEnd"),owner))
                network.GetMethod("EndLevelSetCheck").Invoke(null,null);
            owner=null;
            if (!started) Selected=null;
        }

        static object GetInstance(object obj,string name) => obj.GetType().GetProperty(name).GetValue(obj,null);

        internal IEnumerator Dispatch(DiyLibrary.Kitchen kitchen,GameSession session,bool variant)
        {
            // The native loader normally populates configs after LoadLevel.
            // Mode selection needs the real config at ServerMessenger.LoadLevel.
            if (variant)
            {
                loader.GetMethod("Select").Invoke(null,new[]{kitchen.Set});
                var current=Get(loader,"Current");
                loader.GetMethod("Begin").Invoke(current,null);
                while (ReferenceEquals(current,Get(loader,"Current")) && !(bool)GetInstance(current,"Finished"))
                    yield return null;
                if (!ReferenceEquals(current,Get(loader,"Current"))) yield break;
                // On failure let DIYLevel's loading screen handle the return.
            }
            if (!session || session!=GameUtils.GetGameSession() || SessionSet!=kitchen.Set || Selected!=kitchen.Set)
                yield break;
            // The native single-kitchen quit and outro hooks key off this value.
            session.TypeSettings.WorldMapScene="WorldMap";
            session.GameModeKind=GameModes.Kind.Campaign;
            session.CommitGameModeSessionConfig();
            session.FillShownMetaDialogStatus();
            manager.Assembly.GetType("OC2DIYLevel.Extension.ServerMessengerPublicizer",true)
                .GetMethod("SetupCoopSession").Invoke(null,new object[]{session});
            manager.GetMethod("LoadLevelServer").Invoke(null,new object[]{kitchen.Scene});
        }
    }
}
