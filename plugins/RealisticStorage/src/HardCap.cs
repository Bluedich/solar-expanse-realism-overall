// The hard cap: nothing stays at a location without a building or a parked ship to hold it.
//
//   Refused (player actions, with the reason shown):
//   - a flight whose departing ships' holds are needed for what stays at the start (the mission planner's Schedule
//     button fails its cargo check; the reason is added to its tooltip);
//   - a flight with a payload container (it delivers and does not stay) to a destination without room for its cargo;
//   - scrapping a building or a parked ship whose storage is needed (the window's Scrap button is greyed out, the reason
//     in its tooltip).
//   Deleted: whatever still ends up without storage. Each second, for every location of the player's company, the
//   stock nothing can hold ("excess") may only go down; any rise (a ship left on a cyclical or earlier planned
//   flight, a cargo was unloaded by a ship that leaves again, several buildings were scrapped at once) is deleted
//   from the classes that overflow, in proportion to each resource's stock, and logged.
//   Excess that was there when the limit started (the starting stock) is kept and goes as it is used.
// C# 5 (see build.ps1).

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Data.ScriptableObject;
using Game.Info;
using Game.ObjectInfoDataScripts;
using Game.UI.Windows.Elements.ObjectInfoElements;
using Game.UI.Windows.Elements.PlanMissionElements;
using HarmonyLib;
using ScriptableObjectScripts;

namespace RealisticStorage
{
    internal static class HardCap
    {
        private const double Tol = 0.5;   // tonnes: rounding in the game's own cargo and fuel sums

        // ---------------------------------------------------------------- deletion backstop

        private static readonly Dictionary<ObjectInfoData, double> baseline = new Dictionary<ObjectInfoData, double>();
        private static readonly HashSet<ObjectInfoData> pending = new HashSet<ObjectInfoData>();
        private static float nextCheck, nextEarly;
        private static FieldInfo playerDatasField;
        private static bool playerDatasLookedUp;

        internal static void Reset() { baseline.Clear(); pending.Clear(); lastParam = null; lastReason = null; }

        internal static void Tick(float now)
        {
            if (now < nextCheck) return;
            nextCheck = now + 1f;
            if (!Storage.Active())
            {
                baseline.Clear(); pending.Clear();
                // before the limit starts: starting storage, placed early and topped up as starting stock arrives
                float since = Storage.SinceLoad();
                if (since >= StartStorage.delay.Value && now >= nextEarly)
                {
                    nextEarly = now + 5f;
                    List<ObjectInfoData> early = PlayerDatas();
                    if (early != null) for (int i = 0; i < early.Count; i++) StartStorage.Cover(early[i]);
                }
                return;
            }
            List<ObjectInfoData> datas = PlayerDatas();
            if (datas == null) return;
            for (int i = 0; i < datas.Count; i++)
            {
                ObjectInfoData d = datas[i];
                if (!Storage.Applies(d)) continue;
                double[] cap = Storage.Capacity(d), s = Storage.Stock(d);
                double e = Storage.Excess(cap, s);
                double b;
                if (!baseline.TryGetValue(d, out b))
                {
                    // first check after a load: starting storage for whatever overflows, then the baseline
                    if (StartStorage.Cover(d)) { cap = Storage.Capacity(d); e = Storage.Excess(cap, s); }
                    baseline[d] = e;
                    continue;
                }
                if (e <= b) { baseline[d] = e; pending.Remove(d); continue; }
                if (e <= b + Tol || !Storage.deleteOverflow.Value) { pending.Remove(d); continue; }
                // seen twice in a row (a second apart) before anything is deleted: a ship can drop out of the
                // location's list for a moment while it lands or changes phase
                if (pending.Add(d)) continue;
                pending.Remove(d);
                Delete(d, cap, s, e - b);
            }
        }

