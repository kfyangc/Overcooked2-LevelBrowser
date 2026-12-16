using System;
using System.Collections.Generic;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        const int Columns = 4, VisibleRows = 3;
        int LastTop => Math.Max(0,(rows.Count+Columns-1)/Columns-VisibleRows);

        struct CardState
        {
            internal int Slot, Total, Stars;
            internal bool Locked, Owned;
            internal string Badge(Level level)
            {
                if (!Owned) return Words.Get(Word.NotOwned);
                if (!Locked) return "";
                if (level.Scene.IsHidden || level.Scene.StarCost <= Total) return Words.Get(Word.Locked);
                return Total+" / "+level.Scene.StarCost+" ★";
            }
        }

        readonly Dictionary<string,CardState> hostCards = new Dictionary<string,CardState>();
        CardState Card(Level level)
        {
            if (watching)
            {
                CardState shared;
                return hostCards.TryGetValue(level.Key,out shared) ? shared : new CardState { Locked=true };
            }
            int slot = PreviewSlot(level.Pack);
            var slots = GetSlots(level.Pack);
            var save = slots.Saves[slot];
            var record = save?.GetLevelProgress(level.Index);
            return new CardState {
                Slot=slot, Total=slots.Totals[slot],
                Stars=level.IsThroneGroup||level.IsHorde?0:Math.Max(0,Math.Min(4,record?.ScoreStars ?? 0)),
                Owned=level.Pack.Owned, Locked=!slots.Allowed(level,slot)
            };
        }

        static string Hint(Level level,CardState state)
        {
            if (!state.Locked || !state.Owned || !level.Scene.IsHidden) return state.Badge(level);
            var hints = new List<string>();
            foreach (int parent in level.Scene.PreviousEntriesToUnlock)
            {
                var prerequisite = level.Pack.Levels.Find(l => l.MatchesSceneIndex(parent));
                if (prerequisite == null) continue;
                var config = prerequisite.Scene.GetSceneVarient(Players)?.LevelConfig;
                string text = prerequisite.Name;
                if (config && config.m_objectives != null)
                foreach (var objective in config.m_objectives)
                {
                    if (objective is ComboLevelObjective combo)
                        text += "  "+Words.Get(Word.Combo)+" × "+combo.m_comboRequired;
                    else if (objective is ScoreLevelObjective score)
                        text += "  "+Words.Get(Word.Score)+" ≥ "+score.m_scoreRequired+TimeLimit(score.m_timeLimit);
                    else if (objective is RecipeLevelObjective recipes)
                        text += "  "+Words.Get(Word.Orders)+" × "+recipes.m_recipesRequired+TimeLimit(recipes.m_timeLimit);
                }
                hints.Add(text);
            }
            return Words.Get(Word.Locked)+"  "+string.Join(" / ",hints.ToArray());
        }

        static string TimeLimit(float limit) => limit > 0 && limit < 3600 ? " ("+limit+"s)" : "";
    }
}
