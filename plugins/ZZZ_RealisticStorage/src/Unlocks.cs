// Storage unlocks of research a company has already finished. The game applies a research's unlocks only when it
// completes, and on the first load after launch Teddit patches the research data (research.yaml: the orbital and
// station storage on Modular Microgravity Infrastructure) only after the companies have loaded. So for 90 s after
// every load, every 3 s, each company gets the unlocks of this mod's storage buildings (IDs with the prefixes below)
// that its completed research lists in the live data. With Realistic Techs installed, its research.yaml replaces
// these unlocks (medium and large storage behind its own research) and this reads that result; Techs grants the same
// unlocks itself, so the two agree. C# 5 (see build.ps1).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Game.CompanyScripts;
using HarmonyLib;
using ScriptableObjectScripts;

namespace RealisticStorage
{
    internal static class StorageUnlocks
    {
        private static readonly string[] Prefixes = { "build_storage_", "module_storage_", "module_station_storage_" };
        private const float Window = 90f, Every = 3f;
        private static float next;
        private static bool failed;
        private static FieldInfo fDict;

        // Called from Storage.Tick with the seconds since the save loaded (-1 while loading).
        internal static void Tick(float now, float sinceLoad)
        {
            if (failed || sinceLoad < 0f || sinceLoad > Window || now < next) return;
            next = now + Every;
            try
            {
                foreach (UnityEngine.Object o in UnityEngine.Resources.FindObjectsOfTypeAll(typeof(Game.Company)))
                    Grant(o as Game.Company);
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Storage unlocks failed (switched off): " + e);
            }
        }

        private static bool Ours(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            foreach (string p in Prefixes) if (id.StartsWith(p, StringComparison.Ordinal)) return true;
            return false;
        }

        private static void Grant(Game.Company c)
        {
            if (c == null || c.ID == null) return;
            if (fDict == null) fDict = AccessTools.Field(typeof(Game.Company), "dictionaryUnlockData");
            Dictionary<EActionUnlock, List<string>> dict = fDict == null ? null : fDict.GetValue(c) as Dictionary<EActionUnlock, List<string>>;
            if (dict == null) return;
            object rm = null;
            try { rm = c.ResearchManager; } catch { }
            FieldInfo fDone = rm == null ? null : AccessTools.Field(rm.GetType(), "completedResearch");
            IEnumerable done = fDone == null ? null : fDone.GetValue(rm) as IEnumerable;
            if (done == null) return;

            List<string> list;
            List<string> added = new List<string>();
            foreach (object o in done)
            {
                ResearchDefinition rd = o as ResearchDefinition;
                if (rd == null) continue;
                foreach (UnlockData u in UnlocksOf(rd))
                {
                    if (u.actionUnlock != EActionUnlock.UnlockFacility) continue;
                    foreach (string id in IdsOf(u))
                    {
                        if (!Ours(id)) continue;
                        if (!dict.TryGetValue(EActionUnlock.UnlockFacility, out list) || list == null)
                        {
                            list = new List<string>();
                            dict[EActionUnlock.UnlockFacility] = list;   // Company.IsUnlockFacility indexes this key directly
                        }
                        if (list.Contains(id)) continue;
                        list.Add(id);
                        added.Add(id + " (" + rd.ID + ")");
                    }
                }
            }
            if (added.Count > 0)
                Plugin.Log.LogInfo(c.ID + ": granted storage unlocks of completed research: " + string.Join(", ", added.ToArray()));
        }

        // The research's main unlock and its list.
        private static IEnumerable<UnlockData> UnlocksOf(ResearchDefinition rd)
        {
            UnlockData single = rd.UnlockData;
            if (single != null && single.actionUnlock != EActionUnlock.None) yield return single;
            UnlockData[] many = rd.UnlockDataList;
            if (many == null) yield break;
            foreach (UnlockData u in many)
                if (u != null && u.actionUnlock != EActionUnlock.None && !ReferenceEquals(u, single)) yield return u;
        }

        // The facility IDs an unlock names: parameter1 and its object list (Teddit-made unlocks may have null IDs).
        private static IEnumerable<string> IdsOf(UnlockData u)
        {
            if (!string.IsNullOrEmpty(u.parameter1)) yield return u.parameter1;
            List<string> ids = new List<string>();
            try
            {
                List<Data.ScriptableObject.MyIDScriptableObject> objs = u.MyIDScriptableObjectListToString;
                if (objs != null)
                    foreach (Data.ScriptableObject.MyIDScriptableObject o in objs)
                        if (o != null) ids.Add(o.ID);
            }
            catch { }
            foreach (string x in ids) if (!string.IsNullOrEmpty(x)) yield return x;
        }
    }
}
