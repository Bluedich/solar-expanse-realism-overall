// Service satellites: Earth-observation satellites, navigation satellites and orbital data centres, and the relay
// market of communication satellites away from Earth.
//
// Each is a cargo module (Realistic Rockets, facilities.yaml) that deploys an orbit facility when delivered, like the
// communication satellite batch. The game has no income for a plain facility (Facility.GetFinalIncomePerDay returns
// zero; only the communication satellite overrides it), so the income is added here:
//
//   - Where: around Earth and around every body at least [SatelliteMarkets] MinBodyRadiusKm in radius (planets and
//     large moons; not asteroids or small moons like Phobos). Units in any other orbit cost upkeep and earn nothing.
//   - Per company and body: all of its units of one kind in that orbit are paid together. Each unit earns less than
//     the one before, towards a ceiling C (the size of the market):  income(n) = C x (1 - exp(-n x First / C)).
//     Adding units is worth it while the next one earns more than its upkeep, i.e. up to n* = (C / First) x ln(First /
//     upkeep). The ceiling is set from that: C = (UnitsWithNobody + people / PeoplePerExtraUnit) x First / ln(First /
//     upkeep), capped at MaxIncomePerYear. So with nobody at a body about UnitsWithNobody units are worth having (paid
//     by the agencies and companies exploring it, from Earth), and every PeoplePerExtraUnit people living on the body
//     or in its orbit (all companies) add one more. Earth's 8 billion people put it at the cap: Earth's market is
//     MaxIncomePerYear, as before.
//   - Communication satellites keep the game's subscriber income everywhere; away from Earth they also earn relay
//     fees on the same model ([CommSats] Relay*), paid in the communication-satellite income.
//   - Divided by the company's purchasing-power factor ([PPP]): a company serves its own country first.
//
// Build cost and upkeep are real dollars (not MoneyScale x vanilla), set by Econ.ApplyServiceSat.
//
// C# 5 (see build.ps1).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;

namespace RealisticEconomy
{
    internal sealed class SatKind
    {
        internal string Section, Label, FacilityId, ModuleId, One, Many;   // One/Many: what a unit is called in the hint
        internal bool Relay;   // communication relay fees: away from Earth only
        internal ConfigEntry<bool> Enabled;
        internal ConfigEntry<float> BuildCost, UpkeepPerDay, FirstUnitIncome, MaxIncome;

        internal double UpkeepPerYear { get { return Math.Max(0.0, UpkeepPerDay.Value) * 365.25; } }

        // The market around a body where this many people live (dollars a year, before purchasing power).
        internal double Ceiling(double people)
        {
            double p = FirstUnitIncome.Value, u = UpkeepPerYear, max = MaxIncome.Value;
            if (!ServiceSats.MarketsOn) return max;
            double l = (p > u && u > 0) ? Math.Log(p / u) : 0.0;
            if (l <= 0) return max;   // never worth it anyway
            double per = ServiceSats.PeoplePerUnit.Value;
            double units = Math.Max(0.0, ServiceSats.UnitsWithNobody.Value) + (per > 0 ? Math.Max(0.0, people) / per : 0.0);
            double c = units * p / l;
            return max > 0 ? Math.Min(max, c) : c;
        }

        // Yearly income of n units under a market of c, in dollars, before purchasing power.
        internal double IncomePerYear(double n, double c)
        {
            double p = Math.Max(0.0, FirstUnitIncome.Value);
            if (n <= 0 || p <= 0) return 0.0;
            if (c <= 0) return n * p;   // no ceiling
            return c * (1.0 - Math.Exp(-n * p / c));
        }

        internal double NextUnitIncome(long n, double c) { return IncomePerYear(n + 1, c) - IncomePerYear(n, c); }

        // The fleet size after which one more unit earns less than its upkeep (-1 = no limit, 0 = never profitable).
        internal long BestFleet(double c)
        {
            double p = FirstUnitIncome.Value, u = UpkeepPerYear;
            if (p <= u) return 0;
            if (c <= 0 || u <= 0) return -1;
            return (long)Math.Floor(c / p * Math.Log(p / u) + 1e-9);
        }
    }

