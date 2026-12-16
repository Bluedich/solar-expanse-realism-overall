// Market purchases: the player buys only what there is room for, and pays only for that.
//
//   - The market's take-offer dialog: the amount is capped at the room, as the game caps it at the free battery
//     space for energy; with no room at all its Accept button is greyed out, the reason in its tooltip
//     (Offer.CanFullFill, which the dialog asks).
//   - The "buy on market" button for a building or vehicle waiting for materials: greyed out, with the reason, when
//     what it would buy does not fit where it is delivered (SpaceCraftConstructionWindow.CanIBuyOnMarket).
//   - Every purchase (Offer.FullFill: the dialog, the construction button): the amount is cut to the room before
//     the money is taken.
// A sale to the market (the offer buys) frees room and is not touched. C# 5 (see build.ps1).

using System;
using Game.Info;
using Game.ObjectInfoDataScripts;
using Game.UI.Windows.Elements.SpaceCraftConstructElements;
using HarmonyLib;
using ScriptableObjectScripts;

namespace RealisticStorage
{
    internal static class Purchases
    {
        private const double Tol = 0.5;   // tonnes

        // Where an offer delivers to the company buying from it, if the limit applies there; else null.
        private static ObjectInfoData Destination(Offer o, Game.Company c, out int k)
        {
            k = -1;
            if (o == null || o.BuySell || c == null || !c.IsPlayer) return null;   // BuySell: the offer buys (a sale)
            ObjectInfo where = o.WhereOffer;
            ObjectInfoData d = where == null ? null : where.GetObjectInfoData(c);
            if (!Storage.LimitsPurchases(d)) return null;   // also during a new game's grace period
            k = Storage.ClassOf(o.Rd);
            return k < 0 ? null : d;
        }

        private static string NoRoom(ObjectInfoData d, int k, double room)
        {
            return "<color=#FF9060>Storage at " + Storage.Where(d) + ": room for " + Storage.F0(Math.Max(0, Math.Floor(room))) + " t of " +
                Storage.ClassNames[k].ToLowerInvariant() + " (buildings and parked ships). Build storage or park a ship there first.</color>";
        }

        // Every purchase: cut to the room before the money is taken.
        [HarmonyPatch(typeof(Offer), "FullFill")]
        internal static class FullFillPatch
        {
            private static bool failed;

            private static bool Prefix(Offer __instance, Game.Company __0, ref double __1, ref bool __result)
            {
                if (failed) return true;
                try
                {
                    int k;
                    ObjectInfoData d = Destination(__instance, __0, out k);
                    if (d == null) return true;
                    double room = Storage.Room(d, k);
                    if (__1 <= room + 1e-6) return true;
                    if (room < 1e-3)
                    {
                        Plugin.Log.LogInfo("Storage: purchase of " + Storage.F1(__1) + " t of " + Name(__instance) + " at " + Storage.Where(d) + " refused, no room.");
                        __result = false;
                        return false;
                    }
                    Plugin.Log.LogInfo("Storage: purchase of " + Storage.F1(__1) + " t of " + Name(__instance) + " at " + Storage.Where(d) +
                        " cut to the room, " + Storage.F1(room) + " t.");
                    __1 = room;
                    return true;
                }
                catch (Exception e)
                {
                    failed = true;
                    Plugin.Log.LogError("Storage: purchase limit failed, turned off for this session: " + e);
                    return true;
                }
            }
        }

        private static string Name(Offer o)
        {
            ResourceDefinition rd = o.Rd;
            return rd == null ? "?" : rd.ID ?? "?";
        }

        // The take-offer dialog's Accept button (and its tooltip).
        [HarmonyPatch(typeof(Offer), "CanFullFill", new[] { typeof(Game.Company), typeof(float), typeof(string) },
            new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out })]
        internal static class CanFullFillPatch
        {
            private static bool failed;

            private static void Postfix(Offer __instance, Game.Company __0, float __1, ref string __2, ref bool __result)
            {
                if (failed || !__result) return;
                try
                {
                    int k;
                    ObjectInfoData d = Destination(__instance, __0, out k);
                    if (d == null) return;
                    double room = Storage.Room(d, k);
                    if (__1 <= room + Tol) return;
                    __result = false;
                    __2 = NoRoom(d, k, room);
                }
                catch (Exception e)
                {
                    failed = true;
                    Plugin.Log.LogError("Storage: purchase check failed, turned off for this session: " + e);
                }
            }
        }

