using System;
using System.Collections.Generic;
using System.Reflection;
using GameModes;
using HarmonyLib;
using Data = GameProgress.GameProgressData;

namespace LevelBrowser
{
    internal static class EarlyFourStars
    {
        // Use the game's own traversal, including hidden branches and DLC endings.
        static readonly MethodInfo UnlockChain = AccessTools.Method(typeof(GameProgress), "UnlockNewGamePlusChain",
            new[] { typeof(Data), typeof(int), typeof(HashSet<int>).MakeByRefType() });

        internal static bool Eligible(bool enabled, int dlc, int slot, Kind mode, bool scored) =>
            enabled && dlc != 15 && slot >= 0 && slot < 3 && mode == Kind.Campaign && scored;

        internal static bool Apply(Data save, int[] ends, Action<int> unlock)
        {
            if (save == null || ends == null || ends.Length == 0) return false;
            if (save.NewGamePlusEnabled && save.NewGamePlusDialogShown &&
                Array.TrueForAll(ends, save.IsNGPEnabledForLevel)) return false;
            foreach (int end in ends)
                if (!save.IsNGPEnabledForLevel(end)) unlock(end);
            if (!Array.TrueForAll(ends, save.IsNGPEnabledForLevel)) return false;
            save.NewGamePlusEnabled = true;
            save.NewGamePlusDialogShown = true;
            return true;
        }

        internal static bool Enable(GameProgress progress)
        {
            var save = progress.SaveableData;
            return Apply(save, progress.LevelChainEnds, end =>
                UnlockChain.Invoke(progress, new object[] { save, end, new HashSet<int>() }));
        }
    }

    public sealed partial class Browser
    {
        bool EnableFourStars(GameSession session, int index, Kind mode)
        {
            var scenes = session.Progress.GetSceneDirectory().Scenes;
            if (!EarlyFourStars.Eligible(earlyFourStars.Value, session.DLC, session.SaveSlot, mode,
                index >= 0 && index < scenes.Length && scenes[index].HasScoreBoundaries)) return false;
            if (!EarlyFourStars.Enable(session.Progress)) return false;
            Logger.LogInfo("[FourStars] Enabled for DLC " + session.DLC + ", slot " + (session.SaveSlot + 1));
            return true;
        }

        // The host supplies the rating rules. The native score writer separately
        // caps the guest's local stars, so opt in before it processes the result.
        [HarmonyPatch(typeof(GameProgress), nameof(GameProgress.RecordLevelProgress))]
        static class GuestFourStars
        {
            static void Prefix(GameProgress __instance, int __0)
            {
                var b = instance;
                if (!b || !b.earlyFourStars.Value || !b.guestSelection || Host || !__instance.UseSlaveSlot ||
                    ClientGameSetup.Mode != GameMode.Campaign) return;
                var session = GameUtils.GetGameSession();
                var shared = __instance.SaveData;
                if (!session || session.Progress != __instance || shared.LastLevelEntered != __0 ||
                    !shared.NewGamePlusDialogShown || !shared.IsNGPEnabledForLevel(__0) ||
                    b.ActiveRound(session) == null) return;
                b.EnableFourStars(session, __0, session.GameModeKind);
            }
        }
    }
}
