// Storage capacity, the hard cap and the production stop.
//
// Every change to a company's stockpile at a location goes through RowResourcesData.set_Value (mining, factories,
// deliveries, market purchases, scrapping, life support). Each stored resource belongs to a class (fluids, bulk,
// goods); resources in no class (energy, people) are not limited.
//
//   Capacity of a location, per class: what its buildings hold (rules below plus [Buildings] Fixed), and, for any
//   class, the cargo capacity of the company's ships parked there (their propellant tanks for fluids) (and of a ship while it unloads on landing;
//   with Realistic Holds, a ship's liquid, bulk and cargo holds count for fluids, bulk and goods only). A
//   ship with a planned flight (phase PlanedMission, Launch, Fly) no longer counts: it is about to leave.
//   Room for class k = (building capacity of k - stock of k, if positive) + (ship holds - everything that
//   overflows its class's buildings, if positive).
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
// The cap is off while a save loads and for [General] StartGraceSeconds after (the start save is loaded through
// the same setter, and the Earth start supplies and Teddit's starting resources arrive in the first minutes).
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
        internal static readonly string[] ClassNames = { "Fluids", "Bulk", "Goods", "Any" };
        private const double Eps = 1e-6;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static ConfigEntry<bool> enabled, playerOnly;
        private static ConfigEntry<float> graceSeconds, mineDays, refineryDays, habitatDays, supplyKg;
        private static ConfigEntry<string>[] classLists = new ConfigEntry<string>[NClass];
        private static ConfigEntry<string> fixedCaps, excludedShips, containerShips;
        internal static ConfigEntry<bool> deleteOverflow;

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
                "Seconds (real time) after a save has loaded before the limit applies. The Earth start supplies (Realistic Techs) arrive " +
                "over the first 120 s and Teddit adds starting resources a little after loading.");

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
            return new[] { typeof(SoftCapPatch), typeof(RefinePatch), typeof(MinePatch), typeof(GasPatch), typeof(LandingPatch), typeof(LoadPatch), typeof(TickPatch),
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
                " days of supplies. Starts " + F0(graceSeconds.Value) + " s after a save loads. " +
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

        // True once a save has loaded and the grace period has passed.
        internal static bool Active()
        {
            if (!enabled.Value) return false;
            if (loadingNow || Loading()) { loadedAt = -1f; return false; }
            return loadedAt >= 0f && UnityEngine.Time.unscaledTime - loadedAt >= graceSeconds.Value;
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
            double[] cap = new double[NClass + 1];
            Game.Company c = d.company;
            List<Facility> fac = d.ListFacility;
            if (fac != null)
                for (int i = 0; i < fac.Count; i++)
                {
                    Facility f = fac[i];
                    if (f == null || f.facilityDescriptor == null) continue;
                    long q = f.Quantity;
                    if (q <= 0) continue;
                    AddBuilding(cap, f.facilityDescriptor, c, q);
                }
            List<CustomUpdate.Spacecraft> ships = d.ListSpaceCrafts;
            if (ships != null)
                for (int i = 0; i < ships.Count; i++)
                    if (Parked(ships[i])) AddShip(cap, ships[i], c);
            return cap;
        }

        // Parked or arriving; a ship with a planned flight is about to take its hold away.
        internal static bool Parked(CustomUpdate.Spacecraft s)
        {
            if (s == null) return false;
            CustomUpdate.Spacecraft.EPhase p = s.CurrentPhase;
            return p == CustomUpdate.Spacecraft.EPhase.None || p == CustomUpdate.Spacecraft.EPhase.Landing;
        }

        // A ship's storage: its hold for any class, its propellant tanks for fluids. With Realistic Holds, a ship type that
        // has holds per class stores in each hold only its own class (liquid = fluids, bulk, cargo = goods).
        internal static void AddShip(double[] cap, CustomUpdate.Spacecraft s, Game.Company c)
        {
            double[] h = ClassHolds(s);
            if (h != null) { cap[Fluids] += h[0]; cap[Bulk] += h[1]; cap[Goods] += h[2]; }
            else cap[Any] += Hold(s, c);
            cap[Fluids] += Tanks(s, c);
        }

        private static bool holdsLookedUp;
        private static Func<string, double[]> holdsOf;

        // Realistic Holds' { liquid, bulk, cargo } of the ship's type (RealisticHolds.HoldsApi.HoldsOf), or null.
        internal static double[] ClassHolds(CustomUpdate.Spacecraft s)
        {
            if (s == null || s.spacecraftType == null || excluded.Contains(s.spacecraftType.ID ?? "")) return null;
            if (!holdsLookedUp)
            {
                holdsLookedUp = true;
                Type t = AccessTools.TypeByName("RealisticHolds.HoldsApi");
                MethodInfo m = t == null ? null : AccessTools.Method(t, "HoldsOf", new[] { typeof(string) });
                if (m != null)
                {
                    holdsOf = (Func<string, double[]>)Delegate.CreateDelegate(typeof(Func<string, double[]>), m);
                    Plugin.Log.LogInfo("Storage: Realistic Holds found; ship holds count for their own class.");
                }
            }
            return holdsOf == null ? null : holdsOf(s.spacecraftType.ID);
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

        // Room for one more tonne of class k at this location, ship holds shared between classes.
        internal static double Room(ObjectInfoData d, int k)
        {
            return Room(Capacity(d), Stock(d), k);
        }

        internal static double Room(double[] cap, double[] stock, int k)
        {
            double overflow = 0;
            for (int i = 0; i < NClass; i++) overflow += Math.Max(0, stock[i] - cap[i]);
            return Math.Max(0, cap[k] - stock[k]) + Math.Max(0, cap[Any] - overflow);
        }

        // Stock that nothing at the location can hold: what overflows its class's buildings, less the ship holds.
        internal static double Excess(double[] cap, double[] stock)
        {
            double overflow = 0;
            for (int i = 0; i < NClass; i++) overflow += Math.Max(0, stock[i] - cap[i]);
            return Math.Max(0, overflow - cap[Any]);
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
                    if (s[0] + s[1] + s[2] + cap[0] + cap[1] + cap[2] + cap[Any] <= 0) continue;
                    StringBuilder b = new StringBuilder("Storage at " + Where(d) + ":");
                    for (int k = 0; k < NClass; k++)
                        b.Append(" " + ClassNames[k] + " " + F0(s[k]) + " / " + F0(cap[k]) + " t,");
                    b.Append(" ship holds and any-class " + F0(cap[Any]) + " t.");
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

            private static void Prefix() { loadingNow = true; loadedAt = -1f; capCache.Clear(); Landing = null; HardCap.Reset(); }
            private static Exception Finalizer(Exception __exception) { loadingNow = false; loadedAt = -1f; return __exception; }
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
