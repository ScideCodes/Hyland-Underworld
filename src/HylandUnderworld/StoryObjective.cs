using System;
using StoryA = HylandUnderworld.StoryState;

namespace HylandUnderworld
{
    /// <summary>One-line, human description of what the player should be doing now (for the pause menu OBJECTIVE panel).</summary>
    internal static class StoryObjective
    {
        internal static readonly string[] ActTitles = StoryInfo.ActTitles;

        internal static string ActLine()
        {
            int act = StoryA.Act;
            if (act <= 0) return "Not started";
            if (act >= 7) return "Story complete"; // after an ending; was still showing "Act 6"
            return $"Act {act} \u00B7 {ActTitles[act - 1]}";
        }

        /// <summary>Current beat text for Act 1 / Act 2; later acts show a generic line.</summary>
        internal static string CurrentObjective
        {
            get
            {
                try
                {
                    int act = StoryA.Act;
                    if (act <= 0) return "Keep your head down. Vince will find you.";
                    if (act == 1)
                    {
                        switch (Act1.Beat)
                        {
                            case 1: return Goal.Objective("A1");
                            case 2: return $"Keep your Case File under {Act1.CleanLimit} for {Act1.CleanDaysGoal} days.";
                            case 3: return "Answer Vince's offer.";
                            default: return "Act 1 is done. Vince is working on the next job.";
                        }
                    }
                    if (act == 2)
                    {
                        switch (Act2.Beat)
                        {
                            case 1: return "Wait for Vince's intel on the rat.";
                            case 2: return "Name the rat.";
                            case 3: return "Deal with the rat: pay, scare or fake.";
                            case 4: return "The rat is handled. Outsiders are coming.";
                            default: return "Act 2 begins soon. Stay quiet.";
                        }
                    }
                    if (act == 3)
                    {
                        switch (Act3.Beat)
                        {
                            case 1: return "Hold your turf. " + Goal.Objective("A3");
                            case 2: return $"Answer {Variants.CrewMid}: sabotage or tribute.";
                            case 3: return "Ride out the shakedown.";
                            default: return $"{Variants.Crew} are handled. A task force is coming.";
                        }
                    }
                    if (act == 4)
                    {
                        switch (Act4.Beat)
                        {
                            case 1: return "Answer the task force: bribe, destroy evidence or ride it out.";
                            case 2: return "Wait for the task force to make its move.";
                            case 3: return "Post bail.";
                            default: return "The task force is handled. A war is coming.";
                        }
                    }
                    if (act == 5)
                    {
                        switch (Act5.Beat)
                        {
                            case 1: return $"Pick a side: Benzies, {Variants.CrewMid} or both.";
                            case 2: return "Survive the night of the war.";
                            default: return "The war is over. The endgame is coming.";
                        }
                    }
                    if (act == 6) return Act6.Beat == 1 ? "Decide how it ends: take the city, cash out, flip or go down." : "The endgame is coming.";
                    string end = Act6.Ending;
                    return string.IsNullOrEmpty(end) ? "Survive. The story continues." : $"Ending: {end}. The city is yours to roam.";
                }
                catch { return ""; }
            }
        }
    }
}

