// Research rules of Realistic Economy: what research costs each company, how fast each one researches, and how big
// its laboratories are. The numbers are the user's (BUDGETS.md); the design is in the README ("Research").
//
//   inputs          per company: the R&D budget ([Research] CostPerYear) and the research output per dollar
//                   ([Research] Efficiency). Everything else is derived, relative to the reference company (Solex).
//   home research   the budget is a flat yearly fee (not reduced by purchasing power); the game's research speed
//                   is multiplied by budget x efficiency relative to the reference (every company, AI included)
//   laboratories    +3 points an hour each for everyone (vanilla), one per body; the lab of a less efficient
//                   company is bigger: staff, power, build cost and materials are multiplied by the reference's
//                   efficiency / its own; its upkeep is what the same points cost in the company's own research
//
// The lab's data is shared by all companies, so the sizes written are the played company's (Econ.ApplyAll).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;

namespace RealisticEconomy
{
    internal static class ResearchRules
    {
        internal static readonly Dictionary<string, double> CostPerYear = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        // research output per dollar, on any scale: only ratios to the reference company are used
        internal static readonly Dictionary<string, double> Efficiency = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        // facility id -> research points an hour the lab adds (the facilities that count as laboratories)
        internal static readonly Dictionary<string, double> LabPoints = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        // "key: number, key: number, ..." into a map. Company keys accept "NASA" and "id_company_NASA".
        internal static void ParseMap(string section, string s, Dictionary<string, double> map, double scale, bool companyKeys)
        {
            map.Clear();
            foreach (string part in (s ?? "").Split(','))
            {
                if (part.Trim().Length == 0) continue;
                string[] kv = part.Split(':');
                double v;
                if (kv.Length == 2 && double.TryParse(kv[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v >= 0)
                    map[companyKeys ? Funding.ShortId(kv[0].Trim()) : kv[0].Trim()] = v * scale;
                else Plugin.Log.LogError("Bad " + section + " entry '" + part.Trim() + "' (expected name: number).");
            }
        }

        // The company whose research runs at the game's own speed and whose laboratory has the game's own size.
        private static string Reference { get { return Funding.ShortId((Plugin.ResearchReference.Value ?? "").Trim()); } }

        private static bool Known(string id, out double cost, out double eff)
        {
            cost = 0; eff = 0;
            return Plugin.ResearchEnabled.Value && id != null && CostPerYear.TryGetValue(id, out cost) &&
                Efficiency.TryGetValue(id, out eff) && cost > 0 && eff > 0;
        }

        // Research output per dollar relative to the reference company (1 for it and for companies not listed).
        internal static double RelativeEfficiency(string id)
        {
            double c, e, rc, re;
            return Known(id, out c, out e) && Known(Reference, out rc, out re) ? e / re : 1.0;
        }

        // The company's own research speed relative to the game's: budget x efficiency, against the reference's.
        internal static double Speed(string id)
        {
            double c, e, rc, re;
            return Known(id, out c, out e) && Known(Reference, out rc, out re) ? (c * e) / (rc * re) : 1.0;
        }

        // What a laboratory needs relative to the reference company's: the inverse of the relative efficiency.
        internal static double Size(string id) { return 1.0 / RelativeEfficiency(id); }

        // Dollars a year while a research runs, or a negative number when the company has no amount of its own.
        internal static double CostPerYearOf(string id)
        {
            double v;
            return Plugin.ResearchEnabled.Value && id != null && CostPerYear.TryGetValue(id, out v) ? v : -1.0;
        }

        internal static double CostPerDay(Game.Company company)
        {
            double perYear = CostPerYearOf(company != null ? company.ID : null);
            return perYear < 0 ? -1.0 : perYear / 365.25;
        }

        internal static double Speed(Game.Company company) { return Speed(company != null ? company.ID : null); }
        internal static double Size(Game.Company company) { return Size(company != null ? company.ID : null); }

        // New games: no company starts with a laboratory (in the game's start saves only ESA has one). Building the
        // first one is the player's first investment in research. Works on the start save before it loads.
        internal static void RemoveStartingLabs(Manager.SaveGameData save)
        {
            if (!Plugin.ResearchEnabled.Value || !Plugin.RemoveStartingLabs.Value || save == null || save.objectInfoDatas == null) return;
            Type tData = typeof(Game.ObjectInfoDataScripts.ObjectInfoData);
            FieldInfo fList = AccessTools.Field(tData, "listFacility");
            FieldInfo fOwner = AccessTools.Field(tData, "companyId");
            FieldInfo fTypeId = AccessTools.Field(typeof(Game.ObjectInfoDataScripts.ProductionItem), "idProductionItemType");
            FieldInfo fDescriptor = AccessTools.Field(typeof(Game.ObjectInfoDataScripts.Facility), "facilityDescriptor");
            if (fList == null) { Plugin.Log.LogWarning("Starting labs: facility list not found; nothing removed."); return; }
            int removed = 0;
            foreach (Game.ObjectInfoDataScripts.ObjectInfoData data in save.objectInfoDatas)
            {
                IList list = data != null ? fList.GetValue(data) as IList : null;
                if (list == null) continue;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    object f = list[i];
                    if (f == null) continue;
                    string id = fTypeId != null ? fTypeId.GetValue(f) as string : null;
                    if (string.IsNullOrEmpty(id) && fDescriptor != null)
                    {
                        object d = fDescriptor.GetValue(f);
                        if (d != null && !(d is UnityEngine.Object && (UnityEngine.Object)d == null)) id = Econ.IdOf(d);
                    }
                    if (id == null || !LabPoints.ContainsKey(id)) continue;
                    list.RemoveAt(i);
                    removed++;
                    Game.CompanyIDSave owner = fOwner != null ? fOwner.GetValue(data) as Game.CompanyIDSave : null;
                    Plugin.Log.LogInfo("New game: starting " + id + " of " + (owner != null ? owner.id : "?") + " removed (nobody starts with a laboratory).");
                }
            }
            if (removed == 0) Plugin.Log.LogInfo("New game: no starting laboratory found in the start save.");
        }
    }

    // The company's research speed (ResearchRules.Speed) multiplies its own research speed; the points its laboratories add stay as they
    // are (+3 each for everyone). Applies to AI companies too.
    [HarmonyPatch(typeof(Manager.ResearchManager), "GetResearchPointPerHour")]
    internal static class ResearchSpeedPatch
    {
        private static void Postfix(ScriptableObjectScripts.ResearchDefinition __0, ref float __result, Game.Company ___company)
        {
            try
            {
                double f = ResearchRules.Speed(___company);
                if (f == 1.0 || ___company == null) return;
                float labs = ___company.BonusController != null ? ___company.BonusController.GetBonusFromLab(__0) : 0;
                __result = (float)(Math.Max(0.0, __result - labs) * f + labs);
            }
            catch (Exception e) { Plugin.Log.LogError("Research speed factor failed: " + e); }
        }
    }
}
