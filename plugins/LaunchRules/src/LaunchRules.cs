// Launch rules - mission-planner fixes for player missions (the Launch Rules plugin; see README.md).
//
// Our own implementation of the behaviour of the third-party "Launch Fix" mod (com.launchfix 0.1.0), so
// the mods do not depend on it. Every rule is a toggle in the [LaunchRules] config section. The rules apply
// to the player's missions only (the AI plans with the vanilla rules), except AiCampaignLaunchers below.
//
// LvFullTanks (a rocket burns its whole propellant load whatever it carries) is our own addition.
//
// AiCampaignLaunchers is the one rule for AI companies only. The AI flies a spacecraft on a single rocket
// that must lift ship + cargo + the fuel for the whole trip, and it cannot plan tanker flights. For the
// launchers listed, AI companies therefore get the payload and propellant of a whole refuelling campaign in
// one launch, while the player flies each launch. None by default; the realism pack lists Eagle in its config.
//
// Works on the game alone; Realistic Spacecraft's real payloads and propellant loads are what the defaults are
// tuned for (see LvDryMass below).
//
// Two rules are off by default:
//   - LvDryMass (rocket dry mass counted against payload, as a percentage of costLaunch). Realistic
//     Rockets' maxPayload is real payload to orbit, already net of the rocket's own mass, and with
//     realistic propellant loads Launch Fix's 5-8 % exceeds the whole capacity (Hawk: 25 t dry vs 25 t
//     payload). Launch Fix has it on by default.
//   - FuelCalcDiagnostics (verbose debug logging; off in Launch Fix too).
//
// Several rules patch the same game method and hand state to each other. Where Launch Fix relied on
// Harmony priorities for the order, the rules are merged here into one patch method that runs them in
// that order. Written for C# 5 (.NET Framework csc.exe).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine.UI;
using CustomUpdate;
using Data;
using Data.ScriptableObject;
using Data.ScriptableObject.Terraformation;
using Extensions;
using Game;
using Game.Info;
using Game.ObjectInfoDataScripts;
using Game.UI.Windows.Elements.PlanMissionElements;
using Game.UI.Windows.Elements.PlanMissionElements.PMScheduleElements;
using Game.UI.Windows.Windows;
using Language;
using Manager;
using ScriptableObjectScripts;

namespace SolarLaunchRules
{
    internal static class LaunchRules
    {
        internal static bool LvPayloadCheck, SelfLaunchFuelCheck, SelfLaunchCost, SelfLaunchDv, LvOrbitTransfer,
            SupplyMassInFuel, FuelSliderDefault, DetailedTooltips, ScDryMassTooltip, LvGravityCost,
            AtmospherePenalty, OrbitFuelCredit, NoLvFromOrbit, SolarSailNoFuel, LvDryMass, FuelCalcDiagnostics,
            LvFullTanks;

        // Launch vehicle id -> smallest share of a full propellant load a launch burns (0..1); MinLoadDefault
        // for the rest.
        internal static readonly Dictionary<string, double> MinLoad =
            new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        internal static double MinLoadDefault = 1.0;

        // Launch vehicle id -> { payload, launch propellant } that AI companies get instead of the rocket's own.
        internal static readonly Dictionary<string, double[]> AiCampaign =
            new Dictionary<string, double[]>(StringComparer.OrdinalIgnoreCase);

        // Launch vehicle id -> dry mass as a percentage of costLaunch; DryMassDefault for the rest.
        internal static readonly Dictionary<string, double> DryMassRatio =
            new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        internal static double DryMassDefault;

        // Launch vehicle id -> payload factor at AtmosphereReferencePressure.
        internal static readonly Dictionary<string, double> AtmPenalty =
            new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        internal static double AtmReferencePressure = 1.2;

        // LandingDv: ships with a heat shield, bodies without a surface, and the aerobraking curve.
        // AerobrakeShips: spacecraft id -> largest share of the descent its heat shield removes; a negative value
        // means AerobrakeMaxShare.
        internal static bool LandingDv;
        internal static readonly Dictionary<string, double> AerobrakeShips =
            new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        internal static readonly Dictionary<string, bool> NoSurfaceBodies =
            new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        internal static double AerobrakeMaxShare = 0.95, AerobrakePressureScale = 0.0035;

        // ContainerMaxOrbitalSpeed: the orbital payload container does not bring cargo down to a body whose
        // circular orbital speed (km/s) is above this. 0 = no limit (vanilla).
        internal static double ContainerMaxSpeed = 0.05;

        private const string S = "LaunchRules";
        private const string White = "<color=white>{0}</color>";

        internal static readonly Type[] PatchTypes =
        {
            typeof(MaxPayloadOnThisObjectPatch), typeof(StartHermesCasePatch), typeof(CalculateCostStartPatch),
            typeof(AiCampaignCostPatch),
            typeof(CreateFlyPatch), typeof(CheckMaximumPayloadPatch), typeof(CheckLVPatch),
            typeof(MaxValueSliderFuelPatch), typeof(CalculateCostInFuelPatch), typeof(SetTextTooltipPatch),
            typeof(CheckSCNoLVFuelOkPatch), typeof(FunctionCalculateFuelPatch), typeof(GetMassToCalculateFuelPatch),
            typeof(LifeValueSupportChangePatch), typeof(FuelSliderSetDatePatch), typeof(SpacecraftTooltipPatch),
            typeof(SelectLvTooltipPatch), typeof(GetTextToltipPatch), typeof(LvTooltipPatch),
            typeof(FuelCalcDiagnosticsPatch),
            typeof(ContainerListPatch), typeof(ContainerList2Patch), typeof(ContainerPresetPatch),
            typeof(ContainerCyclePatch), typeof(ContainerSchedulePatch), typeof(ContainerShortcutPatch), typeof(ContainerDragPatch),
            typeof(ContainerReturnButtonsPatch), typeof(ContainerReturnAddPatch), typeof(ContainerReturnDragPatch),
            typeof(ContainerReturnSchedulePatch),
        };

