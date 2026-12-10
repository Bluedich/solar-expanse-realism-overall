// Result-Only Contracts (see README.md)
// BepInEx 5 plugin for Solar Expanse. Needs nothing but the game: no other mod, no Teddit.
//
// Contracts keep the objectives that state their end result and lose the ones that prescribe the way
// (research this, build that vehicle, deliver the equipment first). The work is in ContractObjectives.cs.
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

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true,
                "Contracts ask only for their end result: the objectives that prescribe the way (research this, build that " +
                "rocket or ship, deliver the equipment first) are removed, e.g. Lunar Landing keeps 'land a crew on Luna' and " +
                "'bring it back'. Applies to saves too. false = vanilla objectives (restart the game after changing it).");

            Harmony h = new Harmony(Guid);
            foreach (Type t in new[] { typeof(ContractObjectivesTrimPatch), typeof(ContractObjectivesLoadPatch) })
            {
                try { h.PatchAll(t); }
                catch (Exception e) { Log.LogError("Patch " + t.Name + " failed: " + e); }
            }
            Log.LogInfo(Name + " " + Version + " loaded" + (Enabled.Value ? "." : " (switched off in the config)."));
        }
    }
}
