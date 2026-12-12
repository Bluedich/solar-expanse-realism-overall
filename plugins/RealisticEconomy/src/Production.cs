// Realistic Economy - production: what launch vehicles and spacecraft are built from (ship recipes, materials
// x BuildMaterialScale) and the build rules (BuildRules.cs: build time, Improved Stack Assembly, Solex). Moved
// here from Realistic Spacecraft (the user's decision) so that the whole build rule, price, materials, time and
// per-flight fees, lives in one plugin. Run() is called from the update pass before the money values are set,
// so the money part is always computed from the final materials. Written for C# 5.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace RealisticEconomy
{
    internal static class Production
    {
        internal static readonly Dictionary<string, Dictionary<string, double>> ShipRecipes = new Dictionary<string, Dictionary<string, double>>();
        internal static readonly HashSet<string> StripFromParts = new HashSet<string>();
        private static readonly HashSet<string> logged = new HashSet<string>();

        // Total build materials per completed ship design (~2x dry mass: typical aerospace buy-to-fly ratio),
        // split by what the ship is really made of. Vanilla piled 20 t of steel into a 1 t probe bus.
        private static readonly string[][] DefaultShipRecipes =
        {
            new[] { "spacecraft_chem_small", "metal:1.2, alloy:0.3, chips:0.1, raremetal:0.05", "Iris (0.9 t dry). Vanilla: steel 20." },
            new[] { "spacecraft_chem_large", "steel:220, alloy:20, glass:15, chips:5, raremetal:5, plastic:5", "Stratos (120 t dry, stainless + heat-shield tiles). Vanilla: steel 120, raremetal 20, plastic 20." },
            new[] { "spacecraft_chem_mid2", "metal:5, silicon:2, glass:1, chips:1, raremetal:1, plastic:1", "Selene (6 t dry, solar-electric). Vanilla: steel 30, chips 5." },
            new[] { "spacecraft_electric_metis", "metal:1, silicon:0.4, chips:0.3, glass:0.2, raremetal:0.1", "Metis (1.2 t ion probe). Vanilla: steel 3." },
            new[] { "spacecraft_electric_small", "metal:120, steel:40, alloy:30, plastic:20, chips:10, raremetal:10, uran:5, glass:5", "Hermes (150 t, reactor + ring habitat). Vanilla: steel 100, raremetal 40, chips 25, uran 10." },
            new[] { "spacecraft_electric_mid", "metal:100, steel:60, alloy:40, raremetal:15, chips:10, plastic:10, uran:8", "Hecate (150 t nuclear-electric). Vanilla: steel 100, chips 40, uran 10." },
            new[] { "spacecraft_nuke_small", "metal:250, steel:50, alloy:40, plastic:30, chips:10, uran:5, glass:5", "Prometheus (220 t, aluminium LH2 tanks, reactor). Vanilla: steel 100, uran 50, raremetal 30." },
            new[] { "spacecraft_nuke_mid", "metal:300, steel:80, alloy:80, plastic:40, raremetal:20, uran:15, chips:15, glass:10", "Hephaistos (300 t gas core). Vanilla: steel 100, chips 25, uran 50." },
            new[] { "spacecraft_nuke_large", "metal:400, steel:200, alloy:150, plastic:50, raremetal:40, uran:40, chips:20", "Ariane (500 t). Vanilla: steel 150, alloy 50, uran 100, chips 40." },
            new[] { "spacecraft_nuke_nolv", "steel:1800, metal:600, alloy:300, plastic:100, uran:100, raremetal:50, chips:30", "Cronos (1,500 t Orion: steel pusher plate and absorbers). Vanilla: steel 400, plastic 400, uran 200." },
            new[] { "spacecraft_fusion_small", "metal:500, alloy:300, steel:200, raremetal:150, plastic:60, chips:40, glass:20", "Nike (600 t; superconducting magnets). Vanilla: steel 300, alloy 100, chips 50, hel3 50." },
            new[] { "spacecraft_fusion_mid", "metal:700, alloy:400, steel:250, raremetal:200, plastic:80, chips:50, glass:20", "Sirius (800 t). Vanilla: alloy 200, plastic 400, chips 50, hel3 150." },
            new[] { "spacecraft_fusion_large", "metal:1200, alloy:800, steel:500, raremetal:400, plastic:150, chips:100, glass:50", "Zeus (1,500 t). Vanilla: alloy 500, plastic 500, chips 100, hel3 400." },
            new[] { "spacecraft_asteroid_puller", "steel:4000, alloy:1000, raremetal:500, chips:200", "Atlas (5,500 t). Vanilla: same plus 500 t of helium-3 (fuel, not a material)." },
            new[] { "spacecraft_sail_small", "plastic:1.5, metal:0.5, chips:0.1", "Daedalus sail (1 t): aluminised polymer film. Vanilla: plastic 120, metal 20." },
            new[] { "spacecraft_sail_mid", "plastic:12, metal:6, chips:0.5", "Talos sail (10 t). Vanilla: plastic 250, steel 50." },
            new[] { "spacecraft_sail_long", "plastic:18, metal:9, chips:1", "Zephyr sail (15 t). Vanilla: raremetal 200, chips 25." },
        };

        internal static void Bind(ConfigFile cfg)
        {
            foreach (string[] d in DefaultShipRecipes)
            {
                string v = cfg.Bind("ShipRecipes", d[0], d[1], d[2] + "  Format: resource:tonnes, comma-separated " +
                    "(resource = id without the id_resource_ prefix). This is the whole ship's recipe; parts' own costs are subtracted.").Value;
                Dictionary<string, double> r = new Dictionary<string, double>();
                foreach (string part in v.Split(','))
                {
                    string[] kv = part.Trim().Split(':');
                    double amount;
                    if (kv.Length == 2 && double.TryParse(kv[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out amount))
                        r["id_resource_" + kv[0].Trim()] = amount;
                }
                if (r.Count > 0) ShipRecipes[d[0]] = r;
            }
            foreach (string x in cfg.Bind("ShipRecipes", "StripFromParts", "hel3",
                "Resources removed from every spacecraft part and hull recipe (helium-3 is fuel, not a building material; at " +
                "real prices it would add billions to fusion ships).").Value.Split(','))
                if (x.Trim().Length > 0) StripFromParts.Add("id_resource_" + x.Trim());

            BuildRules.Bind(cfg);
        }

        // ---- shared helpers (also used by BuildRules) ----
        private static bool resolved;
        private static Type tComp, tShip, tRd, tUnlock;
        private static FieldInfo fShipHull, fRdList, fRdSingle;
        private static PropertyInfo pId;

        private static void Resolve()
        {
            if (resolved) return;
            resolved = true;
            tComp = AccessTools.TypeByName("Game.ObjectInfoDataScripts.SpaceComponent");
            tShip = AccessTools.TypeByName("Data.ScriptableObject.SpacecraftType");
            tRd = AccessTools.TypeByName("ScriptableObjectScripts.ResearchDefinition");
            fShipHull = AccessTools.Field(tShip, "hull");
            fRdList = AccessTools.Field(tRd, "unlockDataList");
            fRdSingle = AccessTools.Field(tRd, "unlockData");
            pId = AccessTools.Property(AccessTools.TypeByName("Data.ScriptableObject.MyIDScriptableObject"), "ID");
        }

        internal static string Id(object o)
        {
            Resolve();
            try { return (string)pId.GetValue(o, null); } catch { return null; }
        }

        internal static IEnumerable<object> UnlocksOf(object rd)
        {
            Resolve();
            object single = fRdSingle != null ? fRdSingle.GetValue(rd) : null;
            if (single != null) yield return single;
            IEnumerable many = fRdList != null ? fRdList.GetValue(rd) as IEnumerable : null;
            if (many == null) yield break;
            foreach (object u in many)
                if (u != null && !ReferenceEquals(u, single)) yield return u;
        }

        // Called from the update pass (ApplyPatch), before Econ.ApplyAll.
        internal static void Run()
        {
            Resolve();
            try { RunRecipes(); }
            catch (Exception ex) { Plugin.Log.LogError("Ship recipes failed: " + ex); }
            BuildRules.Run();
        }

        // ---- ship recipes ----
        private static Type tPrice, tPriceOne, tRes, tCount;
        private static FieldInfo fHullPrice, fPriceList, fOneAmount, fCompPrice, fPartComp, fPartCount, fShipPrice, fLvPrice;
        private static PropertyInfo pOneRes;
        private static ConstructorInfo ctorOne;
        private static MethodInfo mHullParts;

        private static bool ResolveRecipes()
        {
            if (ctorOne != null) return true;
            tPrice = AccessTools.TypeByName("Game.UI.Windows.Elements.SpaceCraftConstructElements.ResourcePrice");
            tPriceOne = AccessTools.TypeByName("Game.UI.Windows.Elements.SpaceCraftConstructElements.ResourcePriceOne");
            tRes = AccessTools.TypeByName("ScriptableObjectScripts.ResourceDefinition");
            tCount = AccessTools.TypeByName("Game.ObjectInfoDataScripts.SpaceComponentCount");
            Type tHull = AccessTools.TypeByName("Game.ObjectInfoDataScripts.Hull");
            fHullPrice = AccessTools.Field(tHull, "priceBase");
            fShipPrice = AccessTools.Field(tShip, "priceBase");
            fLvPrice = AccessTools.Field(typeof(Data.ScriptableObject.LaunchVehicleType), "priceBase");
            fPriceList = AccessTools.Field(tPrice, "listResources");
            fOneAmount = AccessTools.Field(tPriceOne, "price");
            pOneRes = AccessTools.Property(tPriceOne, "ResourceDefinition");
            fCompPrice = AccessTools.Field(tComp, "buildCost");
            fPartComp = AccessTools.Field(tCount, "spaceComponent");
            fPartCount = AccessTools.Field(tCount, "count");
            mHullParts = AccessTools.Method(tHull, "get_AllSpaceComponentCount");
            ctorOne = AccessTools.Constructor(tPriceOne, new[] { tRes, typeof(double) });
            if (ctorOne == null || fPriceList == null || fHullPrice == null || pOneRes == null)
            {
                Plugin.Log.LogError("Ship recipe fields not found; recipes not applied.");
                ctorOne = null;
                return false;
            }
            return true;
        }

        private static string ResId(object res)
        {
            try { PropertyInfo p = res.GetType().GetProperty("ID"); return p != null ? Convert.ToString(p.GetValue(res, null)) : null; }
            catch { return null; }
        }

        private static Dictionary<string, double> Contents(object price)
        {
            Dictionary<string, double> d = new Dictionary<string, double>();
            IList list = price != null ? fPriceList.GetValue(price) as IList : null;
            if (list == null) return d;
            foreach (object one in list)
            {
                object res = null;
                try { res = pOneRes.GetValue(one, null); } catch { }
                string id = res != null ? ResId(res) : null;
                if (id == null) continue;
                double a;
                d.TryGetValue(id, out a);
                d[id] = a + Convert.ToDouble(fOneAmount.GetValue(one));
            }
            return d;
        }

        private static bool SameContents(Dictionary<string, double> a, Dictionary<string, double> b)
        {
            if (a.Count != b.Count) return false;
            foreach (KeyValuePair<string, double> kv in a)
            {
                double v;
                if (!b.TryGetValue(kv.Key, out v) || Math.Abs(v - kv.Value) > 1e-6 * Math.Max(1.0, Math.Abs(v))) return false;
            }
            return true;
        }

        private static void SetContents(object price, Dictionary<string, double> want, Dictionary<string, object> resById)
        {
            IList list = fPriceList.GetValue(price) as IList;
            if (list == null) return;
            list.Clear();
            foreach (KeyValuePair<string, double> kv in want)
            {
                object res;
                if (kv.Value <= 0 || !resById.TryGetValue(kv.Key, out res)) continue;
                list.Add(ctorOne.Invoke(new object[] { res, kv.Value }));
            }
        }

        private static void StripPrice(object price, Dictionary<string, object> resById, string label)
        {
            if (price == null || StripFromParts.Count == 0) return;
            Dictionary<string, double> have = Contents(price);
            bool any = false;
            foreach (string id in StripFromParts) if (have.Remove(id)) any = true;
            if (!any) return;
            SetContents(price, have, resById);
            if (logged.Add(label + "#strip")) Plugin.Log.LogInfo(label + ": removed " + string.Join(", ", new List<string>(StripFromParts).ToArray()));
        }

        // ---- build materials x BuildMaterialScale, for recipes that do not come from [ShipRecipes] ----
        // A recipe is multiplied when it is not the one written last: on first sight, or after Teddit set it again
        // from its YAML on a game load. Keyed by the price object, so a recipe shared by two vehicles is scaled once.
        private sealed class RefComparer : IEqualityComparer<object>
        {
            public new bool Equals(object a, object b) { return ReferenceEquals(a, b); }
            public int GetHashCode(object o) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o); }
        }
        private static readonly Dictionary<object, string> lastRecipe = new Dictionary<object, string>(new RefComparer());

        private static string Signature(Dictionary<string, double> d)
        {
            List<string> keys = new List<string>(d.Keys);
            keys.Sort(StringComparer.Ordinal);
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (string k in keys) sb.Append(k).Append('=').Append(d[k].ToString("R", CultureInfo.InvariantCulture)).Append(';');
            return sb.ToString();
        }

        private static void ScaleMaterials(object price, string label)
        {
            double k = BuildRules.MaterialScale;
            if (price == null || k == 1.0) return;
            Dictionary<string, double> have = Contents(price);
            if (have.Count == 0) return;
            string last;
            if (lastRecipe.TryGetValue(price, out last) && last == Signature(have)) return;
            IList list = fPriceList.GetValue(price) as IList;
            if (list == null) return;
            foreach (object one in list)
                if (one != null) fOneAmount.SetValue(one, Convert.ToDouble(fOneAmount.GetValue(one)) * k);
            lastRecipe[price] = Signature(Contents(price));
            if (logged.Add(label + "#materials"))
                Plugin.Log.LogInfo(label + ": build materials x" + k.ToString(CultureInfo.InvariantCulture));
        }

        internal static void RunRecipes()
        {
            if (!ResolveRecipes()) return;
            if (fLvPrice != null)
                foreach (UnityEngine.Object lv in Resources.FindObjectsOfTypeAll(typeof(Data.ScriptableObject.LaunchVehicleType)))
                    if (!BuildRules.IsPlaceholder(Id(lv))) ScaleMaterials(fLvPrice.GetValue(lv), Id(lv));
            Dictionary<string, object> resById = new Dictionary<string, object>();
            foreach (UnityEngine.Object r in Resources.FindObjectsOfTypeAll(tRes))
            {
                string id = ResId(r);
                if (id != null) resById[id] = r;
            }
            foreach (UnityEngine.Object c in Resources.FindObjectsOfTypeAll(tComp))
                StripPrice(fCompPrice.GetValue(c), resById, "Part " + Id(c));

            foreach (UnityEngine.Object s in Resources.FindObjectsOfTypeAll(tShip))
            {
                string id = Id(s);
                object hull = fShipHull.GetValue(s);
                if (id == null) continue;
                bool placeholder = BuildRules.IsPlaceholder(id);
                if (hull == null) { if (fShipPrice != null && !placeholder) ScaleMaterials(fShipPrice.GetValue(s), id); continue; }
                object hullPrice = fHullPrice.GetValue(hull);
                if (hullPrice == null) continue;
                Dictionary<string, double> target;
                if (!ShipRecipes.TryGetValue(id, out target))
                {
                    StripPrice(hullPrice, resById, "Hull " + id);
                    if (!placeholder) ScaleMaterials(hullPrice, id);
                    continue;
                }

                // whole-ship recipe (x BuildMaterialScale) minus what the parts already cost
                Dictionary<string, double> want = new Dictionary<string, double>();
                foreach (KeyValuePair<string, double> kv in target) want[kv.Key] = kv.Value * BuildRules.MaterialScale;
                IEnumerable parts = mHullParts != null ? mHullParts.Invoke(hull, null) as IEnumerable : null;
                if (parts != null)
                    foreach (object pc in parts)
                    {
                        object comp = fPartComp.GetValue(pc);
                        if (comp == null) continue;
                        double n = Convert.ToDouble(fPartCount.GetValue(pc));
                        foreach (KeyValuePair<string, double> kv in Contents(fCompPrice.GetValue(comp)))
                        {
                            double w;
                            want.TryGetValue(kv.Key, out w);
                            want[kv.Key] = w - n * kv.Value;
                        }
                    }
                List<string> neg = new List<string>();
                foreach (string k in new List<string>(want.Keys))
                    if (want[k] <= 1e-9) { if (want[k] < -1e-9) neg.Add(k); want.Remove(k); }
                if (neg.Count > 0 && logged.Add(id + "#neg"))
                    Plugin.Log.LogWarning(id + ": its parts already use more " + string.Join(", ", neg.ToArray()) + " than the recipe asks for.");
                if (SameContents(Contents(hullPrice), want)) continue;
                SetContents(hullPrice, want, resById);
                if (logged.Add(id + "#recipe"))
                {
                    List<string> txt = new List<string>();
                    foreach (KeyValuePair<string, double> kv in target) txt.Add(kv.Key.Replace("id_resource_", "") + " " + kv.Value.ToString(CultureInfo.InvariantCulture));
                    Plugin.Log.LogInfo(id + ": recipe set to " + string.Join(", ", txt.ToArray()) +
                        (BuildRules.MaterialScale != 1.0 ? "  (x" + BuildRules.MaterialScale.ToString(CultureInfo.InvariantCulture) + ")" : ""));
                }
            }
        }

    }
}
