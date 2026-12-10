using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BitCode;
using BitCode.AssetManagement;
using BitCode.AssetManagement.Loaders;
using HarmonyLib;
using UnityEngine;
using AssetResourceManager = BitCode.AssetManagement.ResourceManager;
using GameResourceManager = TFBGames.Systems.ResourceManager;
using LoadQueue = BitCode.AssetManagement.Loaders.ContentLoadQueueProcessor<BitCode.AssetManagement.Loaders.ContentLoadOperation>;

namespace Utility_Mod.Performance
{
    public static class StartupQueuePatches
    {
        static bool startLoadGuarded;
        static LoadQueue startupQueue;
        static readonly FieldInfo allowMultipleItemsField = AccessTools.Field( typeof( QueueProcessor<ContentLoadOperation> ), "<AllowMultipleItemsPerFrame>k__BackingField" );
        static readonly FieldInfo requestField = AccessTools.Field( typeof( BundleContentLoadOperation ), "request" );
        static readonly FieldInfo bundleField = AccessTools.Field( typeof( BundleContentLoadOperation ), "bundle" );
        static readonly FieldInfo assetNameField = AccessTools.Field( typeof( BundleContentLoadOperation ), "assetName" );

        static int IssueEarlyRequests( LoadQueue queue )
        {
            int inFlight = 0;
            for ( var node = queue.First; node != null && inFlight < 32; node = node.Next )
            {
                var op = node.Value as BundleContentLoadOperation;
                if ( op == null || !op.Async || op.DoingMultiLoad )
                {
                    continue;
                }

                if ( requestField.GetValue( op ) != null )
                {
                    inFlight++;
                    continue;
                }

                try
                {
                    var bundle = (AssetBundle)bundleField.GetValue( op );
                    requestField.SetValue( op, bundle.LoadAssetAsync( (string)assetNameField.GetValue( op ) ) );
                    inFlight++;
                }
                catch ( Exception )
                {
                }
            }

            return inFlight;
        }

        [HarmonyPatch( typeof( GameResourceManager ), "OnPreloadBundleComplete" )]
        static class ResourceManager_OnPreloadBundleComplete_Patch
        {
            static void Postfix( GameResourceManager __instance, List<string> ___persistentBundles, IAssetBundleManager ___bundleManager )
            {
                try
                {
                    if ( !startLoadGuarded || !PerformancePatches.InEffect() || startupQueue != null || __instance.AllPersistentAssetsLoaded )
                    {
                        return;
                    }

                    foreach ( string bundleName in ___persistentBundles )
                    {
                        if ( !___bundleManager.IsLoaded( bundleName ) )
                        {
                            return;
                        }
                    }

                    object loader = AccessTools.Field( typeof( AssetResourceManager ), "contentLoader" ).GetValue( __instance );
                    var queue = (LoadQueue)AccessTools.Field( loader.GetType(), "LoadQueue" ).GetValue( loader );
                    if ( IssueEarlyRequests( queue ) == 0 )
                    {
                        return;
                    }

                    startupQueue = queue;
                    allowMultipleItemsField.SetValue( queue, true );
                    if ( !queue.AllowMultipleItemsPerFrame )
                    {
                        Main.mod.Logger.Warning( "ResourceManager_OnPreloadBundleComplete_Patch: AllowMultipleItemsPerFrame did not read back true" );
                    }
                }
                catch ( Exception ex )
                {
                    startupQueue = null;
                    Main.mod.Logger.Error( $"ResourceManager_OnPreloadBundleComplete_Patch: {ex}" );
                }
            }
        }

        [HarmonyPatch( typeof( BundleContentLoadOperation ), "StartLoad" )]
        static class BundleContentLoadOperation_StartLoad_Patch
        {
            static void Prefix( AssetBundleRequest ___request )
            {
                if ( startupQueue == null || ___request == null )
                {
                    return;
                }

                bool endPhase = false;
                try
                {
                    if ( IssueEarlyRequests( startupQueue ) == 0 )
                    {
                        endPhase = true;
                    }
                }
                catch ( Exception ex )
                {
                    Main.mod.Logger.Error( $"BundleContentLoadOperation_StartLoad_Patch: {ex}" );
                    endPhase = true;
                }

                if ( endPhase )
                {
                    allowMultipleItemsField.SetValue( startupQueue, false );
                    startupQueue = null;
                }
            }

            static IEnumerable<CodeInstruction> Transpiler( IEnumerable<CodeInstruction> instructions, ILGenerator generator )
            {
                startLoadGuarded = false;
                if ( requestField == null || bundleField == null || assetNameField == null )
                {
                    return PerformancePatches.Unchanged( instructions, "BundleContentLoadOperation_StartLoad_Patch", "the request, bundle or assetName field" );
                }

                var codeMatcher = new CodeMatcher( instructions, generator );
                codeMatcher.MatchEndForward(
                    new CodeMatch( OpCodes.Ldarg_0 ),
                    new CodeMatch( OpCodes.Ldarg_0 ),
                    new CodeMatch( i => i.LoadsField( bundleField ) ),
                    new CodeMatch( OpCodes.Ldarg_0 ),
                    new CodeMatch( i => i.LoadsField( assetNameField ) ),
                    new CodeMatch( i => i.operand is MethodInfo method && method.DeclaringType == typeof( AssetBundle ) && method.Name == "LoadAssetAsync" ),
                    new CodeMatch( i => i.StoresField( requestField ) )
                );
                if ( !codeMatcher.IsValid || codeMatcher.Remaining < 2 )
                {
                    return PerformancePatches.Unchanged( instructions, "BundleContentLoadOperation_StartLoad_Patch", "the request = bundle.LoadAssetAsync(assetName) store" );
                }

                codeMatcher.Advance( 1 ).CreateLabel( out var skipStore );
                codeMatcher.Advance( -7 ).Insert(
                    new CodeInstruction( OpCodes.Ldarg_0 ).MoveLabelsFrom( codeMatcher.Instruction ),
                    new CodeInstruction( OpCodes.Ldfld, requestField ),
                    new CodeInstruction( OpCodes.Brtrue, skipStore )
                );
                startLoadGuarded = true;
                return codeMatcher.InstructionEnumeration();
            }
        }
    }
}
