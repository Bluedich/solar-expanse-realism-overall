// Debug Agency: a sixth, player-only company for testing, with every research finished and $100B.
// See README.md ("Debug Agency") for what it is and what it starts with.
//
// The game has no data-driven way to add a company (Teddit's new_companies is documented but not in its DLL),
// so the plugin builds one out of an existing company, the donor (NASA):
//
//   1. Definition   a runtime copy of the donor's CompanyDefinition with the ID "DebugAgency" and its own logo.
//   2. Menu         one more entry on the new-game company screen (CorporationSelectUI), selectable for every
//                   start date.
//   3. Scene        the game scene only holds the five companies and the World Government. When the game being
//                   started or loaded is a Debug Agency game, the donor's company object is cloned before
//                   GameManager.Awake runs. In every other game the company does not exist, so normal saves
//                   never contain it.
//   4. Start save   a new game is a pre-built save with one entry per company. A copy of the donor's entry is
//                   added for the Debug Agency: no ships, rockets or missions, all research, the start money.
//   5. Saves        a save names its player company as "CompanyDefinition/DebugAgency"; the game's resolver
//                   only knows its own assets, so that reference is resolved here.
//   6. Names        the texts the game looks up for a company.
//
// Its base on Earth comes from the Realistic Rockets Teddit mod (facility_placements.yaml,
// starting_resources.yaml), which addresses companies by ID. Without it the agency starts with the donor's
// start-save entry minus its ships, rockets and missions.
//
// C# 5 (see build.ps1).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Game;
using HarmonyLib;
using Manager;
using ScriptableObjectScripts;

namespace SolarDebugAgency
{
    // Aliases live inside the namespace so that they win over any same-named type in the game's global namespace.
    using UObject = UnityEngine.Object;
    using GameObject = UnityEngine.GameObject;
    using Transform = UnityEngine.Transform;
    using RectTransform = UnityEngine.RectTransform;
    using Component = UnityEngine.Component;
    using MonoBehaviour = UnityEngine.MonoBehaviour;
    using Resources = UnityEngine.Resources;
    using HideFlags = UnityEngine.HideFlags;
    using Sprite = UnityEngine.Sprite;
    using Texture2D = UnityEngine.Texture2D;
    using Color32 = UnityEngine.Color32;
    using Image = UnityEngine.UI.Image;
    using Toggle = UnityEngine.UI.Toggle;
    using LayoutGroup = UnityEngine.UI.LayoutGroup;

    internal static class DebugAgency
    {
        internal const string Id = "DebugAgency";
        internal const string DisplayName = "Debug Agency";
        internal const string Reference = "CompanyDefinition/" + Id;   // how a save names the definition

        private static CompanyDefinition def;
        private static string donorId;
        private static Sprite logo;
        private static Dictionary<string, string> texts;

        private static FieldInfo F(Type t, string name) { return AccessTools.Field(t, name); }

        // ---------------------------------------------------------------- definition

        // The Debug Agency's CompanyDefinition, created on first use. Null if no company exists to copy.
        internal static CompanyDefinition Definition()
        {
            if (def != null) return def;
            string want = (Plugin.DebugDonor.Value ?? "").Trim();
            CompanyDefinition donor = null, fallback = null;
            foreach (UObject o in Resources.FindObjectsOfTypeAll(typeof(CompanyDefinition)))
            {
                CompanyDefinition d = o as CompanyDefinition;
                if (d == null || string.IsNullOrEmpty(d.ID) || d.ID == Id || d.IsWorldGovernment) continue;
                if (string.Equals(d.ID, want, StringComparison.OrdinalIgnoreCase)) donor = d;
                if (fallback == null || string.CompareOrdinal(d.ID, fallback.ID) < 0) fallback = d;
            }
            if (donor == null) donor = fallback;
            if (donor == null)
            {
                Plugin.Log.LogError("Debug Agency: no company definition found to copy; it is not available.");
                return null;
            }

            CompanyDefinition d2 = UObject.Instantiate(donor);
            d2.name = "id_company_" + Id;
            d2.hideFlags = HideFlags.HideAndDontSave;   // survives scene changes and asset unloading
            Type idType = typeof(Data.ScriptableObject.MyIDScriptableObject);
            F(idType, "id").SetValue(d2, Id);
            FieldInfo fTranslate = F(idType, "toTranslate");
            if (fTranslate != null) fTranslate.SetValue(d2, null);
            FieldInfo fMenu = F(typeof(CompanyDefinition), "onInMenu");
            if (fMenu != null) fMenu.SetValue(d2, false);
            Sprite s = Logo();
            if (s != null)
                foreach (string name in new[] { "logoImage", "logoImageLarge" })
                {
                    FieldInfo f = F(typeof(CompanyDefinition), name);
                    if (f != null) f.SetValue(d2, s);
                }
            donorId = donor.ID;
            def = d2;
            Plugin.Log.LogInfo("Debug Agency: company definition created (copied from " + donorId + ").");
            return def;
        }

