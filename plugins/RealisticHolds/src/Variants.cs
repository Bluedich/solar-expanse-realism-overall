// Ship variants and the AI.
//
//   - A variant (ID = base ID + _liner, _tanker, _freighter or _bulker) is unlocked when its base ship is: no research has
//     to list it, and companies that finished the base ship's research earlier have it too.
//   - It flies on its base ship's engine. Teddit's new ships have no hull design, so their exhaust velocity and
//     thrust would be plain numbers without the engine research bonuses; they are read from the base ship.
//   - The seat bonus of the capsule researches also grows the life-support tank of every ship with seats.
//   - AI companies keep Crew Compartments and plan with one general hold: a ship with seats offers them, on top of
//     its cargo capacity, [AI] CompartmentRoomPerSeat t per seat, so a Hestia still takes a Type-S compartment
//     with its crew. Optionally ([AI] Blocked) they never build or use some types.
//   - The variants of this folder's spacecraft.yaml are created before a save is read (Teddit alone would be too
//     late on the first load of a session), as Realistic Spacecraft does for its ships.
// C# 5 (see build.ps1).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using Data.ScriptableObject;
using HarmonyLib;

namespace RealisticHolds
{
    internal static class Variants
    {
        internal static ConfigEntry<float> AiRoomPerSeat;
        private static ConfigEntry<string> aiBlocked;
        internal static readonly HashSet<string> Blocked = new HashSet<string>(StringComparer.Ordinal);

        internal static void Bind(ConfigFile cfg)
        {
            AiRoomPerSeat = cfg.Bind("AI", "CompartmentRoomPerSeat", 1.1f,
                "AI companies carry crew in Crew Compartments (5 t for 5 seats) and see one general hold. A ship with seats has this " +
                "many tonnes per seat added to its cargo capacity for them (compartment plus crew), so it can still take " +
                "compartments. 0 = off. The player is not affected.");
            aiBlocked = cfg.Bind("AI", "Blocked", "",
                "Ship types AI companies never build or use, comma-separated (e.g. tankers and freighters, so that they do not carry " +
                "crew compartments in them). Empty by default: the AI sees one general hold and needs freighters for its cargo.");
            foreach (string s in aiBlocked.Value.Split(','))
                if (s.Trim().Length > 0) Blocked.Add(s.Trim());
            EarlyShips.ModFolder = cfg.Bind("Ships", "TedditModFolder", "",
                "Folder, under BepInEx\\plugins, of this mod's Teddit data. Its new ships (spacecraft.yaml entries with cloneFrom) are " +
                "created just before a save is read. Empty = the folder this plugin's DLL is in (wherever the Workshop installs it); " +
                "- = off.").Value;
            names = cfg.Bind("Ships", "Names", "spacecraft_chem_mid: CENTAUR CARGO",
                "Display names of existing ship types, 'id: NAME' separated by ';' (Teddit names only the ships it creates). " +
                "Default: the Centaur is the Cargo variant of its Crew and Tanker.");
        }

        private static ConfigEntry<string> names;
        private static Type tInject;
        private static MethodInfo mInject;
        private static bool namesBroken;
        private static readonly HashSet<string> namesLogged = new HashSet<string>(StringComparer.Ordinal);

        // Puts the configured names in the game's translations (again whenever the language reloads them).
        internal static void ApplyNames()
        {
            if (namesBroken || names == null || string.IsNullOrEmpty(names.Value)) return;
            try
            {
                if (mInject == null)
                {
                    tInject = AccessTools.TypeByName("Teddit.FacilityCreator");
                    mInject = tInject == null ? null : AccessTools.Method(tInject, "InjectTranslations");
                    if (mInject == null) { namesBroken = true; Plugin.Log.LogWarning("Variants: Teddit not found, ship names unchanged."); return; }
                }
                foreach (string entry in names.Value.Split(';'))
                {
                    int colon = entry.IndexOf(':');
                    if (colon <= 0) continue;
                    string id = entry.Substring(0, colon).Trim(), name = entry.Substring(colon + 1).Trim();
                    SpacecraftType t = Holds.FindType(id);
                    if (t == null || name.Length == 0) continue;
                    string key = t.IDToTranslate;
                    if (key != t.ID) continue;   // shares another type's text: renaming it would rename both
                    if (Language.LEManager.Get(key, null) == name) continue;
                    mInject.Invoke(null, new object[] { key, name, null, null });
                    if (namesLogged.Add(id)) Plugin.Log.LogInfo("Variants: " + id + " named " + name + ".");
                }
            }
            catch (Exception e) { namesBroken = true; Plugin.Log.LogError("Variants: ship names failed: " + e); }
        }

