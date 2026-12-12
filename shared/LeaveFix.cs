// Keeps the exits of try/catch blocks on their original target in the game methods this plugin patches.
//
// HarmonyX rebuilds a patched method instruction by instruction (ILManipulator.WriteTo). It does not write a
// "leave" that stands at the edge of an exception block (the instruction carries a block marker, or the next
// one does), because its emitter adds a leave of its own when a block begins or ends. That generated leave
// always goes to the instruction right after the whole block. The compiler's leave often goes elsewhere:
// "return" and "continue" inside a try, or a foreach that is followed by "not found" handling. A patched
// method, even one with only a prefix, then runs code the original skipped. ObjectInfoData
// .AddResourcesAndModules ran "flight cancelled: give the module back" after every delivery this way, which
// duplicated each delivered module.
//
// The fix is a transpiler that runs last: a no-op is put after each such leave, and an end-of-block marker
// sitting on the leave moves to a second no-op. The leave is then an ordinary instruction and is written with
// its own target; the generated one lands behind it, where nothing reaches it.
//
// Apply() adds this transpiler to every method the plugin's Harmony instance has patched that contains
// exception handling. This one file (BepInEx\shared\LeaveFix.cs) is compiled into every plugin that needs it
// (each plugin's build.ps1 lists it), so each plugin still works alone. Several plugins applying it to the same
// method is harmless: once a leave is followed by a no-op it no longer stands at a block edge. C# 5.

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;

namespace SolarExpanseShared
{
    internal static class LeaveFix
    {
        internal static void Apply(Harmony harmony, ManualLogSource log)
        {
            int methods = 0;
            List<string> failed = new List<string>();
            MethodInfo transpiler = AccessTools.Method(typeof(LeaveFix), "Transpiler");
            List<MethodBase> patched = new List<MethodBase>(harmony.GetPatchedMethods());
            foreach (MethodBase m in patched)
            {
                try
                {
                    if (m == null) continue;
                    MethodBody body = m.GetMethodBody();
                    if (body == null || body.ExceptionHandlingClauses == null || body.ExceptionHandlingClauses.Count == 0) continue;
                    harmony.Patch(m, null, null, new HarmonyMethod(transpiler) { priority = Priority.Last });
                    methods++;
                }
                catch (Exception e)
                {
                    failed.Add((m.DeclaringType != null ? m.DeclaringType.Name + "." : "") + m.Name + " (" + e.Message + ")");
                }
            }
            log.LogInfo("Leave fix: " + methods + " patched method(s) with try/catch keep their original exits (" +
                Rewritten + " exit(s) rewritten).");
            if (failed.Count > 0) log.LogError("Leave fix failed for: " + string.Join("; ", failed.ToArray()));
        }

        internal static int Rewritten;

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> code = new List<CodeInstruction>(instructions);
            for (int i = 0; i < code.Count; i++)
            {
                CodeInstruction cur = code[i];
                if (cur.opcode != OpCodes.Leave && cur.opcode != OpCodes.Leave_S) continue;
                bool own = cur.blocks.Count > 0;
                bool next = i + 1 < code.Count && code[i + 1].blocks.Count > 0;
                if (!own && !next) continue;
                if (own)
                {
                    // Only an end-of-block marker can move behind the leave; anything else is left alone.
                    bool onlyEnds = true;
                    foreach (ExceptionBlock b in cur.blocks)
                        if (b.blockType != ExceptionBlockType.EndExceptionBlock) onlyEnds = false;
                    if (!onlyEnds) continue;
                }
                code.Insert(i + 1, new CodeInstruction(OpCodes.Nop));
                if (own)
                {
                    CodeInstruction carrier = new CodeInstruction(OpCodes.Nop);
                    carrier.blocks.AddRange(cur.blocks);
                    cur.blocks.Clear();
                    code.Insert(i + 2, carrier);
                }
                Rewritten++;
            }
            return code;
        }
    }
}
