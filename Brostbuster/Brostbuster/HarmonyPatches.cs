using HarmonyLib;
using UnityEngine;

namespace Brostbuster
{
    internal class HarmonyPatches
    {
        [HarmonyPatch( typeof( TestVanDammeAnim ), "RunBlindStars" )]
        private static class TestVanDammeAnim_RunBlindStars_Patch
        {
            public static bool Prefix( Mook __instance )
            {
                if ( GhostTrap.grabbedUnits.Count > 0 && GhostTrap.grabbedUnits.ContainsKey( __instance ) )
                {
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch( typeof( TestVanDammeAnim ), "EvaluateIsJumping" )]
        private static class TestVanDammeAnim_EvaluateIsJumping_Patch
        {
            public static bool Prefix( TestVanDammeAnim __instance )
            {
                if ( GhostTrap.grabbedUnits.Count > 0 && GhostTrap.grabbedUnits.ContainsKey( __instance ) )
                {
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch( typeof( Mook ), "Land" )]
        private static class Mook_Land_Patch
        {
            public static bool Prefix( Mook __instance )
            {
                if ( GhostTrap.grabbedUnits.Count > 0 && GhostTrap.grabbedUnits.ContainsKey( __instance ) )
                {
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch( typeof( Mook ), "GetGroundHeightGround" )]
        private static class Mook_GetGroundHeightGround_Patch
        {
            public static bool Prefix( Mook __instance, ref float __result )
            {
                if ( GhostTrap.grabbedUnits.Count > 0 && GhostTrap.grabbedUnits.TryGetValue( __instance, out FloatingObject unit ) )
                {
                    __result = unit.currentPosition.y;
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch( typeof( EffectsController ), "GetBloodColor" )]
        private static class EffectsController_GetBloodColor_Patch
        {
            public static void Postfix( ref BloodColor color, ref Color __result )
            {
                if ( color == BloodColor.Green && Slimer.overrideBloodColor > 0 )
                {
                    __result = Brostbuster.SlimerColor;
                }
            }
        }
    }
}