        // Removes `amount` t from the classes that overflow their buildings, in proportion to each resource's stock.
        private static string Delete(ObjectInfoData d, double[] cap, double[] s, double amount)
        {
            double[] over = new double[Storage.NClass];
            double total = 0;
            for (int k = 0; k < Storage.NClass; k++) { over[k] = Math.Max(0, s[k] - cap[k]); total += over[k]; }
            if (total <= 0) return null;
            List<RowResourcesData> rows = Storage.Rows(d);
            if (rows == null) return null;
            Dictionary<string, double> byRes = new Dictionary<string, double>();
            double done = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                RowResourcesData r = rows[i];
                int k = r == null ? -1 : Storage.ClassOf(r.ResourcesType);
                if (k < 0 || over[k] <= 0 || s[k] <= 0) continue;
                double v = r.Value;
                if (!(v > 0) || double.IsInfinity(v)) continue;
                double cut = Math.Min(v, amount * over[k] / total * v / s[k]);
                if (cut <= 0) continue;
                r.Value = v - cut;
                done += cut;
                string name = r.ResourcesType.ID ?? "?";
                double t; byRes.TryGetValue(name, out t); byRes[name] = t + cut;
            }
            if (done <= 0) return null;
            StringBuilder b = new StringBuilder();
            foreach (KeyValuePair<string, double> kv in byRes)
                b.Append((b.Length == 0 ? "" : ", ") + Name(kv.Key) + " " + Storage.F1(kv.Value) + " t");
            string line = Storage.Where(d) + ": " + Storage.F1(done) + " t (" + b + ")";
            Plugin.Log.LogInfo("Storage: deleted at " + line + ", left without storage.");
            return line;
        }

        private static List<ObjectInfoData> PlayerDatas()
        {
            if (!playerDatasLookedUp)
            {
                playerDatasLookedUp = true;
                playerDatasField = AccessTools.Field(typeof(Manager.ObjectInfoManager), "playerObjectInfoDatas");
                if (playerDatasField == null) Plugin.Log.LogWarning("ObjectInfoManager.playerObjectInfoDatas not found: overflow is not deleted.");
            }
            if (playerDatasField == null) return null;
            Manager.ObjectInfoManager m = MonoBehaviourSingleton<Manager.ObjectInfoManager>.Instance;
            return m == null ? null : playerDatasField.GetValue(m) as List<ObjectInfoData>;
        }

        private static string Name(string id)
        {
            return id.StartsWith("id_resource_", StringComparison.OrdinalIgnoreCase) ? id.Substring(12) : id;
        }

        // ---------------------------------------------------------------- mission planner

        private static PMMissionParameter lastParam;
        private static string lastReason;

