using HarmonyLib;
using UnityEngine;

namespace Utility_Mod.Performance
{
    public static class PlayPatches
    {
        [HarmonyPatch( typeof( RPCController ), "CreateReplayRPC" )]
        private static class RPCController_CreateReplayRPC_Patch
        {
            private static bool Prefix()
            {
                return !PerformancePatches.InEffect();
            }
        }

        [HarmonyPatch( typeof( RPCController ), "CreateReplayRPC2" )]
        private static class RPCController_CreateReplayRPC2_Patch
        {
            private static bool Prefix()
            {
                return !PerformancePatches.InEffect();
            }
        }

        [HarmonyPatch( typeof( TestVanDammeAnim ), "InputBits", MethodType.Getter )]
        private static class TestVanDammeAnim_get_InputBits_Patch
        {
            private static bool Prefix( ref short __result, bool ___up, bool ___down, bool ___left, bool ___right, bool ___fire, bool ___buttonJump, bool ___highFive,
                bool ___special, bool ___dashing, bool ___holdingHighFive, bool ___releasingHighFive )
            {
                if ( !PerformancePatches.InEffect() )
                {
                    return true;
                }

                int bits = 0;
                if ( ___up )
                {
                    bits |= 1;
                }
                if ( ___down )
                {
                    bits |= 1 << 1;
                }
                if ( ___left )
                {
                    bits |= 1 << 2;
                }
                if ( ___right )
                {
                    bits |= 1 << 3;
                }
                if ( ___fire )
                {
                    bits |= 1 << 4;
                }
                if ( ___buttonJump )
                {
                    bits |= 1 << 5;
                }
                if ( ___highFive )
                {
                    bits |= 1 << 6;
                }
                if ( ___special )
                {
                    bits |= 1 << 7;
                }
                if ( ___dashing )
                {
                    bits |= 1 << 8;
                }
                if ( ___holdingHighFive )
                {
                    bits |= 1 << 9;
                }
                if ( ___releasingHighFive )
                {
                    bits |= 1 << 10;
                }
                __result = (short)bits;
                return false;
            }
        }

        [HarmonyPatch( typeof( TestVanDammeAnim ), "InputBits", MethodType.Setter )]
        private static class TestVanDammeAnim_set_InputBits_Patch
        {
            private static bool Prefix( short value, ref bool ___up, ref bool ___down, ref bool ___left, ref bool ___right, ref bool ___fire, ref bool ___buttonJump,
                ref bool ___highFive, ref bool ___special, ref bool ___dashing, ref bool ___holdingHighFive, ref bool ___releasingHighFive )
            {
                if ( !PerformancePatches.InEffect() )
                {
                    return true;
                }

                ___up = ( value & 1 ) != 0;
                ___down = ( value & ( 1 << 1 ) ) != 0;
                ___left = ( value & ( 1 << 2 ) ) != 0;
                ___right = ( value & ( 1 << 3 ) ) != 0;
                ___fire = ( value & ( 1 << 4 ) ) != 0;
                ___buttonJump = ( value & ( 1 << 5 ) ) != 0;
                ___highFive = ( value & ( 1 << 6 ) ) != 0;
                ___special = ( value & ( 1 << 7 ) ) != 0;
                ___dashing = ( value & ( 1 << 8 ) ) != 0;
                ___holdingHighFive = ( value & ( 1 << 9 ) ) != 0;
                ___releasingHighFive = ( value & ( 1 << 10 ) ) != 0;
                return false;
            }
        }

        [HarmonyPatch( typeof( Map ), "InsideWall" )]
        private static class Map_InsideWall_Patch
        {
            private static bool Prefix( float x, float y, float size, bool strictlyGround, ref bool __result )
            {
                if ( !PerformancePatches.InEffect() )
                {
                    return true;
                }

                __result = Physics.CheckSphere( new Vector3( x, y, 0f ), size / 2f, strictlyGround ? Map.groundLayerStrict : Map.groundLayer );
                return false;
            }
        }

        [HarmonyPatch( typeof( Plume ), "Death" )]
        private static class Plume_Death_Patch
        {
            private static void Prefix( ParticleSystem ___particles )
            {
                if ( PerformancePatches.InEffect() && ___particles != null )
                {
                    ___particles.Stop( true, ParticleSystemStopBehavior.StopEmitting );
                }
            }
        }
    }
}