        internal static List<Type> PatchTypes()
        {
            return new List<Type> { typeof(UnlockPatch), typeof(ExhaustPatch), typeof(ThrustPatch), typeof(TankPatch), typeof(AiCargoPatch), typeof(ResearchTextPatch), typeof(ResearchRewardsPatch) };
        }
    }

    [HarmonyPatch(typeof(Game.Company), "IsUnlockSpacecraftType")]
    internal static class UnlockPatch
    {
        private static void Postfix(Game.Company __instance, SpacecraftType spacecraftType, ref bool __result)
        {
            if (spacecraftType == null || __instance == null) return;
            string id = spacecraftType.ID;
            if (!__instance.IsPlayer && id != null && Variants.Blocked.Contains(id)) { __result = false; return; }
            if (__result) return;
            string b = Holds.BaseOf(id);
            if (b == null) return;
            SpacecraftType bt = Holds.FindType(b);
            if (bt != null && __instance.IsUnlockSpacecraftType(bt)) __result = true;
        }
    }

    [HarmonyPatch(typeof(SpacecraftType), "GetExhaustV")]
    internal static class ExhaustPatch
    {
        private static void Postfix(SpacecraftType __instance, Game.Company company, ref float __result)
        {
            string b = Holds.BaseOf(__instance.ID);
            if (b == null) return;
            SpacecraftType bt = Holds.FindType(b);
            if (bt != null) __result = bt.GetExhaustV(company);
        }
    }

    [HarmonyPatch(typeof(SpacecraftType), "GetThrust")]
    internal static class ThrustPatch
    {
        private static void Postfix(SpacecraftType __instance, Game.Company company, ref float __result)
        {
            string b = Holds.BaseOf(__instance.ID);
            if (b == null) return;
            SpacecraftType bt = Holds.FindType(b);
            if (bt != null) __result = bt.GetThrust(company);
        }
    }

    [HarmonyPatch(typeof(SpacecraftType), "GetMAXLifeSupport")]
    internal static class TankPatch
    {
        private static void Postfix(SpacecraftType __instance, Game.Company company, ref float __result)
        {
            Hold h = Holds.Of(__instance);
            if (h == null || h.Seats <= 0 || company == null) return;
            __result *= Holds.SeatFactor(company);
        }
    }

    [HarmonyPatch(typeof(SpacecraftType), "GetCargoCapacity")]
    internal static class AiCargoPatch
    {
        private static void Postfix(SpacecraftType __instance, Game.Company company, ref double __result)
        {
            if (company == null || company.IsPlayer || !(Variants.AiRoomPerSeat.Value > 0)) return;
            Hold h = Holds.Of(__instance);
            if (h == null || h.Seats <= 0) return;
            __result += Holds.Seats(h, company) * Variants.AiRoomPerSeat.Value;
        }
    }

    // Every research that unlocks a ship also lists its variants, so the research window shows them and completing it
    // unlocks them the game's own way (the unlock check above covers companies that finished it earlier). Teddit may
    // rebuild a research's unlocks on each load, so this runs again every few seconds; it only adds what is missing.
    internal static class ResearchUnlocks
    {
        private static FieldInfo fList, fSingle, fAction, fP1, fShip;
        private static MethodInfo mClone;
        private static float next;

