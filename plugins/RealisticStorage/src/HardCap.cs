// The hard cap: nothing stays at a location without a building or a parked ship to hold it.
//
//   Refused: a flight with a payload container (it delivers and does not stay) to a destination without room for its
//   cargo (the mission planner's Schedule button fails its cargo check and is greyed out; the reason is added to its
//   tooltip).
//   Confirmed first (a Yes/No pop-up lists the resources that will be deleted):
//   - a flight whose departing ships' holds or tanks hold part of what stays at the start (on the Schedule click);
//   - scrapping a building or a parked ship whose storage is needed (the list is added to the game's own scrap
//     confirmation or "how many" dialog).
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

        internal static void Reset()
        {
            baseline.Clear(); pending.Clear(); lastParam = null; lastReason = null;
            Cyclical.Reset(); warnedAt.Clear(); untold.Clear();
        }

        internal static void Tick(float now)
        {
            if (now < nextCheck) return;
            nextCheck = now + 1f;
            TellDeletions(now);
            if (!Storage.Active())
            {
                baseline.Clear(); pending.Clear();
                // a new game, before the limit starts: starting storage, placed early and topped up as the start stock arrives
                float since = Storage.SinceLoad();
                if (Storage.IsNewGame && since >= StartStorage.delay.Value && now >= nextEarly)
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
                    // first check after a load: for a new game or a save from before this mod, starting storage for whatever
                    // overflows (once Teddit has created the buildings), then the baseline. Any other save gets nothing.
                    if (StartStorage.Covers(Storage.SinceLoad()) == StartStorage.CoverState.Wait) continue;
                    if (StartStorage.Covers(Storage.SinceLoad()) == StartStorage.CoverState.Yes && StartStorage.Cover(d))
                    { cap = Storage.Capacity(d); e = Storage.Excess(cap, s); }
                    baseline[d] = e;
                    continue;
                }
                if (e <= b) { baseline[d] = e; pending.Remove(d); continue; }
                if (e <= b + Tol || !Storage.deleteOverflow.Value) { pending.Remove(d); continue; }
                // seen twice in a row (a second apart) before anything is deleted: a ship can drop out of the
                // location's list for a moment while it lands or changes phase
                if (pending.Add(d)) continue;
                pending.Remove(d);
                string line = Delete(d, cap, s, e - b);
                if (line != null && !RecentlyWarned(d)) untold.Add(line);
            }
        }

        // What deleting `amount` t takes from each stockpile row: from the classes nothing can hold any more (with capacity
        // `cap`; Storage.Unfit), in proportion to each resource's stock within its class. The confirmation pop-ups show this
        // list before the action; the backstop deletes it with the same rule after.
        private static List<KeyValuePair<RowResourcesData, double>> Plan(ObjectInfoData d, double[] cap, double[] s, double amount)
        {
            List<KeyValuePair<RowResourcesData, double>> cuts = new List<KeyValuePair<RowResourcesData, double>>();
            if (amount <= 0) return cuts;
            double[] take = Storage.Unfit(cap, s, amount);
            if (take[0] + take[1] + take[2] <= 0) return cuts;
            List<RowResourcesData> rows = Storage.Rows(d);
            if (rows == null) return cuts;
            for (int i = 0; i < rows.Count; i++)
            {
                RowResourcesData r = rows[i];
                int k = r == null ? -1 : Storage.ClassOf(r.ResourcesType);
                if (k < 0 || take[k] <= 0 || s[k] <= 0) continue;
                double v = r.Value;
                if (!(v > 0) || double.IsInfinity(v)) continue;
                double cut = Math.Min(v, take[k] * v / s[k]);
                if (cut > 0) cuts.Add(new KeyValuePair<RowResourcesData, double>(r, cut));
            }
            return cuts;
        }

        // "Steel 120 t, Water 30 t", largest first.
        private static string Describe(List<KeyValuePair<RowResourcesData, double>> cuts, bool display)
        {
            Dictionary<string, double> byRes = new Dictionary<string, double>();
            foreach (KeyValuePair<RowResourcesData, double> c in cuts)
            {
                ResourceDefinition rd = c.Key.ResourcesType;
                string name = rd == null ? "?" : display ? DisplayName(rd) : Name(rd.ID ?? "?");
                double t; byRes.TryGetValue(name, out t); byRes[name] = t + c.Value;
            }
            List<KeyValuePair<string, double>> list = new List<KeyValuePair<string, double>>(byRes);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            StringBuilder sb = new StringBuilder();
            foreach (KeyValuePair<string, double> kv in list)
                sb.Append((sb.Length == 0 ? "" : ", ") + kv.Key + " " + (kv.Value >= 10 ? Storage.F0(kv.Value) : Storage.F1(kv.Value)) + " t");
            return sb.ToString();
        }

        private static string DisplayName(ResourceDefinition rd)
        {
            try { string n = rd.Name; if (!string.IsNullOrEmpty(n)) return n; } catch { }
            return Name(rd.ID ?? "?");
        }

        // Removes `amount` t from the classes that overflow their buildings, in proportion to each resource's stock.
        private static string Delete(ObjectInfoData d, double[] cap, double[] s, double amount)
        {
            List<KeyValuePair<RowResourcesData, double>> cuts = Plan(d, cap, s, amount);
            double done = 0;
            foreach (KeyValuePair<RowResourcesData, double> c in cuts) { c.Key.Value = c.Key.Value - c.Value; done += c.Value; }
            if (done <= 0) return null;
            string line = Storage.Where(d) + ": " + Storage.F1(done) + " t (" + Describe(cuts, false) + ")";
            Plugin.Log.LogInfo("Storage: deleted at " + line + ", left without storage.");
            Game.Info.ObjectInfo oi = d.ObjectInfo;
            return (oi == null ? "?" : oi.TrueObjectName) + ": " + Describe(cuts, true);
        }

        // The warning for an action that takes capacity `cap` -> `cap1` (and stock `s` -> `s1`) at d: what will be
        // deleted, or null if everything still fits.
        private static string LossWarning(ObjectInfoData d, double[] cap, double[] s, double[] cap1, double[] s1, string when)
        {
            double e0 = Storage.Excess(cap, s), e1 = Storage.Excess(cap1, s1);
            if (e1 <= e0 + Tol) return null;
            string head = "Storage at " + Storage.Where(d) + ": " + when + ", nothing else there can hold " + Storage.F0(e1 - e0) + " t.";
            if (!Storage.deleteOverflow.Value)
                return head + " It stays, but nothing more can be added there until it is used.";
            string list = Describe(Plan(d, cap1, s1, e1 - e0), true);
            return head + " These resources will be deleted: " + (list.Length > 0 ? list : Storage.F0(e1 - e0) + " t") + ".";
        }

        private static string Orange(string text) { return "<color=#FF9060>" + text + "</color>"; }

        // A Yes/No confirmation, with the same settings as the game's own scrap dialog.
        private static void Confirm(string text, Action onYes)
        {
            Game.UI.UIManager ui = SerializedMonoBehaviourSingleton<Game.UI.UIManager>.Instance;
            if (ui == null) { onYes(); return; }
            ui.ShowPopUP(text, onYes, () => { }, true, true, true, false, true, "", null, false, "", "BTN.YESText", "BTN.NOText", "BTN.YESText");
        }

        internal static List<ObjectInfoData> PlayerDatas()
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

        private static double[] CargoByClass(PMMissionParameter p, out double total)
        {
            double[] cargo = new double[Storage.NClass];
            total = 0;
            CargoAll ca = p.CargoAll;
            if (ca != null && ca.listCargo != null)
                foreach (Cargo g in ca.listCargo)
                {
                    if (g == null || g.crew) continue;
                    int k = Storage.ClassOf(g.resourceType);
                    double m = g.cargoMass;
                    if (k >= 0 && m > 0) { cargo[k] += m; total += m; }
                }
            return cargo;
        }

        private static List<ISpacecraftInfo> Ships(PMMissionParameter p)
        {
            List<ISpacecraftInfo> ships = new List<ISpacecraftInfo>();
            if (p.SCList != null) ships.AddRange(p.SCList);
            if (ships.Count == 0 && p.SC != null) ships.Add(p.SC);
            return ships;
        }

        private static List<CustomUpdate.ILaunchVehicleInfo> Rockets(PMMissionParameter p)
        {
            List<CustomUpdate.ILaunchVehicleInfo> l = new List<CustomUpdate.ILaunchVehicleInfo>();
            if (p.LVList != null) foreach (CustomUpdate.ILaunchVehicleInfo x in p.LVList) if (x != null && !l.Contains(x)) l.Add(x);
            if (l.Count == 0 && p.LV != null) l.Add(p.LV);
            return l;
        }

        private static bool PlayerFlight(PMMissionParameter p)
        {
            if (p == null || !Storage.Active()) return false;
            Game.Company c = p.FlyCompany;
            return c != null && c.IsPlayer;
        }

        // Start of a flight: the departing ships' holds and tanks go; the cargo, the ship's propellant and, for a launch
        // from the ground, the rocket's propellant leave the stock (all taken when the flight is scheduled). False when no
        // departing ship holds anything there. cap/s0: now; cap1/s1: after scheduling.
        private static bool Departure(PMMissionParameter p, out ObjectInfoData start, out double[] cap, out double[] s0,
            out double[] cap1, out double[] s1)
        {
            start = null; cap = s0 = cap1 = s1 = null;
            if (!PlayerFlight(p)) return false;
            Game.Company c = p.FlyCompany;
            start = p.StartData;
            if (!Storage.Applies(start) || start.ListSpaceCrafts == null) return false;
            double[] gone = new double[Storage.Len];   // the departing ships' storage per class
            foreach (ISpacecraftInfo sc in Ships(p))
            {
                CustomUpdate.Spacecraft s = sc as CustomUpdate.Spacecraft;
                if (s != null && start.ListSpaceCrafts.Contains(s) && Storage.Parked(s)) Storage.AddShip(gone, s, c);
            }
            // the rockets of a launch from here take their tanks along (their propellant leaves the stock too, below)
            List<CustomUpdate.LaunchVehicle> here = Storage.Rockets(start);
            if (here != null)
                foreach (CustomUpdate.ILaunchVehicleInfo li in Rockets(p))
                {
                    CustomUpdate.LaunchVehicle lv = li as CustomUpdate.LaunchVehicle;
                    if (lv != null && here.Contains(lv)) Storage.AddRocket(gone, lv, c);
                }
            double all = 0;
            foreach (double g in gone) all += g;
            if (all <= 0) return false;
            double cargoTotal;
            double[] cargo = CargoByClass(p, out cargoTotal);
            cap = Storage.Capacity(start); s0 = Storage.Stock(start);
            cap1 = (double[])cap.Clone();
            for (int k = 0; k < Storage.Len; k++) cap1[k] = Math.Max(0, cap1[k] - gone[k]);
            s1 = (double[])s0.Clone();
            for (int k = 0; k < Storage.NClass; k++) s1[k] = Math.Max(0, s1[k] - cargo[k]);
            int fk = Storage.ClassOf(p.FuelNeedToStart);
            if (fk >= 0) s1[fk] = Math.Max(0, s1[fk] - Math.Max(0, p.FuelValueToRemove));
            // the rocket's propellant comes from the launch site: the start itself when the ship leaves from the ground
            Game.Info.ObjectInfo at = start.ObjectInfo;
            if (p.LV != null && at != null && at.objectTypes != Data.EObjectTypes.Orbit)
            {
                int lk = Storage.ClassOf(p.FuelNeedToStartLV);
                if (lk >= 0) s1[lk] = Math.Max(0, s1[lk] - Math.Max(0, p.FuelValueToRemoveLV));
            }
            return true;
        }

        // The warning for the confirmation pop-up, or null when what stays still fits.
        internal static string DepartureWarning(PMMissionParameter p)
        {
            ObjectInfoData start;
            double[] cap, s0, cap1, s1;
            if (!Departure(p, out start, out cap, out s0, out cap1, out s1)) return null;
            return LossWarning(start, cap, s0, cap1, s1, "when the ship leaves (its hold or tanks hold part of the stock)");
        }

        // Null when the flight is fine; the reason the Schedule button is greyed out otherwise.
        internal static string CheckFlight(PMMissionParameter p)
        {
            if (!PlayerFlight(p)) return null;
            bool container = false;
            foreach (ISpacecraftInfo sc in Ships(p))
                if (sc != null && Storage.IsContainer(sc.GetTypeSpaceCraft())) container = true;
            double cargoTotal;
            double[] cargo = CargoByClass(p, out cargoTotal);

            // Destination of a payload container: the cargo must fit.
            if (container && cargoTotal > Tol)
            {
                ObjectInfoData t = p.TargetData;
                double[] cap = t == null ? new double[Storage.Len] : Storage.Capacity(t);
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

        // The Schedule click: when the departing ships hold part of the stock and nothing else there can hold it, a
        // confirmation pop-up lists what will be deleted. Yes schedules the flight; the backstop then deletes it.
        [HarmonyPatch(typeof(PMTabSchedule), "OnClickScheduleButton", new Type[0])]
        internal static class SchedulePatch
        {
            private static bool failed, confirmed;
            private static FieldInfo fWindow;
            private static MethodInfo click;

            private static bool Prefix(PMTabSchedule __instance)
            {
                if (failed) return true;
                if (confirmed) return true;
                try
                {
                    if (fWindow == null) fWindow = AccessTools.Field(typeof(PMTab), "planMissionWindow");
                    Game.UI.Windows.Windows.PlanMissionWindow w = fWindow == null ? null : fWindow.GetValue(__instance) as Game.UI.Windows.Windows.PlanMissionWindow;
                    if (w == null) return true;
                    if (w.ForCode) return Cyclical.Allow(w.PMMissionParameter);   // flights made by code: cyclical routes
                    PMMissionParameter p = w.PMMissionParameter;
                    if (p == null || p.Hypothetical) return true;
                    string why = DepartureWarning(p);
                    if (why == null) return true;
                    PMTabSchedule tab = __instance;
                    ObjectInfoData start = p.StartData;
                    Confirm(Orange(why) + "\n\nSchedule the flight anyway?", () =>
                    {
                        if (click == null) click = AccessTools.Method(typeof(PMTabSchedule), "OnClickScheduleButton", new Type[0]);
                        Warned(start);
                        confirmed = true;
                        try { click.Invoke(tab, null); }
                        catch (Exception e) { Plugin.Log.LogError("Storage: scheduling after the confirmation failed: " + e); }
                        finally { confirmed = false; }
                    });
                    return false;
                }
                catch (Exception e)
                {
                    failed = true;
                    Plugin.Log.LogError("Storage: departure check failed, turned off for this session: " + e);
                    return true;
                }
            }
        }

        // ---------------------------------------------------------------- cyclical routes

        // A cyclical route plans each leg by code, with no one to confirm. When the ship's departure would leave stock
        // without storage where it is (it holds part of it, typically a delivery it has just unloaded at a base without
        // storage), the leg is not scheduled: the route is paused (the game's own Pause of the route, the play/pause button
        // in the missions window) and a notification says why. Resuming the route is the player's choice to fly anyway:
        // the next departure from that place goes, and what nothing holds is deleted. Building storage there, or parking
        // another ship, lets the route resume with nothing lost.
        internal static class Cyclical
        {
            // routes this plugin paused -> where the ship was held
            private static readonly Dictionary<CycleMissionsData, ObjectInfoData> held = new Dictionary<CycleMissionsData, ObjectInfoData>();

            internal static void Reset() { held.Clear(); }

            // True: schedule the leg. False: the route is paused and the leg is not scheduled.
            internal static bool Allow(PMMissionParameter p)
            {
                if (p == null || !p.ForCyclicalMission || p.LoadingFromSave || !Storage.deleteOverflow.Value) return true;
                ObjectInfoData start;
                double[] cap, s0, cap1, s1;
                if (!Departure(p, out start, out cap, out s0, out cap1, out s1)) return true;
                double e0 = Storage.Excess(cap, s0), e1 = Storage.Excess(cap1, s1);
                CustomUpdate.Spacecraft ship = p.SC as CustomUpdate.Spacecraft;
                CycleMissionsData route = ship == null ? null : ship.CycleMissionsData;
                if (route == null) return true;
                ObjectInfoData was;
                bool resumed = held.TryGetValue(route, out was) && ReferenceEquals(was, start) && !route.Pause;
                if (e1 <= e0 + Tol) { held.Remove(route); return true; }
                string list = Describe(Plan(start, cap1, s1, e1 - e0), true);
                if (list.Length == 0) list = Storage.F0(e1 - e0) + " t";
                if (resumed)
                {
                    // paused by us, resumed by the player: this departure goes, and the backstop deletes what nothing holds
                    held.Remove(route);
                    Warned(start);
                    Plugin.Log.LogInfo("Storage: cyclical route resumed by the player; " + Storage.Where(start) + " loses " + list + ".");
                    return true;
                }
                route.Pause = true;
                held[route] = start;
                string place = Place(start);
                string shipName = ship.spacecraftType != null ? ship.spacecraftType.Name : "ship";
                string text = "Route " + Name(route.A) + " - " + Name(route.B) + " paused at " + place + ": when the " + shipName +
                    " leaves, nothing there can hold " + Storage.F0(e1 - e0) + " t (" + list + "), and it would be deleted. " +
                    "Build storage at " + place + " or park another ship there, then resume the route. Resuming without storage " +
                    "flies anyway and deletes it.";
                Plugin.Log.LogInfo("Storage: " + text);
                Notify(route, start.ObjectInfo, text);
                return false;
            }

            private static string Name(Game.Info.ObjectInfo o) { return o == null ? "?" : o.TrueObjectName; }

            private static string Place(ObjectInfoData d) { return Name(d == null ? null : d.ObjectInfo); }

            // The game's cyclical-route notification ("Cyclical Mission cannot be created") with our text; a click opens
            // the route in the missions window, as the game's does.
            private static void Notify(CycleMissionsData route, Game.Info.ObjectInfo where, string text)
            {
                try
                {
                    Manager.NotificationManager nm = MonoBehaviourSingleton<Manager.NotificationManager>.Instance;
                    Manager.GameManager gm = MonoBehaviourSingleton<Manager.GameManager>.Instance;
                    if (nm == null || gm == null) return;
                    NotificationData nd = nm.GetNotification(ENotificationActionAfterClick.CycleMissionCanNotCreatedFly);
                    if (nd == null) return;
                    nm.ShowNotification2(Orange(text), nd, gm.Player, where, () =>
                    {
                        try
                        {
                            Game.UI.UIManager ui = SerializedMonoBehaviourSingleton<Game.UI.UIManager>.Instance;
                            Game.UI.Windows.Windows.MissionsWindow mw = ui == null ? null : ui.GetWindow<Game.UI.Windows.Windows.MissionsWindow>();
                            if (mw == null) return;
                            if (!mw.Open) ui.Open((Game.UI.EWindowType)3, null);
                            mw.ShowCyclicalMission(route);
                        }
                        catch (Exception e) { Plugin.Log.LogWarning("Storage: could not open the route: " + e.Message); }
                    }, new object[0]);
                }
                catch (Exception e) { Plugin.Log.LogWarning("Storage: route notification failed: " + e.Message); }
            }
        }

        // ---------------------------------------------------------------- deletions the player was not warned about

        // Locations where the player was just warned (a confirmation, a scrap dialog, a resumed route): a deletion there
        // within WarnedSeconds is the one they accepted. Any other deletion is told in a pop-up (one at a time, merged).
        private const float WarnedSeconds = 20f;
        private static readonly Dictionary<ObjectInfoData, float> warnedAt = new Dictionary<ObjectInfoData, float>();
        private static readonly List<string> untold = new List<string>();
        private static float nextPopUp;

        internal static void Warned(ObjectInfoData d) { if (d != null) warnedAt[d] = UnityEngine.Time.unscaledTime; }

        private static bool RecentlyWarned(ObjectInfoData d)
        {
            float t;
            return d != null && warnedAt.TryGetValue(d, out t) && UnityEngine.Time.unscaledTime - t < WarnedSeconds;
        }

        private static void TellDeletions(float now)
        {
            if (untold.Count == 0 || now < nextPopUp) return;
            nextPopUp = now + 10f;
            Game.UI.UIManager ui = SerializedMonoBehaviourSingleton<Game.UI.UIManager>.Instance;
            string text = "Stock was left without storage and has been deleted:\n\n" + string.Join("\n", untold.ToArray()) +
                "\n\nStorage is what buildings and parked ships hold at a place; a ship that leaves takes its hold and tanks with it.";
            untold.Clear();
            if (ui == null) return;
            try { ui.ShowPopUP(Orange(text), () => { }, true, "Storage", true, false); }
            catch (Exception e) { Plugin.Log.LogWarning("Storage: deletion pop-up failed: " + e.Message); }
        }

        // ---------------------------------------------------------------- scrapping

        // Scrapping a building or a parked ship whose storage is needed: the game's own confirmation (one unit) or
        // "how many" dialog (a stack) also lists what will be deleted. The backstop deletes it after the scrap.
        private sealed class ScrapCtx { public ObjectInfoData Data; public double[] PerUnit; public string What; }
        private static ScrapCtx scrap;
        private static int scrapFrame = -1;

        private static string ScrapWarning(long n)
        {
            ScrapCtx c = scrap;
            if (c == null || n <= 0 || !Storage.Applies(c.Data)) return null;
            double[] cap = Storage.Capacity(c.Data), s = Storage.Stock(c.Data);
            double[] cap1 = (double[])cap.Clone();
            for (int k = 0; k < Storage.Len; k++) cap1[k] = Math.Max(0, cap1[k] - n * c.PerUnit[k]);
            string when = n == 1 ? "when this " + c.What + " is scrapped" : "when " + n + " of these " + c.What + "s are scrapped";
            string w = LossWarning(c.Data, cap, s, cap1, s, when);
            if (w != null) Warned(c.Data);   // the player saw the list: no second pop-up when it is deleted
            return w;
        }

        private static string Append(string text, string warning)
        {
            return warning == null ? text : (text ?? "") + "\n\n" + Orange(warning);
        }

        private static ScrapCtx FacilityCtx(Facility f)
        {
            // a module that does not work where it is (ValidCanAddFacility false) stores nothing there
            if (f == null || f.facilityDescriptor == null || f.Quantity <= 0 || !f.ValidCanAddFacility) return null;
            ObjectInfoData d = f.ObjectInfoData;
            if (d == null || !Storage.Applies(d)) return null;
            double[] one = new double[Storage.Len];
            Storage.AddBuilding(one, f.facilityDescriptor, d.company, 1);
            return new ScrapCtx { Data = d, PerUnit = one, What = "building" };
        }

        private static ScrapCtx ShipCtx(CustomUpdate.Spacecraft s)
        {
            if (s == null || !Storage.Parked(s)) return null;
            Game.Company c = s.GetCompany();
            ObjectInfo at = s.GetActualPosition();
            ObjectInfoData d = at == null || c == null ? null : at.GetObjectInfoData(c);
            if (d == null || !Storage.Applies(d) || d.ListSpaceCrafts == null || !d.ListSpaceCrafts.Contains(s)) return null;
            double[] lost = new double[Storage.Len];
            Storage.AddShip(lost, s, c);
            return new ScrapCtx { Data = d, PerUnit = lost, What = "ship" };
        }

        private static Type facilityWindow, shipWindow;
        private static FieldInfo fCurrent, fRow, fShip;

        private static void LookUp()
        {
            if (facilityWindow != null) return;
            facilityWindow = AccessTools.TypeByName("Game.UI.Windows.Windows.FacilityInfoWindow");
            shipWindow = AccessTools.TypeByName("Game.UI.Windows.Windows.SpaceCraftInfoWindow");
            fCurrent = AccessTools.Field(facilityWindow, "currentFacility");
            fRow = AccessTools.Field(shipWindow, "rowRocketData");
            fShip = AccessTools.Field(AccessTools.TypeByName("Game.UI.Windows.Elements.ObjectInfoElements.RowRocketData"), "spacecraft");
        }

        // The Scrap buttons: note what is being scrapped, for the dialog the game opens in the same frame.
        [HarmonyPatch]
        internal static class ScrapClickPatch
        {
            private static bool failed;

            private static IEnumerable<MethodBase> TargetMethods()
            {
                LookUp();
                yield return AccessTools.Method(facilityWindow, "OnScrapButtonClick");
                yield return AccessTools.Method(shipWindow, "OnScrapButtonClick");
            }

            private static void Prefix(object __instance)
            {
                if (failed) return;
                try
                {
                    scrap = null;
                    if (__instance.GetType() == facilityWindow || facilityWindow.IsInstanceOfType(__instance))
                        scrap = FacilityCtx(fCurrent == null ? null : fCurrent.GetValue(__instance) as Facility);
                    else
                    {
                        object r = fRow == null ? null : fRow.GetValue(__instance);
                        scrap = ShipCtx(r == null || fShip == null ? null : fShip.GetValue(r) as CustomUpdate.Spacecraft);
                    }
                    scrapFrame = UnityEngine.Time.frameCount;
                }
                catch (Exception e) { failed = true; scrap = null; Plugin.Log.LogError("Storage: scrap check failed, turned off for this session: " + e); }
            }
        }

        // One unit: the game's Yes/No scrap confirmation.
        [HarmonyPatch(typeof(Game.UI.UIManager), "ShowPopUP", new[] { typeof(string), typeof(Action), typeof(Action), typeof(bool), typeof(bool),
            typeof(bool), typeof(bool), typeof(bool), typeof(string), typeof(Action), typeof(bool), typeof(string), typeof(string), typeof(string), typeof(string) })]
        internal static class ScrapPopUpPatch
        {
            private static bool failed;

            private static void Prefix(ref string __0)
            {
                if (failed || scrap == null || scrapFrame != UnityEngine.Time.frameCount) return;
                try { __0 = Append(__0, ScrapWarning(1)); }
                catch (Exception e) { failed = true; Plugin.Log.LogError("Storage: scrap warning failed, turned off for this session: " + e); }
            }
        }

        // A stack: the game's "how many" dialog, first with its default amount (all of them)...
        [HarmonyPatch(typeof(Game.UI.UIManager), "ShowInput")]
        internal static class ScrapInputPatch
        {
            private static bool failed;

            private static void Prefix(ref string __0, string __3)
            {
                if (failed || scrap == null || scrapFrame != UnityEngine.Time.frameCount) return;
                try { long n; if (long.TryParse(__3, out n)) __0 = Append(__0, ScrapWarning(n)); }
                catch (Exception e) { failed = true; Plugin.Log.LogError("Storage: scrap warning failed, turned off for this session: " + e); }
            }
        }

        // ... then with each amount typed (the dialog's validator returns the amount and the new text).
        [HarmonyPatch]
        internal static class ScrapAmountPatch
        {
            private static bool failed;

            private static IEnumerable<MethodBase> TargetMethods()
            {
                LookUp();
                foreach (Type w in new[] { facilityWindow, shipWindow })
                    foreach (Type n in w.GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public))
                        foreach (MethodInfo m in n.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                            if (m.Name.Contains("<OnScrapButtonClick>") && m.ReturnType == typeof(ValueTuple<string, string>))
                                yield return m;
            }

            private static void Postfix(ref ValueTuple<string, string> __result)
            {
                if (failed || scrap == null) return;
                try
                {
                    long n;
                    if (long.TryParse(__result.Item1, out n))
                        __result = new ValueTuple<string, string>(__result.Item1, Append(__result.Item2, ScrapWarning(n)));
                }
                catch (Exception e) { failed = true; Plugin.Log.LogError("Storage: scrap warning failed, turned off for this session: " + e); }
            }
        }
    }
}
