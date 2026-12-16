// Crew seats without touching the game's crew model.
//
// The game moves crew only inside a module with the CrewTransport ability (a Crew Compartment): the planner's crew
// slider sits on its cargo row, launch takes the crew from the base, arrival adds them to the destination and puts
// the compartment there in stock, cyclical routes fill a stand-in copy each trip, life support, crew mass and the
// "crew to Luna" contracts read it. So each crewed ship type gets a hidden cabin module ("cabin_<ship type>"): a copy
// of the Crew Compartment Type-S with no mass, no upkeep, no price, locked, and as many seats as the ship (after the
// research bonus). The player's stock holds one cabin per crewed ship parked at a location (kept in step every
// second): the cabin row in the planner is the ship's seats, it leaves with the ship and is unloaded with it at the
// destination. A ship that leaves without its crew leaves its cabin behind: the next pass moves it.
//
// Real Crew Compartments are hidden from the player (build menu, and the planner of ships that have seats), and the
// planner offers only the cabin of the ship it plans for. AI companies keep the compartments and never get a cabin.
// Cabins must exist before a save is read (stock and cyclical routes store module IDs): created in the same early
// hook as the variant ships. C# 5 (see build.ps1).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Configuration;
using CustomUpdate;
using Data.ScriptableObject;
using Game.Info;
using Game.ObjectInfoDataScripts;
using Game.UI.Windows.Elements.PlanMissionElements;
using HarmonyLib;

namespace RealisticHolds
{
    internal static class Cabins
    {
        internal const string Prefix = "cabin_";
        internal static ConfigEntry<bool> HideCompartments;
        private static ConfigEntry<string> donorId;

        private static readonly Dictionary<string, SpaceModuleDescriptor> byShip = new Dictionary<string, SpaceModuleDescriptor>(StringComparer.Ordinal);
        private static readonly HashSet<SpaceModuleDescriptor> all = new HashSet<SpaceModuleDescriptor>();
        private static readonly Dictionary<string, string> injectedName = new Dictionary<string, string>(StringComparer.Ordinal);
        private static bool failed;

        internal static void Bind(ConfigFile cfg)
        {
            HideCompartments = cfg.Bind("Crew", "HideCompartments", true,
                "The player cannot build Crew Compartments, and the planner of a ship with seats does not offer them: crew ride in the " +
                "ship's seats. Ships without an entry in [Ships] Holds still take compartments already in stock. AI companies keep " +
                "using compartments.");
            donorId = cfg.Bind("Crew", "CabinDonor", "module_crew_compartment",
                "Module the hidden cabins are copied from (picture, model, crew transport). Restart the game after changing it.");
        }

        internal static List<Type> PatchTypes()
        {
            return new List<Type>
            {
                typeof(EarlyPatch), typeof(TickPatch), typeof(ModuleListPatch), typeof(ShipTrackPatch), typeof(ShipTrackPatch2),
                typeof(BuildHidePatch), typeof(ObjectiveMassPatch), typeof(RouteRemapPatch),
            };
        }

        internal static bool IsCabin(FacilityBaseDescriptor d) { return d != null && all.Contains(d as SpaceModuleDescriptor); }

        internal static bool IsCrewModule(FacilityBaseDescriptor d)
        {
            return d != null && (d.specialAbilityFacilityNew & ESpecialAbilityFacilityNew.CrewTransport) != 0;
        }

        // A Crew Compartment of the game (not one of our cabins).
        internal static bool IsRealCompartment(FacilityBaseDescriptor d) { return IsCrewModule(d) && !IsCabin(d); }

        internal static SpaceModuleDescriptor CabinOf(SpacecraftType t)
        {
            SpaceModuleDescriptor c;
            return t != null && t.ID != null && byShip.TryGetValue(t.ID, out c) ? c : null;
        }

        internal static string ShipOf(FacilityBaseDescriptor cabin)
        {
            if (!IsCabin(cabin) || cabin.ID == null) return null;
            return cabin.ID.Substring(Prefix.Length);
        }

        internal static SpaceModuleDescriptor DescriptorOf(Cargo c)
        {
            if (c == null) return null;
            SpaceModuleDescriptor d = c.moduleData;
            if (d != null) return d;
            SpaceModule src = c.SourceModule;
            return src != null ? src.facilityDescriptor as SpaceModuleDescriptor : null;
        }