        internal static void Run()
        {
            float now = UnityEngine.Time.unscaledTime;
            if (now < next) return;
            next = now + 5f;
            Manager.AllScriptableObjectManager so = SerializedMonoBehaviourSingleton<Manager.AllScriptableObjectManager>.Instance;
            if (so == null || so.AllSpacecraftType == null || so.AllResearchDefinition == null) return;
            if (fList == null)
            {
                Type tRd = typeof(ScriptableObjectScripts.ResearchDefinition), tU = typeof(Game.CompanyScripts.UnlockData);
                fList = AccessTools.Field(tRd, "unlockDataList");
                fSingle = AccessTools.Field(tRd, "unlockData");
                fAction = AccessTools.Field(tU, "actionUnlock");
                fP1 = AccessTools.Field(tU, "parameter1");
                fShip = AccessTools.Field(tU, "spacecraftType");
                mClone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
            }
            // base ship id -> its variants
            Dictionary<string, List<SpacecraftType>> variants = new Dictionary<string, List<SpacecraftType>>(StringComparer.Ordinal);
            foreach (SpacecraftType t in so.AllSpacecraftType.List)
            {
                string b = t == null ? null : Holds.BaseOf(t.ID);
                if (b == null) continue;
                List<SpacecraftType> l;
                if (!variants.TryGetValue(b, out l)) { l = new List<SpacecraftType>(); variants[b] = l; }
                l.Add(t);
            }
            if (variants.Count == 0) return;
            int added = 0;
            foreach (ScriptableObjectScripts.ResearchDefinition rd in so.AllResearchDefinition.List)
            {
                if (rd == null) continue;
                Game.CompanyScripts.UnlockData[] arr = fList.GetValue(rd) as Game.CompanyScripts.UnlockData[];
                List<Game.CompanyScripts.UnlockData> all = new List<Game.CompanyScripts.UnlockData>();
                Game.CompanyScripts.UnlockData single = fSingle.GetValue(rd) as Game.CompanyScripts.UnlockData;
                if (single != null) all.Add(single);
                if (arr != null) all.AddRange(arr);
                HashSet<string> have = new HashSet<string>(StringComparer.Ordinal);
                List<Game.CompanyScripts.UnlockData> ships = new List<Game.CompanyScripts.UnlockData>();
                foreach (Game.CompanyScripts.UnlockData u in all)
                {
                    if (u == null || fAction.GetValue(u).ToString() != "UnlockSpacecraftType") continue;
                    string id = fP1.GetValue(u) as string;
                    if (id == null) continue;
                    have.Add(id);
                    ships.Add(u);
                }
                List<Game.CompanyScripts.UnlockData> extra = new List<Game.CompanyScripts.UnlockData>();
                foreach (Game.CompanyScripts.UnlockData u in ships)
                {
                    List<SpacecraftType> l;
                    if (!variants.TryGetValue((string)fP1.GetValue(u), out l)) continue;
                    foreach (SpacecraftType v in l)
                    {
                        if (have.Contains(v.ID)) continue;
                        Game.CompanyScripts.UnlockData c = (Game.CompanyScripts.UnlockData)mClone.Invoke(u, null);
                        fP1.SetValue(c, v.ID);
                        if (fShip != null) fShip.SetValue(c, v);
                        extra.Add(c);
                        have.Add(v.ID);
                    }
                }
                if (extra.Count == 0) continue;
                List<Game.CompanyScripts.UnlockData> list = arr == null ? new List<Game.CompanyScripts.UnlockData>() : new List<Game.CompanyScripts.UnlockData>(arr);
                list.AddRange(extra);
                fList.SetValue(rd, list.ToArray());
                added += extra.Count;
            }
            if (added > 0) Plugin.Log.LogInfo("Variants: added to the unlocks of their base ship's research: " + added + ".");
        }
    }

