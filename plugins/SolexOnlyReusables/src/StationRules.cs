// Station rules: no free construction capacity on space stations.
//
// When a station core is finished, the game creates the station (its own ObjectInfo) and
// InterstellarConstructionFacility.OnBuildInternal adds one Orbital Construction facility
// (build_space_construction) to it: prebuilt, free and hidden in the UI. It is the code path of the
// interstellar shipyard, which the station core inherits from. That hidden facility lets every station build
// modules in place from the first day, which defeats the research gates on the Orbital Construction facility
// (Spin-Grav Habitation) and on the station Construction Module (In-Orbit Production).
//
// The facility is switched off rather than removed: InterstellarConstructionFacility.OnLoadState adds it back
// on load, and switching it off is reversible ([Stations] FreeConstruction = true switches it on again).
// Its Enabled setter keeps the station's construction-equipment count right. The interstellar shipyard is not
// touched: it needs the facility to build its segments.
//
// A station without it grows the way the ISS did: modules are built elsewhere and delivered as cargo (delivery
// does not need construction equipment). Building on the station needs a Construction Module.
//
// C# 5 (see build.ps1).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace SolexOnlyReusables
{
    [HarmonyPatch(typeof(Manager.ObjectInfoManager), "Update")]
    internal static class StationConstructionPass
    {
        private const string FreeFacilityId = "build_space_construction";
        private static float next;
        private static FieldInfo fList;
        private static bool failed;

        private static void Postfix()
        {
            if (failed) return;
            float now = UnityEngine.Time.unscaledTime;
            if (now < next) return;
            next = now + 5f;
            try { Apply(Plugin.StationFreeConstruction.Value); }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Station rules failed; stations keep their free construction capacity: " + e);
            }
        }

        private static void Apply(bool allowFree)
        {
            if (fList == null) fList = AccessTools.Field(typeof(Game.Info.ObjectInfo), "objectsInfoData");
            if (fList == null) throw new MissingFieldException("ObjectInfo.objectsInfoData");
            foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(Game.Info.ObjectInfo)))
            {
                Game.Info.ObjectInfo oi = o as Game.Info.ObjectInfo;
                if (oi == null || !oi.SpaceStationConstructionFacility || !oi.gameObject.scene.IsValid()) continue;
                IEnumerable list = fList.GetValue(oi) as IEnumerable;
                if (list == null) continue;
                foreach (object d in list)
                {
                    Game.ObjectInfoDataScripts.ObjectInfoData data = d as Game.ObjectInfoDataScripts.ObjectInfoData;
                    if (data == null || data.ListFacility == null) continue;
                    foreach (Game.ObjectInfoDataScripts.Facility f in new List<Game.ObjectInfoDataScripts.Facility>(data.ListFacility))
                    {
                        if (f == null || !f.HideOnUI || f.facilityDescriptor == null || f.facilityDescriptor.ID != FreeFacilityId) continue;
                        long want = allowFree ? f.Quantity : 0L;
                        if (f.Enabled == want) continue;
                        f.Enabled = want;
                        Plugin.Log.LogInfo("Station rules: the built-in Orbital Construction of " + oi.ObjectName +
                            (allowFree ? " is switched on." : " is switched off (no free construction capacity)."));
                    }
                }
            }
        }
    }
}
