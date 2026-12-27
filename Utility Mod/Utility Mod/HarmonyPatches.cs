using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using TFBGames.Systems;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityModManagerNet;
using Utility_Mod.Performance;

namespace Utility_Mod
{
    public class HarmonyPatches
    {
        // Track if we've already replayed edits for this level
        private static string lastReplayedLevelKey = "";

        [HarmonyPatch( typeof( UnityModManager.UI ), "DrawTab" )]
        private static class UMM_UI_DrawTab_Patch
        {
            private static void Postfix( UnityModManager.UI __instance, int tabId, ref UnityAction buttons )
            {
                if ( !Main.enabled || Main.settings == null )
                {
                    return;
                }

                if ( __instance.tabs == null || tabId < 0 || tabId >= __instance.tabs.Length )
                {
                    return;
                }

                if ( __instance.tabs[tabId] != "Logs" )
                {
                    return;
                }

                buttons += delegate
                {
                    bool newState = GUILayout.Toggle( Main.settings.captureUnityLogs, "Capture Unity Logs", UnityModManager.UI.button, GUILayout.ExpandWidth( false ) );
                    if ( newState != Main.settings.captureUnityLogs )
                    {
                        Main.SetUnityLogCapture( newState );
                    }
                };
            }
        }

        private static IEnumerator ReplayLevelEditsDelayed( Map map )
        {
            // Wait a bit to ensure level is fully loaded
            yield return new WaitForSeconds( 0.5f );

            if ( map == null || map != Map.Instance )
            {
                yield break;
            }

            // Replay the edits
            ContextMenuManager.ReplayLevelEdits();
        }

        [HarmonyPatch( typeof( WorldMapController ), "ProcessNextAction" )]
        private static class WorldMapController_ProcessNextAction_Patch
        {
            public static int nextCampaign = 0;

            private static bool Prefix( WorldMapController __instance, List<WorldMapController.QueuedAction> ___actionQueue, WorldTerritory3D[] ___territories3D,
                ref float ___queueCounter )
            {
                if ( !Main.enabled )
                {
                    return true;
                }
                if ( !Main.settings.enableSkip )
                {
                    return true;
                }

                bool opensWhiteHouse = false;
                if ( ___actionQueue.Count > 0 )
                {
                    WorldMapController.QueuedAction queuedAction = ___actionQueue[0];
                    switch ( queuedAction.actionType )
                    {
                        case WorldMapController.QueuedActions.Helicopter:
                            WorldCamera.instance.MoveToHelicopter( 0f );
                            break;
                        case WorldMapController.QueuedActions.Terrorist:
                            // The game makes the White House an enemy base again on every visit after Hell, won or not
                            opensWhiteHouse = queuedAction.territory.properties.IsWhiteHouse && queuedAction.territory.properties.state == TerritoryState.Empty;
                            queuedAction.territory.BecomeEnemyBase();
                            break;
                        case WorldMapController.QueuedActions.Alien:
                            queuedAction.territory.SetState( TerritoryState.Infested );
                            break;
                        case WorldMapController.QueuedActions.Burning:
                            queuedAction.territory.SetState( TerritoryState.TerroristBurning );
                            break;
                        case WorldMapController.QueuedActions.Liberated:
                            queuedAction.territory.SetState( TerritoryState.Liberated );
                            break;
                        case WorldMapController.QueuedActions.Hell:
                            queuedAction.territory.SetState( TerritoryState.Hell );
                            break;
                        case WorldMapController.QueuedActions.Secret:
                            break;
                    }
                    ___actionQueue.RemoveAt( 0 );
                    if ( queuedAction.actionType == WorldMapController.QueuedActions.Hell )
                    {
                        //queueCounter = 5.2f;
                        ___queueCounter = 0;
                    }
                    else if ( queuedAction.actionType == WorldMapController.QueuedActions.Liberated )
                    {
                        //queueCounter = 2f;
                        ___queueCounter = 0;
                    }
                    else if ( queuedAction.actionType == WorldMapController.QueuedActions.Secret )
                    {
                        //queueCounter = 0f;
                        ___queueCounter = 0;
                    }
                    else
                    {
                        //queueCounter = 1.6f;
                        ___queueCounter = 0;
                    }
                }
                else if ( WorldCamera.instance.CamState != WorldCamera.CameraState.FollowHelicopter && WorldCamera.instance.CamState != WorldCamera.CameraState.MoveToHelicopter )
                {
                    WorldCamera.instance.MoveToHelicopter( 0f );
                }

                nextCampaign = -1;
                foreach ( WorldTerritory3D ter in ___territories3D )
                {
                    if ( ter.properties.state == TerritoryState.Liberated )
                    {
                        for ( int i = 0; i < Main.campaignList.Length; ++i )
                        {
                            if ( ter.properties.territoryName == Main.campaignList[i] )
                            {
                                if ( i > nextCampaign )
                                {
                                    nextCampaign = i;
                                }
                                break;
                            }
                        }
                    }
                }
                ++nextCampaign;
                if ( nextCampaign >= Main.campaignList.Length )
                {
                    return false;
                }

                foreach ( WorldTerritory3D ter in ___territories3D )
                {
                    if ( ter.properties.state == TerritoryState.TerroristBase || ter.properties.state == TerritoryState.Hell || ter.properties.state == TerritoryState.Infested ||
                         ter.properties.state == TerritoryState.TerroristBurning || ter.properties.state == TerritoryState.TerroristAirBase )
                    {
                        if ( ter.properties.territoryName == Main.campaignList[nextCampaign] && GameState.Instance.campaignName != ter.GetCampaignName() && !Main.stayOnMap &&
                             ( !ter.properties.IsWhiteHouse || opensWhiteHouse ) )
                        {
                            WorldMapController.RestTransport( ter );
                            WorldMapController.EnterMission( ter.GetCampaignName(), ter.properties.loadingText, ter.properties );
                        }
                    }
                }

                return false;
            }
        }