        // Null when the flight is fine.
        internal static string CheckFlight(PMMissionParameter p)
        {
            if (p == null || !Storage.Active()) return null;
            Game.Company c = p.FlyCompany;
            if (c == null || !c.IsPlayer) return null;

            double[] cargo = new double[Storage.NClass];
            double cargoTotal = 0;
            CargoAll ca = p.CargoAll;
            if (ca != null && ca.listCargo != null)
                foreach (Cargo g in ca.listCargo)
                {
                    if (g == null || g.crew) continue;
                    int k = Storage.ClassOf(g.resourceType);
                    double m = g.cargoMass;
                    if (k >= 0 && m > 0) { cargo[k] += m; cargoTotal += m; }
                }

            List<ISpacecraftInfo> ships = new List<ISpacecraftInfo>();
            if (p.SCList != null) ships.AddRange(p.SCList);
            if (ships.Count == 0 && p.SC != null) ships.Add(p.SC);

            // Start: the departing ships' holds go, the cargo goes with them.
            ObjectInfoData start = p.StartData;
            bool container = false;
            double holds = 0, tanks = 0;
            foreach (ISpacecraftInfo sc in ships)
            {
                if (sc == null) continue;
                if (Storage.IsContainer(sc.GetTypeSpaceCraft())) container = true;
                CustomUpdate.Spacecraft s = sc as CustomUpdate.Spacecraft;
                if (s != null && start != null && start.ListSpaceCrafts != null && start.ListSpaceCrafts.Contains(s) && Storage.Parked(s))
                { holds += Storage.Hold(s, c); tanks += Storage.Tanks(s, c); }
            }
            if (holds + tanks > 0 && Storage.Applies(start))
            {
                double[] cap = Storage.Capacity(start), s = Storage.Stock(start);
                double e0 = Storage.Excess(cap, s);
                double[] cap1 = (double[])cap.Clone();
                cap1[Storage.Any] = Math.Max(0, cap1[Storage.Any] - holds);
                cap1[Storage.Fluids] = Math.Max(0, cap1[Storage.Fluids] - tanks);
                double[] s1 = (double[])s.Clone();
                for (int k = 0; k < Storage.NClass; k++) s1[k] = Math.Max(0, s1[k] - cargo[k]);
                int fk = Storage.ClassOf(p.FuelNeedToStart);
                if (fk >= 0) s1[fk] = Math.Max(0, s1[fk] - Math.Max(0, p.FuelValueToRemove));
                double e1 = Storage.Excess(cap1, s1);
                if (e1 > e0 + Tol)
                    return "Storage at " + Storage.Where(start) + ": " + Storage.F0(e1 - e0) + " t would be left without storage " +
                        "when the ship leaves (its hold or tanks are needed). Load it as cargo, use it, or build storage first.";
            }

            // Destination of a payload container: the cargo must fit.
            if (container && cargoTotal > Tol)
            {
                ObjectInfoData t = p.TargetData;
                double[] cap = t == null ? new double[Storage.NClass + 1] : Storage.Capacity(t);
                double[] s = t == null ? new double[Storage.NClass] : Storage.Stock(t);
                double e0 = Storage.Excess(cap, s);
                double[] s2 = (double[])s.Clone();
                for (int k = 0; k < Storage.NClass; k++) s2[k] += cargo[k];
                double e2 = Storage.Excess(cap, s2);
                if (e2 > e0 + Tol)
                {
                    string where = t != null ? Storage.Where(t) : (p.Target != null ? p.Target.TrueObjectName : "the destination");
                    StringBuilder b = new StringBuilder();
                    for (int k = 0; k < Storage.NClass; k++)
                        if (cargo[k] > 0) b.Append((b.Length == 0 ? "" : ", ") + Storage.ClassNames[k] + " " + Storage.F0(cargo[k]) + " t (room " +
                            Storage.F0(Storage.Room(cap, s, k)) + " t)");
                    return "Storage at " + where + ": no room for the payload container's cargo (" + b + "). " +
                        "The container does not stay; build storage there or park a ship first.";
                }
            }
            return null;
        }

        // The planner's cargo check (its result feeds the Schedule button).
        [HarmonyPatch(typeof(PMMissionParameter), "CheckCanRemoveResourcesCargoLoadLimit")]
        internal static class PlannerPatch
        {
            private static bool failed;

            private static void Postfix(PMMissionParameter __instance, ref bool __result)
            {
                if (failed) return;
                try
                {
                    string why = __result ? CheckFlight(__instance) : null;
                    lastParam = __instance;
                    lastReason = why;
                    if (why != null) __result = false;
                }
                catch (Exception e)
                {
                    failed = true;
                    Plugin.Log.LogError("Storage: flight check failed, turned off for this session: " + e);
                }
            }
        }

        // The Schedule button's "why not" tooltip.
        [HarmonyPatch(typeof(PMTabSchedule), "GetTextToltip")]
        internal static class PlannerTooltipPatch
        {
            private static void Postfix(PMMissionParameter PMMissionParameter, ref string __result)
            {
                if (lastReason == null || PMMissionParameter == null || !ReferenceEquals(PMMissionParameter, lastParam)) return;
                __result = (__result ?? "") + "\n<color=#FF9060>" + lastReason + "</color>";
            }
        }

        // ---------------------------------------------------------------- scrapping

