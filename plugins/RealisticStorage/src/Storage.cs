// Storage capacity, the hard cap and the production stop.
//
// Every change to a company's stockpile at a location goes through RowResourcesData.set_Value (mining, factories,
// deliveries, market purchases, scrapping, life support). Each stored resource belongs to a class (fluids, bulk,
// goods); resources in no class (energy, people) are not limited.
//
//   Capacity of a location, per class: what its buildings hold (rules below plus [Buildings] Fixed), and, for any
//   class, the cargo capacity of the company's ships parked there (their propellant tanks for fluids) (and of a ship while it unloads on landing;
//   with Realistic Holds, a ship's liquid, bulk and cargo holds count for fluids, bulk and goods only, each a ceiling,
//   its total payload the cap on all of them). A ship with a planned flight (phase PlanedMission, Launch, Fly) no
//   longer counts: it is about to leave.
//   What overflows a class's own storage goes to the shared storage (any-class buildings, ship holds); how much of it
//   fits is the cheapest cut of a small flow problem (Fit, Room, Excess, Unfit below).
//
//   Hard cap: an increase is cut to the room (here); a purchase is limited to the room (Purchases.cs); a payload
//   container flight to a place without room is refused, and a flight or a scrap that takes a needed hold or
//   building asks for confirmation, listing what will be deleted (HardCap.cs); whatever still ends up without
//   storage is deleted (HardCap.cs).
//   Stock that was over capacity when the limit started is kept, and goes as it is used.
//
//   Production stop: a mine does not mine a resource that has no room (its deposit is not touched); a factory
//   runs only as far as its outputs fit, so it uses only the matching share of its inputs (net change per class:
//   electrolysis turns water into hydrogen and oxygen, all fluids, and frees as much as it fills); an orbital gas
//   extractor stops when none of the gases it takes has room.
//
// The cap is off while a save loads, then for [General] StartGraceSeconds on a new game (the start save is loaded through
// the same setter, and the Earth start supplies and Teddit's starting resources arrive in the first minutes) or
// LoadGraceSeconds on a loaded save. Market purchases are limited as soon as the load is over.
// C# 5 (see build.ps1).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using BepInEx.Configuration;
using Game.ObjectInfoDataScripts;
using Game.UI.Windows.Elements.ObjectInfoElements;
using HarmonyLib;
using ScriptableObjectScripts;
using Data.ScriptableObject;

namespace RealisticStorage
{
    internal static class Storage
    {
        internal const int Fluids = 0, Bulk = 1, Goods = 2, Any = 3, NClass = 3;
        // A capacity array: [Fluids, Bulk, Goods] buildings and ship tanks, [Any] any-class buildings and general ship holds,
        // then [Any + mask] (mask 1..7, a set of classes) the class holds of ships with Realistic Holds: the sum over those
        // ships of min(total payload, their holds for the classes in the mask). Every entry adds up across buildings and
        // ships, so a ship's or a building's share can be subtracted.
        internal const int Len = Any + 8;
        internal static int ShipSlot(int k) { return Any + (1 << k); }
        internal static readonly string[] ClassNames = { "Fluids", "Bulk", "Goods", "Any" };
        private const double Eps = 1e-6;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static ConfigEntry<bool> enabled, playerOnly;
        private static ConfigEntry<float> graceSeconds, loadGraceSeconds, mineDays, refineryDays, habitatDays, supplyKg;
        private static ConfigEntry<string>[] classLists = new ConfigEntry<string>[NClass];
        private static ConfigEntry<string> fixedCaps, excludedShips, containerShips;
        internal static ConfigEntry<bool> deleteOverflow;
        private static ConfigEntry<bool> rocketTanks;

        private static readonly Dictionary<string, int> classOfId = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, double[]> fixedOfId = new Dictionary<string, double[]>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> containers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal static bool IsContainer(SpacecraftType t) { return t != null && containers.Contains(t.ID ?? ""); }

        // A building's [Buildings] Fixed storage per unit (per class, Any last), or null when it has none.
        internal static double[] FixedOf(string id)
        {
            double[] fix;
            return id != null && fixedOfId.TryGetValue(id, out fix) ? fix : null;
        }

