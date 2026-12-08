// Cyclical missions from the start.
//
// The cyclical-mission controls (Missions window, the toggle on the mission planner's destination tab) are a
// per-company interface unlock: Company.IsUnlockUIElement(EUnlockUIElement.CyclicalMission). In vanilla the only
// thing that grants it is the reward of the Space Dock contract (contract_tutorial_spacedock), which asks for an
// orbital shipyard. Here the shipyard needs Spin-Grav Habitation, so repeating cargo runs would wait years for a
// research that has nothing to do with them. Scheduled resupply flights were routine in 2020.
//
// The unlock is written the way Company.UnlockFeature stores it: the element's name in the company's
// UnlockUIElement list. It is checked every few seconds, so it holds for new games and saves alike. The Space
// Dock contract itself is taken out of the chain by ContractRules.cs.
//
// C# 5 (see build.ps1).

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using ScriptableObjectScripts;

namespace SolexOnlyReusables
{
    [HarmonyPatch(typeof(Manager.ObjectInfoManager), "Update")]
    internal static class CyclicalMissionPass
    {
        private static float next;
        private static FieldInfo fDict;
        private static bool failed;

        private static void Postfix()
        {
            if (failed || !Plugin.CyclicalFromStart.Value) return;
            float now = UnityEngine.Time.unscaledTime;
            if (now < next) return;
            next = now + 5f;
            try { Apply(); }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Cyclical missions: the unlock failed; they stay behind the Space Dock contract: " + e);
            }
        }

        private static void Apply()
        {
            if (fDict == null) fDict = AccessTools.Field(typeof(Game.Company), "dictionaryUnlockData");
            if (fDict == null) throw new MissingFieldException("Company.dictionaryUnlockData");
            string entry = EUnlockUIElement.CyclicalMission.ToString();
            List<string> granted = new List<string>();
            foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(Game.Company)))
            {
                Game.Company c = o as Game.Company;
                if (c == null || c.ID == null) continue;
                Dictionary<EActionUnlock, List<string>> dict = fDict.GetValue(c) as Dictionary<EActionUnlock, List<string>>;
                if (dict == null) continue;   // not loaded yet
                List<string> list;
                if (!dict.TryGetValue(EActionUnlock.UnlockUIElement, out list) || list == null)
                {
                    list = new List<string>();
                    dict[EActionUnlock.UnlockUIElement] = list;
                }
                if (list.Contains(entry)) continue;
                list.Add(entry);
                granted.Add(c.ID);
            }
            if (granted.Count > 0)
                Plugin.Log.LogInfo("Cyclical missions: unlocked for " + string.Join(", ", granted.ToArray()) + ".");
        }
    }
}