    internal static class ServiceSats
    {
        internal static readonly List<SatKind> Kinds = new List<SatKind>();
        internal static SatKind Relay;

        internal static ConfigEntry<bool> MarketsEnabled;
        internal static ConfigEntry<float> MinRadiusKm, UnitsWithNobody, PeoplePerUnit;
        internal static bool MarketsOn { get { return MarketsEnabled != null && MarketsEnabled.Value; } }

        // The player's income from them in the last balance (dollars a month), for the balance tooltip.
        internal static double ShownMonthly;

        private static FieldInfo fDescriptor, fItemData, fList, fCompany;

        internal static void Bind(ConfigFile cfg)
        {
            MarketsEnabled = cfg.Bind("SatelliteMarkets", "Enabled", true,
                "Satellites earn around every body at least MinBodyRadiusKm in radius, with a market that grows with the people " +
                "living there; Earth is the case with 8 billion people. false = observation, navigation and data-centre " +
                "satellites earn only around Earth, and communication satellites earn only from subscribers.");
            MinRadiusKm = cfg.Bind("SatelliteMarkets", "MinBodyRadiusKm", 400f,
                "Smallest body (radius in km) with a satellite market. 400 takes in the planets, the large moons and the round " +
                "mid-size moons (Tethys 531 km and up), and leaves out asteroids and small moons (Enceladus 252 km, Phobos 11 km).");
            UnitsWithNobody = cfg.Bind("SatelliteMarkets", "UnitsWithNobody", 3f,
                "Units of each kind worth having around a qualifying body where nobody lives: the agencies and companies exploring " +
                "it pay for relay, navigation, mapping and computing from Earth (NASA's lunar relay and navigation contract with " +
                "Intuitive Machines is worth up to $4.8B over 10 years; ESA's Moonlight plans 4-5 satellites).");
            PeoplePerUnit = cfg.Bind("SatelliteMarkets", "PeoplePerExtraUnit", 2000f,
                "Every this many people living on a body or in its orbit (all companies) make one more unit of each kind worth " +
                "having there, up to the kind's MaxIncomePerYear (Earth's market). 0 = the market does not grow with people.");

            Kinds.Clear();
            Kinds.Add(Make(cfg, "ObservationSats", "Earth observation satellites", "build_obssat_orbit", "module_obssat", "satellite", "satellites",
                750000000f, 411000f, 500000000f, 2500000000f,
                "One unit = one Hawk load (25 t): a KH-11-class reconnaissance satellite (17-20 t, a Hubble-sized 2.4 m " +
                "mirror; estimates $0.6-0.7B and up) or a batch of commercial imaging satellites.",
                "Replacement every 10 years (satellite + Hawk, about $90M a year) plus ground stations, downlink and image " +
                "analysts (about $60M a year): $150M a year.",
                "What the first unit earns from defence, intelligence and civil customers. The commercial Earth-observation " +
                "market was about $5.4B in 2024, mostly defence; the US intelligence contract with Maxar alone is worth up " +
                "to $3.24B over 10 years.",
                "Ceiling of one company's yearly income around one body (Earth's: its home market). With the defaults the " +
                "best fleet around Earth is about 6 units, earning $1.75B a year."));
            Kinds.Add(Make(cfg, "NavigationSats", "Navigation satellites", "build_navsat_orbit", "module_navsat", "pair", "pairs",
                200000000f, 110000f, 200000000f, 1500000000f,
                "One unit = one Sparrow load (10 t to low orbit): about two medium-orbit navigation satellites (Galileo " +
                "~0.7 t and ~$45M each, GPS III ~4 t and ~$500M) with the upper stage that takes them to their orbit.",
                "Replacement every 12 years (satellites + Sparrow, about $23M a year) plus the control segment (about $17M a " +
                "year): $40M a year.",
                "What the first unit earns. Navigation is paid by governments, not users: GPS costs the US about $1.5-2B a " +
                "year, Galileo the EU about EUR 1.2B.",
                "Ceiling of one company's yearly income around one body (a national navigation programme). With the defaults " +
                "the best constellation around Earth is about 12 units (24 satellites, global coverage), earning $1.2B a year."));
            Kinds.Add(Make(cfg, "DataCenters", "Orbital data centres", "build_datacenter_orbit", "module_datacenter", "data centre", "data centres",
                500000000f, 323000f, 200000000f, 200000000000f,
                "One unit = one Eagle load (300 t): about 10 MW of AI computing with its solar arrays and radiators (30 t " +
                "per MW; the EU's ASCEND study had 40 t per MW). Computing hardware about $30M per MW, power, radiators " +
                "and bus about $20M per MW.",
                "AI chips are outclassed within about 3 years (a new generation every year or two): replacing the computing " +
                "hardware ($100M a year) and relaunching it on Eagle ($7M a year), plus operations and downlink ($11M a " +
                "year): $118M a year, about 60 % of what a unit earns.",
                "What one unit earns selling computing time: about $20M per MW a year (an H100-class GPU rents for about " +
                "$2 an hour and draws about 1 kW with its share of the facility).",
                "Ceiling of one company's yearly income around one body (the AI compute market, hundreds of billions a year by " +
                "the late 2020s). With the defaults it pays to launch up to about 530 units around Earth, earning $82B a year, " +
                "$20B after upkeep."));

            Relay = new SatKind();
            Relay.Section = "CommSats"; Relay.Label = "Communication relay"; Relay.FacilityId = Econ.CommSatFacilityId;
            Relay.One = "unit"; Relay.Many = "units"; Relay.Relay = true;
            Relay.Enabled = Plugin.CommSatEnabled;
            Relay.UpkeepPerDay = Plugin.CommSatUpkeep;
            Relay.FirstUnitIncome = cfg.Bind("CommSats", "RelayFirstUnitIncomePerYear", 30000000f,
                "Away from Earth, communication satellites also earn relay fees from the agencies and companies working at the " +
                "body, on top of their subscribers ([SatelliteMarkets]: about UnitsWithNobody units are worth it with nobody " +
                "living there, one more per PeoplePerExtraUnit people). What the first unit earns a year: a full unit's " +
                "subscriber income around Earth. Not paid around Earth, where subscribers are the market.");
            Relay.MaxIncome = cfg.Bind("CommSats", "RelayMaxIncomePerYear", 1500000000f,
                "Ceiling of one company's yearly relay income around one body.");
        }

