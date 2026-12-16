// Storage bars in the location window's "Resources" header: fluids, bulk, goods, crew and energy, each an icon and a thin
// bar (how full that class is here). Hovering a bar opens a panel with the numbers and every source of that
// capacity, each with its own thin bar for its share.
//
//   Fluids, bulk, goods: stored / (stored + room). Room counts the class's own buildings and ship tanks, plus the
//   any-class storage (racks, station storage, ship holds) that the other classes' overflow leaves free
//   (Storage.Room). Sources: buildings (a stack per row), parked ships; then the shared any-class storage.
//   Crew: people living here / housing, as the game counts them (ObjectInfoData.GetPopulationHabitats: people
//   aboard parked ships are not counted, housing is each enabled habitat's places x the company's housing bonus x
//   its power share). Sources: the habitats.
//   Energy: charge in the batteries / their capacity, as the game counts them (ObjectInfoData.EnergyInBattery and
//   EnergyMaxCapacityBattery: every EnergyStorage facility and EnergyStorageModule, capacity x enabled). Always teal:
//   a full battery is not a problem. Sources: the batteries; the panel also gives production and demand.
//
// The bars show for the company the limit applies to (the player's, with [General] PlayerOnly) and refresh twice a
// second. The panel is built with plain UI images, not the game's tooltip, which is text only. C# 5 (see build.ps1).