        internal static void Bind(ConfigFile cfg)
        {
            enabled = cfg.Bind("General", "Enabled", true, "Limit what a company can store at a location to what its buildings and parked ships hold.");
            playerOnly = cfg.Bind("General", "PlayerOnly", true,
                "Apply the limit to the player's company only. The AI does not know about storage and would lose what it mines and buys.");
            graceSeconds = cfg.Bind("General", "StartGraceSeconds", 150f,
                "New games: seconds (real time) after the start save has loaded before the limit applies to what arrives in the " +
                "stock. The Earth start supplies (Realistic Techs) arrive over the first 120 s and Teddit adds starting resources a " +
                "little after loading. Market purchases are limited from the start.");
            loadGraceSeconds = cfg.Bind("General", "LoadGraceSeconds", 5f,
                "Loaded saves: seconds (real time) after loading before the limit applies. Nothing is added to a loaded save's stock, " +
                "so this only lets the game settle.");

            string[] defaults = {
                "id_resource_fuel, id_resource_hydrogen, id_resource_oxygen, id_resource_water, id_resource_nitrogen, id_resource_noblegas, id_resource_co2, id_resource_hel3",
                "id_resource_metal, id_resource_steel, id_resource_alloy, id_resource_silicon, id_resource_volatile, id_resource_raremetal, id_resource_glass, id_resource_plastic",
                "id_resource_chips, id_resource_supply, id_resource_consumergoods, id_resource_uran, id_resource_antimatter" };
            string[] what = { "pressurised or cryogenic tanks", "open yards and silos", "sheltered, climate-controlled or secured warehouses" };
            for (int k = 0; k < NClass; k++)
                classLists[k] = cfg.Bind("Classes", ClassNames[k], defaults[k],
                    "Resources stored as " + ClassNames[k].ToLowerInvariant() + " (" + what[k] + "). A resource in no class is not limited.");

            mineDays = cfg.Bind("Buildings", "MineBufferDays", 100f,
                "A mine or extractor stores this many days of its nominal output (specialAbilityParameter t a day) in the class of what it mines.");
            refineryDays = cfg.Bind("Buildings", "RefineryBufferDays", 100f,
                "A factory or refinery stores this many days of its output, in the class of each output.");
            habitatDays = cfg.Bind("Buildings", "HabitatSupplyDays", 365f,
                "A habitat stores this many days of supplies (goods) for the people it houses.");
            supplyKg = cfg.Bind("Buildings", "SupplyKgPerPersonDay", 10f,
                "Supplies a housed person eats a day, in kg (Realistic Spacecraft [Crew] ColonistSupplyKgPerDay).");
            fixedCaps = cfg.Bind("Buildings", "Fixed",
                "build_launch_pad: Fluids 3000; build_veh_assembly: Bulk 200, Goods 200; build_space_drydock: Bulk 200, Goods 200; " +
                "module_station_drydock: Bulk 200, Goods 200; station_modular_construction: Any 200; station_rotary_construction: Any 200; " +
                "build_space_atmoscoop: Fluids 10; " +
                "build_storage_tank_s: Fluids 100; build_storage_tank_m: Fluids 2000; build_storage_tank_l: Fluids 20000; build_storage_yard_s: Bulk 250; build_storage_yard_m: Bulk 5000; build_storage_yard_l: Bulk 100000; build_storage_ware_s: Goods 50; build_storage_ware_m: Goods 1000; build_storage_ware_l: Goods 10000; build_storage_otank_s: Fluids 100; build_storage_otank_m: Fluids 1000; build_storage_otank_l: Fluids 10000; build_storage_rack_s: Any 50; build_storage_rack_m: Any 500; build_storage_rack_l: Any 5000; module_station_storage_s: Any 20; module_station_storage_m: Any 100; module_station_storage_l: Any 500",
                "Storage of facilities and modules, in tonnes per unit, added to the rules above. Format: id: Class t, Class t; id: ... " +
                "Classes: Fluids, Bulk, Goods, Any.");
            excludedShips = cfg.Bind("Ships", "Excluded",
                "spacecraft_capsule, id_Spacecraft_Cheat, spacecraft_asteroid_puller_ForAsteroidImpact",
                "Spacecraft types whose hold does not count as storage (the Orbital Payload Container and the game's test ships list 999,999 t).");
            containerShips = cfg.Bind("Ships", "Containers", "spacecraft_capsule",
                "Spacecraft types that deliver their cargo and do not stay (the Orbital Payload Container): a flight with one is refused " +
                "unless the destination has room for the cargo.");
            rocketTanks = cfg.Bind("Ships", "RocketTanks", true,
                "A launch vehicle standing at a site, available for a flight, holds its propellant load there (its type's costLaunch, " +
                "in the class of its fuel): a pad loads the rocket from its farm. A rocket on a planned flight no longer counts.");
            deleteOverflow = cfg.Bind("General", "DeleteOverflow", true,
                "Hard cap: stock left without storage (a ship left, a building went, a delivery the place could not hold) is deleted. " +
                "Off: it stays, but nothing more is added there until it is used (soft cap).");
            Parse();
        }

        private static void Parse()
        {
            classOfId.Clear(); fixedOfId.Clear(); excluded.Clear(); containers.Clear();
            for (int k = 0; k < NClass; k++)
                foreach (string s in classLists[k].Value.Split(','))
                    if (s.Trim().Length > 0) classOfId[s.Trim()] = k;
            foreach (string s in excludedShips.Value.Split(','))
                if (s.Trim().Length > 0) excluded.Add(s.Trim());
            foreach (string s in containerShips.Value.Split(','))
                if (s.Trim().Length > 0) containers.Add(s.Trim());
            foreach (string entry in fixedCaps.Value.Split(';'))
            {
                if (entry.Trim().Length == 0) continue;
                int colon = entry.IndexOf(':');
                if (colon <= 0) { Plugin.Log.LogError("Bad [Buildings] Fixed entry '" + entry.Trim() + "' (expected id: Class t, ...)."); continue; }
                double[] cap = new double[NClass + 1];
                bool ok = true;
                foreach (string part in entry.Substring(colon + 1).Split(','))
                {
                    string[] w = part.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    int k = w.Length == 2 ? Array.FindIndex(ClassNames, n => string.Equals(n, w[0], StringComparison.OrdinalIgnoreCase)) : -1;
                    double t;
                    if (k < 0 || !double.TryParse(w[1], NumberStyles.Float, Inv, out t) || t < 0) { ok = false; break; }
                    cap[k] += t;
                }
                if (ok) fixedOfId[entry.Substring(0, colon).Trim()] = cap;
                else Plugin.Log.LogError("Bad [Buildings] Fixed entry '" + entry.Trim() + "' (expected id: Class t, ...).");
            }
        }