        private static SatKind Make(ConfigFile cfg, string section, string label, string facility, string module, string one, string many,
            float build, float upkeep, float first, float max, string buildText, string upkeepText, string firstText, string maxText)
        {
            SatKind k = new SatKind();
            k.Section = section; k.Label = label; k.FacilityId = facility; k.ModuleId = module; k.One = one; k.Many = many;
            k.Enabled = cfg.Bind(section, "Enabled", true,
                label + " (" + module + ", deployed as " + facility + "): real prices, and an income around Earth and the other " +
                "bodies of [SatelliteMarkets] that this plugin pays (the game has none for them). false = MoneyScale x the YAML " +
                "values and no income.");
            k.BuildCost = cfg.Bind(section, "BuildCost", build,
                "TOTAL build cost of one unit (materials at market price + money), in dollars. The launch is paid separately. " + buildText);
            k.UpkeepPerDay = cfg.Bind(section, "UpkeepPerDay", upkeep, "Upkeep of one unit per day, in dollars. " + upkeepText);
            k.FirstUnitIncome = cfg.Bind(section, "FirstUnitIncomePerYear", first,
                "Dollars a year. Each further unit around the same body earns less, towards the market's ceiling. " + firstText);
            k.MaxIncome = cfg.Bind(section, "MaxIncomePerYear", max, "Dollars a year; 0 = no ceiling. " + maxText);
            return k;
        }

        // The kind a facility or module id belongs to, or null (communication satellites are handled by Econ.ApplyCommSat).
        internal static SatKind Find(string id, out bool module)
        {
            module = false;
            foreach (SatKind k in Kinds)
            {
                if (!k.Enabled.Value) continue;
                if (id == k.ModuleId) { module = true; return k; }
                if (id == k.FacilityId) return k;
            }
            return null;
        }

