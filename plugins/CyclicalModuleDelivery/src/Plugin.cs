// Cyclical Module Delivery (see README.md)
// BepInEx 5 plugin for Solar Expanse. Needs nothing but the game: no other mod, no Teddit.
//
// Cyclical missions carry any module that can be cargo, not only crew compartments. The work is in
// CyclicalCargo.cs. ObjectInfoData.AddResourcesAndModules has try/catch blocks, so LeaveFix
// (BepInEx\shared\LeaveFix.cs) keeps their exits where the game put them: without it every delivered module
// was also given back to the origin. Written for C# 5 (.NET Framework csc.exe).

using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace CyclicalModuleDelivery
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "hugos.solarexpanse.cyclicalmoduledelivery";
        public const string Name = "Cyclical Module Delivery";
        public const string Version = "1.0.0";

        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            CyclicalCargo.Bind(Config);
            Harmony h = new Harmony(Guid);
            foreach (Type t in CyclicalCargo.PatchTypes())
            {
                try { h.PatchAll(t); }
                catch (Exception e) { Log.LogError("Patch " + t.Name + " failed: " + e); }
            }
            CyclicalCargo.LogApplied();
            try { SolarExpanseShared.LeaveFix.Apply(h, Log); } catch (Exception e) { Log.LogError("Leave fix failed: " + e); }
            Log.LogInfo(Name + " " + Version + " loaded.");
        }
    }
}