        internal static Type[] PatchTypes()
        {
            return new[] { typeof(SoftCapPatch), typeof(RefinePatch), typeof(MinePatch), typeof(GasPatch), typeof(LandingPatch), typeof(LoadPatch), typeof(NewGamePatch), typeof(TickPatch),
                typeof(HardCap.PlannerPatch), typeof(HardCap.PlannerTooltipPatch), typeof(HardCap.SchedulePatch),
                typeof(HardCap.ScrapClickPatch), typeof(HardCap.ScrapPopUpPatch), typeof(HardCap.ScrapInputPatch), typeof(HardCap.ScrapAmountPatch),
                typeof(Purchases.FullFillPatch), typeof(Purchases.CanFullFillPatch), typeof(Purchases.DialogAmountPatch), typeof(Purchases.ConstructionBuyPatch),
                typeof(StorageTooltipPatch), typeof(StorageBadgeGridPatch), typeof(StorageBadgeBuildListPatch),
                typeof(ResourceClassTooltipPatch), typeof(StorageBarsPatch) };
        }

        internal static void LogApplied()
        {
            if (!enabled.Value) { Plugin.Log.LogInfo("Storage limit off ([General] Enabled = false)."); return; }
            Plugin.Log.LogInfo("Storage limit on" + (playerOnly.Value ? " for the player's company" : " for every company") + ": " +
                classOfId.Count + " resources in 3 classes, " + fixedOfId.Count + " fixed building entries; mines hold " +
                F0(mineDays.Value) + " days of output, factories " + F0(refineryDays.Value) + ", habitats " + F0(habitatDays.Value) +
                " days of supplies. Starts " + F0(graceSeconds.Value) + " s after a new game starts, " + F0(loadGraceSeconds.Value) +
                " s after a save loads (purchases at once). " +
                (deleteOverflow.Value ? "Hard cap: stock left without storage is deleted." : "Soft cap: stock left without storage is kept."));
        }

        // ---------------------------------------------------------------- active state

        private static Func<bool> loadingGetter;
        private static bool loadingLookedUp;
        private static float loadedAt = -1f;
        private static bool loadingNow;

