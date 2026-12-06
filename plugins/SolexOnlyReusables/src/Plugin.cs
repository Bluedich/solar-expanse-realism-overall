// Solex-Only Reusable Rockets (now "Starting Tech Rules"; see README.md for every rule)
// BepInEx 5 plugin for Solar Expanse.
//
// Besides the starting-tech edits below (all-companies, per-company and Solex-only rules), FacilityLocks puts
// facilities that vanilla lets everyone build without research behind research (every game, saves included).
//
// On a NEW game only, removes the "Reusable Launch Vehicles" research
// (research_lv_main3 -> Falcon + Eagle) from every company's starting tech
// except Solex, so the others have to research it themselves.
//
// How it works: every start epoch is a pre-baked SaveGameData. When a new game
// starts, GameManager.InitFromStartGameConfiguration() deep-copies it and hands
// the copy to GameManager.EndGameToStartLoadFromFileAndModifySaveGameData()
// right before loading it. We prefix that method and edit the copy:
//   1. drop the research from each non-allowed company's completeResearch
//   2. drop the vehicle IDs from that company's saved UnlockVehicleType list
//      (Company.ExtractFromSaveGameData re-merges that list after research,
//       so removing only the research would leave Falcon/Eagle unlocked)
// Loading an existing save never goes through this method, so saves are untouched.
//
// Written for C# 5 so it builds with the .NET Framework csc.exe that ships with Windows.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Game;
using Game.CompanyScripts;
using HarmonyLib;
using Manager;
using ScriptableObjectScripts;

