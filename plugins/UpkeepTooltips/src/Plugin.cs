// Upkeep Tooltips (see README.md)
// BepInEx 5 plugin for Solar Expanse. Needs nothing but the game: no other mod, no Teddit.
//
// Adds an "Upkeep" row to the tooltips of facilities, modules, spacecraft and launch vehicles (UpkeepTooltips.cs).
// GetFacilityStats has try/finally blocks, so LeaveFix (BepInEx\shared\LeaveFix.cs) keeps their exits where the
// game put them. Written for C# 5 (.NET Framework csc.exe).

using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace SolarUpkeepTooltips
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "hugos.solarexpanse.upkeeptooltips";
        public const string Name = "Upkeep Tooltips";
        public const string Version = "1.0.0";

        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            Harmony h = new Harmony(Guid);
            int ok = 0;
            foreach (Type t in UpkeepUi.PatchTypes)
            {
                try { h.PatchAll(t); ok++; }
                catch (Exception e) { Log.LogError("Patch " + t.Name + " failed: " + e); }
            }
            try { SolarExpanseShared.LeaveFix.Apply(h, Log); } catch (Exception e) { Log.LogError("Leave fix failed: " + e); }
            Log.LogInfo(Name + " " + Version + " loaded, " + ok + " of " + UpkeepUi.PatchTypes.Length +
                " tooltip patches (facilities and modules, launch vehicles, spacecraft).");
        }
    }
}
