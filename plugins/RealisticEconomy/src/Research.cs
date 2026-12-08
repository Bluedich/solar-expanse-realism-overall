// Research rules of Realistic Economy: what research costs each company, how fast each one researches, and how big
// its laboratories are. The numbers are the user's (BUDGETS.md); the design is in the README ("Research").
//
//   home research   a flat yearly fee per company (its real R&D budget, not reduced by purchasing power), and the
//                   game's research speed multiplied by the company's research factor (every company, AI included)
//   laboratories    +3 points an hour each for everyone (vanilla), one per body; the lab of an inefficient company
//                   is bigger: staff, power, build cost and materials are multiplied by its lab size; its upkeep
//                   is what the same points cost in the company's own research (fee x points / home points)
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
        internal static readonly Dictionary<string, double> SpeedFactor = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        internal static readonly Dictionary<string, double> LabSize = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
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

        private static double Get(Dictionary<string, double> map, Game.Company company, double fallback)
        {
            double v;
            if (company == null || !Plugin.ResearchEnabled.Value || !map.TryGetValue(company.ID ?? "", out v)) return fallback;
            return v;
        }

        // Dollars a day while a research runs, or a negative number when the company has no amount of its own.
        internal static double CostPerDay(Game.Company company)
        {
            double perYear = Get(CostPerYear, company, -1.0);
            return perYear < 0 ? -1.0 : perYear / 365.25;
        }

        internal static double Speed(Game.Company company) { return Get(SpeedFactor, company, 1.0); }

        internal static double Size(Game.Company company)
        {
            double v = Get(LabSize, company, 1.0);
            return v > 0 ? v : 1.0;
        }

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

    // The company's research factor multiplies its own research speed; the points its laboratories add stay as they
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
