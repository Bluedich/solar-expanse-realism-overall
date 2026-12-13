// Research created by Teddit has an empty main unlock with no item ID.
//
// Teddit makes a research with ScriptableObject.CreateInstance; the ResearchDefinition constructor gives it a new
// UnlockData whose parameter1 (the unlocked item's ID) is null, and Teddit puts the YAML's unlocks in unlockDataList
// only. Vanilla research comes from Unity's serialization, where an unused string is "", never null.
// ResearchManager.FindResearchForProductionItem (which research unlocks a ship, rocket or facility?) calls
// parameter1.Equals(...) on every research's unlocks without a null check, so it throws for every item no vanilla
// research before the Teddit ones unlocks. The AI calls it when it picks a ship for a flight
// (CompanyBehaviour.FindSuitableSpacecraftForFlight): each throw ended that flight plan, and Player.log filled
// with NullReferenceExceptions (151,000 in one session, 2026-12-13).
//
// Fix: before that method runs, any null parameter1 (main unlock or list) becomes "", as on vanilla research.
// Rescanned when the number of research changes (Teddit creates its research after loading) and every 10 s
// (Teddit adds unlocks to existing research too). FindResearchForProductionItem has no try/catch, so the prefix
// needs no LeaveFix (see CLAUDE.md). C# 5 (see build.ps1).

using System;
using System.Collections.Generic;
using Game.CompanyScripts;
using HarmonyLib;
using ScriptableObjectScripts;

namespace RealisticTechs
{
    [HarmonyPatch(typeof(Manager.ResearchManager), "FindResearchForProductionItem")]
    internal static class ResearchUnlockFix
    {
        private static bool failed;
        private static int lastCount = -1;
        private static float nextScan;

        private static void Prefix()
        {
            if (failed) return;
            try
            {
                Manager.AllScriptableObjectManager so = SerializedMonoBehaviourSingleton<Manager.AllScriptableObjectManager>.Instance;
                if (so == null || so.AllResearchDefinition == null) return;
                List<ResearchDefinition> all = so.AllResearchDefinition.ListNotEmpty;
                if (all == null) return;
                float now = UnityEngine.Time.unscaledTime;
                if (all.Count == lastCount && now < nextScan) return;
                lastCount = all.Count;
                nextScan = now + 10f;
                int fixedCount = 0, researchCount = 0;
                List<string> ids = new List<string>();
                foreach (ResearchDefinition rd in all)
                {
                    if (rd == null) continue;
                    int n = Fix(rd.UnlockData);
                    UnlockData[] list = rd.UnlockDataList;
                    if (list != null) foreach (UnlockData u in list) n += Fix(u);
                    if (n == 0) continue;
                    fixedCount += n;
                    researchCount++;
                    if (ids.Count < 12) ids.Add(rd.ID);
                }
                if (fixedCount > 0)
                    Plugin.Log.LogInfo("Research unlocks: " + fixedCount + " unlock(s) without an item ID in " + researchCount + " research given an empty one (" +
                        string.Join(", ", ids.ToArray()) + (ids.Count < researchCount ? ", ..." : "") +
                        "), so the AI's ship search no longer throws.");
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Research unlock fix failed, turned off for this session: " + e);
            }
        }

        private static int Fix(UnlockData u)
        {
            if (u == null || u.parameter1 != null) return 0;
            u.parameter1 = "";
            return 1;
        }
    }
}
