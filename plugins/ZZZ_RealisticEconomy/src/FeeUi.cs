// Realistic Economy - shows the per-flight fee of reusable rockets: a row in every rocket tooltip and a line
// in the mission planner's fuel tooltip. The amount comes from Econ.LaunchFee, which the charge at launch
// (LaunchFeePatch) uses too. Written for C# 5 (.NET Framework csc.exe).

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Data.ScriptableObject;
using Game;
using Game.UI.Windows.Elements.PlanMissionElements;
using Game.UI.Windows.Elements.PlanMissionElements.PMScheduleElements;
using Game.UI.Windows.Windows;
using Manager;

namespace RealisticEconomy
{
    // Rocket tooltips (build list, rocket rows, planner's rocket choice): "Fee per flight  $30M".
    [HarmonyPatch(typeof(LaunchVehicleType), "GetTooltipStats")]
    internal static class LaunchFeeTooltipPatch
    {
        private static bool failed;

        private static void Postfix(LaunchVehicleType __instance, object __0, List<ValueTuple<string, string>> __result)
        {
            if (__result == null || failed) return;
            try
            {
                Company company = __0 as Company;
                if (company == null && GameManager.Instance != null) company = GameManager.Instance.Player;
                double fee = Econ.LaunchFee(__instance, company);
                if (fee <= 0) return;
                __result.Add(new ValueTuple<string, string>("Fee per flight", "<color=white>$" + Econ.FormatMoney(fee) + "</color>"));
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Fee row in rocket tooltips failed (switched off): " + e);
            }
        }
    }

    // Mission planner: the fuel estimate's tooltip also lists the fee this launch will be charged.
    [HarmonyPatch(typeof(PMTabSchedule), "SetTextTooltip")]
    internal static class LaunchFeePlannerPatch
    {
        private static readonly FieldInfo LabelsField = AccessTools.Field(typeof(PMTabSchedule), "pmLabels");
        private static readonly FieldInfo TipField = AccessTools.Field(typeof(PMLabels), "showToolTipEstimatedFuel");
        private static bool failed;

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(PMTabSchedule __instance)
        {
            if (failed) return;
            try
            {
                PlanMissionWindow w = __instance.PlanMissionWindow;
                PMMissionParameter p = (object)w == null ? null : w.PMMissionParameter;
                if (p == null || p.LV == null) return;
                int n = Math.Max(1, p.LVCount);
                double fee = Econ.LaunchFee(p.LV.GetLaunchVehicleType(), p.FlyCompany) * n;
                if (fee <= 0) return;
                PMLabels labels = LabelsField == null ? null : LabelsField.GetValue(__instance) as PMLabels;
                ShowToolTip tip = labels == null || TipField == null ? null : TipField.GetValue(labels) as ShowToolTip;
                if (tip == null) return;
                tip.CustomTextFromCode = tip.CustomTextFromCode + Environment.NewLine + "<color=#FFCC88>Launch fee: <color=white>$" +
                    Econ.FormatMoney(fee) + "</color>" + (n > 1 ? " (" + n + " rockets)" : "") + ", charged at launch</color>";
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Fee line in the mission planner failed (switched off): " + e);
            }
        }
    }
}
