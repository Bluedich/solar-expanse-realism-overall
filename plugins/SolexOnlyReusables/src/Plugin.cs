// Starting Tech Rules (folder and GUID keep the old name, Solex-Only Reusable Rockets; see README.md for every rule)
// BepInEx 5 plugin for Solar Expanse.
//
// Besides the starting-tech edits below (all-companies, per-company and Solex-only rules), FacilityLocks puts
// facilities that vanilla lets everyone build without research behind research (every game, saves included).
//
// On a NEW game only, removes the "Reusable Launch Vehicles" research
// (research_lv_main3 -> Falcon) from every company's starting tech
// except Solex, so the others have to research it themselves. Eagle moves to its own research
// (research_lv_main2, Superheavy Launch), which nobody starts with.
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
        public const string Name = "Starting Tech Rules";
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
        internal static ConfigEntry<string> TreeRequirements;
        internal static ConfigEntry<string> TreeDisplayParents;
        internal static ConfigEntry<string> TreeBorrowIcons;
        internal static ConfigEntry<string> StartLaunchVehicles;
        internal static ConfigEntry<string> StartStationNames;
        internal static ConfigEntry<bool> StationFreeConstruction;
        internal static ConfigEntry<string> TreeSwapRoot;
        internal static ConfigEntry<string> TreeMoveUnlocks;
        internal static ConfigEntry<string> LockKeepFree;
        internal static ConfigEntry<string> LockUnlock;
        internal static ConfigEntry<int> StartSupplyDays;
        internal static ConfigEntry<bool> CyclicalFromStart;
        internal static ConfigEntry<bool> RemoveSpaceDock;
        internal static ConfigEntry<string> FirstOrbitLaunchVehicle;
        internal static ConfigEntry<bool> DebugEnabled;
        internal static ConfigEntry<double> DebugStartMoney;
        internal static ConfigEntry<bool> DebugHiddenResearch;
        internal static ConfigEntry<string> DebugDonor;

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
                "(see Teddit's dump/research.yaml). research_lv_main3 = Reusable Launch Vehicles (Falcon).");
            VehicleIds = Config.Bind("General", "VehicleIds", "id_Rocket_RocketType3,id_Rocket_RocketType4",
                "Comma-separated launch vehicle IDs to re-lock for those companies (see dump/launch_vehicles.yaml). " +
                "id_Rocket_RocketType3 = Falcon, id_Rocket_RocketType4 = Eagle. The companies in AllowedCompanies keep only " +
                "those that a research they start with unlocks (see [TechTree] MoveUnlocks: Solex keeps Falcon, not Eagle).");
            MaxStartYear = Config.Bind("General", "MaxStartYear", 2030,
                "Only apply to starts on or before this year (later epochs keep vanilla tech). 0 = apply to every start.");
            RemoveForAll = Config.Bind("AllCompanies", "RemoveResearch",
                "research_power_solar1,research_mine_1,research_lifesup_9,research_agriculture_1,SubBranch_Material,research_launch_pad",
                "Research removed from EVERY company's starting tech (Solex included), together with the facilities, " +
                "bonuses etc. it unlocked. Comma-separated research IDs, or a research sub-branch name for the whole branch. " +
                "Defaults: Solar Cell Arrays, In-Situ Resource Utilization, Planetary Habitats, Space Farming, every Materials tech, Launch Pad.");
            PerCompanyRemove = Config.Bind("PerCompany", "RemoveResearch",
                "Solex:research_lv_upgr3,Solex:research_observation_3,NASA:research_lv_upgr1,ESA:research_lv_upgr1,ESA:research_lifesup_1",
                "Starting research removed from one company, with its unlocks (and dependents if RemoveDependents). " +
                "Format Company:researchId, comma-separated. Company can also be * (every company) or !Name (every company " +
                "except Name); the World Government is never included. Default: Solex loses Improved Reusable Rockets and " +
                "Space Telescopes (telescopes, observation and navigation satellites: agency work; it still gets the telescope " +
                "First Orbit hands out); NASA and ESA lose Improved Stack Assembly " +
                "(with Realistic Spacecraft, half the build cost and time of every launch vehicle and spacecraft: their rockets were the expensive ones); ESA loses Crewed Flight (it has never flown " +
                "its own crew vehicle).");
            PerCompanyAdd = Config.Bind("PerCompany", "AddResearch",
                "Solex:research_commsats,!Solex:research_station_modular,NASA:research_sc_centaur,ESA:research_sc_centaur,CNSA:research_sc_centaur,NASA:research_sc_perseus,CNSA:research_sc_perseus",
                "Research given to one company at the start, with its unlocks. Skipped (with a warning) if the company lacks a " +
                "prerequisite. Same format as RemoveResearch. Default: Solex gets Communication Satellites; every other " +
                "company starts with Modular Microgravity Infrastructure (space-station experience); NASA, ESA and CNSA start with the Centaur research (a hydrolox upper stage in service in 2020) and NASA and CNSA with Perseus (robotic landers).");
            RemoveDependents = Config.Bind("AllCompanies", "RemoveDependents", true,
                "Also remove starting research that requires a removed one (e.g. CNSA's Regolith Sifting needs ISRU). " +
                "If false, a company with such research is skipped instead, to keep its tech tree consistent.");

            LockEnabled = Config.Bind("FacilityLocks", "Enabled", true,
                "Lock the facilities below so they need research. Applies to every game, saves included (facilities already " +
                "built stay). Which research unlocks each one is set in TedditMods\\RealisticRockets\\research.yaml.");
            LockFacilities = Config.Bind("FacilityLocks", "Facilities", FacilityLocks.DefaultList,
                "Comma-separated facility/module IDs that are buildable without research in vanilla and are locked here. " +
                "Every facility that some research unlocks is locked as well, whether or not it is listed. " +
                "A company can build one once a research it has finished unlocks it.");
            LockKeepFree = Config.Bind("FacilityLocks", "KeepFree", FacilityLocks.DefaultFree,
                "Comma-separated facility IDs that are never locked here, even if some research unlocks them: the ground " +
                "mines and extractors, the vehicle assembly and Construction Equipment (nothing can be built without it, " +
                "on Earth either). Their realistic staff and build costs already make them hard to use early.");
            LockUnlock = Config.Bind("FacilityLocks", "Unlock", FacilityLocks.DefaultUnlock,
                "Comma-separated facility IDs that vanilla locks behind research and that everyone can build here without " +
                "any research. Default: the Carbon Power Plant (Carbon Release in vanilla): burning fuel for power is the " +
                "oldest power technology there is. Remove its unlock from research.yaml as well, or it is locked again.");
            TreeRequirements = Config.Bind("TechTree", "Requirements",
                "research_station_modular=research_category_lifesup;research_lifesup_9=research_station_modular;research_lifesup_8=research_station_modular;" +
                "research_lv_alice=research_lv_main1;research_lv_main3=research_lv_main1;research_lv_main2=research_lv_main3;" +
                "research_lv_upgr3=research_lv_main2;research_lv2_chemadvanced=research_chem_main6+research_lv_upgr3;" +
                "research_lv_moduleconstruction=research_lv_main2+research_lifesup_12;research_commsats=research_category_observation;research_sc_helios=research_sc_centaur+research_lv_main2;research_sc_orion=research_category_sc;research_sc_hermes=research_sc_orion",
                "Research prerequisites set by the plugin, so they are already in place when a new game's starting tech is " +
                "edited (Teddit applies research.yaml later). Format research=req1+req2, separated by ';'. Keep in step " +
                "with research.yaml, which sets the same prerequisites for the tree display.");
            TreeSwapRoot = Config.Bind("TechTree", "SwapRoot", "research_lifesup_9>research_station_modular",
                "old>new: the new research takes the old one's place as a branch root of the research tree (showInTree, stage, " +
                "position) and the old one becomes a normal node. Default: Modular Microgravity Infrastructure replaces " +
                "Planetary Habitats as the root of the Colonization branch. Empty = off.");
            TreeMoveUnlocks = Config.Bind("TechTree", "MoveUnlocks", "id_Rocket_RocketType4:research_lv_main3>research_lv_main2",
                "Moves an unlock from one research to another, and un-hides the target research if vanilla hides it. Format " +
                "unlockedId:fromResearch>toResearch, separated by ';'. Default: Eagle moves from Reusable Launch Vehicles to " +
                "Superheavy Launch (a research vanilla leaves unused). Keep in step with research.yaml. Empty = off.");
            TreeDisplayParents = Config.Bind("TechTree", "DisplayParents", TreeDisplay.DefaultList,
                "Where a research is drawn in the research tree, without changing what it requires. Format child>parent, " +
                "separated by ';': the child is drawn as a branch of the parent instead of under one of its real " +
                "prerequisites (the tech panel still lists those). Optional @n sets the child's order among the parent's " +
                "branches (the game's subStage; lower is higher up, most research has -1). Both must be in the same " +
                "sub-branch. Default: only orders the Launch Vehicles branch (every parent listed is a real prerequisite). Empty = off.");
            TreeBorrowIcons = Config.Bind("TechTree", "BorrowIcons", "research_orbital_datacenters=research_commsats;research_sc_perseus=spacecraft_chem_lander;research_sc_centaur=spacecraft_chem_mid;research_sc_artemis=spacecraft_chem_heavylander",
                "A research without an icon takes another one's. Format research=iconSource, separated by ';'. Teddit gives a " +
                "research it creates an icon only from an image file. Default: Orbital Data Centres (created by Realistic " +
                "Rockets) shows the Communication Satellites icon; the Perseus, Centaur and Artemis researches show the picture of " +
                "their spacecraft (the source may be a spacecraft id instead of a research). Empty = off.");

            StartLaunchVehicles = Config.Bind("StartAssets", "LaunchVehicles", "NASA:id_Rocket_RocketType3",
                "Launch vehicles a company owns on Earth at the start of a new game, whether or not it can build them. " +
                "Format Company:launchVehicleId or Company:launchVehicleId*count, comma-separated. Default: NASA has one " +
                "Falcon (the Falcon 9 flights it buys from SpaceX). Empty = off.");
            StartStationNames = Config.Bind("StartAssets", "StationNames", "NASA=ISS (Unity);Roscosmos=ISS (Zvezda);CNSA=Tiangong",
                "Names of the stations the companies start a new game with (placed by Realistic Rockets' " +
                "facility_placements.yaml). Format Company=name, separated by ';'. The game shows names in capitals. Empty = off.");

            StartSupplyDays = Config.Bind("StartAssets", "SupplyDays", 365,
                "The player starts a new game with the supplies its staff on Earth eat in this many days (only the player's " +
                "staff eat). 0 = off.");

            StationFreeConstruction = Config.Bind("Stations", "FreeConstruction", false,
                "Vanilla gives every space station a hidden, free Orbital Construction facility, so modules can be built on " +
                "any station from the first day. false = it is switched off: a station grows by modules delivered as cargo " +
                "until it has a Construction Module (In-Orbit Production). true = vanilla. Applies to saves too.");

            CyclicalFromStart = Config.Bind("Missions", "CyclicalFromStart", true,
                "Every company can plan cyclical (repeating) missions from the first day. false = vanilla: they come as a " +
                "reward of the Space Dock contract, which needs an orbital shipyard (In-Orbit Production here). Applies to " +
                "saves too; switching it off does not take the unlock back from a game that already has it.");

            RemoveSpaceDock = Config.Bind("Contracts", "RemoveSpaceDock", true,
                "Take the Space Dock contract out of the contract chain: Lunar Landing opens Moonbase Alpha directly and " +
                "hands out Space Dock's part of Humans on Mars. A company that has Space Dock active gets it cancelled and " +
                "moves on; one that completed it is not touched. Its money reward is dropped. false = vanilla chain (restart " +
                "the game after changing it); keep [Missions] CyclicalFromStart on while this is on, since Space Dock was the " +
                "only source of cyclical missions.");
            FirstOrbitLaunchVehicle = Config.Bind("Contracts", "FirstOrbitLaunchVehicle", "id_Rocket_RocketType7",
                "The rocket the First Orbit contract hands out with its space telescope, when a company accepts it. Vanilla " +
                "gives a Sparrow (10 t); the telescope is a 25 t module here (Realistic Rockets), so the default is the Hawk " +
                "(id_Rocket_RocketType7, 25 t). Empty = vanilla. Contracts already accepted keep what they handed out.");

            DebugEnabled = Config.Bind("DebugAgency", "Enabled", true,
                "Show the Debug Agency on the new-game screen: a sixth, player-only company for testing, with every research " +
                "finished and StartMoney in the bank. Games already started with it keep working when this is off.");
            DebugStartMoney = Config.Bind("DebugAgency", "StartMoney", 100000000000d,
                "The Debug Agency's starting money, in dollars as the game shows them. It is used as written: neither the " +
                "difficulty setting nor Realistic Economy's MoneyScale changes it.");
            DebugHiddenResearch = Config.Bind("DebugAgency", "IncludeHiddenResearch", false,
                "Also finish the research the game hides (isLocked: cut content that nothing unlocks). Off by default, so the " +
                "Debug Agency has exactly what a company that finished the whole research tree would have.");
            DebugDonor = Config.Bind("DebugAgency", "Donor", "NASA",
                "The company the Debug Agency is copied from: its scene object, its settings and its entry in the start save " +
                "(ship designs, interface unlocks). Ships, rockets, missions and research in progress are not copied.");

            Harmony h = new Harmony(Guid);
            foreach (Type t in new[] { typeof(NewGamePatch), typeof(PostLoadPatch), typeof(LatePassPatch), typeof(FacilityLockPass), typeof(TreeDisplay), typeof(StationConstructionPass), typeof(CyclicalMissionPass), typeof(SpaceDockContractPass), typeof(SpaceDockFinishPatch), typeof(FirstOrbitGiftPass), typeof(ResearchIconPass),
                typeof(DebugAgencyMenuPatch), typeof(DebugAgencyScenePatch), typeof(DebugAgencyStartSavePatch),
                typeof(DebugAgencyReferencePatch), typeof(DebugAgencyTextPatch) })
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
            try { TechTree.Apply(); } catch (Exception e) { Plugin.Log.LogError("Tech tree changes failed: " + e); }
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
            StartAssets.Begin();
            EarthStart.Begin();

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
                    List<string> lost = RemoveUngrantedVehicles(company, id, vehicleIds);
                    Plugin.Log.LogInfo(id + ": allowed, keeps its starting launch-vehicle research" +
                        (lost.Count > 0 ? "; vehicles no research it starts with unlocks were removed: " + string.Join(", ", lost.ToArray()) : "") + ".");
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

        // Takes back the vehicles in vehicleIds that no research the company starts with unlocks (Eagle for Solex, now
        // that Superheavy Launch unlocks it). Uses the live research data, which TechTree.Apply has already changed.
        private static List<string> RemoveUngrantedVehicles(CompanyDataSave company, string id, HashSet<string> vehicleIds)
        {
            HashSet<string> granted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            ResearchDataToSave research = company.researchDataToSave;
            if (research != null && research.completeResearch != null)
                foreach (ResearchDefinitionSave s in research.completeResearch)
                {
                    if (s == null || s.id == null) continue;
                    ResearchDefinition rd = null;
                    try { rd = s; } catch { }
                    if (rd == null) continue;
                    foreach (UnlockData u in AllCompaniesRule.UnlocksOf(rd))
                        if (u.actionUnlock == EActionUnlock.UnlockVehicleType)
                            foreach (string e in AllCompaniesRule.EntriesOf(u)) granted.Add(e);
                }
            List<string> lost = new List<string>();
            foreach (string v in vehicleIds) if (!granted.Contains(v)) lost.Add(v);
            if (lost.Count == 0) return lost;

            List<string> unlocked;
            if (company.dictionaryUnlockData != null &&
                company.dictionaryUnlockData.TryGetValue(EActionUnlock.UnlockVehicleType, out unlocked) && unlocked != null)
                unlocked.RemoveAll(delegate (string v) { return v != null && lost.Contains(v); });

            // Also keep them removed on the live company while the game sets up (StripLive).
            List<KeyValuePair<EActionUnlock, string>> pend;
            if (!AllCompaniesRule.Pending.TryGetValue(id, out pend))
            {
                pend = new List<KeyValuePair<EActionUnlock, string>>();
                AllCompaniesRule.Pending[id] = pend;
            }
            foreach (string v in lost) pend.Add(new KeyValuePair<EActionUnlock, string>(EActionUnlock.UnlockVehicleType, v));
            return lost;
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

        internal static bool IsAllowedId(string companyId, List<string> allowed) { return companyId != null && IsAllowed(companyId, allowed); }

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
                done.Add(rid);
                List<string> names = Give(company, id, rd);
                Plugin.Log.LogInfo(id + ": given starting research " + rid + " (unlocks: " + string.Join(", ", names.ToArray()) + ").");
            }
        }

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
            // An unlock that a research the company has finished still grants stays, even if a removed research
            // granted it too. Uses the live research data, so it also covers unlocks Teddit adds after the start.
            HashSet<string> stillGranted = new HashSet<string>();
            object rm = null;
            try { rm = c.ResearchManager; } catch { }
            FieldInfo fDone = rm != null ? AccessTools.Field(rm.GetType(), "completedResearch") : null;
            IEnumerable done = fDone != null ? fDone.GetValue(rm) as IEnumerable : null;
            if (done != null)
                foreach (object o in done)
                {
                    ResearchDefinition rd = o as ResearchDefinition;
                    if (rd == null) continue;
                    foreach (UnlockData u in Unlocks(rd))
                        foreach (string e in Entries(u)) stillGranted.Add(u.actionUnlock + ":" + e);
                }
            List<string> removed = new List<string>();
            foreach (KeyValuePair<EActionUnlock, string> kv in pending)
            {
                if (stillGranted.Contains(kv.Key + ":" + kv.Value)) continue;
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

        private static void Prefix()
        {
            try { TechTree.Apply(); } catch (Exception e) { Plugin.Log.LogError("Tech tree changes failed: " + e); }
        }

        private static void Postfix(Game.Company __instance)
        {
            try { AllCompaniesRule.StripLive(__instance, "after load"); AllCompaniesRule.GrantLive(__instance); }
            catch (Exception e) { Plugin.Log.LogError("Post-load unlock removal failed: " + e); }
            StartAssets.OnCompanyLoaded();
            EarthStart.OnCompanyLoaded();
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

    // Things a company owns at the start of a NEW game that neither the start save nor Teddit can provide: launch
    // vehicles on Earth and the names of the starting stations. Runs once the companies have loaded; the stations are
    // placed by Teddit a little later (facility_placements.yaml), so naming keeps trying for a few minutes.
    internal static class StartAssets
    {
        private static bool pending, rocketsDone;
        private static float loadedAt, next;
        private static PropertyInfo pLoading;
        private static readonly HashSet<string> named = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal static void Begin() { pending = true; rocketsDone = false; loadedAt = 0f; named.Clear(); }
        internal static void OnCompanyLoaded() { if (pending) loadedAt = UnityEngine.Time.unscaledTime; }

        internal static void Tick(float now)
        {
            if (!pending || loadedAt <= 0f || now < next || now - loadedAt < 5f) return;
            next = now + 2f;
            try
            {
                if (pLoading == null)   // by reflection: touching LoadSaveManager directly needs more Sirenix references
                    pLoading = AccessTools.Property(AccessTools.TypeByName("Manager.LoadSaveManager"), "OnExtractAllFromSaveData");
                if (pLoading != null && (bool)pLoading.GetValue(null, null)) return;
                List<Game.Info.ObjectInfo> bodies = new List<Game.Info.ObjectInfo>();
                foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(Game.Info.ObjectInfo)))
                {
                    Game.Info.ObjectInfo oi = o as Game.Info.ObjectInfo;
                    if (oi != null && oi.gameObject.scene.IsValid()) bodies.Add(oi);
                }
                List<Game.Company> companies = new List<Game.Company>();
                foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(Game.Company)))
                {
                    Game.Company c = o as Game.Company;
                    if (c != null && c.gameObject.scene.IsValid() && !string.IsNullOrEmpty(c.ID)) companies.Add(c);
                }
                if (bodies.Count == 0 || companies.Count == 0) return;

                if (!rocketsDone) { rocketsDone = true; AddRockets(bodies, companies); }
                bool allNamed = NameStations(bodies);
                if (allNamed) pending = false;
                else if (now - loadedAt > 180f)
                {
                    pending = false;
                    Plugin.Log.LogWarning("Start assets: some stations in [StartAssets] StationNames were not found to name.");
                }
            }
            catch (Exception e)
            {
                pending = false;
                Plugin.Log.LogError("Start assets failed: " + e);
            }
        }

        private static Game.Company Find(List<Game.Company> companies, string name)
        {
            List<string> one = new List<string>(); one.Add(name);
            foreach (Game.Company c in companies) if (StartingTechStripper.IsAllowedId(c.ID, one)) return c;
            return null;
        }

        // Company:launchVehicleId[*count], comma-separated. Always on Earth.
        private static void AddRockets(List<Game.Info.ObjectInfo> bodies, List<Game.Company> companies)
        {
            string cfg = (Plugin.StartLaunchVehicles.Value ?? "").Trim();
            if (cfg.Length == 0) return;
            Game.Info.ObjectInfo earth = null;
            foreach (Game.Info.ObjectInfo oi in bodies)
                if (string.Equals(oi.TrueObjectName, "EARTH", StringComparison.OrdinalIgnoreCase)) { earth = oi; break; }
            if (earth == null) { Plugin.Log.LogWarning("Start assets: Earth not found; no launch vehicles added."); return; }
            foreach (string part in cfg.Split(','))
            {
                string[] kv = part.Trim().Split(':');
                if (kv.Length != 2) continue;
                string[] idCount = kv[1].Split('*');
                string lvId = idCount[0].Trim();
                int count = 1;
                if (idCount.Length > 1) int.TryParse(idCount[1].Trim(), out count);
                Game.Company c = Find(companies, kv[0].Trim());
                Data.ScriptableObject.LaunchVehicleType type = null;
                foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(Data.ScriptableObject.LaunchVehicleType)))
                {
                    Data.ScriptableObject.LaunchVehicleType t = o as Data.ScriptableObject.LaunchVehicleType;
                    if (t != null && t.ID == lvId) { type = t; break; }
                }
                if (c == null || type == null)
                {
                    Plugin.Log.LogWarning("Start assets: " + part.Trim() + " skipped (" + (c == null ? "company not in this game" : "launch vehicle not found") + ").");
                    continue;
                }
                for (int i = 0; i < count; i++) earth.AddRocket(type, earth, c, null, null);
                Game.ObjectInfoDataScripts.ObjectInfoData data = earth.GetObjectInfoData(c);
                if (data != null) data.MarkIsDirty(false);
                Plugin.Log.LogInfo("Start assets: " + c.ID + " starts with " + count + " x " + lvId + " on Earth.");
            }
        }

        // Company=name, separated by ';'. Names the company's station (the body a station core created). True when done.
        private static bool NameStations(List<Game.Info.ObjectInfo> bodies)
        {
            string cfg = (Plugin.StartStationNames.Value ?? "").Trim();
            if (cfg.Length == 0) return true;
            FieldInfo fList = AccessTools.Field(typeof(Game.Info.ObjectInfo), "objectsInfoData");
            FieldInfo fCompany = AccessTools.Field(typeof(Game.ObjectInfoDataScripts.ObjectInfoData), "company");
            if (fList == null || fCompany == null) { Plugin.Log.LogWarning("Start assets: station owner fields not found; stations not named."); return true; }
            bool all = true;
            foreach (string part in cfg.Split(';'))
            {
                string[] kv = part.Split('=');
                if (kv.Length != 2 || kv[0].Trim().Length == 0 || kv[1].Trim().Length == 0) continue;
                string who = kv[0].Trim();
                if (named.Contains(who)) continue;
                List<string> one = new List<string>(); one.Add(who);
                bool done = false;
                foreach (Game.Info.ObjectInfo oi in bodies)
                {
                    if (!oi.SpaceStationConstructionFacility || !string.IsNullOrEmpty(oi.CustomName)) continue;
                    IEnumerable list = fList.GetValue(oi) as IEnumerable;
                    if (list == null) continue;
                    foreach (object d in list)
                    {
                        Game.ObjectInfoDataScripts.ObjectInfoData data = d as Game.ObjectInfoDataScripts.ObjectInfoData;
                        if (data == null || data.ListFacility == null || data.ListFacility.Count == 0) continue;
                        Game.Company owner = fCompany.GetValue(data) as Game.Company;
                        if (owner == null || !StartingTechStripper.IsAllowedId(owner.ID, one)) continue;
                        oi.CustomName = kv[1].Trim();
                        Plugin.Log.LogInfo("Start assets: " + owner.ID + "'s station is named " + kv[1].Trim() + ".");
                        done = true;
                        break;
                    }
                    if (done) break;
                }
                if (done) named.Add(who); else all = false;
            }
            return all;
        }
    }

    // Research prerequisites and branch roots changed in code, so they hold before a new game's starting tech is edited
    // (Teddit applies research.yaml only after the companies have loaded on the first load after launch).
    internal static class TechTree
    {
        private static FieldInfo fReq, fShow, fStage, fSub, fUnlockList, fUnlockSingle, fLocked, fLockedUi;
        private static bool done;

        private static Dictionary<string, ResearchDefinition> All()
        {
            Dictionary<string, ResearchDefinition> all = new Dictionary<string, ResearchDefinition>(StringComparer.Ordinal);
            foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(ResearchDefinition)))
            {
                ResearchDefinition r = o as ResearchDefinition;
                if (r != null && r.ID != null && !all.ContainsKey(r.ID)) all[r.ID] = r;
            }
            return all;
        }

        // Idempotent. Logs only when it changes something.
        internal static void Apply()
        {
            if (fReq == null)
            {
                Type t = typeof(ResearchDefinition);
                fReq = AccessTools.Field(t, "requirementsResearch");
                fShow = AccessTools.Field(t, "showInTree");
                fStage = AccessTools.Field(t, "stage");
                fSub = AccessTools.Field(t, "subStage");
                fUnlockList = AccessTools.Field(t, "unlockDataList");
                fUnlockSingle = AccessTools.Field(t, "unlockData");
                fLocked = AccessTools.Field(t, "isLocked");
                fLockedUi = AccessTools.Field(t, "isLockedForUI");
            }
            if (fReq == null) return;
            Dictionary<string, ResearchDefinition> all = All();
            if (all.Count == 0) return;
            List<string> changed = new List<string>();

            string reqCfg = Plugin.TreeRequirements.Value ?? "";
            foreach (string entry in reqCfg.Split(';'))
            {
                string[] kv = entry.Split('=');
                if (kv.Length != 2) continue;
                ResearchDefinition rd;
                if (!all.TryGetValue(kv[0].Trim(), out rd)) { if (!done) Plugin.Log.LogWarning("Tech tree: research " + kv[0].Trim() + " not found."); continue; }
                List<ResearchDefinition> reqs = new List<ResearchDefinition>();
                bool ok = true;
                foreach (string r in kv[1].Split('+'))
                {
                    ResearchDefinition q;
                    if (r.Trim().Length == 0) continue;
                    if (!all.TryGetValue(r.Trim(), out q)) { ok = false; if (!done) Plugin.Log.LogWarning("Tech tree: research " + r.Trim() + " not found."); break; }
                    reqs.Add(q);
                }
                if (!ok) continue;
                ResearchDefinition[] cur = fReq.GetValue(rd) as ResearchDefinition[];
                if (SameSet(cur, reqs)) continue;
                fReq.SetValue(rd, reqs.ToArray());
                changed.Add(rd.ID + " now requires " + kv[1].Trim());
            }

            foreach (string entry in (Plugin.TreeMoveUnlocks.Value ?? "").Split(';'))
            {
                string[] kv = entry.Split(':');
                string[] ft = kv.Length == 2 ? kv[1].Split('>') : null;
                if (ft == null || ft.Length != 2) continue;
                ResearchDefinition from, to;
                if (!all.TryGetValue(ft[0].Trim(), out from) || !all.TryGetValue(ft[1].Trim(), out to))
                {
                    if (!done) Plugin.Log.LogWarning("Tech tree: MoveUnlocks research not found: " + entry.Trim());
                    continue;
                }
                if (MoveUnlock(from, to, kv[0].Trim()))
                    changed.Add(to.ID + " now unlocks " + kv[0].Trim() + " instead of " + from.ID);
            }

            string swap = (Plugin.TreeSwapRoot.Value ?? "").Trim();
            string[] sw = swap.Split('>');
            if (sw.Length == 2 && fShow != null && fStage != null && fSub != null)
            {
                ResearchDefinition oldRoot, newRoot;
                if (all.TryGetValue(sw[0].Trim(), out oldRoot) && all.TryGetValue(sw[1].Trim(), out newRoot))
                {
                    if ((bool)fShow.GetValue(oldRoot) && !(bool)fShow.GetValue(newRoot))
                    {
                        object st = fStage.GetValue(oldRoot), ss = fSub.GetValue(oldRoot);
                        fShow.SetValue(oldRoot, false);
                        fStage.SetValue(oldRoot, fStage.GetValue(newRoot));
                        fSub.SetValue(oldRoot, fSub.GetValue(newRoot));
                        fShow.SetValue(newRoot, true);
                        fStage.SetValue(newRoot, st);
                        fSub.SetValue(newRoot, ss);
                        changed.Add(newRoot.ID + " replaces " + oldRoot.ID + " as a tree branch root");
                    }
                }
                else if (!done) Plugin.Log.LogWarning("Tech tree: SwapRoot research not found: " + swap);
            }
            done = true;
            if (changed.Count > 0) Plugin.Log.LogInfo("Tech tree: " + string.Join("; ", changed.ToArray()) + ".");
        }

        private static bool Unlocks(UnlockData u, string id)
        {
            if (u == null || u.actionUnlock == EActionUnlock.None || u.actionUnlock == EActionUnlock.UnlockBonus) return false;
            if (u.parameter1 == id) return true;
            return u.id_ComponentOrOther != null && Array.IndexOf(u.id_ComponentOrOther, id) >= 0;
        }

        // Research completion applies unlockDataList; unlockData is the entry the game's look-ups read first.
        // Idempotent: returns false when there is nothing left to change.
        private static bool MoveUnlock(ResearchDefinition from, ResearchDefinition to, string id)
        {
            if (fUnlockList == null || fUnlockSingle == null) return false;
            bool did = false;
            if (fLocked != null && (bool)fLocked.GetValue(to)) { fLocked.SetValue(to, false); did = true; }
            if (fLockedUi != null && (bool)fLockedUi.GetValue(to)) { fLockedUi.SetValue(to, false); did = true; }

            UnlockData[] src = fUnlockList.GetValue(from) as UnlockData[];
            List<UnlockData> keep = new List<UnlockData>(), moved = new List<UnlockData>();
            if (src != null)
                foreach (UnlockData u in src) { if (Unlocks(u, id)) moved.Add(u); else keep.Add(u); }
            UnlockData single = fUnlockSingle.GetValue(from) as UnlockData;
            if (Unlocks(single, id))
            {
                if (moved.Count == 0) moved.Add(single);
                UnlockData first = null;
                foreach (UnlockData u in keep) if (u != null && u.actionUnlock != EActionUnlock.None) { first = u; break; }
                if (first != null) fUnlockSingle.SetValue(from, first);
                else
                {
                    UnlockData none = new UnlockData();
                    none.actionUnlock = EActionUnlock.None;
                    fUnlockSingle.SetValue(from, none);
                }
                did = true;
            }
            if (moved.Count == 0) return did;
            if (src != null) fUnlockList.SetValue(from, keep.ToArray());

            List<UnlockData> dst = new List<UnlockData>();
            UnlockData[] cur = fUnlockList.GetValue(to) as UnlockData[];
            if (cur != null)
                foreach (UnlockData u in cur)
                    if (u != null && u.actionUnlock != EActionUnlock.None && !Unlocks(u, id)) dst.Add(u);
            dst.Add(moved[0]);
            fUnlockList.SetValue(to, dst.ToArray());
            UnlockData toSingle = fUnlockSingle.GetValue(to) as UnlockData;
            if (toSingle == null || toSingle.actionUnlock == EActionUnlock.None) fUnlockSingle.SetValue(to, moved[0]);
            return true;
        }

        private static bool SameSet(ResearchDefinition[] cur, List<ResearchDefinition> want)
        {
            if (cur == null) return want.Count == 0;
            if (cur.Length != want.Count) return false;
            foreach (ResearchDefinition r in cur) if (!want.Contains(r)) return false;
            return true;
        }
    }

    // A research Teddit creates has an icon only if its YAML points to an image file. [TechTree] BorrowIcons gives
    // such a research another one's icon instead: the sprite, the landscape sprite and the sprite id that rich text
    // uses. The fields are copied (the getters are one-liners the JIT may inline), every second until done, as the
    // research appears only once Teddit has applied research.yaml. Research created later in the session keep theirs.
    [HarmonyPatch(typeof(ObjectInfoManager), "Update")]
    internal static class ResearchIconPass
    {
        private static FieldInfo fSprite, fLandscape, fSpriteId;
        private static readonly HashSet<string> done = new HashSet<string>(StringComparer.Ordinal);
        private static float next, interval = 1f, firstMiss = -1f;
        private static bool failed, warned;

        [HarmonyPriority(Priority.Last)]
        private static void Postfix()
        {
            if (failed) return;
            float now = UnityEngine.Time.unscaledTime;
            if (now < next) return;
            next = now + interval;
            try
            {
                string cfg = (Plugin.TreeBorrowIcons.Value ?? "").Trim();
                if (cfg.Length == 0) return;
                List<string[]> todo = new List<string[]>();
                foreach (string entry in cfg.Split(';'))
                {
                    string[] kv = entry.Split('=');
                    if (kv.Length == 2 && !done.Contains(kv[0].Trim())) todo.Add(new[] { kv[0].Trim(), kv[1].Trim() });
                }
                if (todo.Count == 0) return;
                int before = done.Count;
                if (fSprite == null)
                {
                    fSprite = AccessTools.Field(typeof(ResearchDefinition), "sprite");
                    fLandscape = AccessTools.Field(typeof(ResearchDefinition), "landscapeSprite");
                    fSpriteId = AccessTools.Field(typeof(ResearchDefinition), "spriteId");
                }
                Dictionary<string, ResearchDefinition> all = new Dictionary<string, ResearchDefinition>(StringComparer.Ordinal);
                foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(ResearchDefinition)))
                {
                    ResearchDefinition r = o as ResearchDefinition;
                    if (r != null && r.ID != null && !all.ContainsKey(r.ID)) all[r.ID] = r;
                }
                foreach (string[] t in todo)
                {
                    ResearchDefinition target, source;
                    if (!all.TryGetValue(t[0], out target)) continue;
                    if (!all.TryGetValue(t[1], out source))
                    {
                        // Not a research: a spacecraft, whose picture becomes the research's icon (as for the
                        // vanilla ship researches).
                        Manager.AllScriptableObjectManager so = SerializedMonoBehaviourSingleton<Manager.AllScriptableObjectManager>.Instance;
                        Data.ScriptableObject.SpacecraftType ship = so == null || so.AllSpacecraftType == null ? null : so.AllSpacecraftType.GetByID(t[1]);
                        if (ship == null || ship.RocketBackGround == null) continue;
                        done.Add(t[0]);
                        if ((UnityEngine.Object)(fSprite.GetValue(target) as UnityEngine.Sprite) != null) continue;   // it has its own
                        fSprite.SetValue(target, ship.RocketBackGround);
                        if (fLandscape != null) fLandscape.SetValue(target, ship.RocketBackGround);
                        if (fSpriteId != null) fSpriteId.SetValue(target, ship.RocketBackGround.name);
                        Plugin.Log.LogInfo("Tech tree: " + t[0] + " uses the picture of the spacecraft " + t[1] + ".");
                        continue;
                    }
                    done.Add(t[0]);
                    if ((UnityEngine.Object)(fSprite.GetValue(target) as UnityEngine.Sprite) != null) continue;   // it has its own
                    fSprite.SetValue(target, fSprite.GetValue(source));
                    if (fLandscape != null) fLandscape.SetValue(target, fLandscape.GetValue(source));
                    if (fSpriteId != null) fSpriteId.SetValue(target, fSpriteId.GetValue(source));
                    Plugin.Log.LogInfo("Tech tree: " + t[0] + " uses the icon of " + t[1] + ".");
                }
                // An entry whose research or source does not exist yet (Teddit creates research on a game load) is
                // retried, less often after each pass that resolved nothing: every second at first, every 10 s at most.
                if (done.Count > before) { interval = 1f; firstMiss = -1f; }
                else
                {
                    interval = Math.Min(10f, interval * 2f);
                    if (firstMiss < 0f) firstMiss = now;
                    else if (!warned && now - firstMiss > 600f)
                    {
                        // Only entries whose research exists: their icon source is missing (a missing research just
                        // means no game has been loaded yet, or the mod that creates it is not installed).
                        List<string> left = new List<string>();
                        foreach (string[] t in todo) if (!done.Contains(t[0]) && all.ContainsKey(t[0])) left.Add(t[0] + "=" + t[1]);
                        if (left.Count > 0)
                        {
                            warned = true;
                            Plugin.Log.LogWarning("Tech tree: no icon source found for " + string.Join(", ", left.ToArray()) +
                                " ([TechTree] BorrowIcons); still retrying every 10 s.");
                        }
                    }
                }
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Tech tree: borrowing research icons failed: " + e);
            }
        }
    }

    // The research window draws every research under one of its prerequisites: ResearchTreeTypeStageUIElement.SetData
    // gives each node, as branches, the research of the same sub-branch that lists it in requirementsResearch.
    // [TechTree] DisplayParents draws a research somewhere else without changing what it needs. While the window builds
    // its nodes, each listed research has its display parent as its only prerequisite; the real prerequisites are put
    // back when the outermost SetData returns (it is recursive), also if it throws.
    [HarmonyPatch]
    internal static class TreeDisplay
    {
        internal const string DefaultList =
            "research_lv_upgr1>research_lv_main1@1;research_lv_main3>research_lv_main1@2;" +
            "research_lv_moduleconstruction>research_lv_main2@1";

        private static int depth;
        private static bool resolved;
        private static FieldInfo fReq, fSub;
        private static readonly List<KeyValuePair<ResearchDefinition, ResearchDefinition>> pairs =
            new List<KeyValuePair<ResearchDefinition, ResearchDefinition>>();
        private static readonly List<KeyValuePair<ResearchDefinition, ResearchDefinition[]>> saved =
            new List<KeyValuePair<ResearchDefinition, ResearchDefinition[]>>();

        private static MethodBase TargetMethod()
        {
            Type t = AccessTools.TypeByName("ResearchTreeTypeStageUIElement");
            return t != null ? AccessTools.Method(t, "SetData") : null;
        }

        private static void Prefix()
        {
            if (depth++ != 0) return;
            try
            {
                Resolve();
                foreach (KeyValuePair<ResearchDefinition, ResearchDefinition> p in pairs)
                {
                    if (p.Key == null || p.Value == null) continue;
                    saved.Add(new KeyValuePair<ResearchDefinition, ResearchDefinition[]>(p.Key, fReq.GetValue(p.Key) as ResearchDefinition[]));
                    fReq.SetValue(p.Key, new[] { p.Value });
                }
            }
            catch (Exception e) { Plugin.Log.LogError("Tech tree display parents failed: " + e); }
        }

        private static void Finalizer()
        {
            if (depth > 0) depth--;
            if (depth != 0) return;
            foreach (KeyValuePair<ResearchDefinition, ResearchDefinition[]> s in saved)
                if (s.Key != null) fReq.SetValue(s.Key, s.Value);
            saved.Clear();
        }

        // Reads the config once. Research definitions are assets, so the references stay valid across loads.
        private static void Resolve()
        {
            if (resolved) return;
            Type t = typeof(ResearchDefinition);
            fReq = AccessTools.Field(t, "requirementsResearch");
            fSub = AccessTools.Field(t, "subStage");
            if (fReq == null) { resolved = true; Plugin.Log.LogWarning("Tech tree display: requirementsResearch not found; DisplayParents is off."); return; }
            Dictionary<string, ResearchDefinition> all = new Dictionary<string, ResearchDefinition>(StringComparer.Ordinal);
            foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(t))
            {
                ResearchDefinition r = o as ResearchDefinition;
                if (r != null && r.ID != null && !all.ContainsKey(r.ID)) all[r.ID] = r;
            }
            if (all.Count == 0) return;   // not loaded yet; try again on the next build
            resolved = true;
            List<string> done = new List<string>();
            foreach (string entry in (Plugin.TreeDisplayParents.Value ?? "").Split(';'))
            {
                string e = entry.Trim();
                if (e.Length == 0) continue;
                string order = null;
                int at = e.IndexOf('@');
                if (at >= 0) { order = e.Substring(at + 1).Trim(); e = e.Substring(0, at); }
                string[] kv = e.Split('>');
                ResearchDefinition child, parent;
                if (kv.Length != 2 || !all.TryGetValue(kv[0].Trim(), out child) || !all.TryGetValue(kv[1].Trim(), out parent))
                {
                    Plugin.Log.LogWarning("Tech tree display: cannot read DisplayParents entry '" + entry.Trim() + "' (unknown research?).");
                    continue;
                }
                if (child == parent || child.ShowInTree || child.ResearchSubType != parent.ResearchSubType)
                {
                    Plugin.Log.LogWarning("Tech tree display: " + child.ID + " cannot be drawn under " + parent.ID +
                        " (it is a branch root, or the two are in different sub-branches).");
                    continue;
                }
                int n;
                if (order != null && fSub != null && int.TryParse(order, out n)) fSub.SetValue(child, n);
                pairs.Add(new KeyValuePair<ResearchDefinition, ResearchDefinition>(child, parent));
                done.Add(child.ID + " under " + parent.ID);
            }
            if (done.Count > 0) Plugin.Log.LogInfo("Tech tree display: drawing " + string.Join("; ", done.ToArray()) + ".");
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
            "module_basemining,module_fuel," +
            "build_space_construction,module_space_construction_cargo,build_space_drydock,build_space_fuel," +
            "module_habitat,module_station_drydock,module_station_construction," +
            "build_electrolysis,build_fuel,module_station_fuel_prod," +
            "build_power_battery,module_station_power_batery,module_power";

        // Never locked, whatever research.yaml or the vanilla research data says: vanilla's In-Situ Resource Utilization
        // lists four of the mines as unlocks until Teddit has patched it, and a lock set then would outlive the patch.
        // Construction Equipment is here because nothing can be built on a body without it, Earth included.
        internal const string DefaultFree =
            "build_metalmine,build_icemine,build_raremine,build_carbonmine,build_siliconmine,build_co2mine,build_fuelmine," +
            "build_hydrogenmine,build_nitrogenmine,build_noblegasmine,build_oxygenmine,build_veh_assembly,module_construction";

        // Locked in vanilla, free here: see [FacilityLocks] Unlock.
        internal const string DefaultUnlock = "build_power_carbon";

        internal static float GrantUntil;
        private static float nextScan;
        private static Dictionary<string, Data.ScriptableObject.FacilityBaseDescriptor> facilities;
        private static FieldInfo fLocked, fDict;
        private static bool reported, warnedUnreached;

        private static void Resolve()
        {
            if (fLocked == null) fLocked = AccessTools.Field(typeof(Data.ScriptableObject.FacilityBaseDescriptor), "isLocked");
            if (fDict == null) fDict = AccessTools.Field(typeof(Game.Company), "dictionaryUnlockData");
            // Teddit creates the facilities its mods add (e.g. module_commsat) only when it applies its YAML, which can be
            // after the first scan, so the scan is repeated every few seconds for a while after each load.
            float now = UnityEngine.Time.unscaledTime;
            bool rescan = now < GrantUntil && now >= nextScan;
            if (facilities != null && facilities.Count > 0 && !rescan) return;
            nextScan = now + 3f;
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

        // Facilities that were not locked when the plugin first looked (vanilla state). The World Government keeps them.
        internal static HashSet<string> VanillaFree;

        // Facility IDs that some research unlocks.
        internal static HashSet<string> ResearchUnlockable()
        {
            HashSet<string> set = new HashSet<string>(StringComparer.Ordinal);
            foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(ResearchDefinition)))
            {
                ResearchDefinition rd = o as ResearchDefinition;
                if (rd == null) continue;
                foreach (UnlockData u in AllCompaniesRule.UnlocksOf(rd))
                    if (u.actionUnlock == EActionUnlock.UnlockFacility)
                        foreach (string id in AllCompaniesRule.EntriesOf(u)) set.Add(id);
            }
            return set;
        }

        // Idempotent; cheap enough to call every few seconds.
        internal static void EnsureLocked()
        {
            if (!Plugin.LockEnabled.Value) return;
            Resolve();
            if (fLocked == null || facilities.Count == 0) return;

            if (VanillaFree == null)
            {
                VanillaFree = new HashSet<string>(StringComparer.Ordinal);
                foreach (KeyValuePair<string, Data.ScriptableObject.FacilityBaseDescriptor> kv in facilities)
                    if (!(bool)fLocked.GetValue(kv.Value)) VanillaFree.Add(kv.Key);
                List<string> free = new List<string>(VanillaFree);
                free.Sort(StringComparer.Ordinal);
                Plugin.Log.LogInfo("Facility locks: buildable without research in vanilla (" + free.Count + "): " + string.Join(", ", free.ToArray()));
            }

            HashSet<string> want = StartingTechStripper.ToSet(Plugin.LockFacilities.Value);
            foreach (string id in ResearchUnlockable()) want.Add(id);
            want.ExceptWith(StartingTechStripper.ToSet(Plugin.LockKeepFree.Value));
            HashSet<string> unlock = StartingTechStripper.ToSet(Plugin.LockUnlock.Value);
            want.ExceptWith(unlock);
            foreach (string id in unlock)
            {
                Data.ScriptableObject.FacilityBaseDescriptor f;
                if (!facilities.TryGetValue(id, out f) || !(bool)fLocked.GetValue(f)) continue;
                fLocked.SetValue(f, false);
                Plugin.Log.LogInfo("Facility locks: " + id + " is locked in vanilla and is unlocked for everyone.");
            }

            int newly = 0;
            List<string> missing = new List<string>();
            List<string> lockedNow = new List<string>();
            foreach (string id in want)
            {
                Data.ScriptableObject.FacilityBaseDescriptor f;
                if (!facilities.TryGetValue(id, out f)) { missing.Add(id); continue; }
                if (!(bool)fLocked.GetValue(f)) { fLocked.SetValue(f, true); newly++; lockedNow.Add(id); }
            }
            if (newly > 0 || !reported)
            {
                reported = true;
                lockedNow.Sort(StringComparer.Ordinal);
                Plugin.Log.LogInfo("Facility locks: " + newly + " facilities locked behind research" +
                    (newly > 0 ? " (" + string.Join(", ", lockedNow.ToArray()) + ")" : "") +
                    (missing.Count > 0 ? "; not found: " + string.Join(", ", missing.ToArray()) : "") + ".");
                List<string> still = new List<string>();
                foreach (KeyValuePair<string, Data.ScriptableObject.FacilityBaseDescriptor> kv in facilities)
                    if (!(bool)fLocked.GetValue(kv.Value)) still.Add(kv.Key);
                still.Sort(StringComparer.Ordinal);
                Plugin.Log.LogInfo("Facility locks: still buildable without research (" + still.Count + "): " + string.Join(", ", still.ToArray()));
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
            if (StartingTechStripper.IsWorldGovernment(c.ID))
            {
                // The market counterparty has no research; let it keep everything vanilla left unlocked.
                if (VanillaFree != null)
                    foreach (string id in VanillaFree)
                        if (!list.Contains(id)) list.Add(id);
                return;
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
            HashSet<string> free = StartingTechStripper.ToSet(Plugin.LockKeepFree.Value);
            foreach (string id in StartingTechStripper.ToSet(Plugin.LockFacilities.Value))
                if (!unlockable.Contains(id) && !free.Contains(id)) orphans.Add(id);
            if (orphans.Count > 0)
                Plugin.Log.LogWarning("Facility locks: no research unlocks " + string.Join(", ", orphans.ToArray()) +
                    " (check TedditMods\\RealisticRockets\\research.yaml). They cannot be built until one does.");
            else
                Plugin.Log.LogInfo("Facility locks: every locked facility is unlocked by some research.");
        }
    }

    // The research tree window is laid out in the game's scene, not from the data: each branch row stores its root
    // research. After TechTree swaps a branch root, this re-points the row (and its header) to the new root and
    // respawns the branch the same way Teddit rebuilds the branches it patches.
    internal static class TreeUi
    {
        private static bool failed, resolved;
        private static int fixedTreeId;
        private static Type tTree, tRow, tRte, tRight;
        private static FieldInfo fDictParent, fListSpawn, fRows, fRowElem, fHeaders, fHeaderRd, fHeaderTitle;
        private static PropertyInfo pElemRd;
        private static MethodInfo mSpawn, mRowHigh, mTreeHigh, mHLayout, mMarkAll, mGetList, mMyInit, mClearCache, mElemDeInit;

        private static bool Resolve()
        {
            if (resolved) return true;
            tTree = AccessTools.TypeByName("Game.UI.Windows.Windows.ResearchTree.ResearchTree");
            Type tTypeUI = AccessTools.TypeByName("Game.UI.Windows.Windows.ResearchTree.ResearchTreeTypeUI");
            tRow = AccessTools.TypeByName("Game.UI.Windows.Windows.ResearchTree.ResearchTreeTypeStageUI");
            Type tElem = AccessTools.TypeByName("ResearchTreeTypeStageUIElement");
            tRte = AccessTools.TypeByName("Game.UI.Windows.Windows.ResearchTree.ResearchTreeElement");
            tRight = AccessTools.TypeByName("Game.UI.Windows.Windows.ResearchTree.ResearchTreeRightPanel");
            Type tHeader = AccessTools.TypeByName("ResearchCategoryUIElement");
            if (tTree == null || tTypeUI == null || tRow == null || tElem == null || tRte == null) return false;
            fDictParent = AccessTools.Field(tTree, "dictionaryResearchParent");
            fListSpawn = AccessTools.Field(tTree, "listSpawnRD");
            fRows = AccessTools.Field(tTypeUI, "listResearchTreeTypeStageUI");
            fHeaders = AccessTools.Field(tTypeUI, "listResearchCategoryUIElement");
            fRowElem = AccessTools.Field(tRow, "researchTreeTypeStageUIElement");
            pElemRd = AccessTools.Property(tElem, "ResearchDefinition");
            mElemDeInit = AccessTools.Method(tElem, "OnDeInit");
            mSpawn = AccessTools.Method(tRow, "Spawn", new[] { typeof(ResearchDefinition) });
            mRowHigh = AccessTools.Method(tRow, "SetCorrectHighAfterSpawn", new[] { typeof(bool) });
            mGetList = AccessTools.Method(tRow, "GetListResearchElement");
            mTreeHigh = AccessTools.Method(tTree, "SetCorrectHighAfterSpawn", new[] { typeof(bool) });
            mHLayout = AccessTools.Method(tTree, "HorizontalLayoutRebuild");
            mMarkAll = AccessTools.Method(tTree, "MarkAllDirty");
            mMyInit = AccessTools.Method(tRte, "MyInit");
            mClearCache = tRight != null ? AccessTools.Method(tRight, "ClearDictionaryAllRDNeedCash") : null;
            if (tHeader != null)
            {
                fHeaderRd = AccessTools.Field(tHeader, "rd");
                fHeaderTitle = AccessTools.Field(tHeader, "titleText");
            }
            // OnDeInit is required: without it the old branch's elements stay subscribed to the window's selection
            // event after they are destroyed, and every click then throws before the tech panel opens.
            resolved = fDictParent != null && fListSpawn != null && fRows != null && fRowElem != null && pElemRd != null &&
                       mSpawn != null && mElemDeInit != null;
            return resolved;
        }

        internal static void TryFix()
        {
            if (failed) return;
            string[] sw = (Plugin.TreeSwapRoot.Value ?? "").Trim().Split('>');
            if (sw.Length != 2) return;
            try
            {
                if (!Resolve()) { failed = true; Plugin.Log.LogWarning("Tech tree display: research tree UI types not found; the tree keeps its old layout."); return; }
                ResearchDefinition oldRoot = null, newRoot = null;
                foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(ResearchDefinition)))
                {
                    ResearchDefinition r = o as ResearchDefinition;
                    if (r == null) continue;
                    if (r.ID == sw[0].Trim()) oldRoot = r;
                    else if (r.ID == sw[1].Trim()) newRoot = r;
                }
                if (oldRoot == null || newRoot == null || !newRoot.ShowInTree || newRoot.ResearchType == null) return;

                foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(tTree))
                {
                    UnityEngine.MonoBehaviour tree = o as UnityEngine.MonoBehaviour;
                    if (tree == null || !tree.gameObject.scene.IsValid()) continue;   // skip prefab assets
                    int iid = tree.GetInstanceID();
                    if (iid == fixedTreeId) continue;
                    IDictionary dict = fDictParent.GetValue(tree) as IDictionary;
                    if (dict == null || !dict.Contains(newRoot.ResearchType)) continue;
                    object typeUI = dict[newRoot.ResearchType];
                    IList rows = typeUI != null ? fRows.GetValue(typeUI) as IList : null;
                    if (rows == null) continue;

                    object row = null;
                    bool already = false;
                    foreach (object r in rows)
                    {
                        UnityEngine.Object el = r != null ? fRowElem.GetValue(r) as UnityEngine.Object : null;
                        if (el == null) continue;
                        ResearchDefinition rd = pElemRd.GetValue(el, null) as ResearchDefinition;
                        if (rd == newRoot) already = true;
                        else if (rd == oldRoot) row = r;
                    }
                    if (already) { fixedTreeId = iid; continue; }
                    if (row == null) continue;   // branch not built yet; try again later

                    Rebuild(tree, typeUI, row, oldRoot, newRoot);
                    fixedTreeId = iid;
                    Plugin.Log.LogInfo("Tech tree display: " + newRoot.ID + " is now drawn as the root of the branch that started with " + oldRoot.ID + ".");
                }
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Tech tree display: rebuilding the branch failed, the tree keeps its old layout: " + e);
            }
        }

        private static void Rebuild(UnityEngine.MonoBehaviour tree, object typeUI, object row, ResearchDefinition oldRoot, ResearchDefinition newRoot)
        {
            // The tree refuses to spawn research it thinks is already shown.
            IList spawned = fListSpawn.GetValue(tree) as IList;
            if (spawned != null)
            {
                List<object> rm = new List<object>();
                foreach (object x in spawned)
                {
                    ResearchDefinition rd = x as ResearchDefinition;
                    if (rd != null && (rd == oldRoot || rd == newRoot || ResearchDefinition.GetRoot(rd) == newRoot)) rm.Add(x);
                }
                foreach (object x in rm) spawned.Remove(x);
            }

            UnityEngine.Component oldEl = fRowElem.GetValue(row) as UnityEngine.Component;
            if (oldEl != null)
            {
                // Unsubscribe the old elements from the tree's events. Their OnDestroy would do it, but Unity skips
                // OnDestroy for objects that were never active, i.e. if the research window has not been opened yet.
                mElemDeInit.Invoke(oldEl, null);
                oldEl.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(oldEl.gameObject);
            }
            fRowElem.SetValue(row, null);
            mSpawn.Invoke(row, new object[] { newRoot });

            // The new elements subscribe to the tree's events themselves (ResearchTreeElement.Awake -> MyInit) once the
            // window is active. Initialising them here would subscribe objects that Unity never calls OnDestroy on if
            // they are destroyed before the window first opens (e.g. by a later Teddit rebuild of this branch).

            // Branch header ("PLANETARY HABITATS"): takes its title from its research.
            IList headers = fHeaders != null ? fHeaders.GetValue(typeUI) as IList : null;
            if (headers != null && fHeaderRd != null)
                foreach (object h in headers)
                {
                    if (h == null || !ReferenceEquals(fHeaderRd.GetValue(h), oldRoot)) continue;
                    fHeaderRd.SetValue(h, newRoot);
                    object text = fHeaderTitle != null ? fHeaderTitle.GetValue(h) : null;
                    PropertyInfo pText = text != null ? text.GetType().GetProperty("text") : null;
                    if (pText != null) pText.SetValue(text, newRoot.Title, null);
                }

            if (mRowHigh != null) mRowHigh.Invoke(row, new object[] { true });
            if (mTreeHigh != null) mTreeHigh.Invoke(tree, new object[] { true });
            if (mHLayout != null) mHLayout.Invoke(tree, null);
            if (mMarkAll != null) mMarkAll.Invoke(tree, null);
            if (mClearCache != null && mClearCache.IsStatic) mClearCache.Invoke(null, null);
        }
    }

    // Keeps the locks applied and, for 90 s after each load, grants unlocks of finished research (see FacilityLocks).
    [HarmonyPatch(typeof(Manager.ObjectInfoManager), "Update")]
    internal static class FacilityLockPass
    {
        private static float nextLock, nextGrant;
        private static bool checkedReach;

        private static float nextTreeUi;

        private static void Postfix()
        {
            float now = UnityEngine.Time.unscaledTime;
            if (now >= nextTreeUi)
            {
                nextTreeUi = now + 2f;
                TreeUi.TryFix();
            }
            StartAssets.Tick(now);
            EarthStart.Tick(now);
            if (!Plugin.LockEnabled.Value) return;
            try
            {
                if (now >= nextLock)
                {
                    nextLock = now + 5f;
                    TechTree.Apply();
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
