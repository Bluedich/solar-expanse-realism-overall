// World market of Realistic Economy: the World Government's offers on Earth stand for the world economy.
// Design and sources: README, "World market".
//
// Vanilla (AI.CompanyBehaviour.TriggerPriceChanges, MarketOfferManager.OfferOnOnPartComplete):
//   offer size    random between (last fulfilled amount x minResourceMultiplier) and (x maxResourceMultiplier), at
//                 least minAmountInOffer and at most the World Government's stock on Earth. Buying 4 t makes the
//                 next offer the 100 t minimum; buying everything empties the stock.
//   price         each trade moves the clearing price towards the offer price by
//                 quantity / (quantity + average recent trade) x priceChangeMultiplier. The scale is the player's
//                 own trades, so any purchase moves the price, and nothing ever moves it back.
//
// Here, for the resources listed in [Market] WorldTonnesPerYear, on the World Government's home body only:
//   offer size    OfferShare of a year of world production (prefix: writes the "last fulfilled amount" the vanilla
//                 code reads, so the vanilla code itself builds the offer)
//   stock, money  the World Government's stock is set to twice the largest offer before each refresh, and its money
//                 is kept above GovernmentMoney (buy offers put their money aside when they are posted)
//   price         a trade moves the price by quantity / (quantity + DepthShare of a year of world production)
//   reversion     the price returns to the base price with a half-life of RevertHalfLifeDays
//
// Offer amounts and stocks are read as 32-bit integers by the game, hence MaxOffer.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;

namespace RealisticEconomy
{
    internal static class WorldMarket
    {
        internal static ConfigEntry<bool> Enabled;
        private static ConfigEntry<string> Volumes, NoSupply;
        private static ConfigEntry<float> OfferShare, DepthShare, RevertHalfLifeDays, GovernmentMoney;

        // The game converts stocks and offer amounts to int. The stock can reach three offers (twice the offer, plus
        // a cancelled offer coming back), so one offer stays under a quarter of int.MaxValue.
        private const double MaxOffer = 5e8;

        // tonnes a year, by resource id
        private static readonly Dictionary<string, double> perYear = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> noSupply = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, DateTime> lastRevert = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private static object lastBehaviour;
        private static bool failed;

        // World production around 2020, tonnes a year, of what each resource stands for at its price (README table).
        private const string DefaultVolumes =
            "id_resource_fuel: 4000000000, id_resource_oxygen: 300000000, id_resource_hydrogen: 90000000, " +
            "id_resource_nitrogen: 150000000, id_resource_co2: 230000000, id_resource_water: 4000000000000, " +
            "id_resource_volatile: 500000000, id_resource_noblegas: 600, id_resource_hel3: 1000, " +
            "id_resource_metal: 65000000, id_resource_steel: 1880000000, id_resource_raremetal: 3000000, " +
            "id_resource_alloy: 500000, id_resource_silicon: 8000000, id_resource_glass: 150000000, " +
            "id_resource_plastic: 370000000, id_resource_chips: 10000000, id_resource_uran: 60000, " +
            "id_resource_supply: 600000000";

