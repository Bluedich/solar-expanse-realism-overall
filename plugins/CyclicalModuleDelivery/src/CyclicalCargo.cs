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
//   - the route remembers its type and leaves the unit in the base;
//   - each trip takes one real unit per entry from A's stock by binding the cargo to it (Cargo.SourceModule):
//     the normal launch code (ObjectInfoData.RemoveResource) then removes it, and a cancelled flight gives it
//     back, exactly as for a hand-planned mission. Modules come first: resources are cut back to what still
//     fits (vanilla sizes them against the whole capacity). A missing unit makes a "wait for cargo" route wait
//     and a "fly with what is available" route leave without it;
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
                "route's first body takes one unit per listed module from that body's stock and delivers it; resources fill " +
                "the space that is left. false = vanilla (crew compartments only); restart the game after changing it.");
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
    //     of modules that can be added, and the count that enables the add-module button.
    [HarmonyPatch(typeof(ObjectInfo), "GetAvailableModulesForCargo")]
    internal static class CyclicalModuleListPatch
    {
        private static void Prefix(ref bool onlyCrewCompartment)
        {
            if (CyclicalCargo.Enabled.Value) onlyCrewCompartment = false;
        }
    }

    [HarmonyPatch(typeof(ObjectInfo), "GetCountAvailableModulesForCargo")]
    internal static class CyclicalModuleCountPatch
    {
        private static void Prefix(ref bool onlyCrewCapsule)
        {
            if (CyclicalCargo.Enabled.Value) onlyCrewCapsule = false;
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
    //    behind them); the freight is added afterwards, bound to real units of the first body's stock.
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

            Dictionary<SpaceModule, int> used = new Dictionary<SpaceModule, int>();
            Dictionary<string, int> loaded = new Dictionary<string, int>();
            List<string> missing = new List<string>(), tooHeavy = new List<string>();
            double moduleMass = 0.0;
            foreach (SpaceModuleDescriptor d in types)
            {
                SpaceModule unit = null;
                foreach (Facility f in stock.ListFacility)
                {
                    SpaceModule m = f as SpaceModule;
                    if (m == null || !ReferenceEquals(m.facilityDescriptor, d)) continue;
                    int taken;
                    used.TryGetValue(m, out taken);
                    if (m.Quantity - m.MinEnabledQuantity - taken < 1) continue;
                    unit = m;
                    break;
                }
                if (unit == null) { missing.Add(d.ID); continue; }

                Cargo c = new Cargo(cargo, false, false);
                c.objectInfo = start;
                c.resourceTypeType = EResourceTypeType.modules;
                c.moduleData = d;
                c.SourceModule = unit;
                double mass = c.cargoMass;
                if (moduleMass + mass > cap + 1e-6) { tooHeavy.Add(d.ID); continue; }
                moduleMass += mass;
                int n;
                used.TryGetValue(unit, out n);
                used[unit] = n + 1;
                loaded.TryGetValue(d.ID, out n);
                loaded[d.ID] = n + 1;
                target.Add(c);
            }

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

            if (missing.Count > 0 && cargoStart == ECargoStart.WaitForCargoToFill) allResourceOnPlanet = false;

            List<string> parts = new List<string>();
            foreach (KeyValuePair<string, int> kv in loaded) parts.Add(kv.Value + " x " + kv.Key);
            string msg = "Cyclical cargo: " + start.ObjectName + " -> " + (b != null ? b.ObjectName : "?") + ": " +
                (parts.Count > 0 ? "loads " + string.Join(", ", parts.ToArray()) : "no module loaded") +
                (missing.Count > 0 ? "; not in stock: " + string.Join(", ", missing.ToArray()) +
                    (cargoStart == ECargoStart.WaitForCargoToFill ? " (waiting)" : "") : "") +
                (tooHeavy.Count > 0 ? "; over the " + cap.ToString("0.#") + " t limit: " + string.Join(", ", tooHeavy.ToArray()) : "") + ".";
            CyclicalCargo.LogOnce(msg);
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
}