namespace SolexOnlyReusables
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "hugos.solarexpanse.solexonlyreusables";
        public const string Name = "Solex-Only Reusable Rockets";
        public const string Version = "1.0.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<string> AllowedCompanies;
        internal static ConfigEntry<string> ResearchIds;
        internal static ConfigEntry<string> VehicleIds;
        internal static ConfigEntry<int> MaxStartYear;
        internal static ConfigEntry<string> RemoveForAll;
        internal static ConfigEntry<bool> RemoveDependents;
        internal static ConfigEntry<string> PerCompanyRemove;
        internal static ConfigEntry<string> PerCompanyAdd;
        internal static ConfigEntry<bool> LockEnabled;
        internal static ConfigEntry<string> LockFacilities;

        private void Awake()
        {
            Log = Logger;

            Enabled = Config.Bind("General", "Enabled", true,
                "Turn the plugin on or off. Only affects games started while it is on.");
            AllowedCompanies = Config.Bind("General", "AllowedCompanies", "Solex",
                "Comma-separated companies that KEEP the starting tech. Matches the company ID exactly or its suffix " +
                "(\"Solex\" matches \"id_company_Solex\"). Company IDs seen are printed to LogOutput.log on each new game.");
            ResearchIds = Config.Bind("General", "ResearchIds", "research_lv_main3",
                "Comma-separated research IDs to remove from the other companies' starting tech " +
                "(see Teddit's dump/research.yaml). research_lv_main3 = Reusable Launch Vehicles.");
            VehicleIds = Config.Bind("General", "VehicleIds", "id_Rocket_RocketType3,id_Rocket_RocketType4",
                "Comma-separated launch vehicle IDs to re-lock for those companies (see dump/launch_vehicles.yaml). " +
                "id_Rocket_RocketType3 = Falcon, id_Rocket_RocketType4 = Eagle.");
            MaxStartYear = Config.Bind("General", "MaxStartYear", 2030,
                "Only apply to starts on or before this year (later epochs keep vanilla tech). 0 = apply to every start.");
            RemoveForAll = Config.Bind("AllCompanies", "RemoveResearch",
                "research_power_solar1,research_mine_1,SubBranch_Material,research_launch_pad",
                "Research removed from EVERY company's starting tech (Solex included), together with the facilities, " +
                "bonuses etc. it unlocked. Comma-separated research IDs, or a research sub-branch name for the whole branch. " +
                "Defaults: Solar Cell Arrays, In-Situ Resource Utilization, every Materials tech, Launch Pad.");
            PerCompanyRemove = Config.Bind("PerCompany", "RemoveResearch", "Solex:research_lv_upgr3,Solex:research_lifesup_9",
                "Starting research removed from one company, with its unlocks (and dependents if RemoveDependents). " +
                "Format Company:researchId, comma-separated. Company can also be * (every company) or !Name (every company " +
                "except Name); the World Government is never included. Default: Solex loses Improved Reusable Rockets and " +
                "Planetary Habitats.");
            PerCompanyAdd = Config.Bind("PerCompany", "AddResearch",
                "Solex:research_commsats,!Solex:research_lifesup_9,!Solex:research_station_modular",
                "Research given to one company at the start, with its unlocks. Skipped (with a warning) if the company lacks a " +
                "prerequisite. Same format as RemoveResearch. Default: Solex gets Communication Satellites; every other " +
                "company starts with Planetary Habitats and Modular Microgravity Infrastructure (space-station experience).");
            RemoveDependents = Config.Bind("AllCompanies", "RemoveDependents", true,
                "Also remove starting research that requires a removed one (e.g. CNSA's Regolith Sifting needs ISRU). " +
                "If false, a company with such research is skipped instead, to keep its tech tree consistent.");

            LockEnabled = Config.Bind("FacilityLocks", "Enabled", true,
                "Lock the facilities below so they need research. Applies to every game, saves included (facilities already " +
                "built stay). Which research unlocks each one is set in TedditMods\\RealisticRockets\\research.yaml.");
            LockFacilities = Config.Bind("FacilityLocks", "Facilities", FacilityLocks.DefaultList,
                "Comma-separated facility/module IDs that are buildable without research in vanilla and are locked here. " +
                "A company can build one once a research it has finished unlocks it.");

            Harmony h = new Harmony(Guid);
            foreach (Type t in new[] { typeof(NewGamePatch), typeof(PostLoadPatch), typeof(LatePassPatch), typeof(FacilityLockPass) })
            {
                try { h.PatchAll(t); }
                catch (Exception e) { Log.LogError("Patch " + t.Name + " failed: " + e); }
            }
            Log.LogInfo(Name + " " + Version + " loaded.");
        }
    }

    [HarmonyPatch(typeof(GameManager), "EndGameToStartLoadFromFileAndModifySaveGameData")]
    internal static class NewGamePatch
    {
        // Must never throw: the game calls this inside a try/catch, and an exception
        // here would also skip the game's own start-of-game modifications.
        internal static float StartedAt;

        private static void Prefix(SaveGameData saveGameData)
        {
            StartedAt = UnityEngine.Time.unscaledTime;
            try { FacilityLocks.EnsureLocked(); } catch (Exception e) { Plugin.Log.LogError("Facility locking failed: " + e); }
            AllCompaniesRule.Pending.Clear();
            AllCompaniesRule.PendingAdd.Clear();
            try
            {
                StartingTechStripper.Apply(saveGameData);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Failed to edit starting tech, game left vanilla: " + e);
            }
        }
    }

    internal static class StartingTechStripper
    {
        public static void Apply(SaveGameData data)
        {
            if (!Plugin.Enabled.Value) return;
            if (data == null || data.companyDataSave == null)
            {
                Plugin.Log.LogWarning("Start save has no company data; nothing to do.");
                return;
            }

            int maxYear = Plugin.MaxStartYear.Value;
            if (maxYear > 0)
            {
                int year = GetStartYear(data);
                if (year > maxYear)
                {
                    Plugin.Log.LogInfo("Start year " + year + " is after MaxStartYear " + maxYear + "; leaving starting tech vanilla.");
                    return;
                }
                if (year > 0) Plugin.Log.LogInfo("New game starting in " + year + ".");
            }

            HashSet<string> researchIds = ToSet(Plugin.ResearchIds.Value);
            HashSet<string> vehicleIds = ToSet(Plugin.VehicleIds.Value);
            List<string> allowed = new List<string>(ToSet(Plugin.AllowedCompanies.Value));

            HashSet<string> removeForAll = ToSet(Plugin.RemoveForAll.Value);

            foreach (CompanyDataSave company in data.companyDataSave)
            {
                if (company == null) continue;
                string id = company.companyID != null ? company.companyID.id : null;
                if (string.IsNullOrEmpty(id)) continue;

                try { AllCompaniesRule.Apply(company, id, removeForAll); }
                catch (Exception e) { Plugin.Log.LogError(id + ": all-companies tech removal failed: " + e); }
                try
                {
                    HashSet<string> mine = ForCompany(Plugin.PerCompanyRemove.Value, id);
                    if (mine.Count > 0) AllCompaniesRule.Apply(company, id, mine);
                    HashSet<string> add = ForCompany(Plugin.PerCompanyAdd.Value, id);
                    if (add.Count > 0) AllCompaniesRule.Add(company, id, add);
                }
                catch (Exception e) { Plugin.Log.LogError(id + ": per-company tech rule failed: " + e); }

                if (IsAllowed(id, allowed))
                {
                    Plugin.Log.LogInfo(id + ": allowed, keeps vanilla starting tech.");
                    continue;
                }

                ResearchDataToSave research = company.researchDataToSave;
                if (research != null && research.completeResearch != null)
                {
                    string dependent = FindCompletedDependent(research.completeResearch, researchIds);
                    if (dependent != null)
                    {
                        Plugin.Log.LogWarning(id + ": skipped, it already starts with " + dependent +
                            " which requires a removed research; removing it would break the tech tree.");
                        continue;
                    }
                }

                int researchRemoved = 0;
                if (research != null && research.completeResearch != null)
                {
                    researchRemoved = research.completeResearch.RemoveAll(
                        delegate (ResearchDefinitionSave r) { return r != null && r.id != null && researchIds.Contains(r.id); });
                }

                int unlocksRemoved = 0;
                List<string> unlockedVehicles;
                if (company.dictionaryUnlockData != null &&
                    company.dictionaryUnlockData.TryGetValue(EActionUnlock.UnlockVehicleType, out unlockedVehicles) &&
                    unlockedVehicles != null)
                {
                    unlocksRemoved = unlockedVehicles.RemoveAll(
                        delegate (string v) { return v != null && vehicleIds.Contains(v); });
                }

                int existingVehicles = CountExistingVehicles(company, vehicleIds);

                Plugin.Log.LogInfo(id + ": removed " + researchRemoved + " starting research, " +
                    unlocksRemoved + " vehicle unlocks." +
                    (existingVehicles > 0 ? " Note: it already owns " + existingVehicles + " of those vehicles in the start save (left in place)." : ""));
            }
        }

        private static int GetStartYear(SaveGameData data)
        {
            try
            {
                DateTime start = data.currentTime;
                return start.Year;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Could not read start date, applying anyway: " + e.Message);
                return 0;
            }
        }

        // Returns the ID of a completed research that (directly or indirectly) requires
        // one of the research IDs we want to remove, or null if there is none.
        private static string FindCompletedDependent(List<ResearchDefinitionSave> completed, HashSet<string> targets)
        {
            foreach (ResearchDefinitionSave save in completed)
            {
                if (save == null || save.id == null || targets.Contains(save.id)) continue;
                ResearchDefinition rd;
                try { rd = save; }
                catch { continue; }
                if (rd == null) continue;
                if (Requires(rd, targets, new HashSet<ResearchDefinition>())) return save.id;
            }
            return null;
        }

        private static bool Requires(ResearchDefinition rd, HashSet<string> targets, HashSet<ResearchDefinition> visited)
        {
            if (!visited.Add(rd)) return false;
            ResearchDefinition[] reqs = rd.RequirementsResearch;
            if (reqs == null) return false;
            foreach (ResearchDefinition req in reqs)
            {
                if (req == null) continue;
                if (targets.Contains(req.ID)) return true;
                if (Requires(req, targets, visited)) return true;
            }
            return false;
        }

        private static int CountExistingVehicles(CompanyDataSave company, HashSet<string> vehicleIds)
        {
            int count = 0;
            if (company.launchVehicles == null) return 0;
            foreach (LaunchVehicleDataSave lv in company.launchVehicles)
            {
                if (lv != null && lv.launchVehicleType != null && vehicleIds.Contains(lv.launchVehicleType.ID)) count++;
            }
            return count;
        }

        private static bool IsAllowed(string companyId, List<string> allowed)
        {
            foreach (string a in allowed)
            {
                if (companyId.Equals(a, StringComparison.OrdinalIgnoreCase)) return true;
                if (companyId.EndsWith("_" + a, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // "Company:research, Company:research" -> research IDs for this company (exact or _suffix match).
        internal static HashSet<string> ForCompany(string csv, string companyId)
        {
            HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(csv)) return set;
            List<string> me = new List<string>();
            foreach (string part in csv.Split(','))
            {
                string[] kv = part.Trim().Split(':');
                if (kv.Length != 2) continue;
                string who = kv[0].Trim();
                bool match;
                if (who == "*") match = !IsWorldGovernment(companyId);
                else if (who.StartsWith("!"))
                {
                    me.Clear();
                    me.Add(who.Substring(1).Trim());
                    match = !IsWorldGovernment(companyId) && !IsAllowed(companyId, me);
                }
                else
                {
                    me.Clear();
                    me.Add(who);
                    match = IsAllowed(companyId, me);
                }
                if (match && kv[1].Trim().Length > 0) set.Add(kv[1].Trim());
            }
            return set;
        }

        internal static bool IsWorldGovernment(string companyId)
        {
            return companyId != null && companyId.IndexOf("WorldGovernment", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal static HashSet<string> ToSet(string csv)
        {
            HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(csv)) return set;
            foreach (string part in csv.Split(','))
            {
                string p = part.Trim();
                if (p.Length > 0) set.Add(p);
            }
            return set;
        }
    }

    // Removes research (by ID or whole sub-branch) from a company's starting tech, plus any starting research
    // that depends on it, and takes back what that research unlocked (facilities, bonuses, ...).
    // Unlock keys mirror Company.UnDoUnlockFeature: bonus name + parameter1 for bonuses, the IDs otherwise.
    // The start save's unlock list is not always where the company's unlocks end up, so the removable entries
    // are also stripped from the live company after it loads (PostLoadPatch) and for a minute after that
    // (LatePassPatch), in case game setup re-adds them.
    internal static class AllCompaniesRule
    {
        // company ID -> unlock entries (action, id) to keep removed during this new game's setup
        internal static readonly Dictionary<string, List<KeyValuePair<EActionUnlock, string>>> Pending =
            new Dictionary<string, List<KeyValuePair<EActionUnlock, string>>>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<EActionUnlock> ListActions = new HashSet<EActionUnlock>
            { EActionUnlock.UnlockFacility, EActionUnlock.UnlockVehicleType, EActionUnlock.UnlockSpacecraftType, EActionUnlock.UnlockSpaceComponent };

        public static void Apply(CompanyDataSave company, string id, HashSet<string> tokens)
        {
            if (tokens.Count == 0) return;
            ResearchDataToSave research = company.researchDataToSave;
            if (research == null || research.completeResearch == null || research.completeResearch.Count == 0) return;

            List<ResearchDefinition> done = new List<ResearchDefinition>();
            foreach (ResearchDefinitionSave s in research.completeResearch)
            {
                if (s == null || s.id == null) continue;
                ResearchDefinition rd = null;
                try { rd = s; } catch { }
                if (rd != null) done.Add(rd);
            }

            HashSet<ResearchDefinition> remove = new HashSet<ResearchDefinition>();
            foreach (ResearchDefinition rd in done)
                if (tokens.Contains(rd.ID) || (SubBranch(rd) != null && tokens.Contains(SubBranch(rd)))) remove.Add(rd);
            if (remove.Count == 0) return;

            List<string> dependents = new List<string>();
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (ResearchDefinition rd in done)
                {
                    if (remove.Contains(rd) || !RequiresAny(rd, remove, new HashSet<ResearchDefinition>())) continue;
                    if (!Plugin.RemoveDependents.Value)
                    {
                        Plugin.Log.LogWarning(id + ": skipped all-companies removal, it starts with " + rd.ID +
                            " which requires a removed research (RemoveDependents = false).");
                        return;
                    }
                    remove.Add(rd);
                    dependents.Add(rd.ID);
                    changed = true;
                }
            }

            // Unlocks still granted by research the company keeps must stay.
            HashSet<string> kept = new HashSet<string>();
            foreach (ResearchDefinition rd in done)
                if (!remove.Contains(rd))
                    foreach (UnlockData u in Unlocks(rd))
                        foreach (string e in Entries(u)) kept.Add(u.actionUnlock + ":" + e);

            List<KeyValuePair<EActionUnlock, string>> toRemove = new List<KeyValuePair<EActionUnlock, string>>();
            foreach (ResearchDefinition rd in remove)
                foreach (UnlockData u in Unlocks(rd))
                    foreach (string e in Entries(u))
                        if (!kept.Contains(u.actionUnlock + ":" + e))
                            toRemove.Add(new KeyValuePair<EActionUnlock, string>(u.actionUnlock, e));

            int fromSave = 0;
            if (company.dictionaryUnlockData != null)
                foreach (KeyValuePair<EActionUnlock, string> kv in toRemove)
                {
                    List<string> list;
                    if (company.dictionaryUnlockData.TryGetValue(kv.Key, out list) && list != null)
                        fromSave += list.RemoveAll(delegate (string x) { return x == kv.Value; });
                }
            List<KeyValuePair<EActionUnlock, string>> already;
            if (Pending.TryGetValue(id, out already)) already.AddRange(toRemove);
            else Pending[id] = toRemove;

            HashSet<string> removeIds = new HashSet<string>();
            foreach (ResearchDefinition rd in remove) removeIds.Add(rd.ID);
            int researchRemoved = research.completeResearch.RemoveAll(
                delegate (ResearchDefinitionSave r) { return r != null && r.id != null && removeIds.Contains(r.id); });

            List<string> names = new List<string>();
            foreach (KeyValuePair<EActionUnlock, string> kv in toRemove) names.Add(kv.Value);
            Plugin.Log.LogInfo(id + ": all-companies rule removed " + researchRemoved + " starting research (" +
                string.Join(", ", new List<string>(removeIds).ToArray()) + ")" +
                (dependents.Count > 0 ? ", including dependents " + string.Join(", ", dependents.ToArray()) : "") +
                ". Unlocks to take back: " + string.Join(", ", names.ToArray()) +
                " (" + fromSave + " found in the start save; the rest are removed once the company has loaded).");
        }

        // company ID -> unlock entries to make sure are present after the company loads (research given at start)
        internal static readonly Dictionary<string, List<KeyValuePair<EActionUnlock, string>>> PendingAdd =
            new Dictionary<string, List<KeyValuePair<EActionUnlock, string>>>(StringComparer.OrdinalIgnoreCase);

        public static void Add(CompanyDataSave company, string id, HashSet<string> ids)
        {
            ResearchDataToSave research = company.researchDataToSave;
            if (research == null || research.completeResearch == null) return;
            HashSet<string> done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ResearchDefinitionSave s in research.completeResearch) if (s != null && s.id != null) done.Add(s.id);

            Dictionary<string, ResearchDefinition> all = new Dictionary<string, ResearchDefinition>(StringComparer.OrdinalIgnoreCase);
            foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(ResearchDefinition)))
            {
                ResearchDefinition r = o as ResearchDefinition;
                if (r != null && r.ID != null) all[r.ID] = r;
            }
            foreach (string rid in ids)
            {
                if (done.Contains(rid)) { Plugin.Log.LogInfo(id + ": already starts with " + rid + "."); continue; }
                ResearchDefinition rd;
                if (!all.TryGetValue(rid, out rd)) { Plugin.Log.LogWarning(id + ": research " + rid + " not found; not added."); continue; }
                List<string> missing = new List<string>();
                if (rd.RequirementsResearch != null)
                    foreach (ResearchDefinition req in rd.RequirementsResearch)
                        if (req != null && !done.Contains(req.ID)) missing.Add(req.ID);
                if (missing.Count > 0)
                {
                    Plugin.Log.LogWarning(id + ": not given " + rid + ", it lacks the prerequisite(s) " + string.Join(", ", missing.ToArray()) + ".");
                    continue;
                }
                ResearchDefinitionSave save = rd;
                research.completeResearch.Add(save);
                done.Add(rid);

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
                Plugin.Log.LogInfo(id + ": given starting research " + rid + " (unlocks: " + string.Join(", ", names.ToArray()) + ").");
            }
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

        internal static bool IsPendingStrip(string companyId, EActionUnlock action, string id)
        {
            List<KeyValuePair<EActionUnlock, string>> pending;
            if (companyId == null || !Pending.TryGetValue(companyId, out pending)) return false;
            foreach (KeyValuePair<EActionUnlock, string> kv in pending)
                if (kv.Key == action && kv.Value == id) return true;
            return false;
        }

        internal static IEnumerable<UnlockData> UnlocksOf(ResearchDefinition rd) { return Unlocks(rd); }
        internal static IEnumerable<string> EntriesOf(UnlockData u) { return Entries(u); }

        // Called on the live company after it loads, and again during the first minute of the game.
        internal static void StripLive(Game.Company c, string when)
        {
            List<KeyValuePair<EActionUnlock, string>> pending;
            if (c == null || c.ID == null || !Pending.TryGetValue(c.ID, out pending)) return;
            FieldInfo f = AccessTools.Field(typeof(Game.Company), "dictionaryUnlockData");
            Dictionary<EActionUnlock, List<string>> dict = f != null ? f.GetValue(c) as Dictionary<EActionUnlock, List<string>> : null;
            if (dict == null) return;
            List<string> removed = new List<string>();
            foreach (KeyValuePair<EActionUnlock, string> kv in pending)
            {
                List<string> list;
                if (!dict.TryGetValue(kv.Key, out list) || list == null) continue;
                if (list.RemoveAll(delegate (string x) { return x == kv.Value; }) > 0) removed.Add(kv.Value);
            }
            if (removed.Count > 0)
                Plugin.Log.LogInfo(c.ID + ": took back unlocks (" + when + "): " + string.Join(", ", removed.ToArray()));
        }

        private static string SubBranch(ResearchDefinition rd)
        {
            try { return rd.ResearchSubType != null ? rd.ResearchSubType.ID : null; }
            catch { return null; }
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

    // After each company is loaded from the (edited) start save.
    [HarmonyPatch]
    internal static class PostLoadPatch
    {
        private static MethodBase TargetMethod()
        {
            foreach (MethodInfo m in AccessTools.GetDeclaredMethods(typeof(Game.Company)))
                if (m.Name.EndsWith("ExtractFromSaveGameData", StringComparison.Ordinal)) return m;
            throw new MissingMethodException("Company.ExtractFromSaveGameData not found");
        }

        private static void Postfix(Game.Company __instance)
        {
            try { AllCompaniesRule.StripLive(__instance, "after load"); AllCompaniesRule.GrantLive(__instance); }
            catch (Exception e) { Plugin.Log.LogError("Post-load unlock removal failed: " + e); }
            try { FacilityLocks.OnCompanyLoaded(__instance); }
            catch (Exception e) { Plugin.Log.LogError("Post-load facility unlock check failed: " + e); }
        }
    }

    // For a minute after a new game starts, keep the removed unlocks removed in case setup re-adds them.
    [HarmonyPatch(typeof(Manager.ObjectInfoManager), "Update")]
    internal static class LatePassPatch
    {
        private static float next;

        private static void Postfix()
        {
            if (AllCompaniesRule.Pending.Count == 0 || UnityEngine.Time.unscaledTime < next) return;
            next = UnityEngine.Time.unscaledTime + 2f;
            try
            {
                foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(Game.Company)))
                    AllCompaniesRule.StripLive(o as Game.Company, "during setup");
                if (NewGamePatch.StartedAt > 0f && UnityEngine.Time.unscaledTime - NewGamePatch.StartedAt > 60f)
                {
                    AllCompaniesRule.Pending.Clear();
                    Plugin.Log.LogInfo("Starting-tech unlock removal finished.");
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Late unlock removal failed: " + e);
                AllCompaniesRule.Pending.Clear();
            }
        }
    }

    // Facilities that vanilla lets everyone build without research are locked here (FacilityBaseDescriptor.isLocked,
    // the flag Company.IsUnlockFacility checks). The research that unlocks each one comes from Teddit
    // (RealisticRockets\research.yaml). The game only applies a research's unlocks when it completes, and on the first
    // load after launch Teddit patches the research data only after the companies have loaded, so for a while after
    // every load this class also grants the facility unlocks of research each company has already finished.
    internal static class FacilityLocks
    {
        internal const string DefaultList =
            "module_metalmining,module_icemining,module_raremining,module_fuel," +
            "build_siliconmine,build_co2mine,build_fuelmine,build_hydrogenmine,build_nitrogenmine,build_noblegasmine,build_oxygenmine," +
            "module_construction,build_space_construction,module_space_construction_cargo,build_space_drydock,build_space_fuel," +
            "module_habitat,build_veh_assembly,module_station_drydock," +
            "build_electrolysis,build_fuel,module_station_fuel_prod," +
            "build_power_battery,module_station_power_batery,module_power,build_earthnuke,build_earthhe3," +
            "build_carbon_deposition,build_co2_deposition,build_hel3_deposition,build_hydrogen_deposition,build_metal_deposition," +
            "build_nitrogen_deposition,build_noblegas_deposition,build_oxygen_deposition,build_raremetal_deposition," +
            "build_silicon_deposition,build_uran_deposition";

        internal static float GrantUntil;
        private static Dictionary<string, Data.ScriptableObject.FacilityBaseDescriptor> facilities;
        private static FieldInfo fLocked, fDict;
        private static bool reported, warnedUnreached;

        private static void Resolve()
        {
            if (fLocked == null) fLocked = AccessTools.Field(typeof(Data.ScriptableObject.FacilityBaseDescriptor), "isLocked");
            if (fDict == null) fDict = AccessTools.Field(typeof(Game.Company), "dictionaryUnlockData");
            if (facilities != null && facilities.Count > 0) return;
            facilities = new Dictionary<string, Data.ScriptableObject.FacilityBaseDescriptor>(StringComparer.Ordinal);
            foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(Data.ScriptableObject.FacilityBaseDescriptor)))
            {
                Data.ScriptableObject.FacilityBaseDescriptor f = o as Data.ScriptableObject.FacilityBaseDescriptor;
                if (f == null) continue;
                string id = null;
                try { id = f.ID; } catch { }
                if (!string.IsNullOrEmpty(id) && !facilities.ContainsKey(id)) facilities[id] = f;
            }
        }

        // Idempotent; cheap enough to call every few seconds.
        internal static void EnsureLocked()
        {
            if (!Plugin.LockEnabled.Value) return;
            Resolve();
            if (fLocked == null || facilities.Count == 0) return;
            int newly = 0;
            List<string> missing = new List<string>();
            foreach (string id in StartingTechStripper.ToSet(Plugin.LockFacilities.Value))
            {
                Data.ScriptableObject.FacilityBaseDescriptor f;
                if (!facilities.TryGetValue(id, out f)) { missing.Add(id); continue; }
                if (!(bool)fLocked.GetValue(f)) { fLocked.SetValue(f, true); newly++; }
            }
            if (newly > 0 || !reported)
            {
                reported = true;
                Plugin.Log.LogInfo("Facility locks: " + newly + " facilities locked behind research" +
                    (missing.Count > 0 ? "; not found: " + string.Join(", ", missing.ToArray()) : "") + ".");
            }
        }

        internal static void OnCompanyLoaded(Game.Company c)
        {
            if (!Plugin.LockEnabled.Value) return;
            EnsureLocked();
            Grant(c, "after load");
            GrantUntil = UnityEngine.Time.unscaledTime + 90f;
        }

        // Adds the facility unlocks of the company's completed research that it is missing.
        internal static void Grant(Game.Company c, string when)
        {
            if (c == null || c.ID == null) return;
            Resolve();
            Dictionary<EActionUnlock, List<string>> dict = fDict != null ? fDict.GetValue(c) as Dictionary<EActionUnlock, List<string>> : null;
            if (dict == null) return;
            List<string> list;
            if (!dict.TryGetValue(EActionUnlock.UnlockFacility, out list) || list == null)
            {
                list = new List<string>();
                dict[EActionUnlock.UnlockFacility] = list;   // IsUnlockFacility indexes this key directly
            }
            object rm = null;
            try { rm = c.ResearchManager; } catch { }
            FieldInfo fDone = rm != null ? AccessTools.Field(rm.GetType(), "completedResearch") : null;
            IEnumerable done = fDone != null ? fDone.GetValue(rm) as IEnumerable : null;
            if (done == null) return;

            List<string> added = new List<string>();
            foreach (object o in done)
            {
                ResearchDefinition rd = o as ResearchDefinition;
                if (rd == null) continue;
                foreach (UnlockData u in AllCompaniesRule.UnlocksOf(rd))
                {
                    if (u.actionUnlock != EActionUnlock.UnlockFacility) continue;
                    foreach (string id in AllCompaniesRule.EntriesOf(u))
                    {
                        if (!facilities.ContainsKey(id) || list.Contains(id)) continue;
                        if (AllCompaniesRule.IsPendingStrip(c.ID, EActionUnlock.UnlockFacility, id)) continue;
                        list.Add(id);
                        added.Add(id);
                    }
                }
            }
            if (added.Count > 0)
                Plugin.Log.LogInfo(c.ID + ": granted facility unlocks of completed research (" + when + "): " + string.Join(", ", added.ToArray()));
        }

        // Warns once about locked facilities that no research unlocks (they would be unbuildable for good).
        internal static void CheckReachable()
        {
            if (warnedUnreached) return;
            warnedUnreached = true;
            HashSet<string> unlockable = new HashSet<string>();
            foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(ResearchDefinition)))
            {
                ResearchDefinition rd = o as ResearchDefinition;
                if (rd == null) continue;
                foreach (UnlockData u in AllCompaniesRule.UnlocksOf(rd))
                    if (u.actionUnlock == EActionUnlock.UnlockFacility)
                        foreach (string id in AllCompaniesRule.EntriesOf(u)) unlockable.Add(id);
            }
            List<string> orphans = new List<string>();
            foreach (string id in StartingTechStripper.ToSet(Plugin.LockFacilities.Value))
                if (!unlockable.Contains(id)) orphans.Add(id);
            if (orphans.Count > 0)
                Plugin.Log.LogWarning("Facility locks: no research unlocks " + string.Join(", ", orphans.ToArray()) +
                    " (check TedditMods\\RealisticRockets\\research.yaml). They cannot be built until one does.");
            else
                Plugin.Log.LogInfo("Facility locks: every locked facility is unlocked by some research.");
        }
    }

    // Keeps the locks applied and, for 90 s after each load, grants unlocks of finished research (see FacilityLocks).
    [HarmonyPatch(typeof(Manager.ObjectInfoManager), "Update")]
    internal static class FacilityLockPass
    {
        private static float nextLock, nextGrant;
        private static bool checkedReach;

        private static void Postfix()
        {
            if (!Plugin.LockEnabled.Value) return;
            float now = UnityEngine.Time.unscaledTime;
            try
            {
                if (now >= nextLock)
                {
                    nextLock = now + 5f;
                    FacilityLocks.EnsureLocked();
                }
                if (now < FacilityLocks.GrantUntil && now >= nextGrant)
                {
                    nextGrant = now + 3f;
                    foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(Game.Company)))
                        FacilityLocks.Grant(o as Game.Company, "after research data patched");
                    if (!checkedReach && FacilityLocks.GrantUntil - now < 60f)
                    {
                        checkedReach = true;   // by now Teddit has patched the research
                        FacilityLocks.CheckReachable();
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Facility lock pass failed: " + e);
                FacilityLocks.GrantUntil = 0f;
            }
        }
    }
}
