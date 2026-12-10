// Contract objectives: a contract asks for its end result, not for the way to get there.
//
// Vanilla contracts double as a tutorial, so many list the steps before the goal: "research Helios", "build a
// Stratos", "build an Eagle", then "land a crew on Luna" and "bring it back". Here the way is the player's
// choice (and each company has different rockets and research), so the step objectives are taken out of the
// contract definitions and only the result is left. The table below names, per contract, the objectives that
// go, by their position in vanilla's list.
//
// How the game holds this:
//  - ContractDefinition.Objectives is the list everything reads: the windows, the AI (ContractHasObjective
//    takes the first unfinished objective of the list, whatever it is) and the completion test (all of the
//    company's objective data complete). Definitions live for the whole game session.
//  - Contract..ctor makes a CompanyContractData per company, one CompanyObjectiveData per objective. The
//    definition is trimmed in a prefix of that constructor, so no data is ever made for a removed objective.
//  - A save stores each objective's state under "ID2" = objective ID + "index in contract" + its position.
//    Positions move when objectives are removed, and several objectives of a contract share one ID, so a save
//    written with the full list (the start saves, older saves) is renumbered in a prefix of
//    CompanyContractData.CopyFromSave. A save written with the short list has the short count and is left alone.
//    After loading, the game itself finishes an active contract whose remaining objectives are all complete
//    (ContractManager.ExtractFromSaveGameData).
//  - needPreviousObjective and objectiveToMarkDoneAfterThisObjective are cleared when they point at a removed
//    objective (the first only orders the tutorial buttons; the second ticks a named objective).
//
// Left as they are: Avoiding Armageddon (the device delivery is ticked by the detonation itself), Beyond the
// Solar System (every objective is a part of the ship) and the station core of the two station contracts (it
// is what says where the station must be).
//
// C# 5 (see build.ps1).

using System;
using System.Collections.Generic;
using Data.ScriptableObject;
using Game.ContractsObjectives;
using HarmonyLib;

namespace ResultOnlyContracts
{
    internal static class ContractObjectives
    {
        private const string IndexMark = "index in contract";   // Objective.ID2

        private sealed class Rule
        {
            internal readonly int Count;        // objectives in vanilla's list; anything else = the game changed
            internal readonly int[] Remove;     // positions in that list
            internal Rule(int count, params int[] remove) { Count = count; Remove = remove; }
        }

        private static readonly Dictionary<string, Rule> Rules = new Dictionary<string, Rule>
        {
            // contract                                    vanilla list -> removed steps
            { "contract_tutorial_moonorbit",        new Rule(3, 0, 1) },          // build Selene, build probe
            { "contract_tutorial_moonlanding",      new Rule(5, 0, 1, 2) },       // research Helios, build Stratos, build Eagle
            { "contract_tutorial_marsorbit",        new Rule(4, 0, 1, 2) },       // build Falcon, build Selene, build probe
            { "contract_tutorial_slingshot",        new Rule(2, 0) },             // plan a flight to Jupiter orbit
            { "contract_tutorial_spacedock",        new Rule(5, 0, 1, 2, 3) },    // deliver module, steel, plastic, electronics
            { "contract_moon_moonbase",             new Rule(6, 0) },             // Construction Equipment on Luna
            { "contract_moon_lunardepot",           new Rule(3, 0, 1) },          // deliver fuel and mining modules
            { "contract_earth_space_station",       new Rule(7, 0, 1) },          // two researches
            { "contract_mars_marsprep",             new Rule(7, 0, 1) },          // deliver mining module, Construction Equipment
            { "contract_mars_marslanding",          new Rule(7, 0, 1, 2, 3, 4, 5) }, // deliver 4 materials to orbit, research Hermes, build ship in orbit
            { "contract_mars_colony1",              new Rule(2, 0) },             // build Habitat
            { "contract_mars_phoboscarbon",         new Rule(2, 0) },             // deliver mining module to Phobos
            { "contract_mars_space_station",        new Rule(7, 0, 1) },          // two researches
            { "contract_mars_terraform_magnet",     new Rule(2, 0) },             // build the field generator
            { "contract_mars_terraform_waterdrop",  new Rule(2, 0) },             // research the asteroid engine
            { "contract_asteroid_first",            new Rule(2, 0) },             // switch the asteroid layer on
            { "contract_asteroid_mining",           new Rule(3, 0, 1) },          // deliver Construction Equipment, mining module
            { "contract_asteroid_pulling",          new Rule(3, 0, 1) },          // build the engine, deliver it
            { "contract_general_fusionpower",       new Rule(2, 0) },             // research
            { "contract_general_magrail",           new Rule(2, 0) },             // research
            { "contract_general_spaceelevator",     new Rule(3, 0, 1) },          // research, asteroid to Earth orbit
        };

        // Deliveries that named their starting point: any origin counts (fromID -1, which vanilla already uses
        // for most deliveries: "deliver X to Y", by any route and from any base). Positions in vanilla's list.
        // Not here on purpose: the return leg of Lunar Landing (Luna -> Earth), the Lutetia samples and the
        // asteroid pull, where the origin is the point of the objective.
        private static readonly Dictionary<string, Rule> AnyOrigin = new Dictionary<string, Rule>
        {
            { "contract_tutorial_firstorbit",       new Rule(2, 0) },             // telescope to Earth orbit
            { "contract_tutorial_moonorbit",        new Rule(3, 2) },             // probe to Luna
            { "contract_tutorial_moonlanding",      new Rule(5, 3) },             // crew to Luna
            { "contract_tutorial_marsorbit",        new Rule(4, 3) },             // probe to Mars
        };