using System;
using System.Collections.Generic;
using System.Reflection;
using Data.ScriptableObject;
using Game.ObjectInfoDataScripts;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RealisticStorage
{
    internal static class StorageBarsUi
    {
        internal const string BoxName = "RealisticStorageBars";
        internal static readonly Color Back = new Color(1f, 1f, 1f, 0.13f);
        internal static readonly Color Ok = new Color(0.20f, 0.68f, 0.62f, 1f);       // the game's teal
        internal static readonly Color High = new Color(0.95f, 0.70f, 0.22f, 1f);
        internal static readonly Color Full = new Color(1f, 0.38f, 0.25f, 1f);
        internal static readonly Color SharedColor = new Color(0.45f, 0.62f, 0.85f, 1f);
        internal static readonly string[] Names = { "Fluids", "Bulk", "Goods", "Crew", "Energy" };
        internal const int CrewKind = 3, EnergyKind = 4, Count = 5;

        internal static Color FillColor(int kind, double f)
        {
            if (kind == EnergyKind) return Ok;   // a full battery is good
            return f >= 0.95 ? Full : f >= 0.8 ? High : Ok;
        }

        internal static Image NewImage(string name, Transform parent, Color color, bool raycast)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            Image im = go.AddComponent<Image>();
            im.color = color;
            im.raycastTarget = raycast;
            return im;
        }

        internal static TextMeshProUGUI NewText(string name, Transform parent, TMP_FontAsset font, float size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.fontSize = size;
            t.richText = true;
            t.raycastTarget = false;
            t.color = Color.white;
            return t;
        }

        // Places a rect at (x, y) from the parent's top-left corner, w x h.
        internal static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        // A thin bar: background and a fill from the left over fraction f.
        internal static Image Bar(Transform parent, float x, float y, float w, float h, double f, Color color)
        {
            Image back = NewImage("Bar", parent, Back, false);
            Place(back.rectTransform, x, y, w, h);
            Image fill = NewImage("Fill", back.transform, color, false);
            SetFill(fill, f);
            return fill;
        }

        internal static void SetFill(Image fill, double f)
        {
            RectTransform rt = fill.rectTransform;
            float v = (float)Math.Max(0.0, Math.Min(1.0, double.IsNaN(f) ? 0.0 : f));
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(v, 1f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        // ---------------------------------------------------------------- numbers

        internal class Source
        {
            internal string Name;
            internal double Amount;
        }

        internal class Info
        {
            internal int Kind;
            internal double Used, Total, Room, Excess, Own, Shared, Production, Demand;
            internal List<Source> Sources = new List<Source>();
            internal List<Source> SharedSources = new List<Source>();
            internal double Fraction { get { return Total > 0 ? Used / Total : (Used > 0 ? 1.0 : 0.0); } }
        }

        private static MethodInfo population;

        internal static Info Compute(ObjectInfoData d, int kind)
        {
            Info info = new Info { Kind = kind };
            Game.Company c = d.company;
            if (kind == CrewKind) return Crew(d, c, info);
            if (kind == EnergyKind) return Energy(d, info);
            double[] cap = Storage.Capacity(d), stock = Storage.Stock(d);
            info.Used = stock[kind];
            info.Room = Storage.Room(cap, stock, kind);
            info.Total = info.Used + info.Room;
            info.Excess = Storage.Excess(cap, stock);
            // own: the class's buildings, ship tanks and rocket tanks, and the class holds of ships (each up to its total payload)
            info.Own = cap[kind] + cap[Storage.ShipSlot(kind)];
            info.Shared = cap[Storage.Any];
            Dictionary<string, Source> own = new Dictionary<string, Source>(), shared = new Dictionary<string, Source>();
            if (d.ListFacility != null)
                foreach (Facility f in d.ListFacility)
                {
                    if (f == null || f.facilityDescriptor == null || f.Quantity <= 0 || !f.ValidCanAddFacility) continue;
                    double[] a = StorageUi.Of(f.facilityDescriptor, c, f.Quantity);
                    string name = Display(f.facilityDescriptor.Name, f.facilityDescriptor.ID);
                    Add(own, name, a[kind], f.Quantity);
                    Add(shared, name, a[Storage.Any], f.Quantity);
                }
            if (d.ListSpaceCrafts != null)
                foreach (CustomUpdate.Spacecraft s in d.ListSpaceCrafts)
                {
                    if (!Storage.Parked(s)) continue;
                    double[] a = new double[Storage.Len];
                    Storage.AddShip(a, s, c);
                    string name = Display(s.spacecraftType == null ? null : s.spacecraftType.Name, "ship");
                    Add(own, name + (kind == Storage.Fluids ? " (tanks)" : ""), a[kind], 1);
                    Add(own, name + " (hold)", a[Storage.ShipSlot(kind)], 1);
                    Add(shared, name + " (hold)", a[Storage.Any], 1);
                }
            List<CustomUpdate.LaunchVehicle> rockets = Storage.Rockets(d);
            if (rockets != null)
                foreach (CustomUpdate.LaunchVehicle lv in rockets)
                {
                    double[] a = new double[Storage.Len];
                    Storage.AddRocket(a, lv, c);
                    Add(own, Display(lv.launchVehicleType == null ? null : lv.launchVehicleType.Name, "rocket") + " (tanks)", a[kind], 1);
                }
            info.Sources = Sorted(own);
            info.SharedSources = Sorted(shared);
            return info;
        }

        private static Info Crew(ObjectInfoData d, Game.Company c, Info info)
        {
            if (population == null) population = AccessTools.Method(typeof(ObjectInfoData), "GetPopulationHabitats");
            ValueTuple<long, long> ph = (ValueTuple<long, long>)population.Invoke(d, null);
            info.Used = Math.Max(0, ph.Item1);
            info.Total = Math.Max(0, ph.Item2);
            info.Room = Math.Max(0, info.Total - info.Used);
            info.Excess = Math.Max(0, info.Used - info.Total);
            Dictionary<string, Source> homes = new Dictionary<string, Source>();
            if (d.ListFacility != null)
                foreach (Facility f in d.ListFacility)
                {
                    FacilityBaseDescriptor fd = f == null ? null : f.facilityDescriptor;
                    if (fd == null || fd.specialAbilityFacilityNew != ESpecialAbilityFacilityNew.CrewCapacity || f.Enabled <= 0) continue;
                    double bonus = 1.0;
                    try { if (c != null && c.BonusController != null) bonus = c.BonusController.GetBonus((ScriptableObjectScripts.EBonus)26, fd, null); }
                    catch { }
                    double places = fd.specialAbilityParameter * bonus * f.Enabled * f.SinglePowerProductionMultiplier;
                    Add(homes, Display(fd.Name, fd.ID), places, f.Enabled);
                }
            info.Sources = Sorted(homes);
            return info;
        }

        // The batteries, as the game sums them (ObjectInfoData.EnergyInBattery / EnergyMaxCapacityBattery).
        private static Info Energy(ObjectInfoData d, Info info)
        {
            info.Used = Math.Max(0.0, d.EnergyInBattery);
            info.Total = Math.Max(0.0, d.EnergyMaxCapacityBattery);
            info.Room = Math.Max(0.0, info.Total - info.Used);
            info.Production = d.EnergyProduction;
            info.Demand = d.EnergyConsumptionMax;
            Dictionary<string, Source> batteries = new Dictionary<string, Source>();
            if (d.ListFacility != null)
                foreach (Facility f in d.ListFacility)
                {
                    if (f == null || f.facilityDescriptor == null) continue;
                    double capacity;
                    EnergyStorage es = f as EnergyStorage;
                    EnergyStorageModule em = f as EnergyStorageModule;
                    if (es != null) capacity = es.EnergyMaxCapacity;
                    else if (em != null) capacity = em.EnergyMaxCapacity;
                    else continue;
                    Add(batteries, Display(f.facilityDescriptor.Name, f.facilityDescriptor.ID), capacity, f.Enabled);
                }
            info.Sources = Sorted(batteries);
            return info;
        }

        private static string Display(string name, string id)
        {
            return string.IsNullOrEmpty(name) ? (id ?? "?") : name;
        }

        private static void Add(Dictionary<string, Source> to, string name, double amount, long count)
        {
            if (!(amount >= 0.5)) return;
            string key = count > 1 ? name + " ×" + count : name;
            Source s;
            if (!to.TryGetValue(key, out s)) { s = new Source { Name = key }; to[key] = s; }
            s.Amount += amount;
        }

        private static List<Source> Sorted(Dictionary<string, Source> d)
        {
            List<Source> l = new List<Source>(d.Values);
            l.Sort((a, b) => b.Amount.CompareTo(a.Amount));
            return l;
        }

        internal static string Unit(int kind) { return kind == CrewKind ? "" : " t"; }

        // Energy in the game's own format (UI.EnergyFormat, short form), as its energy tooltip writes it.
        internal static string Num(int kind, double v)
        {
            if (kind == EnergyKind)
                return Extensions.MyExtensions.ToPostfixString(v, Language.LEManager.Get("UI.EnergyFormat", null), false, false, 0, "{0}");
            return Storage.F0(v) + Unit(kind);
        }

        internal static string Icon(int kind)
        {
            if (kind < CrewKind) return StorageUi.Icon(kind);
            int i = kind - CrewKind;
            if (resourceIcons[i] == null)
            {
                Manager.AllScriptableObjectManager so = SerializedMonoBehaviourSingleton<Manager.AllScriptableObjectManager>.Instance;
                AllResourceDefinitions all = so == null ? null : so.AllResourceDefinitions;
                ScriptableObjectScripts.ResourceDefinition rd = all == null ? null : kind == CrewKind ? all.Human : all.Energy;
                if (rd == null) return "";
                resourceIcons[i] = rd.IconString;
            }
            return resourceIcons[i];
        }
        private static readonly string[] resourceIcons = new string[2];   // crew, energy
    }

    // The four bars in the header; refreshes twice a second.
    internal class StorageBars : MonoBehaviour
    {
        internal Game.UI.Windows.Elements.ObjectInfoElements.UIResorcesList list;
        internal RectTransform header;
        internal TMP_FontAsset font;
        private RectTransform content;
        private readonly Image[] fills = new Image[StorageBarsUi.Count];
        private readonly TextMeshProUGUI[] icons = new TextMeshProUGUI[StorageBarsUi.Count];
        private readonly RectTransform[] slots = new RectTransform[StorageBarsUi.Count];
        private float next;
        internal int hovered = -1;
        private static FieldInfo dataField;
        private static bool failed;

        internal ObjectInfoData Data()
        {
            if (dataField == null) dataField = AccessTools.Field(typeof(Game.UI.Windows.Elements.ObjectInfoElements.UIResorcesList), "objectInfoDataCurrent");
            return list == null || dataField == null ? null : dataField.GetValue(list) as ObjectInfoData;
        }

        private void Build()
        {
            content = (RectTransform)new GameObject("Content", typeof(RectTransform)).transform;
            content.gameObject.layer = gameObject.layer;
            content.SetParent(transform, false);
            content.anchorMin = Vector2.zero; content.anchorMax = Vector2.one;
            content.offsetMin = content.offsetMax = Vector2.zero;
            for (int k = 0; k < StorageBarsUi.Count; k++)
            {
                Image hit = StorageBarsUi.NewImage(StorageBarsUi.Names[k], content, new Color(0f, 0f, 0f, 0f), true);
                slots[k] = hit.rectTransform;
                StorageBarSlot slot = hit.gameObject.AddComponent<StorageBarSlot>();
                slot.bars = this; slot.kind = k;
                icons[k] = StorageBarsUi.NewText("Icon", hit.transform, font, 12f);
                icons[k].alignment = TextAlignmentOptions.Center;
                icons[k].enableWordWrapping = false;
                fills[k] = StorageBarsUi.Bar(hit.transform, 0, 0, 10, 4, 0, StorageBarsUi.Ok);
            }
        }

        // Between the header's title and its buttons on the right.
        private void Fit()
        {
            RectTransform me = (RectTransform)transform;
            Rect hr = header.rect;
            float left = hr.xMin, right = hr.xMax;
            Vector3[] c = new Vector3[4];
            foreach (TMP_Text t in header.GetComponentsInChildren<TMP_Text>(false))
            {
                if (t.transform.IsChildOf(transform) || string.IsNullOrEmpty(t.text)) continue;
                t.rectTransform.GetWorldCorners(c);
                float x = header.InverseTransformPoint(c[0]).x;
                float end = t.alignment == TextAlignmentOptions.Right || t.alignment == TextAlignmentOptions.MidlineRight
                    ? header.InverseTransformPoint(c[2]).x : x + t.preferredWidth;
                if (x < hr.center.x && end < hr.center.x) left = Math.Max(left, end);   // the title, not a stretched text on the right
            }
            foreach (Button b in header.GetComponentsInChildren<Button>(false))
            {
                if (b.transform.IsChildOf(transform)) continue;
                ((RectTransform)b.transform).GetWorldCorners(c);
                float x = header.InverseTransformPoint(c[0]).x;
                if (x > hr.center.x) right = Math.Min(right, x);
            }
            left += 14f; right -= 10f;
            me.anchorMin = me.anchorMax = new Vector2(0f, 0.5f);
            me.pivot = new Vector2(0f, 0.5f);
            me.anchoredPosition = new Vector2(left - hr.xMin, 0f);
            float w = Math.Max(0f, right - left), h = Math.Min(20f, hr.height);
            me.sizeDelta = new Vector2(w, h);
            float slotW = w / StorageBarsUi.Count, gap = 10f, iconW = 14f;
            for (int k = 0; k < StorageBarsUi.Count; k++)
            {
                StorageBarsUi.Place(slots[k], k * slotW, 0, slotW - gap, h);
                StorageBarsUi.Place(icons[k].rectTransform, 0, 0, iconW, h);
                StorageBarsUi.Place((RectTransform)fills[k].transform.parent, iconW + 3f, h / 2f - 2f, Math.Max(4f, slotW - gap - iconW - 3f), 4f);
            }
        }

        private void LateUpdate()
        {
            if (failed || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            try
            {
                if (content == null) Build();
                ObjectInfoData d = Data();
                bool show = d != null && Storage.ForCompany(d);
                if (content.gameObject.activeSelf != show) content.gameObject.SetActive(show);
                if (!show) { StorageBarsTip.Hide(this); return; }
                Fit();
                for (int k = 0; k < StorageBarsUi.Count; k++)
                {
                    StorageBarsUi.Info info = StorageBarsUi.Compute(d, k);
                    icons[k].text = StorageBarsUi.Icon(k);
                    StorageBarsUi.SetFill(fills[k], info.Fraction);
                    fills[k].color = StorageBarsUi.FillColor(k, info.Fraction);
                    if (hovered == k) StorageBarsTip.Show(this, k, slots[k], info);
                }
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Storage bars failed (switched off): " + e);
                gameObject.SetActive(false);
            }
        }

        internal void Hover(int k, bool on)
        {
            if (on) { hovered = k; next = 0f; }   // refresh (and open the panel) on the next frame
            else if (hovered == k) { hovered = -1; StorageBarsTip.Hide(this); }
        }

        private void OnDisable() { hovered = -1; StorageBarsTip.Hide(this); }
    }

    internal class StorageBarSlot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal StorageBars bars;
        internal int kind;
        public void OnPointerEnter(PointerEventData e) { if (bars != null) bars.Hover(kind, true); }
        public void OnPointerExit(PointerEventData e) { if (bars != null) bars.Hover(kind, false); }
    }

    // The hover panel: numbers, then each source with its own thin bar (its share of the total).
    internal static class StorageBarsTip
    {
        private static RectTransform panel;
        private static StorageBars owner;
        private const float Width = 310f, Pad = 8f, MaxRows = 14;

        internal static void Hide(StorageBars from)
        {
            if (panel != null && (from == null || owner == from)) panel.gameObject.SetActive(false);
        }

        internal static void Show(StorageBars bars, int kind, RectTransform slot, StorageBarsUi.Info info)
        {
            Canvas canvas = slot.GetComponentInParent<Canvas>();
            if (canvas == null) return;
            canvas = canvas.rootCanvas;
            if (panel == null || panel.parent != canvas.transform)
            {
                if (panel != null) UnityEngine.Object.Destroy(panel.gameObject);
                Image bg = StorageBarsUi.NewImage("RealisticStorageBarsTip", canvas.transform, new Color(0.04f, 0.05f, 0.07f, 0.97f), false);
                panel = bg.rectTransform;
                // Parts of the window sit on canvases with their own sort order: draw the panel above all of them.
                Canvas own = bg.gameObject.AddComponent<Canvas>();
                own.overrideSorting = true;
                own.sortingOrder = 32000;
                own.sortingLayerID = canvas.sortingLayerID;
            }
            owner = bars;
            for (int i = panel.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(panel.GetChild(i).gameObject);
            panel.gameObject.SetActive(true);
            panel.SetAsLastSibling();

            float y = Pad, inner = Width - 2 * Pad;
            string name = StorageBarsUi.Names[kind];
            string head;
            if (kind == StorageBarsUi.CrewKind)
                head = StorageBarsUi.Icon(kind) + " <b>Crew</b>   <color=white>" + Storage.F0(info.Used) + "</color> living here, housing for <color=white>" +
                    Storage.F0(info.Total) + "</color>";
            else if (kind == StorageBarsUi.EnergyKind)
                head = StorageBarsUi.Icon(kind) + " <b>Energy</b>   <color=white>" + StorageBarsUi.Num(kind, info.Used) + " / " +
                    StorageBarsUi.Num(kind, info.Total) + "</color> in batteries";
            else
                head = StorageBarsUi.Icon(kind) + " <b>" + name + "</b>   <color=white>" + Storage.F0(info.Used) + " / " + Storage.F0(info.Total) +
                    " t</color> (room " + Storage.F0(info.Room) + " t)";
            y += Text(head, 13f, y, inner, bars.font);
            StorageBarsUi.Bar(panel, Pad, y + 2f, inner, 5f, info.Fraction, StorageBarsUi.FillColor(kind, info.Fraction));
            y += 11f;
            if (kind == StorageBarsUi.EnergyKind)
                y += Text("<color=#A0A8B0>Production</color> <color=white>" + StorageBarsUi.Num(kind, info.Production) +
                    "</color><color=#A0A8B0>, demand</color> <color=" + (info.Demand > info.Production ? "#FF9060" : "white") + ">" +
                    StorageBarsUi.Num(kind, info.Demand) + "</color>", 11f, y, inner, bars.font);
            if (kind == 3 && info.Excess > 0.5)
                y += Text("<color=#FF9060>" + Storage.F0(info.Excess) + " without housing</color>", 11f, y, inner, bars.font);
            else if (kind < 3 && info.Excess > 0.5)
                y += Text("<color=#FF9060>" + Storage.F0(info.Excess) + " t here have no storage (all classes)</color>", 11f, y, inner, bars.font);
            if (kind < 3 && !Storage.Active())
                y += Text("<color=#A0A8B0>The limit is not active yet (it starts a little after a save loads).</color>", 11f, y, inner, bars.font);

            double scale = kind >= StorageBarsUi.CrewKind ? info.Total : info.Own + info.Shared;
            if (kind == StorageBarsUi.CrewKind)
                y = Section("Housing", info.Total, info.Sources, scale, StorageBarsUi.Ok, y, inner, bars.font, kind);
            else if (kind == StorageBarsUi.EnergyKind)
                y = Section("Batteries", info.Total, info.Sources, scale, StorageBarsUi.Ok, y, inner, bars.font, kind);
            else
            {
                y = Section(name + " storage", info.Own, info.Sources, scale, StorageBarsUi.Ok, y, inner, bars.font, kind);
                y = Section("Shared (any class)", info.Shared, info.SharedSources, scale,
                    StorageBarsUi.SharedColor, y, inner, bars.font, kind);
            }
            if (info.Sources.Count == 0 && info.SharedSources.Count == 0)
                y += Text("<color=#A0A8B0>Nothing here stores " + (kind == StorageBarsUi.CrewKind ? "people" : name.ToLowerInvariant()) + ".</color>", 11f, y + 4f, inner, bars.font) + 4f;
            y += Pad;

            // Below the slot, kept on screen.
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0f, 1f);
            panel.sizeDelta = new Vector2(Width, y);
            Vector3[] c = new Vector3[4];
            slot.GetWorldCorners(c);
            panel.position = c[0];
            panel.anchoredPosition += new Vector2(0f, -4f);
            RectTransform cr = (RectTransform)canvas.transform;
            Vector2 half = cr.rect.size / 2f, p = panel.anchoredPosition;
            if (p.x + Width > half.x) p.x = half.x - Width;
            if (p.y - y < -half.y) p.y = -half.y + y;
            panel.anchoredPosition = p;
        }

        private static float Section(string title, double total, List<StorageBarsUi.Source> rows, double scale, Color color,
            float y, float inner, TMP_FontAsset font, int kind)
        {
            if (rows.Count == 0) return y;
            y += 6f;
            y += Text("<color=#A0A8B0>" + title + "</color><pos=78%><color=#A0A8B0>" + StorageBarsUi.Num(kind, total) + "</color>", 11f, y, inner, font);
            int shown = 0;
            foreach (StorageBarsUi.Source s in rows)
            {
                if (shown >= MaxRows) { y += Text("<color=#A0A8B0>... " + (rows.Count - shown) + " more</color>", 10f, y, inner, font); break; }
                y += Text(s.Name + "<pos=78%><color=white>" + StorageBarsUi.Num(kind, s.Amount) + "</color>", 11f, y, inner, font);
                StorageBarsUi.Bar(panel, Pad, y + 1f, inner, 3f, scale > 0 ? s.Amount / scale : 0, color);
                y += 6f;
                shown++;
            }
            return y;
        }

        private static float Text(string text, float size, float y, float inner, TMP_FontAsset font)
        {
            TextMeshProUGUI t = StorageBarsUi.NewText("Text", panel, font, size);
            t.enableWordWrapping = true;
            t.alignment = TextAlignmentOptions.TopLeft;
            t.text = text;
            float h = t.GetPreferredValues(text, inner, 0f).y;
            StorageBarsUi.Place(t.rectTransform, Pad, y, inner, h);
            return h;
        }
    }

    // Puts the bars into the "Resources" header of the location window when it shows a location.
    [HarmonyPatch(typeof(Game.UI.Windows.Windows.ObjectInfoWindow), "SetData", new Type[] { typeof(ObjectInfoData), typeof(bool) })]
    internal static class StorageBarsPatch
    {
        private static bool failed;
        private static FieldInfo listField, headerField;

        private static void Postfix(object __instance)
        {
            if (failed) return;
            try
            {
                if (listField == null)
                {
                    listField = AccessTools.Field(typeof(Game.UI.Windows.Windows.ObjectInfoWindow), "resourcesList");
                    headerField = AccessTools.Field(typeof(Game.UI.Windows.Elements.ObjectInfoElements.UIResorcesList), "headerResources");
                }
                Game.UI.Windows.Elements.ObjectInfoElements.UIResorcesList list =
                    listField.GetValue(__instance) as Game.UI.Windows.Elements.ObjectInfoElements.UIResorcesList;
                RectTransform header = list == null ? null : headerField.GetValue(list) as RectTransform;
                if (header == null || header.Find(StorageBarsUi.BoxName) != null) return;
                GameObject go = new GameObject(StorageBarsUi.BoxName, typeof(RectTransform));
                go.layer = header.gameObject.layer;
                go.transform.SetParent(header, false);
                LayoutElement le = go.AddComponent<LayoutElement>();
                le.ignoreLayout = true;
                StorageBars bars = go.AddComponent<StorageBars>();
                bars.list = list;
                bars.header = header;
                TMP_Text label = header.GetComponentInChildren<TMP_Text>(true);
                bars.font = label == null ? null : label.font;
                Plugin.Log.LogInfo("Storage bars added to the location window's Resources header.");
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Storage bars could not be added (switched off): " + e);
            }
        }
    }
}