        private static bool Loading()
        {
            if (!loadingLookedUp)
            {
                loadingLookedUp = true;
                // by reflection: touching LoadSaveManager directly needs more Sirenix references (as in Realistic Techs)
                PropertyInfo p = AccessTools.Property(AccessTools.TypeByName("Manager.LoadSaveManager"), "OnExtractAllFromSaveData");
                MethodInfo g = p == null ? null : p.GetGetMethod(true);
                if (g != null && g.IsStatic) loadingGetter = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), g);
                else Plugin.Log.LogWarning("LoadSaveManager.OnExtractAllFromSaveData not found: loads are only detected by the grace period.");
            }
            return loadingGetter != null && loadingGetter();
        }

        // A new game (its start save is being or was last loaded), as opposed to a saved game. Set by the new-game hook just
        // before the start save is read, taken by the load that follows.
        private static float newGameAt = -1f;
        internal static bool IsNewGame { get; private set; }

        internal static void NewGameStarting() { newGameAt = UnityEngine.Time.unscaledTime; }

        private static void LoadStarting()
        {
            IsNewGame = newGameAt >= 0f && UnityEngine.Time.unscaledTime - newGameAt < 120f;
            newGameAt = -1f;
        }

        // Seconds after the load before the limit applies: a new game's start stock arrives over the first minutes; a
        // loaded save only settles.
        internal static float GraceSeconds { get { return IsNewGame ? graceSeconds.Value : Math.Max(0f, loadGraceSeconds.Value); } }

        // True once a save has loaded and the grace period has passed.
        internal static bool Active()
        {
            if (!enabled.Value) return false;
            if (loadingNow || Loading()) { loadedAt = -1f; return false; }
            return loadedAt >= 0f && UnityEngine.Time.unscaledTime - loadedAt >= GraceSeconds;
        }

        // Market purchases are limited as soon as the save has loaded, grace period or not: only the start stock is exempt,
        // never what the player buys (it would get free starting storage).
        internal static bool LimitsPurchases(ObjectInfoData d)
        {
            return d != null && ForCompany(d) && SinceLoad() >= 0f;
        }

        // Seconds since the current save finished loading, or -1 while loading / before the first load / when off.
        internal static float SinceLoad()
        {
            if (!enabled.Value || loadingNow || Loading() || loadedAt < 0f) return -1f;
            return UnityEngine.Time.unscaledTime - loadedAt;
        }

        // The company the limit is for (the player's, with PlayerOnly), whether or not the limit has started yet.
        internal static bool ForCompany(ObjectInfoData d)
        {
            Game.Company c = d == null ? null : d.company;
            return c != null && (!playerOnly.Value || c.IsPlayer);
        }

        internal static bool Applies(ObjectInfoData d)
        {
            if (d == null || !Active()) return false;
            Game.Company c = d.company;
            return c != null && (!playerOnly.Value || c.IsPlayer);
        }

        // ---------------------------------------------------------------- classes and stock

        private static readonly Dictionary<ResourceDefinition, int> classCache = new Dictionary<ResourceDefinition, int>();

        internal static int ClassOf(ResourceDefinition rd)
        {
            if ((object)rd == null) return -1;
            int k;
            if (classCache.TryGetValue(rd, out k)) return k;
            string id = rd.ID;
            if (id == null || !classOfId.TryGetValue(id, out k)) k = -1;
            classCache[rd] = k;
            return k;
        }

        // The stockpile rows, read from the field: the ListRowResourcesData getter can fill the list (and set values).
        private static readonly Func<ObjectInfoData, List<RowResourcesData>> rowsGetter = Getter<List<RowResourcesData>>("listRowResourcesData");

        internal static List<RowResourcesData> Rows(ObjectInfoData d) { return rowsGetter(d); }

        private static Func<ObjectInfoData, T> Getter<T>(string field)
        {
            FieldInfo f = AccessTools.Field(typeof(ObjectInfoData), field);
            System.Reflection.Emit.DynamicMethod m = new System.Reflection.Emit.DynamicMethod(
                "RealisticStorage_get_" + field, typeof(T), new[] { typeof(ObjectInfoData) }, typeof(ObjectInfoData), true);
            System.Reflection.Emit.ILGenerator il = m.GetILGenerator();
            il.Emit(System.Reflection.Emit.OpCodes.Ldarg_0);
            il.Emit(System.Reflection.Emit.OpCodes.Ldfld, f);
            il.Emit(System.Reflection.Emit.OpCodes.Ret);
            return (Func<ObjectInfoData, T>)m.CreateDelegate(typeof(Func<ObjectInfoData, T>));
        }

        internal static double[] Stock(ObjectInfoData d)
        {
            double[] s = new double[NClass];
            List<RowResourcesData> rows = Rows(d);
            if (rows == null) return s;
            for (int i = 0; i < rows.Count; i++)
            {
                RowResourcesData r = rows[i];
                int k = r == null ? -1 : ClassOf(r.ResourcesType);
                if (k >= 0) { double v = r.Value; if (v > 0 && !double.IsInfinity(v)) s[k] += v; }
            }
            return s;
        }

        // ---------------------------------------------------------------- capacity

        private sealed class CapEntry { public int Frame = -1; public double[] Cap; }
        private static readonly Dictionary<ObjectInfoData, CapEntry> capCache = new Dictionary<ObjectInfoData, CapEntry>();
        internal static CustomUpdate.Spacecraft Landing;

        // Capacity per class, index Any = ship holds and any-class buildings.
        internal static void ForgetCapacity(ObjectInfoData d) { capCache.Remove(d); }

        internal static double[] Capacity(ObjectInfoData d)
        {
            int frame = UnityEngine.Time.frameCount;
            CapEntry e;
            if (!capCache.TryGetValue(d, out e)) { e = new CapEntry(); capCache[d] = e; }
            if (e.Frame != frame) { e.Cap = Compute(d); e.Frame = frame; }
            double[] cap = e.Cap;
            if (Landing != null && d.ListSpaceCrafts != null && !d.ListSpaceCrafts.Contains(Landing))
            {
                cap = (double[])cap.Clone();
                AddShip(cap, Landing, d.company);
            }
            return cap;
        }

        private static double[] Compute(ObjectInfoData d)
        {
            double[] cap = new double[Len];
            Game.Company c = d.company;
            List<Facility> fac = d.ListFacility;
            if (fac != null)
                for (int i = 0; i < fac.Count; i++)
                {
                    Facility f = fac[i];
                    if (f == null || f.facilityDescriptor == null) continue;
                    long q = f.Quantity;
                    // a module where it cannot work (a station module in stock on a surface, one over a station's module
                    // limit): ValidCanAddFacility is false, the game does not run it, and it stores nothing there either
                    if (q <= 0 || !f.ValidCanAddFacility) continue;
                    AddBuilding(cap, f.facilityDescriptor, c, q);
                }
            List<CustomUpdate.Spacecraft> ships = d.ListSpaceCrafts;
            if (ships != null)
                for (int i = 0; i < ships.Count; i++)
                    if (Parked(ships[i])) AddShip(cap, ships[i], c);
            List<CustomUpdate.LaunchVehicle> rockets = Rockets(d);
            if (rockets != null)
                for (int i = 0; i < rockets.Count; i++) AddRocket(cap, rockets[i], c);
            return cap;
        }

        // The launch vehicles at the location (every company's; AddRocket keeps the company's own).
        internal static List<CustomUpdate.LaunchVehicle> Rockets(ObjectInfoData d)
        {
            if (rocketTanks == null || !rocketTanks.Value || d == null) return null;
            Game.Info.ObjectInfo oi = d.ObjectInfo;
            return oi == null ? null : oi.ListLaunchVehicle;
        }

        // Available for a flight, as the game lists rockets for the planner (ObjectInfoData.GetListLaunchVehicle): not on a
        // planned flight, and not one of the stand-in types of cyclical routes.
        internal static bool RocketAvailable(CustomUpdate.LaunchVehicle lv, Game.Company c)
        {
            if (lv == null || lv.launchVehicleType == null || !ReferenceEquals(lv.company, c)) return false;
            if (lv.launchVehicleType.ForCycleMission || lv.launchVehicleType.FakeForFacility) return false;
            return lv.spacecraft == null || !lv.spacecraft.IsPlanMission();
        }

        // A rocket's propellant load (costLaunch), in the class of its fuel.
        internal static void AddRocket(double[] cap, CustomUpdate.LaunchVehicle lv, Game.Company c)
        {
            if (!RocketAvailable(lv, c)) return;
            int k = ClassOf(lv.launchVehicleType.FuelTypeOnStart);
            double t = lv.launchVehicleType.costLaunch;
            if (k >= 0 && t > 0 && !float.IsInfinity((float)t)) cap[k] += t;
        }

        // Parked or arriving; a ship with a planned flight is about to take its hold away.
        internal static bool Parked(CustomUpdate.Spacecraft s)
        {
            if (s == null) return false;
            CustomUpdate.Spacecraft.EPhase p = s.CurrentPhase;
            return p == CustomUpdate.Spacecraft.EPhase.None || p == CustomUpdate.Spacecraft.EPhase.Landing;
        }

        // A ship's storage: its hold for any class, its propellant tanks for fluids. With Realistic Holds, a ship type that
        // has holds per class stores in each hold only its own class (liquid = fluids, bulk, cargo = goods), each hold a
        // ceiling and the total payload the cap on all of them together (the ship slots of the capacity array).
        internal static void AddShip(double[] cap, CustomUpdate.Spacecraft s, Game.Company c)
        {
            double[] h = ClassHolds(s, c);
            if (h != null)
                for (int mask = 1; mask < 8; mask++)
                {
                    double sum = 0;
                    for (int k = 0; k < NClass; k++) if ((mask & (1 << k)) != 0) sum += Math.Max(0, h[k]);
                    cap[Any + mask] += Math.Min(Math.Max(0, h[3]), sum);
                }
            else cap[Any] += Hold(s, c);
            cap[Fluids] += Tanks(s, c);
        }

        private static bool holdsLookedUp;
        private static Func<string, Game.Company, double[]> ceilingsOf;
        private static Func<string, double[]> holdsOf;

        // Realistic Holds' { liquid, bulk, cargo, total payload } of the ship's type, or null when it has one general hold.
        // RealisticHolds.HoldsApi.Ceilings; with Realistic Holds 1.0.0, HoldsOf (a fixed split, its sum as the total).
        internal static double[] ClassHolds(CustomUpdate.Spacecraft s, Game.Company c)
        {
            if (s == null || s.spacecraftType == null || excluded.Contains(s.spacecraftType.ID ?? "")) return null;
            if (!holdsLookedUp)
            {
                holdsLookedUp = true;
                Type t = AccessTools.TypeByName("RealisticHolds.HoldsApi");
                MethodInfo m2 = t == null ? null : AccessTools.Method(t, "Ceilings", new[] { typeof(string), typeof(Game.Company) });
                MethodInfo m1 = t == null ? null : AccessTools.Method(t, "HoldsOf", new[] { typeof(string) });
                if (m2 != null)
                    ceilingsOf = (Func<string, Game.Company, double[]>)Delegate.CreateDelegate(typeof(Func<string, Game.Company, double[]>), m2);
                else if (m1 != null)
                    holdsOf = (Func<string, double[]>)Delegate.CreateDelegate(typeof(Func<string, double[]>), m1);
                if (m2 != null || m1 != null)
                    Plugin.Log.LogInfo("Storage: Realistic Holds found; ship holds count for their own class" +
                        (m2 != null ? ", up to the ship's total payload." : " (older Realistic Holds: a fixed split of the payload)."));
            }
            if (ceilingsOf != null) return ceilingsOf(s.spacecraftType.ID, c);
            if (holdsOf == null) return null;
            double[] h = holdsOf(s.spacecraftType.ID);
            return h == null ? null : new[] { h[0], h[1], h[2], h[0] + h[1] + h[2] };
        }

        internal static double Hold(CustomUpdate.Spacecraft s, Game.Company c)
        {
            if (s == null || s.spacecraftType == null || excluded.Contains(s.spacecraftType.ID ?? "")) return 0;
            double h = s.spacecraftType.GetCargoCapacity(c);
            return h > 0 && !double.IsInfinity(h) ? h : 0;
        }

        internal static double Tanks(CustomUpdate.Spacecraft s, Game.Company c)
        {
            if (s == null || s.spacecraftType == null || excluded.Contains(s.spacecraftType.ID ?? "")) return 0;
            double h = s.spacecraftType.GetFuelCapacity(c);
            return h > 0 && !double.IsInfinity(h) ? h : 0;
        }

        private static readonly HashSet<string> warnedBuilding = new HashSet<string>();

        internal static void AddBuilding(double[] cap, FacilityBaseDescriptor fd, Game.Company c, long q)
        {
            try
            {
                double[] fix;
                if (fd.ID != null && fixedOfId.TryGetValue(fd.ID, out fix))
                    for (int k = 0; k <= NClass; k++) cap[k] += fix[k] * q;

                HashSet<ResourceDefinition> mined = fd.GetResourcesToMine(c);
                if (mined != null && mined.Count > 0)
                {
                    bool[] seen = new bool[NClass];
                    foreach (ResourceDefinition rd in mined)
                    {
                        int k = ClassOf(rd);
                        if (k >= 0 && !seen[k]) { seen[k] = true; cap[k] += mineDays.Value * fd.specialAbilityParameter * q; }
                    }
                }

                ESpecialAbilityFacilityNew a = fd.specialAbilityFacilityNew;
                if ((a & ESpecialAbilityFacilityNew.Refiner) != 0 && fd.refinerData != null)
                {
                    RefinerData.RefineryDataItem[] outs = fd.refinerData.GetOutput(c, fd);
                    if (outs != null)
                        foreach (RefinerData.RefineryDataItem o in outs)
                        {
                            int k = o == null ? -1 : ClassOf(o.resource);
                            if (k >= 0 && o.ratePerDay > 0) cap[k] += refineryDays.Value * o.ratePerDay * q;
                        }
                }

                if ((a & ESpecialAbilityFacilityNew.CrewCapacity) != 0 && fd.specialAbilityParameter > 0)
                    cap[Goods] += habitatDays.Value * supplyKg.Value / 1000.0 * fd.specialAbilityParameter * q;
            }
            catch (Exception e)
            {
                if (warnedBuilding.Add(fd.ID ?? "?")) Plugin.Log.LogError("Storage of " + fd.ID + " failed: " + e);
            }
        }

        // What overflows each class's own storage (buildings and ship tanks) goes to the shared storage: any-class
        // buildings and general ship holds (cap[Any]), and the class holds of ships (cap[Any + mask]). How much of the
        // overflow fits is a small flow problem (classes -> ships with a hold per class and a total payload, and -> the
        // any-class storage); its value is the cheapest cut, over the sets X of classes:
        //   fit = min( overflow of all classes, min over X != {} of (overflow of the classes not in X + cap[Any] + cap[Any + X]) )
        // Without class holds this is min(overflow, cap[Any]), as before.
        private static double[] Overflow(double[] cap, double[] stock)
        {
            double[] o = new double[NClass];
            for (int k = 0; k < NClass; k++) o[k] = Math.Max(0, stock[k] - cap[k]);
            return o;
        }

        private static double Cut(double[] cap, double[] o, int mask)
        {
            if (mask == 0) return o[0] + o[1] + o[2];
            double c = cap[Any] + cap[Any + mask];
            for (int k = 0; k < NClass; k++) if ((mask & (1 << k)) == 0) c += o[k];
            return c;
        }

        private static double Fit(double[] cap, double[] o)
        {
            double f = Cut(cap, o, 0);
            for (int mask = 1; mask < 8; mask++) f = Math.Min(f, Cut(cap, o, mask));
            return f;
        }

        // Room for more of class k at this location: its own storage, then what the shared storage still takes of it.
        internal static double Room(ObjectInfoData d, int k)
        {
            return Room(Capacity(d), Stock(d), k);
        }

        internal static double Room(double[] cap, double[] stock, int k)
        {
            double[] o = Overflow(cap, stock);
            // Adding x of class k raises every cut without k by x: the fit follows while x <= (cheapest cut with k) - (cheapest without).
            double with = double.MaxValue, without = double.MaxValue;
            for (int mask = 0; mask < 8; mask++)
            {
                double c = Cut(cap, o, mask);
                if ((mask & (1 << k)) != 0) with = Math.Min(with, c); else without = Math.Min(without, c);
            }
            return Math.Max(0, cap[k] - stock[k]) + Math.Max(0, with - without);
        }

        // Stock that nothing at the location can hold.
        internal static double Excess(double[] cap, double[] stock)
        {
            double[] o = Overflow(cap, stock);
            return Math.Max(0, o[0] + o[1] + o[2] - Fit(cap, o));
        }

        // Which classes `amount` t of the excess are in: the tonnes of each class whose removal lowers the excess one for one
        // (a class that the shared storage still holds is left alone). Used for the deletion, its warnings and starting storage.
        internal static double[] Unfit(double[] cap, double[] stock, double amount)
        {
            double[] o = Overflow(cap, stock);
            double[] take = new double[NClass];
            double left = amount;
            for (int pass = 0; pass < 12 && left > 1e-9; pass++)
            {
                // Removing x of class k lowers the excess by exactly x while x <= (cheapest cut without k) - (cheapest cut
                // with k). One class per pass (the one with the most such stock), then the cuts are worked out again.
                int best = -1;
                double bestX = 0;
                for (int k = 0; k < NClass; k++)
                {
                    if (o[k] <= 1e-9) continue;
                    double with = double.MaxValue, without = double.MaxValue;
                    for (int mask = 0; mask < 8; mask++)
                    {
                        double c = Cut(cap, o, mask);
                        if ((mask & (1 << k)) != 0) with = Math.Min(with, c); else without = Math.Min(without, c);
                    }
                    double x = Math.Min(o[k], Math.Max(0, without - with));
                    if (x > bestX + 1e-9) { bestX = x; best = k; }
                }
                if (best < 0) break;
                double step = Math.Min(left, bestX);
                take[best] += step; o[best] -= step;
                left -= step;
            }
            return take;
        }

        // ---------------------------------------------------------------- reporting

        private static readonly Dictionary<string, double> lost = new Dictionary<string, double>();
        private static readonly Dictionary<string, double> stopped = new Dictionary<string, double>();

        internal static string Where(ObjectInfoData d)
        {
            Game.Info.ObjectInfo oi = d.ObjectInfo;
            string n = oi == null ? "?" : oi.TrueObjectName;
            return n + " (" + (d.company == null ? "?" : d.company.ID) + ")";
        }

        internal static void NoteLost(ObjectInfoData d, int k, double t)
        {
            string key = Where(d) + ": " + ClassNames[k];
            double v; lost.TryGetValue(key, out v); lost[key] = v + t;
        }

        internal static void NoteStopped(ObjectInfoData d, string what, double share)
        {
            string key = Where(d) + ": " + what;
            double v; stopped.TryGetValue(key, out v); stopped[key] = Math.Max(v, share);
        }

        private static float nextReport;
        private static bool reportedActive;

        internal static void Tick()
        {
            if (!enabled.Value) return;
            float now = UnityEngine.Time.unscaledTime;
            if (loadedAt < 0f && !loadingNow && !Loading()) { loadedAt = now; reportedActive = false; }
            HardCap.Tick(now);
            StorageUnlocks.Tick(now, SinceLoad());
            if (now < nextReport) return;
            nextReport = now + 30f;
            if (!reportedActive && Active()) { reportedActive = true; ReportCapacities(); }
            if (lost.Count > 0)
            {
                foreach (KeyValuePair<string, double> kv in lost)
                    Plugin.Log.LogInfo("Storage full at " + kv.Key + ": " + F1(kv.Value) + " t not stored (last 30 s).");
                lost.Clear();
            }
            if (stopped.Count > 0)
            {
                foreach (KeyValuePair<string, double> kv in stopped)
                    Plugin.Log.LogInfo("Storage full at " + kv.Key + ": production held back (ran at " + F0(100 * (1 - kv.Value)) + " % at worst, last 30 s).");
                stopped.Clear();
            }
        }

        // When the limit starts: stock against capacity at each location where the player's company has anything.
        private static void ReportCapacities()
        {
            try
            {
                Manager.GameManager gm = MonoBehaviourSingleton<Manager.GameManager>.Instance;
                Game.Company player = gm == null ? null : gm.Player;
                if (player == null) return;
                foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(Game.Info.ObjectInfo)))
                {
                    Game.Info.ObjectInfo oi = o as Game.Info.ObjectInfo;
                    if (oi == null || !oi.gameObject.scene.IsValid()) continue;
                    ObjectInfoData d = oi.GetObjectInfoData(player);
                    if (d == null) continue;
                    double[] cap = Capacity(d), s = Stock(d);
                    if (s[0] + s[1] + s[2] + cap[0] + cap[1] + cap[2] + cap[Any] + cap[Any + 7] <= 0) continue;
                    StringBuilder b = new StringBuilder("Storage at " + Where(d) + ":");
                    for (int k = 0; k < NClass; k++)
                        b.Append(" " + ClassNames[k] + " " + F0(s[k]) + " / " + F0(cap[k]) + " t,");
                    b.Append(" any-class storage and general ship holds " + F0(cap[Any]) + " t");
                    if (cap[Any + 7] > 0)
                        b.Append(", ship class holds " + F0(cap[Any + 7]) + " t (fluids " + F0(cap[ShipSlot(Fluids)]) + ", bulk " +
                            F0(cap[ShipSlot(Bulk)]) + ", goods " + F0(cap[ShipSlot(Goods)]) + ")");
                    b.Append(".");
                    bool over = false;
                    for (int k = 0; k < NClass; k++) if (Room(cap, s, k) <= Eps && s[k] > 0) over = true;
                    if (over) b.Append(" FULL: nothing more is added until stock goes down" +
                        (Excess(cap, s) > Eps ? " (" + F0(Excess(cap, s)) + " t over capacity, kept until used)." : "."));
                    Plugin.Log.LogInfo(b.ToString());
                }
            }
            catch (Exception e) { Plugin.Log.LogError("Storage report failed: " + e); }
        }

        internal static string F0(double v) { return v.ToString("N0", Inv); }
        internal static string F1(double v) { return v.ToString("N1", Inv); }

        // ---------------------------------------------------------------- patches

        // Soft cap: an increase is cut to the room; decreases always pass.
        [HarmonyPatch(typeof(RowResourcesData), "set_Value")]
        internal static class SoftCapPatch
        {
            private static bool failed;

            private static void Prefix(RowResourcesData __instance, ref double value)
            {
                if (failed) return;
                try
                {
                    double old = __instance.Value;
                    if (!(value > old + Eps)) return;
                    int k = ClassOf(__instance.ResourcesType);
                    if (k < 0) return;
                    ObjectInfoData d = __instance.ObjectInfoData;
                    if (!Applies(d)) return;
                    List<RowResourcesData> rows = Rows(d);
                    if (rows == null || !rows.Contains(__instance)) return;   // a deposit, not a stockpile
                    double room = Room(d, k);
                    double add = value - old;
                    if (add <= room) return;
                    value = old + Math.Max(0, room);
                    NoteLost(d, k, add - Math.Max(0, room));
                }
                catch (Exception e)
                {
                    failed = true;
                    Plugin.Log.LogError("Storage limit failed, turned off for this session: " + e);
                }
            }
        }

        // Factories and refineries (facilities and station modules): run only as far as the outputs fit.
        // RefineStatic(objectInfoData, company, descriptor, refineScale, days, resourceBalance, fakeRefine)
        [HarmonyPatch(typeof(Game.ObjectInfoDataScripts.CustomFacilitiesAndModules.RefineryFacility), "RefineStatic")]
        internal static class RefinePatch
        {
            private static bool failed;

            private static void Prefix(ObjectInfoData __0, Game.Company __1, FacilityBaseDescriptor __2, ref double __3, double __4, bool __6)
            {
                if (failed || __6 || !(__3 > 0) || !(__4 > 0) || __2 == null || __2.refinerData == null) return;
                try
                {
                    if (!Applies(__0)) return;
                    double[] net = new double[NClass];
                    RefinerData.RefineryDataItem[] ins = __2.refinerData.Input;
                    if (ins != null)
                        foreach (RefinerData.RefineryDataItem i in ins)
                        {
                            int k = i == null ? -1 : ClassOf(i.resource);
                            if (k >= 0) net[k] -= i.ratePerDay * __4 * __3;
                        }
                    RefinerData.RefineryDataItem[] outs = __2.refinerData.GetOutput(__1, __2);
                    if (outs == null) return;
                    Manager.BonusController bc = __1 == null ? null : __1.BonusController;
                    foreach (RefinerData.RefineryDataItem o in outs)
                    {
                        int k = o == null ? -1 : ClassOf(o.resource);
                        if (k < 0) continue;
                        double bonus = bc == null ? 1.0 :
                            (double)bc.GetBonus(EBonus.ProductionEfficiency, __2, null) * (double)bc.GetBonus(EBonus.ProductionEfficiency, o.resource, null);
                        net[k] += o.ratePerDay * __4 * bonus * __3;
                    }
                    double[] cap = Capacity(__0), stock = Stock(__0);
                    double f = 1.0;
                    for (int k = 0; k < NClass; k++)
                        if (net[k] > Eps) f = Math.Min(f, Room(cap, stock, k) / net[k]);
                    if (f >= 1.0) return;
                    f = Math.Max(0, f);
                    NoteStopped(__0, __2.ID, 1 - f);
                    __3 *= f;
                }
                catch (Exception e)
                {
                    failed = true;
                    Plugin.Log.LogError("Storage: factory limit failed, turned off for this session: " + e);
                }
            }
        }

        // Mines, extractors and mining modules: a resource with no room is not mined, and its deposit is not touched.
        // UpdateMining(days, power, resourcesToMine, resourceBalance, fakeMining, forceUpdateResourceBalance)
        [HarmonyPatch(typeof(ObjectInfoData), "UpdateMining")]
        internal static class MinePatch
        {
            private static bool failed;

            private static void Prefix(ObjectInfoData __instance, ref HashSet<ResourceDefinition> __2, bool __4)
            {
                if (failed || __4 || __2 == null || __2.Count == 0) return;
                try
                {
                    if (!Applies(__instance)) return;
                    double[] cap = null, stock = null;
                    HashSet<ResourceDefinition> keep = null;
                    foreach (ResourceDefinition rd in __2)
                    {
                        int k = ClassOf(rd);
                        if (k < 0) continue;
                        if (cap == null) { cap = Capacity(__instance); stock = Stock(__instance); }
                        if (Room(cap, stock, k) > Eps) continue;
                        if (keep == null) keep = new HashSet<ResourceDefinition>(__2);   // never change the descriptor's own set
                        keep.Remove(rd);
                        NoteStopped(__instance, "mining " + rd.ID, 1.0);
                    }
                    if (keep != null) __2 = keep;
                }
                catch (Exception e)
                {
                    failed = true;
                    Plugin.Log.LogError("Storage: mining limit failed, turned off for this session: " + e);
                }
            }
        }

        // Orbital gas extractor: stops when none of the gases it can take has room.
        // UpdateMiningOrbitalGasExtractor(days, power, descriptor, resourceBalance, fakeMining)
        [HarmonyPatch(typeof(ObjectInfoData), "UpdateMiningOrbitalGasExtractor")]
        internal static class GasPatch
        {
            private static bool failed;

            private static bool Prefix(ObjectInfoData __instance, bool __4)
            {
                if (failed || __4) return true;
                try
                {
                    if (!Applies(__instance)) return true;
                    List<RowExploredResourcesData> gases = __instance.GetResourcesDepositsSortedByExplorationLevelAndMiningFactorForOrbitalGas();
                    if (gases == null || gases.Count == 0) return true;
                    double[] cap = Capacity(__instance), stock = Stock(__instance);
                    foreach (RowExploredResourcesData g in gases)
                    {
                        int k = g == null ? -1 : ClassOf(g.ResourceType);
                        if (k < 0 || Room(cap, stock, k) > Eps) return true;
                    }
                    NoteStopped(__instance, "orbital gas extraction", 1.0);
                    return false;
                }
                catch (Exception e)
                {
                    failed = true;
                    Plugin.Log.LogError("Storage: gas extractor limit failed, turned off for this session: " + e);
                    return true;
                }
            }
        }

        // A landing ship's hold counts at its destination while it unloads (it stays parked there).
        [HarmonyPatch(typeof(CustomUpdate.Spacecraft), "GiveResourcesWhenLand")]
        internal static class LandingPatch
        {
            private static void Prefix(CustomUpdate.Spacecraft __instance) { Landing = __instance; }
            private static Exception Finalizer(Exception __exception) { Landing = null; return __exception; }
        }

        // Every load (a new game loads its start save too): the limit is off until the grace period after it.
        // Patched by name: touching LoadSaveManager directly needs more Sirenix references.
        [HarmonyPatch]
        internal static class LoadPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(AccessTools.TypeByName("Manager.LoadSaveManager"), "ExtractAllFromSaveData");
            }

            private static void Prefix() { LoadStarting(); loadingNow = true; loadedAt = -1f; capCache.Clear(); Landing = null; HardCap.Reset(); StartStorage.Reset(); }
            private static Exception Finalizer(Exception __exception) { loadingNow = false; loadedAt = -1f; return __exception; }
        }

        // A new game: the game edits the chosen start save, then loads it (the same hook Realistic Techs uses).
        [HarmonyPatch(typeof(Manager.GameManager), "EndGameToStartLoadFromFileAndModifySaveGameData")]
        internal static class NewGamePatch
        {
            private static void Prefix() { NewGameStarting(); }
        }

        [HarmonyPatch(typeof(Manager.ObjectInfoManager), "Update")]
        internal static class TickPatch
        {
            private static bool failed;

            private static void Postfix()
            {
                if (failed) return;
                try { Tick(); }
                catch (Exception e) { failed = true; Plugin.Log.LogError("Storage tick failed: " + e); }
            }
        }
    }
}