        /// <summary>Reads the [LaunchRules] config. Returns false when the rules must not be patched in.</summary>
        internal static bool Bind(ConfigFile cfg)
        {
            bool on = cfg.Bind(S, "Enabled", true,
                "Master switch for all launch rules below (restart the game). They apply to the player's missions only.").Value;

            LvPayloadCheck = cfg.Bind(S, "LvPayloadCheck", true,
                "A launch vehicle must lift the spacecraft's dry mass, its cargo, its supplies and the propellant loaded on " +
                "the ground. Vanilla only checks the cargo. Also caps the fuel slider at what the rocket can lift when the " +
                "game trims fuel to the minimum. With several rockets the capacities add up, but the spacecraft (empty) and " +
                "each module in the cargo must fit on one rocket.").Value;
            OrbitFuelCredit = cfg.Bind(S, "OrbitFuelCredit", true,
                "A spacecraft launched on a rocket from a body that has a low-orbit station fills its tanks from the " +
                "station's stock first. Only the rest rides on the rocket and counts against its payload and launch fuel.").Value;
            LvOrbitTransfer = cfg.Bind(S, "LvOrbitTransfer", true,
                "No spacecraft delta-v is charged when a rocket launches it to the low orbit of the body it starts from. " +
                "The rocket does that whole trip; vanilla also bills the spacecraft a transfer burn.").Value;
            LvGravityCost = cfg.Bind(S, "LvGravityCost", true,
                "Surface gravity scales a rocket's launch fuel once. Vanilla divides the payload capacity by gravity and " +
                "also multiplies the fuel by it, so gravity counts squared.").Value;
            LvFullTanks = cfg.Bind(S, "LvFullTanks", true,
                "A rocket burns its propellant load whatever it carries: launch fuel is charged for at least the " +
                "LvMinLoad share of a full launch. Vanilla scales launch fuel with the mass lifted, so a half-empty " +
                "rocket burns half.").Value;
            string minLoad = cfg.Bind(S, "LvMinLoad", "default:100",
                "Used when LvFullTanks is on. Launch vehicle id:percent, comma-separated: the smallest share of a full " +
                "launch's fuel that one launch burns. 'default' covers rockets not listed; 100 = always a full load, " +
                "0 = vanilla (in proportion to the mass lifted). Kinetic launchers (rails, spin, mass driver, elevator) " +
                "are never affected.").Value;
            string aiCampaign = cfg.Bind(S, "AiCampaignLaunchers", "",
                "For AI companies only. Launch vehicle id:payload:propellant (tonnes), comma-separated: what the " +
                "launcher lifts and burns when an AI company flies it, instead of its own figures. The AI flies a " +
                "spacecraft on one rocket that must lift ship + cargo + the fuel for the whole trip, and cannot plan " +
                "tanker flights. Example (the realism pack's setting): id_Rocket_RocketType4:1500:45000. With Realistic " +
                "Rockets, Eagle is one Starship launch for the player (300 t, 4,600 t of propellant); for the AI it stands " +
                "for the ship's launch plus the tanker flights that fill it: a full Stratos (1,470 t) for 45,000 t. " +
                "Empty (default) = the AI uses the same figures as the player.").Value;
            AtmospherePenalty = cfg.Bind(S, "AtmospherePenalty", true,
                "Kinetic launchers (AtmospherePayloadPenalty) lose payload in an atmosphere.").Value;
            string pen = cfg.Bind(S, "AtmospherePayloadPenalty", "id_LV_launch_spin_Fake:0.05, id_LV_launch_magrails_Fake:0.05",
                "Launch vehicle id:factor, comma-separated. Payload is multiplied by the factor at AtmosphereReferencePressure, " +
                "is unchanged in vacuum and is interpolated linearly in between (never below zero). Defaults: Rotary " +
                "Launcher and Magnetic Launch Rails keep 5 %; a projectile leaving a spin or rail launcher at orbital " +
                "speed in a dense atmosphere loses nearly all of it to drag and heating.").Value;
            AtmReferencePressure = cfg.Bind(S, "AtmosphereReferencePressure", 1.2,
                "Pressure, in the game's units, at which AtmospherePayloadPenalty factors apply in full.").Value;
            SelfLaunchFuelCheck = cfg.Bind(S, "SelfLaunchFuelCheck", true,
                "A spacecraft that launches without a rocket is blocked when its launch fuel plus its transfer fuel exceed " +
                "its tanks.").Value;
            SelfLaunchCost = cfg.Bind(S, "SelfLaunchCost", true,
                "For a launch without a rocket, the launch cost shown and charged is the loaded fuel minus transfer fuel " +
                "and leftover, so the total always equals the fuel slider.").Value;
            SelfLaunchDv = cfg.Bind(S, "SelfLaunchDv", true,
                "For a launch without a rocket, fuel is worked out in two rocket-equation stages from the mass actually " +
                "loaded: first the climb to low orbit (circular orbital speed at the surface), then the transfer. Vanilla " +
                "charges a fixed launch cost based on the minimum transfer fuel.").Value;
            LandingDv = cfg.Bind(S, "LandingDv", true,
                "A spacecraft that lands on a body pays a descent burn on top of the transfer: the circular orbital " +
                "speed at the surface, the mirror of the climb in SelfLaunchDv. Vanilla lands for free. Ships that " +
                "only go to orbit, solar sails and the orbital payload container are not affected.").Value;
            string aeroShips = cfg.Bind(S, "AerobrakeShips",
                "spacecraft_chem_large, spacecraft_chem_large_liner, spacecraft_chem_large_tanker, spacecraft_chem_large_freighter, spacecraft_chem_large_bulker, spacecraft_chem_crewcapsule:0.99, spacecraft_chem_lander:0.99",
                "Used by LandingDv. Spacecraft ids, comma-separated, that have a heat shield: an atmosphere removes " +
                "part of their descent burn. id:share gives that ship its own largest share instead of " +
                "AerobrakeMaxShare. Default: Stratos and its variants (land on their engines: 0.95), the Hestia capsule " +
                "and the Perseus robotic lander (parachutes: 0.99, which leaves 0.08 km/s on Earth).").Value;
            AerobrakeMaxShare = cfg.Bind(S, "AerobrakeMaxShare", 0.95,
                "Largest share of the descent burn a thick atmosphere removes (0..1), for ships listed without a " +
                "share of their own. The rest is the landing burn: 0.95 leaves 0.4 km/s on Earth.").Value;
            AerobrakePressureScale = cfg.Bind(S, "AerobrakePressureScale", 0.0035,
                "Share removed = AerobrakeMaxShare x (1 - exp(-pressure / this)). Pressure is the game's: the body's " +
                "atmosphere as a share of an Earth-like one (Earth about 1). The curve saturates early because even " +
                "Mars, at 0.6 % of Earth's pressure, removes most of the speed: 0.0035 leaves about 0.8 km/s there.").Value;
            string noSurface = cfg.Bind(S, "NoSurfaceBodies", "Sun, Jupiter, Saturn, Uranus, Neptune",
                "Used by LandingDv and ContainerMaxOrbitalSpeed. Body names, comma-separated, with no surface to " +
                "land on: no descent burn is charged there, and the container stays available.").Value;
            ContainerMaxSpeed = cfg.Bind(S, "ContainerMaxOrbitalSpeed", 0.05,
                "The Orbital Payload Container, the game's free transport between a body's low orbit and its " +
                "surface, is not offered for the way down when the body's circular orbital speed at the surface is " +
                "above this many km/s: cargo left in low orbit then needs a ship that can land. A cyclical mission " +
                "from the surface up to low orbit may use it, but comes back down empty. " +
                "0.05 keeps it free on Phobos, Deimos and small asteroids " +
                "(docking at a few m/s); Vesta (0.25), Ceres (0.36), Luna (1.68), Mars and Earth need a lander. " +
                "The way up is not affected. 0 = no limit (vanilla).").Value;
            NoLvFromOrbit = cfg.Bind(S, "NoLvFromOrbit", true,
                "A mission without a rocket whose spacecraft actually departs from somewhere other than the selected " +
                "start (e.g. it is already on a mission) is charged no transfer delta-v.").Value;
            SolarSailNoFuel = cfg.Bind(S, "SolarSailNoFuel", true,
                "Solar sails need no fuel: fuel need and loaded fuel are zero and the no-rocket fuel check passes.").Value;
            SupplyMassInFuel = cfg.Bind(S, "SupplyMassInFuel", true,
                "Life-support supplies set with the slider count as mass in the fuel calculation and the payload check; " +
                "their mass is shown next to the life-support time.").Value;
            FuelSliderDefault = cfg.Bind(S, "FuelSliderDefault", true,
                "With a rocket selected, the fuel slider starts at what the rocket can still lift (plus fuel waiting in " +
                "orbit) instead of a full tank, and its range covers the whole tank.").Value;
            DetailedTooltips = cfg.Bind(S, "DetailedTooltips", true,
                "When the planner blocks a mission, the tooltip lists the numbers behind it (payload vs capacity, burn " +
                "time, fuel, supplies).").Value;
            ScDryMassTooltip = cfg.Bind(S, "ScDryMassTooltip", true, "Spacecraft tooltips show the dry mass.").Value;
            LvDryMass = cfg.Bind(S, "LvDryMass", false,
                "Count the rocket's own dry mass (LvDryMassRatio) against its payload capacity and in its launch fuel, " +
                "and show it in rocket tooltips. Keep this off with Realistic Spacecraft's Teddit data: its payload figures are real " +
                "payload to orbit, already net of the rocket's own mass, and with realistic propellant loads the " +
                "default ratios exceed the whole capacity (Hawk: 25 t dry vs 25 t payload).").Value;
            string ratios = cfg.Bind(S, "LvDryMassRatio",
                "default:5, id_Rocket_RocketType1:5, id_Rocket_RocketType2:6, id_Rocket_RocketType3:7, id_Rocket_RocketType7:5, " +
                "id_Rocket_RocketType4:7, lv_chem_seadragon:4, lv_chemadvanced:8, lv_nuke_small:13, lv_nuke_mid:12, lv_nuke_large:10",
                "Used only when LvDryMass is on. Launch vehicle id:percent, comma-separated: dry mass = costLaunch x " +
                "percent / 100. 'default' covers rockets not listed; 0 means no dry mass. The defaults are Launch Fix's, " +
                "tuned for vanilla costLaunch (Sparrow, Kestrel, Falcon, Hawk, Eagle, Albatross, Condor, Pelican, Magpie, " +
                "Teratorn).").Value;
            FuelCalcDiagnostics = cfg.Bind(S, "FuelCalcDiagnostics", false,
                "Log the inputs and results of every fuel calculation in the planner (verbose; for debugging).").Value;

            AtmPenalty.Clear();
            foreach (string part in pen.Split(','))
            {
                string[] kv = part.Trim().Split(':');
                double f;
                if (kv.Length == 2 && kv[0].Trim().Length > 0 &&
                    double.TryParse(kv[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out f))
                    AtmPenalty[kv[0].Trim()] = Math.Max(0.0, Math.Min(1.0, f));
                else if (part.Trim().Length > 0)
                    Plugin.Log.LogError("Bad [LaunchRules] AtmospherePayloadPenalty entry: " + part.Trim());
            }
            if (!(AtmReferencePressure > 0)) AtmReferencePressure = 1.2;

            AerobrakeShips.Clear();
            foreach (string part in aeroShips.Split(','))
            {
                string[] kv = part.Trim().Split(':');
                if (kv[0].Trim().Length == 0) continue;
                double share = -1.0;
                if (kv.Length == 2 &&
                    double.TryParse(kv[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out share))
                    share = Math.Max(0.0, Math.Min(1.0, share));
                else if (kv.Length != 1)
                {
                    Plugin.Log.LogError("Bad [LaunchRules] AerobrakeShips entry: " + part.Trim());
                    share = -1.0;
                }
                AerobrakeShips[kv[0].Trim()] = share;
            }
            if (double.IsNaN(ContainerMaxSpeed) || ContainerMaxSpeed < 0.0) ContainerMaxSpeed = 0.0;
            NoSurfaceBodies.Clear();
            foreach (string part in noSurface.Split(','))
                if (part.Trim().Length > 0) NoSurfaceBodies[part.Trim()] = true;
            AerobrakeMaxShare = Math.Max(0.0, Math.Min(1.0, AerobrakeMaxShare));
            if (!(AerobrakePressureScale > 0)) AerobrakePressureScale = 0.0035;

            MinLoad.Clear();
            MinLoadDefault = 1.0;
            foreach (string part in minLoad.Split(','))
            {
                string[] kv = part.Trim().Split(':');
                double f;
                if (kv.Length == 2 && kv[0].Trim().Length > 0 &&
                    double.TryParse(kv[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out f))
                {
                    f = Math.Max(0.0, Math.Min(100.0, f)) / 100.0;
                    if (kv[0].Trim().Equals("default", StringComparison.OrdinalIgnoreCase)) MinLoadDefault = f;
                    else MinLoad[kv[0].Trim()] = f;
                }
                else if (part.Trim().Length > 0)
                    Plugin.Log.LogError("Bad [LaunchRules] LvMinLoad entry: " + part.Trim());
            }

            AiCampaign.Clear();
            foreach (string part in aiCampaign.Split(','))
            {
                string[] kv = part.Trim().Split(':');
                double pay, prop;
                if (kv.Length == 3 && kv[0].Trim().Length > 0 &&
                    double.TryParse(kv[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out pay) &&
                    double.TryParse(kv[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out prop) &&
                    pay > 0.0 && prop >= 0.0)
                    AiCampaign[kv[0].Trim()] = new double[] { pay, prop };
                else if (part.Trim().Length > 0)
                    Plugin.Log.LogError("Bad [LaunchRules] AiCampaignLaunchers entry: " + part.Trim());
            }

            DryMassRatio.Clear();
            DryMassDefault = 0.0;
            foreach (string part in ratios.Split(','))
            {
                string[] kv = part.Trim().Split(':');
                double f;
                if (kv.Length == 2 && kv[0].Trim().Length > 0 &&
                    double.TryParse(kv[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out f))
                {
                    if (kv[0].Trim().Equals("default", StringComparison.OrdinalIgnoreCase)) DryMassDefault = f;
                    else DryMassRatio[kv[0].Trim()] = f;
                }
                else if (part.Trim().Length > 0)
                    Plugin.Log.LogError("Bad [LaunchRules] LvDryMassRatio entry: " + part.Trim());
            }

            if (!on) { Plugin.Log.LogInfo("Launch rules disabled in config."); return false; }
            string other = FindLaunchFix();
            if (other != null)
            {
                Plugin.Log.LogWarning("Launch rules NOT applied: the Launch Fix mod is still installed (" + other +
                    ") and both would change the same numbers twice. Remove its folder to use the built-in rules.");
                return false;
            }
            return true;
        }

        // The module a cargo entry stands for: its own data, or the module it is bound to.
        internal static SpaceModuleDescriptor DescriptorOf(Cargo c)
        {
            if (c == null) return null;
            SpaceModuleDescriptor d = c.moduleData;
            if (d != null) return d;
            SpaceModule src = c.SourceModule;
            return src != null ? src.facilityDescriptor as SpaceModuleDescriptor : null;
        }

        private static string FindLaunchFix()
        {
            try
            {
                if (BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.launchfix")) return "com.launchfix";
                string[] found = Directory.GetFiles(Paths.PluginPath, "LaunchFix.dll", SearchOption.AllDirectories);
                if (found.Length > 0) return found[0];
            }
            catch (Exception e) { Plugin.Log.LogWarning("Could not check for Launch Fix: " + e.Message); }
            return null;
        }

        internal static void LogApplied()
        {
            List<string> onList = new List<string>(), offList = new List<string>();
            Add(onList, offList, "LvPayloadCheck", LvPayloadCheck);
            Add(onList, offList, "OrbitFuelCredit", OrbitFuelCredit);
            Add(onList, offList, "LvOrbitTransfer", LvOrbitTransfer);
            Add(onList, offList, "LvGravityCost", LvGravityCost);
            Add(onList, offList, "LvFullTanks", LvFullTanks);
            Add(onList, offList, "AtmospherePenalty", AtmospherePenalty);
            Add(onList, offList, "SelfLaunchFuelCheck", SelfLaunchFuelCheck);
            Add(onList, offList, "SelfLaunchCost", SelfLaunchCost);
            Add(onList, offList, "SelfLaunchDv", SelfLaunchDv);
            Add(onList, offList, "LandingDv", LandingDv);
            Add(onList, offList, "ContainerMaxOrbitalSpeed", ContainerMaxSpeed > 0.0);
            Add(onList, offList, "NoLvFromOrbit", NoLvFromOrbit);
            Add(onList, offList, "SolarSailNoFuel", SolarSailNoFuel);
            Add(onList, offList, "SupplyMassInFuel", SupplyMassInFuel);
            Add(onList, offList, "FuelSliderDefault", FuelSliderDefault);
            Add(onList, offList, "DetailedTooltips", DetailedTooltips);
            Add(onList, offList, "ScDryMassTooltip", ScDryMassTooltip);
            Add(onList, offList, "LvDryMass", LvDryMass);
            Add(onList, offList, "FuelCalcDiagnostics", FuelCalcDiagnostics);
            Plugin.Log.LogInfo("Launch rules on: " + string.Join(", ", onList.ToArray()) +
                (offList.Count > 0 ? ". Off: " + string.Join(", ", offList.ToArray()) : "") +
                ". Atmosphere penalty entries: " + AtmPenalty.Count +
                ". AI campaign launchers: " + AiCampaign.Count + ".");
        }

        private static void Add(List<string> on, List<string> off, string name, bool value)
        {
            (value ? on : off).Add(name);
        }

        // ---- shared helpers ----------------------------------------------------------------------------

        internal static PMMissionParameter Param(PMTab tab)
        {
            if ((object)tab == null) return null;
            PlanMissionWindow w = tab.PlanMissionWindow;
            return (object)w == null ? null : w.PMMissionParameter;
        }

        internal static bool IsAICompany(Company company)
        {
            GameManager gm = MonoBehaviourSingleton<GameManager>.Instance;
            if (company == null || gm == null) return false;
            return company != gm.Player;
        }

        internal static bool IsAIMission(PMMissionParameter p)
        {
            return p != null && IsAICompany(p.FlyCompany);
        }

        /// <summary>AiCampaignLaunchers: the payload and launch propellant AI companies get for this launcher.</summary>
        internal static bool AiCampaignOf(LaunchVehicleType lv, out double payload, out double propellant)
        {
            payload = 0.0;
            propellant = 0.0;
            double[] v;
            if (lv == null || AiCampaign.Count == 0 || !AiCampaign.TryGetValue(lv.ID, out v)) return false;
            payload = v[0];
            propellant = v[1];
            return true;
        }

        internal static bool IsAsteroidOrInterstellar(PMMissionParameter p)
        {
            if (p == null) return false;
            CargoAll cargo = p.CargoAll;
            if (cargo != null && cargo.entireAsteroid) return true;
            ISpacecraftInfo sc = p.SC;
            return sc != null && sc.GetTypeSpaceCraft().IsInterstellarShipOrAsteroidPullingShipFromFacility;
        }

        /// <summary>Fuel set on the slider (0 when there is no fuel cargo).</summary>
        internal static double SliderFuel(PMMissionParameter p)
        {
            CargoAll cargo = p.CargoAll;
            if (cargo == null || cargo.cargoFuel == null) return 0.0;
            return cargo.cargoFuel.cargoMassPotencjal;
        }

        /// <summary>Fuel of the mission's type stocked where the spacecraft takes its fuel from.</summary>
        internal static double FuelAtFuelSource(PMMissionParameter p)
        {
            return p.StartHermesCaseDataCheckResources.CheckResourcesInterface(p.FuelNeedToStart);
        }

        internal static string MassFormat()
        {
            return LEManager.Get("UI.MassFormat", null);
        }

        internal static string Mass(double tonnes, string format)
        {
            if (double.IsNaN(tonnes) || double.IsInfinity(tonnes)) return "N/A";
            return MyExtensions.ToPostfixString(tonnes, format, false, false, 0, White);
        }

        internal static string Duration(double totalSeconds)
        {
            if (double.IsNaN(totalSeconds) || double.IsInfinity(totalSeconds)) return "N/A";
            TimeSpan t = TimeSpan.FromSeconds(Math.Abs(totalSeconds));
            if (t.TotalDays >= 1.0) return string.Format("{0}d {1}h", (int)t.TotalDays, t.Hours);
            if (t.TotalHours >= 1.0) return string.Format("{0}h {1}m", (int)t.TotalHours, t.Minutes);
            return string.Format("{0}m {1}s", (int)t.TotalMinutes, t.Seconds);
        }

        // ---- supplies ----------------------------------------------------------------------------------

        internal static bool CountsSliderSupplies(PMMissionParameter p)
        {
            if (p == null || p.CargoAll == null || p.CargoAll.cargoFuel == null) return false;
            if (IsAIMission(p)) return false;
            if (p.FlyCompany != MonoBehaviourSingleton<GameManager>.Instance.Player) return false;
            if (p.ForCyclicalMission) return false;
            if (p.MissionCreator != MissionInfo.EMissionCreator.Manual &&
                p.MissionCreator != MissionInfo.EMissionCreator.DragAndDrop) return false;
            if (p.StageWindow != PlanMissionWindow.EStageWindow.Schedule) return false;
            return p.CargoAll.cargoFuel.lifeSupportValue > 0.0;
        }

        /// <summary>Mass of the life-support supplies set with the slider on the schedule tab.</summary>
        internal static double SliderSupplyMass(PMMissionParameter p)
        {
            if (!CountsSliderSupplies(p)) return 0.0;
            return Math.Max(0.0, p.CargoAll.cargoFuel.lifeSupportValue /
                MonoBehaviourSingleton<GameManager>.Instance.Economic.SupplyToLifeSupportMultiplayer);
        }

        // ---- what the rocket lifts ---------------------------------------------------------------------

        /// <summary>The rocket's own dry mass, estimated from its propellant load. 0 unless LvDryMass is on.</summary>
        internal static double LvDryMassOf(LaunchVehicleType lv)
        {
            if (!LvDryMass || lv == null) return 0.0;
            double percent;
            if (!DryMassRatio.TryGetValue(lv.ID, out percent)) percent = DryMassDefault;
            double ratio = Math.Max(0.0, percent) / 100.0;
            return ratio > 0.0 ? lv.costLaunch * ratio : 0.0;
        }

        /// <summary>Everything on the rocket except propellant: cargo, supplies and the spacecraft itself.</summary>
        internal static double LvNonFuelPayload(PMMissionParameter p)
        {
            if (IsAIMission(p)) return 0.0;
            if (p == null || p.SC == null || p.CargoAll == null) return 0.0;
            double mass = p.CargoAll.CargoCurrent + SliderSupplyMass(p);
            if (p.LV != null) mass += LvDryMassOf(p.LV.GetLaunchVehicleType()) * p.LVCount;
            // A ship that is already in orbit, or is built there, is not lifted.
            if (p.Start != null && p.Start.objectTypes != EObjectTypes.Orbit && !p.SC.GetTypeSpaceCraft().OrbitSC)
                mass += p.SC.GetMass() * p.SCCount;
            return mass;
        }

        /// <summary>Propellant the rocket lifts: all of it, or what the low-orbit stock cannot supply.</summary>
        internal static double LvCarriedFuel(PMMissionParameter p)
        {
            if (IsAIMission(p)) return 0.0;
            if (p == null || p.CargoAll == null) return 0.0;
            double fuel = SliderFuel(p);
            if (p.Start != p.StartHermesCase) return Math.Max(0.0, fuel - FuelAtFuelSource(p));
            return fuel;
        }

        internal static double LvPayload(PMMissionParameter p)
        {
            if (IsAIMission(p)) return 0.0;
            if (p == null || p.CargoAll == null) return 0.0;
            return LvNonFuelPayload(p) + LvCarriedFuel(p);
        }

        internal static double LvCapacity(PMMissionParameter p)
        {
            return p.LV.GetLaunchVehicleType().MaxPayloadOnThisObject(p.Start, p.FlyCompany) * p.LVCount;
        }

        /// <summary>
        /// Several rockets pool their capacity, but a piece that cannot be split must fit on one of them: the ship
        /// itself (empty; its cargo and propellant can ride on the others) and each module in the cargo.
        /// True when a piece does not fit; reports the heaviest such piece. No packing is attempted.
        /// </summary>
        internal static bool OversizedPiece(PMMissionParameter p, out string name, out double mass, out double perRocket)
        {
            name = null;
            mass = 0.0;
            perRocket = 0.0;
            if (p == null || p.LV == null || p.SC == null || p.CargoAll == null) return false;
            if (IsAIMission(p)) return false;
            LaunchVehicleType lv = p.LV.GetLaunchVehicleType();
            if (lv == null) return false;
            perRocket = lv.MaxPayloadOnThisObject(p.Start, p.FlyCompany) - LvDryMassOf(lv);
            if (double.IsNaN(perRocket) || double.IsInfinity(perRocket)) return false;
            double limit = perRocket + 1e-6;

            SpacecraftType type = p.SC.GetTypeSpaceCraft();
            if (p.Start != null && p.Start.objectTypes != EObjectTypes.Orbit && type != null && !type.OrbitSC)
            {
                double ship = p.SC.GetMass();
                if (ship > limit) { mass = ship; name = type.Name; }
            }
            CargoAll all = p.CargoAll;
            List<Cargo>[] lists = { all.listCargo, all.listCargoToOrbit, all.listCargoGravityAssists };
            for (int i = 0; i < lists.Length; i++)
            {
                if (lists[i] == null) continue;
                foreach (Cargo c in lists[i])
                {
                    if (c == null || c.resourceTypeType != EResourceTypeType.modules) continue;
                    if (i == 2 && c.sendOnOrbitWhenAtoBtoC) continue;      // as CargoAll.CargoCurrent counts them
                    double m = c.cargoMass;
                    if (!(m > limit) || m <= mass) continue;
                    SpaceModuleDescriptor d = DescriptorOf(c);
                    mass = m;
                    name = d != null ? d.Name : "Module";
                }
            }
            return name != null;
        }

        /// <summary>Tooltip line for OversizedPiece; empty when everything fits.</summary>
        internal static string OversizedLine(PMMissionParameter p, string format, string start, string end)
        {
            string name;
            double mass, perRocket;
            if (!LvPayloadCheck || !OversizedPiece(p, out name, out mass, out perRocket)) return "";
            return start + "Too large for one rocket: " + name + " " + Mass(mass, format) + " / " +
                Mass(perRocket, format) + " per rocket" + end;
        }

        // LvFullTanks: what the last launch-fuel calculation found, for the tooltip.
        internal static bool FullTanksApplied;
        internal static double FullTanksLoad, FullTanksFloor;

        /// <summary>Smallest share of a full launch's fuel that this rocket burns. 0: in proportion to the load.</summary>
        internal static double MinLoadOf(LaunchVehicleType lv)
        {
            if (!LvFullTanks || lv == null || lv.FakeForFacility) return 0.0;
            double share;
            return MinLoad.TryGetValue(lv.ID, out share) ? share : MinLoadDefault;
        }

        /// <summary>Propellant the rocket can still lift on top of ship, cargo and supplies. Null: not applicable.</summary>
        internal static double? LvFuelBudget(PMMissionParameter p)
        {
            if (IsAIMission(p)) return null;
            if (p == null || p.LV == null || p.SC == null || p.CargoAll == null) return null;
            return Math.Max(0.0, LvCapacity(p) - LvNonFuelPayload(p));
        }

        /// <summary>Highest useful slider value: the rocket's budget plus fuel waiting at the orbital fuel source.</summary>
        internal static double LvAwareSliderLimit(PMMissionParameter p, double fuelBudget)
        {
            if (p == null) return fuelBudget;
            if (p.Start != p.StartHermesCase) return FuelAtFuelSource(p) + fuelBudget;
            return fuelBudget;
        }

        // ---- no-rocket launches ------------------------------------------------------------------------

        internal static double SelfLaunchFuelShortfall(PMMissionParameter p)
        {
            if (IsAIMission(p)) return 0.0;
            if (p.LV != null || p.SC == null || p.CargoAll == null) return 0.0;
            double launch = p.AllFuelNeedLV;
            if (!(launch > 0.0)) return 0.0;
            double tank = p.SC.GetTypeSpaceCraft().GetFuelCapacity(p.FlyCompany) * p.SCCount;
            return Math.Max(0.0, launch + p.MINFuelCost - tank);
        }

        // State handed from the CalculateCostInFuel prefix to the patches that run inside and after it.
        internal static bool SuppressPromotion;          // OrbitFuelCredit: read the game's own StartHermesCase
        internal static bool CostIsSelfLaunch;           // SelfLaunchCost
        internal static double CostLaunchProp;
        internal static bool DvActive;                   // SelfLaunchDv
        internal static double DvOrbV, DvDV1, DvDV2, DvPowBase;
        internal static float DvExhaustV;

        /// <summary>
        /// LandingDv: the descent burn (km/s) this mission's ship pays to land on its target, 0 when it does not
        /// land. vacuumDv is the burn without an atmosphere; aerobrakes says an atmosphere reduced it.
        /// </summary>
        internal static double LandingDvFor(PMMissionParameter p, out double vacuumDv, out bool aerobrakes)
        {
            vacuumDv = 0.0;
            aerobrakes = false;
            if (!LandingDv || p == null || p.SC == null) return 0.0;
            SpacecraftType type = p.SC.GetTypeSpaceCraft();
            // Orbit-only ships unload in low orbit; sails carry no propellant; the container is the game's
            // own orbit-to-surface transport.
            if (type == null || type.OrbitSC || type.LowOrbitContainer || type.SolarSC) return 0.0;
            ObjectInfo target = p.Target;
            if (target == null || target == p.Start) return 0.0;
            switch (target.objectTypes)
            {
                case EObjectTypes.Planet:
                case EObjectTypes.Moons:
                case EObjectTypes.Asteroid:
                case EObjectTypes.Comet:
                case EObjectTypes.DwarfPlanet:
                case EObjectTypes.Protoplanet:
                    break;
                default:
                    return 0.0;
            }
            if (NoSurfaceBodies.ContainsKey(target.ObjectName ?? "")) return 0.0;
            double v = Math.Sqrt(6.67E-11 * target.Mass / target.Radius) / 1000.0;   // km/s, as SelfLaunchDv climbs
            if (double.IsNaN(v) || double.IsInfinity(v) || !(v > 0.0)) return 0.0;
            vacuumDv = v;
            double share;
            if (!AerobrakeShips.TryGetValue(type.ID ?? "", out share)) return v;
            if (share < 0.0) share = AerobrakeMaxShare;
            TerraformationConfig.HabitabilityParametersNew hab = target.HabitabilityParameters;
            double pressure = hab == null ? 0.0 : hab.pressure;
            if (double.IsNaN(pressure) || !(pressure > 0.0)) return v;
            aerobrakes = true;
            return v * (1.0 - share * (1.0 - Math.Exp(-pressure / AerobrakePressureScale)));
        }

        /// <summary>
        /// ContainerMaxOrbitalSpeed: true when the player's orbital payload container may not fly this trip:
        /// from a body's low orbit down to its surface, on a body whose circular orbital speed is above the limit.
        /// A cyclical mission from the surface up to low orbit is allowed: it comes back down empty (ContainerUpCycle).
        /// </summary>
        internal static bool ContainerBlocked(ObjectInfo start, ObjectInfo target, Company company)
        {
            if (!(ContainerMaxSpeed > 0.0)) return false;
            if ((object)start == null || (object)target == null || start == null || target == null) return false;
            if (company == null || IsAICompany(company)) return false;
            if (start.objectTypes != EObjectTypes.Orbit || target.objectTypes == EObjectTypes.Orbit) return false;
            if (!ObjectInfo.CheckOrbitCase(start, target)) return false;
            return ContainerBlockedOnBody(target);
        }

        /// <summary>
        /// True for the player's cyclical mission from a body's surface (a) up to its low orbit (b) on a body where the
        /// container may not bring cargo down: the container may run it, but its way back carries nothing.
        /// </summary>
        internal static bool ContainerUpCycle(ObjectInfo a, ObjectInfo b, Company company)
        {
            if (!(ContainerMaxSpeed > 0.0)) return false;
            if ((object)a == null || (object)b == null || a == null || b == null) return false;
            if (company == null || IsAICompany(company)) return false;
            if (a.objectTypes == EObjectTypes.Orbit || b.objectTypes != EObjectTypes.Orbit) return false;
            if (!ObjectInfo.CheckOrbitCase(a, b)) return false;
            return ContainerBlockedOnBody(a);
        }

        /// <summary>True when one of the planned flight's ships is the container.</summary>
        internal static bool FliesContainer(PMMissionParameter p)
        {
            if (p == null) return false;
            if (IsContainer(p.SC)) return true;
            if (p.SCList != null)
                foreach (ISpacecraftInfo sc in p.SCList)
                    if (IsContainer(sc)) return true;
            return false;
        }

        /// <summary>The game's own information pop-up (one OK button).</summary>
        internal static void ShowInfo(string text)
        {
            try
            {
                Type ui = AccessTools.TypeByName("Game.UI.UIManager");
                PropertyInfo instance = ui == null ? null : AccessTools.Property(ui, "Instance");
                object inst = instance == null ? null : instance.GetValue(null, null);
                MethodInfo show = ui == null ? null : AccessTools.Method(ui, "ShowPopUP", new Type[] { typeof(string), typeof(bool), typeof(bool) });
                if (inst != null && show != null) show.Invoke(inst, new object[] { text, true, false });
            }
            catch (Exception e) { Plugin.Log.LogWarning("Container rule: could not show the pop-up: " + e.Message); }
        }

        /// <summary>True when the container may not bring cargo down to this body's surface.</summary>
        internal static bool ContainerBlockedOnBody(ObjectInfo body)
        {
            if (!(ContainerMaxSpeed > 0.0) || (object)body == null || body == null) return false;
            if (NoSurfaceBodies.ContainsKey(body.ObjectName ?? "")) return false;
            double v = Math.Sqrt(6.67E-11 * body.Mass / body.Radius) / 1000.0;
            if (double.IsNaN(v) || double.IsInfinity(v)) return false;
            return v > ContainerMaxSpeed;
        }

        /// <summary>Tells the player why the container was refused (the game's own pop-up).</summary>
        internal static void ContainerRefused(ObjectInfo body)
        {
            string name = (object)body != null && body != null ? (body.ObjectName ?? "this body") : "this body";
            string text = "Cargo in low orbit cannot simply be dropped to " + name + ".";
            try
            {
                CultureInfo inv = CultureInfo.InvariantCulture;
                double v = Math.Sqrt(6.67E-11 * body.Mass / body.Radius) / 1000.0;
                TerraformationConfig.HabitabilityParametersNew hab = body.HabitabilityParameters;
                double pressure = hab == null ? 0.0 : hab.pressure;
                double removed = pressure > 0.0 && AerobrakePressureScale > 0.0
                    ? AerobrakeMaxShare * (1.0 - Math.Exp(-pressure / AerobrakePressureScale)) : 0.0;
                if (removed < 0.05)
                    // No atmosphere worth the name: a heat shield is of no use here.
                    text += " Landing there takes a descent burn of " + v.ToString("0.##", inv) +
                        " km/s: send it down on a spacecraft that can land.";
                else
                {
                    text += " Landing there takes a descent burn of " + v.ToString("0.##", inv) + " km/s, or about " +
                        (v * (1.0 - removed)).ToString("0.##", inv) + " km/s with a heat shield.";
                    // Above 4 km/s no ship pays the full burn on top of its transfer: the shield is required in practice.
                    text += v > 4.0 ? " A spacecraft with a heat shield is required."
                                    : " Send it down on a spacecraft that can land, best one with a heat shield.";
                }
            }
            catch (Exception) { }
            Plugin.Log.LogInfo("Container rule: refused a container flight down to " + name + " (ContainerMaxOrbitalSpeed).");
            ShowInfo(text);
        }

        internal static bool IsContainer(ISpacecraftInfo sc)
        {
            if (sc == null) return false;
            SpacecraftType type = sc.GetTypeSpaceCraft();
            return type != null && type.LowOrbitContainer;
        }

        private static readonly FieldInfo RowSpacecraftField = AccessTools.Field(typeof(Game.UI.Windows.Elements.ObjectInfoElements.RowRocketData), "spacecraft");

        /// <summary>Takes the container's rows out of a planner ship list.</summary>
        internal static void RemoveContainerRows(System.Collections.IList rows)
        {
            if (rows == null || RowSpacecraftField == null) return;
            for (int i = rows.Count - 1; i >= 0; i--)
            {
                object row = rows[i];
                if (row == null) continue;
                Spacecraft sc = RowSpacecraftField.GetValue(row) as Spacecraft;
                if ((object)sc != null && sc != null && IsContainer(sc)) rows.RemoveAt(i);
            }
        }

        /// <summary>Two rocket-equation burns from the loaded mass: climb to low orbit, then the transfer.</summary>
        internal static void TwoStage(PMMissionParameter p, out double launchFuel, out double transferFuel, out double leftOver)
        {
            double dry = p.GetMassToCalculateFuel();
            double wet = dry + p.CargoAll.cargoFuel.cargoMassPotencjal;
            double afterLaunch = wet * Math.Pow(DvPowBase, -DvOrbV / DvExhaustV);
            launchFuel = wet - afterLaunch;
            double afterTransfer = afterLaunch * Math.Pow(DvPowBase, -(DvDV1 + DvDV2) / DvExhaustV);
            transferFuel = afterLaunch - afterTransfer;
            leftOver = Math.Max(0.0, Math.Floor(afterTransfer - dry));
        }
    }

    // ---- AiCampaignLaunchers, AtmospherePenalty --------------------------------------------------------

    [HarmonyPatch(typeof(LaunchVehicleType), "MaxPayloadOnThisObject")]
    internal static class MaxPayloadOnThisObjectPatch
    {
        private static void Postfix(LaunchVehicleType __instance, ObjectInfo objectInfo, Company company, ref double __result)
        {
            if (double.IsNaN(__result) || !(__result > 0.0)) return;
            if (LaunchRules.IsAICompany(company))
            {
                // AiCampaignLaunchers: gravity and research bonuses are already in the result; swap the base.
                double payload, propellant;
                if (__instance != null && __instance.maxPayload > 0f &&
                    LaunchRules.AiCampaignOf(__instance, out payload, out propellant))
                    __result *= payload / __instance.maxPayload;
                return;
            }
            if (!LaunchRules.AtmospherePenalty) return;
            double factor;
            if (__instance == null || objectInfo == null || !LaunchRules.AtmPenalty.TryGetValue(__instance.ID, out factor)) return;
            TerraformationConfig.HabitabilityParametersNew hab = objectInfo.HabitabilityParameters;
            double pressure = hab == null ? 0.0 : hab.pressure;
            if (!(pressure > 0.0)) return;
            __result *= Math.Max(0.0, 1.0 - (1.0 - factor) * pressure / LaunchRules.AtmReferencePressure);
        }
    }

    // ---- OrbitFuelCredit -------------------------------------------------------------------------------
    // The game's StartHermesCase is the place the spacecraft really departs from and takes fuel from. For a
    // rocket launch from a body with a low-orbit station we answer with that station, so the game draws
    // fuel from its stock.

    [HarmonyPatch(typeof(PMMissionParameter), "StartHermesCase", MethodType.Getter)]
    internal static class StartHermesCasePatch
    {
        private static void Postfix(PMMissionParameter __instance, ref ObjectInfo __result)
        {
            if (!LaunchRules.OrbitFuelCredit || LaunchRules.SuppressPromotion) return;
            if (LaunchRules.IsAIMission(__instance)) return;
            if (__result != __instance.Start) return;
            if (__instance.LV == null) return;
            PlanMissionWindow.EStageWindow stage = __instance.StageWindow;
            if (stage == PlanMissionWindow.EStageWindow.Cargo || stage == PlanMissionWindow.EStageWindow.CargoB) return;
            ObjectInfo start = __instance.Start;
            if (start == null || start.objectTypes == EObjectTypes.Orbit) return;
            if (start.LowOrbitCustom == null) return;
            ObjectInfo orbit = start.LowOrbitCustom.GetObjectInfo();
            if (orbit == null) return;
            __result = orbit;
        }
    }

    [HarmonyPatch(typeof(PMTabSchedule), "CalculateCostStart", new Type[] { typeof(double), typeof(bool) },
        new ArgumentType[] { ArgumentType.Normal, ArgumentType.Out })]
    internal static class CalculateCostStartPatch
    {
        // OrbitFuelCredit: the rocket's launch fuel is charged for the propellant it lifts, not for what
        // comes from the orbital stock.
        private static void Prefix(PMTabSchedule __instance, ref double fuelNoOnOrbit)
        {
            if (!LaunchRules.OrbitFuelCredit) return;
            PMMissionParameter p = LaunchRules.Param(__instance);
            if (p == null || p.Start == null || p.CargoAll == null) return;
            if (LaunchRules.IsAIMission(p)) return;
            if (p.Start.objectTypes == EObjectTypes.Orbit) return;
            if (p.Start == p.StartHermesCase) return;

            double fuel = LaunchRules.SliderFuel(p);
            double inOrbit = LaunchRules.FuelAtFuelSource(p);
            double carried = Math.Max(0.0, fuel - inOrbit);

            // Was the fuel source moved to orbit by our own StartHermesCase patch?
            LaunchRules.SuppressPromotion = true;
            bool promoted = p.Start == p.StartHermesCase;
            LaunchRules.SuppressPromotion = false;
            if (promoted)
            {
                // The game must cost the launch from the surface; the finalizer lifts this again.
                LaunchRules.SuppressPromotion = true;
                fuelNoOnOrbit = -Math.Min(fuel, inOrbit);
                return;
            }
            fuelNoOnOrbit = carried;
        }

        private static void Postfix(PMTabSchedule __instance, double fuelNoOnOrbit, ref double __result)
        {
            PMMissionParameter p = LaunchRules.Param(__instance);

            // LvFullTanks: the game charges costLaunch x (mass lifted / capacity). A rocket is fuelled in full
            // whatever it carries, so the share charged never goes below the rocket's minimum load.
            LaunchRules.FullTanksApplied = false;
            if (LaunchRules.LvFullTanks && __result > 0.0 && p != null && p.LV != null && p.Start != null &&
                p.CargoAll != null && p.CargoAll.cargoFuel != null && !LaunchRules.IsAIMission(p) &&
                p.Start.objectTypes != EObjectTypes.Orbit)
            {
                double floor = LaunchRules.MinLoadOf(p.LV.GetLaunchVehicleType());
                double capacity = LaunchRules.LvCapacity(p);
                if (floor > 0.0 && capacity > 0.0 && !double.IsNaN(capacity) && !double.IsInfinity(capacity))
                {
                    double lifted = p.Start != p.StartHermesCase
                        ? p.AllFuelNeedNotOnPlanet + p.CargoAll.CargoCurrent
                        : p.GetMassToCalculateFuel() + p.CargoAll.cargoFuel.cargoMassPotencjal;
                    lifted += fuelNoOnOrbit;
                    double load = lifted / capacity;
                    if (load > 1E-06 && load < floor)
                    {
                        __result = Math.Round(__result * floor / load * 10.0) / 10.0;
                        LaunchRules.FullTanksApplied = true;
                        LaunchRules.FullTanksLoad = load;
                        LaunchRules.FullTanksFloor = floor;
                    }
                }
            }

            // LvDryMass: the rocket burns fuel to lift itself too, in proportion to the mass it carries.
            if (LaunchRules.LvDryMass && __result > 0.0 && p != null && p.LV != null && p.CargoAll != null &&
                p.CargoAll.cargoFuel != null && !LaunchRules.IsAIMission(p))
            {
                double dry = LaunchRules.LvDryMassOf(p.LV.GetLaunchVehicleType()) * p.LVCount;
                if (dry > 0.0)
                {
                    double lifted = p.Start != p.StartHermesCase
                        ? p.AllFuelNeedNotOnPlanet + p.CargoAll.CargoCurrent
                        : p.GetMassToCalculateFuel() + p.CargoAll.cargoFuel.cargoMassPotencjal;
                    lifted += fuelNoOnOrbit;
                    if (lifted > 0.0) __result = Math.Round(__result * (lifted + dry) / lifted * 10.0) / 10.0;
                }
            }

            // LvGravityCost: undo one of the two gravity factors.
            if (LaunchRules.LvGravityCost && __result > 0.0 && p != null && p.LV != null && p.Start != null &&
                !LaunchRules.IsAIMission(p))
            {
                GameManager gm = MonoBehaviourSingleton<GameManager>.Instance;
                Company player = gm == null ? null : gm.Player;
                ObjectInfo home = player == null ? null : player.mainObjectInfo;
                if (home != null)
                {
                    double massRatio = p.Start.Mass / home.Mass;
                    double radiusRatioSq = Math.Pow(p.Start.Radius / home.Radius, 2.0);
                    if (Math.Abs(radiusRatioSq) >= 1E-05)
                    {
                        double gravity = massRatio / radiusRatioSq;   // surface gravity relative to the home world
                        if (gravity > 1E-09) __result = Math.Round(__result / gravity * 10.0) / 10.0;
                    }
                }
            }

            // SelfLaunchCost: remember that this calculation is a launch without a rocket from a surface.
            if (LaunchRules.SelfLaunchCost && p != null && p.LV == null && p.SC != null && !LaunchRules.IsAIMission(p) &&
                p.Start != null && p.Start.objectTypes != EObjectTypes.Orbit)
                LaunchRules.CostIsSelfLaunch = true;
        }

        private static void Finalizer()
        {
            LaunchRules.SuppressPromotion = false;
        }
    }

    // AiCampaignLaunchers: the game charges costLaunch x (mass lifted / capacity). The capacity already is the
    // campaign's (MaxPayloadOnThisObjectPatch); here the propellant becomes the campaign's too. Patched on
    // the static overload, which every launch-fuel calculation ends in.
    [HarmonyPatch(typeof(PMTabSchedule), "CalculateCostStart",
        new Type[] { typeof(PMMissionParameter), typeof(double), typeof(bool) },
        new ArgumentType[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out })]
    internal static class AiCampaignCostPatch
    {
        private static void Postfix(PMMissionParameter __0, ref double __result)
        {
            if (!(__result > 0.0) || __0 == null || __0.LV == null) return;
            if (!LaunchRules.IsAIMission(__0)) return;
            LaunchVehicleType lv = __0.LV.GetLaunchVehicleType();
            double payload, propellant;
            if (lv == null || !(lv.costLaunch > 0f) || !LaunchRules.AiCampaignOf(lv, out payload, out propellant)) return;
            __result = Math.Round(__result * propellant / lv.costLaunch);
        }
    }

    // While the mission is created the game must see its own fuel source, or it would take fuel from orbit
    // that the rocket was already charged for.
    [HarmonyPatch(typeof(PMTabSchedule), "CreateFly")]
    internal static class CreateFlyPatch
    {
        private static void Prefix()
        {
            if (LaunchRules.OrbitFuelCredit) LaunchRules.SuppressPromotion = true;
        }

        private static void Finalizer()
        {
            LaunchRules.SuppressPromotion = false;
        }
    }

    // ---- LvPayloadCheck --------------------------------------------------------------------------------

    [HarmonyPatch(typeof(LaunchVehicleType), "CheckMaximumPayload")]
    internal static class CheckMaximumPayloadPatch
    {
        private static bool Prefix(LaunchVehicleType __instance, CargoAll cargo, ISpacecraftInfo spacraft, ref bool __result)
        {
            if (cargo == null || spacraft == null) return true;
            if (LaunchRules.IsAICompany(spacraft.GetCompany()))
            {
                // AiCampaignLaunchers: the vanilla check (cargo and ship), against the campaign's payload.
                double payload, propellant;
                if (!LaunchRules.AiCampaignOf(__instance, out payload, out propellant)) return true;
                __result = payload >= cargo.CargoCurrent + spacraft.GetMass();
                return false;
            }
            if (!LaunchRules.LvPayloadCheck) return true;
            if (cargo.cargoFuel == null) return true;
            if (cargo.entireAsteroid) return true;
            SpacecraftType type = spacraft.GetTypeSpaceCraft();
            if (type.IsInterstellarShipOrAsteroidPullingShipFromFacility) return true;

            double mass = cargo.CargoCurrent + cargo.cargoFuel.cargoMassPotencjal;
            if (!type.OrbitSC) mass += spacraft.GetMass();
            mass += LaunchRules.LvDryMassOf(__instance);
            __result = __instance.maxPayload >= mass;
            return false;
        }
    }

    [HarmonyPatch(typeof(PMMissionParameter), "CheckLV")]
    internal static class CheckLVPatch
    {
        private static void Postfix(PMMissionParameter __instance, ref bool __result)
        {
            if (!LaunchRules.LvPayloadCheck || !__result) return;
            if (LaunchRules.IsAIMission(__instance)) return;
            if (__instance.UseVirtualStorageForFuel) return;
            if (LaunchRules.IsAsteroidOrInterstellar(__instance)) return;
            PlanMissionWindow.EStageWindow stage = __instance.StageWindow;
            if (stage == PlanMissionWindow.EStageWindow.SelectLaunchVehicle ||
                stage == PlanMissionWindow.EStageWindow.SelectLaunchVehicleB) return;
            if (__instance.LV == null) return;
            if (LaunchRules.LvPayload(__instance) > LaunchRules.LvCapacity(__instance)) { __result = false; return; }
            string name;
            double mass, perRocket;
            if (LaunchRules.OversizedPiece(__instance, out name, out mass, out perRocket)) __result = false;
        }
    }

    [HarmonyPatch(typeof(PMMissionParameter), "MaxValueSliderFuel", new Type[] { typeof(bool) },
        new ArgumentType[] { ArgumentType.Out })]
    internal static class MaxValueSliderFuelPatch
    {
        private static void Postfix(PMMissionParameter __instance, ref double __result)
        {
            if (!LaunchRules.LvPayloadCheck) return;
            if (LaunchRules.IsAIMission(__instance)) return;
            if (LaunchRules.IsAsteroidOrInterstellar(__instance)) return;
            if (__instance.UseVirtualStorageForFuel) return;
            // Only while the game trims fuel to the minimum; otherwise the player may overfill and be told why.
            if (__instance.FlyCompany == MonoBehaviourSingleton<GameManager>.Instance.Player &&
                !__instance.ReduceFuelToMinimum) return;
            double? budget = LaunchRules.LvFuelBudget(__instance);
            if (!budget.HasValue) return;
            double limit = LaunchRules.LvAwareSliderLimit(__instance, budget.Value);
            if (__result > limit) __result = limit;
        }
    }

    // ---- fuel calculation ------------------------------------------------------------------------------

    [HarmonyPatch(typeof(PMTabSchedule), "CalculateCostInFuel")]
    internal static class CalculateCostInFuelPatch
    {
        private static void Prefix(PMTabSchedule __instance, ref double dV1, ref double dV2)
        {
            LaunchRules.CostIsSelfLaunch = false;
            LaunchRules.CostLaunchProp = 0.0;
            LaunchRules.DvActive = false;

            PMMissionParameter p = LaunchRules.Param(__instance);
            if (p == null || LaunchRules.IsAIMission(p)) return;

            if (p.LV == null)
            {
                // NoLvFromOrbit
                if (LaunchRules.NoLvFromOrbit && p.Start != p.StartHermesCase) { dV1 = 0.0; dV2 = 0.0; }
            }
            else if (LaunchRules.LvOrbitTransfer)
            {
                // The rocket delivers the ship to the start body's own low orbit: nothing left to burn.
                ObjectInfo start = p.Start;
                if (start != null && start.objectTypes != EObjectTypes.Orbit && p.Target != null &&
                    start.LowOrbitCustom != null && start.LowOrbitCustom.GetObjectInfo() == p.Target)
                { dV1 = 0.0; dV2 = 0.0; }
            }

            // LandingDv: the descent is one more burn at arrival. From a body's own low orbit the descent is
            // the whole trip.
            double vacuumDv;
            bool aerobrakes;
            double landing = LaunchRules.LandingDvFor(p, out vacuumDv, out aerobrakes);
            if (landing > 0.0)
            {
                if (p.OrbitCase && p.LV == null) dV1 = 0.0;
                dV2 += landing;
            }

            // SelfLaunchDv: capture what the two-stage calculation needs.
            if (!LaunchRules.SelfLaunchDv) return;
            if (p.LV != null || p.SC == null) return;
            if (p.OrbitCase) return;
            if (p.Start == null || p.Start.objectTypes == EObjectTypes.Orbit) return;
            Company company = p.FlyCompany;
            if (company == null) return;
            float exhaustV = p.SC.GetTypeSpaceCraft().GetExhaustV(company);
            if (!(exhaustV > 0f)) return;
            double orbV = Math.Sqrt(6.67E-11 * p.Start.Mass / p.Start.Radius) / 1000.0;   // km/s
            if (!(orbV > 0.0)) return;
            LaunchRules.DvOrbV = orbV;
            LaunchRules.DvDV1 = dV1;
            LaunchRules.DvDV2 = dV2;
            LaunchRules.DvExhaustV = exhaustV;
            LaunchRules.DvPowBase = MonoBehaviourSingleton<GameManager>.Instance.Economic.PowVariable;
            LaunchRules.DvActive = true;
        }

        private static readonly FieldInfo FuelUiField = AccessTools.Field(typeof(PMTabSchedule), "fuelSpaceCraftUI");
        private static readonly MethodInfo TooltipMethod = AccessTools.Method(typeof(PMTabSchedule), "SetTextTooltip");

        /// <summary>
        /// Vanilla returns early, with no fuel at all, for a flight from a body's low orbit down to that body,
        /// before any delta-v is looked at. With LandingDv that flight is the descent burn: redo the game's own
        /// arithmetic (as in the rest of CalculateCostInFuel) with the landing delta-v.
        /// </summary>
        private static bool OwnOrbitDescent(PMTabSchedule tab, ref double costStart, ref double minFuelCost,
            ref double leftOverFuel, ref double _flightCost, ref double __result)
        {
            PMMissionParameter p = LaunchRules.Param(tab);
            if (p == null || LaunchRules.IsAIMission(p) || p.SC == null || p.CargoAll == null || p.CargoAll.cargoFuel == null) return false;
            ObjectInfo start = p.Start, target = p.Target;
            if ((object)start == null || (object)target == null || start == null || target == null) return false;
            if (start.objectTypes != EObjectTypes.Orbit || target.LowOrbitCustom == null) return false;
            if (target.LowOrbitCustom.GetObjectInfo() != start) return false;
            double vacuumDv;
            bool aerobrakes;
            double dv = LaunchRules.LandingDvFor(p, out vacuumDv, out aerobrakes);
            if (!(dv > 0.0)) return false;
            float exhaustV = p.SC.GetTypeSpaceCraft().GetExhaustV(p.FlyCompany);
            if (!(exhaustV > 0f)) return false;
            double pow = MonoBehaviourSingleton<GameManager>.Instance.Economic.PowVariable;
            double ratio = Math.Pow(pow, dv / exhaustV);
            if (double.IsNaN(ratio) || double.IsInfinity(ratio) || !(ratio >= 1.0)) return false;

            double dry = p.GetMassToCalculateFuel();
            double min = Math.Max(1.0, dry * (ratio - 1.0));
            if (p.ReduceFuelToMinimum)
            {
                double load = min;
                if (p.TryLeveLeftOver) load = Math.Max(min, (p.LevelLeftOver + dry) * ratio - dry);
                p.CargoAll.cargoFuel.cargoMassPotencjal = load;
            }
            // As the game's own calculation does for every other trip, whether or not fuel is trimmed to the
            // minimum: the slider learns its minimum, shows it, and moves up to it when it sits below. Without
            // this the slider stayed at 0 with "minimum 0 t" and the mission could not be confirmed.
            object ui = FuelUiField == null ? null : FuelUiField.GetValue(tab);
            if (ui != null) Traverse.Create(ui).Method("SetMinSlider", new object[] { min, true }).GetValue();
            double wet = dry + p.CargoAll.cargoFuel.cargoMassPotencjal;
            double after = wet / ratio;
            double burned = wet - after;
            double left = Math.Floor(Math.Max(after, dry) - dry);

            minFuelCost = min;
            costStart = 0.0;
            _flightCost = burned;
            leftOverFuel = left;
            __result = Math.Round((burned + left) * 10.0) / 10.0;
            if (TooltipMethod != null) TooltipMethod.Invoke(tab, new object[] { false, burned, left, 0.0 });
            return true;
        }

        private static void Postfix(PMTabSchedule __instance, ref double costStart, ref double minFuelCost,
            ref double leftOverFuel, ref double _flightCost, ref double __result)
        {
            if (LaunchRules.CostIsSelfLaunch)
            {
                costStart = LaunchRules.CostLaunchProp;
                LaunchRules.CostIsSelfLaunch = false;
            }

            try
            {
                if (OwnOrbitDescent(__instance, ref costStart, ref minFuelCost, ref leftOverFuel, ref _flightCost, ref __result))
                {
                    LaunchRules.DvActive = false;
                    return;
                }
            }
            catch (Exception e) { Plugin.Log.LogError("LandingDv (descent from own orbit) failed: " + e); }

            if (!LaunchRules.DvActive) return;
            LaunchRules.DvActive = false;
            PMMissionParameter p = LaunchRules.Param(__instance);
            if (p == null || LaunchRules.IsAIMission(p)) return;
            double launchFuel, transferFuel, leftOver;
            LaunchRules.TwoStage(p, out launchFuel, out transferFuel, out leftOver);
            costStart = launchFuel;
            _flightCost = transferFuel;
            leftOverFuel = leftOver;
            __result = Math.Round((transferFuel + leftOver) * 10.0) / 10.0;
        }
    }

    [HarmonyPatch(typeof(PMTabSchedule), "SetTextTooltip")]
    internal static class SetTextTooltipPatch
    {
        private static readonly FieldInfo PmLabelsField = AccessTools.Field(typeof(PMTabSchedule), "pmLabels");
        private static readonly FieldInfo EstimatedFuelTipField = AccessTools.Field(typeof(PMLabels), "showToolTipEstimatedFuel");

        private static void Prefix(PMTabSchedule __instance, ref double flightCost, ref double leftOverFuel, ref double launchCost)
        {
            PMMissionParameter p = LaunchRules.Param(__instance);

            // SelfLaunchDv
            if (LaunchRules.DvActive && p != null && !LaunchRules.IsAIMission(p))
            {
                double launchFuel, transferFuel, leftOver;
                LaunchRules.TwoStage(p, out launchFuel, out transferFuel, out leftOver);
                launchCost = launchFuel;
                flightCost = transferFuel;
                leftOverFuel = leftOver;
            }

            // SelfLaunchCost: whatever is loaded beyond transfer fuel and leftover is the launch.
            if (LaunchRules.CostIsSelfLaunch && p != null && p.CargoAll != null && p.CargoAll.cargoFuel != null &&
                !LaunchRules.IsAIMission(p))
            {
                LaunchRules.CostLaunchProp = Math.Max(0.0, p.CargoAll.cargoFuel.cargoMassPotencjal - flightCost - leftOverFuel);
                launchCost = LaunchRules.CostLaunchProp;
            }
        }

        private static void Postfix(PMTabSchedule __instance)
        {
            PMMissionParameter p = LaunchRules.Param(__instance);
            if (p == null || p.Start == null || p.CargoAll == null) return;
            if (LaunchRules.IsAIMission(p)) return;
            PMLabels labels = PmLabelsField == null ? null : PmLabelsField.GetValue(__instance) as PMLabels;
            if (labels == null) return;
            ShowToolTip tip = EstimatedFuelTipField == null ? null : EstimatedFuelTipField.GetValue(labels) as ShowToolTip;
            if (tip == null) return;

            // LvFullTanks: say why the launch burns more than the load alone would.
            if (LaunchRules.LvFullTanks && LaunchRules.FullTanksApplied && p.LV != null)
            {
                string why = LaunchRules.FullTanksFloor >= 0.999
                    ? "it still burns a full propellant load"
                    : string.Format("it still burns {0:0} % of a full launch", LaunchRules.FullTanksFloor * 100.0);
                tip.CustomTextFromCode = tip.CustomTextFromCode + Environment.NewLine + "<color=#AAAAAA>" +
                    string.Format("Rocket {0:0} % loaded: ", LaunchRules.FullTanksLoad * 100.0) + why + "</color>";
            }

            // LandingDv: say what the descent adds to the delta-v shown by the planner.
            double vacuumDv;
            bool aerobrakes;
            double landing = LaunchRules.LandingDvFor(p, out vacuumDv, out aerobrakes);
            if (landing >= 0.01)
            {
                string body = p.Target.ObjectName ?? "";
                string line = aerobrakes
                    ? string.Format(CultureInfo.InvariantCulture,
                        "Landing on {0}: +{1:0.00} km/s after aerobraking ({2:0.00} km/s without a heat shield)",
                        body, landing, vacuumDv)
                    : string.Format(CultureInfo.InvariantCulture, "Landing on {0}: +{1:0.00} km/s descent burn", body, landing);
                tip.CustomTextFromCode = tip.CustomTextFromCode + Environment.NewLine + "<color=#AAAAAA>" + line + "</color>";
                // Vanilla removes a ship with reusability 0 when it lands (SpacecraftType.DestroyOnLand).
                SpacecraftType landing_type = p.SC == null ? null : p.SC.GetTypeSpaceCraft();
                if (landing_type != null && landing_type.DestroyOnLand)
                    tip.CustomTextFromCode = tip.CustomTextFromCode + Environment.NewLine +
                        "<color=#FFCC88>Expendable ship: it is used up by the landing and cannot take off again</color>";
            }

            // OrbitFuelCredit: say where the fuel comes from.
            if (!LaunchRules.OrbitFuelCredit) return;
            if (p.Start == p.StartHermesCase) return;

            double fuel = LaunchRules.SliderFuel(p);
            double fromOrbit = Math.Min(fuel, LaunchRules.FuelAtFuelSource(p));
            double onRocket = Math.Max(0.0, fuel - fromOrbit);
            if (!(fromOrbit > 0.0)) return;

            string format = LaunchRules.MassFormat();
            string fuelName = p.FuelNeedToStart.GetText(false, true, null, false, null, false);
            string text = Environment.NewLine + "<color=#88CCFF>Orbit-staged: " + fuelName + " " + Amount(format, fromOrbit) + "</color>";
            if (onRocket > 0.0)
                text += Environment.NewLine + "<color=#FFCC88>LV-carried: " + fuelName + " " + Amount(format, onRocket) + "</color>";
            tip.CustomTextFromCode = tip.CustomTextFromCode + text;
        }

        private static string Amount(string format, double tonnes)
        {
            return MyExtensions.MyFormat(format, new object[]
                { MyExtensions.ToPostfixString(tonnes, "{0}{1}", false, false, 0, "<color=white>{0}</color>"), "" });
        }
    }

    [HarmonyPatch(typeof(PMMissionParameter), "CheckSCNoLVFuelOk")]
    internal static class CheckSCNoLVFuelOkPatch
    {
        private static void Postfix(PMMissionParameter __instance, ref bool __result)
        {
            if (LaunchRules.IsAIMission(__instance)) return;
            if (LaunchRules.SolarSailNoFuel && __instance.SolarSC) { __result = true; return; }
            if (!LaunchRules.SelfLaunchFuelCheck || !__result) return;
            if (LaunchRules.SelfLaunchFuelShortfall(__instance) > 0.0) __result = false;
        }
    }

    [HarmonyPatch(typeof(PMTabSchedule), "FunctionCalculateFuel")]
    internal static class FunctionCalculateFuelPatch
    {
        private static void Postfix(PMTabSchedule __instance)
        {
            if (!LaunchRules.SolarSailNoFuel) return;
            PMMissionParameter p = LaunchRules.Param(__instance);
            if (p == null || !p.SolarSC) return;
            if (LaunchRules.IsAIMission(p)) return;
            p.SetFuelNeed(0.0, 0.0, 0.0, 0.0, 0.0, 0.0);
            if (p.CargoAll != null && p.CargoAll.cargoFuel != null) p.CargoAll.cargoFuel.cargoMassPotencjal = 0.0;
        }
    }

    // ---- SupplyMassInFuel ------------------------------------------------------------------------------

    [HarmonyPatch(typeof(PMMissionParameter), "GetMassToCalculateFuel")]
    internal static class GetMassToCalculateFuelPatch
    {
        private static void Postfix(PMMissionParameter __instance, ref double __result)
        {
            if (!LaunchRules.SupplyMassInFuel) return;
            __result += LaunchRules.SliderSupplyMass(__instance);
        }
    }

    [HarmonyPatch(typeof(PMLifeSupport), "LifeValueSupportChange")]
    internal static class LifeValueSupportChangePatch
    {
        private static readonly MethodInfo FunctionCalculateFuel = AccessTools.Method(typeof(PMTabSchedule), "FunctionCalculateFuel");
        private static bool recalculating;

        private static void Postfix(PlanMissionWindow ___planMissionWindow, TMPro.TextMeshProUGUI ___time)
        {
            if (!LaunchRules.SupplyMassInFuel) return;
            bool started = false;
            try
            {
                PMMissionParameter p = (object)___planMissionWindow == null ? null : ___planMissionWindow.PMMissionParameter;
                if (!LaunchRules.CountsSliderSupplies(p) || ___time == null) return;
                ___time.text = LaunchRules.Mass(LaunchRules.SliderSupplyMass(p), LaunchRules.MassFormat()) + " | " + ___time.text;

                // The supplies changed the ship's mass: redo the fuel numbers (guarded, it can call back here).
                if (recalculating || FunctionCalculateFuel == null) return;
                recalculating = true;
                started = true;
                FunctionCalculateFuel.Invoke(___planMissionWindow.PmTabSchedule, new object[] { true });
            }
            catch { }
            finally
            {
                if (started) recalculating = false;
            }
        }
    }

    // ---- FuelSliderDefault -----------------------------------------------------------------------------

    [HarmonyPatch(typeof(FuelSpaceCraftUI), "SetDate")]
    internal static class FuelSliderSetDatePatch
    {
        private static void Postfix(FuelSpaceCraftUI __instance, Cargo _cargoFuel, SpacecraftType spacecraftType,
            PMTabSchedule ___tabSchedule, Slider ___slider, ref double ___maxValueOld)
        {
            if (!LaunchRules.FuelSliderDefault) return;
            try
            {
                PMMissionParameter p = LaunchRules.Param(___tabSchedule);
                if (p == null || p.LV == null || p.CargoAll == null || p.SC == null) return;
                if (p.FlyCompany != MonoBehaviourSingleton<GameManager>.Instance.Player) return;
                if (p.ForCyclicalMission) return;
                if (p.MissionCreator != MissionInfo.EMissionCreator.Manual &&
                    p.MissionCreator != MissionInfo.EMissionCreator.DragAndDrop) return;
                if (p.StageWindow != PlanMissionWindow.EStageWindow.Schedule) return;
                if (p.ReduceFuelToMinimum || p.BlockAutoMaxValueFuel) return;
                if (_cargoFuel != p.CargoAll.cargoFuel) return;

                double tank = Math.Max(0.0, spacecraftType.GetFuelCapacity(p.FlyCompany) * p.SCCount);
                if (tank > ___slider.maxValue)
                {
                    ___slider.maxValue = (float)Math.Round(tank);
                    ___maxValueOld = Math.Round(tank);
                }

                double? budget = LaunchRules.LvFuelBudget(p);
                if (!budget.HasValue) return;
                double target = LaunchRules.LvAwareSliderLimit(p, budget.Value);
                target = Math.Max(0.0, Math.Min(target, tank));
                if (Math.Abs(__instance.SliderValue - target) < 0.5) return;
                __instance.SliderSetValue((float)Math.Floor(target));
            }
            catch { }
        }
    }

    // ---- tooltips --------------------------------------------------------------------------------------

    [HarmonyPatch(typeof(SpacecraftType), "GetTooltipStats")]
    internal static class SpacecraftTooltipPatch
    {
        private static void Postfix(SpacecraftType __instance, Company company, List<ValueTuple<string, string>> __result)
        {
            if (!LaunchRules.ScDryMassTooltip || __result == null) return;
            if (company == null) company = MonoBehaviourSingleton<GameManager>.Instance.Player;
            string mass = MyExtensions.ToPostfixString(__instance.GetMass(company), LaunchRules.MassFormat(), false, false, 0,
                "<color=white>{0}</color>");
            __result.Insert(0, new ValueTuple<string, string>("Dry Mass", mass));
        }
    }

    // Launch-vehicle tab: when Next is greyed out, show the payload sums on its tooltip.
    [HarmonyPatch(typeof(PMTab), "Update")]
    internal static class SelectLvTooltipPatch
    {
        private const string Marker = "LV payload check:";

        private static void Postfix(PMTab __instance, ShowToolTip ___buttonNextShowToolTip)
        {
            if (!LaunchRules.DetailedTooltips) return;
            if (!(__instance is PMTabSelectLV) || ___buttonNextShowToolTip == null) return;
            if (!__instance.Active || __instance.ButtonNextInteractable) return;
            string text = Build(LaunchRules.Param(__instance));
            if (string.IsNullOrEmpty(text)) return;
            string current = ___buttonNextShowToolTip.CustomTextFromCode ?? "";
            if (current.Contains(Marker)) return;
            ___buttonNextShowToolTip.CustomTextFromCode = current + text;
        }

        private static string Build(PMMissionParameter p)
        {
            if (p == null || p.LV == null || p.SC == null || p.CargoAll == null) return "";
            if (LaunchRules.IsAIMission(p)) return "";
            try
            {
                string f = LaunchRules.MassFormat();
                double capacity = LaunchRules.LvCapacity(p);
                return "\n\n<color=#AAAAAA>" + Marker +
                    "\nCargo-only load: " + LaunchRules.Mass(p.CargoAll.CargoCurrent, f) + " / " + LaunchRules.Mass(capacity, f) +
                    "\nLV-carried propellant: " + LaunchRules.Mass(LaunchRules.LvCarriedFuel(p), f) +
                    DryLine("\nLV dry mass: ", p, f, "") +
                    "\nLV payload: " + LaunchRules.Mass(LaunchRules.LvPayload(p), f) + " / " + LaunchRules.Mass(capacity, f) +
                    string.Format(" ({0} SC, {1} LV)", p.SCCount, p.LVCount) +
                    LaunchRules.OversizedLine(p, f, "\n", "") + "</color>";
            }
            catch { return ""; }
        }

        internal static string DryLine(string label, PMMissionParameter p, string format, string end)
        {
            double dry = LaunchRules.LvDryMassOf(p.LV.GetLaunchVehicleType()) * p.LVCount;
            return dry > 0.0 ? label + LaunchRules.Mass(dry, format) + end : "";
        }
    }

    [HarmonyPatch(typeof(LaunchVehicleType), "GetTooltipStats")]
    internal static class LvTooltipPatch
    {
        private static void Postfix(LaunchVehicleType __instance, List<ValueTuple<string, string>> __result)
        {
            if (!LaunchRules.LvDryMass || __result == null) return;
            double dry = LaunchRules.LvDryMassOf(__instance);
            if (!(dry > 0.0)) return;
            __result.Insert(0, new ValueTuple<string, string>("Dry Mass",
                MyExtensions.ToPostfixString(dry, LaunchRules.MassFormat(), false, false, 0, "<color=white>{0}</color>")));
        }
    }

    // The planner's "why can't I launch" tooltip: add the numbers behind each failed check.
    [HarmonyPatch(typeof(PMTabSchedule), "GetTextToltip")]
    internal static class GetTextToltipPatch
    {
        private const string Grey = "\n<color=#AAAAAA>";
        private const string End = "</color>";

        private static void Postfix(PMMissionParameter PMMissionParameter, ref string __result)
        {
            PMMissionParameter p = PMMissionParameter;
            if (!LaunchRules.DetailedTooltips || p == null) return;
            if (LaunchRules.IsAIMission(p)) return;
            string f = LaunchRules.MassFormat();
            string text = "";

            if (!p.CheckLvOk && p.LV != null && p.SC != null && p.CargoAll != null)
            {
                try
                {
                    text += Grey + "Payload: " + LaunchRules.Mass(LaunchRules.LvPayload(p), f) + " / " +
                        LaunchRules.Mass(LaunchRules.LvCapacity(p), f) + " capacity" + End +
                        Grey + "LV-carried propellant: " + LaunchRules.Mass(LaunchRules.LvCarriedFuel(p), f) + End +
                        SelectLvTooltipPatch.DryLine(Grey + "LV dry mass: ", p, f, End) +
                        LaunchRules.OversizedLine(p, f, Grey, End);
                }
                catch { }
            }

            if (!p.ThrustOk && p.SC != null && p.CargoAll != null)
            {
                try
                {
                    double acceleration = p.GetAcceleration();
                    double dv = 0.0;
                    if (p.DV11.HasValue && p.DV22.HasValue) dv = p.DV11.Value + p.DV22.Value;
                    float margin = MonoBehaviourSingleton<GameManager>.Instance.Economic.DeltaVMultiplayerCheckingThrust;
                    double burnSeconds = dv * 1000.0 * margin / acceleration;
                    double availableSeconds = p.TimeSpanMissionLenght.TotalSeconds;
                    float thrust = p.SC.GetTypeSpaceCraft().GetThrust(p.FlyCompany) * p.SCCount;
                    double wet = p.SC.GetMass() + p.CargoAll.CargoCurrent + p.CargoAll.cargoFuel.cargoMassPotencjal +
                        LaunchRules.SliderSupplyMass(p);
                    text += Grey + "Burn time: " + LaunchRules.Duration(burnSeconds) + " / " +
                        LaunchRules.Duration(availableSeconds) + " available\nThrust " +
                        MyExtensions.ToPostfixString(thrust, LEManager.Get("UI.ForceFormat", null), false, false, 0,
                            "<color=white>{0}</color>") +
                        " · Wet mass " + LaunchRules.Mass(wet, f) + End;
                }
                catch { }
            }

            if (!p.MAXCapacityFuelOk && !p.CheckMaxCapacityFuelOkTooltip() && p.SC != null && p.CargoAll != null)
            {
                try
                {
                    double fuel = p.CargoAll.cargoFuel.cargoMassPotencjal;
                    double max = p.MaxValueSliderFuel();
                    double min = p.MINFuelCost;
                    if (fuel > max)
                        text += Grey + "Fuel: " + LaunchRules.Mass(fuel, f) + " / " + LaunchRules.Mass(max, f) + " tank capacity" + End;
                    else if (fuel < min)
                        text += Grey + "Fuel: " + LaunchRules.Mass(fuel, f) + " / " + LaunchRules.Mass(min, f) + " minimum needed" + End;
                }
                catch { }
            }

            if (!p.RemoveFuelOk && p.CargoAll != null)
            {
                try { text += FuelLines(p, f); }
                catch { }
                try { FixCyclicalFuelPlace(p, ref __result); }
                catch { }
            }

            if (!p.ScNoLVFuelOk && p.SC != null && p.LV == null)
            {
                try
                {
                    double launch = p.AllFuelNeedLV;
                    double transfer = p.MINFuelCost;
                    double tank = p.SC.GetTypeSpaceCraft().GetFuelCapacity(p.FlyCompany) * p.SCCount;
                    if (launch > 0.0 && launch + transfer > tank)
                        text += Grey + "Launch: " + LaunchRules.Mass(launch, f) + " + Transfer: " + LaunchRules.Mass(transfer, f) +
                            " = " + LaunchRules.Mass(launch + transfer, f) + " / " + LaunchRules.Mass(tank, f) + " tank capacity" + End;
                }
                catch { }
            }

            if (!p.LifeSupportOk && p.SC != null)
            {
                try
                {
                    double perTonne = MonoBehaviourSingleton<GameManager>.Instance.Economic.SupplyToLifeSupportMultiplayer;
                    double required = p.LifeSupportNeed / perTonne;
                    double loaded = (p.CargoAll.cargoFuel.lifeSupportValue + p.CargoAll.GetLifeSupportFromCargoSupply()) / perTonne;
                    text += Grey + "Supplies: " + LaunchRules.Mass(loaded, f) + " / " + LaunchRules.Mass(required, f) + " required" + End;
                }
                catch { }
            }

            if (text.Length > 0) __result = __result + text;
        }

        private const string CyclicalFuelKey = "Game.UI.Windows.Windows.PlanMissionWindow.Tooltip.InsufficientFuelAddForCyclicalMission";

        /// <summary>
        /// The two fuel sources the game checks: the spacecraft's fuel where the ship will be (for a cyclical mission,
        /// where it is parked after its planned flights) and the launch vehicle's propellant at the launch site.
        /// </summary>
        private static string FuelLines(PMMissionParameter p, string f)
        {
            string text = "";
            ObjectInfo scPlace = p.StartHermesCase;
            double scNeed = p.AllFuelNeed;
            double scHave = p.StartHermesCaseDataCheckResources.CheckResourcesInterface(p.FuelNeedToStart);
            text += Grey + "Spacecraft fuel: " + LaunchRules.Mass(scNeed, f) + " needed, " + LaunchRules.Mass(scHave, f) +
                " in stock at " + PlaceName(scPlace) + End;
            double lvNeed = p.LV != null ? p.AllFuelNeedLV : 0.0;
            if (lvNeed > 0.0)
            {
                double lvHave = p.StartDataCheckResources.CheckResourcesInterface(p.FuelNeedToStartLV);
                text += Grey + "Launch vehicle propellant: " + LaunchRules.Mass(lvNeed, f) + " needed, " +
                    LaunchRules.Mass(lvHave, f) + " in stock at " + PlaceName(p.Start) + End;
            }
            if (p.ForCyclicalMission && !p.UseVirtualStorageForFuel)
                text += Grey + "A cyclical mission takes fuel only from stock; it never buys any." + End;
            return text;
        }

        private static string PlaceName(ObjectInfo o)
        {
            return o == null ? "?" : (o.ObjectName ?? "?");
        }

        /// <summary>
        /// The game's cyclical-mission line names the spacecraft's fuel place ("You need more Fuel on EARTH [ORBIT]")
        /// even when the launch vehicle's propellant at the launch site is what is missing (it names the launch site
        /// only when the mission also carries cargo to orbit). Point it at the launch site in that case.
        /// </summary>
        private static void FixCyclicalFuelPlace(PMMissionParameter p, ref string result)
        {
            if (string.IsNullOrEmpty(result) || !p.ForCyclicalMission || p.LV == null) return;
            ObjectInfo scPlace = p.StartHermesCase, start = p.Start;
            if (scPlace == null || start == null || scPlace == start) return;
            double scHave = p.StartHermesCaseDataCheckResources.CheckResourcesInterface(p.FuelNeedToStart);
            if (scHave < p.AllFuelNeed) return;                  // the spacecraft's fuel is short: the game is right
            double lvHave = p.StartDataCheckResources.CheckResourcesInterface(p.FuelNeedToStartLV);
            if (!(lvHave < p.AllFuelNeedLV)) return;
            string format = LEManager.Get(CyclicalFuelKey, null);
            string wrong = MyExtensions.MyFormat(format, new object[] {
                p.FuelNeedToStart.GetText(true, true, null, false, null, false), scPlace.ObjectNameHighLight });
            string right = MyExtensions.MyFormat(format, new object[] {
                p.FuelNeedToStartLV.GetText(true, true, null, false, null, false), start.ObjectNameHighLight });
            if (wrong.Length > 0 && result.Contains(wrong)) result = result.Replace(wrong, right);
        }
    }

    // ---- FuelCalcDiagnostics ---------------------------------------------------------------------------

    [HarmonyPatch(typeof(PMTabSchedule), "FunctionCalculateFuel")]
    internal static class FuelCalcDiagnosticsPatch
    {
        private const string Tag = "[LaunchRules:DIAG] ";

        private static string Name(ObjectInfo o)
        {
            return (object)o == null ? "null" : (o.ObjectName ?? "null");
        }

        private static string Kind(ObjectInfo o)
        {
            return (object)o == null ? "null" : o.objectTypes.ToString();
        }

        private static void Postfix(PMTabSchedule __instance)
        {
            if (!LaunchRules.FuelCalcDiagnostics) return;
            try
            {
                PMMissionParameter p = LaunchRules.Param(__instance);
                if (p == null) { Plugin.Log.LogInfo(Tag + "PMMissionParameter is null"); return; }
                if (LaunchRules.IsAIMission(p)) return;

                string hermes = "?";
                bool startIsHermes = false;
                try
                {
                    ObjectInfo h = p.StartHermesCase;
                    hermes = Name(h);
                    startIsHermes = p.Start == h;
                }
                catch (Exception e) { hermes = "ERR:" + e.GetType().Name; }

                LaunchVehicleType lvType = p.LV == null ? null : p.LV.GetLaunchVehicleType();
                SpacecraftType scType = p.SC == null ? null : p.SC.GetTypeSpaceCraft();
                string lv = (object)lvType == null ? "none" : (lvType.ID ?? "none");
                string sc = (object)scType == null ? "none" : (scType.ID ?? "none");
                double sliderFuel = p.CargoAll == null || p.CargoAll.cargoFuel == null ? -1.0 : p.CargoAll.cargoFuel.cargoMassPotencjal;
                double mass = p.GetMassToCalculateFuel();
                double dv11 = p.DV11.GetValueOrDefault();
                double dv22 = p.DV22.GetValueOrDefault();
                float exhaustV = 0f;
                if (p.SC != null && p.FlyCompany != null) exhaustV = p.SC.GetTypeSpaceCraft().GetExhaustV(p.FlyCompany);
                double powBase = MonoBehaviourSingleton<GameManager>.Instance.Economic.PowVariable;
                double wet = mass + sliderFuel;
                double ratio = Math.Pow(powBase, (0.0 - (dv11 + dv22)) / exhaustV);
                double afterBurn = wet * ratio;

                Plugin.Log.LogInfo(Tag + "=== FunctionCalculateFuel ===");
                Plugin.Log.LogInfo(Tag + "Route: " + Name(p.Start) + " (" + Kind(p.Start) + ") -> " + Name(p.Target) + " (" + Kind(p.Target) + ")");
                Plugin.Log.LogInfo(Tag + string.Format("LV={0}  SC={1}  OrbitCase={2}", lv, sc, p.OrbitCase));
                Plugin.Log.LogInfo(Tag + string.Format("DV11={0:F4}  DV22={1:F4}  exhaustV={2:F4}  powBase={3:F6}", dv11, dv22, exhaustV, powBase));
                Plugin.Log.LogInfo(Tag + string.Format("massToCalcFuel={0:F2}  sliderFuel={1:F2}", mass, sliderFuel));
                Plugin.Log.LogInfo(Tag + string.Format("wetMass={0:F2}  tsiolRatio={1:F6}  afterBurn={2:F2}", wet, ratio, afterBurn));
                Plugin.Log.LogInfo(Tag + string.Format("recomputedLeftover={0:F2}", afterBurn - mass));
                Plugin.Log.LogInfo(Tag + string.Format("STORED: leftOver={0:F2}  flightCost={1:F2}  costLV={2:F2}  minFuel={3:F2}  fuelToOrbit={4:F2}  allFuelNeed={5:F2}",
                    p.LeftOverFuel, p.FlightCost, p.AllFuelNeedLV, p.MINFuelCost, p.FuelNeedToGetFuelToOrbit, p.AllFuelNeed));
                Plugin.Log.LogInfo(Tag + string.Format("StartHermesCase={0}  Start==Hermes={1}", hermes, startIsHermes));
                if ((object)p.Start != null && p.Start.LowOrbitCustom != null)
                {
                    ObjectInfo low = p.Start.LowOrbitCustom.GetObjectInfo();
                    Plugin.Log.LogInfo(Tag + string.Format("Start.LowOrbit={0}  Target==Start.LowOrbit={1}", Name(low), low == p.Target));
                }
            }
            catch (Exception e) { Plugin.Log.LogInfo(Tag + "EXCEPTION: " + e); }
        }
    }

    // ---- ContainerMaxOrbitalSpeed ------------------------------------------------------------------------
    // The game hands out the orbital payload container in four places: the planner's two ship lists, mission
    // presets and cyclical missions (allowed from a body up to its low orbit, with nothing on the way back). (Company.LoadMissionOne only restores missions already flying, and the AI
    // keeps its own lookup.)

    [HarmonyPatch(typeof(PMTabSelectSC), "GetListLaunchSpacecraft")]
    internal static class ContainerListPatch
    {
        private static void Postfix(object __result, ObjectInfo objectInfo, ObjectInfo targetObjectInfo, Company company)
        {
            try
            {
                if (LaunchRules.ContainerBlocked(objectInfo, targetObjectInfo, company))
                    LaunchRules.RemoveContainerRows(__result as System.Collections.IList);
            }
            catch (Exception e) { Plugin.Log.LogError("Container rule (ship list) failed: " + e); }
        }
    }

    [HarmonyPatch(typeof(PMTabSelectSC), "GetListLaunchSpacecraft2")]
    internal static class ContainerList2Patch
    {
        private static void Postfix(PMTabSelectSC __instance, object __result)
        {
            try
            {
                PMMissionParameter p = LaunchRules.Param(__instance);
                if (p != null && LaunchRules.ContainerBlocked(p.Start, p.Target, p.FlyCompany))
                    LaunchRules.RemoveContainerRows(__result as System.Collections.IList);
            }
            catch (Exception e) { Plugin.Log.LogError("Container rule (ship list 2) failed: " + e); }
        }
    }

    [HarmonyPatch]
    internal static class ContainerPresetPatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(
                AccessTools.TypeByName("Game.UI.Windows.Elements.PlanMissionElements.MissionPresetController"), "ResolveSpacecraft");
        }

        private static void Postfix(ref ISpacecraftInfo __result, Company company, ObjectInfo start, ObjectInfo target)
        {
            try
            {
                if (__result != null && LaunchRules.IsContainer(__result) &&
                    LaunchRules.ContainerBlocked(start, target, company))
                    __result = null;
            }
            catch (Exception e) { Plugin.Log.LogError("Container rule (preset) failed: " + e); }
        }
    }

    // A cyclical mission flies both ways. One defined from low orbit down to such a body is refused: it plans no more
    // flights (this also stops those set up before the rule existed). One from the surface up to low orbit runs, but
    // its way back carries nothing: whatever return cargo it holds (set up before, or by a preset) is taken out
    // before each flight is planned, and modules reserved for it go back to low orbit.
    [HarmonyPatch]
    internal static class ContainerCyclePatch
    {
        private static readonly Type Controller = AccessTools.TypeByName("SpaceCraftCyclicalMissionController");
        private static readonly FieldInfo ShipField = Controller == null ? null : AccessTools.Field(Controller, "sc");
        private static readonly MethodInfo DataGetter = Controller == null ? null : AccessTools.PropertyGetter(Controller, "CycleMissionsData");
        private static readonly HashSet<int> Logged = new HashSet<int>();

        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(Controller, "TryPlanCycleMission");
        }

        private static bool Prefix(object __instance, Spacecraft sc)
        {
            try
            {
                if (!(LaunchRules.ContainerMaxSpeed > 0.0)) return true;
                Spacecraft ship = sc;
                if (ship == null && ShipField != null) ship = ShipField.GetValue(__instance) as Spacecraft;
                if (ship == null || !LaunchRules.IsContainer(ship)) return true;
                CycleMissionsData data = DataGetter == null ? null : DataGetter.Invoke(__instance, null) as CycleMissionsData;
                if (data == null) return true;
                ObjectInfo a = data.A, b = data.B;
                Company company = ship.GetCompany();
                if (LaunchRules.ContainerUpCycle(a, b, company))
                {
                    string what = ContainerReturnCargo.Strip(data, b.GetObjectInfoData(company));
                    if (what != null)
                        Plugin.Log.LogInfo("Container rule: the cyclical mission of the orbital payload container between " +
                            (a.ObjectName ?? "?") + " and " + (b.ObjectName ?? "?") + " no longer brings anything down (" + what +
                            " taken out of its return cargo; ContainerMaxOrbitalSpeed).");
                    return true;
                }
                if (!LaunchRules.ContainerBlocked(a, b, company)) return true;
                if (Logged.Add(ship.GetInstanceID()))
                    Plugin.Log.LogInfo("Container rule: the cyclical mission of the orbital payload container from " +
                        (a.ObjectName ?? "?") + " down to " + (b.ObjectName ?? "?") + " plans no more flights (ContainerMaxOrbitalSpeed).");
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Container rule (cyclical mission) failed: " + e);
                return true;
            }
        }
    }

    // The return cargo of a container cycle from a body up to its low orbit: the cyclical planner's second cargo tab
    // ("Cargo from <orbit> to <body>") is locked to nothing (add buttons disabled, adding and dragging refused), and a
    // cycle that still has return cargo in that tab is not scheduled. Running cycles are emptied by ContainerCyclePatch.
    internal static class ContainerReturnCargo
    {
        private static readonly FieldInfo TabCargoField = AccessTools.Field(typeof(UIPlanMissionElements.ResourcesList), "tabCargo");
        private static readonly MethodInfo TabBGetter = AccessTools.PropertyGetter(typeof(PlanCyclicalMissionWindow), "PmTabCargoB");
        private static readonly FieldInfo CargoAllField = AccessTools.Field(typeof(PMTabCargo), "cargoAll");
        private static readonly FieldInfo CargoAllEndField = AccessTools.Field(typeof(CycleMissionsData), "cargoAllEnd");
        private static readonly FieldInfo CargoEndField = AccessTools.Field(typeof(CycleMissionsData), "cargoEnd");
        private static readonly FieldInfo TabField = AccessTools.Field(typeof(InfoCargoCyclicalMission), "tab");
        private static readonly FieldInfo Tab2Field = AccessTools.Field(typeof(InfoCargoCyclicalMission), "tab2");
        private static readonly FieldInfo ListSMField = AccessTools.Field(typeof(InfoCargoCyclicalMission), "listSM");
        private static readonly string[] Buttons = { "addCargo", "addCargoToOrbit", "addSpecial", "addSpecialToOrbit" };
        private static readonly FieldInfo[] ButtonFields = new FieldInfo[Buttons.Length];

        static ContainerReturnCargo()
        {
            for (int i = 0; i < Buttons.Length; i++)
                ButtonFields[i] = AccessTools.Field(typeof(UIPlanMissionElements.ResourcesList), Buttons[i]);
        }

        /// <summary>True when this cargo tab is the return tab of a container cycle that must come back empty.</summary>
        internal static bool Locked(PMTabCargo tab)
        {
            if ((object)tab == null) return false;
            PlanCyclicalMissionWindow w = tab.PlanMissionWindow as PlanCyclicalMissionWindow;
            if ((object)w == null || !ReferenceEquals(TabB(w), tab)) return false;
            PMMissionParameter p = w.PMMissionParameter;
            return p != null && LaunchRules.FliesContainer(p) && LaunchRules.ContainerUpCycle(p.Start, p.Target, p.FlyCompany);
        }

        /// <summary>The cyclical planner's return cargo tab.</summary>
        internal static PMTabCargo TabB(PlanCyclicalMissionWindow w)
        {
            return (object)w == null || TabBGetter == null ? null : TabBGetter.Invoke(w, null) as PMTabCargo;
        }

        internal static bool Locked(UIPlanMissionElements.ResourcesList list)
        {
            if ((object)list == null || TabCargoField == null) return false;
            return Locked(TabCargoField.GetValue(list) as PMTabCargo);
        }

        internal static void DisableButtons(UIPlanMissionElements.ResourcesList list)
        {
            foreach (FieldInfo f in ButtonFields)
            {
                Button b = f == null ? null : f.GetValue(list) as Button;
                if (b != null) b.interactable = false;
            }
        }

        /// <summary>Number of cargo rows (resources and modules) in a cargo tab.</summary>
        internal static int Rows(PMTabCargo tab)
        {
            CargoAll all = CargoAllField == null ? null : CargoAllField.GetValue(tab) as CargoAll;
            if (all == null) return 0;
            return (all.listCargo == null ? 0 : all.listCargo.Count) + (all.listCargoToOrbit == null ? 0 : all.listCargoToOrbit.Count);
        }

        /// <summary>Empties a cycle's return cargo; modules reserved for it go back to <paramref name="from"/>.
        /// Returns what was taken out, or null when it was already empty.</summary>
        internal static string Strip(CycleMissionsData data, ObjectInfoData from)
        {
            InfoCargoCyclicalMission cargo = CargoAllEndField == null ? null : CargoAllEndField.GetValue(data) as InfoCargoCyclicalMission;
            if (cargo == null) return null;
            ResourceDefinition[] tab = TabField == null ? null : TabField.GetValue(cargo) as ResourceDefinition[];
            ResourceDefinition[] tab2 = Tab2Field == null ? null : Tab2Field.GetValue(cargo) as ResourceDefinition[];
            List<SpaceModuleDescriptor> modules = ListSMField == null ? null : ListSMField.GetValue(cargo) as List<SpaceModuleDescriptor>;
            int nRes = tab == null ? 0 : tab.Length, nRes2 = tab2 == null ? 0 : tab2.Length, nMod = modules == null ? 0 : modules.Count;
            if (nRes + nRes2 + nMod == 0) return null;
            if (nMod > 0)
            {
                if (from != null) cargo.ReleaseSpaceModule(from);
                else modules.Clear();
            }
            if (nRes > 0) TabField.SetValue(cargo, new ResourceDefinition[0]);
            if (nRes2 > 0) Tab2Field.SetValue(cargo, new ResourceDefinition[0]);
            if (CargoEndField != null) CargoEndField.SetValue(data, ECargoStart.FlyWithWhatIsAvailable);
            List<string> parts = new List<string>();
            if (nRes > 0) parts.Add(nRes + " resource(s)");
            if (nMod > 0) parts.Add(nMod + " module(s)");
            if (parts.Count == 0) parts.Add(nRes2 + " resource(s)");
            return string.Join(" and ", parts.ToArray());
        }
    }

    // The add buttons of the locked return tab: the game turns them on in these three methods.
    [HarmonyPatch]
    internal static class ContainerReturnButtonsPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            Type t = typeof(UIPlanMissionElements.ResourcesList);
            yield return AccessTools.Method(t, "SetData");
            yield return AccessTools.Method(t, "CheckAddModuleDisable");
            yield return AccessTools.Method(t, "CargosOnFreeSpaceChange");
        }

        private static void Postfix(UIPlanMissionElements.ResourcesList __instance)
        {
            try
            {
                if (ContainerReturnCargo.Locked(__instance)) ContainerReturnCargo.DisableButtons(__instance);
            }
            catch (Exception e) { Plugin.Log.LogError("Container rule (return cargo buttons) failed: " + e); }
        }
    }

    // Every way a player adds return cargo: the add buttons, the module "+" and drag and drop.
    [HarmonyPatch]
    internal static class ContainerReturnAddPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            Type list = typeof(UIPlanMissionElements.ResourcesList);
            yield return AccessTools.Method(list, "OnClickAddCargo2");
            yield return AccessTools.Method(list, "OnClickAddCargo2ToOrbit");
            yield return AccessTools.Method(list, "OnClickAddSpecial2");
            yield return AccessTools.Method(list, "OnClickAddSpecial2ToOrbit");
            yield return AccessTools.Method(list, "OnClickMultiAdd");
            Type tab = typeof(PMTabCargo);
            yield return AccessTools.Method(tab, "AddCargo", new Type[] { typeof(ResourceDefinition) });
            yield return AccessTools.Method(tab, "AddCargo", new Type[] { typeof(SpaceModule), typeof(bool), typeof(bool) });
            yield return AccessTools.Method(tab, "AddCargoOrbit", new Type[] { typeof(ResourceDefinition) });
            yield return AccessTools.Method(tab, "AddCargoOrbit", new Type[] { typeof(SpaceModule) });
        }

