using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace Randomizer_Mod
{
    internal static class BossCamera
    {
        private static readonly HashSet<MonoBehaviour> holding = new HashSet<MonoBehaviour>();

        public static bool PullDisabled( Component boss )
        {
            return Main.enabled && Main.settings.disableBossCameraPull && RandomizedUnit.IsRandomized( boss );
        }

        public static void SetControlled( bool value, MonoBehaviour boss )
        {
            if ( !PullDisabled( boss ) )
            {
                SortOfFollow.ControlledByTriggerAction = value;
                holding.RemoveWhere( held => held == null );
                holding.Add( boss );
            }
        }

        public static void Snap( float time, float zoom, MonoBehaviour boss )
        {
            if ( !PullDisabled( boss ) )
            {
                SortOfFollow.ForceSlowSnapBack( time, zoom );
            }
        }

        public static bool MayRelease( MonoBehaviour boss )
        {
            return holding.Remove( boss ) || !PullDisabled( boss );
        }

        public static void Release( float time, MonoBehaviour boss )
        {
            if ( MayRelease( boss ) )
            {
                SortOfFollow.ReturnToNormal( time );
            }
        }

        public static IEnumerable<CodeInstruction> RouteCameraCalls( IEnumerable<CodeInstruction> instructions )
        {
            MethodInfo setControlled = AccessTools.PropertySetter( typeof( SortOfFollow ), "ControlledByTriggerAction" );
            MethodInfo snap = AccessTools.Method( typeof( SortOfFollow ), "ForceSlowSnapBack", new[] { typeof( float ), typeof( float ) } );
            MethodInfo release = AccessTools.Method( typeof( SortOfFollow ), "ReturnToNormal" );
            if ( setControlled == null || snap == null || release == null )
            {
                return instructions;
            }

            List<CodeInstruction> codes = new List<CodeInstruction>();
            foreach ( CodeInstruction code in instructions )
            {
                string route = code.Calls( setControlled ) ? nameof( SetControlled ) : code.Calls( snap ) ? nameof( Snap ) : code.Calls( release ) ? nameof( Release ) : null;
                if ( route != null )
                {
                    codes.Add( new CodeInstruction( OpCodes.Ldarg_0 ).MoveLabelsFrom( code ) );
                    code.operand = AccessTools.Method( typeof( BossCamera ), route );
                }
                codes.Add( code );
            }
            return codes;
        }
    }

    // Fixes camera locking onto satan after he dies
    [HarmonyPatch( typeof( SatanMiniboss ), "ForceCameraToFollow" )]
    internal static class SatanMiniboss_ForceCameraToFollow_Patch
    {
        public static bool Prefix( SatanMiniboss __instance )
        {
            if ( !Main.enabled )
            {
                return true;
            }

            return false;
        }
    }

    [HarmonyPatch( typeof( DolphLundrenSoldier ), "Gib" )]
    internal static class DolphLundrenSoldier_Gib_Patch
    {
        public static IEnumerable<CodeInstruction> Transpiler( IEnumerable<CodeInstruction> instructions )
        {
            return BossCamera.RouteCameraCalls( instructions );
        }
    }

    [HarmonyPatch( typeof( DolphLundrenSoldier ), "Update" )]
    internal static class DolphLundrenSoldier_Update_Patch
    {
        public static IEnumerable<CodeInstruction> Transpiler( IEnumerable<CodeInstruction> instructions )
        {
            return BossCamera.RouteCameraCalls( instructions );
        }
    }

    [HarmonyPatch( typeof( DolphLundrenSoldier ), "SetSlowMotion" )]
    internal static class DolphLundrenSoldier_SetSlowMotion_Patch
    {
        public static IEnumerable<CodeInstruction> Transpiler( IEnumerable<CodeInstruction> instructions )
        {
            return BossCamera.RouteCameraCalls( instructions );
        }
    }

    [HarmonyPatch( typeof( DolphLundrenSoldier ), "SetRegularMotion" )]
    internal static class DolphLundrenSoldier_SetRegularMotion_Patch
    {
        public static IEnumerable<CodeInstruction> Transpiler( IEnumerable<CodeInstruction> instructions )
        {
            return BossCamera.RouteCameraCalls( instructions );
        }
    }

    [HarmonyPatch( typeof( GoliathMech ), "Update" )]
    internal static class GoliathMech_Update_Patch
    {
        public static IEnumerable<CodeInstruction> Transpiler( IEnumerable<CodeInstruction> instructions )
        {
            return BossCamera.RouteCameraCalls( instructions );
        }
    }

    [HarmonyPatch( typeof( MinibossEndCheck ), "Update" )]
    internal static class MinibossEndCheck_Update_Patch
    {
        public static IEnumerable<CodeInstruction> Transpiler( IEnumerable<CodeInstruction> instructions )
        {
            return BossCamera.RouteCameraCalls( instructions );
        }
    }

    [HarmonyPatch( typeof( HeroController ), "TryFollow" )]
    internal static class HeroController_TryFollow_Patch
    {
        public static bool Prefix( Transform trans )
        {
            Component boss = trans.GetComponent<DolphLundrenSoldier>();
            if ( boss == null )
            {
                boss = trans.GetComponentInParent<AlienGiantBossSandworm>();
            }

            if ( !BossCamera.PullDisabled( boss ) )
            {
                return true;
            }

            HeroController.StopFollowing( trans );
            return false;
        }
    }
}
