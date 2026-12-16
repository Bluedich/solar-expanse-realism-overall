// Cyclical missions deliver modules.
//
// Vanilla lets a cyclical mission carry one kind of module only, the crew compartment, and treats it as part
// of the route, not as freight:
//   - the cargo dropdown is built with onlyCrewCompartment = true (DropDownEnum.SetOptions);
//   - when the route is scheduled, InfoCargoCyclicalMission's constructor takes the picked module out of the
//     base (Scrap) and remembers only its type (listSM); ReleaseSpaceModule gives it back when the route ends;
//   - every trip, ObjectInfoData.CreatedCargoToTakeNormal makes a module cargo for each remembered type with
//     no stock behind it, and fills it with crew up to the module's specialAbilityParameter;
//   - on arrival, ObjectInfoData.AddResourcesAndModules skips modules of a cyclical mission
//     ("not add module cyclical mission 2590"), except those that install themselves (InstallationModule);
//   - PMMissionParameter.CheckCargoA refuses any module on a ship without life support.
//
// Here every module that can be cargo can be put on a cyclical route. A crew compartment keeps the vanilla
// behaviour. Any other module is freight on the outbound leg (A to B):
//   - a planner row picks a module type, each type once; the route remembers the types and leaves the units in
//     the base;
//   - each trip loads as many units of the listed types as fit, one of each in turn, from A's stock, binding
//     each cargo to a real unit (Cargo.SourceModule): the normal launch code (ObjectInfoData.RemoveResource)
//     then removes it, and a cancelled flight gives it back, exactly as for a hand-planned mission. Modules
//     come first: resources are cut back to what still fits (vanilla sizes them against the whole capacity).
//     The hold is full when no listed type fits in the room left. Until then a "wait for cargo" route waits
//     for stock; a "fly with what is available" route leaves with what there is;
//   - on arrival it is unloaded like any delivered module.
// Nothing new is saved: the route already stores its module types, and "crew compartment or not" tells the
// two kinds apart. Only the player makes cyclical missions (the AI has no code for them).
//
// Works on the game alone. C# 5 (see build.ps1).

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Configuration;
using CustomUpdate;
using Data.ScriptableObject;
using Game.Info;
using Game.ObjectInfoDataScripts;
using Game.UI.Windows.Elements.PlanMissionElements;
using HarmonyLib;

namespace CyclicalModuleDelivery
{
    internal static class CyclicalCargo
    {
        internal static ConfigEntry<bool> Enabled;
        private static string lastLog;

        internal static void Bind(ConfigFile cfg)
        {
            Enabled = cfg.Bind("General", "Enabled", true,
                "Cyclical missions can carry any module that can be cargo, not only crew compartments. Each trip from the " +
                "route's first body fills the hold with as many units of the listed module types as fit, from that body's " +
                "stock, and delivers them; resources fill the space that is left. false = vanilla (crew compartments only); restart the game after changing it.");
        }

        internal static List<Type> PatchTypes()
        {
            return new List<Type>
            {
                typeof(CyclicalDropDownPatch), typeof(CyclicalModuleListPatch), typeof(CyclicalModuleCountPatch),
                typeof(CyclicalButtonLabelPatch), typeof(CyclicalCargoCheckPatch), typeof(CyclicalRouteCreatePatch),
                typeof(CyclicalRouteReleasePatch), typeof(CyclicalDeparturePatch), typeof(CyclicalArrivalPatch),
            };
        }

        internal static void LogApplied()
        {
            Plugin.Log.LogInfo("Cyclical cargo: module delivery on cyclical missions is " + (Enabled.Value ? "on." : "off (vanilla)."));
        }

        internal static bool IsCrewCompartment(SpaceModuleDescriptor d)
        {
            return d != null && (d.specialAbilityFacilityNew & ESpecialAbilityFacilityNew.CrewTransport) != 0;
        }

        // A module the route carries as freight (anything but a crew compartment).
        internal static bool IsFreight(SpaceModuleDescriptor d) { return d != null && !IsCrewCompartment(d); }

        internal static SpaceModuleDescriptor DescriptorOf(Cargo c)
        {
            if (c == null) return null;
            SpaceModuleDescriptor d = c.moduleData;
            if (d != null) return d;
            SpaceModule src = c.SourceModule;
            return src != null ? src.facilityDescriptor as SpaceModuleDescriptor : null;
        }

