// Earth start: supplies for the player's staff at the start of a NEW game.
//
// Only the player's staff eat (ObjectInfoData.UpdateLifeSupport returns for every other company). With the
// realistic worker counts the player starts with over 11,000 people on Earth, so it gets what they need for a
// year, by the game's own demand figure (ObjectInfoData.GetSupplyDemandPerDay). Teddit adds the starting staff a
// little after the companies load (starting_resources.yaml), so the amount is brought up to the demand for the
// first two minutes.
//
// Starting power stays the Solar Arrays of the start saves. Swapping them for a Carbon Power Plant was tried and
// reverted: the plant burns its full fuel rate every day and the AI never manages power-plant fuel (README,
// "Earth start"). The plant itself is free to build ([FacilityLocks] Unlock).
//
// C# 5 (see build.ps1).

using System;
using System.Reflection;
using Game.ObjectInfoDataScripts;
using HarmonyLib;
using ScriptableObjectScripts;

namespace SolexOnlyReusables
{
    internal static class EarthStart
    {
        private const float Window = 120f;      // seconds after the companies load during which supplies follow the staff

        private static bool pending;
        private static float loadedAt, next;
        private static PropertyInfo pLoading;
        private static FieldInfo fSupply;
        private static double supplied;

        internal static void Begin() { pending = true; loadedAt = 0f; supplied = 0.0; }
        internal static void OnCompanyLoaded() { if (pending) loadedAt = UnityEngine.Time.unscaledTime; }

        internal static void Tick(float now)
        {
            if (!pending || loadedAt <= 0f || now < next || now - loadedAt < 5f) return;
            next = now + 2f;
            try
            {
                if (Plugin.StartSupplyDays.Value <= 0) { pending = false; return; }
                if (pLoading == null)   // by reflection, as in StartAssets
                    pLoading = AccessTools.Property(AccessTools.TypeByName("Manager.LoadSaveManager"), "OnExtractAllFromSaveData");
                if (pLoading != null && (bool)pLoading.GetValue(null, null)) return;
                Feed();
                if (now - loadedAt > Window) pending = false;
            }
            catch (Exception e)
            {
                pending = false;
                Plugin.Log.LogError("Earth start (supplies) failed: " + e);
            }
        }

        private static void Feed()
        {
            Manager.GameManager gm = MonoBehaviourSingleton<Manager.GameManager>.Instance;
            Game.Company player = gm == null ? null : gm.Player;
            if (player == null) return;
            Game.Info.ObjectInfo earth = null;
            foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(Game.Info.ObjectInfo)))
            {
                Game.Info.ObjectInfo oi = o as Game.Info.ObjectInfo;
                if (oi != null && oi.gameObject.scene.IsValid() &&
                    string.Equals(oi.TrueObjectName, "EARTH", StringComparison.OrdinalIgnoreCase)) { earth = oi; break; }
            }
            if (earth == null) return;
            ObjectInfoData data = earth.GetObjectInfoData(player);
            if (data == null) return;

            int days = Plugin.StartSupplyDays.Value;
            double perDay = data.GetSupplyDemandPerDay();
            double want = perDay * days;
            if (want <= supplied + 0.5) return;

            if (fSupply == null) fSupply = AccessTools.Field(typeof(ObjectInfoData), "supplyResource");
            Game.UI.Windows.Elements.ObjectInfoElements.RowResourcesData row =
                fSupply == null ? null : fSupply.GetValue(data) as Game.UI.Windows.Elements.ObjectInfoElements.RowResourcesData;
            ResourceDefinition supply = row == null ? null : row.ResourcesType;
            if (supply == null) return;

            data.AddResources(supply, want - supplied);
            data.MarkIsDirty(false);
            Plugin.Log.LogInfo("Earth start: " + player.ID + " (player): staff on Earth eat " + perDay.ToString("N1") +
                " t of supplies a day; +" + (want - supplied).ToString("N0") + " t, " + want.ToString("N0") +
                " t given in all (" + days + " days).");
            supplied = want;
        }
    }
}