        internal static void Bind(ConfigFile cfg)
        {
            Enabled = cfg.Bind("Market", "Enabled", true,
                "The World Government's market on Earth stands for the world economy: its offers are sized from world " +
                "production, it never runs out, and a trade moves the price in proportion to world production. false = " +
                "vanilla (offers sized from the last trade, a finite stock).");
            Volumes = cfg.Bind("Market", "WorldTonnesPerYear", DefaultVolumes,
                "resource id: tonnes a year, ... World production (for helium-3: world demand) of what the resource stands " +
                "for. Resources not listed keep the vanilla market.");
            OfferShare = cfg.Bind("Market", "OfferShare", 0.01f,
                "Largest World Government offer, as a share of a year of world production (0.01 = 3.65 days of it). An " +
                "offer is posted again the day after a trade. Offers are capped at 500 million tonnes.");
            DepthShare = cfg.Bind("Market", "DepthShare", 0.1f,
                "Trade size, as a share of a year of world production, that moves the price halfway to the offer price " +
                "(times the resource's price-change multiplier, about 2). Larger = steadier prices.");
            RevertHalfLifeDays = cfg.Bind("Market", "RevertHalfLifeDays", 180f,
                "Days for a price on Earth to come back halfway to its base price. 0 = never (vanilla).");
            NoSupply = cfg.Bind("Market", "NoSupply", "id_resource_hel3",
                "Resources the world does not produce: the World Government buys them at world scale but sells only what " +
                "it has bought.");
            GovernmentMoney = cfg.Bind("Market", "GovernmentMoney", 1e13f,
                "The World Government's money is kept at least at this amount, so its buy offers are never limited by " +
                "its cash.");

            ResearchRules.ParseMap("[Market] WorldTonnesPerYear", Volumes.Value, perYear, 1.0, false);
            noSupply.Clear();
            foreach (string part in (NoSupply.Value ?? "").Split(','))
                if (part.Trim().Length > 0) noSupply.Add(part.Trim());
        }

        // ---- reflection (private members of the game's market) ----

        private static bool resolved, resolvedOk;
        private static PropertyInfo pCompany;
        private static FieldInfo fMarketConfig, fPriceData, fClearing;
        private static MethodInfo mPriceEntry;

        private static bool Resolve()
        {
            if (resolved) return resolvedOk;
            resolved = true;
            Type tBehaviour = AccessTools.TypeByName("AI.CompanyBehaviour");
            Type tManager = typeof(Manager.MarketOfferManager);
            pCompany = tBehaviour != null ? AccessTools.Property(tBehaviour, "Company") : null;
            fMarketConfig = AccessTools.Field(tManager, "marketConfig");
            fPriceData = AccessTools.Field(tManager, "resourceMarketPriceData");
            if (fPriceData != null)
            {
                mPriceEntry = AccessTools.Method(fPriceData.FieldType, "GetResourceMarketPriceDataPerObjectPerRD",
                    new[] { typeof(ScriptableObjectScripts.ResourceDefinition), typeof(Game.Info.ObjectInfo) });
                if (mPriceEntry != null) fClearing = AccessTools.Field(mPriceEntry.ReturnType, "marketClearingPrice");
            }
            resolvedOk = pCompany != null && fMarketConfig != null && fPriceData != null && mPriceEntry != null && fClearing != null;
            if (!resolvedOk) Plugin.Log.LogError("World market: game members not found; the market stays vanilla.");
            return resolvedOk;
        }

        internal static MethodBase BehaviourMethod(string name)
        {
            Type t = AccessTools.TypeByName("AI.CompanyBehaviour");
            return t != null ? AccessTools.Method(t, name) : null;
        }

        // The clearing-price record of a resource on a body (created by the game when missing).
        private static object PriceEntry(ScriptableObjectScripts.ResourceDefinition rd, Game.Info.ObjectInfo where)
        {
            Manager.MarketOfferManager m = Manager.MarketOfferManager.Instance;
            if (m == null) return null;
            m.GetMarketClearingPrice(rd, where); // creates the price data when it does not exist yet
            object data = fPriceData.GetValue(m);
            return data != null ? mPriceEntry.Invoke(data, new object[] { rd, where }) : null;
        }

        private static bool Volume(ScriptableObjectScripts.ResourceDefinition rd, out double tonnesPerYear)
        {
            tonnesPerYear = 0;
            return rd != null && perYear.TryGetValue(rd.ID ?? "", out tonnesPerYear) && tonnesPerYear > 0;
        }

        private static Game.Info.ObjectInfo WorldBody()
        {
            Manager.GameManager g = Manager.GameManager.Instance;
            Game.Company wg = g != null ? g.WorldGovernmentCompany : null;
            return wg != null ? wg.mainObjectInfo : null;
        }

        internal static void Fail(string what, Exception e)
        {
            if (failed) return;
            failed = true;
            Plugin.Log.LogError("World market: " + what + " failed (logged once): " + e);
        }

