// Realistic Spacecraft - BepInEx 5 plugin for Solar Expanse.
//
// Its Teddit data in this folder (spacecraft.yaml, launch_vehicles.yaml, research.yaml) sets ship masses, tanks,
// cargo and the ship research. This plugin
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
//   4. (Launch rules moved to their own plugin, plugins\LaunchRules.)
//   5. Crew mass: a person aboard a crew module counts 0.1 t of payload instead of vanilla's 1 t.
//      Supplies: a person housed on a body consumes 10 kg of supplies a day (vanilla 0.45 kg); the rates of
//      people without habitat room and of ship crews are scaled by the same factor.
//   (Build rules and ship recipes moved to Realistic Economy, Production.cs and BuildRules.cs; module
//    delivery on cyclical missions to its own plugin, plugins\CyclicalModuleDelivery.)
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
        public static double CrewMass = 0.1; // tonnes per person; read by the CrewMassPatch transpiler
        internal static double ColonistSupplyKg = 10; // kg of supplies a housed person consumes a day; 0 = vanilla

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

            string extra = Config.Bind("Unlocks", "ExtraUnlocks",
                "research_sc_centaur:UnlockSpacecraftType:spacecraft_chem_mid, " +
                "research_sc_perseus:UnlockSpacecraftType:spacecraft_chem_lander, " +
                "research_lifesup_1:UnlockSpacecraftType:spacecraft_chem_crewcapsule, " +
                "research_sc_artemis:UnlockSpacecraftType:spacecraft_chem_heavylander",
                "Unlocks granted to every company that has completed the research, on new and loaded games. " +
                "Format research:Action:id, comma-separated. Keep in step with this plugin's research.yaml. Default: " +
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

            EarlyShips.ModFolder = Config.Bind("Ships", "TedditModFolder", "ZZZ_RealisticSpacecraft",
                "Folder, under BepInEx\\plugins, of the Teddit mod whose spacecraft.yaml adds new ships (entries with " +
                "cloneFrom). Teddit creates them only after a save has been read on the first load of a game session, " +
                "which is too late for a save that already has such a ship. This plugin has Teddit create them just " +
                "before the save is read. Empty = off.").Value;

            if (!enabled.Value) { Log.LogInfo(Name + " disabled in config."); return; }
            Harmony h = new Harmony(Guid);
            List<Type> patches = new List<Type> { typeof(ApplyPatch), typeof(UnlockReconcilePatch), typeof(EarlyShipsPatch) };
            if (CrewMass != 1.0) { patches.Add(typeof(CrewMassPatch)); patches.Add(typeof(CrewMassTextPatch)); }
            foreach (Type t in patches)
            {
                try { h.PatchAll(t); }
                catch (Exception e) { Log.LogError("Patch " + t.Name + " failed: " + e); }
            }
            try { SolarExpanseShared.LeaveFix.Apply(h, Log); } catch (Exception e) { Log.LogError("Leave fix failed: " + e); }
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
    // New ships (this plugin's spacecraft.yaml entries with cloneFrom) must exist before a save that holds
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

    // The same for the researches this plugin's research.yaml adds for ships (research.yaml entries with researchType whose
    // unlocks are all spacecraft: Perseus, Centaur, Artemis). A company's finished research is read from the save by
    // ID, and Realistic Techs hands some of them out when a new game starts, so they must exist by then.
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