        // Why scrapping would be refused: taking `lost` capacity from d would leave stock without storage. Null if fine.
        private static string ScrapReason(ObjectInfoData d, double[] lost, string what)
        {
            if (d == null || !Storage.Applies(d)) return null;
            double[] cap = Storage.Capacity(d), s = Storage.Stock(d);
            double[] cap1 = (double[])cap.Clone();
            for (int k = 0; k <= Storage.NClass; k++) cap1[k] = Math.Max(0, cap1[k] - lost[k]);
            double e0 = Storage.Excess(cap, s), e1 = Storage.Excess(cap1, s);
            if (e1 <= e0 + Tol) return null;
            return "Cannot scrap " + what + ": " + Storage.F0(e1 - e0) + " t stored at " + Storage.Where(d) +
                " would be left without storage. Move or use it first, or build other storage.";
        }

        private static string FacilityReason(Facility f)
        {
            if (f == null || f.facilityDescriptor == null || f.Quantity <= 0) return null;
            ObjectInfoData d = f.ObjectInfoData;
            if (d == null) return null;
            double[] one = new double[Storage.NClass + 1];
            Storage.AddBuilding(one, f.facilityDescriptor, d.company, 1);
            return ScrapReason(d, one, "this building");
        }

        private static string ShipReason(CustomUpdate.Spacecraft s)
        {
            if (s == null || !Storage.Parked(s)) return null;
            Game.Company c = s.GetCompany();
            ObjectInfo at = s.GetActualPosition();
            ObjectInfoData d = at == null || c == null ? null : at.GetObjectInfoData(c);
            if (d == null || d.ListSpaceCrafts == null || !d.ListSpaceCrafts.Contains(s)) return null;
            double[] lost = new double[Storage.NClass + 1];
            Storage.AddShip(lost, s, c);
            return ScrapReason(d, lost, "this ship");
        }

        // The windows' Scrap buttons: greyed out, with the reason as tooltip, while scrapping would be refused.
        private sealed class TipState { public string Text, KeyNonInteractable; public bool ShowCustom, NoTipWhenOff, Added; }
        private static readonly Dictionary<UnityEngine.UI.Button, TipState> greyed = new Dictionary<UnityEngine.UI.Button, TipState>();
        private static readonly FieldInfo fShowCustom = AccessTools.Field(typeof(ShowToolTip), "showCustomFromCode");
        private static readonly FieldInfo fNoTipWhenOff = AccessTools.Field(typeof(ShowToolTip), "notInteractableNoTooltip");

        private static void SetButton(UnityEngine.UI.Button b, string why)
        {
            if (b == null) return;
            TipState st;
            bool had = greyed.TryGetValue(b, out st);
            ShowToolTip tip = b.GetComponent<ShowToolTip>();
            if (why != null)
            {
                if (!had)
                {
                    st = new TipState();
                    if (tip == null) { tip = b.gameObject.AddComponent<ShowToolTip>(); st.Added = true; }
                    st.Text = tip.CustomTextFromCode;
                    st.KeyNonInteractable = tip.KeyNonInteractableTooltip;
                    st.ShowCustom = fShowCustom != null && (bool)fShowCustom.GetValue(tip);
                    st.NoTipWhenOff = fNoTipWhenOff != null && (bool)fNoTipWhenOff.GetValue(tip);
                    greyed[b] = st;
                }
                b.interactable = false;
                if (tip == null) return;
                if (fShowCustom != null) fShowCustom.SetValue(tip, true);
                if (fNoTipWhenOff != null) fNoTipWhenOff.SetValue(tip, false);
                tip.KeyNonInteractableTooltip = null;
                if (tip.CustomTextFromCode != why) tip.CustomTextFromCode = why;
            }
            else if (had)
            {
                greyed.Remove(b);
                b.interactable = true;
                if (tip == null) return;
                if (st.Added) { UnityEngine.Object.Destroy(tip); return; }
                if (fShowCustom != null) fShowCustom.SetValue(tip, st.ShowCustom);
                if (fNoTipWhenOff != null) fNoTipWhenOff.SetValue(tip, st.NoTipWhenOff);
                tip.KeyNonInteractableTooltip = st.KeyNonInteractable;
                tip.CustomTextFromCode = st.Text;
            }
        }