    // The seat bonus in the research's description.
    [HarmonyPatch(typeof(ScriptableObjectScripts.ResearchDefinition), "Description", MethodType.Getter)]
    internal static class ResearchTextPatch
    {
        private static void Postfix(ScriptableObjectScripts.ResearchDefinition __instance, ref string __result)
        {
            float pct = Holds.SeatBonusOf(__instance.ID);
            if (!(pct > 0)) return;
            string line = "Crew seats on every crewed ship +" + pct.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) +
                " % (rounded down), and their life-support tanks by as much.";
            if (__result == null || !__result.Contains(line)) __result = (__result ?? "") + "\n\n" + line;
        }
    }

    // The research panel's Rewards list (the player's view): the Crew Compartment unlocks and the compartment discount
    // are left out (the player flies crew in seats; the AI still gets them), and the seat bonus is listed.
    [HarmonyPatch(typeof(Game.UI.Windows.Windows.ResearchTree.ResearchTreeRightPanel), "ResearchTreeOnResearchDefinitionChangeNotSpawnRightElemnt")]
    internal static class ResearchRewardsPatch
    {
        private const string Pre = "<color=white> \u2022<indent=6%>", Post = "</indent></color>";
        private static readonly FieldInfo fRewards =
            AccessTools.Field(typeof(Game.UI.Windows.Windows.ResearchTree.ResearchTreeRightPanel), "rewards");
        private static bool failed;

        private static void Postfix(Game.UI.Windows.Windows.ResearchTree.ResearchTreeRightPanel __instance, ScriptableObjectScripts.ResearchDefinition obj)
        {
            if (failed || obj == null) return;
            try
            {
                TMPro.TextMeshProUGUI t = fRewards == null ? null : fRewards.GetValue(__instance) as TMPro.TextMeshProUGUI;
                if (t == null) return;
                string text = t.text ?? "";
                string header = Language.LEManager.Get("ResearchTreeRightPanel.Rewards", null) + Environment.NewLine;
                if (!text.StartsWith(header, StringComparison.Ordinal)) text = header;
                bool changed = false;
                if (Cabins.HideCompartments.Value)
                {
                    List<Game.CompanyScripts.UnlockData> all = new List<Game.CompanyScripts.UnlockData>();
                    if (obj.unlockData != null) all.Add(obj.unlockData);
                    if (obj.unlockDataList != null) all.AddRange(obj.unlockDataList);
                    foreach (Game.CompanyScripts.UnlockData u in all)
                    {
                        if (!IsCompartmentUnlock(u)) continue;
                        string line = Pre + u.GetText() + Post + Environment.NewLine;
                        int i = text.IndexOf(line, StringComparison.Ordinal);
                        if (i >= 0) { text = text.Remove(i, line.Length); changed = true; }
                    }
                }
                float pct = Holds.SeatBonusOf(obj.ID);
                if (pct > 0)
                {
                    text += Pre + "Crew seats on every crewed ship +" + pct.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) +
                        " % (rounded down), life-support tanks by as much" + Post + Environment.NewLine;
                    changed = true;
                }
                if (!changed) return;
                t.text = text;
                t.gameObject.SetActive(text.Length > header.Length);
            }
            catch (Exception e) { failed = true; Plugin.Log.LogError("Holds: research rewards text failed: " + e); }
        }

        // An unlock of Crew Compartments only, or a bonus that targets only them.
        private static bool IsCompartmentUnlock(Game.CompanyScripts.UnlockData u)
        {
            if (u == null) return false;
            string action = u.actionUnlock.ToString();
            if (action != "UnlockFacility" && action != "UnlockBonus") return false;
            Manager.AllScriptableObjectManager so = SerializedMonoBehaviourSingleton<Manager.AllScriptableObjectManager>.Instance;
            if (so == null || so.AllFacility == null) return false;
            List<string> ids = new List<string>();
            if (action == "UnlockFacility" && !string.IsNullOrEmpty(u.parameter1)) ids.Add(u.parameter1);
            if (u.id_ComponentOrOther != null) foreach (string id in u.id_ComponentOrOther) if (!string.IsNullOrEmpty(id)) ids.Add(id);
            if (ids.Count == 0) return false;
            foreach (string id in ids)
                if (!Cabins.IsRealCompartment(so.AllFacility.GetByID(id))) return false;
            return true;
        }
    }

    // New ships (this folder's spacecraft.yaml entries with cloneFrom) must exist before a save that holds one is
    // read. Teddit creates them from its ObjectInfoManager.Update postfix, after the save on the first load of a
    // session; so Teddit's own creator is called just before, for the missing ships only (the same as Realistic
    // Spacecraft does for its own).
    internal static class EarlyShips
    {
        internal static string ModFolder = "";
        private static object config;
        private static List<string> newIds;
        private static string dir;
        private static bool broken;

        private static bool Load()
        {
            newIds = new List<string>();
            if (ModFolder == "-") return true;
            dir = string.IsNullOrEmpty(ModFolder)
                ? System.IO.Path.GetDirectoryName(typeof(Plugin).Assembly.Location)   // a Workshop install is plugins\<item id>
                : System.IO.Path.Combine(Paths.PluginPath, ModFolder);
            string file = System.IO.Path.Combine(dir, "spacecraft.yaml");
            if (!System.IO.File.Exists(file)) { Plugin.Log.LogWarning("Variants: " + file + " not found."); return true; }
            Type tConfig = AccessTools.TypeByName("Teddit.PatchConfig");
            MethodInfo load = tConfig == null ? null : AccessTools.Method(tConfig, "Load", new[] { typeof(string) });
            if (load == null) { Plugin.Log.LogWarning("Variants: Teddit.PatchConfig.Load not found; Teddit creates them later."); return false; }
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
                IDictionary all = (IDictionary)config;
                IDictionary missing = (IDictionary)Activator.CreateInstance(config.GetType());
                foreach (string id in newIds)
                    if (so.AllSpacecraftType.GetByID(id) == null) missing[id] = all[id];
                if (missing.Count == 0) return;
                Type tPatcher = AccessTools.TypeByName("Teddit.ScriptableObjectPatcher");
                MethodInfo run = tPatcher == null ? null : AccessTools.Method(tPatcher, "RunSpacecraft");
                if (run == null)
                {
                    broken = true;
                    Plugin.Log.LogWarning("Variants: Teddit.ScriptableObjectPatcher.RunSpacecraft not found; Teddit creates them later.");
                    return;
                }
                run.Invoke(run.IsStatic ? null : Activator.CreateInstance(tPatcher), new object[] { missing, dir });
                List<string> made = new List<string>(), failed = new List<string>();
                foreach (string id in newIds)
                    if (missing.Contains(id)) (so.AllSpacecraftType.GetByID(id) != null ? made : failed).Add(id);
                if (made.Count > 0) Plugin.Log.LogInfo("Variants created before the save is read: " + made.Count + " (" + string.Join(", ", made.ToArray()) + ")");
                if (failed.Count > 0)
                {
                    broken = true;
                    Plugin.Log.LogWarning("Variants NOT created early: " + string.Join(", ", failed.ToArray()) +
                        ". Teddit creates them later; a save that already holds one may load without it.");
                }
            }
            catch (Exception e)
            {
                broken = true;
                Plugin.Log.LogError("Variants: early creation failed (Teddit creates them later): " + e);
            }
        }
    }
}
