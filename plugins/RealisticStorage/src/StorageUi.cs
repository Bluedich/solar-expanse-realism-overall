// Storage in the UI: a "Storage" row in facility and module tooltips, and a storage-class badge on the icons of
// storage buildings and modules.
//
//   Tooltip row: what the building adds to its location's storage, per class, with the class icon. On a built stack
//   it is the stack's total ("for 2"); a kit shows what it holds once installed. Every building that stores something
//   has the row (mines, factories and habitats hold a buffer of what they make or eat, Storage.AddBuilding).
//   Badge: the class icon in the top-right corner of the icon, on the location's facility grid and in the build list,
//   for buildings with dedicated storage ([Buildings] Fixed: storage buildings and modules, launch pads, assemblies...).
//
//   Icons (the ones the Realistic Holds variant badges use): fluids = the propellant's drop, bulk = the metal's ingot,
//   goods = the cargo cube of the game's "Cargo Capacity" tooltip row; any class = all three. They are TextMeshPro
//   sprites, so the badge is a small text element.
// C# 5 (see build.ps1).

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Data.ScriptableObject;
using Game.ObjectInfoDataScripts;
using HarmonyLib;
using ScriptableObjectScripts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RealisticStorage
{
    internal static class StorageUi
    {
        internal const string Label = "Storage";
        private const string BadgeName = "RealisticStorageBadge";

        private static string[] icons;
        private static float cubeTried = -100f;
        private const string CubeAssetName = "RealisticStorageIcons";
        private static TMP_SpriteAsset cubeAsset;

        // The TextMeshPro sprite of each class (Fluids, Bulk, Goods, Any).
        internal static string Icon(int k)
        {
            if (icons == null)
            {
                string fluid = ResourceIcon("id_resource_fuel"), bulk = ResourceIcon("id_resource_metal");
                if (fluid == null || bulk == null) return "";   // resources not loaded yet
                string goods = CubeTag();
                if (goods == null)
                {
                    // Not found (yet): the consumer goods icon for now, look again in a while.
                    string g = ResourceIcon("id_resource_consumergoods") ?? "";
                    string[] tmp = { fluid, bulk, g, fluid + bulk + g };
                    return tmp[k];
                }
                icons = new[] { fluid, bulk, goods, fluid + bulk + goods };
            }
            return icons[k];
        }

        // The cargo cube ("capacity", the game's "Cargo Capacity" row) is not in the default sprite sheet, and the
        // default sheet's fallbacks include Teddit's one-icon copies of a game sheet (one per custom icon, with that
        // sheet's names but the icon's picture): "<sprite name=capacity>" drew a ship variant there. So the sheet that
        // really holds the cube (the biggest texture with that name) is copied under our own name and the tag names it.
        private static string CubeTag()
        {
            if (cubeAsset != null) return Tag();
            if (UnityEngine.Time.unscaledTime - cubeTried < 10f) return null;
            cubeTried = UnityEngine.Time.unscaledTime;
            TMP_SpriteAsset best = null;
            int bestIndex = -1, bestArea = -1;
            foreach (TMP_SpriteAsset a in Resources.FindObjectsOfTypeAll<TMP_SpriteAsset>())
            {
                if (a == null || a.spriteSheet == null || a.spriteCharacterTable == null) continue;
                int i = a.spriteCharacterTable.FindIndex(c => c != null && string.Equals(c.name, "capacity", StringComparison.OrdinalIgnoreCase));
                int area = a.spriteSheet.width * a.spriteSheet.height;
                // A Teddit copy holds one custom icon (128 px): never take one, even if the real sheet is not loaded.
                if (i >= 0 && area > 256 * 256 && area > bestArea) { best = a; bestIndex = i; bestArea = area; }
            }
            if (best == null)
            {
                Plugin.Log.LogWarning("Storage icons: no sprite sheet with the cargo cube loaded yet; goods show the consumer goods icon meanwhile.");
                return null;
            }
            TMP_SpriteAsset copy = UnityEngine.Object.Instantiate(best);
            copy.name = CubeAssetName;
            copy.hideFlags = HideFlags.DontUnloadUnusedAsset;
            copy.hashCode = TMP_TextUtilities.GetSimpleHashCode(CubeAssetName);
            copy.UpdateLookupTables();
            MaterialReferenceManager.AddSpriteAsset(copy);
            cubeAsset = copy;
            cubeIndex = bestIndex;
            Plugin.Log.LogInfo("Storage icons: the cargo cube is sprite " + bestIndex + " of '" + best.name + "' (" +
                best.spriteSheet.width + "x" + best.spriteSheet.height + ").");
            return Tag();
        }

        private static int cubeIndex;
        private static string Tag() { return "<sprite=\"" + CubeAssetName + "\" index=" + cubeIndex + " color=white>"; }

        private static string ResourceIcon(string id)
        {
            Manager.AllScriptableObjectManager so = SerializedMonoBehaviourSingleton<Manager.AllScriptableObjectManager>.Instance;
            if (so == null || so.AllResourceDefinitions == null) return null;
            ResourceDefinition rd = so.AllResourceDefinitions.GetByID(id);
            return rd == null ? null : rd.IconString;
        }

        // Storage per class for q units of a building (the descriptor of what a kit installs).
        internal static double[] Of(FacilityBaseDescriptor fd, Game.Company c, long q)
        {
            double[] cap = new double[Storage.Len];
            if (fd != null && q > 0) Storage.AddBuilding(cap, fd, c, q);
            return cap;
        }

        // What a kit (a module that deploys a facility where it is delivered) installs, or null.
        internal static FacilityBaseDescriptor Installs(FacilityBaseDescriptor fd)
        {
            SpaceModuleDescriptor m = fd as SpaceModuleDescriptor;
            return m != null && m.facilityOrModuleToInstall != null && m.facilityOrModuleToInstall != fd ? m.facilityOrModuleToInstall : null;
        }

        // "<drop> 2,000 t, <ingot> 500 t", in class order.
        internal static string Amounts(double[] cap)
        {
            StringBuilder b = new StringBuilder();
            for (int k = 0; k <= Storage.NClass; k++)
            {
                if (!(cap[k] >= 0.5)) continue;
                if (b.Length > 0) b.Append(", ");
                b.Append("<nobr>").Append(Icon(k)).Append(" <color=white>").Append(Storage.F0(cap[k])).Append(" t</color></nobr>");
            }
            return b.ToString();
        }

        // The classes of a building's dedicated storage, or null when it has none.
        internal static string BadgeText(FacilityBaseDescriptor fd)
        {
            if (fd == null) return null;
            FacilityBaseDescriptor inst = Installs(fd);
            double[] fix = Storage.FixedOf(inst != null ? inst.ID : fd.ID);
            if (fix == null) return null;
            StringBuilder b = new StringBuilder();
            if (fix[Storage.Any] > 0) b.Append(Icon(Storage.Any));
            else
                for (int k = 0; k < Storage.NClass; k++)
                    if (fix[k] > 0) b.Append(Icon(k));
            return b.Length == 0 ? null : b.ToString();
        }

        // Puts the badge in the top-right corner of an icon (or hides it). The badge is reused with the cell.
        internal static void SetBadge(RectTransform icon, TMP_Text fontFrom, FacilityBaseDescriptor fd, GameObject cancel)
        {
            if (icon == null) return;
            Transform old = icon.Find(BadgeName);
            string text = BadgeText(fd);
            if (text == null) { if (old != null) old.gameObject.SetActive(false); return; }
            int n = text.Split(new[] { "<sprite" }, StringSplitOptions.None).Length - 1;
            GameObject go;
            TextMeshProUGUI t;
            if (old != null) { go = old.gameObject; t = go.GetComponentInChildren<TextMeshProUGUI>(true); }
            else
            {
                go = new GameObject(BadgeName, typeof(RectTransform));
                go.layer = icon.gameObject.layer;
                RectTransform rt = (RectTransform)go.transform;
                rt.SetParent(icon, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-1f, -1f);
                Image bg = go.AddComponent<Image>();
                bg.color = new Color(0.06f, 0.08f, 0.12f, 0.75f);
                bg.raycastTarget = false;

                GameObject tg = new GameObject("Text", typeof(RectTransform));
                tg.layer = go.layer;
                RectTransform tr = (RectTransform)tg.transform;
                tr.SetParent(rt, false);
                tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
                tr.offsetMin = tr.offsetMax = Vector2.zero;
                t = tg.AddComponent<TextMeshProUGUI>();
                if (fontFrom != null) t.font = fontFrom.font;
                t.richText = true;
                t.raycastTarget = false;
                t.enableWordWrapping = false;
                t.alignment = TextAlignmentOptions.Center;
                go.AddComponent<StorageBadge>();
            }
            float size = n > 1 ? 9f : 11f;
            ((RectTransform)go.transform).sizeDelta = new Vector2(size * 1.25f * n + 3f, size * 1.35f);
            if (t != null) { t.fontSize = size; t.text = text; }
            StorageBadge sb = go.GetComponent<StorageBadge>();
            if (sb != null) sb.cancel = cancel;
            go.SetActive(true);
            go.transform.SetAsLastSibling();
        }
    }

    // Hides the badge while the cell shows its cancel cross in the same corner (a building being built).
    internal class StorageBadge : MonoBehaviour
    {
        internal GameObject cancel;
        private Graphic[] parts;

        private void LateUpdate()
        {
            if (parts == null) parts = GetComponentsInChildren<Graphic>(true);
            bool show = cancel == null || !cancel.activeInHierarchy;
            if (parts.Length > 0 && parts[0].enabled != show)
                foreach (Graphic g in parts) g.enabled = show;
        }
    }

    // The tooltip row: build lists, the location's facility grid, research links and the info window.
    [HarmonyPatch(typeof(FacilityBaseDescriptor), "GetFacilityStats")]
    internal static class StorageTooltipPatch
    {
        private static bool failed;

        private static void Postfix(FacilityBaseDescriptor __instance, Game.Company company, Facility facility,
            List<ValueTuple<string, string>> __result)
        {
            if (__result == null || failed) return;
            try
            {
                for (int i = 0; i < __result.Count; i++) if (__result[i].Item1 == StorageUi.Label) return;   // a module's override calls the base
                Game.Company c = company;
                if (c == null) { Manager.GameManager gm = Manager.GameManager.Instance; c = gm == null ? null : gm.Player; }
                string suffix = "";
                double[] cap;
                FacilityBaseDescriptor inst = StorageUi.Installs(__instance);
                if (facility != null && facility.facilityDescriptor == __instance && facility.Quantity > 0)
                {
                    long n = facility.Quantity;
                    cap = StorageUi.Of(__instance, c, n);
                    if (n > 1) suffix = " for " + n;
                    if (facility.BuildProgress < 1f) suffix += " once built";
                    else if (!facility.ValidCanAddFacility) suffix += " where it can work (none here)";
                }
                else if (inst != null)
                {
                    cap = StorageUi.Of(inst, c, 1);
                    suffix = " once installed";
                }
                else cap = StorageUi.Of(__instance, c, 1);
                string amounts = StorageUi.Amounts(cap);
                if (amounts.Length == 0) return;
                __result.Add(new ValueTuple<string, string>(StorageUi.Label, amounts + suffix));
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Storage row in facility tooltips failed (switched off): " + e);
            }
        }
    }

    // The badge on the location's facility grid (a cell is reused: set or hide it each time).
    [HarmonyPatch(typeof(Game.UI.Windows.Elements.ObjectInfoElements.UIRowFacility), "SetRowFacilityData")]
    internal static class StorageBadgeGridPatch
    {
        private static bool failed;

        private static void Postfix(MonoBehaviour __instance, Facility _facility,
            Game.UI.Windows.Elements.IconWithProgressBar ___iconWithProgressBar, TMP_Text ___textCount, Button ___buttonCancel)
        {
            if (failed) return;
            try
            {
                RectTransform icon = ___iconWithProgressBar != null ? ___iconWithProgressBar.transform as RectTransform : __instance.transform as RectTransform;
                StorageUi.SetBadge(icon, ___textCount, _facility == null ? null : _facility.facilityDescriptor,
                    ___buttonCancel == null ? null : ___buttonCancel.gameObject);
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Storage badge on the facility grid failed (switched off): " + e);
            }
        }
    }

    // The badge in the build list.
    [HarmonyPatch(typeof(Game.UI.Windows.Elements.ChoseFacilityElements.UIRowFacility), "SetData")]
    internal static class StorageBadgeBuildListPatch
    {
        private static bool failed;

        private static void Postfix(Image ___image, TMP_Text ___textName, FacilityBaseDescriptor ___facilityDescriptor)
        {
            if (failed) return;
            try
            {
                StorageUi.SetBadge(___image == null ? null : ___image.transform as RectTransform, ___textName, ___facilityDescriptor, null);
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Storage badge in the build list failed (switched off): " + e);
            }
        }
    }

    // Resources: the storage class in every resource tooltip (the location's grid, deposits, resource links). The
    // user wants only the class there (2026-12-15); the numbers per location are in the storage bars.
    internal static class ResourceTooltip
    {
        // "Storage: <drop> Fluids", or null for a resource in no class.
        internal static string ClassLine(ResourceDefinition rd)
        {
            int k = Storage.ClassOf(rd);
            if (k < 0) return null;
            return "<color=#A0A8B0>Storage:</color> " + StorageUi.Icon(k) + " <color=white>" + Storage.ClassNames[k] + "</color>";
        }
    }

    [HarmonyPatch(typeof(ResourceDefinition), "get_TooltipShort")]
    internal static class ResourceClassTooltipPatch
    {
        private static bool failed;

        private static void Postfix(ResourceDefinition __instance, ref string __result)
        {
            if (failed || __result == null) return;
            try
            {
                string line = ResourceTooltip.ClassLine(__instance);
                if (line == null) return;
                string body = __result.TrimEnd();
                __result = body + "\n" + line + __result.Substring(body.Length);
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Storage class in resource tooltips failed (switched off): " + e);
            }
        }
    }
}