        [HarmonyPatch( typeof( GameModeController ), "LevelFinish" )]
        [HarmonyPriority( Priority.Low )]
        private static class GameModeController_LevelFinish_Patch
        {
            private static bool Prefix( LevelResult result, out bool __state )
            {
                __state = GameModeController.LevelFinished;

                if ( !Main.enabled )
                {
                    return true;
                }

                // Registered IDs share Connect's mutated SID, so RPCs to this level no longer resolve and LevelFinished stays false
                if ( Main.settings.loopCurrent && LevelTornDown() )
                {
                    return false;
                }

                // Check if helicopter should wait for other players
                if ( Main.settings.helicopterWait && result == LevelResult.Success && HeroController.GetPlayersOnHelicopterAmount() > 0 )
                {
                    if ( HeroController.GetPlayersOnHelicopterAmount() != HeroController.GetPlayersAliveCount() )
                    {
                        return false;
                    }

                    Helicopter_Leave_Patch.attachCalled = false;
                    // Null on portal levels
                    if ( Main.helicopter != null )
                    {
                        Main.helicopter.Leave();
                    }
                }

                if ( Main.settings.loopCurrent && result == LevelResult.Success && !__state )
                {
                    bool temp = Main.settings.disableConfirm;
                    Main.settings.disableConfirm = true;
                    PauseMenu_RestartLevel_Patch.Prefix( null );
                    Main.settings.disableConfirm = temp;

                    // A host's RPCs now carry the next level's session ID and would reach that level. A client only sent a request.
                    return !LevelTornDown();
                }

                return true;
            }

            private static void Postfix( LevelResult result, bool __runOriginal, bool __state )
            {
                // MakeFinishInstant after the level outcome has run makes it run again
                if ( Main.enabled && Main.settings.endingSkip && !Main.settings.loopCurrent && result == LevelResult.Success && __runOriginal && !__state &&
                     GameModeController.LevelFinished )
                {
                    GameModeController.MakeFinishInstant();
                }
            }
        }

        [HarmonyPatch( typeof( PauseMenu ), "ReturnToMenu" )]
        private static class PauseMenu_ReturnToMenu_Patch
        {
            private static bool Prefix( PauseMenu __instance, PauseGameConfirmationPopup ___m_ConfirmationPopup )
            {
                if ( !Main.enabled || !Main.settings.disableConfirm )
                {
                    return true;
                }

                MethodInfo dynMethod = ___m_ConfirmationPopup.GetType().GetMethod( "ConfirmReturnToMenu", BindingFlags.NonPublic | BindingFlags.Instance );
                dynMethod.Invoke( ___m_ConfirmationPopup, null );

                return false;
            }
        }

        [HarmonyPatch( typeof( PauseMenu ), "ReturnToMap" )]
        private static class PauseMenu_ReturnToMap_Patch
        {
            private static bool Prefix( PauseMenu __instance )
            {
                if ( !Main.enabled || !Main.settings.disableConfirm )
                {
                    return true;
                }

                __instance.CloseMenu();
                GameModeController.Instance.ReturnToWorldMap();
                return false;
            }
        }

        [HarmonyPatch( typeof( GameModeController ), "ReturnToWorldMap" )]
        private static class GameModeController_ReturnToWorldMap_Patch
        {
            private static void Prefix()
            {
                Main.stayOnMap = Main.enabled && Main.settings.enableSkip && GameState.Instance.returnToWorldMap && !Main.missionWon;
            }
        }

        [HarmonyPatch( typeof( GameModeController ), "SwitchLevel" )]
        private static class GameModeController_SwitchLevel_Patch
        {
            public static void Prefix()
            {
                if ( ContextMenuManager.Instance != null )
                {
                    ContextMenuManager.Instance.CancelActiveInteractions();
                }
            }
        }

        [HarmonyPatch( typeof( PauseMenu ), "RestartLevel" )]
        private static class PauseMenu_RestartLevel_Patch
        {
            public static bool Prefix( PauseMenu __instance )
            {
                if ( !Main.enabled || !Main.settings.disableConfirm )
                {
                    return true;
                }

                Map.ClearSuperCheckpointStatus();

                ( Traverse.Create( typeof( TriggerManager ) ).Field( "alreadyTriggeredTriggerOnceTriggers" ).GetValue() as List<string> ).Clear();

                if ( GameModeController.publishRun )
                {
                    GameModeController.publishRun = false;
                    LevelEditorGUI.levelEditorActive = true;
                }
                PauseController.SetPause( PauseStatus.UnPaused );
                GameModeController.RestartLevel();

                return false;
            }
        }

