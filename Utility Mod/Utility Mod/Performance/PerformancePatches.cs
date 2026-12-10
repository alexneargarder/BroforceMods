using System.Collections.Generic;
using HarmonyLib;

namespace Utility_Mod.Performance
{
    public static class PerformancePatches
    {
        internal static bool InEffect()
        {
            return Main.enabled && Main.settings.improvePerformance;
        }

        internal static IEnumerable<CodeInstruction> Unchanged( IEnumerable<CodeInstruction> instructions, string patch, string anchor )
        {
            Main.mod.Logger.Warning( $"{patch}: Could not find {anchor}" );
            return instructions;
        }
    }
}
