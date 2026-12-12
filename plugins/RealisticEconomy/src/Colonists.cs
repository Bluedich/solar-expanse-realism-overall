// Colonist income: what the people living at a location pay the company that houses them.
//
// The game pays, once a day, for each company at each location (a body's surface or its orbit):
//   people housed x the location's multiplier (0 on Earth, 1 elsewhere) x Economic.humanDailyMoneyProduction
// (ObjectInfoData.CalculateMaintenanceCostAndIncome; "people housed" = min(people there, habitat places)). Vanilla is
// a flat $0.50 a person a day; MoneyScale made it a flat $1,000.
//
// Here the flat rate is replaced by two parts (the user's design):
//   - Tourism. The first people at a location are visitors paying for the experience, at TouristRatePerDay (NASA's
//     2019 price for a private stay on the ISS: $35,000 a night, the ride not included; the game charges the launch
//     separately). Only so many people can pay that: the money spent on tourism at one location levels off at
//     TourismMarketPerYear, so each extra person earns less than the one before:
//       tourism a year = M x (1 - exp(-N x rate x 365.25 / M))
//     (the same market shape as the service satellites, ServiceSats.cs).
//   - Residents. Every person pays ResidentRatePerDay: 2020 US rent, utilities, food and other consumables per person.
// So a person earns about $35,000 a day in a small outpost, and the average falls to the US figure in a large city.
// The location multiplier (0 on Earth) and the company's purchasing-power factor ([PPP]) still apply.
//
// C# 5 (see build.ps1).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;

namespace RealisticEconomy
{
    internal static class Colonists
    {
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<float> TouristRate, TourismMarket, ResidentRate;

        internal static void Bind(ConfigFile cfg)
        {
            Enabled = cfg.Bind("Colonists", "Enabled", true,
                "Colonist income follows the number of people at a location: very high for the first few (tourists), falling " +
                "towards US living costs in a large colony. false = MoneyScale x vanilla, a flat amount per person.");
            TouristRate = cfg.Bind("Colonists", "TouristRatePerDay", 35000f,
                "What the first person at a location pays a day, in dollars. NASA's 2019 price for a private stay on the ISS " +
                "was $35,000 a night, the ride not included (the game charges the launch separately).");
            TourismMarket = cfg.Bind("Colonists", "TourismMarketPerYear", 5000000000f,
                "Most that tourism can earn one company at one location a year, in dollars (the people rich enough to pay " +
                "are few). Each extra person earns less than the one before; at the defaults the bend is around 400 people. " +
                "0 = no limit: everyone pays TouristRatePerDay.");
            ResidentRate = cfg.Bind("Colonists", "ResidentRatePerDay", 35f,
                "What every person pays a day on top of tourism, in dollars: 2020 US rent, utilities, food and other " +
                "consumables per person (BLS Consumer Expenditure Survey: about $31k a year per household of 2.5 people). " +
                "This is what a person in a large colony earns.");
        }

        // Dollars a day that n people housed at one location pay, before the location multiplier and purchasing power.
        internal static double PerDay(double n)
        {
            if (n <= 0) return 0.0;
            double p = Math.Max(0.0, TouristRate.Value) * 365.25, m = TourismMarket.Value;
            double tourism = m > 0 ? m * (1.0 - Math.Exp(-n * p / m)) : n * p;
            return tourism / 365.25 + n * Math.Max(0.0, ResidentRate.Value);
        }

        internal static void LogSettings()
        {
            if (!Enabled.Value) { Plugin.Log.LogInfo("Colonist income: off (MoneyScale x vanilla, flat)."); return; }
            List<string> parts = new List<string>();
            foreach (double n in new[] { 1.0, 100.0, 1000.0, 10000.0, 100000.0, 1000000.0 })
                parts.Add(n.ToString("#,0", CultureInfo.InvariantCulture) + " people $" + Econ.FormatMoney(PerDay(n) / n));
            Plugin.Log.LogInfo("Colonist income: tourists $" + Econ.FormatMoney(TouristRate.Value) + " a day, tourism market $" +
                Econ.FormatMoney(TourismMarket.Value) + " a year per location, residents $" + Econ.FormatMoney(ResidentRate.Value) +
                " a day. Average per person a day: " + string.Join(", ", parts.ToArray()) + " (before purchasing power).");
        }
    }

    // Replaces the colonist income the game computed for one company at one location.
    [HarmonyPatch(typeof(Game.ObjectInfoDataScripts.ObjectInfoData), "CalculateMaintenanceCostAndIncome")]
    internal static class ColonistIncomePatch
    {
        private static bool failed;
        private static MethodInfo mPopulation;
        private static FieldInfo fCompany, fColonists;
        private static readonly Dictionary<string, string> logged = new Dictionary<string, string>();

        private static void Postfix(Game.ObjectInfoDataScripts.ObjectInfoData __instance, double days,
            ref ValueTuple<double, double, double, double, Game.ObjectInfoDataScripts.IncomeSummary> __result)
        {
            if (failed || __instance == null || !Colonists.Enabled.Value) return;
            try
            {
                if (mPopulation == null)
                {
                    mPopulation = AccessTools.Method(typeof(Game.ObjectInfoDataScripts.ObjectInfoData), "GetPopulationHabitats");
                    fCompany = AccessTools.Field(typeof(Game.ObjectInfoDataScripts.ObjectInfoData), "company");
                    fColonists = AccessTools.Field(typeof(Game.ObjectInfoDataScripts.IncomeSummary), "colonists");
                    if (mPopulation == null || fCompany == null || fColonists == null)
                        throw new MissingMemberException("GetPopulationHabitats, company or IncomeSummary.colonists not found");
                }
                Game.Info.ObjectInfo where = __instance.ObjectInfo;
                double mult = (object)where != null ? where.HumanDailyMoneyProductionMultiplier : 0.0;
                double income = 0.0, housed = 0.0;
                if (mult > 0 && days > 0)
                {
                    ValueTuple<long, long> ph = (ValueTuple<long, long>)mPopulation.Invoke(__instance, null);
                    housed = Math.Min(ph.Item1, ph.Item2);
                    Game.Company company = fCompany.GetValue(__instance) as Game.Company;
                    income = days * Colonists.PerDay(housed) * mult / Ppp.Factor(company);
                    Log(company, where, housed, mult, income / days);
                }
                object boxed = __result.Item5;
                fColonists.SetValue(boxed, income);
                __result.Item5 = (Game.ObjectInfoDataScripts.IncomeSummary)boxed;
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Colonist income failed; the game's flat rate applies until the game restarts: " + e);
            }
        }

        // One line per company and location whenever the number of people housed there changes.
        private static void Log(Game.Company company, Game.Info.ObjectInfo where, double housed, double mult, double perDay)
        {
            if (company == null || housed <= 0) return;
            string key = company.ID + "@" + where.TrueObjectName + "/" + where.objectTypes;
            string val = housed.ToString("0", CultureInfo.InvariantCulture);
            string old;
            if (logged.TryGetValue(key, out old) && old == val) return;
            logged[key] = val;
            Plugin.Log.LogInfo("Colonist income: " + company.ID + " at " + where.TrueObjectName + " (" + where.objectTypes + ", multiplier " +
                mult.ToString("0.##", CultureInfo.InvariantCulture) + "): " + val + " people housed earn $" + Econ.FormatMoney(perDay) +
                " a day ($" + Econ.FormatMoney(perDay / housed) + " each).");
        }
    }
}