        private static bool Resolve()
        {
            if (fList != null) return true;
            fDescriptor = AccessTools.Field(typeof(Game.ObjectInfoDataScripts.Facility), "facilityDescriptor");
            fItemData = AccessTools.Field(typeof(Game.ObjectInfoDataScripts.ProductionItem), "objectInfoData");
            fCompany = AccessTools.Field(typeof(Game.ObjectInfoDataScripts.ObjectInfoData), "company");
            fList = AccessTools.Field(typeof(Game.ObjectInfoDataScripts.ObjectInfoData), "listFacility");
            return fDescriptor != null && fItemData != null && fCompany != null && fList != null;
        }

        internal static string IdOf(Game.ObjectInfoDataScripts.Facility f)
        {
            Data.ScriptableObject.MyIDScriptableObject d = fDescriptor.GetValue(f) as Data.ScriptableObject.MyIDScriptableObject;
            return d != null ? d.ID : null;
        }

        // ---- where: Earth and bodies of at least MinBodyRadiusKm ----

        internal static bool IsEarth(Game.Info.ObjectInfo body)
        {
            return (object)body != null && string.Equals(body.TrueObjectName, "EARTH", StringComparison.OrdinalIgnoreCase);
        }

        internal static double RadiusKm(Game.Info.ObjectInfo body)
        {
            try { return body.Radius / 1000.0; } catch (Exception) { return 0.0; }
        }

        // True for the orbit of a body with a satellite market; body = the body it circles.
        internal static bool Eligible(Game.Info.ObjectInfo orbit, out Game.Info.ObjectInfo body)
        {
            body = null;
            if ((object)orbit == null || orbit.objectTypes != Data.EObjectTypes.Orbit) return false;
            body = orbit.parentObjectInfo;
            if ((object)body == null) return false;
            if (IsEarth(body)) return true;
            return MarketsOn && RadiusKm(body) >= MinRadiusKm.Value;
        }

        // People living on the body and in this orbit, all companies (Earth: the World Government's 8 billion too).
        internal static double People(Game.Info.ObjectInfo orbit, Game.Info.ObjectInfo body)
        {
            double n = 0;
            foreach (Game.Info.ObjectInfo oi in new[] { body, orbit })
            {
                if ((object)oi == null || oi.ObjectsInfoData == null) continue;
                foreach (Game.ObjectInfoDataScripts.ObjectInfoData d in oi.ObjectsInfoData)
                {
                    if (d == null || d.CrewResource == null) continue;
                    double v = d.CrewResource.Value;
                    if (v > 0) n += v;
                }
            }
            return n;
        }

        private static List<Game.Info.ObjectInfo> orbits;
        private static float orbitsAt = -999f;
        private static string loggedBodies;

        // Orbits with a satellite market, refreshed every 30 seconds.
        internal static List<Game.Info.ObjectInfo> EligibleOrbits()
        {
            float now = UnityEngine.Time.unscaledTime;
            if (orbits != null && now - orbitsAt < 30f)
            {
                bool stale = false;
                foreach (Game.Info.ObjectInfo o in orbits) if ((UnityEngine.Object)o == null) { stale = true; break; }
                if (!stale) return orbits;
            }
            orbitsAt = now;
            List<Game.Info.ObjectInfo> list = new List<Game.Info.ObjectInfo>();
            List<string> names = new List<string>();
            foreach (UnityEngine.Object u in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(Game.Info.ObjectInfo)))
            {
                Game.Info.ObjectInfo oi = u as Game.Info.ObjectInfo;
                Game.Info.ObjectInfo body;
                if (oi == null || !oi.gameObject.scene.IsValid() || !Eligible(oi, out body)) continue;
                list.Add(oi);
                names.Add(body.TrueObjectName + " (" + Math.Round(RadiusKm(body)).ToString("#,0", CultureInfo.InvariantCulture) + " km)");
            }
            names.Sort(StringComparer.Ordinal);
            string line = string.Join(", ", names.ToArray());
            if (names.Count > 0 && line != loggedBodies)
            {
                loggedBodies = line;
                Plugin.Log.LogInfo("Satellite markets: " + names.Count + " orbits earn: " + line + ".");
            }
            orbits = list;
            return list;
        }

        // ---- income ----

