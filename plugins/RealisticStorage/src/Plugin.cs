// Realistic Storage (see README.md)
// BepInEx 5 plugin for Solar Expanse. Needs nothing but the game.
//
// What a company can store at a location (a body's surface or its orbit) is limited by what is there to hold it:
// its buildings and the holds of its ships parked there. The work is in Storage.cs. ObjectInfoData.UpdateMining
// has try/finally blocks, so LeaveFix (BepInEx\shared\LeaveFix.cs) keeps their exits where the game put them.
// Written for C# 5 (.NET Framework csc.exe).

using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace RealisticStorage
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "hugos.solarexpanse.realisticstorage";
        public const string Name = "Realistic Storage";
        public const string Version = "0.1.0";

        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            Storage.Bind(Config);
            StartStorage.Bind(Config);
            Harmony h = new Harmony(Guid);
            foreach (Type t in Storage.PatchTypes())
            {
                try { h.PatchAll(t); }
                catch (Exception e) { Log.LogError("Patch " + t.Name + " failed: " + e); }
            }
            try { SolarExpanseShared.LeaveFix.Apply(h, Log); } catch (Exception e) { Log.LogError("Leave fix failed: " + e); }
            Storage.LogApplied();
            Log.LogInfo(Name + " " + Version + " loaded.");
        }
    }
}