        // The take-offer dialog's amount: capped at the room (whole tonnes), as the game caps energy at the battery space.
        // UpdateTextPrice runs after the dialog has set its amount, on every edit and toggle.
        [HarmonyPatch]
        internal static class DialogAmountPatch
        {
            private static bool failed;
            private static Type dialog;
            private static System.Reflection.FieldInfo fOffer, fCount, fInput, fGuard;

            private static System.Reflection.MethodBase TargetMethod()
            {
                dialog = AccessTools.TypeByName("Game.UI.Windows.Windows.TakeOfferDialog");
                fOffer = AccessTools.Field(dialog, "offer");
                fCount = AccessTools.Field(dialog, "count");
                fInput = AccessTools.Field(dialog, "inputAmount");
                fGuard = AccessTools.Field(dialog, "onInputChangeOn");
                return AccessTools.Method(dialog, "UpdateTextPrice");
            }

            private static void Prefix(object __instance)
            {
                if (failed) return;
                try
                {
                    Manager.GameManager gm = MonoBehaviourSingleton<Manager.GameManager>.Instance;
                    int k;
                    ObjectInfoData d = Destination(fOffer.GetValue(__instance) as Offer, gm == null ? null : gm.Player, out k);
                    if (d == null) return;
                    double room = Math.Floor(Storage.Room(d, k) + 1e-6);
                    int count = (int)fCount.GetValue(__instance);
                    if (room < 1 || count <= room) return;   // no room: CanFullFill greys the button out
                    int capped = (int)Math.Min(room, int.MaxValue);
                    fCount.SetValue(__instance, capped);
                    TMPro.TMP_InputField input = fInput.GetValue(__instance) as TMPro.TMP_InputField;
                    if (input == null) return;
                    bool guard = (bool)fGuard.GetValue(__instance);
                    fGuard.SetValue(__instance, true);   // the dialog's own guard: no OnInputChange for this edit
                    try { input.text = capped.ToString(); }
                    finally { fGuard.SetValue(__instance, guard); }
                }
                catch (Exception e)
                {
                    failed = true;
                    Plugin.Log.LogError("Storage: purchase amount cap failed, turned off for this session: " + e);
                }
            }
        }

        // The "buy on market" button of a building or vehicle waiting for materials.
        [HarmonyPatch(typeof(Game.UI.Windows.Windows.SpaceCraftConstructionWindow), "CanIBuyOnMarket")]
        internal static class ConstructionBuyPatch
        {
            private static bool failed;

            private static void Postfix(ResourcePrice __0, ObjectInfo __1, ref string __3, ref bool __result)
            {
                if (failed || !__result || __0 == null || __1 == null) return;
                try
                {
                    Manager.GameManager gm = MonoBehaviourSingleton<Manager.GameManager>.Instance;
                    Game.Company c = gm == null ? null : gm.Player;
                    ObjectInfoData d = c == null ? null : __1.GetObjectInfoData(c);
                    if (!Storage.LimitsPurchases(d) || __0.ListResources == null) return;
                    double[] add = new double[Storage.NClass];
                    foreach (ResourcePriceOne r in __0.ListResources)
                    {
                        int k = r == null ? -1 : Storage.ClassOf(r.ResourceDefinition);
                        if (k >= 0 && r.Price > 0) add[k] += r.Price;
                    }
                    double[] cap = Storage.Capacity(d), s = Storage.Stock(d);
                    double[] s1 = (double[])s.Clone();
                    for (int k = 0; k < Storage.NClass; k++) s1[k] += add[k];
                    double over = Storage.Excess(cap, s1) - Storage.Excess(cap, s);
                    if (over <= Tol) return;
                    __result = false;
                    __3 = "<color=#FF9060>Storage at " + Storage.Where(d) + ": no room for " + Storage.F0(over) +
                        " t of these materials (buildings and parked ships). Build storage or park a ship there first.</color>";
                }
                catch (Exception e)
                {
                    failed = true;
                    Plugin.Log.LogError("Storage: construction purchase check failed, turned off for this session: " + e);
                }
            }
        }
    }
}