        // Finished, switched-on units of this kind that the company has in this orbit.
        internal static long Units(Game.ObjectInfoDataScripts.ObjectInfoData data, string facilityId)
        {
            System.Collections.IList list = fList.GetValue(data) as System.Collections.IList;
            if (list == null) return 0;
            long n = 0;
            foreach (object o in list)
            {
                Game.ObjectInfoDataScripts.Facility f = o as Game.ObjectInfoDataScripts.Facility;
                if (f == null || f.BuildProgress < 1f || f.Enabled <= 0) continue;
                if (IdOf(f) == facilityId) n += f.Enabled;
            }
            return n;
        }

        // Dollars a day one facility (a stack of Enabled units) of this kind earns.
        private static double PerDay(Game.ObjectInfoDataScripts.Facility f, SatKind kind)
        {
            Game.ObjectInfoDataScripts.ObjectInfoData data = fItemData.GetValue(f) as Game.ObjectInfoDataScripts.ObjectInfoData;
            if (data == null) return 0.0;
            Game.Info.ObjectInfo orbit = data.ObjectInfo, body;
            if (!Eligible(orbit, out body) || (kind.Relay && IsEarth(body))) return 0.0;
            long n = Units(data, kind.FacilityId);
            if (n <= 0) return 0.0;
            double c = kind.Ceiling(People(orbit, body));
            Game.Company company = fCompany.GetValue(data) as Game.Company;
            return kind.IncomePerYear(n, c) * ((double)f.Enabled / n) / Ppp.Factor(company) / 365.25;
        }

        internal static double ServicePerDay(Game.ObjectInfoDataScripts.Facility f)
        {
            if (Kinds.Count == 0 || !Resolve()) return 0.0;
            string id = IdOf(f);
            bool module;
            SatKind kind = id != null ? Find(id, out module) : null;
            if (kind == null || id != kind.FacilityId || f.Enabled <= 0) return 0.0;
            return PerDay(f, kind);
        }

        internal static double RelayPerDay(Game.ObjectInfoDataScripts.Facility f)
        {
            if (Relay == null || !Relay.Enabled.Value || !MarketsOn || !Resolve() || f.Enabled <= 0) return 0.0;
            return PerDay(f, Relay);
        }

        // The company's income from observation, navigation and data-centre satellites around every body, dollars a
        // month (30 days, as the balance shows). Relay fees are in the communication-satellite income.
        internal static double MonthlyFor(Game.Company company)
        {
            if (company == null || Kinds.Count == 0 || !Resolve()) return 0.0;
            double perYear = 0;
            foreach (Game.Info.ObjectInfo orbit in EligibleOrbits())
            {
                Game.ObjectInfoDataScripts.ObjectInfoData data = orbit.GetObjectInfoData(company);
                if (data == null) continue;
                Game.Info.ObjectInfo body = orbit.parentObjectInfo;
                double people = -1;
                foreach (SatKind k in Kinds)
                {
                    if (!k.Enabled.Value) continue;
                    long n = Units(data, k.FacilityId);
                    if (n <= 0) continue;
                    if (people < 0) people = People(orbit, body);
                    perYear += k.IncomePerYear(n, k.Ceiling(people));
                }
            }
            return perYear / Ppp.Factor(company) * 30.0 / 365.25;
        }

        // ---- balance report: all satellites' upkeep in one row ----

        // The player's satellite upkeep goes in one "Satellites" expense row of the balance tooltip (the user's request):
        // communication, navigation, observation, data centres and space telescopes, in any orbit.
        internal static double ShownUpkeep;
        private static readonly HashSet<string> satelliteIds = new HashSet<string>(StringComparer.Ordinal)
        {
            Econ.CommSatFacilityId, "build_navsat_orbit", "build_obssat_orbit", "build_datacenter_orbit", TelescopeFacilityId
        };
        private static List<Game.Info.ObjectInfo> allOrbits;
        private static float allOrbitsAt = -999f;