        private static Type facilityWindow, shipWindow;
        private static FieldInfo fCurrent, fRow, fShip, fFacButton, fShipButton;

        private static void LookUp()
        {
            if (facilityWindow != null) return;
            facilityWindow = AccessTools.TypeByName("Game.UI.Windows.Windows.FacilityInfoWindow");
            shipWindow = AccessTools.TypeByName("Game.UI.Windows.Windows.SpaceCraftInfoWindow");
            fCurrent = AccessTools.Field(facilityWindow, "currentFacility");
            fFacButton = AccessTools.Field(facilityWindow, "scrapButton");
            fRow = AccessTools.Field(shipWindow, "rowRocketData");
            fShipButton = AccessTools.Field(shipWindow, "scrapButton");
            fShip = AccessTools.Field(AccessTools.TypeByName("Game.UI.Windows.Elements.ObjectInfoElements.RowRocketData"), "spacecraft");
        }

        private static string FacilityWindowReason(object w)
        {
            return FacilityReason(fCurrent == null ? null : fCurrent.GetValue(w) as Facility);
        }

        private static string ShipWindowReason(object w)
        {
            object r = fRow == null ? null : fRow.GetValue(w);
            return ShipReason(r == null || fShip == null ? null : fShip.GetValue(r) as CustomUpdate.Spacecraft);
        }

        [HarmonyPatch]
        internal static class ScrapFacilityPatch
        {
            private static bool failed;

            private static IEnumerable<MethodBase> TargetMethods()
            {
                LookUp();
                yield return AccessTools.Method(facilityWindow, "Update");
                yield return AccessTools.Method(facilityWindow, "OnScrapButtonClick");
            }

            private static bool Prefix(object __instance, MethodBase __originalMethod)
            {
                if (failed) return true;
                try
                {
                    string why = FacilityWindowReason(__instance);
                    if (__originalMethod.Name == "OnScrapButtonClick") return why == null;   // in case the button is clicked anyway
                    return true;
                }
                catch (Exception e) { failed = true; Plugin.Log.LogError("Storage: scrap check failed, turned off for this session: " + e); return true; }
            }

            private static void Postfix(object __instance, MethodBase __originalMethod)
            {
                if (failed || __originalMethod.Name != "Update") return;
                try { SetButton(fFacButton == null ? null : fFacButton.GetValue(__instance) as UnityEngine.UI.Button, FacilityWindowReason(__instance)); }
                catch (Exception e) { failed = true; Plugin.Log.LogError("Storage: scrap button failed, turned off for this session: " + e); }
            }
        }

        [HarmonyPatch]
        internal static class ScrapShipPatch
        {
            private static bool failed;

            private static IEnumerable<MethodBase> TargetMethods()
            {
                LookUp();
                yield return AccessTools.Method(shipWindow, "Update");
                yield return AccessTools.Method(shipWindow, "OnScrapButtonClick");
            }

            private static bool Prefix(object __instance, MethodBase __originalMethod)
            {
                if (failed) return true;
                try
                {
                    if (__originalMethod.Name == "OnScrapButtonClick") return ShipWindowReason(__instance) == null;
                    return true;
                }
                catch (Exception e) { failed = true; Plugin.Log.LogError("Storage: scrap check failed, turned off for this session: " + e); return true; }
            }

            private static void Postfix(object __instance, MethodBase __originalMethod)
            {
                if (failed || __originalMethod.Name != "Update") return;
                try { SetButton(fShipButton == null ? null : fShipButton.GetValue(__instance) as UnityEngine.UI.Button, ShipWindowReason(__instance)); }
                catch (Exception e) { failed = true; Plugin.Log.LogError("Storage: scrap button failed, turned off for this session: " + e); }
            }
        }
    }
}