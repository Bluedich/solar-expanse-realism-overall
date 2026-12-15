// Realistic Economy - BepInEx 5 plugin for Solar Expanse.
//
// Goal: real-world prices and cost structure without breaking the game's balance.
//   - Physical goods (fuel, metal, chips, ...) cost what they cost in reality: set by the Teddit mod
//     this plugin's Teddit data (resources.yaml).
//   - Rockets cost what real rockets cost (config section [LaunchVehicles]); reusable rockets also pay a
//     per-flight refurbishment fee when they launch (the game has no per-flight cost otherwise).
//   - A launch thus costs thousands of times its vanilla price per tonne (x = MoneyScale = 2000 was the
//     Sparrow's factor at $40M; it is $75M now and x stayed), so every other money amount is multiplied
//     by the same x to keep vanilla's balance:
//
//   x applied to                          how
//   ------------------------------------  ------------------------------------------------------------
//   contract money rewards                transpiler at payout + in the two contract UIs (the stored
//                                         value is an int and would overflow)
//   starting money (incl. World Govt)     new games only (start save edited before it loads); a company with
//                                         funding starts with one month of it instead ([Funding] StartingMoneyMonths)
//   facility / ship / rocket upkeep       maintenanceCostPerDay fields
//   fixed costs                           EconomySystem.constCostsPerMonth
//   (research has its own amount in real dollars per company, with a speed factor and laboratory sizes:
//    Research.cs, [Research]; companies not listed pay [General] ResearchCostPerMonth)
//   (the played company's money costs are divided by its purchasing-power factor: [PPP]; reference data and
//    the decisions behind funding, purchasing power and research: BUDGETS.md)
//   (colonist income follows the number of people at a location instead: Colonists.cs, [Colonists])
//   (satellites use real prices and incomes instead: communication satellites at Starlink prices
//    (Econ.ApplyCommSat, [CommSats]); observation, navigation and data-centre satellites and their markets
//    (ServiceSats.cs, [ObservationSats], [NavigationSats], [DataCenters], [SatelliteMarkets]))
//   (probes and space telescopes cost a real $500M programme: [Facilities] BuildTotals)
//   (funding is in real dollars too: a yearly budget per company that follows a schedule by date, [Funding])
//   overdraft limit                       MoneyController.maxDebit
//   (price of a person: the cost of recruiting one, [General] HumanPrice)
//   building facilities / ships / parts   total cost = x times the vanilla cost (vanilla materials at
//                                         vanilla prices); the materials are now paid at real prices and
//                                         the rest is a money cost (labour, equipment, overheads)
//
// Values are re-applied every few seconds (absolute targets, so re-applying is harmless), always after
// Teddit, which re-applies its YAML on every game load. Written for C# 5 (.NET Framework csc.exe).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace RealisticEconomy
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "local.solarexpanse.realisticeconomy";
        public const string Name = "Realistic Economy";
        public const string Version = "1.0.0";

        internal static ManualLogSource Log;
        internal static ConfigFile Cfg;
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<float> MoneyScale;
        internal static ConfigEntry<float> BuildCostScale;
        internal static ConfigEntry<float> VehicleBuildCostScale;
        internal static ConfigEntry<bool> FeesFollowBuildCost;
        internal static ConfigEntry<float> HumanPrice;
        internal static ConfigEntry<bool> ScaleMoneyOfNextLoadedSave;
        internal static ConfigEntry<bool> LogLaunchFees;
        internal static ConfigEntry<bool> CommSatEnabled;
        internal static ConfigEntry<float> CommSatBuildCost, CommSatUpkeep, CommSatIncome, CommSatMarket;
        internal static ConfigEntry<int> CommSatCapacity;
        internal static ConfigEntry<bool> FundingEnabled;
        internal static ConfigEntry<float> FundingScale, FundingStartMonths;
        internal static ConfigEntry<float> ResearchCostPerMonth;
        internal static ConfigEntry<bool> PppEnabled;
        internal static ConfigEntry<string> PppFactors, BuildTotals;
        internal static ConfigEntry<bool> ResearchEnabled, RemoveStartingLabs;
        internal static ConfigEntry<string> ResearchCost, ResearchEfficiency, ResearchReference, LabPoints;
        internal static ConfigEntry<float> ResearchReferencePoints;

        // id -> (build cost or NaN for automatic, per-flight fee)
        internal static readonly Dictionary<string, double[]> LvCosts = new Dictionary<string, double[]>(StringComparer.OrdinalIgnoreCase);

        // Defaults in real dollars. buildCost = TOTAL hardware cost (materials at market price + money).
        // Reusable rockets also pay perFlightFee on every launch (refurbishment, expended parts, operations).
        private static readonly string[][] DefaultLvCosts =
        {
            new[] { "id_Rocket_RocketType1", "75000000, 0",
                "Sparrow, expendable medium, priced as a Western rocket next to the Hawk (Atlas V 401 ~$110M for the " +
                "old contractors; Soyuz-2 at $35-80M is what Roscosmos pays after its own discounts, not the base). " +
                "Each launch: + 280 t of fuel ($112k). ~$7.5M per tonne." },
            new[] { "id_Rocket_RocketType7", "150000000, 0",
                "Hawk, expendable heavy (Atlas V 551 ~$150M, Delta IV Heavy ~$350M). ~$6M per tonne." },
            new[] { "id_Rocket_RocketType3", "50000000, 15000000",
                "Falcon, reusable (Falcon 9: ~$50M to build; ~$15M per reflight for a new upper stage, refurbishment and " +
                "recovery). Reused: ~$0.76M per tonne, ~10x cheaper than Sparrow." },
            new[] { "id_Rocket_RocketType4", "90000000, 18000000",
                "Eagle, reusable super-heavy booster (Super Heavy). One launch is one Starship launch: 300 t (a Stratos with 150 t of " +
                "cargo) for an $18M fee + $1.8M of propellant, ~$132k per tonne of cargo. A fully fuelled Stratos takes about nine " +
                "launches (the ship plus eight tanker flights), ~$178M. AI companies pay one fee for the whole campaign." },
            new[] { "id_Rocket_ForCycleMision", "90000000, 0",
                "Hidden Eagle twin, unused by the game. Never built; no fee." },
            new[] { "id_Rocket_RocketType5", "auto, 0", "Al-Ice (small). auto = MoneyScale x vanilla build cost." },
            new[] { "id_Rocket_RocketType6", "auto, 0", "Al-Ice (heavy). auto = MoneyScale x vanilla build cost." },
            new[] { "lv_nuke_small", "auto, 18400000",
                "Pelican (speculative nuclear). Fee sized so its cost per tonne keeps its vanilla ratio to a full Stratos on " +
                "Eagle with one fee, as AI companies still fly it (~$23k/t)." },
            new[] { "lv_nuke_mid", "auto, 29500000",
                "Magpie (speculative nuclear). Same rule (~$11k/t)." },
            new[] { "lv_nuke_large", "auto, 92000000",
                "Teratorn (speculative nuclear). Same rule (~$6.9k/t)." },
            new[] { "lv_chemadvanced", "auto, 10000000",
                "Condor (advanced chemical, 1,500 t at 20 t/t). $12M fuel + $10M fee = ~$14.7k per tonne: a full Stratos in one " +
                "launch, where Eagle needs nine." },
        };

        private void Awake()
        {
            Log = Logger;
            Cfg = Config;

            Enabled = Config.Bind("General", "Enabled", true,
                "Turn the plugin on or off (restart the game after changing). Saves made with it on expect it on.");
            MoneyScale = Config.Bind("General", "MoneyScale", 2000f,
                "x: how many times more a launch costs than in vanilla (set when the Sparrow cost $40M, ~2000x vanilla per tonne; kept at 2000 now that it costs $75M). " +
                "Every other money amount (contract rewards, upkeep, fixed costs, overdraft limit, build costs, the World " +
                "Government's starting money) is multiplied by this so the game stays as hard as vanilla. Set in real " +
                "dollars instead: research ([Research]), funding and the funded companies' starting money ([Funding]), " +
                "satellites ([CommSats], [ObservationSats], [NavigationSats], [DataCenters]), colonist income ([Colonists]), " +
                "the price of a person (HumanPrice) and probes and telescopes. " +
                "Resource prices are real-world values set by this plugin's Teddit data (resources.yaml).");
            BuildCostScale = Config.Bind("General", "BuildCostScale", 1f,
                "Share of MoneyScale applied to facility/spacecraft/part build costs: total = (1 + (MoneyScale - 1) x this) x " +
                "vanilla cost. Materials are paid at market price and the rest is money. 0 = vanilla total.");
            VehicleBuildCostScale = Config.Bind("General", "VehicleBuildCostScale", 4f,
                "Multiplies the TOTAL build cost of every launch vehicle and spacecraft (the [LaunchVehicles] prices and the " +
                "MoneyScale x vanilla totals). The money part is set so that materials + money reach it; Realistic Spacecraft " +
                "multiplies the materials themselves ([Production] BuildMaterialScale). The prices below are what a " +
                "company pays once research and company bonuses have divided this back out (Realistic Spacecraft, " +
                "[Production]: Improved Stack Assembly halves it, Solex halves it again). Per-flight fees follow it too " +
                "(FeesFollowBuildCost). " +
                "1 = the listed prices for everyone.");
            FeesFollowBuildCost = Config.Bind("General", "FeesFollowBuildCost", true,
                "Per-flight fees follow the build cost rules: multiplied by VehicleBuildCostScale, then reduced by the " +
                "company's build-cost bonuses for that rocket (research such as Improved Stack Assembly and Improved Reusable " +
                "Rockets, and Realistic Spacecraft's company bonus). false = the fees listed in [LaunchVehicles] for everyone.");
            HumanPrice = Config.Bind("General", "HumanPrice", 5000f,
                "Market price of one person (crew or colonist), in dollars: the cost of recruiting them (advertising, " +
                "selection, hiring; an average US hire cost about $4,700 in 2022). Training and transport are paid " +
                "elsewhere. 0 = MoneyScale x vanilla ($400,000).");
            ScaleMoneyOfNextLoadedSave = Config.Bind("General", "ScaleMoneyOfNextLoadedSave", true,
                "One-shot: multiply the player's money by MoneyScale the next time a SAVE is loaded, then switch back off. " +
                "On by default so the first old save you load after installing is converted (otherwise its vanilla money " +
                "meets scaled costs and goes bankrupt). New games are scaled automatically and never trigger this. " +
                "Set it to true again before loading another save that was started before this plugin was installed.");
            ResearchCostPerMonth = Config.Bind("General", "ResearchCostPerMonth", 80000000f,
                "What running research costs per 30-day month, in dollars, whatever is being researched ($80M a month is " +
                "about $1B a year). Charged only while a research is in progress; the difficulty's upkeep multiplier " +
                "applies on top. 0 = MoneyScale x vanilla ($600,000 a day, $18M a month).");
            LogLaunchFees = Config.Bind("General", "LogLaunchFees", true, "Write a log line whenever a per-flight fee is charged.");

            // Communication satellites at real prices. One satellite unit = one Falcon 9 load of Starlink satellites
            // (about 24 V2 Mini). One human resource is one person.
            CommSatEnabled = Config.Bind("CommSats", "Enabled", true,
                "Price communication satellites like Starlink, in real dollars, instead of MoneyScale x vanilla. Applies to " +
                "the satellite facility (build_commsat_orbit) and the cargo module that deploys it (module_commsat).");
            CommSatBuildCost = Config.Bind("CommSats", "BuildCost", 25000000f,
                "TOTAL build cost of one unit (materials at market price + money). About 24 satellites at about $1M each. " +
                "The launch is paid separately, as for any cargo.");
            CommSatCapacity = Config.Bind("CommSats", "Capacity", 25000,
                "People (human resources) one unit can serve. Starlink had about 1,000 subscribers per satellite in orbit " +
                "in 2025, so 24 satellites serve about 25,000. Vanilla: 100.");
            CommSatIncome = Config.Bind("CommSats", "IncomePerHumanPerMonth", 100f,
                "Monthly income per person served (a subscriber pays about $100 a month, all revenue included).");
            CommSatMarket = Config.Bind("CommSats", "MarketSize", 50000000f,
                "People one company can serve around one body at the full price (50 million subscribers: half the " +
                "analysts' 100 million, the user's decision, so the constellation earns half as much at most). " +
                "Beyond it each extra subscriber pays less, and income stops growing at 5x this size " +
                "(2.5x the income).");
            CommSatUpkeep = Config.Bind("CommSats", "UpkeepPerDay", 40000f,
                "Upkeep of one unit per day ($14.6M a year): replacing the satellites and their launch every 5 years " +
                "(about $8M a year) plus ground stations, network and support (about $6.6M a year).");

            // Earth-observation and navigation satellites, orbital data centres (ServiceSats.cs).
            ServiceSats.Bind(Config);

            foreach (string[] d in DefaultLvCosts)
            {
                ConfigEntry<string> e = Config.Bind("LaunchVehicles", d[0], d[1],
                    d[2] + "  Format: buildCost, perFlightFee (dollars). buildCost = TOTAL build cost (materials at market " +
                    "price + money) before VehicleBuildCostScale; 'auto' = MoneyScale x vanilla build cost. The fee is charged on " +
                    "every launch of a reusable rocket.");
                double[] v = ParseLv(d[0], e.Value);
                if (v != null) LvCosts[d[0]] = v;
            }

            BuildTotals = Config.Bind("Facilities", "BuildTotals",
                "module_space_probe: 500000000, module_ground_probe: 500000000, build_space_telescope: 500000000, " +
                "module_hubel_telescope: 500000000",
                "TOTAL build cost (materials at market price + money) of the facilities and modules listed, in dollars, " +
                "instead of MoneyScale x vanilla. Format: id: dollars, id: dollars, ... A planetary probe or a space " +
                "telescope is a $500M programme (Discovery-class missions are capped near $500M; MoneyScale x vanilla " +
                "gave $9.5M for a probe and $62M for a telescope).");
            Econ.ParseBuildTotals(BuildTotals.Value);

            PppEnabled = Config.Bind("PPP", "Enabled", true,
                "Purchasing power: the player's company pays every money cost divided by its factor below (the money part " +
                "of build costs, upkeep, per-flight fees). Not reduced: the research fee ([Research] CostPerYear is already " +
                "in international dollars) and materials, fuel and people bought on the market. Contract rewards and the " +
                "income of satellites, data centres and colonists are divided by the same factor (a company works for its " +
                "own country first, at home prices). Funding and market sales are not changed.");
            PppFactors = Config.Bind("PPP", "Factors", "Roscosmos: 1.75, CNSA: 1.35, ESA: 1.1",
                "company id: factor, ... Half the effect of the economy-wide 2020 purchasing-power factors (Russia 2.5, " +
                "China 1.7, euro area 1.2): the midpoint between 1 and the factor, because wages follow purchasing power " +
                "but imported electronics and materials follow market rates. Companies not listed: 1.");
            Ppp.Parse(PppFactors.Value);

            ResearchEnabled = Config.Bind("Research", "Enabled", true,
                "Per-company research: cost, speed and laboratory size, all derived from CostPerYear and Efficiency below. " +
                "false = one fee for everyone ([General] ResearchCostPerMonth), vanilla speed and laboratories.");
            ResearchCost = Config.Bind("Research", "CostPerYear", "NASA: 5.7, Roscosmos: 2.25, CNSA: 2.1, ESA: 1.7, Solex: 0.95",
                "company: billions of international dollars a year, ... What running research costs the company (its real " +
                "R&D budget), charged daily while a research is in progress. Not divided by the purchasing-power factor. " +
                "[Funding] includes the same amount. Companies not listed pay [General] ResearchCostPerMonth.");
            ResearchEfficiency = Config.Bind("Research", "Efficiency", "NASA: 1, Solex: 5, CNSA: 1.1, ESA: 0.85, Roscosmos: 0.5",
                "company: research output per dollar, ... Only the ratios matter. With CostPerYear it gives everything " +
                "else, relative to ReferenceCompany: research speed = (cost x efficiency) / the reference's, and the " +
                "size of a laboratory (staff, power, build cost, materials) = the reference's efficiency / the " +
                "company's. A company missing here or in CostPerYear has the game's speed and laboratory.");
            ResearchReference = Config.Bind("Research", "ReferenceCompany", "Solex",
                "The company that researches at the game's own speed (ReferencePointsPerHour) and whose laboratory has " +
                "the game's own size (18 staff). Every other company's speed and laboratory size are relative to it.");
            LabPoints = Config.Bind("Research", "LabPoints", "build_lab: 3, module_station_lab: 1",
                "facility id: research points an hour it adds, ... The facilities that count as laboratories. Used for their " +
                "upkeep: a laboratory costs what the same points cost in the company's own research, " +
                "CostPerYear x points / (ReferencePointsPerHour x its research speed). Not divided by the purchasing-power " +
                "factor, like the research fee. The points themselves are the game's (Teddit can change them).");
            ResearchReferencePoints = Config.Bind("Research", "ReferencePointsPerHour", 57f,
                "The game's research speed at the start, in points an hour, without laboratories (measured from saves). " +
                "The reference company's own research; another company's is this x its research speed.");
            RemoveStartingLabs = Config.Bind("Research", "RemoveStartingLabs", true,
                "New games: remove the laboratories companies start with (only ESA has one), so the first laboratory is an " +
                "investment for everyone.");
            ResearchRules.ParseMap("[Research] CostPerYear", ResearchCost.Value, ResearchRules.CostPerYear, 1e9, true);
            ResearchRules.ParseMap("[Research] Efficiency", ResearchEfficiency.Value, ResearchRules.Efficiency, 1.0, true);
            ResearchRules.ParseMap("[Research] LabPoints", LabPoints.Value, ResearchRules.LabPoints, 1.0, false);

            FundingEnabled = Config.Bind("Funding", "Enabled", true,
                "Pay the player's company a yearly budget, a little every day. It appears as 'Funding' in the monthly balance. " +
                "AI companies are not funded (the game gives them infinite money).");
            FundingScale = Config.Bind("Funding", "Scale", 1f,
                "Multiplies every funding amount. 1 = the real budgets below; lower it if funding makes the game too easy.");
            FundingStartMonths = Config.Bind("Funding", "StartingMoneyMonths", 1f,
                "New games: a company with a funding schedule below starts with this many months of its yearly funding " +
                "(1 = one twelfth) instead of MoneyScale x its vanilla starting money. The World Government and the " +
                "Debug Agency are not affected. 0 = MoneyScale x vanilla for everyone.");
            foreach (string[] d in Funding.Defaults)
            {
                ConfigEntry<string> e = Config.Bind("Funding", d[0], d[1],
                    d[2] + "  Format: year: billions of dollars a year, ... The amount changes linearly between two years " +
                    "and stays flat before the first and after the last. Empty = no funding.");
                Funding.Parse(d[0], e.Value);
            }

            Colonists.Bind(Config);
            Production.Bind(Config);
            CompanyScreen.Bind(Config);
            WorldMarket.Bind(Config);

            if (!Enabled.Value)
            {
                Log.LogInfo(Name + " " + Version + " is disabled in its config.");
                return;
            }
            if (MoneyScale.Value < 1f) Log.LogWarning("MoneyScale < 1 makes everything cheaper; using it anyway.");

            Harmony h = new Harmony(Guid);
            Type[] patches = { typeof(ApplyPatch), typeof(NewGameMoneyPatch), typeof(LaunchFeePatch),
                               typeof(RewardPayoutPatch), typeof(RewardWindowPatch), typeof(RewardPopupPatch),
                               typeof(NegativeNumberFormatPatch), typeof(BuildCostTextPatch), typeof(UpkeepLogPatch),
                               typeof(CommSatLoadPatch), typeof(FundingIncomePatch), typeof(FundingBalancePatch),
                               typeof(FundingTooltipPatch), typeof(OfferPriceTextPatch),
                               typeof(LaunchFeeTooltipPatch), typeof(LaunchFeePlannerPatch), typeof(ResearchSpeedPatch),
                               typeof(CompanyScreenPatch), typeof(WorldMarketOffersPatch), typeof(WorldMarketPricePatch),
                               typeof(OfferAmountTextPatch), typeof(ServiceSatIncomePatch), typeof(SatelliteDescriptionPatch), typeof(SatelliteStatsPatch),
                               typeof(CommSatRelayIncomePatch), typeof(ColonistIncomePatch) };
            List<Type> all = new List<Type>(patches);
            all.AddRange(BuildRules.PatchTypes());
            foreach (Type p in all)
            {
                try { h.PatchAll(p); }
                catch (Exception e) { Log.LogError("Patch " + p.Name + " failed (that part of the economy stays vanilla): " + e); }
            }
            BuildRules.LogApplied();
            try { SolarExpanseShared.LeaveFix.Apply(h, Log); } catch (Exception e) { Log.LogError("Leave fix failed: " + e); }
            Log.LogInfo(Name + " " + Version + " loaded, MoneyScale = " + MoneyScale.Value.ToString(CultureInfo.InvariantCulture) +
                ", VehicleBuildCostScale = " + VehicleBuildCostScale.Value.ToString(CultureInfo.InvariantCulture) +
                ", PPP " + (PppEnabled.Value ? PppFactors.Value : "off"));
            ServiceSats.LogSettings();
            Colonists.LogSettings();
        }

        private static double[] ParseLv(string id, string s)
        {
            try
            {
                string[] parts = s.Split(',');
                double build = parts[0].Trim().Equals("auto", StringComparison.OrdinalIgnoreCase)
                    ? double.NaN : double.Parse(parts[0].Trim(), CultureInfo.InvariantCulture);
                double fee = parts.Length > 1 ? double.Parse(parts[1].Trim(), CultureInfo.InvariantCulture) : 0;
                return new[] { build, fee };
            }
            catch (Exception)
            {
                Log.LogError("Bad [LaunchVehicles] value for " + id + ": '" + s + "' (expected: buildCost, fee). Using automatic cost.");
                return null;
            }
        }
    }

    internal sealed class RefEq : IEqualityComparer<object>
    {
        public static readonly RefEq I = new RefEq();
        public new bool Equals(object a, object b) { return ReferenceEquals(a, b); }
        public int GetHashCode(object o) { return RuntimeHelpers.GetHashCode(o); }
    }

    // ------------------------------------------------------------------------------------------
    // Field scaling, idempotent: a field is only (re)scaled when its value is no longer the one we
    // last wrote, i.e. on first sight or after something (Teddit, a reload) reset it.
    // ------------------------------------------------------------------------------------------
    internal static class Econ
    {
        internal static double X { get { return Plugin.MoneyScale.Value; } }
        private const double SentinelMaterials = 1e10; // placeholder "unbuildable" entries use absurd amounts

        private static readonly Dictionary<object, Dictionary<string, double>> lastSet =
            new Dictionary<object, Dictionary<string, double>>(RefEq.I);
        private static readonly Dictionary<object, Dictionary<string, double>> origSet =
            new Dictionary<object, Dictionary<string, double>>(RefEq.I);
        private static readonly Dictionary<object, double> curveSig = new Dictionary<object, double>(RefEq.I);

        // id -> total build cost in dollars ([Facilities] BuildTotals)
        private static readonly Dictionary<string, double> buildTotals = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        internal static void ParseBuildTotals(string s)
        {
            buildTotals.Clear();
            foreach (string part in (s ?? "").Split(','))
            {
                if (part.Trim().Length == 0) continue;
                string[] kv = part.Split(':');
                double v;
                if (kv.Length == 2 && double.TryParse(kv[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v >= 0)
                    buildTotals[kv[0].Trim()] = v;
                else Plugin.Log.LogError("Bad [Facilities] BuildTotals entry '" + part.Trim() + "' (expected id: dollars).");
            }
        }

        // The player's purchasing-power factor for this pass (1 = none). Money costs are divided by it.
        private static double ppp = 1.0;
        private static double loggedPpp = -1.0;
        // The player's laboratory size for this pass (1 = the reference size).
        private static double labSize = 1.0;
        private static string loggedResearch;
        private static readonly HashSet<string> warned = new HashSet<string>();

        private static StringBuilder report;
        private static bool reportStarted;
        private static int changes;

        // reflection handles
        private static Type tFacility, tShip, tComponent, tLv, tEconomic, tEconomySystem, tMoney, tRes, tPrice, tPriceOne, tHull, tCommSat;
        private static FieldInfo fFacPrice, fFacMaint, fFacCommSat, fCommSatCurve, fFacWorkers, fFacEnergy;
        private static FieldInfo fShipPrice, fShipMaint, fShipHull, fHullPrice;
        private static FieldInfo fCompPrice;
        private static FieldInfo fLvPrice, fLvMaint;
        private static FieldInfo fResearchCost, fHumanIncome, fConstCosts, fMaxDebit, fCurrentMoney, fMoneyCompany;
        private static FieldInfo fResBase, fResType;
        private static FieldInfo fPriceList, fPriceMoney, fOneAmount;
        private static PropertyInfo pOneRes, pId;
        private static bool resolved, resolvedOk;

        private static Type T(string name)
        {
            Type t = AccessTools.TypeByName(name);
            if (t == null) Plugin.Log.LogError("Type not found: " + name);
            return t;
        }

        private static FieldInfo F(Type t, string name)
        {
            if (t == null) return null;
            FieldInfo f = AccessTools.Field(t, name);
            if (f == null) Plugin.Log.LogError("Field not found: " + t.FullName + "." + name);
            return f;
        }

        private static bool Resolve()
        {
            if (resolved) return resolvedOk;
            resolved = true;
            tFacility = T("Data.ScriptableObject.FacilityBaseDescriptor");
            tShip = T("Data.ScriptableObject.SpacecraftType");
            tComponent = T("Game.ObjectInfoDataScripts.SpaceComponent");
            tLv = T("Data.ScriptableObject.LaunchVehicleType");
            tEconomic = T("Economic");
            tEconomySystem = T("Manager.EconomySystem");
            tMoney = T("Game.CompanyScripts.MoneyController");
            tRes = T("ScriptableObjectScripts.ResourceDefinition");
            tPrice = T("Game.UI.Windows.Elements.SpaceCraftConstructElements.ResourcePrice");
            tPriceOne = T("Game.UI.Windows.Elements.SpaceCraftConstructElements.ResourcePriceOne");
            tHull = T("Game.ObjectInfoDataScripts.Hull");
            tCommSat = T("Data.ScriptableObject.FacilityBaseDescriptor+CCommSatConfig");

            fFacPrice = F(tFacility, "price"); fFacMaint = F(tFacility, "maintenanceCostPerDay");
            fFacWorkers = F(tFacility, "needWorkersToWork"); fFacEnergy = F(tFacility, "energyConsumption");
            fFacCommSat = F(tFacility, "commSatConfig"); fCommSatCurve = F(tCommSat, "monthlyIncomePerCapita");
            fShipPrice = F(tShip, "priceBase"); fShipMaint = F(tShip, "maintenanceCostPerDay"); fShipHull = F(tShip, "hull");
            fHullPrice = F(tHull, "priceBase");
            fCompPrice = F(tComponent, "buildCost");
            fLvPrice = F(tLv, "priceBase"); fLvMaint = F(tLv, "maintenanceCostPerDay");
            fResearchCost = F(tEconomic, "researchCostPerDay"); fHumanIncome = F(tEconomic, "humanDailyMoneyProduction");
            fConstCosts = F(tEconomySystem, "constCostsPerMonth");
            fMaxDebit = F(tMoney, "maxDebit"); fCurrentMoney = F(tMoney, "currentMoney"); fMoneyCompany = F(tMoney, "_company");
            fResBase = F(tRes, "marketClearingPriceBase"); fResType = F(tRes, "resourceType");
            fPriceList = F(tPrice, "listResources"); fPriceMoney = F(tPrice, "buildCost"); fOneAmount = F(tPriceOne, "price");
            pOneRes = tPriceOne != null ? AccessTools.Property(tPriceOne, "ResourceDefinition") : null;
            Type tId = T("Data.ScriptableObject.MyIDScriptableObject");
            pId = tId != null ? AccessTools.Property(tId, "ID") : null;

            resolvedOk = fPriceMoney != null && fPriceList != null && fOneAmount != null && pOneRes != null && fResBase != null;
            if (!resolvedOk) Plugin.Log.LogError("Core price fields missing; build costs will not be changed.");
            return resolvedOk;
        }

        internal static string IdOf(object o)
        {
            if (o == null) return "null";
            try { if (pId != null && pId.DeclaringType.IsInstanceOfType(o)) return (string)pId.GetValue(o, null); }
            catch { }
            UnityEngine.Object u = o as UnityEngine.Object;
            return u != null ? u.name : o.GetType().Name;
        }

        private static bool Same(double a, double b) { return Math.Abs(a - b) <= 1e-6 * Math.Max(1.0, Math.Abs(b)); }

        private static double ToD(object v)
        {
            if (v == null) return 0;
            return Convert.ToDouble(v, CultureInfo.InvariantCulture);
        }

        // Sets owner.f = target(original) unless the field still holds the value we last wrote.
        private static void Scale(object owner, FieldInfo f, Func<double, double> target, string label)
        {
            if (owner == null || f == null) return;
            double cur = ToD(f.GetValue(owner));
            Dictionary<string, double> d;
            if (!lastSet.TryGetValue(owner, out d))
            {
                d = new Dictionary<string, double>();
                lastSet[owner] = d;
            }
            Dictionary<string, double> o;
            if (!origSet.TryGetValue(owner, out o))
            {
                o = new Dictionary<string, double>();
                origSet[owner] = o;
            }
            // Still the value we wrote: the original is known, and only a changed target (another purchasing-power
            // factor) needs a new write. Anything else is a fresh original (first sight, Teddit, a reload).
            double last, orig;
            bool known = d.TryGetValue(f.Name, out last) && Same(cur, last) && o.TryGetValue(f.Name, out orig);
            if (!known)
            {
                if (double.IsInfinity(cur) || double.IsNaN(cur)) { d[f.Name] = cur; o.Remove(f.Name); return; }
                orig = cur;
                o[f.Name] = orig;
            }
            else orig = o[f.Name];

            double v = target(orig);
            if (known && Same(v, cur)) return;
            object boxed;
            if (f.FieldType == typeof(float)) boxed = (float)v;
            else if (f.FieldType == typeof(int)) boxed = (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, Math.Round(v)));
            else if (f.FieldType == typeof(long)) boxed = (long)Math.Round(v);
            else boxed = v;
            f.SetValue(owner, boxed);
            d[f.Name] = ToD(f.GetValue(owner));
            if (!Same(cur, d[f.Name]))
            {
                changes++;
                Report(label + "." + f.Name + ": " + Fmt(cur) + " -> " + Fmt(d[f.Name]));
            }
        }

        private static void ScaleBy(object owner, FieldInfo f, string label)
        {
            double x = X;
            Scale(owner, f, delegate (double v) { return v * x; }, label);
        }

        // A money cost: x MoneyScale, then divided by the player's purchasing-power factor.
        private static void ScaleCost(object owner, FieldInfo f, string label)
        {
            double x = X / ppp;
            Scale(owner, f, delegate (double v) { return v * x; }, label);
        }

        internal static double MaterialsValue(object price)
        {
            double sum = 0;
            IList list = fPriceList.GetValue(price) as IList;
            if (list == null) return 0;
            foreach (object one in list)
            {
                if (one == null) continue;
                object res = null;
                try { res = pOneRes.GetValue(one, null); } catch { }
                if (res == null) continue;
                string type = fResType != null ? Convert.ToString(fResType.GetValue(res)) : "";
                if (type == "Human" || type == "Energy") continue; // not materials
                double basePrice = ToD(fResBase.GetValue(res));
                double orig;
                Dictionary<string, double> d;
                // if we scaled this resource's price (humans), use its original value
                if (lastSet.TryGetValue(res, out d) && d.TryGetValue("marketClearingPriceBase", out orig) && X != 0) basePrice = orig / X;
                sum += ToD(fOneAmount.GetValue(one)) * basePrice;
            }
            return sum;
        }

        // ---- per-flight fee of a reusable rocket, for one company ----
        // The listed fee, then (FeesFollowBuildCost) the same rules as the build cost: x VehicleBuildCostScale and
        // x the company's build-cost factor for that rocket (research and company bonuses). Used by the charge at
        // launch and by the UI.
        private static FieldInfo fLvReuse;

        internal static double LaunchFee(object lvType, Game.Company company)
        {
            if (lvType == null) return 0;
            double[] cfg;
            if (!Plugin.LvCosts.TryGetValue(IdOf(lvType), out cfg) || cfg[1] <= 0) return 0;
            if (fLvReuse == null) fLvReuse = AccessTools.Field(typeof(Data.ScriptableObject.LaunchVehicleType), "reusability");
            if (fLvReuse != null && Convert.ToSingle(fLvReuse.GetValue(lvType)) <= 0f) return 0; // expendable: cost is in its build price
            double fee = cfg[1];
            if (!Plugin.FeesFollowBuildCost.Value) return fee / Ppp.Factor(company);
            fee *= VehicleFactor;
            Data.ScriptableObject.MyIDScriptableObject so = lvType as Data.ScriptableObject.MyIDScriptableObject;
            if (company != null && company.BonusController != null && so != null)
                fee *= company.BonusController.GetBonus(ScriptableObjectScripts.EBonus.BuildCost, so, null);
            return Math.Max(0.0, fee / Ppp.Factor(company));
        }

        // ---- build costs: total = TotalFactor x vanilla cost; money = total - materials at current prices ----

        private static double TotalFactor { get { return 1.0 + Math.Max(0.0, (X - 1.0) * Plugin.BuildCostScale.Value); } }
        // Launch vehicles and spacecraft only: their total is multiplied once more (see VehicleBuildCostScale).
        private static double VehicleFactor { get { return Math.Max(0.0, Plugin.VehicleBuildCostScale.Value); } }
        private static readonly Dictionary<object, double> origMoney = new Dictionary<object, double>(RefEq.I);
        private static readonly Dictionary<object, double> vanillaCache = new Dictionary<object, double>(RefEq.I);
        private static MethodInfo mHullParts;
        private static FieldInfo fPartComp, fPartCount;

        private static string ResId(object res)
        {
            try
            {
                PropertyInfo p = res.GetType().GetProperty("ID");
                if (p != null) return Convert.ToString(p.GetValue(res, null));
            }
            catch { }
            UnityEngine.Object u = res as UnityEngine.Object;
            return u != null ? u.name : null;
        }

        private static double OrigMoney(object price)
        {
            double v;
            if (!origMoney.TryGetValue(price, out v)) { v = ToD(fPriceMoney.GetValue(price)); origMoney[price] = v; }
            return v;
        }

        // Value of a recipe at VANILLA prices plus its vanilla money cost; cached at first sight (before any edits).
        private static double VanillaValueOf(object price)
        {
            double v;
            if (vanillaCache.TryGetValue(price, out v)) return v;
            v = OrigMoney(price);
            IList list = fPriceList.GetValue(price) as IList;
            if (list != null)
                foreach (object one in list)
                {
                    if (one == null) continue;
                    object res = null;
                    try { res = pOneRes.GetValue(one, null); } catch { }
                    double vp;
                    string rid = res != null ? ResId(res) : null;
                    if (rid != null && Vanilla.Prices.TryGetValue(rid, out vp) && rid != "id_resource_human" && rid != "id_resource_energy")
                        v += ToD(fOneAmount.GetValue(one)) * vp;
                }
            vanillaCache[price] = v;
            return v;
        }

        private static double VanillaValue(string id, object price)
        {
            double v;
            if (id != null && Vanilla.BuildValues.TryGetValue(id, out v)) return v;
            return price != null ? VanillaValueOf(price) : 0;
        }

        private static void SetMoney(object price, double money, string label)
        {
            if (price == null) return;
            double cur = ToD(fPriceMoney.GetValue(price));
            if (Same(cur, money)) return;
            fPriceMoney.SetValue(price, money);
            changes++;
            Report(label + ": money " + Fmt(cur) + " -> " + Fmt(money));
        }

        // Sets the money part so that materials (at current prices) + money = total.
        private static void BuildToTotal(object price, double total, string label)
        {
            if (price == null) return;
            OrigMoney(price);
            double mats = MaterialsValue(price);
            if (mats > SentinelMaterials || total > SentinelMaterials * TotalFactor)
            {
                if (warned.Add(label)) Report(label + ": looks like a placeholder; build cost left alone.");
                return;
            }
            if (mats > total && warned.Add(label + "#over"))
                Report(label + ": materials alone (" + Fmt(mats) + ") exceed the target total (" + Fmt(total) + "); no money cost added.");
            SetMoney(price, Math.Max(0.0, total - mats) / ppp, label);
        }

        // Completed hull designs: price = parts + hull base. Put the money on the hull base so the whole ship
        // totals TotalFactor x its vanilla cost.
        private static void BuildHullShip(string shipId, object hull, string label)
        {
            object hullPrice = fHullPrice.GetValue(hull);
            if (hullPrice == null) return;
            if (mHullParts == null)
            {
                mHullParts = AccessTools.Method(hull.GetType(), "get_AllSpaceComponentCount");
                Type tCount = AccessTools.TypeByName("Game.ObjectInfoDataScripts.SpaceComponentCount");
                fPartComp = AccessTools.Field(tCount, "spaceComponent");
                fPartCount = AccessTools.Field(tCount, "count");
            }
            double parts = 0, partsMoney = 0, partsVanilla = 0;
            IEnumerable list = mHullParts != null ? mHullParts.Invoke(hull, null) as IEnumerable : null;
            if (list != null)
                foreach (object pc in list)
                {
                    object comp = fPartComp.GetValue(pc);
                    if (comp == null) continue;
                    double n = Convert.ToDouble(fPartCount.GetValue(pc));
                    object cp = fCompPrice.GetValue(comp);
                    if (cp == null) continue;
                    parts += n * MaterialsValue(cp);
                    partsMoney += n * ToD(fPriceMoney.GetValue(cp)); // already divided by the purchasing-power factor
                    partsVanilla += n * VanillaValueOf(cp);
                }
            double vanilla;
            if (!Vanilla.BuildValues.TryGetValue(shipId, out vanilla)) vanilla = VanillaValueOf(hullPrice) + partsVanilla;
            double total = TotalFactor * vanilla * VehicleFactor;
            double mats = MaterialsValue(hullPrice);
            if (vanilla > SentinelMaterials || mats > SentinelMaterials)
            {
                if (warned.Add(label)) Report(label + ": looks like a placeholder; build cost left alone.");
                return;
            }
            SetMoney(hullPrice, Math.Max(0.0, (total - mats - parts) / ppp - partsMoney), label);
        }

        private static void ScaleCurve(AnimationCurve c, string label)
        {
            if (c == null) return;
            Keyframe[] keys = c.keys;
            double sig = 0;
            foreach (Keyframe k in keys) sig += k.value;
            double last;
            if (curveSig.TryGetValue(c, out last) && Same(sig, last)) return;
            float x = (float)X;
            for (int i = 0; i < keys.Length; i++)
            {
                Keyframe k = keys[i];
                k.value *= x; k.inTangent *= x; k.outTangent *= x;
                keys[i] = k;
            }
            c.keys = keys;
            double ns = 0;
            foreach (Keyframe k in c.keys) ns += k.value;
            curveSig[c] = ns;
            if (!Same(sig, ns))
            {
                changes++;
                Report(label + ": income curve x" + Fmt(X) + " (sum of keys " + Fmt(sig) + " -> " + Fmt(ns) + ")");
            }
        }

        // ---- communication satellites: real (Starlink) prices instead of MoneyScale x vanilla ----

        internal const string CommSatFacilityId = "build_commsat_orbit";
        internal const string CommSatModuleId = "module_commsat";   // created by this plugin's facilities.yaml
        private static FieldInfo fCommSatCapacity;

        // Returns true when the descriptor is a communication satellite and was handled here. Also called before a
        // loaded satellite adds its capacity to its body (CommSatLoadPatch), so it must not depend on ApplyAll.
        internal static bool ApplyCommSat(object o)
        {
            if (o == null || !Plugin.CommSatEnabled.Value || !Resolve()) return false;
            string rawId = IdOf(o);
            bool module = rawId == CommSatModuleId;
            if (!module && rawId != CommSatFacilityId) return false;
            string id = "Facility " + rawId;
            int before = changes;

            BuildToTotal(fFacPrice.GetValue(o), Plugin.CommSatBuildCost.Value, id + ".buildCost");
            // The module is only a crate of satellites; the upkeep is paid once they are in orbit.
            double upkeep = module ? 0.0 : Plugin.CommSatUpkeep.Value / ppp;
            Scale(o, fFacMaint, delegate (double v) { return upkeep; }, id);

            object cs = !module && fFacCommSat != null ? fFacCommSat.GetValue(o) : null;
            if (cs != null)
            {
                if (fCommSatCapacity == null) fCommSatCapacity = F(tCommSat, "communicationCapacity");
                double cap = Math.Max(1, Plugin.CommSatCapacity.Value);
                Scale(cs, fCommSatCapacity, delegate (double v) { return cap; }, id + ".commSat");

                // Income of all of a company's satellites around one body, per month, by people served: the full
                // price up to the market size, then a smooth slowdown to a ceiling at 5x the market size.
                // The price is divided by the purchasing-power factor: a constellation serves its own country first,
                // where a subscriber pays less in dollars.
                float p = (float)(Plugin.CommSatIncome.Value / ppp), m = Math.Max(1f, Plugin.CommSatMarket.Value);
                Keyframe[] want =
                {
                    new Keyframe(0f, 0f, p, p),
                    new Keyframe(m, m * p, p, p),
                    new Keyframe(5f * m, 2.5f * m * p, 0f, 0f)
                };
                AnimationCurve c = fCommSatCurve != null ? fCommSatCurve.GetValue(cs) as AnimationCurve : null;
                bool same = c != null && c.length == want.Length;
                if (same)
                {
                    Keyframe[] have = c.keys;
                    for (int i = 0; i < want.Length; i++)
                        if (!Same(have[i].time, want[i].time) || !Same(have[i].value, want[i].value) ||
                            !Same(have[i].inTangent, want[i].inTangent) || !Same(have[i].outTangent, want[i].outTangent))
                            same = false;
                }
                if (!same && fCommSatCurve != null)
                {
                    if (c == null) { c = new AnimationCurve(want); fCommSatCurve.SetValue(cs, c); }
                    else c.keys = want;
                    c.preWrapMode = WrapMode.ClampForever;
                    c.postWrapMode = WrapMode.ClampForever;
                    changes++;
                    Report(id + ".commSat: income curve set to " + Fmt(p) + " per person per month up to " + Fmt(m) +
                        " people, ceiling " + Fmt(2.5 * m * p) + " per month");
                }
            }
            if (changes > before)
                Plugin.Log.LogInfo("Communication satellites (" + rawId + "): build " + Fmt(Plugin.CommSatBuildCost.Value) +
                    (module ? "" : ", upkeep " + Fmt(upkeep) + "/day, capacity " + Plugin.CommSatCapacity.Value +
                        " people, income " + Fmt(Plugin.CommSatIncome.Value) + " per person per month") + ".");
            return true;
        }

        // Earth-observation and navigation satellites, orbital data centres (ServiceSats.cs): real build cost and
        // upkeep instead of MoneyScale x vanilla. Their income is paid by ServiceSatIncomePatch.
        internal static bool ApplyServiceSat(object o)
        {
            if (o == null || !Resolve()) return false;
            string rawId = IdOf(o);
            bool module;
            SatKind kind = ServiceSats.Find(rawId, out module);
            if (kind == null) return false;
            string id = "Facility " + rawId;
            int before = changes;
            if (module) LinkModule(o, kind);
            BuildToTotal(fFacPrice.GetValue(o), kind.BuildCost.Value, id + ".buildCost");
            // The module is only the crate; the upkeep is paid once the unit works in orbit.
            double upkeep = module ? 0.0 : kind.UpkeepPerDay.Value / ppp;
            Scale(o, fFacMaint, delegate (double v) { return upkeep; }, id);
            if (changes > before)
                Plugin.Log.LogInfo(kind.Label + " (" + rawId + "): build " + Fmt(kind.BuildCost.Value) +
                    (module ? "" : ", upkeep " + Fmt(upkeep) + "/day") + ".");
            return true;
        }

        // A module deploys the facility in its facilityOrModuleToInstall when delivered to an orbit. Teddit resolves that
        // name when it creates the module, so a module listed before its (also new) facility ends up with none: it would
        // deploy nothing, and the build list shows it with the plain module badge. Set the link here if it is missing.
        private static FieldInfo fInstall;
        private static void LinkModule(object module, SatKind kind)
        {
            if (fInstall == null) fInstall = AccessTools.Field(typeof(Data.ScriptableObject.SpaceModuleDescriptor), "facilityOrModuleToInstall");
            if (fInstall == null || !(module is Data.ScriptableObject.SpaceModuleDescriptor) || fInstall.GetValue(module) != null) return;
            foreach (UnityEngine.Object f in All(tFacility))
            {
                if (IdOf(f) != kind.FacilityId) continue;
                fInstall.SetValue(module, f);
                Plugin.Log.LogInfo(kind.Label + ": " + IdOf(module) + " had no facility to install; linked to " + kind.FacilityId + ".");
                return;
            }
        }

        private static UnityEngine.Object[] All(Type t)
        {
            return t == null ? new UnityEngine.Object[0] : Resources.FindObjectsOfTypeAll(t);
        }

        internal static void ApplyAll()
        {
            if (!Resolve()) return;
            changes = 0;
            report = new StringBuilder();
            try
            {
                Manager.GameManager gm = Manager.GameManager.Instance;
                Game.Company player = gm != null ? gm.Player : null;
                ppp = Ppp.Factor(player);
                if (player != null && ppp != loggedPpp)
                {
                    loggedPpp = ppp;
                    Plugin.Log.LogInfo("Purchasing power: " + player.ID + " pays money costs divided by " + Fmt(ppp) +
                        (ppp == 1.0 ? " (no reduction)." : " (builds, upkeep, fees; not research or market purchases); contract rewards and satellite, data-centre and colonist income are divided by it too."));
                }
                labSize = ResearchRules.Size(player);
                double researchPerDay = ResearchRules.CostPerDay(player);
                if (researchPerDay < 0) researchPerDay = Plugin.ResearchCostPerMonth.Value / 30.0;
                double homePoints = Math.Max(0.01, Plugin.ResearchReferencePoints.Value * ResearchRules.Speed(player));
                if (player != null)
                {
                    string line = "Research: " + player.ID + " pays $" + Fmt(researchPerDay * 365.25 / 1e9) + "B a year while researching, speed x" +
                        Fmt(ResearchRules.Speed(player)) + " (" + Fmt(homePoints) + " points an hour), laboratory size x" + Fmt(labSize) +
                        ", upkeep $" + Fmt(researchPerDay * 365.25 / homePoints / 1e6) + "M a year per point.";
                    if (line != loggedResearch) { loggedResearch = line; Plugin.Log.LogInfo(line); }
                }

                double humanPrice = Plugin.HumanPrice.Value;
                foreach (UnityEngine.Object r in All(tRes))
                    if (fResType != null && Convert.ToString(fResType.GetValue(r)) == "Human")
                    {
                        if (humanPrice > 0) Scale(r, fResBase, delegate (double v) { return humanPrice; }, "Resource " + IdOf(r));
                        else ScaleBy(r, fResBase, "Resource " + IdOf(r));
                    }

                foreach (UnityEngine.Object o in All(tFacility))
                {
                    string id = "Facility " + IdOf(o);
                    if (ApplyCommSat(o) || ApplyServiceSat(o)) continue;
                    object fp = fFacPrice.GetValue(o);
                    double facTotal;
                    if (!buildTotals.TryGetValue(IdOf(o), out facTotal)) facTotal = TotalFactor * VanillaValue(IdOf(o), fp);
                    double labPoints;
                    if (Plugin.ResearchEnabled.Value && ResearchRules.LabPoints.TryGetValue(IdOf(o), out labPoints))
                    {
                        // A laboratory: everything it needs follows the played company's lab size.
                        double size = labSize;
                        IList mats = fp != null ? fPriceList.GetValue(fp) as IList : null;
                        if (mats != null)
                            foreach (object one in mats)
                                if (one != null) Scale(one, fOneAmount, delegate (double v) { return v * size; }, id + ".materials");
                        Scale(o, fFacWorkers, delegate (double v) { return v * size; }, id);
                        Scale(o, fFacEnergy, delegate (double v) { return v * size; }, id);
                        BuildToTotal(fp, facTotal * size, id + ".buildCost");
                        // Upkeep: what the lab's points cost in the company's own research. Not divided by the
                        // purchasing-power factor, like the research fee it is derived from.
                        double perDay = researchPerDay * labPoints / homePoints;
                        Scale(o, fFacMaint, delegate (double v) { return perDay; }, id);
                        continue;
                    }
                    BuildToTotal(fp, facTotal, id + ".buildCost");
                    ScaleCost(o, fFacMaint, id);
                    object cs = fFacCommSat != null ? fFacCommSat.GetValue(o) : null;
                    if (cs != null && fCommSatCurve != null) ScaleCurve(fCommSatCurve.GetValue(cs) as AnimationCurve, id + ".commSat");
                }

                foreach (UnityEngine.Object o in All(tComponent))
                {
                    object cp = fCompPrice.GetValue(o);
                    if (cp != null) BuildToTotal(cp, TotalFactor * VanillaValueOf(cp), "Component " + IdOf(o) + ".buildCost");
                }

                foreach (UnityEngine.Object o in All(tShip))
                {
                    string id = "Spacecraft " + IdOf(o);
                    object hull = fShipHull != null ? fShipHull.GetValue(o) : null; // boxed Hull or null
                    if (hull != null && fHullPrice != null) BuildHullShip(IdOf(o), hull, id + ".hull.buildCost");
                    else
                    {
                        object sp = fShipPrice.GetValue(o);
                        BuildToTotal(sp, TotalFactor * VanillaValue(IdOf(o), sp) * VehicleFactor, id + ".buildCost");
                    }
                    ScaleCost(o, fShipMaint, id);
                }

                foreach (UnityEngine.Object o in All(tLv))
                {
                    string lvId = IdOf(o);
                    string id = "LaunchVehicle " + lvId;
                    double[] cfg;
                    object price = fLvPrice.GetValue(o);
                    double total = (Plugin.LvCosts.TryGetValue(lvId, out cfg) && !double.IsNaN(cfg[0]))
                        ? cfg[0] : TotalFactor * VanillaValue(lvId, price);
                    BuildToTotal(price, total * VehicleFactor, id + ".buildCost");
                    ScaleCost(o, fLvMaint, id);
                }

                foreach (UnityEngine.Object o in All(tEconomic))
                {
                    // Not divided by the purchasing-power factor: the amounts are in international dollars.
                    double research = researchPerDay;
                    if (research > 0) Scale(o, fResearchCost, delegate (double v) { return research; }, "Economic");
                    else ScaleBy(o, fResearchCost, "Economic");
                    // Colonist income is divided by the purchasing-power factor, like money costs: the colonists
                    // are the company's own nationals and earn at home prices.
                    ScaleCost(o, fHumanIncome, "Economic");
                }
                foreach (UnityEngine.Object o in All(tEconomySystem)) ScaleCost(o, fConstCosts, "EconomySystem");
                foreach (UnityEngine.Object o in All(tMoney)) ScaleBy(o, fMaxDebit, "MoneyController " + CompanyIdOf(o));
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Applying the economy scaling failed part-way: " + e);
            }
            if (changes > 0)
            {
                Plugin.Log.LogInfo("Economy scaling applied/refreshed: " + changes + " values (details in RealisticEconomy_changes.txt).");
                WriteReport();
            }
        }

        internal static string CompanyIdOf(object moneyController)
        {
            try
            {
                object c = fMoneyCompany != null ? fMoneyCompany.GetValue(moneyController) : null;
                if (c == null) return "?";
                PropertyInfo p = c.GetType().GetProperty("ID");
                return p != null ? Convert.ToString(p.GetValue(c, null)) : "?";
            }
            catch { return "?"; }
        }

        // One-shot conversion of an old save's money (config flag).
        internal static bool ScaleLoadedMoney()
        {
            if (!Resolve() || fCurrentMoney == null) return false;
            bool any = false;
            foreach (UnityEngine.Object o in All(tMoney))
            {
                string id = CompanyIdOf(o);
                if (id == "?") continue;
                double m = ToD(fCurrentMoney.GetValue(o));
                if (double.IsInfinity(m) || double.IsNaN(m)) continue; // AI companies have infinite money
                fCurrentMoney.SetValue(o, m * X);
                Plugin.Log.LogInfo("Converted loaded save: " + id + " money " + Fmt(m) + " -> " + Fmt(m * X));
                any = true;
            }
            return any;
        }

        internal static void ForgetDestroyed()
        {
            List<object> dead = new List<object>();
            foreach (object k in lastSet.Keys)
            {
                UnityEngine.Object u = k as UnityEngine.Object;
                if (!ReferenceEquals(u, null) && u == null) dead.Add(k);
            }
            foreach (object k in dead) { lastSet.Remove(k); origSet.Remove(k); }
        }

        private static void Report(string line) { if (report != null) report.AppendLine(line); }

        private static void WriteReport()
        {
            try
            {
                string path = Path.Combine(Paths.BepInExRootPath, "RealisticEconomy_changes.txt");
                string header = "# " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  MoneyScale=" + Fmt(X) + "\n";
                if (!reportStarted) { File.WriteAllText(path, header + report); reportStarted = true; }
                else File.AppendAllText(path, header + report);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Could not write report: " + e.Message); }
        }

        internal static string Fmt(double v)
        {
            return v.ToString("0.###", CultureInfo.InvariantCulture);
        }

        // Called by the reward transpilers.
        // Contract rewards: x MoneyScale, then divided by the player's purchasing-power factor, like its other incomes
        // (an agency's contracts are paid at home prices).
        public static double ScaleRewardD(double v) { return v * X / ppp; }
        public static float ScaleRewardF(float v) { return (float)(v * X / ppp); }

        // Called by the build-cost text transpiler: "$4.1M" like the rest of the UI instead of "$ 4100000".
        public static string FormatMoney(double v)
        {
            return Extensions.MyExtensions.ToPostfixString(v, "{0}{1}", false, false, 0, "{0}");
        }
    }

    // Re-apply after Teddit (which applies its YAML from the same Update postfix) on every game load.
    [HarmonyPatch(typeof(Manager.ObjectInfoManager), "Update")]
    internal static class ApplyPatch
    {
        private static int lastInstance;
        private static float since, nextApply;
        private static bool conversionPending;

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(Manager.ObjectInfoManager __instance)
        {
            try
            {
                float now = Time.unscaledTime;
                int id = __instance.GetInstanceID();
                if (id != lastInstance)
                {
                    lastInstance = id;
                    since = now;
                    nextApply = now;
                    Econ.ForgetDestroyed();
                    conversionPending = Plugin.ScaleMoneyOfNextLoadedSave.Value;
                }
                if (now >= nextApply)
                {
                    try { Production.Run(); }   // materials and build times first: the money part follows the materials
                    catch (Exception e) { Plugin.Log.LogError("Production rules failed: " + e); }
                    Econ.ApplyAll();
                    nextApply = now + (now - since < 30f ? 1f : 15f);
                }
                if (conversionPending && now - since > 5f && Manager.GameManager.Instance != null &&
                    Manager.GameManager.Instance.Player != null)
                {
                    conversionPending = false;
                    if (NewGameMoneyPatch.LastNewGameTime > 0f && now - NewGameMoneyPatch.LastNewGameTime < 300f)
                        Plugin.Log.LogInfo("New game detected; its starting money is already scaled, save conversion left pending.");
                    else if (Econ.ScaleLoadedMoney())
                    {
                        Plugin.ScaleMoneyOfNextLoadedSave.Value = false;
                        Plugin.Cfg.Save();
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Economy update failed: " + e);
                nextApply = Time.unscaledTime + 30f;
            }
        }
    }

    // New games: multiply the starting money (players and World Government) in the start save before it loads.
    // A satellite adds its capacity to its body when it is loaded (OnAfterLoadState) or its count changes (set_Enabled,
    // also used for the satellites a new game starts with). On the first load after launching the game both can run
    // before ApplyAll. Set the descriptor first, or those satellites would count the vanilla capacity.
    [HarmonyPatch]
    internal static class CommSatLoadPatch
    {
        private static FieldInfo fDescriptor;

        private static IEnumerable<MethodBase> TargetMethods()
        {
            Type t = typeof(Game.ObjectInfoDataScripts.CustomFacilitiesAndModules.CommSatFacility);
            foreach (string name in new[] { "OnAfterLoadState", "set_Enabled" })
            {
                MethodInfo m = AccessTools.DeclaredMethod(t, name);
                if (m != null) yield return m;
                else Plugin.Log.LogWarning("CommSatFacility." + name + " not found; satellites may count the vanilla capacity until the save is reloaded.");
            }
        }

        private static void Prefix(object __instance)
        {
            try
            {
                if (fDescriptor == null)
                    fDescriptor = AccessTools.Field(typeof(Game.ObjectInfoDataScripts.Facility), "facilityDescriptor");
                if (fDescriptor != null) Econ.ApplyCommSat(fDescriptor.GetValue(__instance));
            }
            catch (Exception e) { Plugin.Log.LogError("Communication satellite setup on load failed: " + e); }
        }
    }

    [HarmonyPatch(typeof(Manager.GameManager), "EndGameToStartLoadFromFileAndModifySaveGameData")]
    internal static class NewGameMoneyPatch
    {
        internal static float LastNewGameTime;

        private static void Prefix(Manager.SaveGameData saveGameData)
        {
            LastNewGameTime = Time.unscaledTime;
            try { ResearchRules.RemoveStartingLabs(saveGameData); }
            catch (Exception e) { Plugin.Log.LogError("Could not remove the starting laboratories: " + e); }
            try
            {
                if (saveGameData == null || saveGameData.companyDataSave == null) return;
                foreach (Game.CompanyDataSave c in saveGameData.companyDataSave)
                {
                    if (c == null) continue;
                    string id = c.companyID != null ? c.companyID.id : "?";
                    // World Government included: it is the market's counterparty and must afford real-price trades.
                    if (double.IsInfinity(c.money) || double.IsNaN(c.money)) continue;
                    double before = c.money;
                    c.money = before * Econ.X;
                    // A funded company starts with a share of its yearly budget instead.
                    double perYear = Funding.PerYear(Funding.ShortId(id), (DateTime)saveGameData.currentTime);
                    if (Plugin.FundingEnabled.Value && Plugin.FundingStartMonths.Value > 0 && perYear > 0)
                        c.money = perYear * Plugin.FundingStartMonths.Value / 12.0;
                    Plugin.Log.LogInfo("New game: " + id + " starting money " + Econ.Fmt(before) + " -> " + Econ.Fmt(c.money));
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Could not scale starting money: " + e);
            }
        }
    }

    // Reusable rockets survive the launch for free in vanilla; charge their per-flight fee.
    [HarmonyPatch]
    internal static class LaunchFeePatch
    {
        private static FieldInfo fType, fCompany, fReuse;

        private static MethodBase TargetMethod()
        {
            Type t = AccessTools.TypeByName("CustomUpdate.LaunchVehicle");
            fType = AccessTools.Field(t, "launchVehicleType");
            fCompany = AccessTools.Field(t, "company");
            fReuse = AccessTools.Field(AccessTools.TypeByName("Data.ScriptableObject.LaunchVehicleType"), "reusability");
            return AccessTools.Method(t, "AfterLaunch");
        }

        private static void Prefix(object __instance)
        {
            try
            {
                object lvType = fType.GetValue(__instance);
                Game.Company company = fCompany.GetValue(__instance) as Game.Company;
                if (lvType == null || company == null) return;
                string id = Econ.IdOf(lvType);
                double fee = Econ.LaunchFee(lvType, company);
                if (fee <= 0) return;
                Game.CompanyScripts.MoneyController mc = company.MoneyController;
                if (mc == null) return;
                if (!mc.RemoveMoney(fee)) mc.AddMoney(-fee, false); // never let a launch skip its fee
                if (Plugin.LogLaunchFees.Value)
                    Plugin.Log.LogInfo(company.ID + ": " + id + " per-flight fee $" + Econ.Fmt(fee) + " charged.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Per-flight fee failed: " + e);
            }
        }
    }

    // ---- UI number formatting ----

    // The game's formatter only abbreviates (K/M/B) whole-number values above 9,999. Negative ones
    // (a monthly deficit) are printed in full via a 32-bit int conversion, which overflows below
    // -2.147B. Vanilla never got there; at MoneyScale 2000 it does. Format negatives like positives, with a sign.
    [HarmonyPatch]
    internal static class NegativeNumberFormatPatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(Extensions.MyExtensions), "ToPostfixString",
                new[] { typeof(float), typeof(string), typeof(bool), typeof(bool), typeof(int), typeof(string) });
        }

        // __0 value, __1 format, __2 grey postfix, __3 whole-number mode, __4 min postfix index, __5 colour format
        private static bool Prefix(float __0, string __1, bool __2, bool __3, int __4, string __5, ref string __result)
        {
            if (!__3 || __0 >= -9999f || float.IsInfinity(__0) || float.IsNaN(__0)) return true;
            string color = string.IsNullOrEmpty(__5) ? "{0}" : __5;
            color = color.Contains("{0}") ? color.Replace("{0}", "-{0}") : "-" + color;
            __result = Extensions.MyExtensions.ToPostfixString(-__0, __1, __2, __3, __4, color);
            return false;
        }
    }

    // Build costs (rockets, facilities, ships) are printed as "$ " + double.ToString(): "$ 4100000",
    // or worse with float noise. Use the game's own short format instead: "$4.1M".
    [HarmonyPatch(typeof(Game.UI.Windows.Elements.SpaceCraftConstructElements.ResourcePrice), "ToStringTranslation")]
    internal static class BuildCostTextPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            FieldInfo cost = AccessTools.Field(typeof(Game.UI.Windows.Elements.SpaceCraftConstructElements.ResourcePrice), "buildCost");
            MethodInfo toStr = AccessTools.Method(typeof(double), "ToString", Type.EmptyTypes);
            MethodInfo dollar = AccessTools.PropertyGetter(typeof(Extensions.MyExtensions), "DollarString");
            MethodInfo fmt = AccessTools.Method(typeof(Econ), "FormatMoney");
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            bool afterDollar = false;
            int n = 0;
            for (int i = 0; i < list.Count; i++)
            {
                CodeInstruction c = list[i];
                if (c.opcode == OpCodes.Call && Equals(c.operand, dollar)) afterDollar = true;
                else if (afterDollar && c.opcode == OpCodes.Ldstr && (c.operand as string) == " ")
                {
                    c.operand = ""; // "$ 4.1M" -> "$4.1M"
                    afterDollar = false;
                }
                if (c.opcode == OpCodes.Ldflda && Equals(c.operand, cost) && i + 1 < list.Count &&
                    list[i + 1].opcode == OpCodes.Call && Equals(list[i + 1].operand, toStr))
                {
                    c.opcode = OpCodes.Ldfld;
                    list[i + 1].operand = fmt;
                    n++;
                }
            }
            if (n == 0) Plugin.Log.LogWarning("Build cost formatting: pattern not found (game updated?).");
            else Plugin.Log.LogInfo("Build cost formatting hooked.");
            return list;
        }
    }

    // Diagnostics: log the monthly balance breakdown the top-bar tooltip shows, at most once a minute
    // and only when it changed, so odd values can be traced from LogOutput.log.
    [HarmonyPatch(typeof(Game.UI.UIManager), "UpdateUpkeepAndIncome")]
    internal static class UpkeepLogPatch
    {
        private static float nextLog;
        private static long lastBalance = long.MinValue;
        private static readonly string[] Fields = { "balance", "totalCost", "facilityCost", "licenseCost", "SCCost", "LVCost", "researchCost" };

        private static void Postfix(object[] __args)
        {
            try
            {
                if (__args == null || __args.Length == 0 || __args[0] == null) return;
                object s = __args[0];
                Type t = s.GetType();
                long balance = Convert.ToInt64(AccessTools.Field(t, "balance").GetValue(s));
                if (balance == lastBalance || Time.unscaledTime < nextLog) return;
                lastBalance = balance;
                nextLog = Time.unscaledTime + 60f;
                StringBuilder sb = new StringBuilder("Monthly (player):");
                foreach (string f in Fields)
                {
                    FieldInfo fi = AccessTools.Field(t, f);
                    if (fi != null) sb.Append(' ').Append(f).Append('=').Append(Convert.ToInt64(fi.GetValue(s)).ToString("N0", CultureInfo.InvariantCulture));
                }
                FieldInfo inc = AccessTools.Field(t, "sumIncomes");
                object incomes = inc != null ? inc.GetValue(s) : null;
                if (incomes != null)
                    foreach (string f in new[] { "other", "commSat", "colonists" })
                    {
                        FieldInfo fi = AccessTools.Field(incomes.GetType(), f);
                        if (fi != null) sb.Append(" income.").Append(f).Append('=').Append(Convert.ToDouble(fi.GetValue(incomes)).ToString("N0", CultureInfo.InvariantCulture));
                    }
                Manager.GameManager gm = Manager.GameManager.Instance;
                double funding = gm != null ? Funding.PerDay(gm.Player) * 30.0 : 0;
                if (funding != 0) sb.Append(" funding=").Append(funding.ToString("N0", CultureInfo.InvariantCulture)).Append(" (not in the balance above)");
                Plugin.Log.LogInfo(sb.ToString());
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Upkeep log failed: " + e.Message);
                nextLog = Time.unscaledTime + 600f;
            }
        }
    }

    // ---- purchasing power: a company's money costs are divided by its factor ([PPP]) ----

    internal static class Ppp
    {
        private static readonly Dictionary<string, double> factors = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        internal static void Parse(string s)
        {
            factors.Clear();
            foreach (string part in (s ?? "").Split(','))
            {
                if (part.Trim().Length == 0) continue;
                string[] kv = part.Split(':');
                double v;
                if (kv.Length == 2 && double.TryParse(kv[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v > 0)
                    factors[Funding.ShortId(kv[0].Trim())] = v;
                else Plugin.Log.LogError("Bad [PPP] Factors entry '" + part.Trim() + "' (expected company: factor).");
            }
        }

        internal static bool TryGet(string companyId, out double factor)
        {
            return factors.TryGetValue(companyId ?? "", out factor);
        }

        internal static double Factor(Game.Company company)
        {
            double v;
            if (company == null || !Plugin.PppEnabled.Value || !factors.TryGetValue(company.ID ?? "", out v)) return 1.0;
            return v;
        }
    }

    // ---- funding: a yearly budget per company, paid daily, following a schedule by date ----

    internal static class Funding
    {
        // Billions of 2020 dollars a year, only for what the game models: the research fee ([Research] CostPerYear),
        // then at market exchange rates exploration, infrastructure, space stations, launch, and Solex's satellite production. Derived in
        // plugins\ZZZ_RealisticEconomy\BUDGETS.md; the 2026 values keep each budget's real trend.
        internal static readonly string[][] Defaults =
        {
            new[] { "id_company_NASA", "2020: 15.7, 2026: 13.5", "NASA: research 5.7 + exploration 5.2 + infrastructure 1.0 + stations 2.0 + launch 1.8." },
            new[] { "id_company_CNSA", "2020: 5.5, 2026: 9.35", "China: research 2.1 + at market rates exploration 0.8 + infrastructure 0.5 + stations 1.25 + launch 0.85." },
            new[] { "id_company_Solex", "2020: 2.2, 2026: 3.85", "SpaceX: research 0.95 + infrastructure 0.45 + launch 0.5 + satellite production 0.3." },
            new[] { "id_company_ESA", "2020: 3.95, 2026: 3.55", "ESA: research 1.7 + at market rates exploration 1.0 + infrastructure 0.55 + stations 0.5 + launch 0.2." },
            new[] { "id_company_Roscosmos", "2020: 4.5, 2026: 3.15", "Roscosmos: research 2.25 + at market rates exploration 0.25 + infrastructure 0.7 + stations 0.7 + launch 0.6." },
        };

        // company id -> points (year, dollars a year), sorted by year
        private static readonly Dictionary<string, List<KeyValuePair<double, double>>> schedules =
            new Dictionary<string, List<KeyValuePair<double, double>>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, int> loggedYear = new Dictionary<string, int>();

        // Set by the balance patch for the tooltip patch (dollars a month).
        internal static double ShownFunding, ShownOther, ShownCommSat, ShownColonists, ShownUpkeep;
        // The expense amounts of the shown summary, by the summary's field name (totalCost, facilityCost, ...).
        internal static readonly Dictionary<string, double> ShownCosts = new Dictionary<string, double>();
        internal static bool ShownValid;

        internal static void Parse(string id, string s)
        {
            List<KeyValuePair<double, double>> pts = new List<KeyValuePair<double, double>>();
            try
            {
                foreach (string part in s.Split(','))
                {
                    if (part.Trim().Length == 0) continue;
                    string[] kv = part.Split(':');
                    pts.Add(new KeyValuePair<double, double>(
                        double.Parse(kv[0].Trim(), CultureInfo.InvariantCulture),
                        double.Parse(kv[1].Trim(), CultureInfo.InvariantCulture) * 1e9));
                }
            }
            catch (Exception)
            {
                Plugin.Log.LogError("Bad [Funding] value for " + id + ": '" + s + "' (expected: year: billions, year: billions, ...). No funding for it.");
                return;
            }
            pts.Sort(delegate (KeyValuePair<double, double> a, KeyValuePair<double, double> b) { return a.Key.CompareTo(b.Key); });
            id = ShortId(id);
            if (pts.Count > 0) schedules[id] = pts;
        }

        // Company.ID is the short name ("NASA"); "id_company_NASA" is only the asset's name. Accept both.
        internal static string ShortId(string id)
        {
            const string prefix = "id_company_";
            return id != null && id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? id.Substring(prefix.Length) : id;
        }

        // Dollars a year at a date: linear between the points, flat before the first and after the last.
        internal static double PerYear(string id, DateTime now)
        {
            List<KeyValuePair<double, double>> pts;
            if (id == null || !schedules.TryGetValue(id, out pts)) return 0;
            double y = now.Year + (now.DayOfYear - 1) / (DateTime.IsLeapYear(now.Year) ? 366.0 : 365.0);
            double v;
            if (y <= pts[0].Key) v = pts[0].Value;
            else if (y >= pts[pts.Count - 1].Key) v = pts[pts.Count - 1].Value;
            else
            {
                int i = 1;
                while (pts[i].Key < y) i++;
                double span = pts[i].Key - pts[i - 1].Key;
                v = span <= 0 ? pts[i].Value : pts[i - 1].Value + (pts[i].Value - pts[i - 1].Value) * (y - pts[i - 1].Key) / span;
            }
            return v * Plugin.FundingScale.Value;
        }

        // Dollars a day for a company today. Only the player: AI companies have infinite money, and their
        // income figure feeds their pricing decisions.
        internal static double PerDay(Game.Company company)
        {
            if (company == null || !Plugin.FundingEnabled.Value || !company.IsPlayer) return 0;
            Manager.TimeController tc = Manager.TimeController.Instance;
            if (tc == null) return 0;
            DateTime now = tc.CurrentTime;
            string id = company.ID;
            double perYear = PerYear(id, now);
            int last;
            if (perYear != 0 && (!loggedYear.TryGetValue(id, out last) || last != now.Year))
            {
                loggedYear[id] = now.Year;
                Plugin.Log.LogInfo("Funding: " + id + " receives $" + Econ.Fmt(perYear / 1e9) + "B a year at " +
                    now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".");
            }
            return perYear / 365.25;
        }
    }

    // The daily settlement (EconomySystem.OnEachDayChange) adds the income and removes the costs returned here.
    // Adding the funding to the income means it arrives before the costs are charged, so it counts against bankruptcy.
    [HarmonyPatch(typeof(Manager.ObjectInfoManager), "CalculateMaintenanceCostsAndIncomePerDay")]
    internal static class FundingIncomePatch
    {
        private static void Postfix(double days, Game.Company company, ref ValueTuple<double, double> __result)
        {
            try
            {
                double f = Funding.PerDay(company);
                if (f != 0) __result = new ValueTuple<double, double>(__result.Item1, __result.Item2 + f * days);
            }
            catch (Exception e) { Plugin.Log.LogError("Funding payment failed: " + e); }
        }
    }

    // The player's monthly balance: the game stores a summary (30 days) that the top-bar tooltip prints.
    // Add the funding to the balance and to the "other" income, so the totals stay right.
    [HarmonyPatch(typeof(Game.UI.UIManager), "UpdateUpkeepAndIncome")]
    internal static class FundingBalancePatch
    {
        private static FieldInfo fSummary;

        private static void Postfix(Game.UI.UIManager __instance)
        {
            try
            {
                Funding.ShownFunding = 0;
                Funding.ShownValid = false;
                if (fSummary == null) fSummary = AccessTools.Field(typeof(Game.UI.UIManager), "_upkeepAndIncomeSummary");
                object summary = fSummary.GetValue(__instance); // boxed struct, or null when there is none
                if (summary == null) return;
                Type t = summary.GetType();
                FieldInfo fBalance = AccessTools.Field(t, "balance"), fIncomes = AccessTools.Field(t, "sumIncomes");
                object incomes = fIncomes.GetValue(summary);
                FieldInfo fOther = AccessTools.Field(incomes.GetType(), "other");
                double other = Convert.ToDouble(fOther.GetValue(incomes));
                Funding.ShownOther = other;
                Funding.ShownCommSat = Convert.ToDouble(AccessTools.Field(incomes.GetType(), "commSat").GetValue(incomes));
                Funding.ShownColonists = Convert.ToDouble(AccessTools.Field(incomes.GetType(), "colonists").GetValue(incomes));
                Funding.ShownValid = true;

                Manager.GameManager gm = Manager.GameManager.Instance;
                // The service satellites are paid in the "other" income; the tooltip gives them their own row.
                try { ServiceSats.ShownMonthly = gm != null ? ServiceSats.MonthlyFor(gm.Player) : 0; }
                catch (Exception) { ServiceSats.ShownMonthly = 0; }
                try { ServiceSats.ShownUpkeep = gm != null ? ServiceSats.UpkeepMonthlyFor(gm.Player) : 0; }
                catch (Exception) { ServiceSats.ShownUpkeep = 0; }
                FieldInfo fUpkeep = AccessTools.Field(t, "totalUpkeep");
                Funding.ShownUpkeep = fUpkeep != null ? Convert.ToDouble(fUpkeep.GetValue(summary)) : 0;
                Funding.ShownCosts.Clear();
                foreach (string name in new string[] { "totalCost", "totalUpkeep", "facilityCost", "SCCost", "LVCost", "licenseCost", "researchCost" })
                {
                    FieldInfo f = AccessTools.Field(t, name);
                    if (f != null) Funding.ShownCosts[name] = Convert.ToDouble(f.GetValue(summary));
                }
                double monthly = gm != null ? Funding.PerDay(gm.Player) * 30.0 : 0;
                if (monthly == 0) return;
                fOther.SetValue(incomes, other + monthly);
                fIncomes.SetValue(summary, incomes);
                fBalance.SetValue(summary, Convert.ToInt64(fBalance.GetValue(summary)) + (long)monthly);
                fSummary.SetValue(__instance, summary);
                Funding.ShownFunding = monthly;
            }
            catch (Exception e) { Plugin.Log.LogError("Funding in the monthly balance failed: " + e); }
        }
    }

    // The tooltip prints the funding inside its "Other" income row. Give it its own "Funding" row.
    [HarmonyPatch(typeof(Game.UI.UIManager), "UpdateUpkeepAndIncomeTooltip")]
    internal static class FundingTooltipPatch
    {
        private const string Bullet = "<color=#00FFE9>●</color> ";
        private static FieldInfo fSummary, fTooltip;

        // Same text as the tooltip's expense rows.
        private static string Money(double v)
        {
            string money = Language.LEManager.Get(Extensions.MyExtensions.DollarString, null) + "{0}";
            return Extensions.MyExtensions.MyFormat(money, new object[] {
                Extensions.MyExtensions.ToPostfixString(v, "{0}{1}", false, false, 0, "<color=white>{0}</color>") });
        }

        private const string Branch = "<color=#00FFE9>└</color> ";
        private const string Title = "<color=#00FFE9>";

        private static string Label(string prefix, string key)
        {
            string text = Language.LEManager.Get("UIManager.UpkeepAndIncome." + key, null);
            return prefix == Title ? Title + text + "</color>" : prefix + text;
        }

        // Index of the row with this label, -1 if none.
        private static int Find(List<ValueTuple<string, string>> rows, string label)
        {
            for (int i = 0; i < rows.Count; i++) if (rows[i].Item1 == label) return i;
            return -1;
        }

        private static void Reformat(List<ValueTuple<string, string>> rows, string incomeType, double value)
        {
            Reformat(rows, Bullet, incomeType, value);
        }

        private static void Reformat(List<ValueTuple<string, string>> rows, string prefix, string key, double value)
        {
            string label = Label(prefix, key);
            int i = Find(rows, label);
            if (i >= 0) rows[i] = new ValueTuple<string, string>(label, Money(value));
        }

        // The game prints the expense rows from whole dollars with no decimals above ten ("$21M" for $21.7M), so
        // the rows did not add up. Print them like the other rows.
        private static void ReformatCost(List<ValueTuple<string, string>> rows, string prefix, string key, string field)
        {
            double v;
            if (Funding.ShownCosts.TryGetValue(field, out v)) Reformat(rows, prefix, key, v);
        }

        // The rows are rebuilt only when a new summary is waiting.
        private static void Prefix(Game.UI.UIManager __instance, ref bool __state)
        {
            try
            {
                if (fSummary == null) fSummary = AccessTools.Field(typeof(Game.UI.UIManager), "_upkeepAndIncomeSummary");
                __state = fSummary.GetValue(__instance) != null;
            }
            catch (Exception) { __state = false; }
        }

        private static void Postfix(Game.UI.UIManager __instance, bool __state)
        {
            try
            {
                if (!__state || !Funding.ShownValid) return;
                if (fTooltip == null) fTooltip = AccessTools.Field(typeof(Game.UI.UIManager), "upkeepTooltip");
                // ShowToolTip by reflection: naming the type would need a reference to UnityEngine.UI.
                object tip = fTooltip.GetValue(__instance);
                if (tip == null || (tip is UnityEngine.Object && (UnityEngine.Object)tip == null)) return;
                PropertyInfo pStats = AccessTools.Property(tip.GetType(), "Stats");
                List<ValueTuple<string, string>> rows = pStats != null ? pStats.GetValue(tip, null) as List<ValueTuple<string, string>> : null;
                if (rows == null) return;
                // The game prints the income rows as raw integers ("$1541666666"); the expense rows above them
                // use the short format ("$1.54B"). Use the short format for every income row.
                Reformat(rows, "Colonists", Funding.ShownColonists);
                // One income row and one expense row for all satellites (the user's request). Income: the game's
                // communication-satellite row (subscribers and relay fees) plus the service satellites' income, which
                // is paid inside "Other" (ServiceSats.cs). "Other" also holds the funding: it is split into "Funding"
                // and what is left. Expense: the satellites' share of "Upkeep" (ServiceSats.ShownUpkeep).
                double services = Math.Max(0.0, Math.Min(ServiceSats.ShownMonthly, Funding.ShownOther));
                double rest = Funding.ShownOther - services;
                double satIncome = Funding.ShownCommSat + services;
                string satLabel = Bullet + "Satellites";
                string commLabel = Bullet + Language.LEManager.Get("UIManager.UpkeepAndIncome.CommSat", null);
                string otherLabel = Bullet + Language.LEManager.Get("UIManager.UpkeepAndIncome.Other", null);
                int commAt = rows.FindIndex(r => r.Item1 == commLabel);
                if (commAt >= 0) rows.RemoveAt(commAt);
                int otherAt = rows.FindIndex(r => r.Item1 == otherLabel);
                if (otherAt >= 0)
                {
                    rows.RemoveAt(otherAt);
                    int at = otherAt;
                    if (Funding.ShownFunding != 0)
                        rows.Insert(at++, new ValueTuple<string, string>(Bullet + "Funding", Money(Funding.ShownFunding)));
                    if (Math.Abs(rest) >= 1.0)
                        rows.Insert(at++, new ValueTuple<string, string>(otherLabel, Money(rest)));
                }
                if (Math.Abs(satIncome) >= 1.0)
                {
                    int at = commAt >= 0 ? Math.Min(commAt, rows.Count) : (otherAt >= 0 ? Math.Min(otherAt, rows.Count) : rows.Count);
                    rows.Insert(at, new ValueTuple<string, string>(satLabel, Money(satIncome)));
                }
                ReformatCost(rows, Title, "Expenses", "totalCost");
                ReformatCost(rows, Bullet, "Upkeep", "totalUpkeep");
                ReformatCost(rows, Branch, "Facility", "facilityCost");
                ReformatCost(rows, Branch, "SC", "SCCost");
                ReformatCost(rows, Branch, "LV", "LVCost");
                ReformatCost(rows, Bullet, "Licenses", "licenseCost");
                ReformatCost(rows, Bullet, "Research", "researchCost");
                // Satellites are facilities: the game counts their upkeep in "└ Facility". Show it as a sibling
                // sub-row of "Upkeep", right after "└ Facility", and take it out of that row.
                double satUpkeep = ServiceSats.ShownUpkeep;
                double facilityCost;
                if (satUpkeep >= 1.0 && Funding.ShownCosts.TryGetValue("facilityCost", out facilityCost))
                {
                    string facilityLabel = Label(Branch, "Facility");
                    int fac = Find(rows, facilityLabel);
                    if (fac >= 0)
                    {
                        rows[fac] = new ValueTuple<string, string>(facilityLabel, Money(Math.Max(0.0, facilityCost - satUpkeep)));
                        rows.Insert(fac + 1, new ValueTuple<string, string>(Branch + "Satellites", Money(satUpkeep)));
                    }
                }
            }
            catch (Exception e) { Plugin.Log.LogError("Funding row in the balance tooltip failed: " + e); }
        }
    }

    // Market offers print the price per unit as a raw integer ("20000000"). Use the short format ("20M").
    [HarmonyPatch]
    internal static class OfferPriceTextPatch
    {
        private static FieldInfo fText, fOffer;
        private static PropertyInfo pText;

        private static MethodBase TargetMethod()
        {
            Type t = AccessTools.TypeByName("Game.UI.Windows.Elements.MarketOfferElements.OfferUIRow");
            fText = AccessTools.Field(t, "pricePerUnitText");
            fOffer = AccessTools.Field(t, "offer");
            return AccessTools.Method(t, "SetData");
        }

        private static void Postfix(object __instance)
        {
            try
            {
                Game.ObjectInfoDataScripts.Offer offer = fOffer.GetValue(__instance) as Game.ObjectInfoDataScripts.Offer;
                object text = fText.GetValue(__instance); // TextMeshProUGUI, by reflection (no TextMeshPro reference)
                if (offer == null || text == null) return;
                if (pText == null) pText = AccessTools.Property(text.GetType(), "text");
                pText.SetValue(text, Econ.FormatMoney(offer.PricePerUnit), null);
            }
            catch (Exception e) { Plugin.Log.LogError("Market price formatting failed: " + e); }
        }
    }

    // ---- contract money rewards (Reward.amount is an int, so scale where it is read) ----

    internal static class RewardIL
    {
        // After every "ldfld Reward::amount; conv.XX" insert a call to the scaler.
        internal static IEnumerable<CodeInstruction> Insert(IEnumerable<CodeInstruction> instructions, OpCode conv, string scaler, string where)
        {
            FieldInfo amount = AccessTools.Field(AccessTools.TypeByName("Data.ScriptableObject.Reward"), "amount");
            MethodInfo scale = AccessTools.Method(typeof(Econ), scaler);
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            int n = 0;
            for (int i = 0; i < list.Count - 1; i++)
            {
                if (list[i].opcode == OpCodes.Ldfld && Equals(list[i].operand, amount) && list[i + 1].opcode == conv)
                {
                    list.Insert(i + 2, new CodeInstruction(OpCodes.Call, scale));
                    n++;
                    i += 2;
                }
            }
            if (n == 0) Plugin.Log.LogWarning("Reward scaling: pattern not found in " + where + " (game updated?).");
            else Plugin.Log.LogInfo("Reward scaling hooked in " + where + " (" + n + ").");
            return list;
        }
    }

    [HarmonyPatch]
    internal static class RewardPayoutPatch
    {
        // Two overloads exist; the 6-argument one does the payout (the other delegates to it).
        private static MethodBase TargetMethod()
        {
            foreach (MethodInfo m in AccessTools.GetDeclaredMethods(typeof(Game.ContractsObjectives.Contract)))
                if (m.Name == "GiveRewards" && m.GetParameters().Length == 6) return m;
            throw new MissingMethodException("Contract.GiveRewards(6 args) not found");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return RewardIL.Insert(instructions, OpCodes.Conv_R8, "ScaleRewardD", "Contract.GiveRewards");
        }
    }

    [HarmonyPatch(typeof(ContractWindowInfo), "SetData")]
    internal static class RewardWindowPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return RewardIL.Insert(instructions, OpCodes.Conv_R4, "ScaleRewardF", "ContractWindowInfo.SetData");
        }
    }

    [HarmonyPatch(typeof(PopUpWindowYesNo), "ForContractSetRewards")]
    internal static class RewardPopupPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return RewardIL.Insert(instructions, OpCodes.Conv_R4, "ScaleRewardF", "PopUpWindowYesNo.ForContractSetRewards");
        }
    }
}
