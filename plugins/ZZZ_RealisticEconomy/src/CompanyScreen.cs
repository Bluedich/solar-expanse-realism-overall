// The new-game company screen lists each company's traits. The game's own lists describe vanilla (and are partly
// wrong with these mods: ESA no longer starts with a research lab, Solex no longer has Improved Reusable Rockets).
// Replace them with what the mods give each company: the amounts this plugin knows (funding, research, laboratories,
// purchasing power) and, from the config, the lines that describe what the other mods do ([CompanyScreen]).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using BepInEx.Configuration;
using HarmonyLib;

namespace RealisticEconomy
{
    internal static class CompanyScreen
    {
        private const string Bullet = "● ";
        internal static ConfigEntry<bool> Enabled;
        private static readonly Dictionary<string, ConfigEntry<string>> extra =
            new Dictionary<string, ConfigEntry<string>>(StringComparer.OrdinalIgnoreCase);

        // What the other mods give each company. Keep in step with them (see the README, "Company screen").
        private static readonly string[][] Defaults =
        {
            new[] { "Solex",
                "Launch vehicles and spacecraft: -50 % build cost and time | " +
                "Research: Reusable Launch Vehicles (Falcon), Improved Stack Assembly, Communication Satellites; " +
                "no Space Telescopes (observation and navigation satellites) | " +
                "12 Vehicle Assemblies, 2 communication satellite units in orbit (Starlink)" },
            new[] { "NASA",
                "Research: Nuclear Power and Propulsion, Modular Microgravity Infrastructure, Centaur, Perseus; no Improved Stack Assembly | " +
                "11 Vehicle Assemblies, one Falcon, a station core in orbit (ISS), 15 navigation satellite pairs (GPS), 4 observation satellites" },
            new[] { "ESA",
                "Research: electric engines, computing, Modular Microgravity Infrastructure, Centaur; no Improved Stack Assembly, no Crewed Flight | " +
                "12 Vehicle Assemblies, one Crew Compartment, 11 navigation satellite pairs (Galileo), 2 observation satellites" },
            new[] { "CNSA",
                "Research: Improved Stack Assembly, Modular Microgravity Infrastructure, Centaur, Perseus | " +
                "15 Vehicle Assemblies, a station core in orbit (Tiangong), 14 navigation satellite pairs (BeiDou), 3 observation satellites" },
            new[] { "Roscosmos",
                "Research: Improved Stack Assembly, Modular Microgravity Infrastructure | " +
                "11 Vehicle Assemblies, a station core in orbit (ISS, Zvezda), 12 navigation satellite pairs (GLONASS), 1 observation satellite" },
        };

        internal static void Bind(ConfigFile cfg)
        {
            Enabled = cfg.Bind("CompanyScreen", "Enabled", true,
                "Replace the trait list of each company on the new-game screen with what these mods give it: funding with " +
                "the purchasing-power reduction, then research cost, speed, efficiency and laboratory size (from this " +
                "config, as percentages), then the lines below.");
            foreach (string[] d in Defaults)
                extra[d[0]] = cfg.Bind("CompanyScreen", d[0], d[1],
                    "Lines added for this company, separated by |. They describe what the other mods do (Realistic " +
                    "Spacecraft's engines, Realistic Techs, the starting facilities in facility_placements.yaml), so edit them " +
                    "when those change.");
        }

        private static string B(double dollars) { return "$" + Econ.FormatMoney(dollars); }
        private static string Pct(double factor) { return Math.Round(factor * 100.0).ToString("#,0", CultureInfo.InvariantCulture) + " %"; }

        // The trait list for a company id, or null to leave the game's text. Every modifier is a percentage.
        internal static string Traits(string id)
        {
            ConfigEntry<string> lines;
            double perYear = Funding.PerYear(id, new DateTime(2020, 1, 1));
            if (!extra.TryGetValue(id ?? "", out lines) && perYear <= 0) return null;
            StringBuilder sb = new StringBuilder();
            // Funding, with the purchasing-power reduction of money costs.
            double ppp = 1.0;
            bool hasPpp = Plugin.PppEnabled.Value && Ppp.TryGet(id, out ppp) && ppp > 0 && ppp != 1.0;
            if (!hasPpp) ppp = 1.0;
            if (Plugin.FundingEnabled.Value && perYear > 0)
            {
                sb.Append(Bullet).Append("Funding: ").Append(B(perYear)).Append(" a year");
                if (hasPpp) sb.Append(", costs, contract rewards and satellite and colonist income -").Append(Pct(1.0 - 1.0 / ppp));
                sb.Append('\n');
            }
            else if (hasPpp) sb.Append(Bullet).Append("Costs, contract rewards and satellite and colonist income -").Append(Pct(1.0 - 1.0 / ppp)).Append('\n');
            if (Plugin.ResearchEnabled.Value)
            {
                double fee = ResearchRules.CostPerYearOf(id);
                if (fee < 0) fee = Plugin.ResearchCostPerMonth.Value / 30.0 * 365.25;
                sb.Append(Bullet).Append("Research: ").Append(B(fee)).Append(" a year, speed ").Append(Pct(ResearchRules.Speed(id)))
                  .Append(", efficiency per $ ").Append(Pct(ResearchRules.RelativeEfficiency(id)))
                  .Append(", lab size and upkeep ").Append(Pct(ResearchRules.Size(id))).Append('\n');
            }
            if (lines != null)
                foreach (string line in lines.Value.Split('|'))
                    if (line.Trim().Length > 0) sb.Append(Bullet).Append(line.Trim()).Append('\n');
            return sb.Length == 0 ? null : sb.ToString().TrimEnd('\n');
        }
    }

    [HarmonyPatch]
    internal static class CompanyScreenPatch
    {
        private static FieldInfo fText, fDef;
        private static PropertyInfo pText;

        private static MethodBase TargetMethod()
        {
            Type t = AccessTools.TypeByName("CorporationSelectUI");
            fText = AccessTools.Field(t, "txtTraitsList");
            fDef = AccessTools.Field(AccessTools.TypeByName("CorporationSelectUI+CorporationItem"), "companyDefinition");
            return AccessTools.Method(t, "SetSelectedCorporation");
        }

        // Runs after the game has set its own text. Must never throw: the screen's buttons depend on this method.
        private static void Postfix(object __instance, object __0)
        {
            try
            {
                if (!CompanyScreen.Enabled.Value || fText == null || fDef == null || __0 == null) return;
                object def = fDef.GetValue(__0);
                object text = fText.GetValue(__instance); // TMP_Text, by reflection (no TextMeshPro reference)
                if (def == null || text == null) return;
                string traits = CompanyScreen.Traits(Funding.ShortId(Econ.IdOf(def)));
                if (traits == null) return;
                if (pText == null) pText = AccessTools.Property(text.GetType(), "text");
                pText.SetValue(text, traits, null);
            }
            catch (Exception e) { Plugin.Log.LogError("Company traits on the new-game screen failed: " + e); }
        }
    }
}
