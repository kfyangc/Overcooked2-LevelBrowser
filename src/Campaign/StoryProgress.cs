using System;
using HarmonyLib;
using GameModes;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        [HarmonyPatch(typeof(GameProgress), nameof(GameProgress.RecordLevelProgress))]
        static class StoryProgress
        {
            static void Postfix(GameProgress __instance, int __0, int __1, ref GameProgress.UnlockData[] __2)
            {
                // Story scenes themselves record zero stars, including our nested call.
                var b = instance;
                if (!b || __1 <= 0 || ClientGameSetup.Mode != GameMode.Campaign) return;
                var session = GameUtils.GetGameSession();
                if (!session || session.Progress != __instance || session.DLC == 15 ||
                    session.GameModeKind != Kind.Campaign || session.SaveSlot < 0 ||
                    (!Host && !__instance.UseSlaveSlot) || __instance.SaveData.LastLevelEntered != __0 ||
                    b.ActiveRound(session) == null) return;

                var directory = __instance.GetSceneDirectory();
                int room = Slots.PendingRoom(directory, __instance.SaveableData, __0);
                if (room < 0) return;
                // ClientStoryLevelFlowController uses this same call. The normal
                // kitchen save persists both records without changing LastLevelEntered.
                var extra = new GameProgress.UnlockData[0];
                __instance.RecordLevelProgress(room, 0, ref extra);
                if (extra.Length > 0)
                {
                    int offset = __2.Length;
                    Array.Resize(ref __2, offset + extra.Length);
                    extra.CopyTo(__2, offset);
                }
                b.Logger.LogInfo("[Story] Completed room " + room + " after " + session.DLC + ":" + __0);
            }
        }
    }
}