        // Upkeep the game charges for the company's satellites over 30 days (the balance shows 30 days), in dollars.
        internal static double UpkeepMonthlyFor(Game.Company company)
        {
            if (company == null || !Resolve()) return 0.0;
            float now = UnityEngine.Time.unscaledTime;
            if (allOrbits == null || now - allOrbitsAt > 30f)
            {
                allOrbitsAt = now;
                allOrbits = new List<Game.Info.ObjectInfo>();
                foreach (UnityEngine.Object u in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(Game.Info.ObjectInfo)))
                {
                    Game.Info.ObjectInfo oi = u as Game.Info.ObjectInfo;
                    if (oi != null && oi.gameObject.scene.IsValid() && oi.objectTypes == Data.EObjectTypes.Orbit) allOrbits.Add(oi);
                }
            }
            double sum = 0;
            foreach (Game.Info.ObjectInfo orbit in allOrbits)
            {
                if ((UnityEngine.Object)orbit == null) continue;
                Game.ObjectInfoDataScripts.ObjectInfoData data = orbit.GetObjectInfoData(company);
                if (data == null) continue;
                System.Collections.IList list = fList.GetValue(data) as System.Collections.IList;
                if (list == null) continue;
                foreach (object o in list)
                {
                    Game.ObjectInfoDataScripts.Facility f = o as Game.ObjectInfoDataScripts.Facility;
                    if (f == null || f.BuildProgress < 1f || f.Enabled <= 0 || !satelliteIds.Contains(IdOf(f) ?? "")) continue;
                    sum += f.GetFinalUpkeepAndLicenseCost(30.0).Item1;
                }
            }
            return sum;
        }

        // ---- description hints: how many units are worth having, from the config and the played company ----

        internal const string TelescopeModuleId = "module_hubel_telescope", TelescopeFacilityId = "build_space_telescope";

        private static string M(double dollars) { return "$" + Econ.FormatMoney(dollars); }
        private static string N(double v) { return Math.Round(v).ToString("#,0", CultureInfo.InvariantCulture); }

        private static string Where()
        {
            return MarketsOn
                ? "Earth or any body at least " + N(MinRadiusKm.Value) + " km in radius (planets and large moons; not asteroids " +
                  "or small moons such as Phobos)"
                : "Earth only";
        }

        // "Yours: Earth 15 (best 12), Luna 2 (best 3, the next would earn $X a year)."
        private static string Yours(Game.Company player, SatKind k, double ppp)
        {
            if (player == null) return null;
            List<string> parts = new List<string>();
            foreach (Game.Info.ObjectInfo orbit in EligibleOrbits())
            {
                Game.ObjectInfoDataScripts.ObjectInfoData data = orbit.GetObjectInfoData(player);
                if (data == null) continue;
                Game.Info.ObjectInfo body = orbit.parentObjectInfo;
                if (k.Relay && IsEarth(body)) continue;
                long have = Units(data, k.FacilityId);
                if (have <= 0) continue;
                double c = k.Ceiling(People(orbit, body));
                parts.Add(body.ObjectName + " " + N(have) + " (best " + N(k.BestFleet(c)) + ", the next would earn " +
                          M(k.NextUnitIncome(have, c) / ppp) + " a year)");
            }
            return parts.Count == 0 ? null : " Yours: " + string.Join("; ", parts.ToArray()) + ".";
        }

        // Text added to a facility's or module's description, or null.
        internal static string Hint(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id == TelescopeModuleId || id == TelescopeFacilityId)
                return "No income. A space telescope studies one body at a time (or searches for new ones), so more " +
                       "telescopes only help to observe several targets at once.";
            if (!Resolve()) return null;
            Manager.GameManager gm = Manager.GameManager.Instance;
            Game.Company player = gm != null ? gm.Player : null;
            double ppp = Ppp.Factor(player);
            if (id == Econ.CommSatModuleId || id == Econ.CommSatFacilityId) return CommSatHint(player, ppp);
            bool module;
            SatKind k = Find(id, out module);
            if (k == null) return null;

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            double up = k.UpkeepPerYear, earth = k.MaxIncome.Value;
            sb.Append("Earns in the orbit of " + Where() + ". Each " + k.One + " around a body earns less than the one before; " +
                      "upkeep " + M(up / ppp) + " a year.");
            if (MarketsOn)
            {
                double c0 = k.Ceiling(0);
                long b0 = k.BestFleet(c0);
                sb.Append(" Where nobody lives about " + N(b0) + " are worth having (the first earns " + M(k.IncomePerYear(1, c0) / ppp) +
                          " a year)");
                if (PeoplePerUnit.Value > 0)
                    sb.Append(", and every " + N(PeoplePerUnit.Value) + " people living there add one more");
                sb.Append(".");
            }
            long be = k.BestFleet(earth);
            if (be > 0)
                sb.Append(" Around Earth: about " + N(be) + " " + (be == 1 ? k.One : k.Many) + ", earning " +
                          M(k.IncomePerYear(be, earth) / ppp) + " a year (" + M((k.IncomePerYear(be, earth) - be * up) / ppp) +
                          " after upkeep).");
            else if (be == 0)
                sb.Append(" With the current settings even the first earns less than its upkeep.");
            string yours = null;
            try { yours = Yours(player, k, ppp); } catch (Exception) { }
            if (yours != null) sb.Append(yours);
            return sb.ToString();
        }

        // Communication satellites: a unit serves Capacity people; around Earth it is always full. Income of all of a
        // company's units, per month, follows Econ.ApplyCommSat's curve: full price up to MarketSize people, then a
        // cubic slowdown to 2.5x at 5x MarketSize.
        private static double CommSatYearly(double units)
        {
            double p = Plugin.CommSatIncome.Value, m = Math.Max(1.0, Plugin.CommSatMarket.Value);
            double x = units * Math.Max(1, Plugin.CommSatCapacity.Value), monthly;
            if (x <= m) monthly = p * x;
            else if (x >= 5 * m) monthly = 2.5 * m * p;
            else { double t = (x - m) / (4 * m); monthly = m * p * (t * t * t - 3.5 * t * t + 4 * t + 1); }
            return monthly * 12.0;
        }

        private static string CommSatHint(Game.Company player, double ppp)
        {
            if (!Plugin.CommSatEnabled.Value) return null;
            double cap = Math.Max(1, Plugin.CommSatCapacity.Value);
            double unit = CommSatYearly(1), up = Plugin.CommSatUpkeep.Value * 365.25;
            long full = (long)Math.Floor(Plugin.CommSatMarket.Value / cap);
            long best = 0;
            if (unit > up)
            {
                // One more unit pays while its share of the curve beats its upkeep.
                long lo = full, hi = full * 5 + 1;
                while (lo < hi) { long mid = (lo + hi) / 2; if (CommSatYearly(mid + 1) - CommSatYearly(mid) > up) lo = mid + 1; else hi = mid; }
                best = lo;
            }
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append("Each unit serves " + N(cap) + " subscribers around the body it orbits: your own people there first, then " +
                      "other companies' people without coverage. Around Earth every unit is full and earns " + M(unit / ppp) +
                      " a year for " + M(up / ppp) + " of upkeep, the same for each unit up to " + N(full) +
                      " units; beyond that each earns less");
            if (best > 0) sb.Append(", and after about " + N(best) + " one more earns less than its upkeep");
            sb.Append(".");
            if (MarketsOn && Relay != null && Relay.Enabled.Value)
            {
                double c0 = Relay.Ceiling(0);
                sb.Append(" Around other bodies at least " + N(MinRadiusKm.Value) + " km in radius, units also earn relay fees " +
                          "from the agencies and companies working there: where nobody lives about " + N(Relay.BestFleet(c0)) +
                          " are worth having (the first earns " + M(Relay.IncomePerYear(1, c0) / ppp) + " a year)");
                if (PeoplePerUnit.Value > 0) sb.Append(", and every " + N(PeoplePerUnit.Value) + " people living there add one more");
                sb.Append(".");
                string yours = null;
                try { yours = Yours(player, Relay, ppp); } catch (Exception) { }
                if (yours != null) sb.Append(yours);
            }
            else sb.Append(" Elsewhere a unit only pays where people live.");
            return sb.ToString();
        }

        internal static void LogSettings()
        {
            if (MarketsOn)
                Plugin.Log.LogInfo("Satellite markets: Earth and bodies of " + N(MinRadiusKm.Value) + " km radius or more; " +
                    N(UnitsWithNobody.Value) + " units of each kind worth having where nobody lives, one more per " +
                    N(PeoplePerUnit.Value) + " people; communication relay fees " + Econ.Fmt(Relay.FirstUnitIncome.Value) +
                    " a year for a first unit, away from Earth.");
            else Plugin.Log.LogInfo("Satellite markets: off (observation, navigation and data centres earn around Earth only).");
            foreach (SatKind k in Kinds)
            {
                if (!k.Enabled.Value) { Plugin.Log.LogInfo(k.Label + ": off (vanilla-scaled values, no income)."); continue; }
                double earth = k.MaxIncome.Value, empty = k.Ceiling(0);
                Plugin.Log.LogInfo(k.Label + " (" + k.ModuleId + "): build " + Econ.Fmt(k.BuildCost.Value) + ", upkeep " +
                    Econ.Fmt(k.UpkeepPerYear) + " a year; around Earth best fleet " + k.BestFleet(earth) + " (income " +
                    Econ.Fmt(k.IncomePerYear(k.BestFleet(earth), earth)) + " a year); where nobody lives best fleet " +
                    k.BestFleet(empty) + " (income " + Econ.Fmt(k.IncomePerYear(k.BestFleet(empty), empty)) +
                    " a year). Before purchasing power.");
            }
        }
    }

    // A facility's description is FacilityBaseDescriptor.Description (LEManager.Get(id + "_Description")), read by the
    // build-list tooltip and the facility info window. For satellites, add how many are worth having, computed from
    // this config and the played company's units, so the hint follows any rebalance.
    [HarmonyPatch(typeof(Data.ScriptableObject.FacilityBaseDescriptor), "Description", MethodType.Getter)]
    internal static class SatelliteDescriptionPatch
    {
        private static bool failed;

        private static void Postfix(Data.ScriptableObject.FacilityBaseDescriptor __instance, ref string __result)
        {
            if (failed || (object)__instance == null) return;
            try
            {
                string hint = ServiceSats.Hint(__instance.ID);
                if (!string.IsNullOrEmpty(hint)) __result = (__result ?? "") + "\n\n" + hint;
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Satellite description hint failed; descriptions stay as they are: " + e);
            }
        }
    }

    // The game pays a facility what GetFinalIncomePerDay returns (ObjectInfoData.CalculateMaintenanceCostAndIncome).
    // The base method returns zero; the service satellites use the base class, so a postfix adds their income.
    [HarmonyPatch(typeof(Game.ObjectInfoDataScripts.Facility), "GetFinalIncomePerDay")]
    internal static class ServiceSatIncomePatch
    {
        private static bool failed;

        private static void Postfix(Game.ObjectInfoDataScripts.Facility __instance, ref Game.ObjectInfoDataScripts.IncomeSummary __result)
        {
            if (failed || __instance == null) return;
            try
            {
                double perDay = ServiceSats.ServicePerDay(__instance);
                if (perDay > 0)
                    __result = __result + new Game.ObjectInfoDataScripts.IncomeSummary(perDay, 0.0, 0.0);
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Service satellite income failed; they earn nothing until the game restarts: " + e);
            }
        }
    }

    // Communication satellites override GetFinalIncomePerDay (subscribers). Away from Earth, add their relay fees to it.
    [HarmonyPatch(typeof(Game.ObjectInfoDataScripts.CustomFacilitiesAndModules.CommSatFacility), "GetFinalIncomePerDay")]
    internal static class CommSatRelayIncomePatch
    {
        private static bool failed;

        private static void Postfix(Game.ObjectInfoDataScripts.CustomFacilitiesAndModules.CommSatFacility __instance,
            ref Game.ObjectInfoDataScripts.IncomeSummary __result)
        {
            if (failed || __instance == null) return;
            try
            {
                double perDay = ServiceSats.RelayPerDay(__instance);
                if (perDay > 0)
                    __result = __result + new Game.ObjectInfoDataScripts.IncomeSummary(0.0, perDay, 0.0);
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Communication relay income failed; relay fees stop until the game restarts: " + e);
            }
        }
    }
}