        [HarmonyPatch( typeof( MapController ), "SpawnMook_Networked" )]
        [HarmonyPriority( Priority.First )]
        private static class MapController_SpawnMook_Networked
        {
            public static bool Prefix( Mook mookPrefab )
            {
                if ( !Main.enabled || !Main.settings.disableEnemySpawn )
                {
                    return true;
                }

                Map map = Map.Instance;
                if ( map != null && map.sharedObjectsReference != null )
                {
                    SharedLevelObjectsHolder shared = map.sharedObjectsReference.Asset;
                    if ( shared != null && ( mookPrefab == shared.tankBroTank || mookPrefab == shared.mechDrop ) )
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        [HarmonyPatch( typeof( MapController ), "SpawnMook_Local" )]
        private static class MapController_SpawnMook_Local
        {
            public static bool Prefix()
            {
                if ( !Main.enabled || !Main.settings.disableEnemySpawn )
                {
                    return true;
                }

                return false;
            }
        }

        [HarmonyPatch( typeof( HellBoneWormMiniboss ), "FireProjectile" )]
        private static class HellBoneWormMiniboss_FireProjectile_Patch
        {
            private static IEnumerable<CodeInstruction> Transpiler( IEnumerable<CodeInstruction> instructions, ILGenerator generator )
            {
                MethodInfo spawnMethod = AccessTools.Method( typeof( MapController ), "SpawnMook_Networked" );
                MethodInfo enableHeadCollidersMethod = AccessTools.Method( typeof( HellBoneWormMiniboss ), "EnableHeadColliders" );
                CodeMatcher codeMatcher = new CodeMatcher( instructions, generator );

                IEnumerable<CodeInstruction> Unchanged( string anchor )
                {
                    Main.mod.Logger.Warning( $"HellBoneWormMiniboss_FireProjectile_Patch: Could not find {anchor}" );
                    return instructions;
                }

                codeMatcher.MatchEndForward( new CodeMatch( i => i.Calls( spawnMethod ) ), new CodeMatch( i => i.IsStloc() ) );
                if ( !codeMatcher.IsValid )
                {
                    return Unchanged( "the stored spawn result" );
                }

                CodeInstruction store = codeMatcher.Instruction;
                int guardPos = codeMatcher.Pos + 1;

                codeMatcher.MatchStartForward( new CodeMatch( OpCodes.Ldarg_0 ), new CodeMatch( i => i.Calls( enableHeadCollidersMethod ) ) );
                if ( !codeMatcher.IsValid )
                {
                    return Unchanged( "the EnableHeadColliders call" );
                }

                Label skipLabel = generator.DefineLabel();
                codeMatcher.Labels.Add( skipLabel );

                codeMatcher.Start().Advance( guardPos );
                CodeInstruction load = LoadLocal( store );
                codeMatcher.Instruction.MoveLabelsTo( load );
                codeMatcher.Insert( load, new CodeInstruction( OpCodes.Brfalse, skipLabel ) );

                return codeMatcher.InstructionEnumeration();
            }

            private static CodeInstruction LoadLocal( CodeInstruction store )
            {
                OpCode opcode = store.opcode;
                if ( opcode == OpCodes.Stloc_0 )
                {
                    return new CodeInstruction( OpCodes.Ldloc_0 );
                }
                if ( opcode == OpCodes.Stloc_1 )
                {
                    return new CodeInstruction( OpCodes.Ldloc_1 );
                }
                if ( opcode == OpCodes.Stloc_2 )
                {
                    return new CodeInstruction( OpCodes.Ldloc_2 );
                }
                if ( opcode == OpCodes.Stloc_3 )
                {
                    return new CodeInstruction( OpCodes.Ldloc_3 );
                }
                return new CodeInstruction( opcode == OpCodes.Stloc_S ? OpCodes.Ldloc_S : OpCodes.Ldloc, store.operand );
            }
        }

        [HarmonyPatch( typeof( HeroLevelExitPortal ), "Update" )]
        private static class HeroLevelExitPortal_Update_Patch
        {
            private static HeroLevelExitPortal openSentFor;

            private static void Postfix( HeroLevelExitPortal __instance, bool ___opened )
            {
                if ( !Main.enabled || !Main.settings.disableEnemySpawn || Map.isEditing || ___opened || __instance == openSentFor )
                {
                    return;
                }

                openSentFor = __instance;
                Networking.Networking.RPC( PID.TargetAll,
                    (RpcSignature)Delegate.CreateDelegate( typeof( RpcSignature ), __instance, AccessTools.Method( typeof( HeroLevelExitPortal ), "OpenPortal" ) ) );
            }
        }

        [HarmonyPatch( typeof( Map ), "PlaceDoodad" )]
        [HarmonyPriority( Priority.First )]
        private static class Map_PlaceDoodad
        {
            public static bool Prefix( Map __instance, ref DoodadInfo doodad, ref GameObject __result )
            {
                if ( !Main.enabled || !Main.settings.disableEnemySpawn )
                {
                    return true;
                }

                if ( !IsSuppressedEnemy( __instance, doodad ) )
                {
                    return true;
                }

                if ( !string.IsNullOrEmpty( doodad.tag ) && IsTagReferencedByTriggers( doodad.tag ) )
                {
                    return true;
                }

                return false;
            }

            private static bool IsSuppressedEnemy( Map map, DoodadInfo doodad )
            {
                switch ( doodad.type )
                {
                    case DoodadType.Mook:
                    case DoodadType.Alien:
                    case DoodadType.Vehicle:
                        return true;
                    case DoodadType.HellEnemy:
                        return !IsBoneWormMiniboss( map, doodad.variation );
                    default:
                        return false;
                }
            }

            private static bool IsTagReferencedByTriggers( string tag )
            {
                MapData mapData = Map.MapData;
                if ( mapData == null || mapData.TriggerList == null )
                {
                    return false;
                }

                foreach ( TriggerInfo trigger in mapData.TriggerList )
                {
                    if ( trigger == null )
                    {
                        continue;
                    }

                    if ( trigger.type == TriggerType.Entity && TagsMatch( trigger.tag, tag ) )
                    {
                        return true;
                    }

                    if ( trigger.actions == null )
                    {
                        continue;
                    }

                    foreach ( TriggerActionInfo action in trigger.actions )
                    {
                        string referencedTag = null;
                        if ( action is ExecuteFunctionActionInfo )
                        {
                            referencedTag = ( (ExecuteFunctionActionInfo)action ).entity;
                        }
                        else if ( action is LevelEventActionInfo )
                        {
                            referencedTag = ( (LevelEventActionInfo)action ).triggerName;
                        }
                        else if ( action is CharacterActionInfo )
                        {
                            referencedTag = ( (CharacterActionInfo)action ).characterTag;
                        }

                        if ( TagsMatch( referencedTag, tag ) )
                        {
                            return true;
                        }
                    }
                }

                return false;
            }

            private static bool TagsMatch( string referencedTag, string tag )
            {
                return !string.IsNullOrEmpty( referencedTag ) && string.Equals( referencedTag, tag, StringComparison.OrdinalIgnoreCase );
            }

            private static bool IsBoneWormMiniboss( Map map, int variation )
            {
                if ( map.sharedObjectsReference == null )
                {
                    return false;
                }

                SharedLevelObjectsHolder shared = map.sharedObjectsReference.Asset;
                if ( shared == null || shared.hellEnemies == null || variation < 0 || variation >= shared.hellEnemies.Length )
                {
                    return false;
                }

                GameObject prefab = shared.hellEnemies[variation];
                return prefab != null && prefab.GetComponent<AlienMinibossSandWorm>() != null;
            }
        }

        [HarmonyPatch( typeof( Player ), "WorkOutSpawnScenario" )]
        private static class Player_WorkOutSpawnScenario_Patch
        {
            public static void Prefix( Player __instance )
            {
                if ( !Main.enabled || ( !( Main.settings.changeSpawn && Main.HasCustomSpawnForCurrentLevel() ) && !Main.settings.changeSpawnFinal ) )
                {
                    return;
                }

                __instance.firstDeployment = false;
            }

            public static void Postfix( ref Player.SpawnType __result )
            {
                if ( !Main.enabled || ( !( Main.settings.changeSpawn && Main.HasCustomSpawnForCurrentLevel() ) && !Main.settings.changeSpawnFinal ) )
                {
                    return;
                }

                if ( __result != Player.SpawnType.RespawnAtRescueBro )
                {
                    __result = Player.SpawnType.Unknown;
                }
            }
        }

        [HarmonyPatch( typeof( Player ), "SetSpawnPositon" )]
        private static class Player_SetSpawnPositon_Patch
        {
            public static void Prefix( Player __instance, ref TestVanDammeAnim bro, ref Player.SpawnType spawnType, ref bool spawnViaAirDrop, ref Vector3 pos )
            {
                // Check if we need to replay level edits
                if ( Main.enabled && Main.settings.enableLevelEditReplay )
                {
                    string currentLevelKey = Main.GetCurrentLevelKey();
                    if ( lastReplayedLevelKey != currentLevelKey )
                    {
                        lastReplayedLevelKey = currentLevelKey;

                        // If we have a custom spawn, apply edits immediately without delay
                        if ( Main.settings.changeSpawn && Main.HasCustomSpawnForCurrentLevel() )
                        {
                            // Apply level edits synchronously to ensure blocks are in place before spawn
                            ContextMenuManager.ReplayLevelEdits();
                        }
                        else
                        {
                            // Otherwise use the delayed replay for normal spawns
                            if ( ContextMenuManager.Instance != null )
                            {
                                ContextMenuManager.Instance.StartCoroutine( ReplayLevelEditsDelayed( Map.Instance ) );
                            }
                        }
                    }
                }

                if ( !Main.enabled || ( !( Main.settings.changeSpawn && Main.HasCustomSpawnForCurrentLevel() ) && !Main.settings.changeSpawnFinal ) )
                {
                    return;
                }

                if ( spawnType != Player.SpawnType.RespawnAtRescueBro )
                {
                    bool useCustomSpawn = Main.settings.changeSpawn && Main.HasCustomSpawnForCurrentLevel();
                    Vector3 finalCheckpointPos = Vector3.zero;

                    if ( !useCustomSpawn && !Main.TryGetFinalCheckpointPos( out finalCheckpointPos ) )
                    {
                        return;
                    }

                    spawnType = Player.SpawnType.CustomSpawnPoint;
                    spawnViaAirDrop = false;

                    if ( useCustomSpawn )
                    {
                        Vector2 customSpawn = Main.GetCustomSpawnForCurrentLevel();
                        pos.x = customSpawn.x;
                        pos.y = customSpawn.y;
                    }
                    else
                    {
                        pos = finalCheckpointPos;
                    }
                }
            }
        }

        [HarmonyPatch( typeof( MainMenu ), "Start" )]
        private static class MainMenu_Start_Patch
        {
            public static void Prefix( MainMenu __instance )
            {
                // Runs while the mod is disabled too, or these flags outlive the campaign they were set in
                Main.goToLevelWithoutSave = false;
                Main.goToLevelCreditBlocked = false;
                Main.missionWon = false;
                Main.stayOnMap = false;

                if ( !Main.enabled || !Main.settings.quickMainMenu )
                {
                    return;
                }

                Main.skipNextMenu = false;

                Traverse.Create( __instance ).Method( "InitializeMenu" ).GetValue();

                Main.skipNextMenu = true;
            }

            public static void Postfix()
            {
                if ( !Main.enabled )
                {
                    return;
                }

                if ( !Main.loadedLevel && Main.settings.goToLevelOnStartup )
                {
                    Main.loadedLevel = true;
                    if ( Main.settings.isCustomCampaignStarting )
                    {
                        if ( !string.IsNullOrEmpty( Main.settings.customCampaignWorkshopId ) )
                        {
                            // Online campaign - async download required
                            Main.GoToOnlineCampaignLevel( Main.settings.customCampaignWorkshopId, Main.settings.levelNum );
                        }
                        else
                        {
                            // Local custom campaign
                            Main.GoToLevel( -1, Main.settings.levelNum, Main.settings.customCampaignName, Main.settings.customCampaignIsPublished );
                        }
                    }
                    else
                    {
                        Main.GoToLevel( Main.settings.campaignNum, Main.settings.levelNum );
                    }
                }

                Main.loadedLevel = true;
            }
        }

        [HarmonyPatch( typeof( MainMenu ), "InitializeMenu" )]
        private static class MainMenu_InitializeMenu_Patch
        {
            public static bool Prefix( MainMenu __instance )
            {
                if ( !Main.enabled || !Main.settings.quickMainMenu )
                {
                    return true;
                }

                if ( Main.skipNextMenu )
                {
                    Main.skipNextMenu = false;
                    return false;
                }

                return true;
            }
        }

        // Loading a campaign renames it to its stored spelling (WM_HELL becomes WM_Hell), so names match ignoring case
        [HarmonyPatch( typeof( PlayerProgress ), "SetLastArcadeFinishedLevel" )]
        private static class PlayerProgress_SetLastArcadeFinishedLevel_Patch
        {
            public static bool Prefix()
            {
                if ( Main.enabled && Main.goToLevelWithoutSave && Array.Exists( Main.actualCampaignNames,
                        name => string.Equals( name, GameState.Instance.campaignName, StringComparison.OrdinalIgnoreCase ) ) )
                {
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch( typeof( WorldMapProgressController ), "Awake" )]
        private static class WorldMapProgressController_Awake_Patch
        {
            public static void Prefix()
            {
                Main.goToLevelCreditBlocked = false;
                Main.missionWon = false;
            }
        }

        [HarmonyPatch( typeof( WorldMapProgressController ), "SetCurrentTerritoryStartLevel" )]
        private static class WorldMapProgressController_SetCurrentTerritoryStartLevel_Patch
        {
            public static bool Prefix()
            {
                return !Main.enabled || !Main.GoToLevelCreditBlocked();
            }
        }

        [HarmonyPatch( typeof( WorldMapProgressController ), "FinishCampaign" )]
        private static class WorldMapProgressController_FinishCampaign_Patch
        {
            public static bool Prefix()
            {
                return !Main.enabled || !Main.GoToLevelCreditBlocked();
            }

            public static void Postfix()
            {
                Main.missionWon = true;
                Main.stayOnMap = false;
            }
        }

        [HarmonyPatch( typeof( TestVanDammeAnim ), "SetSpecialAmmoRPC" )]
        private static class TestVanDammeAnim_SetSpecialAmmoRPC_Patch
        {
            public static void Prefix( TestVanDammeAnim __instance, ref int ammo )
            {
                if ( !Main.enabled || !Main.settings.infiniteSpecials )
                {
                    return;
                }

                if ( ammo == 0 )
                {
                    if ( __instance.originalSpecialAmmo > 0 )
                    {
                        ammo = __instance.originalSpecialAmmo;
                    }
                    else
                    {
                        ammo = int.MaxValue;
                    }
                }
            }
        }

        [HarmonyPatch( typeof( TestVanDammeAnim ), "SetInvulnerable" )]
        private static class TestVanDammeAnim_SetInvulnerable_Patch
        {
            public static void Prefix( TestVanDammeAnim __instance, ref float time )
            {
                if ( !Main.enabled || !Main.settings.invulnerable || __instance.playerNum < 0 )
                {
                    return;
                }

                time = float.MaxValue;
            }
        }

        [HarmonyPatch( typeof( NetworkedUnit ), "Awake" )]
        private static class NetworkedUnit_Awake_Patch
        {
            public static void Postfix( NetworkedUnit __instance )
            {
                if ( !Main.enabled || !Main.settings.oneHitEnemies )
                {
                    return;
                }

                __instance.health = 1;
                __instance.maxHealth = 1;
            }
        }

        [HarmonyPatch( typeof( Player ), "SpawnHero" )]
        private static class Player_InstantiateHero_Patch
        {
            public static void Postfix()
            {
                if ( !Main.enabled || !Main.settings.slowTime )
                {
                    return;
                }

                Main.StartTimeSlow();
            }
        }

        [HarmonyPatch( typeof( Player ), "SetLivesRPC" )]
        private static class Player_SetLivesRPC_Patch
        {
            public static void Prefix( ref int _lives )
            {
                if ( !Main.enabled || !Main.settings.infiniteLives )
                {
                    return;
                }

                _lives = int.MaxValue;
            }
        }

        [HarmonyPatch( typeof( TestVanDammeAnim ), "ApplyFallingGravity" )]
        private static class TestVanDammeAnim_ApplyFallingGravity_Patch
        {
            public static bool Prefix( TestVanDammeAnim __instance )
            {
                if ( !Main.enabled || !( Main.settings.disableGravity || Main.settings.enableFlight ) )
                {
                    return true;
                }

                if ( __instance.yI <= 0 && !__instance.down )
                {
                    __instance.yI = 0;
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch( typeof( TestVanDammeAnim ), "CalculateGroundHeight" )]
        private static class TestVanDammeAnim_CalculateGroundHeight_Patch
        {
            public static void Postfix( TestVanDammeAnim __instance )
            {
                if ( !Main.enabled || !Main.newlySpawnedUnits.Remove( __instance ) )
                {
                    return;
                }

                // The game's search answers -200 with no ground within about 4 blocks, and some units start by moving to its answer
                if ( __instance.groundHeight <= -200f )
                {
                    __instance.groundHeight = __instance.Y;
                }
            }
        }

        [HarmonyPatch( typeof( Sound ), "PlayAudioClip" )]
        private static class Sound_PlayAudioClip_Patch
        {
            public static void Prefix( ref AudioClip clip )
            {
                if ( !Main.enabled || !Main.settings.printAudioPlayed )
                {
                    return;
                }

                Main.Log( "Audio clip played: " + clip.name );
            }
        }

        [HarmonyPatch( typeof( GameModeController ), "ResetForNextLevel" )]
        private static class GameModeController_ResetForNextLevel_Patch
        {
            public static void Prefix()
            {
                if ( !Main.enabled || !Main.settings.setZoom )
                {
                    return;
                }

                Main.levelStartedCounter = 0f;
                SortOfFollow.zoomLevel = 1;
            }
        }

        [HarmonyPatch( typeof( HeroController ), "DoCountDown" )]
        private static class HeroController_DoCountDown_Patch
        {
            public static void Prefix()
            {
                if ( !Main.enabled || !Main.settings.suppressAnnouncer || Map.MapData == null )
                {
                    return;
                }

                Map.MapData.suppressAnnouncer = true;
            }
        }

        [HarmonyPatch( typeof( Map ), "PlaceDoodad" )]
        private static class Map_PlaceDoodad_Patch
        {
            public static bool Prefix( Map __instance, ref DoodadInfo doodad, GameObject __result )
            {
                if ( !Main.enabled || !Main.settings.maxCageSpawns )
                {
                    return true;
                }

                if ( doodad.type == DoodadType.Cage )
                {
                    GridPoint gridPoint = new GridPoint( doodad.position.collumn, doodad.position.row );
                    gridPoint.collumn -= Map.lastXLoadOffset;
                    gridPoint.row -= Map.lastYLoadOffset;

                    Vector3 vector = new Vector3( (float)( gridPoint.c * 16 ), (float)( gridPoint.r * 16 ), 5f );

                    if ( GameModeController.IsHardcoreMode )
                    {
                        Map.havePlacedCageForHardcore = true;
                        Map.cagesSinceLastHardcoreCage = 0;
                    }

                    __result = ( UnityEngine.Object.Instantiate<Block>( __instance.activeTheme.blockPrefabCage, vector, Quaternion.identity ) as Cage ).gameObject;
                    __result.GetComponent<Cage>().row = gridPoint.row;
                    __result.GetComponent<Cage>().collumn = gridPoint.collumn;

                    doodad.entity = __result;
                    __result.transform.parent = __instance.transform;
                    Block component = __result.GetComponent<Block>();
                    if ( component != null )
                    {
                        component.OnSpawned();
                    }
                    Registry.RegisterDeterminsiticGameObject( __result.gameObject );
                    if ( component != null )
                    {
                        component.FirstFrame();
                    }

                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch( typeof( DirtBlock ), "ShowBrokenBackground", new Type[] { } )]
        private static class DirtBlock_ShowBrokenBackground_Patch
        {
            private static bool Prefix( DirtBlock __instance )
            {
                return __instance.backgroundPrefabs != null;
            }
        }

        // LoadSceneCore nulls MapData for a reload, while Map stays alive until the scene unloads at the end of the frame.
        private static bool LevelTornDown()
        {
            return Map.MapData == null && Map.Instance != null;
        }

        private static bool AllPlayersAboard()
        {
            return HeroController.GetPlayersOnHelicopterAmount() > 0 && HeroController.GetPlayersOnHelicopterAmount() == HeroController.GetPlayersAliveCount();
        }

        // IsOverFinish only calls LevelFinish on the boarding player's own machine
        private static void FinishLevelIfAllAboard()
        {
            if ( !GameModeController.LevelFinished && AllPlayersAboard() )
            {
                GameModeController.LevelFinish( LevelResult.Success );
                Map.StartLevelEndExplosionsOverNetwork();
            }
        }

        [HarmonyPatch( typeof( HeroController ), "AttachHeroToHelicopter" )]
        private static class HeroController_AttachHeroToHelicopter_Patch
        {
            // The RPC runs heli.Leave() before the hero is aboard, and AttachToHelicopter only runs on the boarding player's machine
            private static void Prefix( TestVanDammeAnim hero, Helicopter heli )
            {
                if ( !Main.enabled )
                {
                    return;
                }

                if ( hero != null && heli != null )
                {
                    Helicopter_Leave_Patch.attachCalled = true;
                }
            }

            private static void Postfix( TestVanDammeAnim hero, Helicopter heli, bool startExplosions )
            {
                // startExplosions is false on HelicopterFake and trigger-won levels, where boarding doesn't finish the level
                if ( !Main.enabled || !Main.settings.helicopterWait || hero == null || heli == null || !startExplosions )
                {
                    return;
                }

                HeroController_Update_Patch.playerArrived = true;
                FinishLevelIfAllAboard();
            }
        }

        // Make helicopter wait for players
        [HarmonyPatch( typeof( TestVanDammeAnim ), "AttachToHelicopter" )]
        private static class TestVanDammeAnim_AttachToHelicopter_Patch
        {
            private static void Prefix( TestVanDammeAnim __instance )
            {
                Helicopter_Leave_Patch.attachCalled = true;
            }
        }

        // Make helicopter wait for players
        [HarmonyPatch( typeof( Helicopter ), "Leave" )]
        private static class Helicopter_Leave_Patch
        {
            public static bool attachCalled = false;

            private static bool Prefix( Helicopter __instance )
            {
                if ( !Main.enabled || !Main.settings.helicopterWait )
                {
                    return true;
                }

                if ( HeroController.GetPlayersOnHelicopterAmount() == HeroController.GetPlayersAliveCount() ||
                     ( HeroController.GetPlayersOnHelicopterAmount() == 0 && !attachCalled ) )
                {
                    return true;
                }
                else
                {
                    Main.helicopter = __instance;
                    return false;
                }
            }
        }

        [HarmonyPatch( typeof( GameState ), "LoadLevel", new[] { typeof( string ) } )]
        public static class GameState_LoadLevel_Patch
        {
            internal static string skippedLoadTarget;

            public static void LoadLevelScene( string sceneName, LoadSceneMode mode )
            {
                skippedLoadTarget = null;
                string target = GameState.Instance.sceneToLoad;
                ResourceManager resourceManager = GameSystems.ResourceManager;
                if ( !Main.enabled || !Main.settings.skipLoadingScreen || !string.Equals( target, LevelSelectionController.CampaignScene, StringComparison.OrdinalIgnoreCase ) ||
                     ( resourceManager != null && !resourceManager.HasAssetsToEnterScene( target ) ) )
                {
                    Utility.SceneLoader.LoadScene( sceneName, mode );
                    return;
                }

                InputReader.StopAllRumble();

                GameObject cover = new GameObject( "Utility Mod Load Cover" );
                Canvas canvas = cover.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 32767;
                Image image = new GameObject( "Black" ).AddComponent<Image>();
                image.color = Color.black;
                image.rectTransform.SetParent( cover.transform, false );
                image.rectTransform.anchorMin = Vector2.zero;
                image.rectTransform.anchorMax = Vector2.one;
                image.rectTransform.offsetMin = Vector2.zero;
                image.rectTransform.offsetMax = Vector2.zero;

                skippedLoadTarget = target;
                Utility.SceneLoader.LoadScene( target, LoadSceneMode.Single );
            }

            private static IEnumerable<CodeInstruction> Transpiler( IEnumerable<CodeInstruction> instructions )
            {
                MethodInfo loadScene = AccessTools.Method( typeof( Utility.SceneLoader ), "LoadScene", new[] { typeof( string ), typeof( LoadSceneMode ) } );
                CodeMatcher codeMatcher = new CodeMatcher( instructions );

                codeMatcher.MatchStartForward( new CodeMatch( OpCodes.Ldstr, "LoadingScreen" ), new CodeMatch( OpCodes.Ldc_I4_0 ), new CodeMatch( i => i.Calls( loadScene ) ) );
                if ( !codeMatcher.IsValid )
                {
                    return PerformancePatches.Unchanged( instructions, "GameState_LoadLevel_Patch", "the LoadingScreen scene load" );
                }

                codeMatcher.Advance( 2 ).SetOperandAndAdvance( AccessTools.Method( typeof( GameState_LoadLevel_Patch ), nameof( LoadLevelScene ) ) );
                return codeMatcher.InstructionEnumeration();
            }
        }

        [HarmonyPatch( typeof( Map ), "Awake" )]
        private static class Map_Awake_Patch
        {
            // Runs while the mod is disabled too, or a skipped load's target stays recorded.
            private static void Prefix()
            {
                Main.stayOnMap = false;

                if ( GameState_LoadLevel_Patch.skippedLoadTarget == null )
                {
                    return;
                }

                string target = GameState_LoadLevel_Patch.skippedLoadTarget;
                GameState_LoadLevel_Patch.skippedLoadTarget = null;
                string sceneToLoad = GameState.Instance.sceneToLoad;
                if ( !string.Equals( sceneToLoad, target, StringComparison.OrdinalIgnoreCase ) )
                {
                    GameState.LoadLevel( sceneToLoad );
                }
            }

            private static void Postfix()
            {
                lastReplayedLevelKey = "";
                Helicopter_Leave_Patch.attachCalled = false;
                HeroController_Update_Patch.playerArrived = false;
                Main.helicopter = null;
                if ( Main.enabled && !Main.settings.cameraShake )
                {
                    PlayerOptions.Instance.cameraShakeAmount = 0f;
                }
            }
        }

        // Runs while the mod is disabled too, or a destroyed map stays cached.
        [HarmonyPatch( typeof( Map ), "OnDestroy" )]
        private static class Map_OnDestroy_Patch
        {
            private static void Postfix()
            {
                Main.newlySpawnedUnits.Clear();
                if ( ContextMenuManager.Instance != null )
                {
                    ContextMenuManager.Instance.contextMap = null;
                }
            }
        }

        // StartLevelEndExplosionsOverNetwork reads MapData, which is null after a restart
        [HarmonyPatch( typeof( Map ), "StartLevelEndExplosionsOverNetwork" )]
        private static class Map_StartLevelEndExplosionsOverNetwork_Patch
        {
            private static bool Prefix()
            {
                return !Main.enabled || !Main.settings.loopCurrent || !LevelTornDown();
            }
        }

        [HarmonyPatch( typeof( TestVanDammeAnim ), "SuckIntoPortal" )]
        private static class TestVanDammeAnim_SuckIntoPortal_Patch
        {
            private static void Postfix( TestVanDammeAnim __instance )
            {
                if ( !Main.enabled || !Main.settings.helicopterWait )
                {
                    return;
                }

                // IsOverFinish only sets this after calling LevelFinish and starting the level end explosions
                __instance.isOnHelicopter = true;
                HeroController_Update_Patch.playerArrived = true;
                FinishLevelIfAllAboard();
            }
        }

        // Make helicopter wait for players
        [HarmonyPatch( typeof( Map ), "StartLevelEndExplosions" )]
        private static class Map_StartLevelEndExplosions_Patch
        {
            private static bool Prefix( Map __instance )
            {
                if ( !Main.enabled || !Main.settings.helicopterWait )
                {
                    return true;
                }

                if ( HeroController.GetPlayersOnHelicopterAmount() == HeroController.GetPlayersAliveCount() )
                {
                    return true;
                }
                else
                {
                    return false;
                }
            }
        }

        // Make helicopter wait for players
        [HarmonyPatch( typeof( Player ), "RemoveLife" )]
        private static class Player_RemoveLife_Patch
        {
            private static void Postfix( Player __instance )
            {
                if ( !Main.enabled || !Main.settings.helicopterWait )
                {
                    return;
                }

                if ( GameModeController.IsHardcoreMode && ( AllPlayersAboard() || HeroController.GetTotalLives() == 0 ) )
                {
                    GameModeController.LevelFinish( LevelResult.ForcedFail );
                }
                if ( !GameModeController.IsHardcoreMode && AllPlayersAboard() )
                {
                    GameModeController.LevelFinish( LevelResult.Success );
                }

            }
        }

        [HarmonyPatch( typeof( HeroController ), "Update" )]
        private static class HeroController_Update_Patch
        {
            public static bool playerArrived = false;

            private static void Postfix()
            {
                if ( !Main.enabled || !Main.settings.helicopterWait || !playerArrived || LevelTornDown() || GameModeController.LevelFinished || !AllPlayersAboard() )
                {
                    return;
                }

                if ( GameModeController.IsHardcoreMode && HeroController.GetPlayersPlayingCount() > HeroController.GetPlayersAliveCount() )
                {
                    GameModeController.LevelFinish( LevelResult.ForcedFail );
                }
                else
                {
                    FinishLevelIfAllAboard();
                }
            }
        }

        [HarmonyPatch( typeof( CutsceneController ), "LoadCutScene" )]
        private static class CutsceneController_LoadCutScene_Patch
        {
            public static bool Prefix( CutsceneName name )
            {
                if ( !Main.enabled || !Main.settings.skipAllCutscenes )
                {
                    return true;
                }

                // HellCutscene2 has no scene, and starting it leaves CutsceneController.InCutscene set for the rest of the level
                if ( name >= CutsceneName.HellCutscene1 )
                {
                    return !string.IsNullOrEmpty( CutsceneController.GetCustsceneSceneName( name ) );
                }

                return Traverse.CreateWithType( "BroMakerLib.Cutscenes.CustomCutsceneController" ).Field( "finishCampaignAfterCutscene" ).GetValue<bool>();
            }
        }

        [HarmonyPatch( typeof( Cutscene ), "OnEnable" )]
        private static class Cutscene_OnEnable_Patch
        {
            private static void Postfix( Cutscene __instance )
            {
                if ( !Main.enabled || !Main.settings.skipAllCutscenes )
                {
                    return;
                }

                LoadNextCutscene nextScene = __instance.GetComponent<LoadNextCutscene>();
                if ( nextScene == null )
                {
                    __instance.isFinished = true;
                }
                // The credits and the graveyard are the active scene, a cutscene is loaded on top of its level
                else if ( __instance.gameObject.scene != SceneManager.GetActiveScene() )
                {
                    nextScene.Invoke( "SkipToNextScene", 0f );
                }
            }
        }

        // Disable checkpoint flag audio
        [HarmonyPatch( typeof( CheckPoint ), "ActivateInternal" )]
        private static class CheckPoint_ActivateInternal_Patch
        {
            private static void Postfix( CheckPoint __instance )
            {
                if ( !Main.enabled || !Main.settings.disableFlagNoise )
                {
                    return;
                }

                // Stop and disable the AudioSource after activation
                AudioSource audioSource = __instance.GetComponent<AudioSource>();
                if ( audioSource != null )
                {
                    audioSource.Stop();
                    audioSource.enabled = false;
                }
            }
        }

        // Disable helicopter audio
        [HarmonyPatch( typeof( Helicopter ), "Start" )]
        private static class Helicopter_Start_Patch
        {
            private static void Postfix( Helicopter __instance )
            {
                if ( !Main.enabled || !Main.settings.disableHelicopterNoise )
                {
                    return;
                }

                // Disable the helicopter's AudioSource
                AudioSource audioSource = __instance.GetComponent<AudioSource>();
                if ( audioSource != null )
                {
                    audioSource.enabled = false;
                }
            }
        }

        [HarmonyPatch( typeof( Startup ), "Update" )]
        private static class Startup_Update_Patch
        {
            private static bool Prefix( Startup __instance )
            {
                if ( !Main.enabled || !Main.settings.skipIntro )
                {
                    return true;
                }

                // Wait for main menu assets to load if not going straight to level on startup
                if ( !Main.settings.goToLevelOnStartup && !GameSystems.ResourceManager.HasAssetsToEnterScene( "MainMenu" ) )
                {
                    return false;
                }

                // Skip intro and go straight to main menu
                GameState.LoadLevel( "MainMenu" );
                return false;
            }
        }

        // Prevent SkinnedMook from dying on spawn in non-Hell levels
        [HarmonyPatch( typeof( SkinnedMook ), "Start" )]
        private static class SkinnedMook_Start_Patch
        {
            private static IEnumerable<CodeInstruction> Transpiler( IEnumerable<CodeInstruction> instructions, ILGenerator generator )
            {
                CodeMatcher codeMatcher = new CodeMatcher( instructions, generator );

                MethodInfo deathRPCMethod = AccessTools.Method( typeof( Unit ), "DeathRPC", new Type[] { typeof( float ), typeof( float ), typeof( float ), typeof( float ) } );

                codeMatcher.MatchStartForward( new CodeMatch( OpCodes.Ldarg_0 ), new CodeMatch( OpCodes.Ldc_R4, 0f ), new CodeMatch( OpCodes.Ldc_R4, 0f ),
                    new CodeMatch( OpCodes.Ldarg_0 ), new CodeMatch( OpCodes.Call ), new CodeMatch( OpCodes.Ldarg_0 ), new CodeMatch( OpCodes.Call ),
                    new CodeMatch( i => i.Calls( deathRPCMethod ) ) );

                if ( !codeMatcher.IsValid )
                {
                    return instructions;
                }

                Label skipDeathLabel = generator.DefineLabel();

                codeMatcher.Insert( new CodeInstruction( OpCodes.Ldc_I4_1 ), new CodeInstruction( OpCodes.Brtrue_S, skipDeathLabel ) );

                codeMatcher.Advance( 10 );
                codeMatcher.Labels.Add( skipDeathLabel );

                return codeMatcher.InstructionEnumeration();
            }
        }

        // Disable player bubbles if setting is enabled
        [HarmonyPatch( typeof( TestVanDammeAnim ), "RestartBubble", new Type[] { typeof( float ) } )]
        private static class TestVanDammeAnim_RestartBubble_Patch
        {
            public static bool Prefix()
            {
                if ( !Main.enabled )
                {
                    return true;
                }

                return !Main.settings.disablePlayerBubbles;
            }
        }

        // Disable player bubbles if setting is enabled
        [HarmonyPatch( typeof( TestVanDammeAnim ), "RestartBubble", new Type[] { } )]
        private static class TestVanDammeAnim_RestartBubble2_Patch
        {
            public static bool Prefix()
            {
                if ( !Main.enabled )
                {
                    return true;
                }

                return !Main.settings.disablePlayerBubbles;
            }
        }

        // Force cursor visibility using the game's own ForceMouse mechanism
        [HarmonyPatch( typeof( ShowMouseController ), "Update" )]
        private static class ShowMouseController_Update_Patch
        {
            private static bool wasShowCursorEnabled = false;

            private static void Prefix()
            {
                if ( !Main.enabled )
                {
                    return;
                }

                if ( Main.settings.showCursor )
                {
                    ShowMouseController.ForceMouse = true;
                    wasShowCursorEnabled = true;
                }
                else if ( wasShowCursorEnabled )
                {
                    ShowMouseController.ForceMouse = false;
                    wasShowCursorEnabled = false;
                }
            }
        }

        [HarmonyPatch( typeof( GUI ), "EndScrollView", new Type[] { typeof( bool ) } )]
        private static class GUI_EndScrollView_ScrollFix
        {
            private static readonly bool isLinux = Application.platform == RuntimePlatform.LinuxPlayer;
            private static Vector2 savedDelta;
            private static Vector2 savedMousePos;

            private static void Prefix()
            {
                if ( !isLinux || !Main.enabled || !Main.settings.fixLinuxScrolling )
                {
                    return;
                }

                if ( Event.current.type == EventType.ScrollWheel )
                {
                    savedDelta = Event.current.delta;
                    savedMousePos = Event.current.mousePosition;
                    Event.current.delta = new Vector2( savedDelta.x, savedDelta.y * -4f );
                }
            }

            private static void Postfix()
            {
                if ( !isLinux || !Main.enabled || !Main.settings.fixLinuxScrolling )
                {
                    return;
                }

                if ( Event.current.type == EventType.ScrollWheel )
                {
                    Event.current.delta = savedDelta;
                    Event.current.mousePosition = savedMousePos;
                }
            }
        }

        [HarmonyPatch( "UnityEngine.GUIClip", "Pop" )]
        private static class GUIClip_Pop_ScrollFix
        {
            private static readonly bool isLinux = Application.platform == RuntimePlatform.LinuxPlayer;

            private static void Postfix()
            {
                if ( !isLinux || !Main.enabled || !Main.settings.fixLinuxScrolling )
                {
                    return;
                }

                if ( Event.current.type == EventType.ScrollWheel )
                {
                    Vector2 screenPos = new Vector2( Input.mousePosition.x, Screen.height - Input.mousePosition.y );
                    Event.current.mousePosition = GUIUtility.ScreenToGUIPoint( screenPos );
                }
            }
        }
    }
}
