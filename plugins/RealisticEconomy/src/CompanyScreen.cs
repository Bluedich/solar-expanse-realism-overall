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
                "Builds launch vehicles and spacecraft at half the cost and in half the time of any other company | " +
                "Starts with Reusable Launch Vehicles (Falcon), Improved Stack Assembly and Communication Satellites | " +
                "Starts with 12 Vehicle Assemblies and 2 communication satellite units in Earth orbit | " +
                "No space station research" },
            new[] { "NASA",
                "Starts without Improved Stack Assembly: launch vehicles and spacecraft cost 4x their listed price and take 4x as long | " +
                "Starts with 11 Vehicle Assemblies (with its contractors), one Falcon and a station core in Earth orbit (ISS) | " +
                "Starts with Nuclear Power and Propulsion and Modular Microgravity Infrastructure" },
            new[] { "ESA",
                "Starts without Improved Stack Assembly: launch vehicles and spacecraft cost 4x their listed price and take 4x as long | " +
                "Starts with 12 Vehicle Assemblies and one Crew Compartment, but without Crewed Flight and without a station | " +
                "Starts with improved electric engines, computing technologies and Modular Microgravity Infrastructure" },
            new[] { "CNSA",
                "Starts with Improved Stack Assembly: launch vehicles and spacecraft cost 2x their listed price and take 2x as long | " +
                "Starts with 15 Vehicle Assemblies and a station core in Earth orbit (Tiangong) | " +
                "Starts with Modular Microgravity Infrastructure" },
            new[] { "Roscosmos",
                "Starts with Improved Stack Assembly: launch vehicles and spacecraft cost 2x their listed price and take 2x as long | " +
                "Starts with 11 Vehicle Assemblies and a station core in Earth orbit (ISS, Zvezda) | " +
                "Starts with Modular Microgravity Infrastructure" },
        };

        internal static void Bind(ConfigFile cfg)
        {
            Enabled = cfg.Bind("CompanyScreen", "Enabled", true,
                "Replace the trait list of each company on the new-game screen with what these mods give it: funding, " +
                "research cost and speed, laboratory size and purchasing power (from this config), then the lines below.");
            foreach (string[] d in Defaults)
                extra[d[0]] = cfg.Bind("CompanyScreen", d[0], d[1],
                    "Lines added for this company, separated by |. They describe what the other mods do (Realistic " +
                    "Spacecraft's build rules, Starting Tech Rules, Realistic Rockets' starting facilities), so edit them " +
                    "when those change.");
        }

        private static string B(double dollars) { return "$" + Econ.FormatMoney(dollars); }
        private static string N(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }

        // The trait list for a company id, or null to leave the game's text.
        internal static string Traits(string id)
        {
            ConfigEntry<string> lines;
            double perYear = Funding.PerYear(id, new DateTime(2020, 1, 1));
            if (!extra.TryGetValue(id ?? "", out lines) && perYear <= 0) return null;
            StringBuilder sb = new StringBuilder();
            if (Plugin.FundingEnabled.Value && perYear > 0)
                sb.Append(Bullet).Append("Funding: ").Append(B(perYear)).Append(" a year in 2020\n");
            if (Plugin.ResearchEnabled.Value)
            {
                double fee;
                if (!ResearchRules.CostPerYear.TryGetValue(id, out fee)) fee = Plugin.ResearchCostPerMonth.Value / 30.0 * 365.25;
                double speed;
                if (!ResearchRules.SpeedFactor.TryGetValue(id, out speed)) speed = 1.0;
                double size;
                if (!ResearchRules.LabSize.TryGetValue(id, out size) || size <= 0) size = 1.0;
                double points = Math.Max(0.01, Plugin.ResearchReferencePoints.Value * speed);
                sb.Append(Bullet).Append("Research: ").Append(B(fee)).Append(" a year while researching, speed x").Append(N(speed)).Append('\n');
                double labPoints;
                if (!ResearchRules.LabPoints.TryGetValue("build_lab", out labPoints)) labPoints = 3;
                sb.Append(Bullet).Append("Laboratories: +").Append(N(labPoints)).Append(" research points each, one per body, none at the start. Size x")
                  .Append(N(size)).Append(" (staff, power, build cost), upkeep ").Append(B(fee * labPoints / points)).Append(" a year\n");
            }
            double ppp;
            if (Plugin.PppEnabled.Value && Ppp.TryGet(id, out ppp) && ppp != 1.0)
                sb.Append(Bullet).Append("Purchasing power: build costs, upkeep and launch fees divided by ").Append(N(ppp)).Append('\n');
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
