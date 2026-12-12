// Research handed to a company in a new game's start save: the research is marked finished there and its
// unlocks are written into the save and, once the company has loaded, into the live company (the game copies the
// saved unlock list on load and only applies a research's unlocks when it completes). Copied from Realistic
// Techs (its AllCompaniesRule), so that this plugin needs no other mod. C# 5 (see build.ps1).

using System;
using System.Collections.Generic;
using System.Reflection;
using Game;
using Game.CompanyScripts;
using HarmonyLib;
using Manager;
using ScriptableObjectScripts;

namespace SolarDebugAgency
{
    internal static class ResearchGrant
    {
        private static readonly HashSet<EActionUnlock> ListActions = new HashSet<EActionUnlock>
            { EActionUnlock.UnlockFacility, EActionUnlock.UnlockVehicleType, EActionUnlock.UnlockSpacecraftType, EActionUnlock.UnlockSpaceComponent };

        // company ID -> unlock entries to make sure are present after the company loads (research given at start)
        internal static readonly Dictionary<string, List<KeyValuePair<EActionUnlock, string>>> PendingAdd =
            new Dictionary<string, List<KeyValuePair<EActionUnlock, string>>>(StringComparer.OrdinalIgnoreCase);

        // Marks one research as finished in a start save and records its unlocks, both in the save and in
        // PendingAdd (GrantLive puts them on the live company once it has loaded). Returns the unlock names.
        private static List<string> Give(CompanyDataSave company, string id, ResearchDefinition rd)
        {
            ResearchDefinitionSave save = rd;
            company.researchDataToSave.completeResearch.Add(save);

            List<KeyValuePair<EActionUnlock, string>> grant = new List<KeyValuePair<EActionUnlock, string>>();
            foreach (UnlockData u in Unlocks(rd))
                foreach (string e in Entries(u))
                    grant.Add(new KeyValuePair<EActionUnlock, string>(u.actionUnlock, e));
            if (company.dictionaryUnlockData != null)
                foreach (KeyValuePair<EActionUnlock, string> kv in grant)
                {
                    List<string> list;
                    if (!company.dictionaryUnlockData.TryGetValue(kv.Key, out list) || list == null)
                    {
                        list = new List<string>();
                        company.dictionaryUnlockData[kv.Key] = list;
                    }
                    if (!list.Contains(kv.Value)) list.Add(kv.Value);
                }
            List<KeyValuePair<EActionUnlock, string>> pend;
            if (PendingAdd.TryGetValue(id, out pend)) pend.AddRange(grant); else PendingAdd[id] = grant;
            List<string> names = new List<string>();
            foreach (KeyValuePair<EActionUnlock, string> kv in grant) names.Add(kv.Value);
            return names;
        }

        // Finishes every research the company does not have yet (the Debug Agency). Research is added in
        // prerequisite order, the order a company would finish it in, because the game replays the list on load.
        // Hidden research (isLocked: cut content that nothing unlocks) is left out unless includeHidden.
        // Returns the IDs added.
        internal static List<string> GiveAll(CompanyDataSave company, string id, bool includeHidden)
        {
            List<string> added = new List<string>();
            ResearchDataToSave research = company.researchDataToSave;
            if (research == null || research.completeResearch == null) return added;
            HashSet<string> done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ResearchDefinitionSave s in research.completeResearch) if (s != null && s.id != null) done.Add(s.id);

