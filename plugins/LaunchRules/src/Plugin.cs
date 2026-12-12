// Launch Rules (see README.md)
// BepInEx 5 plugin for Solar Expanse. Needs nothing but the game: no other mod, no Teddit.
//
// Mission-planner fixes for the player's launches: payload and fuel checks, fuel from orbit, launches without
// a rocket, descent burns, the orbital payload container, tooltips. Our own rewrite of the third-party Launch
// Fix mod (it refuses to run while Launch Fix is installed). The rules are in LaunchRules.cs; the
// [LaunchRules] config section switches each one.
//
// Several patched planner methods have try/catch blocks, so LeaveFix (BepInEx\shared\LeaveFix.cs) keeps their
// exits where the game put them. Written for C# 5 (.NET Framework csc.exe).

using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace SolarLaunchRules
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "hugos.solarexpanse.launchrules";
        public const string Name = "Launch Rules";
        public const string Version = "1.0.0";

        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            if (!LaunchRules.Bind(Config)) return;
            Harmony h = new Harmony(Guid);
            foreach (Type t in LaunchRules.PatchTypes)
            {
                try { h.PatchAll(t); }
                catch (Exception e) { Log.LogError("Patch " + t.Name + " failed: " + e); }
            }
            LaunchRules.LogApplied();
            try { SolarExpanseShared.LeaveFix.Apply(h, Log); } catch (Exception e) { Log.LogError("Leave fix failed: " + e); }
            Log.LogInfo(Name + " " + Version + " loaded.");
        }
    }
}