        // A round hazard-striped badge, so the agency cannot be mistaken for a real one.
        private static Sprite Logo()
        {
            if (logo != null) return logo;
            try
            {
                const int n = 256;
                Texture2D tex = new Texture2D(n, n, UnityEngine.TextureFormat.RGBA32, false);
                tex.name = "debug_agency_round";
                tex.hideFlags = HideFlags.HideAndDontSave;
                Color32[] px = new Color32[n * n];
                float c = (n - 1) / 2f, r = n / 2f - 2f;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = x - c, dy = y - c;
                        float d = (float)Math.Sqrt(dx * dx + dy * dy);
                        float alpha = Math.Max(0f, Math.Min(1f, r - d + 0.5f));
                        bool dark = d > r - 12f || ((x + y) / 36) % 2 == 1;
                        byte a = (byte)(alpha * 255f);
                        px[y * n + x] = dark ? new Color32(28, 28, 28, a) : new Color32(255, 196, 0, a);
                    }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                logo = Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), new UnityEngine.Vector2(0.5f, 0.5f), 100f);
                logo.name = "debug_agency_round";
                logo.hideFlags = HideFlags.HideAndDontSave;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Debug Agency: could not draw its logo, it keeps the donor's: " + e.Message);
            }
            return logo;
        }

        internal static string Money(double v)
        {
            string[] unit = { "", "K", "M", "B", "T" };
            int i = 0;
            double a = Math.Abs(v);
            while (a >= 1000d && i < unit.Length - 1) { a /= 1000d; i++; }
            return (v < 0 ? "-$" : "$") + a.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + unit[i];
        }

        // ---------------------------------------------------------------- texts

        internal static bool Text(string key, out string value)
        {
            if (texts == null)
            {
                string info = "Game.UI.CustomizationScreen.CorporationInfo." + Id + ".";
                Dictionary<string, string> t = new Dictionary<string, string>(StringComparer.Ordinal);
                t["TranslationName." + Id] = DisplayName;
                t["id_company_" + Id] = DisplayName;
                t[Id] = DisplayName;
                t[info + "Name"] = DisplayName;
                t[info + "Description"] =
                    "A test agency added by the Debug Agency mod. It is not part of the realism rules: " +
                    "use it to try things out without playing through the research tree first.";
                t[info + "TraitsList"] =
                    "- Every research finished\n" +
                    "- Starts with " + Money(Plugin.DebugStartMoney.Value) + "\n" +
                    "- A standard base on Earth, with a launch pad";
                texts = t;
            }
            return texts.TryGetValue(key, out value);
        }

        // ---------------------------------------------------------------- new-game menu

        // Called before CorporationSelectUI.Awake wires up its toggles.
        internal static void AddToMenu(MonoBehaviour ui)
        {
            if (!Plugin.DebugEnabled.Value) return;
            FieldInfo fItems = F(ui.GetType(), "corporationItems");
            IList items = fItems != null ? fItems.GetValue(ui) as IList : null;
            if (items == null || items.Count == 0 || items[items.Count - 1] == null)
            {
                Plugin.Log.LogWarning("Debug Agency: the company list of the new-game screen was not found; not added.");
                return;
            }
            object last = items[items.Count - 1];
            Type itemType = last.GetType();
            FieldInfo fDef = F(itemType, "companyDefinition"), fToggle = F(itemType, "toggle"), fKey = F(itemType, "translationId");
            if (fDef == null || fToggle == null || fKey == null)
            {
                Plugin.Log.LogWarning("Debug Agency: the new-game company entries changed shape; not added.");
                return;
            }
            CompanyDefinition mine = Definition();
            if (mine == null) return;
            foreach (object it in items)
                if (it != null && ReferenceEquals(fDef.GetValue(it), mine)) return;

            Toggle lastToggle = fToggle.GetValue(last) as Toggle;
            CompanyDefinition lastDef = fDef.GetValue(last) as CompanyDefinition;
            if (lastToggle == null)
            {
                Plugin.Log.LogWarning("Debug Agency: the last company entry has no toggle to copy; not added.");
                return;
            }
            Toggle prevToggle = items.Count > 1 && items[items.Count - 2] != null ? fToggle.GetValue(items[items.Count - 2]) as Toggle : null;

            // An entry is either the toggle itself or a small group around it: copy up to, not including, the
            // object that holds all the entries.
            Transform root = EntryRoot(lastToggle.transform, prevToggle != null ? prevToggle.transform : null);
            GameObject go = UObject.Instantiate(root.gameObject, root.parent);
            go.name = "Corporation_" + Id;
            Toggle toggle = go.GetComponentInChildren<Toggle>(true);
            if (toggle == null)
            {
                UObject.Destroy(go);
                Plugin.Log.LogWarning("Debug Agency: the copied company entry has no toggle; not added.");
                return;
            }
            toggle.SetIsOnWithoutNotify(false);

            string placed = Place(go.transform as RectTransform, root as RectTransform,
                prevToggle != null ? EntryRoot(prevToggle.transform, lastToggle.transform) as RectTransform : null);
            string dressed = Dress(go, toggle, lastDef);

            object item = Activator.CreateInstance(itemType, true);
            fDef.SetValue(item, mine);
            fToggle.SetValue(item, toggle);
            fKey.SetValue(item, Id);
            items.Add(item);

            int epochs = AllowEveryEpoch(mine);
            Plugin.Log.LogInfo("Debug Agency: added to the new-game screen as entry " + items.Count + " (" + placed + "; " + dressed +
                "; selectable for " + epochs + " start dates).");
        }

        // The highest ancestor of a that does not contain b.
        private static Transform EntryRoot(Transform a, Transform b)
        {
            if (b == null) return a;
            Transform root = a;
            while (root.parent != null && !b.IsChildOf(root.parent)) root = root.parent;
            return root;
        }

        private static string Place(RectTransform mine, RectTransform last, RectTransform prev)
        {
            if (mine == null || last == null) return "position left to the game";
            if (last.parent != null && last.parent.GetComponent<LayoutGroup>() != null) return "placed by the screen's layout group";
            if (prev == null || prev.parent != last.parent) return "no layout group and no second entry to measure: it sits on top of the last entry";
            UnityEngine.Vector2 step = last.anchoredPosition - prev.anchoredPosition;
            mine.anchoredPosition = last.anchoredPosition + step;
            return "no layout group: placed one step (" + step.x.ToString("0") + ", " + step.y.ToString("0") + ") after the last entry";
        }

        // Swaps the copied entry's company logo for ours and renames any label.
        private static string Dress(GameObject go, Toggle toggle, CompanyDefinition source)
        {
            Sprite mine = Logo();
            string how = "logo unchanged";
            if (mine != null)
            {
                Image[] images = go.GetComponentsInChildren<Image>(true);
                int replaced = 0;
                foreach (Image im in images)
                    if (im != null && im.sprite != null && IsLogoOf(im.sprite, source)) { im.sprite = mine; replaced++; }
                if (replaced > 0) how = replaced + " logo image(s) replaced";
                else
                {
                    // No image shows the source company's logo sprite: take the largest image that is not part
                    // of the toggle's own graphics, else the toggle's background.
                    Image best = null;
                    float bestArea = -1f;
                    foreach (Image im in images)
                    {
                        if (im == null || im.sprite == null || ReferenceEquals(im, toggle.graphic) || ReferenceEquals(im, toggle.targetGraphic)) continue;
                        UnityEngine.Vector2 size = im.rectTransform.rect.size;
                        if (size.x * size.y <= 0f) size = im.rectTransform.sizeDelta;
                        float area = Math.Abs(size.x * size.y);
                        if (area > bestArea) { bestArea = area; best = im; }
                    }
                    if (best == null) best = toggle.targetGraphic as Image;
                    if (best != null) { best.sprite = mine; how = "logo guessed: image '" + best.name + "' replaced"; }
                }
            }
            int labels = 0;
            foreach (Component c in go.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                bool isText = false;
                for (Type b = c.GetType(); b != null; b = b.BaseType)
                    if (b.Name == "TMP_Text" || b.FullName == "UnityEngine.UI.Text") { isText = true; break; }
                if (!isText) continue;
                PropertyInfo p = c.GetType().GetProperty("text", BindingFlags.Public | BindingFlags.Instance);
                if (p != null && p.CanWrite) { p.SetValue(c, DisplayName, null); labels++; }
            }
            return how + (labels > 0 ? ", " + labels + " label(s) renamed" : "");
        }

        private static bool IsLogoOf(Sprite s, CompanyDefinition source)
        {
            if (source == null) return false;
            if (ReferenceEquals(s, source.LogoImage) || ReferenceEquals(s, source.LogoImageLarge)) return true;
            return !string.IsNullOrEmpty(source.ID) && s.name != null &&
                s.name.IndexOf(source.ID, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // A start date can only be picked if it lists the chosen company.
        private static int AllowEveryEpoch(CompanyDefinition mine)
        {
            int n = 0;
            Type t = typeof(ScriptableObjectScripts.StartGameConfiguration.StartGameEpoch);
            FieldInfo f = F(t, "possiblePlayerCompanies");
            if (f == null) return 0;
            foreach (UObject o in Resources.FindObjectsOfTypeAll(t))
            {
                if (o == null) continue;
                HashSet<CompanyDefinition> set = f.GetValue(o) as HashSet<CompanyDefinition>;
                if (set == null) { set = new HashSet<CompanyDefinition>(); f.SetValue(o, set); }
                set.Add(mine);
                n++;
            }
            return n;
        }

        // ---------------------------------------------------------------- game scene

        // Called before GameManager.Awake. Adds the company object when this game's player is the Debug Agency.
        internal static void AddToScene(GameManager gm)
        {
            if (def == null) return;   // not picked on the menu and not named by a loaded save
            FieldInfo fStatic = F(typeof(GameManager), "StaticStartGameConfig");
            object cfg = fStatic != null ? fStatic.GetValue(null) : null;
            FieldInfo fChosen = cfg != null ? F(cfg.GetType(), "Company") : null;
            CompanyDefinition chosen = fChosen != null ? fChosen.GetValue(cfg) as CompanyDefinition : null;
            if (!ReferenceEquals(chosen, def)) return;

            FieldInfo fCompanies = F(typeof(GameManager), "companies");
            List<Game.Company> companies = fCompanies != null ? fCompanies.GetValue(gm) as List<Game.Company> : null;
            if (companies == null) { Plugin.Log.LogError("Debug Agency: GameManager.companies not found."); return; }

            Game.Company donor = null, fallback = null;
            foreach (Game.Company c in companies)
            {
                if (c == null || c.Definition == null) continue;
                if (ReferenceEquals(c.Definition, def)) return;
                if (c.Definition.IsWorldGovernment) continue;
                if (c.ID == donorId) donor = c;
                if (fallback == null) fallback = c;
            }
            if (donor == null) donor = fallback;
            if (donor == null) { Plugin.Log.LogError("Debug Agency: this scene has no company to copy."); return; }

            // Copied under an inactive holder so that nothing in the copy wakes up before it has its own definition.
            GameObject holder = new GameObject("DebugAgencyHolder");
            holder.SetActive(false);
            try
            {
                GameObject go = UObject.Instantiate(donor.gameObject, holder.transform);
                go.name = Id;
                Game.Company mine = go.GetComponent<Game.Company>();
                if (mine == null) throw new InvalidOperationException("the copy has no Company component");
                F(typeof(Game.Company), "companyDefinition").SetValue(mine, def);
                foreach (string name in new[] { "researchManager", "moneyController", "bonusController" })
                {
                    FieldInfo f = F(typeof(Game.Company), name);
                    Component part = f != null ? f.GetValue(mine) as Component : null;
                    if (part != null && !part.transform.IsChildOf(go.transform))
                        throw new InvalidOperationException(name + " lives outside the company object, so the copy would share the donor's");
                }

                Transform parent = donor.transform.parent;
                go.transform.SetParent(parent, false);
                if (parent == null) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, donor.gameObject.scene);
                if (!go.activeSelf) go.SetActive(true);
                companies.Add(mine);
                Plugin.Log.LogInfo("Debug Agency: company created in the scene (copied from " + donor.ID + "); " + companies.Count + " companies.");
            }
            catch (Exception e)
            {
                // Without the company the game cannot find its player. Fall back to the donor.
                fChosen.SetValue(cfg, donor.Definition);
                Plugin.Log.LogError("Debug Agency: could not create the company, this game runs as " + donor.ID + " instead: " + e);
            }
            finally
            {
                UObject.Destroy(holder);
            }
        }

        // ---------------------------------------------------------------- start save

        // Called last among the start-save edits of a new game, so the other rules (starting tech, MoneyScale)
        // have already run and do not touch this entry.
        internal static void AddToStartSave(GameManager gm, SaveGameData data)
        {
            if (def == null || gm == null || data == null || data.companyDataSave == null) return;
            bool inGame = false;
            foreach (Game.Company c in gm.Companies)
                if (c != null && ReferenceEquals(c.Definition, def)) { inGame = true; break; }
            if (!inGame) return;
            foreach (CompanyDataSave c in data.companyDataSave)
                if (c != null && c.companyID != null && c.companyID.id == Id) return;

            // A deep copy of the start save, to take the donor's entry from.
            SaveGameData copy = BaseSaveGameData<SaveGameData>.Deserialize(data.Serialize(false), false);
            CompanyDataSave mine = null, fallback = null;
            if (copy != null && copy.companyDataSave != null)
                foreach (CompanyDataSave c in copy.companyDataSave)
                {
                    string id = c != null && c.companyID != null ? c.companyID.id : null;
                    if (string.IsNullOrEmpty(id) || id.IndexOf("WorldGovernment", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (id == donorId) mine = c;
                    if (fallback == null) fallback = c;
                }
            if (mine == null) mine = fallback;
            if (mine == null)
            {
                Plugin.Log.LogError("Debug Agency: the start save has no company entry to copy. It starts with nothing.");
                return;
            }
            string from = mine.companyID.id;
            CompanyIDSave idSave = new CompanyIDSave();
            idSave.id = Id;
            mine.companyID = idSave;

            // The donor's ships, rockets and missions stay the donor's.
            foreach (string list in new[] { "launchVehicles", "spacecrafts", "listMission", "listMissionCyclical", "missionPresets" })
                Clear(mine, list);
            mine.money = Plugin.DebugStartMoney.Value;
            mine.totalProfit = 0d;

            ResearchDataToSave research = mine.researchDataToSave;
            if (research == null) { research = new ResearchDataToSave(); mine.researchDataToSave = research; }
            if (research.completeResearch == null) research.completeResearch = new List<ResearchDefinitionSave>();
            foreach (string slot in new[] { "slot1", "slot2", "slot3", "queueRD" })
            {
                FieldInfo f = F(typeof(ResearchDataToSave), slot);
                if (f != null) f.SetValue(research, null);
            }
            Clear(research, "startNotFinish");

            int had = research.completeResearch.Count;
            List<string> added = ResearchGrant.GiveAll(mine, Id, Plugin.DebugHiddenResearch.Value);
            DropFinishedCandidates(research);

            data.companyDataSave.Add(mine);
            Plugin.Log.LogInfo("Debug Agency: added to the new game (entry copied from " + from + "). Research: " +
                research.completeResearch.Count + " finished (" + had + " from " + from + ", " + added.Count + " given). Money: " +
                Money(mine.money) + ".");
        }

        private static void Clear(object owner, string field)
        {
            FieldInfo f = F(owner.GetType(), field);
            IList list = f != null ? f.GetValue(owner) as IList : null;
            if (list != null) list.Clear();
        }

        // The donor's "what to research next" lists would offer research that is now finished.
        private static void DropFinishedCandidates(ResearchDataToSave research)
        {
            try
            {
                HashSet<string> done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (ResearchDefinitionSave s in research.completeResearch) if (s != null && s.id != null) done.Add(s.id);
                FieldInfo fAll = F(typeof(ResearchDataToSave), "dictionaryCandidateResearchList");
                IEnumerable all = fAll != null ? fAll.GetValue(research) as IEnumerable : null;
                if (all == null) return;
                foreach (object entry in all)
                {
                    if (entry == null) continue;
                    FieldInfo fList = F(entry.GetType(), "listValue");
                    List<ResearchDefinitionSave> list = fList != null ? fList.GetValue(entry) as List<ResearchDefinitionSave> : null;
                    if (list != null)
                        list.RemoveAll(delegate (ResearchDefinitionSave s) { return s == null || s.id == null || done.Contains(s.id); });
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Debug Agency: could not tidy the research suggestions: " + e.Message);
            }
        }
    }

    [HarmonyPatch]
    internal static class DebugAgencyMenuPatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(AccessTools.TypeByName("CorporationSelectUI"), "Awake");
        }

        // Must never throw: that would leave the new-game screen without its company toggles wired up.
        private static void Prefix(MonoBehaviour __instance)
        {
            try { DebugAgency.AddToMenu(__instance); }
            catch (Exception e) { Plugin.Log.LogError("Debug Agency: adding it to the new-game screen failed: " + e); }
        }
    }

    [HarmonyPatch(typeof(GameManager), "Awake")]
    internal static class DebugAgencyScenePatch
    {
        private static void Prefix(GameManager __instance)
        {
            try { DebugAgency.AddToScene(__instance); }
            catch (Exception e) { Plugin.Log.LogError("Debug Agency: creating the company failed: " + e); }
        }
    }

    [HarmonyPatch(typeof(GameManager), "EndGameToStartLoadFromFileAndModifySaveGameData")]
    internal static class DebugAgencyStartSavePatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Prefix(GameManager __instance, SaveGameData saveGameData)
        {
            try { DebugAgency.AddToStartSave(__instance, saveGameData); }
            catch (Exception e) { Plugin.Log.LogError("Debug Agency: adding it to the start save failed: " + e); }
        }
    }

    // Saves store the player's company as "CompanyDefinition/<id>" and look it up among the game's own assets.
    [HarmonyPatch]
    internal static class DebugAgencyReferencePatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(AccessTools.TypeByName("Manager.ScriptableObjectStringReferenceResolver"), "TryResolveReference");
        }

        private static bool Prefix(string id, ref object value, ref bool __result)
        {
            if (id != DebugAgency.Reference) return true;
            CompanyDefinition d = null;
            try { d = DebugAgency.Definition(); }
            catch (Exception e) { Plugin.Log.LogError("Debug Agency: could not create its definition for a save: " + e); }
            if (d == null) return true;
            value = d;
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(Language.LEManager), "GetLocString")]
    internal static class DebugAgencyTextPatch
    {
        private static bool Prefix(string key, ref string result, ref bool __result)
        {
            string text;
            if (key == null || !DebugAgency.Text(key, out text)) return true;
            result = text;
            __result = true;
            return false;
        }
    }
}
