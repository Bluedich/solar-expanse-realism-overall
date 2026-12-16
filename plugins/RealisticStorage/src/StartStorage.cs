// Starting storage: a few seconds after a new game starts (and topped up until the limit starts), any stock of the player's
// company that its buildings and ships cannot hold gets storage buildings, built at once and free, so nothing is ever over
// capacity. Measured, not configured: it follows the start saves, Teddit's starting_resources.yaml and the Earth start
// supplies as they are. A save from before this mod (no storage building anywhere) is converted the same way, once, when the
// limit starts. Any other loaded save gets nothing: what overflows there is deleted (or kept, with DeleteOverflow off).
//
// Per class, few large buildings: as many full largest ones as fit, then the smallest one that holds the rest ([StartStorage] Families, the first family the location allows: surface
// buildings on a body, orbital ones in an orbit, station modules on a station), and Margin on top.
// C# 5 (see build.ps1).

using System;
using System.Collections.Generic;
using System.Text;
using BepInEx.Configuration;
using Data.ScriptableObject;
using Game.ObjectInfoDataScripts;

namespace RealisticStorage
{
    internal static class StartStorage
    {
        private static ConfigEntry<bool> enabled;
        private static ConfigEntry<float> margin;
        internal static ConfigEntry<float> delay;
        private static ConfigEntry<string> families;

        // class (Fluids, Bulk, Goods) -> families tried in order; a family = building IDs, largest first
        private static readonly List<string[]>[] byClass = { new List<string[]>(), new List<string[]>(), new List<string[]>() };

        internal static void Bind(ConfigFile cfg)
        {
            enabled = cfg.Bind("StartStorage", "Enabled", true,
                "New games, and saves from before this mod (no storage building anywhere): stock the company's buildings and ships " +
                "cannot hold gets free storage buildings. Other saves get none.");
            margin = cfg.Bind("StartStorage", "Margin", 0.1f, "Extra capacity on top of the stock, as a share (0.1 = 10 %).");
            delay = cfg.Bind("StartStorage", "DelaySeconds", 5f,
                "Seconds (real time) after a save has loaded before starting storage is placed. It is topped up every 5 s after that " +
                "until the limit starts ([General] StartGraceSeconds), as starting resources and supplies arrive.");
            families = cfg.Bind("StartStorage", "Families",
                "Fluids: build_storage_tank_l, build_storage_tank_m, build_storage_tank_s | build_storage_otank_l, build_storage_otank_m, build_storage_otank_s | " +
                "build_storage_rack_l, build_storage_rack_m, build_storage_rack_s | module_station_storage_l, module_station_storage_m, module_station_storage_s; " +
                "Bulk: build_storage_yard_l, build_storage_yard_m, build_storage_yard_s | build_storage_rack_l, build_storage_rack_m, build_storage_rack_s | " +
                "module_station_storage_l, module_station_storage_m, module_station_storage_s; " +
                "Goods: build_storage_ware_l, build_storage_ware_m, build_storage_ware_s | build_storage_rack_l, build_storage_rack_m, build_storage_rack_s | " +
                "module_station_storage_l, module_station_storage_m, module_station_storage_s",
                "Buildings used, per class: families separated by '|', tried in order (the first one the location allows), each " +
                "listed largest first. Classes separated by ';'. Their capacity is [Buildings] Fixed.");
            foreach (List<string[]> l in byClass) l.Clear();
            foreach (string cls in families.Value.Split(';'))
            {
                int colon = cls.IndexOf(':');
                if (colon <= 0) continue;
                int k = Array.FindIndex(Storage.ClassNames, n => string.Equals(n, cls.Substring(0, colon).Trim(), StringComparison.OrdinalIgnoreCase));
                if (k < 0 || k >= Storage.NClass) { Plugin.Log.LogError("Bad [StartStorage] Families class '" + cls.Trim() + "'."); continue; }
                foreach (string fam in cls.Substring(colon + 1).Split('|'))
                {
                    List<string> ids = new List<string>();
                    foreach (string id in fam.Split(',')) if (id.Trim().Length > 0) ids.Add(id.Trim());
                    if (ids.Count > 0) byClass[k].Add(ids.ToArray());
                }
            }
        }

        private static Dictionary<string, FacilityBaseDescriptor> descriptors;
        private static readonly HashSet<string> warned = new HashSet<string>();

