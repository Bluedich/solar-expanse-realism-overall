// Realistic Economy - build rules (moved from Realistic Spacecraft): how long launch vehicles and spacecraft take to build, and who builds
// them faster and cheaper.
//
//   1. Build time: every launch vehicle, spacecraft hull and spacecraft part takes BuildTimeScale (4) times
//      longer to build, and needs BuildMaterialScale (4) times the materials (applied with the ship recipes
//      in Production.cs). The total price is multiplied by VehicleBuildCostScale ([General]).
//   2. Turnaround: the game derives a reusable vehicle's turnaround from its build time,
//      (1 - reusability) x build time, so it is 4 times longer too. With ScaleTurnaround = false a transpiler
//      divides the factor back out there, so that only building is slower.
//   3. Research: Improved Stack Assembly gives -50 % build cost and -50 % build time (twice the build speed)
//      on every launch vehicle and spacecraft. Vanilla: -20 % cost, launch vehicles only. The unlocks are
//      edited and added on the research itself, so its tooltip shows them, and companies that already
//      completed it get the new ones.
//   4. Company bonus: Solex pays half and builds twice as fast on top of that. It is multiplied into the
//      game's own bonus, which only adds percentages (two -50 % would make things free).
//   5. Buying a queued vehicle's materials (Ctrl+click): the shortfall is counted from the whole tonnes the
//      production queue checks, so fractional recipes (0.2 t of chips) no longer leave a build stuck.
//   6. Space modules (station modules, crew compartments, probes, satellites, mobile habitats...) follow the
//      same build-time rule: x BuildTimeScale, the research's time percent, the company's time factor. Their
//      price and materials are not scaled. A research bonus can only name all launch vehicles, all spacecraft,
//      all facilities or a list of IDs, so for modules the research part is applied in the GetBonus postfix
//      (when the company holds the research's own build-speed unlock) instead of as a visible unlock.
//   7. Ships built from a completed hull design take hull time + parts time; the game ignores their
//      timeToBuildInDays, which Teddit writes. ShipBuildDays sets their total (before the factor) on the hull.
//
// How the game uses a bonus (BonusController.GetBonus): cost and time are multiplied by
// (100 - sum of the bonus percentages) / 100. Written for C# 5 (.NET Framework csc.exe).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace RealisticEconomy
{
    internal static class BuildRules
    {
        public static float TimeScale = 4f;      // read by the turnaround transpiler
        public static double MaterialScale = 4.0; // read by Production.RunRecipes
        private static bool scaleTurnaround;

        // research id -> { cost percent, time percent }
        private static readonly Dictionary<string, float[]> ResearchBonus = new Dictionary<string, float[]>(StringComparer.OrdinalIgnoreCase);
        // company id -> { cost factor, time factor }
        private static readonly Dictionary<string, float[]> CompanyBonus = new Dictionary<string, float[]>(StringComparer.OrdinalIgnoreCase);
        // BonusController instance id -> that company's factors; rebuilt by Run
        private static Dictionary<int, float[]> byController = new Dictionary<int, float[]>();

        private static readonly string[] Targets = { "LV", "SC" }; // UnlockData.ETypeSO: every launch vehicle / spacecraft
        private static readonly HashSet<string> logged = new HashSet<string>();

        // Modules under the build-time rule
        internal static bool ModuleRules = true;
        private static readonly HashSet<string> ModuleExceptions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static HashSet<int> ruleModules = new HashSet<int>();            // instance ids, rebuilt by ScaleTimes
        // research time percent -> the build unlocks that research grants (a company holding one has it); rebuilt by Run
        private static List<KeyValuePair<float, List<object>>> researchMarkers = new List<KeyValuePair<float, List<object>>>();
        // Ships built from a completed hull: total build days before the factor
        private static readonly Dictionary<string, float> ShipDays = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        // Types nobody builds, which keep their vanilla time and materials: the kinetic launchers' stand-in rockets and
        // hulls (id_LV_launch_*_Fake, SpacecraftFake*), the cheat types, the hidden Eagle twin of cyclical missions and
        // the asteroid engine's stand-in ship (its module is in ModuleExceptions).
        internal static bool IsPlaceholder(string id)
        {
            if (id == null) return false;
            return id.IndexOf("Fake", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("Cheat", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("asteroid_engine", StringComparison.OrdinalIgnoreCase) >= 0
                || string.Equals(id, "id_Rocket_ForCycleMision", StringComparison.OrdinalIgnoreCase);
        }

        internal static void Bind(ConfigFile cfg)
        {
            TimeScale = cfg.Bind("Production", "BuildTimeScale", 4f,
                "Build time of every launch vehicle, spacecraft, spacecraft part and space module is multiplied by this. 1 = vanilla times. " +
                "Realistic Economy has the matching price factor ([General] VehicleBuildCostScale), for vehicles only.").Value;
            ModuleRules = cfg.Bind("Production", "ModuleBuildRules", true,
                "true = space modules (station modules, crew compartments, probes, telescope, satellite batches, mobile habitats, " +
                "mining modules...) follow the build-time rule of launch vehicles: x BuildTimeScale, the time percent of " +
                "ResearchBuildBonus and the time factor of CompanyBuildBonus. Only build time: their price and materials " +
                "are unchanged. This plugin's facilities.yaml holds their times before the factor.").Value;
            foreach (string x in cfg.Bind("Production", "ModuleExceptions",
                "module_construction, module_contractitem, build_asteroid_engine_module",
                "Space modules that keep their build time as written, for every company. Default: Construction Equipment " +
                "(a site kit of cranes and excavators, not aerospace hardware), the contract's nuclear device, the asteroid engine.").Value.Split(','))
                if (x.Trim().Length > 0) ModuleExceptions.Add(x.Trim());
            string ships = cfg.Bind("Production", "ShipBuildDays",
                "spacecraft_chem_small:60, spacecraft_chem_mid2:240, spacecraft_electric_metis:240, spacecraft_electric_mid:365, " +
                "spacecraft_nuke_small:365, spacecraft_electric_small:450, spacecraft_nuke_mid:450, spacecraft_nuke_large:540, " +
                "spacecraft_nuke_nolv:720, spacecraft_fusion_small:540, spacecraft_fusion_mid:630, spacecraft_fusion_large:720, " +
                "spacecraft_asteroid_puller:1080",
                "Build days of ships built from a completed hull design, before BuildTimeScale and the bonuses (so: Solex with " +
                "Improved Stack Assembly). The game ignores timeToBuildInDays for these ships (Teddit's field) and uses hull + " +
                "parts time; this sets the hull so that the total is this figure. Format id:days, comma-separated. Ships not " +
                "listed keep their vanilla time (Stratos 180, the sails 180-240). Default: Iris 60, Selene 240, Metis 240, " +
                "Hecate 365, Prometheus 365, Hermes 450, Hephaistos 450, Ariane 540, Cronos 720, Nike 540, Sirius 630, Zeus 720, " +
                "asteroid puller 1080.").Value;
            foreach (string part in ships.Split(','))
            {
                if (part.Trim().Length == 0) continue;
                string[] p = part.Trim().Split(':');
                float d;
                if (p.Length == 2 && float.TryParse(p[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out d) && d > 0f)
                    ShipDays[p[0].Trim()] = d;
                else Plugin.Log.LogError("Bad [Production] ShipBuildDays entry '" + part.Trim() + "' (expected id:days).");
            }
            if (TimeScale <= 0f) TimeScale = 1f;
            MaterialScale = cfg.Bind("Production", "BuildMaterialScale", 4.0,
                "Build materials of every launch vehicle and spacecraft are multiplied by this: the Teddit recipes of the " +
                "launch vehicles and the [ShipRecipes] below are the amounts before it. Spacecraft parts keep their own " +
                "materials. 1 = the recipes as written.").Value;
            if (MaterialScale <= 0.0) MaterialScale = 1.0;
            scaleTurnaround = cfg.Bind("Production", "ScaleTurnaround", true,
                "The game computes a reusable vehicle's turnaround as (1 - reusability) x build time. true = turnaround is " +
                "longer by BuildTimeScale too, and the research and company bonuses bring it back. false = BuildTimeScale is " +
                "taken back out there, so only building is slower.").Value;
            ParseList(cfg.Bind("Production", "ResearchBuildBonus", "research_lv_upgr1:50:50",
                "Research that makes every launch vehicle and spacecraft cheaper and faster to build. Format " +
                "research:costPercent:timePercent, comma-separated. 50:50 = half the cost and half the build time (twice the " +
                "build speed). Default: Improved Stack Assembly (vanilla: -20 % cost, launch vehicles only). The game adds up " +
                "the percentages of all research: with Improved Reusable Rockets (25 %) Falcon and Eagle reach -75 %.").Value,
                ResearchBonus, "ResearchBuildBonus");
            ParseList(cfg.Bind("Production", "CompanyBuildBonus", "Solex:0.5:0.5",
                "Companies that build launch vehicles and spacecraft cheaper and faster than the others, whatever their " +
                "research. Format company:costFactor:timeFactor, comma-separated; the factors multiply what the company " +
                "would otherwise pay and wait. Company = its ID (NASA, Solex, CNSA, ESA, Roscosmos). Default: Solex pays " +
                "half and builds in half the time.").Value,
                CompanyBonus, "CompanyBuildBonus");
        }

        private static void ParseList(string s, Dictionary<string, float[]> into, string key)
        {
            foreach (string part in s.Split(','))
            {
                if (part.Trim().Length == 0) continue;
                string[] p = part.Trim().Split(':');
                float a, b;
                if (p.Length == 3 && float.TryParse(p[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out a) &&
                    float.TryParse(p[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out b) && a >= 0f && b >= 0f)
                {
                    string id = p[0].Trim();
                    const string prefix = "id_company_"; // Company.ID is the short name
                    if (id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) id = id.Substring(prefix.Length);
                    into[id] = new[] { a, b };
                }
                else Plugin.Log.LogError("Bad [Production] " + key + " entry '" + part.Trim() + "' (expected name:number:number).");
            }
        }

        internal static List<Type> PatchTypes()
        {
            List<Type> t = new List<Type> { typeof(QueueShortfallPatch) };
            if (CompanyBonus.Count > 0 || (ModuleRules && ResearchBonus.Count > 0)) t.Add(typeof(CompanyBuildBonusPatch));
            if (TimeScale != 1f && !scaleTurnaround) t.Add(typeof(TurnaroundPatch));
            return t;
        }

        internal static void LogApplied()
        {
            List<string> c = new List<string>();
            foreach (KeyValuePair<string, float[]> kv in CompanyBonus)
                c.Add(kv.Key + " cost x" + F(kv.Value[0]) + ", build time x" + F(kv.Value[1]));
            List<string> r = new List<string>();
            foreach (KeyValuePair<string, float[]> kv in ResearchBonus)
                r.Add(kv.Key + " -" + F(kv.Value[0]) + " % cost, -" + F(kv.Value[1]) + " % build time");
            Plugin.Log.LogInfo("Build rules: build time x" + F(TimeScale) + " for launch vehicles, spacecraft and parts" +
                (ModuleRules ? " and space modules (time only; except " + string.Join(", ", new List<string>(ModuleExceptions).ToArray()) + ")" : "") +
                "; " + ShipDays.Count + " hull ships with set build days" +
                (scaleTurnaround ? " (turnaround too)" : " (turnaround unchanged)") +
                ", build materials x" + F((float)MaterialScale) +
                "; research: " + (r.Count > 0 ? string.Join("; ", r.ToArray()) : "none") +
                "; companies: " + (c.Count > 0 ? string.Join("; ", c.ToArray()) : "none") + ".");
        }

        private static string F(float v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        // Called by the transpiler: the build time inside a turnaround formula.
        public static float Turnaround(float buildTime) { return buildTime / TimeScale; }

        // Called by the GetBonus postfix.
        internal static float[] FactorsOf(Manager.BonusController bc)
        {
            float[] f;
            return byController.TryGetValue(bc.GetInstanceID(), out f) ? f : null;
        }

        internal static bool IsRuleModule(UnityEngine.Object o)
        {
            return ModuleRules && o != null && ruleModules.Contains(o.GetInstanceID());
        }

        // Build-time factor of a module for this company: its research (the same time percent as for vehicles,
        // when it holds that research's build unlocks), times its company factor.
        internal static float ModuleTimeFactor(Manager.BonusController bc)
        {
            float k = 1f;
            float[] f = FactorsOf(bc);
            if (f != null) k *= f[1];
            IList have = fBonusList != null ? fBonusList.GetValue(bc) as IList : null;
            if (have == null) return k;
            foreach (KeyValuePair<float, List<object>> m in researchMarkers)
                foreach (object u in m.Value)
                    if (have.Contains(u)) { k *= Math.Max(0f, 1f - m.Key / 100f); break; }
            return k;
        }

        // ---- periodic work (from Production.Run, after Teddit) ----

        private static bool resolved;
        private static FieldInfo fTime, fShipHull, fHullTime, fPartTime;
        private static FieldInfo fRdList, fRdSingle, fUAction, fUBonus, fUParam, fUIds, fUShow, fUList, fUList2;
        private static FieldInfo fBonusList, fDone;
        private static MethodInfo mClone;
        private static Type tLv, tShip, tPart, tRd, tModule;
        private static FieldInfo fHullDone;
        private static PropertyInfo pHullTotal;

        private static void Resolve()
        {
            if (resolved) return;
            resolved = true;
            tLv = typeof(Data.ScriptableObject.LaunchVehicleType);
            tShip = typeof(Data.ScriptableObject.SpacecraftType);
            tPart = AccessTools.TypeByName("Game.ObjectInfoDataScripts.SpaceComponent");
            tRd = typeof(ScriptableObjectScripts.ResearchDefinition);
            Type tUnlock = typeof(Game.CompanyScripts.UnlockData);
            fTime = AccessTools.Field(typeof(Data.ScriptableObject.MyIDScriptableObjectProductionItem), "timeToBuildInDays");
            fShipHull = AccessTools.Field(tShip, "hull");
            Type tHull = AccessTools.TypeByName("Game.ObjectInfoDataScripts.Hull");
            fHullTime = AccessTools.Field(tHull, "buildTimeBase");
            fHullDone = AccessTools.Field(tHull, "isCompletedDesign");
            pHullTotal = AccessTools.Property(tHull, "BuildTime");   // buildTimeBase + the parts' build times
            tModule = typeof(Data.ScriptableObject.SpaceModuleDescriptor);
            if (fHullDone == null || pHullTotal == null)
                Plugin.Log.LogError("Build rules: Hull.isCompletedDesign or Hull.BuildTime not found; [Production] ShipBuildDays will not work.");
            fPartTime = AccessTools.Field(tPart, "buildTime");
            fRdList = AccessTools.Field(tRd, "unlockDataList");
            fRdSingle = AccessTools.Field(tRd, "unlockData");
            fUAction = AccessTools.Field(tUnlock, "actionUnlock");
            fUBonus = AccessTools.Field(tUnlock, "bonus");
            fUParam = AccessTools.Field(tUnlock, "bonusParameter");
            fUIds = AccessTools.Field(tUnlock, "id_ComponentOrOther");
            fUShow = AccessTools.Field(tUnlock, "id_ComponentOrOtherBoolShowUI");
            fUList = AccessTools.Field(tUnlock, "list");
            fUList2 = AccessTools.Field(tUnlock, "list2");
            fBonusList = AccessTools.Field(typeof(Manager.BonusController), "listUnlockDataBonus");
            mClone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (object f in new object[] { fTime, fShipHull, fHullTime, fPartTime, fRdList, fUAction, fUBonus, fUParam, fUIds, fBonusList, mClone })
                if (f == null) Plugin.Log.LogError("Build rules: a game field was not found; part of the build rules will not work.");
        }

        internal static void Run()
        {
            Resolve();
            try { ScaleTimes(); }
            catch (Exception e) { if (logged.Add("#time")) Plugin.Log.LogError("Build time scaling failed: " + e); }

            Dictionary<object, List<object>> unlocks = new Dictionary<object, List<object>>();
            try { EditResearch(unlocks); }
            catch (Exception e) { if (logged.Add("#research")) Plugin.Log.LogError("Research build bonus failed: " + e); }

            // Modules: a company holding a research's build unlocks gets that research's time percent on modules too.
            List<KeyValuePair<float, List<object>>> markers = new List<KeyValuePair<float, List<object>>>();
            foreach (KeyValuePair<object, List<object>> kv in unlocks)
            {
                float[] pct;
                string rid = Production.Id(kv.Key);
                if (rid != null && ResearchBonus.TryGetValue(rid, out pct) && pct[1] > 0f && kv.Value.Count > 0)
                    markers.Add(new KeyValuePair<float, List<object>>(pct[1], kv.Value));
            }
            researchMarkers = markers;

            try { Companies(unlocks); }
            catch (Exception e) { if (logged.Add("#companies")) Plugin.Log.LogError("Company build bonus setup failed: " + e); }
        }

        // ---- 1. build time ----
        // A value is multiplied when it is not the one written last: on first sight, or after Teddit set it again
        // from its YAML on a game load.
        private static readonly Dictionary<int, float> lastBase = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> lastHull = new Dictionary<int, float>();

        private static bool Scaled(Dictionary<int, float> last, int key, float cur, out float want)
        {
            float l;
            want = cur;
            if (last.TryGetValue(key, out l) && Math.Abs(cur - l) <= 1e-4f * Math.Max(1f, Math.Abs(l))) return false;
            want = cur * TimeScale;
            last[key] = want;
            return want != cur;
        }

        private static bool ScaleField(UnityEngine.Object o, FieldInfo f, string label)
        {
            if (f == null) return false;
            float cur = Convert.ToSingle(f.GetValue(o)), want;
            if (!Scaled(lastBase, o.GetInstanceID(), cur, out want)) return false;
            f.SetValue(o, want);
            if (label != null && logged.Add(label + "#" + F(want)))
                Plugin.Log.LogInfo(label + " build time: " + F(cur) + " -> " + F(want) + " days");
            return true;
        }

        private static void ScaleTimes()
        {
            // Modules under the rule (also when TimeScale is 1: the research and company bonuses still apply)
            HashSet<int> mods = new HashSet<int>();
            int scaledMods = 0;
            if (ModuleRules && tModule != null)
                foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(tModule))
                {
                    string id = Production.Id(o);
                    if (id == null || ModuleExceptions.Contains(id)) continue;
                    mods.Add(o.GetInstanceID());
                    if (TimeScale != 1f && ScaleField(o, fTime, id)) scaledMods++;
                }
            ruleModules = mods;
            if (scaledMods > 0) Plugin.Log.LogInfo("Build time x" + F(TimeScale) + " applied to " + scaledMods + " space modules (" + mods.Count + " under the build rules).");

            if (TimeScale == 1f && ShipDays.Count == 0) return;
            int parts = 0;
            if (TimeScale != 1f)
            {
                foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(tLv))
                    if (!IsPlaceholder(Production.Id(o))) ScaleField(o, fTime, Production.Id(o));
                if (tPart != null)
                    foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(tPart))
                        if (ScaleField(o, fPartTime, null)) parts++;
            }
            foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(tShip))
            {
                string id = Production.Id(o);
                // Ships built from a hull take hull time + parts time; the others use the plain field.
                object hull = fShipHull != null ? fShipHull.GetValue(o) : null; // boxed Hull (or null)
                float days;
                if (id != null && ShipDays.TryGetValue(id, out days)) { SetShipDays(o, id, hull, days * TimeScale); continue; }
                if (TimeScale == 1f || IsPlaceholder(id)) continue;
                ScaleField(o, fTime, hull == null ? id : null);
                if (hull == null || fHullTime == null) continue;
                float cur = Convert.ToSingle(fHullTime.GetValue(hull)), want;
                if (!Scaled(lastHull, o.GetInstanceID(), cur, out want)) continue;
                fHullTime.SetValue(hull, want);   // edits the boxed copy...
                fShipHull.SetValue(o, hull);      // ...which is written back into the Nullable<Hull>
                if (logged.Add(id + "#hull" + F(want)))
                    Plugin.Log.LogInfo(id + " hull build time: " + F(cur) + " -> " + F(want) + " days (its parts are scaled too)");
            }
            if (parts > 0) Plugin.Log.LogInfo("Build time x" + F(TimeScale) + " applied to " + parts + " spacecraft parts.");
        }

        // A ship with set build days: the plain field gets the total, and on a completed hull design (whose build time
        // is hull + parts) the hull gets the total minus its parts' time (the parts are already scaled above).
        private static void SetShipDays(UnityEngine.Object o, string id, object hull, float total)
        {
            float cur = Convert.ToSingle(fTime.GetValue(o));
            if (Math.Abs(cur - total) > 1e-3f) fTime.SetValue(o, total);
            lastBase[o.GetInstanceID()] = total;
            if (hull == null || fHullTime == null || fHullDone == null || pHullTotal == null) return;
            if (!(bool)fHullDone.GetValue(hull)) return;
            float baseNow = Convert.ToSingle(fHullTime.GetValue(hull));
            float partsTime = Convert.ToSingle(pHullTotal.GetValue(hull, null)) - baseNow;
            float want = Math.Max(0f, total - partsTime);
            lastHull[o.GetInstanceID()] = want;
            if (Math.Abs(baseNow - want) <= 1e-3f) return;
            fHullTime.SetValue(hull, want);   // edits the boxed copy...
            fShipHull.SetValue(o, hull);      // ...which is written back into the Nullable<Hull>
            if (logged.Add(id + "#days" + F(total)))
                Plugin.Log.LogInfo(id + " build time: " + F(total) + " days before bonuses (hull " + F(baseNow) + " -> " + F(want) +
                    (partsTime > 0f ? ", parts " + F(partsTime) : "") + "; [Production] ShipBuildDays " + F(total / TimeScale) + " x" + F(TimeScale) + ")");
        }

        // ---- 3. research ----

        private static bool IsBonus(object u, string bonus)
        {
            return u != null && Convert.ToString(fUAction.GetValue(u)) == "UnlockBonus" && Convert.ToString(fUBonus.GetValue(u)) == bonus;
        }

        private static bool HasTarget(object u, string target)
        {
            string[] ids = fUIds.GetValue(u) as string[];
            return ids != null && ids.Length == 1 && ids[0] == target;
        }

        // Makes each listed research carry a BuildCost and a BuildSpeed bonus for all launch vehicles and all
        // spacecraft, and returns those unlocks per research.
        private static void EditResearch(Dictionary<object, List<object>> result)
        {
            if (ResearchBonus.Count == 0 || fRdList == null || fUIds == null || mClone == null) return;
            foreach (UnityEngine.Object rd in Resources.FindObjectsOfTypeAll(tRd))
            {
                float[] pct;
                string id = Production.Id(rd);
                if (id == null || !ResearchBonus.TryGetValue(id, out pct)) continue;

                List<object> all = new List<object>(Production.UnlocksOf(rd));
                Array arr = fRdList.GetValue(rd) as Array;
                List<object> listed = new List<object>();
                if (arr != null) foreach (object u in arr) listed.Add(u);

                object template = null;
                foreach (object u in all)
                    if (IsBonus(u, "BuildCost") || IsBonus(u, "BuildSpeed")) { template = u; break; }
                if (template == null)
                    foreach (object u in all)
                        if (Convert.ToString(fUAction.GetValue(u)) == "UnlockBonus") { template = u; break; }
                if (template == null)
                {
                    if (logged.Add(id + "#notemplate"))
                        Plugin.Log.LogError(id + ": has no bonus unlock to copy; its build bonus was not set.");
                    continue;
                }

                List<object> mine = new List<object>();
                bool grew = false;
                string[] kinds = { "BuildCost", "BuildSpeed" };
                for (int k = 0; k < kinds.Length; k++)
                    foreach (string target in Targets)
                    {
                        object u = null;
                        foreach (object x in all)
                            if (IsBonus(x, kinds[k]) && HasTarget(x, target)) { u = x; break; }
                        if (u == null)
                        {
                            if (pct[k] <= 0f) continue;
                            u = mClone.Invoke(template, null);
                            fUBonus.SetValue(u, Enum.Parse(fUBonus.FieldType, kinds[k]));
                            fUIds.SetValue(u, new[] { target });
                            if (fUShow != null) fUShow.SetValue(u, Activator.CreateInstance(fUShow.FieldType));
                            if (fUList != null) fUList.SetValue(u, null);   // cached target lists of the template
                            if (fUList2 != null) fUList2.SetValue(u, null);
                            fUParam.SetValue(u, 0f);
                            all.Add(u);
                            listed.Add(u);
                            grew = true;
                        }
                        float cur = Convert.ToSingle(fUParam.GetValue(u));
                        if (Math.Abs(Math.Abs(cur) - pct[k]) > 1e-4f)
                        {
                            fUParam.SetValue(u, pct[k]);
                            if (logged.Add(id + "#" + kinds[k] + target))
                                Plugin.Log.LogInfo(id + ": " + kinds[k] + " bonus for every " + target + " " + F(Math.Abs(cur)) + " % -> " + F(pct[k]) + " %");
                        }
                        mine.Add(u);
                    }
                if (grew)
                {
                    Array na = Array.CreateInstance(fRdList.FieldType.GetElementType(), listed.Count);
                    for (int i = 0; i < listed.Count; i++) na.SetValue(listed[i], i);
                    fRdList.SetValue(rd, na);
                }
                result[rd] = mine;
            }
        }

        // ---- 3 and 4. per company ----
        // Maps each company's BonusController to its build factors, and gives companies that already completed a
        // research the bonus unlocks added to it above (the game registers bonuses when a research completes and
        // when a save loads).
        private static void Companies(Dictionary<object, List<object>> researchUnlocks)
        {
            Dictionary<int, float[]> map = new Dictionary<int, float[]>();
            foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(typeof(Game.Company)))
            {
                try
                {
                    Game.Company c = o as Game.Company;
                    if (c == null) continue;
                    Manager.BonusController bc = c.BonusController;
                    if (bc == null) continue;
                    string id = c.ID;
                    if (string.IsNullOrEmpty(id)) continue;
                    float[] f;
                    if (CompanyBonus.TryGetValue(id, out f))
                    {
                        map[bc.GetInstanceID()] = f;
                        if (logged.Add("#company" + id + bc.GetInstanceID()))
                            Plugin.Log.LogInfo(id + ": company build bonus active (launch vehicles and spacecraft cost x" + F(f[0]) +
                                ", build time x" + F(f[1]) + ").");
                    }

                    if (researchUnlocks.Count == 0 || fBonusList == null) continue;
                    object rm = c.ResearchManager;
                    if (rm == null) continue;
                    if (fDone == null) fDone = AccessTools.Field(rm.GetType(), "completedResearch");
                    IEnumerable done = fDone != null ? fDone.GetValue(rm) as IEnumerable : null;
                    IList have = fBonusList.GetValue(bc) as IList;
                    if (done == null || have == null) continue;
                    foreach (object rd in done)
                    {
                        List<object> mine;
                        if (rd == null || !researchUnlocks.TryGetValue(rd, out mine)) continue;
                        int added = 0;
                        foreach (object u in mine)
                        {
                            int n = 0;
                            for (int i = have.Count - 1; i >= 0; i--)
                                if (ReferenceEquals(have[i], u) && ++n > 1) have.RemoveAt(i); // never count one twice
                            if (n > 0) continue;
                            bc.UpdateUnlock((Game.CompanyScripts.UnlockData)u);
                            added++;
                        }
                        if (added > 0)
                            Plugin.Log.LogInfo(id + ": already completed " + Production.Id(rd) + "; granted its " + added + " new build bonus(es).");
                    }
                }
                catch (Exception e)
                {
                    if (logged.Add("#company" + e.GetType().Name)) Plugin.Log.LogWarning("Build bonus: a company was skipped: " + e.Message);
                }
            }
            byController = map;
        }
    }

    // Company bonus: multiply the game's build cost and build time factor for launch vehicles and spacecraft.
    [HarmonyPatch(typeof(Manager.BonusController), "GetBonus",
        new[] { typeof(ScriptableObjectScripts.EBonus), typeof(Data.ScriptableObject.MyIDScriptableObject), typeof(object) })]
    internal static class CompanyBuildBonusPatch
    {
        private static void Postfix(Manager.BonusController __instance, ScriptableObjectScripts.EBonus __0,
            Data.ScriptableObject.MyIDScriptableObject __1, ref float __result)
        {
            bool cost = __0 == ScriptableObjectScripts.EBonus.BuildCost;
            if (!cost && __0 != ScriptableObjectScripts.EBonus.BuildSpeed) return;
            if (__1 is Data.ScriptableObject.LaunchVehicleType || __1 is Data.ScriptableObject.SpacecraftType)
            {
                float[] f = BuildRules.FactorsOf(__instance);
                if (f != null) __result *= cost ? f[0] : f[1];
                return;
            }
            // Space modules: build time only (research and company), their price is not part of the rule.
            if (!cost && BuildRules.IsRuleModule(__1)) __result *= BuildRules.ModuleTimeFactor(__instance);
        }
    }

    // What a queued launch vehicle or spacecraft still needs at its build site: Ctrl+click on its row buys it on the
    // market, Shift+click carries it there, and the row's tooltip shows it. The production queue
    // (ObjectInfoData.AddToProductionFromQuery) rounds each material of the build up to whole tonnes before it checks
    // the stock; this helper subtracts the stock first and rounds what is left. With fractional recipes (a Centaur
    // needs 0.2 t of chips) a stock between the two (0.6 t) is enough here and too little for the queue: Ctrl+click
    // buys nothing and the build never starts. Count the shortfall from the rounded amounts, as the queue does.
    // (UIRowRocket is named by string: typing it needs a reference to LeanPool.)
    [HarmonyPatch]
    internal static class QueueShortfallPatch
    {
        private static MethodInfo original;
        private static bool failed;
        private static readonly HashSet<string> logged = new HashSet<string>();

        private static MethodBase TargetMethod()
        {
            original = AccessTools.Method(AccessTools.TypeByName("Game.UI.Windows.Elements.ObjectInfoElements.UIRowRocket"),
                "GetResourcePriceAndObjectInfoForSpacecraftToConstructNotYetPay");
            if (original == null)
                Plugin.Log.LogWarning("Queued vehicle shortfall: UIRowRocket.GetResourcePriceAndObjectInfoForSpacecraftToConstructNotYetPay " +
                    "not found (game updated?); Ctrl+click buys keep the vanilla amounts.");
            return original;
        }

        // __0: the planet below instead of the orbit (orbital builds); __1: subtract what is already there.
        private static void Postfix(object __instance, bool __0, bool __1,
            ref ValueTuple<Game.UI.Windows.Elements.SpaceCraftConstructElements.ResourcePrice, Game.Info.ObjectInfo> __result)
        {
            if (!__1 || failed || original == null || __result.Item1 == null || __result.Item2 == null) return;
            try
            {
                // The same call without the stock subtracted: the whole tonnes the queue checks.
                ValueTuple<Game.UI.Windows.Elements.SpaceCraftConstructElements.ResourcePrice, Game.Info.ObjectInfo> full =
                    (ValueTuple<Game.UI.Windows.Elements.SpaceCraftConstructElements.ResourcePrice, Game.Info.ObjectInfo>)
                    original.Invoke(__instance, new object[] { __0, false });
                if (full.Item1 == null || full.Item2 != __result.Item2) return;
                Manager.GameManager gm = Manager.GameManager.Instance;
                Game.ObjectInfoDataScripts.ObjectInfoData stock = gm != null && gm.Player != null ? __result.Item2.GetObjectInfoData(gm.Player) : null;
                if (stock == null) return;

                Game.UI.Windows.Elements.SpaceCraftConstructElements.ResourcePrice missing =
                    new Game.UI.Windows.Elements.SpaceCraftConstructElements.ResourcePrice(full.Item1); // copies each entry
                foreach (Game.UI.Windows.Elements.SpaceCraftConstructElements.ResourcePriceOne one in missing.ListResources)
                {
                    double need = one.Price;
                    double left = need - Math.Min(need, stock.CheckResourcesInterface(one.ResourceDefinition)); // as vanilla
                    one.Price = left < 1e-6 ? 0.0 : left; // the queue accepts a stock 1e-7 short
                }
                missing.CeilToInt();
                Report(__result.Item1, missing, __result.Item2);
                __result = new ValueTuple<Game.UI.Windows.Elements.SpaceCraftConstructElements.ResourcePrice, Game.Info.ObjectInfo>(missing, __result.Item2);
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Queued vehicle shortfall: correction failed, the vanilla amounts are used (logged once): " + e);
            }
        }

        // Logs each new correction once (the tooltip calls this every frame).
        private static void Report(Game.UI.Windows.Elements.SpaceCraftConstructElements.ResourcePrice vanilla,
            Game.UI.Windows.Elements.SpaceCraftConstructElements.ResourcePrice mine, Game.Info.ObjectInfo where)
        {
            Dictionary<object, double> before = new Dictionary<object, double>();
            foreach (Game.UI.Windows.Elements.SpaceCraftConstructElements.ResourcePriceOne one in vanilla.ListResources)
                if (one.ResourceDefinition != null) before[one.ResourceDefinition] = one.Price;
            List<string> changed = new List<string>();
            foreach (Game.UI.Windows.Elements.SpaceCraftConstructElements.ResourcePriceOne one in mine.ListResources)
            {
                double b;
                if (one.ResourceDefinition == null || !before.TryGetValue(one.ResourceDefinition, out b) || Math.Abs(b - one.Price) < 1e-9) continue;
                changed.Add((one.ResourceDefinition.ID ?? "?").Replace("id_resource_", "") + " " +
                    b.ToString("0.###", CultureInfo.InvariantCulture) + " -> " + one.Price.ToString("0.###", CultureInfo.InvariantCulture) + " t");
            }
            if (changed.Count == 0) return;
            string msg = "Queued vehicle at " + where.ObjectName + ": still needed, counted in whole tonnes as the production queue does: " +
                string.Join(", ", changed.ToArray()) + ".";
            if (logged.Count < 200 && logged.Add(msg)) Plugin.Log.LogInfo(msg);
        }
    }

    // Turnaround of reusable vehicles = (1 - reusability) x build time. Take BuildTimeScale back out of the build
    // time wherever it sits in that formula: the vehicles' own timers, the planner's schedule and the rocket tooltip.
    [HarmonyPatch]
    internal static class TurnaroundPatch
    {
        private static readonly string[][] Sites =
        {
            new[] { "CustomUpdate.LaunchVehicle", "GetDataReadyToLaunch" },
            new[] { "CustomUpdate.LaunchVehicle", "ProgressReusable" },
            new[] { "CustomUpdate.LaunchVehicle", "ProgressReusable2" },
            new[] { "CustomUpdate.LaunchVehicle", "IsReadyToLaunchReusable" },
            new[] { "CustomUpdate.Spacecraft", "get_DateFinishRepair" },
            new[] { "CustomUpdate.Spacecraft", "ProgressReusable" },
            new[] { "Game.UI.Windows.Elements.PlanMissionElements.PMTabSchedule", "BeforeGravityEngineCalculate" },
            new[] { "Data.ScriptableObject.LaunchVehicleType", "GetTooltipStats" },
        };
        private static int total;

        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (string[] s in Sites)
            {
                Type t = AccessTools.TypeByName(s[0]);
                MethodInfo m = t != null ? AccessTools.DeclaredMethod(t, s[1]) : null;
                if (m != null) yield return m;
                else Plugin.Log.LogWarning("Turnaround: " + s[0] + "." + s[1] + " not found; turnaround there follows the longer build time.");
            }
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            MethodInfo fix = AccessTools.Method(typeof(BuildRules), "Turnaround");
            List<CodeInstruction> code = new List<CodeInstruction>(instructions);
            int hits = 0;
            for (int i = 0; i < code.Count; i++)
            {
                MethodInfo called = code[i].operand as MethodInfo;
                if (called == null || called.Name != "get_TimeToBuildInDays") continue;
                bool reuse = false;
                for (int j = i - 1; j >= 0 && j >= i - 8 && !reuse; j--)
                {
                    FieldInfo f = code[j].operand as FieldInfo;
                    MethodInfo m = code[j].operand as MethodInfo;
                    reuse = (f != null && f.Name == "reusability") || (m != null && m.Name == "GetReusability");
                }
                if (!reuse) continue;
                code.Insert(i + 1, new CodeInstruction(OpCodes.Call, fix));
                hits++;
                i++;
            }
            total += hits;
            if (hits == 0)
                Plugin.Log.LogWarning("Turnaround: no turnaround formula found in " + original.DeclaringType.Name + "." + original.Name + " (game updated?).");
            else
                Plugin.Log.LogInfo("Turnaround: " + original.DeclaringType.Name + "." + original.Name + " keeps its vanilla turnaround (" + hits +
                    " place" + (hits == 1 ? "" : "s") + ", " + total + " so far).");
            return code;
        }
    }
}
