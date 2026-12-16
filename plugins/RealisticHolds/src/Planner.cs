// The mission planner and cyclical trips: each class only in its own hold, one cabin per ship.
//
// The planner keeps its own total limit (the ship's cargo capacity, shown as "Total payload", which caps the crew and
// every hold together; the rocket's payload). On top of it, for a ship
// type listed in [Ships] Holds, the player's flight is refused (greyed-out Schedule button; the reason in its
// tooltip, as Realistic Storage does) when:
//   - a class holds more than its hold x the number of ships: liquids, bulk, cargo (goods, supplies loaded as cargo,
//     and every module but the cabins);
//   - there are more cabins than ships, or a cabin of another ship type;
//   - liquids + bulk + cargo exceed what the crew leave of the total payload x ships: each crew member reserves
//     [Crew] PayloadPerSeat (1 t) of it that cargo cannot use (seat, room, life support). The crew's mass is only their
//     own (0.1 t a person with Realistic Spacecraft), in the game's mass checks; a full cabin always flies, even when its
//     reserved space is more than the total payload (it then leaves no room for cargo).
// Crew are limited by each cabin's slider (its seats). A cyclical trip is cut to the holds and then to the total
// payload, last row first; the crew keep their seats.
// Ship tooltips list the seats and the holds, and call the cargo capacity "Total payload". C# 5 (see build.ps1).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using CustomUpdate;
using Data.ScriptableObject;
using Game.Info;
using Game.ObjectInfoDataScripts;
using Game.UI.Windows.Elements.PlanMissionElements;
using HarmonyLib;

namespace RealisticHolds
{
    internal static class Planner
    {
        private const double Tol = 0.01;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        internal static PMMissionParameter lastParam;
        internal static string lastReason;

        internal static List<Type> PatchTypes()
        {
            return new List<Type> { typeof(CheckPatch), typeof(TooltipPatch), typeof(CyclicalCutPatch), typeof(ShipTooltipPatch) };
        }

        internal static string T(double t) { return t >= 100 ? t.ToString("#,0", Inv) : t.ToString("0.#", Inv); }

        // Mass per class of a cargo list: [liquid, bulk, cargo]; cabins counted apart.
        internal static double[] ByClass(CargoAll ca, out int cabins, out List<string> wrongCabins, string shipId)
        {
            int crew;
            return ByClass(ca, out cabins, out wrongCabins, shipId, out crew);
        }

        internal static double[] ByClass(CargoAll ca, out int cabins, out List<string> wrongCabins, string shipId, out int crew)
        {
            double[] used = new double[Holds.NClass];
            cabins = 0; crew = 0;
            wrongCabins = new List<string>();
            if (ca == null) return used;
            foreach (List<Cargo> list in new[] { ca.listCargo, ca.listCargoToOrbit })
            {
                if (list == null) continue;
                foreach (Cargo c in list)
                {
                    if (c == null) continue;
                    if (c.resourceTypeType == EResourceTypeType.modules)
                    {
                        SpaceModuleDescriptor d = Cabins.DescriptorOf(c);
                        if (Cabins.IsCabin(d))
                        {
                            cabins++;
                            if (c.crew && c.crewValue > 0) crew += c.crewValue;
                            if (shipId != null && Cabins.ShipOf(d) != shipId) wrongCabins.Add(d.ID);
                            continue;
                        }
                        used[Holds.Cargo] += c.cargoMass;
                    }
                    else if (c.resourceTypeType == EResourceTypeType.resorces)
                        used[Holds.ClassOf(c.resourceType)] += c.cargoMass;
                }
            }
            return used;
        }