        // ---------------------------------------------------------------- creation

        private static FieldInfo fId, fToTranslate;
        private static MethodInfo mInject;
        private static PropertyInfo pAllIds;

        internal static void Ensure()
        {
            if (failed) return;
            try
            {
                Manager.AllScriptableObjectManager so = SerializedMonoBehaviourSingleton<Manager.AllScriptableObjectManager>.Instance;
                if (so == null || so.AllFacility == null || so.AllFacility.List == null) return;
                SpaceModuleDescriptor donor = null;
                List<string> made = new List<string>();
                foreach (KeyValuePair<string, Hold> kv in Holds.All())
                {
                    if (kv.Value.Seats <= 0 || byShip.ContainsKey(kv.Key)) continue;
                    string id = Prefix + kv.Key;
                    SpaceModuleDescriptor have = so.AllFacility.GetByID(id) as SpaceModuleDescriptor;
                    if (have == null)
                    {
                        if (donor == null) donor = so.AllFacility.GetByID(donorId.Value) as SpaceModuleDescriptor;
                        if (donor == null) { Plugin.Log.LogError("Cabins: donor module " + donorId.Value + " not found; no seats this session."); failed = true; return; }
                        have = Create(so, donor, id, kv.Value.Seats);
                        made.Add(kv.Key);
                    }
                    byShip[kv.Key] = have;
                    all.Add(have);
                }
                if (made.Count > 0) Plugin.Log.LogInfo("Cabins created for " + made.Count + " crewed ship types: " + string.Join(", ", made.ToArray()) + ".");
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Cabins: creation failed, the player has no seats this session: " + e);
            }
        }

        private static SpaceModuleDescriptor Create(Manager.AllScriptableObjectManager so, SpaceModuleDescriptor donor, string id, int seats)
        {
            if (fId == null)
            {
                fId = AccessTools.Field(typeof(MyIDScriptableObject), "id");
                fToTranslate = AccessTools.Field(typeof(MyIDScriptableObject), "toTranslate");
                pAllIds = AccessTools.Property(typeof(Manager.AllScriptableObjectManager), "AllMyIDScriptableObjects");
            }
            SpaceModuleDescriptor c = UnityEngine.Object.Instantiate(donor);
            c.name = id;
            fId.SetValue(c, id);
            if (fToTranslate != null) fToTranslate.SetValue(c, null);
            Traverse t = Traverse.Create(c);
            t.Field("isLocked").SetValue(true);
            t.Field("mass").SetValue(0f);
            t.Field("maintenanceCostPerDay").SetValue(0f);
            t.Field("upkeepStacking").SetValue(false);
            t.Field("canBeScrapped").SetValue(false);
            t.Field("timeToBuildInDays").SetValue(0f);
            t.Field("buildOnOrbitSpaceModuleAllow").SetValue(false);
            t.Field("canBeLoadAsCargo").SetValue(true);
            t.Field("specialAbilityParameter").SetValue((float)seats);
            t.Field("price").SetValue(new Game.UI.Windows.Elements.SpaceCraftConstructElements.ResourcePrice(
                new List<Game.UI.Windows.Elements.SpaceCraftConstructElements.ResourcePriceOne>(), 0.0));
            so.AllFacility.List.Add(c);
            IList ids = pAllIds != null ? pAllIds.GetValue(so, null) as IList : null;
            if (ids != null && !ids.Contains(c)) ids.Add(c);
            return c;
        }

        // Name and description, through Teddit's translation injection when it is there.
        private static void Translate(SpaceModuleDescriptor cabin, string ship)
        {
            string shipName = ship;
            try
            {
                SpacecraftType t = Holds.FindType(ship);
                if (t != null) { string n = t.Name; if (!string.IsNullOrEmpty(n) && n != t.ID) shipName = n; }
            }
            catch { }
            string name = "Seats: " + shipName;
            string last;
            if (injectedName.TryGetValue(cabin.ID, out last) && last == name) return;
            if (mInject == null)
            {
                Type tc = AccessTools.TypeByName("Teddit.FacilityCreator");
                mInject = tc == null ? null : AccessTools.Method(tc, "InjectTranslations");
                if (mInject == null) { injectedName[cabin.ID] = name; return; }
            }
            try
            {
                mInject.Invoke(null, new object[] { cabin.ID, name,
                    "The crew seats of a " + shipName + ". Each crewed ship parked here comes with one: load it to carry crew. It has no mass " +
                    "(the seats are part of the ship) and stays with the ship.", "" });
                injectedName[cabin.ID] = name;
            }
            catch (Exception e) { injectedName[cabin.ID] = name; Plugin.Log.LogWarning("Cabins: name injection failed: " + e.Message); }
        }