        // ---- before the World Government posts its offers ----

        internal static void BeforeOffers(object behaviour, ScriptableObjectScripts.ResourceDefinition single)
        {
            if (!Enabled.Value || !Resolve()) return;
            Game.Company wg = pCompany.GetValue(behaviour, null) as Game.Company;
            if (wg == null || wg.Definition == null || !wg.Definition.IsWorldGovernment) return;
            Game.Info.ObjectInfo earth = wg.mainObjectInfo;
            Game.ObjectInfoDataScripts.ObjectInfoData stock = earth != null ? earth.GetObjectInfoData(wg) : null;
            Manager.MarketOfferManager manager = Manager.MarketOfferManager.Instance;
            if (stock == null || manager == null || stock.ListRowResourcesData == null) return;
            Data.ScriptableObject.Market.MarketConfig mc = fMarketConfig.GetValue(manager) as Data.ScriptableObject.Market.MarketConfig;
            if (mc == null) return;

            bool firstTime = !ReferenceEquals(behaviour, lastBehaviour); // another game was loaded
            if (firstTime)
            {
                lastBehaviour = behaviour;
                lastRevert.Clear();
            }

            double floor = GovernmentMoney.Value;
            if (wg.MoneyController != null && wg.MoneyController.CurrentMoney < floor)
                wg.MoneyController.AddMoney(floor - wg.MoneyController.CurrentMoney, false);

            double maxMult = Math.Max(1e-6, mc.MaxResourceMultiplier);
            double minAmount = Math.Max(1.0, mc.MinAmountInOffer);
            DateTime now = Manager.TimeController.Instance.CurrentTime;
            List<string> report = firstTime ? new List<string>() : null;

            foreach (Game.UI.Windows.Elements.ObjectInfoElements.RowResourcesData row in stock.ListRowResourcesData)
            {
                ScriptableObjectScripts.ResourceDefinition rd = row != null ? row.ResourcesType : null;
                double tonnes;
                if (!Volume(rd, out tonnes)) continue;
                if (single != null && rd != single) continue;

                // Offer size: the vanilla code draws it between last x minResourceMultiplier and last x maxResourceMultiplier.
                double offer = Math.Floor(Math.Max(minAmount, Math.Min(MaxOffer, tonnes * OfferShare.Value)));
                earth.GetResourceMarketData(rd).lastFulfilledOfferAmount = offer / maxMult;

                bool supplied = !noSupply.Contains(rd.ID);
                if (supplied && row.Value != 2.0 * offer) row.Value = 2.0 * offer;

                Revert(rd, earth, now);

                if (report != null)
                    report.Add(rd.ID.Replace("id_resource_", "") + " " + Econ.FormatMoney(offer) + " t" + (supplied ? "" : " (buys only)"));
            }
            if (report != null && single == null)
                Plugin.Log.LogInfo("World market: largest World Government offers on " + earth.ObjectName + ": " + string.Join(", ", report.ToArray()));
            else if (report != null) lastBehaviour = null; // a single-resource refresh came first: report at the full one
        }

        // The price comes back to the base price: supply and demand elsewhere in the world adjust.
        private static void Revert(ScriptableObjectScripts.ResourceDefinition rd, Game.Info.ObjectInfo earth, DateTime now)
        {
            double halfLife = RevertHalfLifeDays.Value;
            DateTime last;
            bool known = lastRevert.TryGetValue(rd.ID, out last);
            lastRevert[rd.ID] = now;
            if (!known || halfLife <= 0) return;
            double days = (now - last).TotalDays;
            if (days <= 0) return;
            object entry = PriceEntry(rd, earth);
            if (entry == null) return;
            double basePrice = rd.MarketClearingPriceBase;
            double price = (double)fClearing.GetValue(entry);
            if (basePrice <= 0 || double.IsNaN(price) || double.IsInfinity(price)) return;
            fClearing.SetValue(entry, basePrice + (price - basePrice) * Math.Pow(0.5, days / halfLife));
        }

        // ---- a trade on Earth: price impact at world scale ----

