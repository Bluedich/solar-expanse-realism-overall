// Spacecraft Stats Dump - TEMPORARY diagnostic plugin for Solar Expanse (BepInEx 5).
//
// Writes every SpacecraftType (top-level fields + hull base fields + engine/tank/etc. components)
// and every SpaceComponent to BepInEx\SpacecraftStats.txt once the game has loaded them.
// It changes nothing in the game. Delete the SpacecraftStatsDump folder when done.
//
// Uses reflection only, so it does not depend on private fields being accessible.
// Written for C# 5 (.NET Framework csc.exe).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace SpacecraftStatsDump
{
    [BepInPlugin("local.solarexpanse.spacecraftstatsdump", "Spacecraft Stats Dump", "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        private static bool done;
        private static float nextCheck;
        private static BepInEx.Logging.ManualLogSource Log;

        // This game never ticks BepInEx plugin objects, so piggyback on the game's ObjectInfoManager.Update.
        private void Awake()
        {
            Log = Logger;
            Harmony h = new Harmony("local.solarexpanse.spacecraftstatsdump");
            h.Patch(AccessTools.Method(AccessTools.TypeByName("Manager.ObjectInfoManager"), "Update"),
                postfix: new HarmonyMethod(typeof(Plugin), "Tick"));
            Log.LogInfo("Waiting for spacecraft data (load a game).");
        }

        private static void Tick() { Poll(); }

        private static readonly string[] SkipFieldNames =
        {
            "DescriptionString", "TitleString", "LoreString", "FluffString", "FluffEndString", "text",
            "threeDViewPrefab", "rocketBackGround", "sprite", "toTranslate"
        };

        private static void Poll()
        {
            if (done || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 3f;
            try
            {
                Type scType = FindType("Data.ScriptableObject.SpacecraftType");
                Type compType = FindType("Game.ObjectInfoDataScripts.SpaceComponent");
                if (scType == null || compType == null) return;

                UnityEngine.Object[] ships = Resources.FindObjectsOfTypeAll(scType);
                UnityEngine.Object[] comps = Resources.FindObjectsOfTypeAll(compType);
                if (ships.Length < 20) return; // not loaded yet

                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# Spacecraft Stats Dump  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                sb.AppendLine("# " + ships.Length + " spacecraft types, " + comps.Length + " space components");
                sb.AppendLine();
                sb.AppendLine("################ SPACECRAFT ################");
                Array.Sort(ships, CompareById);
                foreach (UnityEngine.Object ship in ships)
                {
                    sb.AppendLine("=== " + IdOf(ship));
                    DumpFields(sb, ship, "  ", 3);
                    sb.AppendLine();
                }
                sb.AppendLine("################ SPACE COMPONENTS ################");
                Array.Sort(comps, CompareById);
                foreach (UnityEngine.Object comp in comps)
                {
                    sb.AppendLine("=== " + IdOf(comp));
                    DumpFields(sb, comp, "  ", 1);
                    sb.AppendLine();
                }

                string path = Path.Combine(Paths.BepInExRootPath, "SpacecraftStats.txt");
                File.WriteAllText(path, sb.ToString());
                Log.LogInfo("Wrote " + ships.Length + " spacecraft and " + comps.Length + " components to " + path);
                done = true;
            }
            catch (Exception e)
            {
                Log.LogError("Dump failed: " + e);
                done = true;
            }
        }

        private static int CompareById(UnityEngine.Object a, UnityEngine.Object b)
        {
            return string.CompareOrdinal(IdOf(a), IdOf(b));
        }

        private static Type FindType(string fullName)
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType(fullName, false);
                if (t != null) return t;
            }
            return null;
        }

        private static string IdOf(object o)
        {
            if (o == null) return "null";
            try
            {
                PropertyInfo p = o.GetType().GetProperty("ID", BindingFlags.Public | BindingFlags.Instance);
                if (p != null)
                {
                    object v = p.GetValue(o, null);
                    if (v != null) return v.ToString();
                }
            }
            catch { }
            UnityEngine.Object uo = o as UnityEngine.Object;
            return uo != null ? uo.name : o.ToString();
        }

        private static IEnumerable<FieldInfo> AllFields(Type t)
        {
            List<Type> chain = new List<Type>();
            while (t != null && t != typeof(object) && t != typeof(UnityEngine.Object) &&
                   t != typeof(ScriptableObject) && t != typeof(MonoBehaviour) &&
                   !t.FullName.StartsWith("Sirenix.", StringComparison.Ordinal))
            {
                chain.Insert(0, t);
                t = t.BaseType;
            }
            foreach (Type c in chain)
                foreach (FieldInfo f in c.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    yield return f;
        }

        private static bool Skip(FieldInfo f)
        {
            string n = f.Name;
            if (n.IndexOf("cache", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("cash", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.StartsWith("<", StringComparison.Ordinal)) return true;
            foreach (string s in SkipFieldNames) if (n == s) return true;
            if (typeof(Delegate).IsAssignableFrom(f.FieldType)) return true;
            return false;
        }

        private static void DumpFields(StringBuilder sb, object obj, string indent, int depth)
        {
            foreach (FieldInfo f in AllFields(obj.GetType()))
            {
                if (Skip(f)) continue;
                object v;
                try { v = f.GetValue(obj); }
                catch { continue; }
                sb.Append(indent).Append(f.Name).Append(": ");
                Describe(sb, v, indent, depth);
                sb.AppendLine();
            }
        }

        private static void Describe(StringBuilder sb, object v, string indent, int depth)
        {
            if (v == null) { sb.Append("null"); return; }
            Type t = v.GetType();
            if (v is float) { sb.Append(((float)v).ToString("R", CultureInfo.InvariantCulture)); return; }
            if (v is double) { sb.Append(((double)v).ToString("R", CultureInfo.InvariantCulture)); return; }
            if (t.IsPrimitive || t.IsEnum || v is string) { sb.Append(v.ToString()); return; }
            if (v is UnityEngine.Object) { sb.Append("<").Append(IdOf(v)).Append(">"); return; }
            if (depth <= 0) { sb.Append("{").Append(t.Name).Append("}"); return; }

            IDictionary dict = v as IDictionary;
            if (dict != null)
            {
                sb.Append("{");
                bool first = true;
                foreach (DictionaryEntry e in dict)
                {
                    if (!first) sb.Append(", ");
                    first = false;
                    Describe(sb, e.Key, indent, 0);
                    sb.Append(": ");
                    Describe(sb, e.Value, indent, 0);
                }
                sb.Append("}");
                return;
            }
            IEnumerable list = v as IEnumerable;
            if (list != null)
            {
                sb.Append("[");
                foreach (object item in list)
                {
                    sb.AppendLine();
                    sb.Append(indent).Append("  - ");
                    Describe(sb, item, indent + "    ", depth - 1);
                }
                sb.Append(" ]");
                return;
            }
            // nested struct/class (Hull, SpaceComponentCount, ResourcePrice, ...)
            sb.Append("{").Append(t.Name).Append("}");
            sb.AppendLine();
            StringBuilder inner = new StringBuilder();
            DumpFields(inner, v, indent + "    ", depth - 1);
            sb.Append(inner.ToString().TrimEnd('\r', '\n'));
        }
    }
}