        // Null when the cargo fits the holds; the reason otherwise.
        internal static string Check(PMMissionParameter p)
        {
            if (p == null || p.FlyCompany == null || !p.FlyCompany.IsPlayer || p.SC == null) return null;
            SpacecraftType type = p.SC.GetTypeSpaceCraft();
            Hold h = Holds.Of(type);
            if (h == null) return null;
            int n = Math.Max(1, p.SCCount);
            int cabins, crew;
            List<string> wrong;
            double[] used = ByClass(p.CargoAll, out cabins, out wrong, type.ID, out crew);
            StringBuilder b = new StringBuilder();
            for (int k = 0; k < Holds.NClass; k++)
            {
                double cap = h.Of(k) * n;
                if (used[k] > cap + Tol)
                    b.Append((b.Length == 0 ? "" : "; ") + Holds.ClassNames[k] + " " + T(used[k]) + " t, hold " + T(cap) + " t");
            }
            double total = Total(type, p.FlyCompany) * n;
            double load = used[0] + used[1] + used[2], room = CargoRoom(total, crew);
            if (crew > 0 && load > room + Tol)
                b.Append((b.Length == 0 ? "" : "; ") + "cargo " + T(load) + " t, room beside " + crew + " crew " + T(room) + " t (total payload " +
                    T(total) + " t, " + T(Holds.PayloadPerSeat) + " t reserved per crew member)");
            if (cabins > n) b.Append((b.Length == 0 ? "" : "; ") + cabins + " sets of seats for " + n + " ship" + (n > 1 ? "s" : ""));
            if (wrong.Count > 0) b.Append((b.Length == 0 ? "" : "; ") + "seats of another ship type");
            if (b.Length == 0) return null;
            string name = type.ID;
            try { string nm = type.Name; if (!string.IsNullOrEmpty(nm)) name = nm; } catch { }
            return "Holds of the " + name + ": " + b + ". Liquids, bulk and cargo (goods and modules) each go in their own hold; each crew member reserves " +
                T(Holds.PayloadPerSeat) + " t of the total payload that cargo cannot use.";
        }

        // What the crew leave of the total payload for liquids, bulk and cargo: each reserves PayloadPerSeat that cargo cannot
        // use. Never below 0: a full cabin flies, with no room for cargo.
        internal static double CargoRoom(double total, int crew)
        {
            return Math.Max(0, total - crew * Holds.PayloadPerSeat);
        }

        // The ship type's total payload (cargo capacity) for the company.
        internal static double Total(SpacecraftType t, Game.Company c)
        {
            double cap = t.GetCargoCapacity(c);
            return cap > 0 && !double.IsInfinity(cap) ? cap : double.MaxValue / 4;
        }

        // Cuts a cyclical trip's resources to the holds, then to the total payload with the crew's share (cargo first,
        // then bulk, then liquids), last row first. The crew keep their seats.
        internal static void Cut(CargoAll ca, Hold h, int n, double total)
        {
            int cabins, crew;
            List<string> wrong;
            double[] used = ByClass(ca, out cabins, out wrong, null, out crew);
            double[] over = new double[Holds.NClass];
            bool any = false;
            for (int k = 0; k < Holds.NClass; k++) { over[k] = used[k] - h.Of(k) * n; if (over[k] > Tol) any = true; }
            if (any) CutClasses(ca, over);
            if (crew <= 0) return;
            used = ByClass(ca, out cabins, out wrong, null, out crew);
            double excess = used[0] + used[1] + used[2] - CargoRoom(total, crew);
            if (excess <= Tol) return;
            double[] cut = new double[Holds.NClass];
            foreach (int k in new[] { Holds.Cargo, Holds.Bulk, Holds.Liquid })
            {
                cut[k] = Math.Min(used[k], Math.Ceiling(excess - 1e-6));
                excess -= cut[k];
                if (excess <= Tol) break;
            }
            CutClasses(ca, cut);
        }

