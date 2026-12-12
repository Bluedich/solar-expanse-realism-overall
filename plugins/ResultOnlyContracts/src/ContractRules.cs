// Contract rules: the Space Dock contract is taken out of the contract chain, and First Orbit hands out a rocket
// that can lift the 25 t space telescope (FirstOrbitGiftPass, below).
//
// Vanilla chain: Lunar Landing -> Space Dock -> Moonbase Alpha, and Space Dock is also one of the two parts
// that open Humans on Mars (the other is Preparation for Human Landing on Mars 2). Space Dock asks for an
// orbital shipyard in Earth orbit, which here needs In-Orbit Production, so a Moon base (which needs nothing
// in orbit) would wait for years behind it.
//
// A contract reward of type Unlock/UnlockContract activates the named contract for the company
// (Company.UnlockFeature -> ContractManager.UpdateUnlock -> ActivateContractForCompany). So:
//
//  1. Splice. In every contract whose rewards open Space Dock (Lunar Landing), that reward is replaced by
//     Space Dock's own contract-opening rewards, the same Reward objects: Moonbase Alpha, and its part of
//     Humans on Mars ("PartOfContract", which the game counts per contract definition, so the part still
//     has to be handed out by someone). Nothing opens Space Dock any more. Contract definitions live for the
//     whole game session, so this is done once.
//  2. Companies that already have Space Dock active (start saves, older saves) get it cancelled with the
//     game's own CancelContractForCompany (the state the Decline button sets; no list shows it) and receive
//     the same follow-up rewards. Companies that completed it keep it as it is.
//
// Dropped with the contract: its money reward. Its other reward, the cyclical-mission interface, is given to
// everyone by CyclicalMissions.cs.
//
// C# 5 (see build.ps1).

using System;
using System.Collections.Generic;
using System.Reflection;
using Data.ScriptableObject;
using Game.ContractsObjectives;
using HarmonyLib;
using Manager;
using ScriptableObjectScripts;

namespace ResultOnlyContracts
{
    [HarmonyPatch(typeof(ObjectInfoManager), "Update")]
    internal static class SpaceDockContractPass
    {
        internal const string DockId = "contract_tutorial_spacedock";
        private static float next;
        private static bool failed, spliced;
        private static FieldInfo fRewards;
        private static List<Reward> followers;   // Space Dock's rewards that open other contracts

        private static void Postfix()
        {
            if (failed || !Plugin.RemoveSpaceDock.Value) return;
            float now = UnityEngine.Time.unscaledTime;
            if (now < next) return;
            next = now + 5f;
            try
            {
                if (!spliced) Splice();
                if (followers != null) Migrate();
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Contract rules failed; the Space Dock contract may still appear: " + e);
            }
        }

        private static bool OpensContract(Reward r)
        {
            return r != null && r.rewardType == EReward.Unlock && r.unlockData != null &&
                   r.unlockData.actionUnlock == EActionUnlock.UnlockContract;
        }

        private static List<Reward> RewardsOf(ContractDefinition def)
        {
            if (fRewards == null) fRewards = AccessTools.Field(typeof(ContractDefinition), "rewards");
            List<Reward> list = fRewards != null ? fRewards.GetValue(def) as List<Reward> : null;
            return list ?? def.Rewards;
        }

        private static string Describe(Reward r)
        {
            return r.unlockData.parameter1 +
                (r.unlockData.unlockContractAdvance == Game.CompanyScripts.UnlockData.EUnlockContractAdvance.PartOfContract ? " (part)" : "");
        }

        private static void Splice()
        {
            AllScriptableObjectManager som = SerializedMonoBehaviourSingleton<AllScriptableObjectManager>.Instance;
            if (som == null || som.AllContract == null) return;
            List<ContractDefinition> all = som.AllContract.List;
            if (all == null || all.Count == 0) return;

            ContractDefinition dock = null;
            foreach (ContractDefinition d in all)
                if (d != null && d.ID == DockId) { dock = d; break; }
            spliced = true;
            if (dock == null) { Plugin.Log.LogWarning("Contract rules: " + DockId + " not found; nothing to remove."); return; }

            List<Reward> follow = new List<Reward>();
            List<string> names = new List<string>();
            List<Reward> own = RewardsOf(dock);
            if (own != null)
                foreach (Reward r in own)
                    if (OpensContract(r) && r.unlockData.parameter1 != DockId) { follow.Add(r); names.Add(Describe(r)); }

            List<string> changed = new List<string>();
            foreach (ContractDefinition d in all)
            {
                if (d == null || ReferenceEquals(d, dock)) continue;
                List<Reward> list = RewardsOf(d);
                if (list == null) continue;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    Reward r = list[i];
                    if (!OpensContract(r) || r.unlockData.parameter1 != DockId) continue;
                    list.RemoveAt(i);
                    int at = i;
                    foreach (Reward f in follow)
                        if (!list.Contains(f)) list.Insert(at++, f);
                    if (!changed.Contains(d.ID)) changed.Add(d.ID);
                }
            }
            followers = follow;
            Plugin.Log.LogInfo("Contract rules: Space Dock removed from the contract chain. " +
                (changed.Count > 0 ? string.Join(", ", changed.ToArray()) : "no contract") + " now opens: " +
                (names.Count > 0 ? string.Join(", ", names.ToArray()) : "nothing") + ".");
        }

