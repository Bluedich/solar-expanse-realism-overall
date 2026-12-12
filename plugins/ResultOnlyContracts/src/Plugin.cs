// Result-Only Contracts (see README.md)
// BepInEx 5 plugin for Solar Expanse. Needs nothing but the game: no other mod, no Teddit.
//
// Contracts keep the objectives that state their end result and lose the ones that prescribe the way
// (research this, build that vehicle, deliver the equipment first). The work is in ContractObjectives.cs.
//
// The contract chain: the Space Dock contract leaves the chain and First Orbit hands out a rocket that lifts its
// telescope (ContractRules.cs); cyclical missions, Space Dock's other reward, are open from the start
// (CyclicalMissions.cs).
//
// Written for C# 5 so it builds with the .NET Framework csc.exe that ships with Windows.

using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ResultOnlyContracts
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "hugos.solarexpanse.resultonlycontracts";
        public const string Name = "Result-Only Contracts";
        public const string Version = "1.0.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<bool> CyclicalFromStart;
        internal static ConfigEntry<bool> RemoveSpaceDock;
        internal static ConfigEntry<string> FirstOrbitLaunchVehicle;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true,
                "Contracts ask only for their end result: the objectives that prescribe the way (research this, build that " +
                "rocket or ship, deliver the equipment first) are removed, e.g. Lunar Landing keeps 'land a crew on Luna' and " +
                "'bring it back'. Applies to saves too. false = vanilla objectives (restart the game after changing it).");

            CyclicalFromStart = Config.Bind("Missions", "CyclicalFromStart", true,
                "Every company can plan cyclical (repeating) missions from the first day. false = vanilla: they come as a " +
                "reward of the Space Dock contract, which needs an orbital shipyard. Applies to saves too; switching it off " +
                "does not take the unlock back from a game that already has it.");
            RemoveSpaceDock = Config.Bind("Contracts", "RemoveSpaceDock", true,
                "Take the Space Dock contract out of the contract chain: Lunar Landing opens Moonbase Alpha directly and " +
                "hands out Space Dock's part of Humans on Mars. A company that has Space Dock active gets it cancelled and " +
                "moves on; one that completed it is not touched. Its money reward is dropped. false = vanilla chain (restart " +
                "the game after changing it); keep [Missions] CyclicalFromStart on while this is on, since Space Dock was the " +
                "only source of cyclical missions.");
            FirstOrbitLaunchVehicle = Config.Bind("Contracts", "FirstOrbitLaunchVehicle", "id_Rocket_RocketType7",
                "The rocket the First Orbit contract hands out with its space telescope, when a company accepts it. Vanilla " +
                "gives a Sparrow (10 t); with Realistic Economy's Teddit data the telescope is a 25 t module, so the default is the Hawk " +
                "(id_Rocket_RocketType7, 25 t). Empty = vanilla. Contracts already accepted keep what they handed out.");

            Harmony h = new Harmony(Guid);
            foreach (Type t in new[] { typeof(ContractObjectivesTrimPatch), typeof(ContractObjectivesLoadPatch),
                typeof(CyclicalMissionPass), typeof(SpaceDockContractPass), typeof(SpaceDockFinishPatch), typeof(FirstOrbitGiftPass) })
            {
                try { h.PatchAll(t); }
                catch (Exception e) { Log.LogError("Patch " + t.Name + " failed: " + e); }
            }
            Log.LogInfo(Name + " " + Version + " loaded" + (Enabled.Value ? "." : " (switched off in the config)."));
        }
    }
}
