// Realistic Spacecraft - BepInEx 5 plugin for Solar Expanse.
//
// Companion of the Teddit mod "Realistic Rockets" (which sets ship masses, tanks and cargo). This plugin
// does what Teddit cannot:
//   1. Engine parts: realistic exhaust velocity and thrust. On completed hull designs the ship's thrust
//      and exhaust velocity come only from its engine part, which Teddit cannot edit.
//   2. Research bonuses: caps the nuclear and fusion exhaust-velocity bonuses (vanilla stacks to +375 %
//      and +425 %, e.g. a solid-core nuclear engine reaching 43 km/s). The game reads these live, so the
//      change also applies to research already completed.
//   3. Unlocks: the game applies a research's unlocks only when it completes; on load it just copies the
//      saved unlock list. So an unlock added to research a company already has (a ship that Realistic
//      Rockets moves onto an older research) never arrives. After each company loads, missing unlocks of its
//      completed research are granted ([Unlocks] ExtraUnlocks adds more).
//      Early creation: Teddit's new ships and research (Hestia, Perseus, Centaur, Artemis) are created before
//      the new-game start save is edited and before companies load, so start rules and saves can refer to them.
//   4. Launch rules: mission-planner fixes for the player's launches (payload and fuel checks, fuel from
//      orbit, no-rocket launches, tooltips). They live in LaunchRules.cs.
//   5. Crew mass: a person aboard a crew module counts 0.1 t of payload instead of vanilla's 1 t.
//      Supplies: a person housed on a body consumes 10 kg of supplies a day (vanilla 0.45 kg); the rates of
//      people without habitat room and of ship crews are scaled by the same factor.
//   6. Build rules: build times and materials x4, Improved Stack Assembly's build bonus, Solex's company
//      bonus, space-module build times, ship build days, the Ctrl+click shortfall fix. They live in
//      BuildRules.cs.
//   7. Ship recipes: whole-ship recipes on hull designs, He-3 removed from parts.
//   8. Cyclical missions carry space modules. They live in CyclicalCargo.cs.
// All values are absolute, so re-applying is harmless. Written for C# 5 (.NET Framework csc.exe).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace RealisticSpacecraft
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "local.solarexpanse.realisticspacecraft";
        public const string Name = "Realistic Spacecraft";
        public const string Version = "1.0.0";

        internal static ManualLogSource Log;
        internal static readonly Dictionary<string, float[]> Engines = new Dictionary<string, float[]>();
        internal static readonly Dictionary<string, float> HullExhaustBase = new Dictionary<string, float>();
        internal static readonly Dictionary<string, float> ExhaustBonus = new Dictionary<string, float>();
        internal static readonly List<string[]> ExtraUnlocks = new List<string[]>(); // research, action, id
        internal static readonly Dictionary<string, Dictionary<string, double>> ShipRecipes = new Dictionary<string, Dictionary<string, double>>();
        internal static readonly HashSet<string> StripFromParts = new HashSet<string>();
        public static double CrewMass = 0.1; // tonnes per person; read by the CrewMassPatch transpiler
        internal static double ColonistSupplyKg = 10; // kg of supplies a housed person consumes a day; 0 = vanilla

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

        private static readonly string[][] DefaultEngines =
        {
            new[] { "eng_chemsmall", "3.27, 19600", "Iris: Fregat S5.92 (storable hypergolic, Isp 333 s, 19.6 kN). Vanilla 3.7, 20000." },
            new[] { "eng_chemhelios", "3.65, 14700000", "Stratos: 3 Raptor Vacuum + 3 sea-level Raptors (~14.7 MN, average Isp ~370 s in vacuum). Vanilla 3.7, 4.8 MN." },
            new[] { "eng_electrichermes", "30, 160", "Hermes: gridded ion engines on a multi-MW reactor (Isp ~3,000 s). Vanilla 20, 160." },
            new[] { "eng_electricmpd", "50, 240", "Hecate: MPD thrusters, upper end of demonstrated MPD exhaust velocity. Vanilla 60, 240." },
            new[] { "eng_nukeprometheus", "9, 1000000", "Prometheus: solid-core NTR, Isp ~920 s (NERVA tested 841 s), Phoebus-class 1 MN. Vanilla 10." },
            new[] { "eng_nukenter", "20, 850000", "Hephaistos: closed-cycle gas core ('nuclear lightbulb'), Isp ~2,000 s. Vanilla 30. Shared with an unbuildable interstellar hull." },
            new[] { "eng_fusionnike", "500, 6000000", "Nike: early D-He3 fusion (published concepts 170-350 km/s, optimistic 500). Vanilla 1000." },
            new[] { "eng_fusionsirius", "1500, 9800000", "Sirius: mature fusion. Vanilla 2400." },
        };

        private static readonly string[][] DefaultBonusCaps =
        {
            new[] { "research_nukeprop_3", "10", "Nuclear Thermal Electric Rocket. Vanilla +100 %." },
            new[] { "research_nukeprop_4", "10", "MPD-based NTER. Vanilla +50 %." },
            new[] { "research_nukeprop_5", "25", "Liquid Core. Vanilla +100 %." },
            new[] { "research_nukeprop_6", "10", "Advanced Liquid Core. Vanilla +50 %." },
            new[] { "research_nukeprop_7", "10", "Closed-Cycle Gas Core. Vanilla +75 %." },
            new[] { "research_fusionprop_1", "40", "Magnetic Spin Alignment. Vanilla +200 %." },
            new[] { "research_fusionprop_2", "25", "Improved Plasma Containment. Vanilla +100 %." },
            new[] { "research_fusionprop_3", "25", "Fuel Injection Optimization. Vanilla +100 %." },
            new[] { "research_fusionprop_4", "10", "Advanced Fusion Propulsion. Vanilla +25 %." },
        };

        private void Awake()
        {
            Log = Logger;
            ConfigEntry<bool> enabled = Config.Bind("General", "Enabled", true, "Turn the plugin on or off (restart the game).");

            foreach (string[] d in DefaultEngines)
            {
                string v = Config.Bind("Engines", d[0], d[1], d[2] + "  Format: exhaustVelocity_km_s, thrust_N.").Value;
                try
                {
                    string[] p = v.Split(',');
                    Engines[d[0]] = new[] { float.Parse(p[0].Trim(), CultureInfo.InvariantCulture), float.Parse(p[1].Trim(), CultureInfo.InvariantCulture) };
                }
                catch { Log.LogError("Bad [Engines] value for " + d[0] + ": " + v); }
            }

            float metis = Config.Bind("Hulls", "spacecraft_electric_metis.exhaustVBase", 10f,
                "Metis shares Selene's 20 km/s Hall engine; +10 gives it Dawn-class ion performance (30 km/s, Isp ~3,000 s).").Value;
            HullExhaustBase["spacecraft_electric_metis"] = metis;

            foreach (string[] d in DefaultBonusCaps)
            {
                float v = Config.Bind("ResearchExhaustBonus", d[0], float.Parse(d[1], CultureInfo.InvariantCulture),
                    d[2] + " Percent added to exhaust velocity. With these values: Prometheus 9 -> 14.9 km/s (liquid-core class), " +
                    "Hephaistos 20 -> 28, Ariane 100 -> 110, Nike 500 -> 1,000, Sirius 1,500 -> 2,625, Zeus 11,000 -> 12,100.").Value;
                ExhaustBonus[d[0]] = v;
            }

            foreach (string[] d in DefaultShipRecipes)
            {
                string v = Config.Bind("ShipRecipes", d[0], d[1], d[2] + "  Format: resource:tonnes, comma-separated " +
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
            foreach (string x in Config.Bind("ShipRecipes", "StripFromParts", "hel3",
                "Resources removed from every spacecraft part and hull recipe (helium-3 is fuel, not a building material; at " +
                "real prices it would add billions to fusion ships).").Value.Split(','))
                if (x.Trim().Length > 0) StripFromParts.Add("id_resource_" + x.Trim());

            string extra = Config.Bind("Unlocks", "ExtraUnlocks",
                "research_sc_centaur:UnlockSpacecraftType:spacecraft_chem_mid, " +
                "research_sc_perseus:UnlockSpacecraftType:spacecraft_chem_lander, " +
                "research_lifesup_1:UnlockSpacecraftType:spacecraft_chem_crewcapsule, " +
                "research_sc_artemis:UnlockSpacecraftType:spacecraft_chem_heavylander",
                "Unlocks granted to every company that has completed the research, on new and loaded games. " +
                "Format research:Action:id, comma-separated. Keep in step with Realistic Rockets' research.yaml. Default: " +
                "the Centaur, Perseus and Artemis researches of the Spacecraft branch -> their ship, Crewed Flight -> the " +
                "Hestia capsule.").Value;
            foreach (string part in extra.Split(','))
            {
                string[] p = part.Trim().Split(':');
                if (p.Length == 3) ExtraUnlocks.Add(new[] { p[0].Trim(), p[1].Trim(), p[2].Trim() });
            }

            CrewMass = Config.Bind("Crew", "MassPerPersonTonnes", 0.1,
                "Payload mass of one person aboard a crew module, in tonnes. Vanilla counts 1 t per person. " +
                "0.1 t is a person with suit and personal effects; the seat is the crew module's own mass and supplies are separate cargo. 1 leaves the game unpatched.").Value;
            if (CrewMass < 0) CrewMass = 0;

            ColonistSupplyKg = Config.Bind("Crew", "ColonistSupplyKgPerDay", 10.0,
                "Supplies one person living in a habitat on a body consumes a day, in kg, before research bonuses, the " +
                "difficulty setting and the body's habitability. Vanilla is 0.45 kg. The consumption of people without " +
                "habitat room and of crews aboard ships is scaled by the same factor. 0 = vanilla.").Value;

            EarlyShips.ModFolder = Config.Bind("Ships", "TedditModFolder", "TedditMods\\RealisticRockets",
                "Folder, under BepInEx\\plugins, of the Teddit mod whose spacecraft.yaml adds new ships (entries with " +
                "cloneFrom). Teddit creates them only after a save has been read on the first load of a game session, " +
                "which is too late for a save that already has such a ship. This plugin has Teddit create them just " +
                "before the save is read. Empty = off.").Value;

            bool launchRules = LaunchRules.Bind(Config);
            BuildRules.Bind(Config);
            CyclicalCargo.Bind(Config);

            if (!enabled.Value) { Log.LogInfo(Name + " disabled in config."); return; }
            Harmony h = new Harmony(Guid);
            List<Type> patches = new List<Type> { typeof(ApplyPatch), typeof(UnlockReconcilePatch), typeof(EarlyShipsPatch) };
            if (CrewMass != 1.0) { patches.Add(typeof(CrewMassPatch)); patches.Add(typeof(CrewMassTextPatch)); }
            if (launchRules) { patches.AddRange(LaunchRules.PatchTypes); LaunchRules.LogApplied(); }
            patches.AddRange(BuildRules.PatchTypes());
            BuildRules.LogApplied();
            patches.AddRange(CyclicalCargo.PatchTypes());
            CyclicalCargo.LogApplied();
            foreach (Type t in patches)
            {
                try { h.PatchAll(t); }
                catch (Exception e) { Log.LogError("Patch " + t.Name + " failed: " + e); }
            }
            try { LeaveFix.Apply(h); } catch (Exception e) { Log.LogError("Leave fix failed: " + e); }
            Log.LogInfo(Name + " " + Version + " loaded.");
        }
    }

    internal static class Apply
    {
        private static bool resolved;
        private static Type tComp, tShip, tRd, tUnlock;
        private static FieldInfo fCompThrust, fCompVe, fShipHull, fHullVe, fRdList, fRdSingle, fUAction, fUBonus, fUParam;
        private static PropertyInfo pId;
        private static readonly HashSet<string> logged = new HashSet<string>();

        private static void Resolve()
        {
            if (resolved) return;
            resolved = true;
            tComp = AccessTools.TypeByName("Game.ObjectInfoDataScripts.SpaceComponent");
            tShip = AccessTools.TypeByName("Data.ScriptableObject.SpacecraftType");
            tRd = AccessTools.TypeByName("ScriptableObjectScripts.ResearchDefinition");
            tUnlock = AccessTools.TypeByName("Game.CompanyScripts.UnlockData");
            fCompThrust = AccessTools.Field(tComp, "thrust");
            fCompVe = AccessTools.Field(tComp, "exhaustV");
            fShipHull = AccessTools.Field(tShip, "hull");
            fHullVe = AccessTools.Field(AccessTools.TypeByName("Game.ObjectInfoDataScripts.Hull"), "exhaustVBase");
            fRdList = AccessTools.Field(tRd, "unlockDataList");
            fRdSingle = AccessTools.Field(tRd, "unlockData");
            fUAction = AccessTools.Field(tUnlock, "actionUnlock");
            fUBonus = AccessTools.Field(tUnlock, "bonus");
            fUParam = AccessTools.Field(tUnlock, "bonusParameter");
            pId = AccessTools.Property(AccessTools.TypeByName("Data.ScriptableObject.MyIDScriptableObject"), "ID");
            foreach (object f in new object[] { fCompThrust, fCompVe, fShipHull, fHullVe, fRdList, fUAction, fUBonus, fUParam, pId })
                if (f == null) Plugin.Log.LogError("A game field/property was not found; part of the plugin will not work.");
        }

        internal static string Id(object o)
        {
            try { return (string)pId.GetValue(o, null); } catch { return null; }
        }

        private static void Set(object owner, FieldInfo f, float value, string label)
        {
            if (owner == null || f == null) return;
            float cur = Convert.ToSingle(f.GetValue(owner));
            if (Math.Abs(cur - value) < 1e-6f * Math.Max(1f, Math.Abs(value))) return;
            f.SetValue(owner, value);
            if (logged.Add(label)) Plugin.Log.LogInfo(label + ": " + cur.ToString(CultureInfo.InvariantCulture) + " -> " + value.ToString(CultureInfo.InvariantCulture));
        }

        internal static void Run()
        {
            Resolve();
            if (tComp != null)
                foreach (UnityEngine.Object c in Resources.FindObjectsOfTypeAll(tComp))
                {
                    float[] e;
                    string id = Id(c);
                    if (id == null || !Plugin.Engines.TryGetValue(id, out e)) continue;
                    Set(c, fCompVe, e[0], id + ".exhaustV");
                    Set(c, fCompThrust, e[1], id + ".thrust");
                }

            if (tShip != null && fShipHull != null && fHullVe != null)
                foreach (UnityEngine.Object s in Resources.FindObjectsOfTypeAll(tShip))
                {
                    float ve;
                    string id = Id(s);
                    if (id == null || !Plugin.HullExhaustBase.TryGetValue(id, out ve)) continue;
                    object hull = fShipHull.GetValue(s); // boxed Hull (or null)
                    if (hull == null) continue;
                    float cur = Convert.ToSingle(fHullVe.GetValue(hull));
                    if (Math.Abs(cur - ve) < 1e-6f) continue;
                    fHullVe.SetValue(hull, ve);      // edits the boxed copy...
                    fShipHull.SetValue(s, hull);     // ...which is written back into the Nullable<Hull>
                    if (logged.Add(id + ".hull.exhaustVBase")) Plugin.Log.LogInfo(id + ".hull.exhaustVBase: " + cur + " -> " + ve);
                }

            try { RunRecipes(); }
            catch (Exception ex) { Plugin.Log.LogError("Ship recipes failed: " + ex); }

            if (tRd != null && fRdList != null)
                foreach (UnityEngine.Object r in Resources.FindObjectsOfTypeAll(tRd))
                {
                    float cap;
                    string id = Id(r);
                    if (id == null || !Plugin.ExhaustBonus.TryGetValue(id, out cap)) continue;
                    foreach (object u in UnlocksOf(r))
                    {
                        if (Convert.ToString(fUAction.GetValue(u)) != "UnlockBonus") continue;
                        if (Convert.ToString(fUBonus.GetValue(u)) != "ComponentExhaustV") continue;
                        Set(u, fUParam, cap, id + " exhaust bonus");
                    }
                }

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
            if (price == null || Plugin.StripFromParts.Count == 0) return;
            Dictionary<string, double> have = Contents(price);
            bool any = false;
            foreach (string id in Plugin.StripFromParts) if (have.Remove(id)) any = true;
            if (!any) return;
            SetContents(price, have, resById);
            if (logged.Add(label + "#strip")) Plugin.Log.LogInfo(label + ": removed " + string.Join(", ", new List<string>(Plugin.StripFromParts).ToArray()));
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
                if (!Plugin.ShipRecipes.TryGetValue(id, out target))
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

        internal static IEnumerable<object> UnlocksOf(object rd)
        {
            object single = fRdSingle != null ? fRdSingle.GetValue(rd) : null;
            if (single != null) yield return single;
            IEnumerable many = fRdList != null ? fRdList.GetValue(rd) as IEnumerable : null;
            if (many == null) yield break;
            foreach (object u in many)
                if (u != null && !ReferenceEquals(u, single)) yield return u;
        }
    }

    // Same timing as Realistic Economy: after Teddit (which applies its YAML from this Update postfix).
    [HarmonyPatch(typeof(Manager.ObjectInfoManager), "Update")]
    internal static class ApplyPatch
    {
        private static int lastInstance;
        private static float since, next;

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(Manager.ObjectInfoManager __instance)
        {
            try
            {
                float now = Time.unscaledTime;
                int id = __instance.GetInstanceID();
                if (id != lastInstance) { lastInstance = id; since = now; next = now; }
                if (now < next) return;
                SupplyScale.Run();
                Apply.Run();
                next = now + (now - since < 30f ? 1f : 15f);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Realistic Spacecraft update failed: " + e);
                next = Time.unscaledTime + 30f;
            }
        }
    }

    // Crew mass. Cargo.get_cargoMass returns module mass + crewValue for a crew module, i.e. 1 t per person.
    // Multiply the crew term by Plugin.CrewMass. Payload limits, free cargo space and fuel all read this getter.
    [HarmonyPatch(typeof(Game.ObjectInfoDataScripts.Cargo), "cargoMass", MethodType.Getter)]
    internal static class CrewMassPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            FieldInfo crewValue = AccessTools.Field(typeof(Game.ObjectInfoDataScripts.Cargo), "crewValue");
            FieldInfo crewMass = AccessTools.Field(typeof(Plugin), "CrewMass");
            List<CodeInstruction> code = new List<CodeInstruction>(instructions);
            int hits = 0;
            for (int i = 0; i + 2 < code.Count; i++)
            {
                if (code[i].opcode == OpCodes.Ldfld && crewValue.Equals(code[i].operand) &&
                    code[i + 1].opcode == OpCodes.Conv_R8 && code[i + 2].opcode == OpCodes.Add)
                {
                    code.Insert(i + 2, new CodeInstruction(OpCodes.Ldsfld, crewMass));
                    code.Insert(i + 3, new CodeInstruction(OpCodes.Mul));
                    hits++;
                    i += 3;
                }
            }
            if (hits == 1) Plugin.Log.LogInfo("Crew mass: " + Plugin.CrewMass.ToString(CultureInfo.InvariantCulture) + " t per person (vanilla 1).");
            else Plugin.Log.LogError("Crew mass: expected 1 crew term in Cargo.get_cargoMass, found " + hits + ". Crew mass may be unchanged.");
            return code;
        }
    }

    // The cargo row in the mission planner computes its own text: (int)(module mass + crew slider).
    // Show the same mass the game now uses, with one decimal.
    [HarmonyPatch(typeof(ResorceRow), "UpdateTextWeight")]
    internal static class CrewMassTextPatch
    {
        private static void Postfix(ResorceRow __instance)
        {
            try
            {
                Traverse row = Traverse.Create(__instance);
                if (!row.Property("CrewModuleOn").GetValue<bool>()) return;
                TMPro.TextMeshProUGUI text = row.Field("moduleWeightMeshPro").GetValue<TMPro.TextMeshProUGUI>();
                Game.ObjectInfoDataScripts.Cargo cargo = row.Field("cargo").GetValue<Game.ObjectInfoDataScripts.Cargo>();
                UnityEngine.UI.Slider slider = row.Field("sliderCrew").GetValue<UnityEngine.UI.Slider>();
                if (text == null || cargo == null || slider == null || cargo.moduleData == null) return;
                double mass = cargo.moduleData.GetMass(Manager.GameManager.Instance.Player) + slider.value * Plugin.CrewMass;
                text.text = mass.ToString("0.#", CultureInfo.InvariantCulture);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Crew mass text failed: " + e);
            }
        }
    }

    // Supplies. The game counts life support in units: a person consumes 1 / lifeSupportMultiplayer units a day
    // aboard a ship (lifeSupportMultiplayerShip) and crewInHabitats / lifeSupportMultiplayer in a habitat on a
    // body (people without habitat room: + 1 / lifeSupportMultiplayer). Economic.supplyToLifeSupportMultiplayer
    // is the number of units in a tonne of supplies, and every conversion reads it: colony consumption
    // (ObjectInfoData.GetSupplyDemandPerDay), the supplies a mission loads, what a ship unloads on arrival.
    // Setting it so that a housed person consumes Plugin.ColonistSupplyKg a day scales every rate by the same
    // factor. Life support stored on ships is in units, so ships already in flight keep their days.
    internal static class SupplyScale
    {
        private static readonly FieldInfo Housed = AccessTools.Field(typeof(Economic), "crewInHabitatsLifeSupportConsumptionMultiplayer");
        private static readonly FieldInfo LifeSupport = AccessTools.Field(typeof(Economic), "lifeSupportMultiplayer");
        private static readonly FieldInfo LifeSupportShip = AccessTools.Field(typeof(Economic), "lifeSupportMultiplayerShip");
        private static readonly FieldInfo SupplyToLife = AccessTools.Field(typeof(Economic), "supplyToLifeSupportMultiplayer");

        internal static void Run()
        {
            if (!(Plugin.ColonistSupplyKg > 0)) return;
            Manager.GameManager gm = Manager.GameManager.Instance;
            Economic eco = gm == null ? null : gm.Economic;
            if (eco == null) return;
            float housed = (float)Housed.GetValue(eco), ls = (float)LifeSupport.GetValue(eco), ship = (float)LifeSupportShip.GetValue(eco);
            float was = (float)SupplyToLife.GetValue(eco);
            float want = (float)(1000.0 * housed / ls / Plugin.ColonistSupplyKg);
            if (!(want > 0) || float.IsInfinity(want) || want == was) return;
            SupplyToLife.SetValue(eco, want);
            CultureInfo inv = CultureInfo.InvariantCulture;
            Plugin.Log.LogInfo("Supplies: 1 t = " + want.ToString("0.###", inv) + " life-support units (was " + was.ToString("0.###", inv) +
                "), every rate x " + (was / want).ToString("0.##", inv) + ". Per person per day: in a habitat " +
                (1000.0 * housed / ls / want).ToString("0.##", inv) + " kg (was " + (1000.0 * housed / ls / was).ToString("0.###", inv) +
                "), without habitat room " + (1000.0 * (housed + 1) / ls / want).ToString("0.##", inv) + " kg (was " +
                (1000.0 * (housed + 1) / ls / was).ToString("0.###", inv) + "), aboard a ship " +
                (1000.0 / ship / want).ToString("0.##", inv) + " kg (was " + (1000.0 / ship / was).ToString("0.###", inv) + ").");
        }
    }
    // New ships (Realistic Rockets' spacecraft.yaml entries with cloneFrom) must exist before a save that holds
    // one is read. Teddit creates them from its ObjectInfoManager.Update postfix, which on the first load of a
    // game session runs after the save was read. So Teddit's own creator is called here, for the missing ships
    // only, just before the game reads a save. Ship types live for the whole session, so this does something
    // once; later Teddit finds them and patches them in place as usual.
    internal static class EarlyShips
    {
        internal static string ModFolder = "";
        private static object config;          // Teddit's parsed spacecraft.yaml: id -> fields
        private static List<string> newIds;    // its entries that are new ships
        private static string dir;
        private static bool broken;

        private static bool Load()
        {
            newIds = new List<string>();
            if (string.IsNullOrEmpty(ModFolder)) return true;
            dir = System.IO.Path.Combine(Paths.PluginPath, ModFolder);
            string file = System.IO.Path.Combine(dir, "spacecraft.yaml");
            if (!System.IO.File.Exists(file)) { Plugin.Log.LogWarning("New ships: " + file + " not found."); return true; }
            Type tConfig = AccessTools.TypeByName("Teddit.PatchConfig");
            MethodInfo load = tConfig == null ? null : AccessTools.Method(tConfig, "Load", new[] { typeof(string) });
            if (load == null) { Plugin.Log.LogWarning("New ships: Teddit.PatchConfig.Load not found; Teddit creates them later."); return false; }
            config = load.Invoke(null, new object[] { file });
            IDictionary all = config as IDictionary;
            if (all == null) return false;
            foreach (DictionaryEntry e in all)
            {
                IDictionary fields = e.Value as IDictionary;
                string id = e.Key as string;
                if (id != null && fields != null && !id.StartsWith("_", StringComparison.Ordinal) && fields.Contains("cloneFrom"))
                    newIds.Add(id);
            }
            return true;
        }

        internal static void Ensure()
        {
            if (broken) return;
            try
            {
                Manager.AllScriptableObjectManager so = SerializedMonoBehaviourSingleton<Manager.AllScriptableObjectManager>.Instance;
                if (so == null || so.AllSpacecraftType == null) return;
                if (newIds == null && !Load()) { broken = true; return; }
                if (newIds.Count == 0) return;
                HashSet<string> have = new HashSet<string>();
                foreach (Data.ScriptableObject.SpacecraftType t in so.AllSpacecraftType.List)
                    if (t != null && t.ID != null) have.Add(t.ID);
                IDictionary all = (IDictionary)config;
                IDictionary missing = (IDictionary)Activator.CreateInstance(config.GetType());
                foreach (string id in newIds)
                    if (!have.Contains(id)) missing[id] = all[id];
                if (missing.Count == 0) return;
                Type tPatcher = AccessTools.TypeByName("Teddit.ScriptableObjectPatcher");
                MethodInfo run = tPatcher == null ? null : AccessTools.Method(tPatcher, "RunSpacecraft");
                if (run == null)
                {
                    broken = true;
                    Plugin.Log.LogWarning("New ships: Teddit.ScriptableObjectPatcher.RunSpacecraft not found; Teddit creates them later.");
                    return;
                }
                run.Invoke(run.IsStatic ? null : Activator.CreateInstance(tPatcher), new object[] { missing, dir });
                List<string> made = new List<string>(), failed = new List<string>();
                have.Clear();
                foreach (Data.ScriptableObject.SpacecraftType t in so.AllSpacecraftType.List)
                    if (t != null && t.ID != null) have.Add(t.ID);
                foreach (string id in newIds)
                    if (missing.Contains(id)) (have.Contains(id) ? made : failed).Add(id);
                if (made.Count > 0) Plugin.Log.LogInfo("New ships created before the save is read: " + string.Join(", ", made.ToArray()));
                if (failed.Count > 0)
                {
                    broken = true;
                    Plugin.Log.LogWarning("New ships NOT created early: " + string.Join(", ", failed.ToArray()) +
                        ". Teddit creates them later; a save that already holds one may load without it.");
                }
            }
            catch (Exception e)
            {
                broken = true;
                Plugin.Log.LogError("New ships: early creation failed (Teddit creates them later): " + e);
            }
        }
    }

    // The same for the researches Realistic Rockets adds for ships (research.yaml entries with researchType whose
    // unlocks are all spacecraft: Perseus, Centaur, Artemis). A company's finished research is read from the save by
    // ID, and Starting Tech Rules hands some of them out when a new game starts, so they must exist by then.
    // Researches that unlock facilities are left to Teddit: their facilities do not exist yet at this point.
    internal static class EarlyResearch
    {
        private static object config;
        private static List<string> newIds;
        private static string dir;
        private static bool broken;

        private static bool Load()
        {
            newIds = new List<string>();
            if (string.IsNullOrEmpty(EarlyShips.ModFolder)) return true;
            dir = System.IO.Path.Combine(Paths.PluginPath, EarlyShips.ModFolder);
            string file = System.IO.Path.Combine(dir, "research.yaml");
            if (!System.IO.File.Exists(file)) return true;
            Type tConfig = AccessTools.TypeByName("Teddit.PatchConfig");
            MethodInfo load = tConfig == null ? null : AccessTools.Method(tConfig, "Load", new[] { typeof(string) });
            if (load == null) return false;
            config = load.Invoke(null, new object[] { file });
            IDictionary all = config as IDictionary;
            if (all == null) return false;
            foreach (DictionaryEntry e in all)
            {
                IDictionary fields = e.Value as IDictionary;
                string id = e.Key as string;
                if (id == null || fields == null || id.StartsWith("_", StringComparison.Ordinal)) continue;
                if (!fields.Contains("researchType") || !fields.Contains("unlocks")) continue;
                string unlocks = fields["unlocks"] == null ? "" : fields["unlocks"].ToString();
                if (Count(unlocks, "\"action\"") == 0 || Count(unlocks, "\"action\"") != Count(unlocks, "UnlockSpacecraftType")) continue;
                newIds.Add(id);
            }
            return true;
        }

        private static int Count(string text, string what)
        {
            int n = 0;
            for (int i = text.IndexOf(what, StringComparison.Ordinal); i >= 0; i = text.IndexOf(what, i + what.Length, StringComparison.Ordinal)) n++;
            return n;
        }

        internal static void Ensure()
        {
            if (broken) return;
            try
            {
                Manager.AllScriptableObjectManager so = SerializedMonoBehaviourSingleton<Manager.AllScriptableObjectManager>.Instance;
                if (so == null || so.AllResearchDefinition == null) return;
                if (newIds == null && !Load()) { broken = true; return; }
                if (newIds.Count == 0) return;
                IDictionary all = (IDictionary)config;
                IDictionary missing = (IDictionary)Activator.CreateInstance(config.GetType());
                foreach (string id in newIds)
                    if (so.AllResearchDefinition.GetByID(id) == null) missing[id] = all[id];
                if (missing.Count == 0) return;
                Type tPatcher = AccessTools.TypeByName("Teddit.ScriptableObjectPatcher");
                MethodInfo run = tPatcher == null ? null : AccessTools.Method(tPatcher, "RunResearch");
                if (run == null)
                {
                    broken = true;
                    Plugin.Log.LogWarning("New research: Teddit.ScriptableObjectPatcher.RunResearch not found; Teddit creates it later.");
                    return;
                }
                run.Invoke(run.IsStatic ? null : Activator.CreateInstance(tPatcher), new object[] { missing, dir });
                List<string> made = new List<string>(), failed = new List<string>();
                foreach (string id in newIds)
                    if (missing.Contains(id)) (so.AllResearchDefinition.GetByID(id) != null ? made : failed).Add(id);
                if (made.Count > 0) Plugin.Log.LogInfo("New research created before the save is read: " + string.Join(", ", made.ToArray()));
                if (failed.Count > 0)
                {
                    broken = true;
                    Plugin.Log.LogWarning("New research NOT created early: " + string.Join(", ", failed.ToArray()) +
                        ". Teddit creates it later; companies cannot start with it.");
                }
            }
            catch (Exception e)
            {
                broken = true;
                Plugin.Log.LogError("New research: early creation failed (Teddit creates it later): " + e);
            }
        }
    }

    [HarmonyPatch]
    internal static class EarlyShipsPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            MethodInfo m = AccessTools.Method(typeof(Manager.GameManager), "EndGameToStartLoadFromFileAndModifySaveGameData");
            if (m != null) yield return m;
            foreach (Type t in new[] { typeof(Manager.ObjectInfoManager), typeof(Game.Company) })
                foreach (MethodInfo x in AccessTools.GetDeclaredMethods(t))
                    if (x.Name.EndsWith("ExtractFromSaveGameData", StringComparison.Ordinal) && !x.Name.Contains("<")) yield return x;
        }

        [HarmonyPriority(Priority.First)]
        private static void Prefix()
        {
            EarlyShips.Ensure();
            EarlyResearch.Ensure();   // after the ships its researches unlock
        }
    }

    // After a company is loaded (new game or save), grant unlocks its completed research should have given.
    [HarmonyPatch]
    internal static class UnlockReconcilePatch
    {
        private static readonly HashSet<string> ListActions = new HashSet<string>
            { "UnlockFacility", "UnlockVehicleType", "UnlockSpacecraftType", "UnlockSpaceComponent" };

        private static MethodBase TargetMethod()
        {
            foreach (MethodInfo m in AccessTools.GetDeclaredMethods(typeof(Game.Company)))
                if (m.Name.EndsWith("ExtractFromSaveGameData", StringComparison.Ordinal) && !m.Name.Contains("<")) return m;
            throw new MissingMethodException("Company.ExtractFromSaveGameData not found");
        }

        private static void Postfix(Game.Company __instance)
        {
            try
            {
                FieldInfo fDict = AccessTools.Field(typeof(Game.Company), "dictionaryUnlockData");
                IDictionary dict = fDict != null ? fDict.GetValue(__instance) as IDictionary : null;
                object rm = __instance.ResearchManager;
                FieldInfo fDone = rm != null ? AccessTools.Field(rm.GetType(), "completedResearch") : null;
                IEnumerable done = fDone != null ? fDone.GetValue(rm) as IEnumerable : null;
                if (dict == null || done == null) return;

                Type tUnlock = AccessTools.TypeByName("Game.CompanyScripts.UnlockData");
                FieldInfo fAction = AccessTools.Field(tUnlock, "actionUnlock");
                FieldInfo fP1 = AccessTools.Field(tUnlock, "parameter1");
                Type tAction = fAction.FieldType;

                List<string> granted = new List<string>();
                HashSet<string> doneIds = new HashSet<string>();
                foreach (object rd in done)
                {
                    if (rd == null) continue;
                    string rid = Apply.Id(rd);
                    if (rid != null) doneIds.Add(rid);
                    foreach (object u in Apply.UnlocksOf(rd))
                    {
                        object action = fAction.GetValue(u);
                        if (!ListActions.Contains(action.ToString())) continue;
                        Grant(dict, action, fP1.GetValue(u) as string, granted);
                    }
                }
                foreach (string[] x in Plugin.ExtraUnlocks)
                {
                    if (!doneIds.Contains(x[0])) continue;
                    object action;
                    try { action = Enum.Parse(tAction, x[1]); } catch { Plugin.Log.LogWarning("Unknown unlock action " + x[1]); continue; }
                    Grant(dict, action, x[2], granted);
                }
                if (granted.Count > 0)
                    Plugin.Log.LogInfo(__instance.ID + ": granted unlocks from completed research: " + string.Join(", ", granted.ToArray()));
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Unlock reconciliation failed: " + e);
            }
        }

        private static void Grant(IDictionary dict, object action, string id, List<string> granted)
        {
            if (string.IsNullOrEmpty(id)) return;
            List<string> list = dict.Contains(action) ? dict[action] as List<string> : null;
            if (list == null) { list = new List<string>(); dict[action] = list; }
            if (list.Contains(id)) return;
            list.Add(id);
            granted.Add(id);
        }
    }
}
