// Upkeep Tooltips - an "Upkeep" row in every facility, module, spacecraft and launch vehicle tooltip that costs
// upkeep (no row when it is zero). Vanilla shows upkeep only in the facility info window. The amount uses the
// game's own formula (ObjectInfoData.CalculateMaintenanceCostAndIncome): maintenanceCostPerDay x the company's
// upkeep-reduction bonus x the difficulty's upkeep multiplier; a built facility uses
// Facility.GetFinalUpkeepAndLicenseCost, which also counts its stack. Whatever another mod writes into the
// descriptors (e.g. Realistic Economy's money scale) is therefore shown as charged. Written for C# 5.

using System;
using System.Collections.Generic;
using HarmonyLib;
using Data.ScriptableObject;
using Game;
using Game.ObjectInfoDataScripts;
using Manager;

namespace SolarUpkeepTooltips
{
    internal static class UpkeepUi
    {
        internal const string Label = "Upkeep";
        internal static readonly Type[] PatchTypes = { typeof(FacilityUpkeepTooltipPatch),
            typeof(LaunchVehicleUpkeepTooltipPatch), typeof(SpacecraftUpkeepTooltipPatch) };

        // The game's short format: "$20K".
        internal static string Money(double v)
        {
            return "$" + Extensions.MyExtensions.ToPostfixString(v, "{0}{1}", false, false, 0, "{0}");
        }

        // "$20K a day ($7.31M a year)"
        internal static string Text(double perDay, string suffix)
        {
            return "<color=white>" + Money(perDay) + "</color> a day (<color=white>" + Money(perDay * 365.25) +
                "</color> a year)" + suffix;
        }

        internal static Company CompanyOr(Company c)
        {
            if (c != null) return c;
            GameManager gm = GameManager.Instance;
            return gm == null ? null : gm.Player;
        }

        internal static double Multiplier(Company company, MyIDScriptableObject so)
        {
            double m = 1.0;
            if (company != null && company.BonusController != null) m *= company.BonusController.GetBonusMaintenanceReduce(so);
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.DifficultyBaseMultipliers != null) m *= gm.DifficultyBaseMultipliers.UpkeepMultiplier;
            return m;
        }

        // Adds the row unless the upkeep rounds to nothing or the row is already there (a module's override calls
        // the base method).
        internal static void Add(List<ValueTuple<string, string>> rows, double perDay, string suffix)
        {
            if (perDay < 0.5) return;
            for (int i = 0; i < rows.Count; i++) if (rows[i].Item1 == Label) return;
            rows.Add(new ValueTuple<string, string>(Label, Text(perDay, suffix)));
        }
    }

    // Facilities and modules: build lists, location rows, research links. The info window (addRequirements = true)
    // already has its own upkeep line.
    [HarmonyPatch(typeof(FacilityBaseDescriptor), "GetFacilityStats")]
    internal static class FacilityUpkeepTooltipPatch
    {
        private static bool failed;

        private static void Postfix(FacilityBaseDescriptor __instance, Company company, Facility facility, bool addRequirements,
            List<ValueTuple<string, string>> __result)
        {
            if (__result == null || addRequirements || failed) return;
            try
            {
                if (facility != null && facility.BuildProgress >= 1f && facility.Enabled > 0)
                {
                    ValueTuple<double, double> c = facility.GetFinalUpkeepAndLicenseCost(1.0);
                    long n = facility.Enabled;
                    UpkeepUi.Add(__result, c.Item1 + c.Item2, n > 1 ? " for " + n : "");
                    return;
                }
                Company co = UpkeepUi.CompanyOr(company);
                double perDay = __instance.MaintenanceCostPerDay * UpkeepUi.Multiplier(co, __instance);
                SpaceModuleDescriptor module = __instance as SpaceModuleDescriptor;
                if (perDay < 0.5 && module != null && module.facilityOrModuleToInstall != null &&
                    module.facilityOrModuleToInstall != __instance)
                {
                    // A crate (satellites, kits): its upkeep starts once what it installs is working.
                    FacilityBaseDescriptor inst = module.facilityOrModuleToInstall;
                    UpkeepUi.Add(__result, inst.MaintenanceCostPerDay * UpkeepUi.Multiplier(co, inst), " once installed");
                    return;
                }
                UpkeepUi.Add(__result, perDay, facility != null && facility.BuildProgress < 1f ? " once built" : "");
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Upkeep row in facility tooltips failed (switched off): " + e);
            }
        }
    }

    // Launch vehicles: build list, rocket rows, planner, research links. Rockets cost upkeep while they wait.
    [HarmonyPatch(typeof(LaunchVehicleType), "GetTooltipStats")]
    internal static class LaunchVehicleUpkeepTooltipPatch
    {
        private static bool failed;

        private static void Postfix(LaunchVehicleType __instance, object __0, List<ValueTuple<string, string>> __result)
        {
            if (__result == null || failed) return;
            try
            {
                Company co = UpkeepUi.CompanyOr(__0 as Company);
                UpkeepUi.Add(__result, __instance.MaintenanceCostPerDay * UpkeepUi.Multiplier(co, __instance), "");
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Upkeep row in rocket tooltips failed (switched off): " + e);
            }
        }
    }

    // Spacecraft: build list, ship rows, research links.
    [HarmonyPatch(typeof(SpacecraftType), "GetTooltipStats")]
    internal static class SpacecraftUpkeepTooltipPatch
    {
        private static bool failed;

        private static void Postfix(SpacecraftType __instance, object __0, List<ValueTuple<string, string>> __result)
        {
            if (__result == null || failed) return;
            try
            {
                Company co = UpkeepUi.CompanyOr(__0 as Company);
                UpkeepUi.Add(__result, __instance.MaintenanceCostPerDay * UpkeepUi.Multiplier(co, __instance), "");
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Upkeep row in spacecraft tooltips failed (switched off): " + e);
            }
        }
    }
}
