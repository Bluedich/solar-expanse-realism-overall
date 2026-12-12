// Debug Agency (see README.md)
// BepInEx 5 plugin for Solar Expanse: a sixth, player-only company for testing, with every research finished
// and $100B. Needs nothing but the game; the realism pack's Realistic Rockets gives it a base on Earth. The
// company is built in DebugAgency.cs; ResearchGrant.cs finishes its research. Written for C# 5.

using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace SolarDebugAgency
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "hugos.solarexpanse.debugagency";
        public const string Name = "Debug Agency";
        public const string Version = "1.0.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> DebugEnabled;
        internal static ConfigEntry<double> DebugStartMoney;
        internal static ConfigEntry<bool> DebugHiddenResearch;
        internal static ConfigEntry<string> DebugDonor;

        private void Awake()
        {
            Log = Logger;
            DebugEnabled = Config.Bind("DebugAgency", "Enabled", true,
                "Show the Debug Agency on the new-game screen: a sixth, player-only company for testing, with every research " +
                "finished and StartMoney in the bank. Games already started with it keep working when this is off.");
            DebugStartMoney = Config.Bind("DebugAgency", "StartMoney", 100000000000d,
                "The Debug Agency's starting money, in dollars as the game shows them. It is used as written: neither the " +
                "difficulty setting nor Realistic Economy's MoneyScale changes it.");
            DebugHiddenResearch = Config.Bind("DebugAgency", "IncludeHiddenResearch", false,
                "Also finish the research the game hides (isLocked: cut content that nothing unlocks). Off by default, so the " +
                "Debug Agency has exactly what a company that finished the whole research tree would have.");
            DebugDonor = Config.Bind("DebugAgency", "Donor", "NASA",
                "The company the Debug Agency is copied from: its scene object, its settings and its entry in the start save " +
                "(ship designs, interface unlocks). Ships, rockets, missions and research in progress are not copied.");

            Harmony h = new Harmony(Guid);
            foreach (Type t in new[] { typeof(DebugAgencyMenuPatch), typeof(DebugAgencyScenePatch), typeof(DebugAgencyStartSavePatch),
                typeof(DebugAgencyReferencePatch), typeof(DebugAgencyTextPatch), typeof(ResearchGrantLoadPatch) })
            {
                try { h.PatchAll(t); }
                catch (Exception e) { Log.LogError("Patch " + t.Name + " failed: " + e); }
            }
            Log.LogInfo(Name + " " + Version + " loaded.");
        }
    }
}