        // Removes over[k] tonnes of each class's resources, last row first, in whole tonnes.
        private static void CutClasses(CargoAll ca, double[] over)
        {
            foreach (List<Cargo> list in new[] { ca.listCargoToOrbit, ca.listCargo })
            {
                if (list == null) continue;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    Cargo c = list[i];
                    if (c == null || c.resourceTypeType != EResourceTypeType.resorces || c.moduleData != null) continue;
                    int k = Holds.ClassOf(c.resourceType);
                    if (over[k] <= Tol) continue;
                    double m = c.cargoMass, cut = Math.Min(m, over[k]);
                    c.cargoMass = Math.Floor(m - cut);   // the planner works in whole tonnes
                    over[k] -= m - c.cargoMass;
                }
            }
        }
    }

    // The planner's cargo check (its result feeds the Schedule button), as Realistic Storage does.
    [HarmonyPatch(typeof(PMMissionParameter), "CheckCanRemoveResourcesCargoLoadLimit")]
    internal static class CheckPatch
    {
        private static bool failed;

        private static void Postfix(PMMissionParameter __instance, ref bool __result)
        {
            if (failed) return;
            try
            {
                string why = Planner.Check(__instance);
                Planner.lastParam = __instance;
                Planner.lastReason = why;
                if (why != null) __result = false;
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Holds: planner check failed, turned off for this session: " + e);
            }
        }
    }

    [HarmonyPatch(typeof(PMTabSchedule), "GetTextToltip")]
    internal static class TooltipPatch
    {
        private static void Postfix(PMMissionParameter PMMissionParameter, ref string __result)
        {
            if (Planner.lastReason == null || PMMissionParameter == null || !ReferenceEquals(PMMissionParameter, Planner.lastParam)) return;
            __result = (__result ?? "") + "\n<color=#FF9060>" + Planner.lastReason + "</color>";
        }
    }

    // A cyclical trip's cargo, cut to the holds.
    [HarmonyPatch(typeof(ObjectInfoData), "CreatedCargoToTakeNormal")]
    internal static class CyclicalCutPatch
    {
        private static void Postfix(CargoAll __result, Spacecraft sc, int countSC)
        {
            try
            {
                if (__result == null || sc == null) return;
                Game.Company c = sc.GetCompany();
                Hold h = Holds.Of(sc.spacecraftType);
                if (c == null || !c.IsPlayer || h == null) return;
                int n = Math.Max(1, countSC);
                Planner.Cut(__result, h, n, Planner.Total(sc.spacecraftType, c) * n);
            }
            catch (Exception e) { Plugin.Log.LogError("Holds: cyclical trip not cut to the holds: " + e); }
        }
    }

    // Ship tooltips: seats (after the research bonus) and holds.
    [HarmonyPatch(typeof(SpacecraftType), "GetTooltipStats")]
    internal static class ShipTooltipPatch
    {
        private static bool failed;

        private static void Postfix(SpacecraftType __instance, Game.Company company, List<ValueTuple<string, string>> __result)
        {
            if (__result == null || failed) return;
            try
            {
                Hold h = Holds.Of(__instance);
                if (h == null) return;
                Game.Company c = company ?? (Manager.GameManager.Instance != null ? Manager.GameManager.Instance.Player : null);
                for (int i = 0; i < __result.Count; i++) if (__result[i].Item1 == "Crew seats:") return;
                // The game's cargo capacity is now the limit on everything aboard together.
                for (int i = 0; i < __result.Count; i++)
                    if (__result[i].Item1 == "UI.WindowSpacecraftInfo.CargoCapacity")
                        __result[i] = new ValueTuple<string, string>("Total payload:", __result[i].Item2);
                int at = Math.Min(1, __result.Count);
                List<ValueTuple<string, string>> rows = new List<ValueTuple<string, string>>();
                // As the game's own rows: a label ending in ':' and masses in its short format ("20KT", unit in grey).
                rows.Add(new ValueTuple<string, string>("Crew seats:", "<color=white>" + Holds.Seats(h, c) + "</color>"));
                string massFormat = Language.LEManager.Get("UI.MassFormat", null);
                if (h.Seats > 0 && Holds.PayloadPerSeat > 0)
                    rows.Add(new ValueTuple<string, string>("Space reserved per crew member:", Mass(Holds.PayloadPerSeat, massFormat)));
                for (int k = 0; k < Holds.NClass; k++)
                    if (h.Of(k) > 0) rows.Add(new ValueTuple<string, string>(Holds.ClassNames[k] + " hold:", Mass(h.Of(k), massFormat)));
                __result.InsertRange(at, rows);
            }
            catch (Exception e) { failed = true; Plugin.Log.LogError("Holds: ship tooltip rows failed: " + e); }
        }

        private static string Mass(double t, string format)
        {
            return Extensions.MyExtensions.ToPostfixString(t, format, false, false, 0, "<color=white>{0}</color>");
        }
    }
}