        internal static void LogOnce(string msg)
        {
            if (msg == lastLog) return;
            lastLog = msg;
            Plugin.Log.LogInfo(msg);
        }

        // Called by the arrival transpiler in place of the bare "is cyclical" test: true = do not unload.
        public static bool SkipModule(bool cyclicalMission, Cargo cargo)
        {
            if (!cyclicalMission) return false;
            if (!Enabled.Value) return true;
            return !IsFreight(DescriptorOf(cargo));
        }
    }

    // 1. The cargo dropdown of a cyclical mission lists every cargo module.
    [HarmonyPatch]
    internal static class CyclicalDropDownPatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(AccessTools.TypeByName("DropDownEnum"), "SetOptions");
        }

        private static void Prefix(ref bool onlyCrewCompartment)
        {
            if (CyclicalCargo.Enabled.Value) onlyCrewCompartment = false;
        }
    }

    // 1b. The same "crew compartments only" flag is passed to the two stock queries behind the planner: the list
    //     of modules that can be added, and the count that enables the add-module button. Vanilla passes true
    //     only for a cyclical mission (CargoAll.cyclicalMissionWhenUI, PlanCyclicalMissionWindow), so the flag
    //     also tells the two queries apart from a hand-planned mission's.
    //     A cyclical row stands for a module type, not a unit (each trip loads as many units as fit), so each type
    //     is offered once: not when another row already has it, and one entry per type if the stock holds several
    //     stacks of it. The add-module button counts the types no row has yet.
    internal static class CyclicalTypes
    {
        private static FieldInfo fSelects;

        // Rows (dropdowns) that have picked this stack, closed rows left out.
        internal static List<DropDownEnum> Selects(Facility f)
        {
            if (fSelects == null) fSelects = AccessTools.Field(typeof(Facility), "dropDownSelects");
            List<DropDownEnum> raw = fSelects != null ? fSelects.GetValue(f) as List<DropDownEnum> : null;
            List<DropDownEnum> live = new List<DropDownEnum>();
            if (raw != null)
                foreach (DropDownEnum d in raw)
                    if (d != null) live.Add(d);
            return live;
        }

        // Module types that a row other than `self` has picked at this location.
        internal static HashSet<FacilityBaseDescriptor> TakenByOtherRows(ObjectInfoData data, DropDownEnum self)
        {
            HashSet<FacilityBaseDescriptor> taken = new HashSet<FacilityBaseDescriptor>();
            if (data == null || data.ListFacility == null) return taken;
            foreach (Facility f in data.ListFacility)
            {
                SpaceModule m = f as SpaceModule;
                if (m == null || m.facilityDescriptor == null) continue;
                foreach (DropDownEnum d in Selects(m))
                    if (self == null || d != self) { taken.Add(m.facilityDescriptor); break; }
            }
            return taken;
        }
    }

    [HarmonyPatch(typeof(ObjectInfo), "GetAvailableModulesForCargo")]
    internal static class CyclicalModuleListPatch
    {
        private static void Prefix(ref bool onlyCrewCompartment, out bool __state)
        {
            __state = onlyCrewCompartment;   // true = the cyclical planner
            if (CyclicalCargo.Enabled.Value) onlyCrewCompartment = false;
        }

        private static void Postfix(ObjectInfo __instance, Game.Company instancePlayer, DropDownEnum dropDown,
            bool __state, ref List<SpaceModule> __result)
        {
            if (!__state || !CyclicalCargo.Enabled.Value || __result == null || dropDown == null) return;
            try
            {
                HashSet<FacilityBaseDescriptor> taken = CyclicalTypes.TakenByOtherRows(__instance.GetObjectInfoData(instancePlayer), dropDown);
                // One entry per type; the stack this row has picked wins, so the row keeps showing its choice.
                Dictionary<FacilityBaseDescriptor, int> at = new Dictionary<FacilityBaseDescriptor, int>();
                List<SpaceModule> list = new List<SpaceModule>();
                foreach (SpaceModule m in __result)
                {
                    FacilityBaseDescriptor d = m.facilityDescriptor;
                    if (d == null || taken.Contains(d)) continue;
                    int i;
                    if (!at.TryGetValue(d, out i)) { at[d] = list.Count; list.Add(m); continue; }
                    if (CyclicalTypes.Selects(m).Contains(dropDown)) list[i] = m;
                }
                __result = list;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Cyclical cargo: could not filter the module list: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(ObjectInfo), "GetCountAvailableModulesForCargo")]
    internal static class CyclicalModuleCountPatch
    {
        private static void Prefix(ref bool onlyCrewCapsule, out bool __state)
        {
            __state = onlyCrewCapsule;   // true = the cyclical planner
            if (CyclicalCargo.Enabled.Value) onlyCrewCapsule = false;
        }

        // The number of module types in stock that no row has picked yet (vanilla's stock test).
        private static void Postfix(ObjectInfo __instance, Game.Company instancePlayer, bool __state, ref int __result)
        {
            if (!__state || !CyclicalCargo.Enabled.Value) return;
            try
            {
                ObjectInfoData data = __instance.GetObjectInfoData(instancePlayer);
                if (data == null || data.ListFacility == null) return;
                HashSet<FacilityBaseDescriptor> taken = CyclicalTypes.TakenByOtherRows(data, null);
                HashSet<FacilityBaseDescriptor> free = new HashSet<FacilityBaseDescriptor>();
                foreach (Facility f in data.ListFacility)
                {
                    SpaceModule m = f as SpaceModule;
                    SpaceModuleDescriptor d = m != null ? m.facilityDescriptor as SpaceModuleDescriptor : null;
                    if (d == null || !d.CanBeLoadAsCargo || taken.Contains(d)) continue;
                    if (m.Quantity > m.MinEnabledQuantity || m.Quantity == 0) free.Add(d);
                }
                __result = free.Count;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Cyclical cargo: could not count the module types: " + e.Message); }
        }
    }

    // 1c. The cyclical planner's button says "Add crew module"; it adds any module now.
    [HarmonyPatch]
    internal static class CyclicalButtonLabelPatch
    {
        private const string Label = "ADD MODULE";
        private static FieldInfo fCargos;

        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(AccessTools.TypeByName("UIPlanMissionElements.ResourcesList"), "CheckAddModuleDisable");
        }

        private static void Postfix(object __instance)
        {
            if (!CyclicalCargo.Enabled.Value) return;
            try
            {
                if (fCargos == null) fCargos = AccessTools.Field(__instance.GetType(), "cargos");
                CargoAll cargos = fCargos != null ? fCargos.GetValue(__instance) as CargoAll : null;
                if (cargos == null || !cargos.cyclicalMissionWhenUI) return;
                UnityEngine.UI.Button button = AccessTools.Field(__instance.GetType(), "addSpecial").GetValue(__instance) as UnityEngine.UI.Button;
                if (button == null) return;
                TMPro.TMP_Text text = button.GetComponentInChildren<TMPro.TMP_Text>(true);
                if (text != null && text.text != Label && text.text.ToUpperInvariant().Contains("CREW")) text.text = Label;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Cyclical cargo: could not relabel the add-module button: " + e.Message); }
        }
    }

    // 2. A ship without life support may carry freight modules on a cyclical mission (vanilla: no module at all).
    [HarmonyPatch]
    internal static class CyclicalCargoCheckPatch
    {
        private static FieldInfo fCargoAll;

        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(PMMissionParameter), "CheckCargoA");
        }

        private static void Postfix(PMMissionParameter __instance, ref bool __result)
        {
            if (__result || !CyclicalCargo.Enabled.Value || !__instance.checkCargoReason5) return;
            if (fCargoAll == null) fCargoAll = AccessTools.Field(typeof(PMMissionParameter), "cargoAll");
            CargoAll all = fCargoAll != null ? fCargoAll.GetValue(__instance) as CargoAll : null;
            if (all == null || all.HowMuchCrew() != 0) return;
            foreach (List<Cargo> list in new[] { all.listCargo, all.listCargoToOrbit })
            {
                if (list == null) continue;
                foreach (Cargo c in list)
                    if (c != null && c.resourceTypeType == EResourceTypeType.modules && !CyclicalCargo.IsFreight(CyclicalCargo.DescriptorOf(c)))
                        return;   // a crew compartment: the vanilla refusal stands
            }
            __instance.checkCargoReason5 = false;
            __result = true;
        }
    }

    // 3. Scheduling a route: a freight module's type is remembered and the unit stays in the base. The cargo is
    //    taken out of the lists while the vanilla constructor runs (it would scrap the unit), then put back.
    [HarmonyPatch]
    internal static class CyclicalRouteCreatePatch
    {
        internal class Held
        {
            public readonly List<SpaceModuleDescriptor> Types = new List<SpaceModuleDescriptor>();
            public readonly List<KeyValuePair<int, Cargo>> Main = new List<KeyValuePair<int, Cargo>>();
            public readonly List<KeyValuePair<int, Cargo>> Orbit = new List<KeyValuePair<int, Cargo>>();
        }

        private static MethodBase TargetMethod()
        {
            return AccessTools.Constructor(typeof(InfoCargoCyclicalMission), new[] { typeof(ObjectInfoData), typeof(CargoAll) });
        }

        private static void Take(List<Cargo> list, List<KeyValuePair<int, Cargo>> removed, Held h)
        {
            if (list == null) return;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                Cargo c = list[i];
                if (c == null || c.resourceTypeType != EResourceTypeType.modules) continue;
                SpaceModuleDescriptor d = CyclicalCargo.DescriptorOf(c);
                if (!CyclicalCargo.IsFreight(d)) continue;
                removed.Insert(0, new KeyValuePair<int, Cargo>(i, c));
                h.Types.Remove(d);   // a type once: each trip loads as many units as fit
                h.Types.Insert(0, d);
                list.RemoveAt(i);
            }
        }

        private static void Prefix(CargoAll __1, out Held __state)
        {
            __state = null;
            if (!CyclicalCargo.Enabled.Value || __1 == null) return;
            Held h = new Held();
            Take(__1.listCargo, h.Main, h);
            Take(__1.listCargoToOrbit, h.Orbit, h);
            if (h.Types.Count > 0) __state = h;
        }

        private static void Postfix(InfoCargoCyclicalMission __instance, Held __state)
        {
            if (__state == null) return;
            List<SpaceModuleDescriptor> list = __instance.ListSM;
            if (list == null)
            {
                list = new List<SpaceModuleDescriptor>();
                AccessTools.Field(typeof(InfoCargoCyclicalMission), "listSM").SetValue(__instance, list);
            }
            list.AddRange(__state.Types);
            List<string> names = new List<string>();
            foreach (SpaceModuleDescriptor d in __state.Types) names.Add(d.ID);
            Plugin.Log.LogInfo("Cyclical cargo: route scheduled with freight modules: " + string.Join(", ", names.ToArray()) + ".");
        }

        private static void Finalizer(CargoAll __1, Held __state)
        {
            if (__state == null || __1 == null) return;
            foreach (KeyValuePair<int, Cargo> kv in __state.Main)
                if (__1.listCargo != null) __1.listCargo.Insert(Math.Min(kv.Key, __1.listCargo.Count), kv.Value);
            foreach (KeyValuePair<int, Cargo> kv in __state.Orbit)
                if (__1.listCargoToOrbit != null) __1.listCargoToOrbit.Insert(Math.Min(kv.Key, __1.listCargoToOrbit.Count), kv.Value);
        }
    }

    // 4. Ending a route gives back only what it holds: the crew compartments. Freight types were never taken.
    [HarmonyPatch(typeof(InfoCargoCyclicalMission), "ReleaseSpaceModule")]
    internal static class CyclicalRouteReleasePatch
    {
        private static void Prefix(InfoCargoCyclicalMission __instance)
        {
            List<SpaceModuleDescriptor> list = __instance.ListSM;
            if (list != null) list.RemoveAll(CyclicalCargo.IsFreight);
        }
    }

    // 5. A trip's cargo. Vanilla runs without the freight types (it would fill them with crew and has no stock
    //    behind them); the freight is added afterwards, as many units as fit, bound to real units of the first
    //    body's stock.
    [HarmonyPatch(typeof(ObjectInfoData), "CreatedCargoToTakeNormal")]
    internal static class CyclicalDeparturePatch
    {
        internal class Stash
        {
            public List<SpaceModuleDescriptor> From;
            public List<SpaceModuleDescriptor> Types;
        }

        private static void Prefix(CycleMissionsData cycleMissionsData, out Stash __state)
        {
            __state = null;
            if (cycleMissionsData == null || cycleMissionsData.cargoAllStart == null) return;
            List<SpaceModuleDescriptor> list = cycleMissionsData.cargoAllStart.ListSM;
            if (list == null) return;
            List<SpaceModuleDescriptor> freight = list.FindAll(CyclicalCargo.IsFreight);
            if (freight.Count == 0) return;
            list.RemoveAll(CyclicalCargo.IsFreight);
            __state = new Stash { From = list, Types = freight };
        }

        private static void Finalizer(Stash __state)
        {
            if (__state != null) __state.From.AddRange(__state.Types);
        }

        private static void Postfix(CargoAll __result, Stash __state, ECargoStart cargoStart, CycleMissionsData cycleMissionsData,
            ObjectInfo startObject, Spacecraft sc, LaunchVehicle lv, ref bool allResourceOnPlanet, int countSC)
        {
            if (__state == null || __result == null || !CyclicalCargo.Enabled.Value) return;
            if (sc == null || startObject == null || startObject != cycleMissionsData.A) return;   // outbound leg only
            try { Load(__result, __state.Types, cargoStart, cycleMissionsData, startObject, sc, lv, ref allResourceOnPlanet, countSC); }
            catch (Exception e) { Plugin.Log.LogError("Cyclical cargo: loading modules failed, this trip flies without them: " + e); }
        }

        private static void Load(CargoAll cargo, List<SpaceModuleDescriptor> types, ECargoStart cargoStart, CycleMissionsData route,
            ObjectInfo start, Spacecraft sc, LaunchVehicle lv, ref bool allResourceOnPlanet, int countSC)
        {
            Game.Company company = sc.GetCompany();
            ObjectInfoData stock = start.GetObjectInfoData(company);
            if (stock == null || stock.ListFacility == null) return;

            // Same limit as ObjectInfoData.ResourcePriceToLoad.
            double cap = sc.spacecraftType.GetCargoCapacity(company) * countSC;
            if (lv != null)
            {
                double payload = lv.MaxPayloadOnCurrentObject * countSC;
                if (cap > payload) cap = payload;
            }
            cap = Math.Floor(Math.Max(0.0, cap));
            // With Realistic Holds, modules go in the cargo hold and leave the crew's reserved space free.
            double moduleCap = cap;
            double holds = HoldsBridge.ModuleRoom(cargo, sc, countSC);
            if (holds >= 0) moduleCap = Math.Min(cap, Math.Floor(holds + 1e-6));

            // Same list as the trip's resources: cargo lifted to a ship waiting in orbit goes "to orbit".
            ObjectInfo a = route.A, b = route.B;
            bool toOrbit = sc.CurrentlyOnThisObject != start;
            if (a != null && b != null &&
                ((a.objectTypes == Data.EObjectTypes.Orbit && a.parentObjectInfo == b) ||
                 (b.objectTypes == Data.EObjectTypes.Orbit && b.parentObjectInfo == a))) toOrbit = false;
            SpacecraftType type = sc.GetTypeSpaceCraft();
            if (type != null && type.MagneticCatapult) toOrbit = false;
            List<Cargo> target = toOrbit ? cargo.listCargoToOrbit : cargo.listCargo;
            if (target == null) return;

            // Each listed type is a kind of freight, not a count: load as many units as fit, one of each type in
            // turn, until no listed type fits in the room left or none that fits is in stock. Older routes may
            // list a type twice; once is enough.
            List<SpaceModuleDescriptor> kinds = new List<SpaceModuleDescriptor>();
            foreach (SpaceModuleDescriptor d in types)
                if (d != null && !kinds.Contains(d)) kinds.Add(d);
            Dictionary<SpaceModuleDescriptor, double> massOf = new Dictionary<SpaceModuleDescriptor, double>();
            foreach (SpaceModuleDescriptor d in kinds)
            {
                Cargo probe = new Cargo(cargo, false, false);
                probe.resourceTypeType = EResourceTypeType.modules;
                probe.moduleData = d;
                massOf[d] = Math.Max(0.0, probe.cargoMass);
            }

            Dictionary<SpaceModule, int> used = new Dictionary<SpaceModule, int>();
            Dictionary<string, int> loaded = new Dictionary<string, int>();
            HashSet<SpaceModuleDescriptor> outOfStock = new HashSet<SpaceModuleDescriptor>();
            List<string> tooHeavy = new List<string>();
            foreach (SpaceModuleDescriptor d in kinds)
                if (massOf[d] > moduleCap + 1e-6) tooHeavy.Add(d.ID);
            double room = moduleCap;
            bool progress = true;
            while (progress)
            {
                progress = false;
                foreach (SpaceModuleDescriptor d in kinds)
                {
                    if (outOfStock.Contains(d) || massOf[d] > room + 1e-6) continue;
                    SpaceModule unit = FreeUnit(stock, d, used);
                    if (unit == null) { outOfStock.Add(d); continue; }

                    Cargo c = new Cargo(cargo, false, false);
                    c.objectInfo = start;
                    c.resourceTypeType = EResourceTypeType.modules;
                    c.moduleData = d;
                    c.SourceModule = unit;
                    room -= c.cargoMass;
                    int n;
                    used.TryGetValue(unit, out n);
                    used[unit] = n + 1;
                    loaded.TryGetValue(d.ID, out n);
                    loaded[d.ID] = n + 1;
                    target.Add(c);
                    progress = true;
                }
            }

            // Not full while a listed type would still fit but has no unit left (a massless module never
            // fills the hold, so it never makes the route wait).
            List<string> waitingFor = new List<string>();
            foreach (SpaceModuleDescriptor d in kinds)
                if (outOfStock.Contains(d) && massOf[d] > 1e-6 && massOf[d] <= room + 1e-6) waitingFor.Add(d.ID);

            // Modules first: cut the resources back to what still fits, last loaded first.
            double over = Total(cargo) - cap;
            foreach (List<Cargo> list in new[] { cargo.listCargoToOrbit, cargo.listCargo })
            {
                if (list == null) continue;
                for (int i = list.Count - 1; i >= 0 && over > 1e-6; i--)
                {
                    Cargo c = list[i];
                    if (c == null || c.resourceTypeType != EResourceTypeType.resorces || c.moduleData != null) continue;
                    double m = c.cargoMass;
                    double cut = Math.Min(m, over);
                    c.cargoMass = m - cut;
                    over -= cut;
                }
            }
            HoldsBridge.CutTrip(cargo, sc, countSC);   // resources to the holds, modules first (Realistic Holds)

            // "Wait for cargo to fill": wait while a listed module that fits is missing. Vanilla's own verdict is
            // about the resources, sized against the whole capacity; once the modules have taken their room, a
            // hold that is full anyway (resources fill what the modules left) is ready too.
            bool wait = cargoStart == ECargoStart.WaitForCargoToFill;
            if (wait)
                allResourceOnPlanet = waitingFor.Count == 0 && (allResourceOnPlanet || Total(cargo) >= cap - 1e-6);

            List<string> parts = new List<string>();
            foreach (KeyValuePair<string, int> kv in loaded) parts.Add(kv.Value + " x " + kv.Key);
            string msg = "Cyclical cargo: " + start.ObjectName + " -> " + (b != null ? b.ObjectName : "?") + ": " +
                (parts.Count > 0 ? "loads " + string.Join(", ", parts.ToArray()) : "no module loaded") +
                ", " + Math.Max(0.0, room).ToString("0.#") + " of " + moduleCap.ToString("0.#") + " t left for modules" +
                (moduleCap < cap ? " (cargo hold)" : "") +
                (waitingFor.Count > 0 ? "; more would fit but none in stock: " + string.Join(", ", waitingFor.ToArray()) +
                    (wait ? " (waiting)" : " (flies with what is available)") : "; full") +
                (tooHeavy.Count > 0 ? "; heavier than the whole " + moduleCap.ToString("0.#") + " t limit: " + string.Join(", ", tooHeavy.ToArray()) : "") + ".";
            CyclicalCargo.LogOnce(msg);
        }

        // A unit of this type in the stock that no cargo of this trip has taken yet.
        private static SpaceModule FreeUnit(ObjectInfoData stock, SpaceModuleDescriptor d, Dictionary<SpaceModule, int> used)
        {
            foreach (Facility f in stock.ListFacility)
            {
                SpaceModule m = f as SpaceModule;
                if (m == null || !ReferenceEquals(m.facilityDescriptor, d)) continue;
                int taken;
                used.TryGetValue(m, out taken);
                if (m.Quantity - m.MinEnabledQuantity - taken >= 1) return m;
            }
            return null;
        }

        private static double Total(CargoAll cargo)
        {
            double t = 0.0;
            foreach (List<Cargo> list in new[] { cargo.listCargo, cargo.listCargoToOrbit })
                if (list != null)
                    foreach (Cargo c in list)
                        if (c != null) t += c.cargoMass;
            return t;
        }
    }

    // 6. Arrival: vanilla tests "is this a cyclical mission" before unloading a module into the destination and
    //    skips it if so. The test becomes "cyclical and not freight", per cargo. The pattern in both loops is
    //      ldarg cyclicalMission; brtrue SKIP; <receiver>; ldarg.1; ldfld <list>; ldloc i; callvirt get_Item; ...
    //    and the four instructions that load the cargo are copied in front of the helper call.
    [HarmonyPatch(typeof(ObjectInfoData), "AddResourcesAndModules")]
    internal static class CyclicalArrivalPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> code = new List<CodeInstruction>(instructions);
            MethodInfo helper = AccessTools.Method(typeof(CyclicalCargo), "SkipModule");
            int done = 0;
            for (int k = 0; k + 8 < code.Count; k++)
            {
                if (!code[k].IsLdarg(5)) continue;
                if (code[k + 1].opcode != OpCodes.Brtrue && code[k + 1].opcode != OpCodes.Brtrue_S) continue;
                FieldInfo list = code[k + 4].operand as FieldInfo;
                if (code[k + 4].opcode != OpCodes.Ldfld || list == null || (list.Name != "listCargo" && list.Name != "listCargoToOrbit")) continue;
                MethodInfo getItem = code[k + 6].operand as MethodInfo;
                MethodInfo add = code[k + 8].operand as MethodInfo;
                if (getItem == null || getItem.Name != "get_Item" || add == null || add.Name != "AddSpaceModuleWithValidityCheck") continue;
                List<CodeInstruction> extra = new List<CodeInstruction>();
                for (int j = 3; j <= 6; j++) extra.Add(new CodeInstruction(code[k + j].opcode, code[k + j].operand));
                extra.Add(new CodeInstruction(OpCodes.Call, helper));
                code.InsertRange(k + 1, extra);
                k += extra.Count;
                done++;
            }
            if (done != 2)
                Plugin.Log.LogError("Cyclical cargo: arrival patch matched " + done + " of 2 places; delivered modules may not be unloaded.");

            // This method has try/catch blocks whose exits HarmonyX would move: see LeaveFix.cs, which is applied to
            // every method this plugin patches. Without it each delivered module was also put back at the origin.
            return code;
        }
    }

    // Realistic Holds, when installed (RealisticHolds.HoldsApi, by reflection): a ship with holds per class takes modules only
    // in its cargo hold, and each crew member reserves part of the total payload that cargo cannot use.
    internal static class HoldsBridge
    {
        private static bool looked;
        private static Func<CargoAll, Spacecraft, int, double> moduleRoom;
        private static Action<CargoAll, Spacecraft, int> cutTrip;

        private static void Look()
        {
            if (looked) return;
            looked = true;
            Type t = AccessTools.TypeByName("RealisticHolds.HoldsApi");
            if (t == null) return;
            MethodInfo m1 = AccessTools.Method(t, "ModuleRoom", new[] { typeof(CargoAll), typeof(Spacecraft), typeof(int) });
            MethodInfo m2 = AccessTools.Method(t, "CutTrip", new[] { typeof(CargoAll), typeof(Spacecraft), typeof(int) });
            if (m1 != null) moduleRoom = (Func<CargoAll, Spacecraft, int, double>)Delegate.CreateDelegate(typeof(Func<CargoAll, Spacecraft, int, double>), m1);
            if (m2 != null) cutTrip = (Action<CargoAll, Spacecraft, int>)Delegate.CreateDelegate(typeof(Action<CargoAll, Spacecraft, int>), m2);
            if (moduleRoom != null) Plugin.Log.LogInfo("Cyclical cargo: Realistic Holds found; modules go in the cargo hold.");
        }

        // Tonnes of modules the trip can take, or -1 without Realistic Holds (or for a ship with one general hold).
        internal static double ModuleRoom(CargoAll trip, Spacecraft sc, int countSC)
        {
            Look();
            try { return moduleRoom == null ? -1 : moduleRoom(trip, sc, countSC); }
            catch (Exception e) { Plugin.Log.LogWarning("Cyclical cargo: Realistic Holds room not read: " + e.Message); return -1; }
        }

        internal static void CutTrip(CargoAll trip, Spacecraft sc, int countSC)
        {
            Look();
            if (cutTrip == null) return;
            try { cutTrip(trip, sc, countSC); }
            catch (Exception e) { Plugin.Log.LogWarning("Cyclical cargo: Realistic Holds cut failed: " + e.Message); }
        }
    }
}