        // ---------------------------------------------------------------- the player's stock

        private static FieldInfo fPlayerDatas;
        private static int lastSeatsLog = -1;

        internal static void Tick()
        {
            Ensure();
            Variants.ApplyNames();
            try { ResearchUnlocks.Run(); }
            catch (Exception e) { Plugin.Log.LogError("Variants: research unlocks not added: " + e); }
            if (byShip.Count == 0) return;
            Manager.GameManager gm = Manager.GameManager.Instance;
            Game.Company player = gm == null ? null : gm.Player;
            if (player == null) return;

            // seats after the player's research bonus
            int sum = 0;
            foreach (KeyValuePair<string, SpaceModuleDescriptor> kv in byShip)
            {
                int seats = Holds.Seats(Holds.Of(kv.Key), player);
                if ((int)kv.Value.specialAbilityParameter != seats) Traverse.Create(kv.Value).Field("specialAbilityParameter").SetValue((float)seats);
                sum += seats;
                Translate(kv.Value, kv.Key);
            }
            if (sum != lastSeatsLog)
            {
                lastSeatsLog = sum;
                Plugin.Log.LogInfo("Cabins: player's seat factor x" + Holds.SeatFactor(player).ToString("0.##") + ".");
            }

            if (fPlayerDatas == null) fPlayerDatas = AccessTools.Field(typeof(Manager.ObjectInfoManager), "playerObjectInfoDatas");
            Manager.ObjectInfoManager m = MonoBehaviourSingleton<Manager.ObjectInfoManager>.Instance;
            List<ObjectInfoData> datas = m == null || fPlayerDatas == null ? null : fPlayerDatas.GetValue(m) as List<ObjectInfoData>;
            if (datas == null) return;
            for (int i = 0; i < datas.Count; i++)
            {
                try { Reconcile(datas[i]); }
                catch (Exception e) { Plugin.Log.LogError("Cabins: stock update failed at a location: " + e); }
            }
        }

        private static readonly Dictionary<SpaceModuleDescriptor, int> want = new Dictionary<SpaceModuleDescriptor, int>();
        private static readonly Dictionary<SpaceModuleDescriptor, Facility> have = new Dictionary<SpaceModuleDescriptor, Facility>();

        // One cabin per crewed ship at the location (parked, with a planned flight, launching or landing).
        private static void Reconcile(ObjectInfoData d)
        {
            if (d == null) return;
            want.Clear(); have.Clear();
            List<Spacecraft> ships = d.ListSpaceCrafts;
            if (ships != null)
                for (int i = 0; i < ships.Count; i++)
                {
                    Spacecraft s = ships[i];
                    if (s == null || s.CurrentPhase == Spacecraft.EPhase.Fly) continue;
                    SpaceModuleDescriptor cab = CabinOf(s.spacecraftType);
                    if (cab == null) continue;
                    int n; want.TryGetValue(cab, out n); want[cab] = n + 1;
                }
            List<Facility> fac = d.ListFacility;
            if (fac != null)
                for (int i = 0; i < fac.Count; i++)
                {
                    Facility f = fac[i];
                    SpaceModuleDescriptor cd = f == null ? null : f.facilityDescriptor as SpaceModuleDescriptor;
                    if (cd != null && all.Contains(cd) && !have.ContainsKey(cd)) have[cd] = f;
                }
            foreach (KeyValuePair<SpaceModuleDescriptor, int> kv in want)
            {
                Facility f;
                long q = have.TryGetValue(kv.Key, out f) && f != null ? f.Quantity : 0;
                // One at a time: with a count above 1 and no stack yet, the game builds only the first unit and queues the
                // rest as construction, which needs Construction Equipment there (a cabin copies the compartment's rule).
                for (long i = q; i < kv.Value; i++) d.AddFacility(kv.Key, true, 1, true, null);
            }
            foreach (KeyValuePair<SpaceModuleDescriptor, Facility> kv in have)
            {
                int w; want.TryGetValue(kv.Key, out w);
                Facility f = kv.Value;
                long keep = Math.Max(w, f.CountSelectFromDropDown());
                if (f.Quantity > keep) f.Scrap(f.Quantity - keep, false);
            }
        }

