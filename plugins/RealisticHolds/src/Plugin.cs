// Realistic Holds (see README.md)
// BepInEx 5 plugin for Solar Expanse, with its Teddit data in this folder (spacecraft.yaml: the ship variants).
//
// Every ship has crew seats and holds per class (liquid, bulk, cargo) instead of one payload figure, and the
// player carries crew in seats, not in Crew Compartments:
//   Holds.cs     the table of seats and holds per ship type, the variants and their base ship, resource classes,
//                the seat bonus of the capsule researches; the API Realistic Storage reads.
//   Cabins.cs    a hidden cabin module per crewed ship type, kept in the player's stock beside each parked ship,
//                so the game's own planner, launch, arrival, cyclical and contract code moves the crew; real
//                compartments hidden from the player.
//   Planner.cs   the planner refuses cargo beyond a class's hold or more cabins than ships; cyclical trips are cut
//                to the holds; ship tooltips list seats and holds.
//   Variants.cs  a variant is unlocked with its base ship and flies on its engine (research bonuses included);
//                the seat bonus grows the life-support tank; AI companies see seats as compartment room.
// ObjectInfoData.CreatedCargoToTakeNormal and CompanyObjectiveData.SpacecraftOnRocketLand have try/catch
// blocks, so LeaveFix (BepInEx\shared\LeaveFix.cs) keeps their exits. Written for C# 5 (.NET Framework csc.exe).

using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace RealisticHolds
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "hugos.solarexpanse.realisticholds";
        public const string Name = "Realistic Holds";
        public const string Version = "0.1.0";

        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            bool enabled = Config.Bind("General", "Enabled", true, "Turn the plugin on or off (restart the game).").Value;
            Holds.Bind(Config);
            Cabins.Bind(Config);
            Variants.Bind(Config);
            if (!enabled) { Log.LogInfo(Name + " disabled in config."); return; }

            Harmony h = new Harmony(Guid);
            List<Type> patches = new List<Type>();
            patches.AddRange(Cabins.PatchTypes());
            patches.AddRange(Planner.PatchTypes());
            patches.AddRange(Variants.PatchTypes());
            foreach (Type t in patches)
            {
                try { h.PatchAll(t); }
                catch (Exception e) { Log.LogError("Patch " + t.Name + " failed: " + e); }
            }
            try { SolarExpanseShared.LeaveFix.Apply(h, Log); } catch (Exception e) { Log.LogError("Leave fix failed: " + e); }
            Holds.LogApplied();
            Log.LogInfo(Name + " " + Version + " loaded.");
        }
    }
}
