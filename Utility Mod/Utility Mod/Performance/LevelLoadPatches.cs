using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Utility_Mod.Performance
{
    public static class LevelLoadPatches
    {
        [HarmonyPatch( typeof( Map ), "Awake" )]
        public static class Map_Awake_Patch
        {
            public static void CollectUnlessImproving()
            {
                if ( !PerformancePatches.InEffect() )
                {
                    GC.Collect();
                }
            }

            private static IEnumerable<CodeInstruction> Transpiler( IEnumerable<CodeInstruction> instructions )
            {
                MethodInfo collectMethod = AccessTools.Method( typeof( GC ), "Collect", Type.EmptyTypes );
                CodeMatcher codeMatcher = new CodeMatcher( instructions );

                codeMatcher.MatchStartForward( new CodeMatch( i => i.Calls( collectMethod ) ) );
                if ( !codeMatcher.IsValid )
                {
                    return PerformancePatches.Unchanged( instructions, "Map_Awake_Patch", "the GC.Collect call" );
                }

                codeMatcher.SetOperandAndAdvance( AccessTools.Method( typeof( Map_Awake_Patch ), nameof( CollectUnlessImproving ) ) );
                return codeMatcher.InstructionEnumeration();
            }
        }
    }
}