        private static FacilityBaseDescriptor Find(string id)
        {
            if (descriptors == null || !descriptors.ContainsKey(id))
            {
                descriptors = new Dictionary<string, FacilityBaseDescriptor>(StringComparer.Ordinal);
                foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(FacilityBaseDescriptor)))
                {
                    FacilityBaseDescriptor f = o as FacilityBaseDescriptor;
                    string fid = null;
                    try { fid = f == null ? null : f.ID; } catch { }
                    if (fid != null && !descriptors.ContainsKey(fid)) descriptors[fid] = f;
                }
            }
            FacilityBaseDescriptor r;
            return descriptors.TryGetValue(id, out r) ? r : null;
        }

        // Capacity one unit adds for class k (its own class, or any class).
        private static double UnitCap(FacilityBaseDescriptor fd, Game.Company c, int k)
        {
            double[] one = new double[Storage.Len];
            Storage.AddBuilding(one, fd, c, 1);
            return one[k] + one[Storage.Any];
        }

        // ---------------------------------------------------------------- when

        internal enum CoverState { No, Yes, Wait }
        private static int conversion = -1;   // this load: -1 not known yet, 0 the player already has storage buildings, 1 none

        internal static void Reset() { conversion = -1; }

        // Teddit has created the storage buildings (on the first load of a session it does so a little after loading).
        private static bool Ready() { return Find("build_storage_tank_m") != null || Find("build_storage_otank_s") != null; }

        // Whether the first check after this load places starting storage: a new game, or a save from before this mod (the
        // player has no storage building anywhere). A save played with it never gets free storage again, whatever overflows
        // (with DeleteOverflow off, overflow can last). Wait: not decided until Teddit has created the buildings.
        internal static CoverState Covers(float sinceLoad)
        {
            if (!enabled.Value) return CoverState.No;
            if (!Ready()) return sinceLoad < Storage.GraceSeconds + 60f ? CoverState.Wait : CoverState.No;
            if (Storage.IsNewGame) return CoverState.Yes;
            if (conversion < 0)
            {
                conversion = 1;
                List<ObjectInfoData> datas = HardCap.PlayerDatas();
                if (datas != null)
                    foreach (ObjectInfoData d in datas)
                    {
                        if (d == null || d.ListFacility == null) continue;
                        foreach (Facility f in d.ListFacility)
                            if (f != null && f.facilityDescriptor != null && IsStorageBuilding(f.facilityDescriptor.ID)) { conversion = 0; break; }
                        if (conversion == 0) break;
                    }
                if (conversion == 1) Plugin.Log.LogInfo("Starting storage: no storage building in this save, converting it (overflow gets storage once).");
            }
            return conversion == 1 ? CoverState.Yes : CoverState.No;
        }

        private static readonly string[] OurPrefixes = { "build_storage_", "module_storage_", "module_station_storage_" };

        private static bool IsStorageBuilding(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            foreach (string p in OurPrefixes) if (id.StartsWith(p, StringComparison.Ordinal)) return true;
            foreach (List<string[]> l in byClass) foreach (string[] fam in l) if (Array.IndexOf(fam, id) >= 0) return true;
            return false;
        }

        // ---------------------------------------------------------------- what

        // Adds storage at d for whatever overflows. True if anything was added.
        internal static bool Cover(ObjectInfoData d)
        {
            if (!enabled.Value || d == null || Storage.SinceLoad() < 0 || !Storage.ForCompany(d)) return false;
            double[] cap = Storage.Capacity(d), s = Storage.Stock(d);
            double excess = Storage.Excess(cap, s);
            if (excess <= 0.5) return false;
            if (!Ready()) return false;   // Teddit has not created them yet
            double[] unfit = Storage.Unfit(cap, s, excess);   // per class, what nothing there holds (ship holds and any-class storage counted)
            Game.Company c = d.company;
            StringBuilder log = new StringBuilder();
            bool added = false;
            for (int k = 0; k < Storage.NClass; k++)
            {
                double need = unfit[k] * (1 + Math.Max(0, margin.Value));
                if (need <= 0.5) continue;
                bool placed = false;
                foreach (string[] fam in byClass[k])
                {
                    List<FacilityBaseDescriptor> fds = new List<FacilityBaseDescriptor>();
                    List<double> caps = new List<double>();
                    foreach (string id in fam)
                    {
                        FacilityBaseDescriptor fd = Find(id);
                        double u = fd == null ? 0 : UnitCap(fd, c, k);
                        if (fd != null && u > 0 && d.CanAddFacility(fd, null)) { fds.Add(fd); caps.Add(u); }
                    }
                    if (fds.Count == 0) continue;
                    // few, large buildings: as many of the largest as are full, then the smallest single one that
                    // holds the rest (44,500 t of fluids -> 3 Propellant Terminals, 570 t of bulk -> 1 Materials Yard)
                    int[] count = new int[fds.Count];
                    count[0] = (int)Math.Floor(need / caps[0]);
                    double left = need - count[0] * caps[0];
                    if (left > 0.5)
                    {
                        int best = 0;
                        for (int i = 0; i < fds.Count; i++) if (caps[i] >= left && caps[i] < caps[best]) best = i;
                        count[best]++;
                    }
                    for (int i = 0; i < fds.Count; i++)
                    {
                        if (count[i] <= 0) continue;
                        // one at a time, as Teddit's facility_placements does: with a count above 1 the game builds
                        // only the first and queues the rest for construction
                        for (int j = 0; j < count[i]; j++) d.AddFacility(fds[i], true, 1, false, null);
                        log.Append((log.Length == 0 ? "" : ", ") + count[i] + " x " + fds[i].ID);
                        added = true;
                    }
                    placed = true;
                    break;
                }
                if (!placed && warned.Add(Storage.Where(d) + Storage.ClassNames[k])) Plugin.Log.LogWarning("Starting storage at " + Storage.Where(d) + ": no " + Storage.ClassNames[k] +
                    " storage can be built there ([StartStorage] Families); " + Storage.F0(need) + " t stay over capacity.");
            }
            if (added)
            {
                Storage.ForgetCapacity(d);
                Plugin.Log.LogInfo("Starting storage at " + Storage.Where(d) + ": " + log + " (built at once, free).");
            }
            return added;
        }
    }
}
