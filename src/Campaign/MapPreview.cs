using System;
using HarmonyLib;
using UnityEngine;

namespace LevelBrowser
{
    // Runs against unscaled time. Repeated focus notifications do not restart the delay.
    internal sealed class MapFocus
    {
        string key;
        float due;
        bool sent;
        internal bool Tick(string target,float now)
        {
            if (target!=key)
            {
                key=target;
                due=now+1f;
                sent=false;
            }
            if (target==null||sent||now<due) return false;
            sent=true;
            return true;
        }
    }

    public sealed partial class Browser
    {
        readonly MapFocus mapFocus=new MapFocus();

        void PreviewMap()
        {
            var l=visible&&!watching&&!Frozen&&!mapLaunching?CampaignLevel:null;
            var session=GameUtils.GetGameSession();
            if (l==null||!session||session.DLC!=l.Pack.Id||Card(l).Locked||
                LoadingScreenFlow.IsLoading||T17DialogBoxManager.HasAnyOpenDialogs()||
                GameUtils.RequireManager<SaveManager>().IsSaving)
            {
                mapFocus.Tick(null,0);
                return;
            }
            if (!mapFocus.Tick(l.Key,Time.unscaledTime)||!Host||AllModded()) return;
            try
            {
                var van=FindObjectOfType<ServerMapAvatarControls>();
                int targetIndex=l.ResolveIndex(session.Progress.SaveData);
                if (!van||!MoveVan(van,targetIndex))
                    Logger.LogWarning("[Map] No verified landing for "+l.Key+"; keeping previous location.");
                else Logger.LogInfo("[Map] Preview "+l.Key);
            }
            catch(Exception error) { Logger.LogError("[Map] Preview "+l.Key+"\n"+error); }
        }

        static bool MoveVan(ServerMapAvatarControls van,int level)
        {
            var avatar=van.GetComponent<MapAvatarControls>();
            var ground=van.GetComponent<MapAvatarGroundCast>();
            var body=van.GetComponent<Rigidbody>();
            if (!avatar||!avatar.enabled||!ground||!body||!avatar.GridManager) return false;
            var node=(PortalMapNode)AccessTools.Method(typeof(ServerMapAvatarControls),"FindNodeForLevel")
                .Invoke(van,new object[]{level});
            // A shared mini portal cannot reliably preview its alternate kitchens.
            if (!node||!node.Unfolded||node.Unfolding||node.LevelIndex!=level||node.m_sceneDirectoryEntry==null) return false;
            var origin=node.transform.position;
            var point=ground.GetClosestPointOnGround(origin);
            // A failed cast returns the ray origin, 20 units ABOVE the portal.
            if (point.y>=origin.y+19.99f) return false;
            var before=body.position;
            var velocity=body.velocity;
            var angular=body.angularVelocity;
            bool accepted=false;
            try
            {
                body.velocity=body.angularVelocity=Vector3.zero;
                body.position=point;
                van.transform.position=point;
                ground.ForceUpdateNow();
                IServerMapSelectable selectable;
                if (!ground.GetGroundCollider()||
                    !avatar.CalculateCurrentSelectable(avatar.GridManager,ground,out selectable)) return false;
                var portal=selectable as ServerPortalMapNode;
                accepted=portal&&portal.SceneDirectoryEntry==node.m_sceneDirectoryEntry;
                // The normal Update_Selection broadcasts the new entity on its next tick.
                return accepted;
            }
            finally
            {
                if (!accepted)
                {
                    body.position=before;
                    van.transform.position=before;
                    body.velocity=velocity;
                    body.angularVelocity=angular;
                    ground.ForceUpdateNow();
                }
            }
        }
    }
}