        // ---------------------------------------------------------------- planner

        internal static SpacecraftType PlannerShip;   // the ship type of the mission planner (player)

        // The cargo dropdown: only the planned ship's cabin; no real compartment for a ship with seats.
        internal static void Filter(List<SpaceModule> list)
        {
            if (list == null) return;
            SpaceModuleDescriptor mine = CabinOf(PlannerShip);
            bool seatsShip = Holds.Of(PlannerShip) != null;
            list.RemoveAll(sm =>
            {
                FacilityBaseDescriptor d = sm == null ? null : sm.facilityDescriptor;
                if (IsCabin(d)) return !ReferenceEquals(d, mine);
                return HideCompartments.Value && seatsShip && IsRealCompartment(d);
            });
        }

        // Contract objectives that ask for a crew compartment with crew accept a cabin (the game already accepts any
        // crew module there) but add up the cargo's mass against "1": a cabin has no mass, so it counts as 1 t.
        public static double ObjectiveMass(Cargo c)
        {
            double m = c.cargoMass;
            if (c != null && c.crew && c.crewValue > 0 && IsCabin(DescriptorOf(c))) return Math.Max(m, 1.0);
            return m;
        }
    }

    // ---------------------------------------------------------------- patches

    // Before a save is read: the variant ships of this folder's spacecraft.yaml and the cabins.
    [HarmonyPatch]
    internal static class EarlyPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            MethodInfo m = AccessTools.Method(typeof(Manager.GameManager), "EndGameToStartLoadFromFileAndModifySaveGameData");
            if (m != null) yield return m;
            foreach (Type t in new[] { typeof(Manager.ObjectInfoManager), typeof(Game.Company) })
                foreach (MethodInfo x in AccessTools.GetDeclaredMethods(t))
                    if (x.Name.EndsWith("ExtractFromSaveGameData", StringComparison.Ordinal) && !x.Name.Contains("<")) yield return x;
        }

        [HarmonyPriority(Priority.First)]
        private static void Prefix()
        {
            EarlyShips.Ensure();
            Cabins.Ensure();
        }
    }

    [HarmonyPatch(typeof(Manager.ObjectInfoManager), "Update")]
    internal static class TickPatch
    {
        private static float next;
        private static bool broken;

        [HarmonyPriority(Priority.Last)]
        private static void Postfix()
        {
            if (broken) return;
            float now = UnityEngine.Time.unscaledTime;
            if (now < next) return;
            next = now + 1f;
            try { Cabins.Tick(); }
            catch (Exception e) { broken = true; Plugin.Log.LogError("Realistic Holds: update failed, turned off for this session: " + e); }
        }
    }

    [HarmonyPatch(typeof(ObjectInfo), "GetAvailableModulesForCargo")]
    internal static class ModuleListPatch
    {
        private static void Postfix(Game.Company instancePlayer, ref List<SpaceModule> __result)
        {
            if (instancePlayer == null || !instancePlayer.IsPlayer) return;
            try { Cabins.Filter(__result); }
            catch (Exception e) { Plugin.Log.LogError("Cabins: module list filter failed: " + e); }
        }
    }

    // The planner's ship: set when its cargo tab is built and when its resource list gets the ship.
    [HarmonyPatch(typeof(PMTabCargo), "CreateCargo")]
    internal static class ShipTrackPatch
    {
        private static FieldInfo fWindow;

        private static void Prefix(PMTabCargo __instance)
        {
            try
            {
                if (fWindow == null) fWindow = AccessTools.Field(typeof(PMTab), "planMissionWindow");
                Game.UI.Windows.Windows.PlanMissionWindow w = fWindow == null ? null : fWindow.GetValue(__instance) as Game.UI.Windows.Windows.PlanMissionWindow;
                PMMissionParameter p = w == null ? null : w.PMMissionParameter;
                if (p != null && p.SC != null) Cabins.PlannerShip = p.SC.GetTypeSpaceCraft();
                Cabins.Tick();   // the stock is up to date before the dropdowns are filled
            }
            catch (Exception e) { Plugin.Log.LogWarning("Cabins: planner ship not read: " + e.Message); }
        }
    }

    [HarmonyPatch]
    internal static class ShipTrackPatch2
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(AccessTools.TypeByName("UIPlanMissionElements.ResourcesList"), "SetSpacecraft");
        }

        private static void Postfix(Game.Info.ISpacecraftInfo _spacecraft)
        {
            if (_spacecraft != null) Cabins.PlannerShip = _spacecraft.GetTypeSpaceCraft();
        }
    }

    // The build menu: no cabin for anyone, no Crew Compartment for the player.
    [HarmonyPatch(typeof(Game.Company), "IsUnlockFacility")]
    internal static class BuildHidePatch
    {
        private static void Postfix(Game.Company __instance, FacilityBaseDescriptor facilityDescriptor, ref bool __result)
        {
            if (!__result) return;
            if (Cabins.IsCabin(facilityDescriptor)) { __result = false; return; }
            if (Cabins.HideCompartments.Value && __instance != null && __instance.IsPlayer && Cabins.IsRealCompartment(facilityDescriptor))
                __result = false;
        }
    }

    // Contract objectives (Lunar Landing, Humans on Mars): a cabin with crew counts as one delivered compartment.
    [HarmonyPatch(typeof(Game.ContractsObjectives.CompanyObjectiveData), "SpacecraftOnRocketLand")]
    internal static class ObjectiveMassPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo getter = AccessTools.PropertyGetter(typeof(Cargo), "cargoMass");
            MethodInfo helper = AccessTools.Method(typeof(Cabins), "ObjectiveMass");
            int n = 0;
            foreach (CodeInstruction ci in instructions)
            {
                if ((ci.opcode == OpCodes.Callvirt || ci.opcode == OpCodes.Call) && getter.Equals(ci.operand))
                {
                    ci.opcode = OpCodes.Call;
                    ci.operand = helper;
                    n++;
                }
                yield return ci;
            }
            if (n == 0) Plugin.Log.LogWarning("Cabins: contract objective mass not patched (no cargoMass read found).");
        }
    }

    // Cyclical routes scheduled with a real Crew Compartment (old saves): each trip fills the ship's cabin instead.
    [HarmonyPatch(typeof(ObjectInfoData), "CreatedCargoToTakeNormal")]
    internal static class RouteRemapPatch
    {
        private static readonly HashSet<CycleMissionsData> logged = new HashSet<CycleMissionsData>();

        private static void Prefix(CycleMissionsData cycleMissionsData, Spacecraft sc)
        {
            try
            {
                if (sc == null || cycleMissionsData == null || cycleMissionsData.cargoAllStart == null) return;
                Game.Company c = sc.GetCompany();
                if (c == null || !c.IsPlayer || Holds.Of(sc.spacecraftType) == null) return;
                List<SpaceModuleDescriptor> list = cycleMissionsData.cargoAllStart.ListSM;
                if (list == null) return;
                SpaceModuleDescriptor cab = Cabins.CabinOf(sc.spacecraftType);
                int changed = 0;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    if (!Cabins.IsRealCompartment(list[i]) && !(Cabins.IsCabin(list[i]) && !ReferenceEquals(list[i], cab))) continue;
                    if (cab != null) list[i] = cab; else list.RemoveAt(i);
                    changed++;
                }
                if (changed > 0 && logged.Add(cycleMissionsData))
                    Plugin.Log.LogInfo("Cabins: cyclical route of a " + sc.spacecraftType.ID + ": " + changed + " crew module(s) now " +
                        (cab != null ? "the ship's seats (" + cab.ID + ")." : "removed (the ship has no seats)."));
            }
            catch (Exception e) { Plugin.Log.LogWarning("Cabins: route remap failed: " + e.Message); }
        }
    }
}