        // contract ID -> new position of each vanilla position (-1 = removed); only for trimmed contracts
        private static readonly Dictionary<string, int[]> Maps = new Dictionary<string, int[]>();
        private static readonly HashSet<string> Seen = new HashSet<string>();

        private static string Describe(Objective o)
        {
            if (o == null) return "?";
            return o.objectiveType + (o.productItem != null ? " " + o.productItem.ID : "");
        }

        internal static void Trim(ContractDefinition def)
        {
            if (def == null || !Plugin.Enabled.Value) return;
            string id = def.ID;
            if (id == null || !Seen.Add(id)) return;
            List<Objective> list = def.Objectives;
            Rule rule;
            if (AnyOrigin.TryGetValue(id, out rule) && list != null && list.Count == rule.Count)
            {
                List<string> freed = new List<string>();
                foreach (int i in rule.Remove)
                {
                    Objective o = list[i];
                    if (o == null || o.objectiveType != EObjectiveType.Deliver || o.fromID == -1) continue;
                    o.fromID = -1;
                    freed.Add(Describe(o));
                }
                if (freed.Count > 0)
                    Plugin.Log.LogInfo("Contract objectives: " + id + " accepts any origin for " + string.Join(", ", freed.ToArray()) + ".");
            }
            if (!Rules.TryGetValue(id, out rule)) return;
            if (list == null || list.Count != rule.Count)
            {
                Plugin.Log.LogWarning("Contract objectives: " + id + " has " + (list == null ? 0 : list.Count) +
                    " objectives, expected " + rule.Count + "; left as it is.");
                return;
            }

            bool[] gone = new bool[rule.Count];
            foreach (int i in rule.Remove) gone[i] = true;
            int[] map = new int[rule.Count];
            List<Objective> kept = new List<Objective>();
            List<string> removed = new List<string>();
            for (int i = 0; i < rule.Count; i++)
            {
                if (gone[i]) { map[i] = -1; removed.Add(Describe(list[i])); continue; }
                map[i] = kept.Count;
                Objective o = list[i];
                if (o != null && i > 0 && gone[i - 1]) o.needPreviousObjective = false;
                kept.Add(o);
            }
            foreach (Objective o in kept)
            {
                if (o == null || string.IsNullOrEmpty(o.objectiveToMarkDoneAfterThisObjective)) continue;
                bool found = false;
                foreach (Objective k in kept)
                    if (k != null && !ReferenceEquals(k, o) && k.ID == o.objectiveToMarkDoneAfterThisObjective) { found = true; break; }
                if (!found) o.objectiveToMarkDoneAfterThisObjective = "";
            }

            list.Clear();           // the same list object: the definition's field is what the game reads
            list.AddRange(kept);
            Maps[id] = map;
            Plugin.Log.LogInfo("Contract objectives: " + id + " keeps " + kept.Count + " of " + rule.Count +
                " (removed: " + string.Join(", ", removed.ToArray()) + ").");
        }

        // A save written with the full list: drop the states of the removed objectives and renumber the rest.
        internal static void Renumber(ContractDefinition def, CompanyContractData save)
        {
            if (def == null || save == null || def.ID == null) return;
            int[] map;
            if (!Maps.TryGetValue(def.ID, out map)) return;
            List<CompanyObjectiveData> saved = save.ObjectivesDataList;
            if (saved == null || saved.Count != map.Length) return;   // already the short list
            for (int i = saved.Count - 1; i >= 0; i--)
            {
                CompanyObjectiveData cod = saved[i];
                if (cod == null) continue;
                int old = i;
                string prefix = cod.objectiveID;
                string id2 = cod.objectiveID2;
                int at = string.IsNullOrEmpty(id2) ? -1 : id2.LastIndexOf(IndexMark, StringComparison.Ordinal);
                if (at >= 0)
                {
                    int parsed;
                    if (int.TryParse(id2.Substring(at + IndexMark.Length), out parsed) && parsed >= 0 && parsed < map.Length)
                    {
                        old = parsed;
                        prefix = id2.Substring(0, at);
                    }
                }
                if (map[old] < 0) saved.RemoveAt(i);
                else cod.objectiveID2 = prefix + IndexMark + map[old];
            }
        }
    }

    [HarmonyPatch(typeof(CompanyContractData), MethodType.Constructor, new Type[] { typeof(Game.Company), typeof(ContractDefinition) })]
    internal static class ContractObjectivesTrimPatch
    {
        private static void Prefix(ContractDefinition contractDefinition)
        {
            try { ContractObjectives.Trim(contractDefinition); }
            catch (Exception e) { Plugin.Log.LogError("Contract objectives: trimming failed: " + e); }
        }
    }

    [HarmonyPatch(typeof(CompanyContractData), "CopyFromSave")]
    internal static class ContractObjectivesLoadPatch
    {
        private static void Prefix(CompanyContractData __instance, CompanyContractData saveGameData)
        {
            try
            {
                if (__instance == null) return;
                ContractObjectives.Trim(__instance.contractDefinition);
                ContractObjectives.Renumber(__instance.contractDefinition, saveGameData);
            }
            catch (Exception e) { Plugin.Log.LogError("Contract objectives: save migration failed: " + e); }
        }
    }
}