        // Companies that already have Space Dock running: cancel it and hand out what it would have opened.
        private static void Migrate()
        {
            if (LoadSaveManager.OnExtractAllFromSaveData) return;
            ContractManager cm = MonoBehaviourSingleton<ContractManager>.Instance;
            if (cm == null || cm.ContractsInstances == null) return;
            Contract dock = null;
            foreach (KeyValuePair<ContractDefinition, Contract> kv in cm.ContractsInstances)
                if (kv.Key != null && kv.Key.ID == DockId) { dock = kv.Value; break; }
            if (dock == null || dock.PerCompanyContractData == null) return;

            foreach (KeyValuePair<Game.Company, CompanyContractData> kv in
                     new List<KeyValuePair<Game.Company, CompanyContractData>>(dock.PerCompanyContractData))
            {
                Game.Company c = kv.Key;
                CompanyContractData data = kv.Value;
                if (c == null || data == null || data.currentState != ContractManager.EContractState.Active) continue;
                cm.CancelContractForCompany(c, dock);
                data.CleanUpEvents();   // its objectives stop listening
                foreach (Reward r in followers) c.UnlockFeature(r.unlockData, false);
                Plugin.Log.LogInfo("Contract rules: " + c.ID + " had Space Dock active; cancelled it and opened what it led to.");
            }
        }
    }

    // First Orbit hands out a Sparrow and a space telescope when a company accepts it (Contract.StartContract ->
    // GiveRewards with the definition's rewardsStartContract), and asks for the telescope in Earth orbit. The telescope
    // is a 25 t module here (Realistic Economy's Teddit data), which a Sparrow (10 t) cannot lift, so the gift becomes the rocket in
    // [Contracts] FirstOrbitLaunchVehicle (default the Hawk, 25 t). Contract definitions live for the whole game
    // session, so this is done once; contracts already accepted keep what they handed out.
    [HarmonyPatch(typeof(ObjectInfoManager), "Update")]
    internal static class FirstOrbitGiftPass
    {
        internal const string ContractId = "contract_tutorial_firstorbit";
        private static bool done;
        private static float next;

        private static void Postfix()
        {
            if (done) return;
            float now = UnityEngine.Time.unscaledTime;
            if (now < next) return;
            next = now + 2f;
            Apply();
        }

        internal static void Apply()
        {
            if (done) return;
            try
            {
                string want = (Plugin.FirstOrbitLaunchVehicle.Value ?? "").Trim();
                if (want.Length == 0) { done = true; return; }
                AllScriptableObjectManager som = SerializedMonoBehaviourSingleton<AllScriptableObjectManager>.Instance;
                if (som == null || som.AllContract == null || som.AllContract.List == null || som.AllLaunchVehicleType == null) return;
                List<ContractDefinition> all = som.AllContract.List;
                if (all.Count == 0) return;
                LaunchVehicleType lv = null;
                foreach (LaunchVehicleType t in som.AllLaunchVehicleType.List)
                    if (t != null && t.ID == want) { lv = t; break; }
                done = true;
                if (lv == null) { Plugin.Log.LogWarning("Contract rules: launch vehicle " + want + " not found; First Orbit keeps its gift."); return; }
                foreach (ContractDefinition d in all)
                {
                    if (d == null || d.ID != ContractId || d.RewardsStartContract == null) continue;
                    foreach (Reward r in d.RewardsStartContract)
                    {
                        if (r == null || r.rewardType != EReward.GiveObject || r.launchVehicleType == null) continue;
                        string old = r.launchVehicleType.ID;
                        if (old == want) continue;
                        r.launchVehicleType = lv;
                        Plugin.Log.LogInfo("Contract rules: First Orbit now hands out " + want + " instead of " + old +
                            " (the space telescope is a 25 t module).");
                    }
                    return;
                }
                Plugin.Log.LogWarning("Contract rules: " + ContractId + " not found; nothing to change.");
            }
            catch (Exception e)
            {
                done = true;
                Plugin.Log.LogError("Contract rules: changing First Orbit's gift failed: " + e);
            }
        }
    }

    // A cancelled Space Dock must never pay out: its follow-up contracts were already handed over.
    [HarmonyPatch(typeof(Contract), "FinishContractForCompany")]
    internal static class SpaceDockFinishPatch
    {
        private static bool Prefix(Contract __instance)
        {
            if (!Plugin.RemoveSpaceDock.Value || __instance == null || __instance.ContractDefinition == null) return true;
            return __instance.ContractDefinition.ID != SpaceDockContractPass.DockId;
        }
    }
}