        private static bool Prefix(object __instance)
        {
            try
            {
                bool locked = __instance is PMTabCargo ? ContainerReturnCargo.Locked((PMTabCargo)__instance)
                    : ContainerReturnCargo.Locked(__instance as UIPlanMissionElements.ResourcesList);
                return !locked;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Container rule (return cargo) failed: " + e);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(UIPlanMissionElements.ResourcesList), "CanDrag")]
    internal static class ContainerReturnDragPatch
    {
        private static void Postfix(UIPlanMissionElements.ResourcesList __instance, ref bool __result)
        {
            try
            {
                if (__result && ContainerReturnCargo.Locked(__instance)) __result = false;
            }
            catch (Exception e) { Plugin.Log.LogError("Container rule (return cargo drag) failed: " + e); }
        }
    }

    // Return cargo added before the container was chosen: the cycle is not scheduled until it is removed.
    [HarmonyPatch(typeof(PlanCyclicalMissionWindow), "OnClickSchedule")]
    internal static class ContainerReturnSchedulePatch
    {
        private static bool Prefix(PlanCyclicalMissionWindow __instance)
        {
            try
            {
                PMTabCargo tab = ContainerReturnCargo.TabB(__instance);
                if (!ContainerReturnCargo.Locked(tab) || ContainerReturnCargo.Rows(tab) == 0) return true;
                PMMissionParameter p = __instance.PMMissionParameter;
                string body = p.Start.ObjectName ?? "the surface";
                Plugin.Log.LogInfo("Container rule: refused a container cycle with return cargo down to " + body + " (ContainerMaxOrbitalSpeed).");
                LaunchRules.ShowInfo("The orbital payload container can lift cargo to low orbit on a cycle, but it comes back down to " +
                    body + " empty: cargo in low orbit cannot simply be dropped there. Remove the return cargo first.");
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Container rule (cycle schedule) failed: " + e);
                return true;
            }
        }
    }

    // Last line of defence: whatever handed the container to the planner, a flight down is not scheduled.
    [HarmonyPatch(typeof(PMTabSchedule), "OnClickScheduleButton", new Type[] { typeof(bool), typeof(bool) },
        new ArgumentType[] { ArgumentType.Normal, ArgumentType.Out })]
    internal static class ContainerSchedulePatch
    {
        private static bool Prefix(PMTabSchedule __instance)
        {
            try
            {
                PMMissionParameter p = LaunchRules.Param(__instance);
                if (p == null || !LaunchRules.IsContainer(p.SC)) return true;
                if (!LaunchRules.ContainerBlocked(p.Start, p.Target, p.FlyCompany)) return true;
                LaunchRules.ContainerRefused(p.Target);
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Container rule (schedule) failed: " + e);
                return true;
            }
        }
    }

    // Ctrl+Shift on a row of a body's list builds it there and has the container bring the missing resources
    // down from low orbit, without opening the planner.
    [HarmonyPatch]
    internal static class ContainerShortcutPatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(SpaceCraftConstructionWindow), "CreateMissionOnPlanetFromOrbit");
        }