            FieldInfo fLocked = AccessTools.Field(typeof(ResearchDefinition), "isLocked");
            List<ResearchDefinition> todo = new List<ResearchDefinition>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(ResearchDefinition)))
            {
                ResearchDefinition r = o as ResearchDefinition;
                if (r == null || string.IsNullOrEmpty(r.ID) || done.Contains(r.ID) || !seen.Add(r.ID)) continue;
                if (!includeHidden && fLocked != null && (bool)fLocked.GetValue(r)) continue;
                todo.Add(r);
            }
            todo.Sort(delegate (ResearchDefinition a, ResearchDefinition b) { return string.CompareOrdinal(a.ID, b.ID); });

            while (todo.Count > 0)
            {
                List<ResearchDefinition> ready = new List<ResearchDefinition>();
                foreach (ResearchDefinition r in todo)
                {
                    bool ok = true;
                    if (r.RequirementsResearch != null)
                        foreach (ResearchDefinition req in r.RequirementsResearch)
                            if (req != null && !done.Contains(req.ID)) { ok = false; break; }
                    if (ok) ready.Add(r);
                }
                // What is left needs a research that is not being given (a hidden one): give it anyway.
                if (ready.Count == 0) ready.AddRange(todo);
                foreach (ResearchDefinition r in ready)
                {
                    Give(company, id, r);
                    done.Add(r.ID);
                    added.Add(r.ID);
                    todo.Remove(r);
                }
            }
            return added;
        }

        internal static void GrantLive(Game.Company c)
        {
            List<KeyValuePair<EActionUnlock, string>> pending;
            if (c == null || c.ID == null || !PendingAdd.TryGetValue(c.ID, out pending)) return;
            PendingAdd.Remove(c.ID);
            FieldInfo f = AccessTools.Field(typeof(Game.Company), "dictionaryUnlockData");
            Dictionary<EActionUnlock, List<string>> dict = f != null ? f.GetValue(c) as Dictionary<EActionUnlock, List<string>> : null;
            if (dict == null) return;
            List<string> added = new List<string>();
            foreach (KeyValuePair<EActionUnlock, string> kv in pending)
            {
                List<string> list;
                if (!dict.TryGetValue(kv.Key, out list) || list == null) { list = new List<string>(); dict[kv.Key] = list; }
                if (!list.Contains(kv.Value)) { list.Add(kv.Value); added.Add(kv.Value); }
            }
            if (added.Count > 0) Plugin.Log.LogInfo(c.ID + ": granted unlocks of given research (after load): " + string.Join(", ", added.ToArray()));
        }

        private static IEnumerable<UnlockData> Unlocks(ResearchDefinition rd)
        {
            UnlockData single = rd.UnlockData;
            if (single != null && single.actionUnlock != EActionUnlock.None) yield return single;
            UnlockData[] many = rd.UnlockDataList;
            if (many == null) yield break;
            foreach (UnlockData u in many)
                if (u != null && u.actionUnlock != EActionUnlock.None && !ReferenceEquals(u, single)) yield return u;
        }

        // Every string under which this unlock can appear in a company's unlock list.
        private static IEnumerable<string> Entries(UnlockData u)
        {
            if (u.actionUnlock == EActionUnlock.UnlockBonus)
            {
                if (!string.IsNullOrEmpty(u.parameter1)) yield return u.bonus.ToString() + u.parameter1;
                yield break;
            }
            HashSet<string> seen = new HashSet<string>();
            if (!string.IsNullOrEmpty(u.parameter1) && seen.Add(u.parameter1)) yield return u.parameter1;
            if (!ListActions.Contains(u.actionUnlock)) yield break;
            List<string> ids = new List<string>();
            try
            {
                List<Data.ScriptableObject.MyIDScriptableObject> objs = u.MyIDScriptableObjectListToString;
                if (objs != null)
                    foreach (Data.ScriptableObject.MyIDScriptableObject o in objs)
                        if (o != null) ids.Add(o.ID);
            }
            catch { }
            foreach (string x in ids)
                if (!string.IsNullOrEmpty(x) && seen.Add(x)) yield return x;
            if (u.id_ComponentOrOther != null)
                foreach (string x in u.id_ComponentOrOther)
                    if (!string.IsNullOrEmpty(x) && seen.Add(x)) yield return x;
        }

        private static bool RequiresAny(ResearchDefinition rd, HashSet<ResearchDefinition> targets, HashSet<ResearchDefinition> visited)
        {
            if (!visited.Add(rd)) return false;
            ResearchDefinition[] reqs = rd.RequirementsResearch;
            if (reqs == null) return false;
            foreach (ResearchDefinition req in reqs)
            {
                if (req == null) continue;
                if (targets.Contains(req) || RequiresAny(req, targets, visited)) return true;
            }
            return false;
        }
    }

    // After a company has loaded, puts the unlocks of the research it was given into the live company.
    [HarmonyPatch]
    internal static class ResearchGrantLoadPatch
    {
        private static MethodBase TargetMethod()
        {
            foreach (MethodInfo m in AccessTools.GetDeclaredMethods(typeof(Game.Company)))
                if (m.Name.EndsWith("ExtractFromSaveGameData", StringComparison.Ordinal) && !m.Name.Contains("<")) return m;
            throw new MissingMethodException("Company.ExtractFromSaveGameData not found");
        }

        private static void Postfix(Game.Company __instance)
        {
            try { ResearchGrant.GrantLive(__instance); }
            catch (Exception e) { Plugin.Log.LogError("Debug Agency: granting the unlocks of its research failed: " + e); }
        }
    }
}