        // Returns the clearing price before the trade, or NaN when the vanilla rule applies.
        internal static double PriceBefore(Game.ObjectInfoDataScripts.Offer offer)
        {
            double tonnes;
            if (!Enabled.Value || !Resolve() || offer == null || !Volume(offer.Rd, out tonnes)) return double.NaN;
            Game.Info.ObjectInfo earth = WorldBody();
            if (earth == null || offer.WhereOffer != earth) return double.NaN;
            object entry = PriceEntry(offer.Rd, earth);
            return entry != null ? (double)fClearing.GetValue(entry) : double.NaN;
        }

        internal static void PriceAfter(Game.ObjectInfoDataScripts.Offer offer, double quantity, double before)
        {
            double tonnes;
            if (double.IsNaN(before) || !Volume(offer.Rd, out tonnes) || quantity <= 0) return;
            object entry = PriceEntry(offer.Rd, offer.WhereOffer);
            if (entry == null) return;
            double depth = Math.Max(1.0, tonnes * DepthShare.Value);
            double step = Math.Min(1.0, quantity / (quantity + depth) * offer.Rd.PriceChangeMultiplier);
            fClearing.SetValue(entry, before + step * (offer.PricePerUnit - before));
        }
    }

    // The World Government posts its offers: on a cycle for every resource, and the day after a trade for that resource.
    [HarmonyPatch]
    internal static class WorldMarketOffersPatch
    {
        private static MethodBase TargetMethod() { return WorldMarket.BehaviourMethod("TriggerPriceChanges"); }

        private static void Prefix(object __instance, ScriptableObjectScripts.ResourceDefinition __0)
        {
            try { WorldMarket.BeforeOffers(__instance, __0); }
            catch (Exception e) { WorldMarket.Fail("sizing the offers", e); }
        }
    }

    // A trade (whole or partial) moves the clearing price.
    [HarmonyPatch(typeof(Manager.MarketOfferManager), "OfferOnOnPartComplete")]
    internal static class WorldMarketPricePatch
    {
        private static void Prefix(Game.ObjectInfoDataScripts.Offer __0, out double __state)
        {
            __state = double.NaN;
            try { __state = WorldMarket.PriceBefore(__0); }
            catch (Exception e) { WorldMarket.Fail("reading the price", e); }
        }

        private static void Postfix(Game.ObjectInfoDataScripts.Offer __0, double __1, double __state)
        {
            try { WorldMarket.PriceAfter(__0, __1, __state); }
            catch (Exception e) { WorldMarket.Fail("the price change", e); }
        }
    }

    // Offer rows print the amount as a raw integer ("18800000"). Use the short format ("18.8M").
    [HarmonyPatch]
    internal static class OfferAmountTextPatch
    {
        private static FieldInfo fText, fOffer;
        private static PropertyInfo pText;

        private static IEnumerable<MethodBase> TargetMethods()
        {
            Type t = AccessTools.TypeByName("Game.UI.Windows.Elements.MarketOfferElements.OfferUIRow");
            fText = AccessTools.Field(t, "countToBuySellText");
            fOffer = AccessTools.Field(t, "offer");
            foreach (string name in new[] { "SetData", "OfferOnOnPartComplete" })
            {
                MethodInfo m = AccessTools.Method(t, name);
                if (m != null) yield return m;
            }
        }

        private static void Postfix(object __instance)
        {
            try
            {
                Game.ObjectInfoDataScripts.Offer offer = fOffer.GetValue(__instance) as Game.ObjectInfoDataScripts.Offer;
                object text = fText.GetValue(__instance); // TextMeshProUGUI, by reflection (no TextMeshPro reference)
                if (offer == null || text == null || offer.CountLeft < 100000) return;
                if (pText == null) pText = AccessTools.Property(text.GetType(), "text");
                pText.SetValue(text, Econ.FormatMoney(offer.CountLeft), null);
            }
            catch (Exception e) { WorldMarket.Fail("formatting an offer amount", e); }
        }
    }
}