        private static bool Prefix(ObjectInfo __0)
        {
            try
            {
                if (!LaunchRules.ContainerBlockedOnBody(__0)) return true;
                LaunchRules.ContainerRefused(__0);
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Container rule (shortcut) failed: " + e);
                return true;
            }
        }
    }

    // Dragging a resource or a module from a body's low orbit onto the body moves it down at once and for
    // free (vanilla asks for a space elevator only on the way up). That is the same free ride as the container.
    [HarmonyPatch(typeof(ObjectInfo), "OnDragAndDrop")]
    internal static class ContainerDragPatch
    {
        private static bool Prefix(ObjectInfo __instance, object __0, ref bool __result)
        {
            try
            {
                if (__0 == null || !(LaunchRules.ContainerMaxSpeed > 0.0)) return true;
                ObjectInfoData from = Traverse.Create(__0).Field("objectInfoData").GetValue<ObjectInfoData>();
                if (from == null) return true;
                // Only what vanilla moves for free: a resource or a module. A dragged spacecraft opens the
                // planner for that ship, which is exactly how cargo should go down.
                object dragged = Traverse.Create(__0).Field("item").GetValue();
                object help = Traverse.Create(__0).Field("helpObj").GetValue();
                if (!(dragged is ResourceDefinition) && !(dragged is SpaceModuleDescriptor) && !(help is SpaceModule)) return true;
                ObjectInfo source = from.ObjectInfo;
                if (source == null || source == __instance) return true;
                if (source.objectTypes != EObjectTypes.Orbit || __instance.objectTypes == EObjectTypes.Orbit) return true;
                if (source.parentObjectInfo != __instance) return true;
                if (!LaunchRules.ContainerBlockedOnBody(__instance)) return true;
                Company player = MonoBehaviourSingleton<GameManager>.Instance.Player;
                if (player != null && __instance.CanDragToOrbit(player)) return true;   // a space elevator works both ways
                Traverse t = Traverse.Create(__instance);
                t.Method("ShowDragAndDropHighlight", new object[] { false, false, false }).GetValue();
                t.Method("ShowOrbitDragAndDropHighlight", new object[] { false }).GetValue();
                LaunchRules.ContainerRefused(__instance);
                __result = false;
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Container rule (drag and drop) failed: " + e);
                return true;
            }
        }
    }
}
