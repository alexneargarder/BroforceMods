using HarmonyLib;

namespace Furibrosa
{
    internal class HarmonyPatches
    {
        [HarmonyPatch( typeof( TestVanDammeAnim ), "RunBlindStars" )]
        private static class TestVanDammeAnim_RunBlindStars_Patch
        {
            public static bool Prefix( Mook __instance )
            {
                if ( Furibrosa.grabbedUnits.Contains( __instance ) )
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
                if ( Furibrosa.grabbedUnits.Contains( __instance ) )
                {
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch( typeof( TestVanDammeAnim ), "IsOverFinish" )]
        private static class TestVanDammeAnim_IsOverFinish_Patch
        {
            public static bool Prefix( TestVanDammeAnim __instance, ref bool __result )
            {
                if ( Furibrosa.grabbedUnits.Contains( __instance ) )
                {
                    __result = false;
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
                if ( Furibrosa.grabbedUnits.Contains( __instance ) )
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
                if ( Furibrosa.grabbedUnits.Contains( __instance ) )
                {
                    __result = __instance.Y;
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch( typeof( TestVanDammeAnim ), "RunAvatarRunning" )]
        private static class TestVanDammeAnim_RunAvatarRunning_Patch
        {
            public static bool Prefix( TestVanDammeAnim __instance )
            {
                if ( Furibrosa.grabbedUnits.Contains( __instance ) )
                {
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch( typeof( Mook ), "IsOnGround" )]
        private static class Mook_IsOnGround_Patch
        {
            public static bool Prefix( Mook __instance, ref bool __result )
            {
                if ( Furibrosa.grabbedUnits.Contains( __instance ) )
                {
                    __result = true;
                    return false;
                }

                return true;
            }
        }
    }
}
