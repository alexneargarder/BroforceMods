using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Randomizer_Mod
{
    public class RandomizedUnit : MonoBehaviour
    {
        public static bool IsRandomized( Component component )
        {
            return component != null && component.GetComponent<RandomizedUnit>() != null;
        }
    }

    [HarmonyPatch( typeof( MapController ), "SpawnMook_Networked" )]
    internal static class MapController_SpawnMook_Networked
    {
        public static System.Random rnd = new System.Random();

        public static Mook getRandomMookPrefab()
        {
            Mook mookPrefab = null;

            double enemyConvertChance = rnd.NextDouble() * 100;

            if ( enemyConvertChance > Main.settings.summonedEnemyPercent || Map_PlaceDoodad.mapInstance == null )
            {
                return mookPrefab;
            }

            float normalWeight = Main.settings.enableNormalSummoned && Main.settings.enabledNormal.Count > 0 ? Main.settings.normalEnemyPercent : 0f;
            float bossWeight = Main.settings.enableBossSummoned && Main.settings.enabledBosses.Count > 0 ? Main.settings.bossPercent : 0f;
            double enemyType = rnd.NextDouble() * ( normalWeight + bossWeight );

            if ( Main.settings.DEBUG )
            {
                enemyType = Main.settings.debugMookTypeSummoned < Main.normalList.Length ? 0 : (int)( Main.settings.normalEnemyPercent + 1 );
            }

            if ( normalWeight > 0 && enemyType < normalWeight )
            {
                int num = rnd.Next( 0, Main.settings.enabledNormal.Count );
                num = Main.settings.enabledNormal[num];

                if ( Main.settings.DEBUG )
                {
                    num = Main.settings.debugMookTypeSummoned;
                }

                switch ( num )
                {
                    // Mooks
                    case 0:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.mook as Mook;
                        break;
                    case 1:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.mookSuicide as Mook;
                        break;
                    case 2:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.mookBigGuy as Mook;
                        break;
                    case 3:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.mookSuicideBigGuy as Mook;
                        break;
                    case 4:
                        mookPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.mookBigGuyStrong.GetComponent<Mook>();
                        break;
                    case 5:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.mookBigGuyElite as Mook;
                        break;
                    case 6:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.mookScout as Mook;
                        break;
                    case 7:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.mookRiotShield as Mook;
                        break;
                    case 8:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.mookArmoured as Mook;
                        break;
                    case 9:
                        mookPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.mechBrown.GetComponent<Mook>();
                        break;
                    case 10:
                        mookPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.mookJetpack;
                        break;
                    case 11:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.mookGrenadier as Mook;
                        break;
                    case 12:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.mookBazooka as Mook;
                        break;
                    case 13:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.mookJetpackBazooka as Mook;
                        break;
                    case 14:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.mookNinja as Mook;
                        break;
                    case 15:
                        mookPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.treasureMook.GetComponent<Mook>();
                        break;
                    case 16:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.mookDog as Mook;
                        break;
                    case 17:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.skinnedMook as Mook;
                        break;
                    case 18:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.mookGeneral as Mook;
                        break;
                    case 19:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.mookAlarmist as Mook;
                        break;
                    case 20:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.mookStrong as Mook;
                        break;
                    case 21:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.mookScientist as Mook;
                        break;
                    case 22:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.snake as Mook;
                        break;
                    // Satan
                    case 23:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.satan as Mook;
                        break;
                    // Aliens
                    case 24:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.alienFaceHugger as Mook;
                        break;
                    case 25:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.alienXenomorph as Mook;
                        break;
                    case 26:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.alienBrute as Mook;
                        break;
                    case 27:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.alienBaneling as Mook;
                        break;
                    case 28:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.alienMosquito as Mook;
                        break;
                    case 29:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.mookXenomorphBrainbox as Mook;
                        break;
                    // HellDog
                    case 30:
                        mookPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.hellEnemies[0].GetComponent<Mook>();
                        break;
                    // ZMookUndead
                    case 31:
                        mookPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.hellEnemies[1].GetComponent<Mook>();
                        break;
                    // ZMookUndeadStartDead
                    case 32:
                        mookPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.hellEnemies[2].GetComponent<Mook>();
                        break;
                    // ZMookWarlock
                    case 33:
                        mookPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.hellEnemies[3].GetComponent<Mook>();
                        break;
                    // ZMookHellBoomer
                    case 34:
                        mookPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.hellEnemies[4].GetComponent<Mook>();
                        break;
                    // ZMookUndeadSuicide
                    case 35:
                        mookPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.hellEnemies[5].GetComponent<Mook>();
                        break;
                    // ZHellBigGuy
                    case 36:
                        mookPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.hellEnemies[6].GetComponent<Mook>();
                        break;
                    // Lost Soul
                    case 37:
                        mookPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.hellEnemies[8].GetComponent<Mook>();
                        break;
                    // ZMookHellSoulCatcher
                    case 38:
                        mookPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.hellEnemies[10].GetComponent<Mook>();
                        break;
                }
            }
            else if ( bossWeight > 0 && enemyType < normalWeight + bossWeight )
            {
                int num = rnd.Next( 0, Main.settings.enabledBosses.Count );
                num = Main.settings.enabledBosses[num];

                if ( Main.settings.DEBUG )
                {
                    num = Main.settings.debugMookTypeSummoned - Main.normalList.Length;
                }

                switch ( num )
                {
                    case 0:
                        mookPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.satanMiniboss.GetComponent<Mook>();
                        break;
                    case 1:
                        mookPrefab = Map_PlaceDoodad.mapInstance.activeTheme.mookDolfLundgren as Mook;
                        break;
                }
            }

            return mookPrefab;
        }

        public static void Prefix( ref Mook mookPrefab, float x, float y, float xI, float yI, bool tumble, bool useParachuteDelay, bool useParachute, bool onFire, bool isAlert,
            out bool __state )
        {
            __state = false;
            if ( !Main.enabled || !Main.settings.enableSpawnedEnemiesRandomization )
            {
                return;
            }

            if ( !( mookPrefab is TankBroTank || mookPrefab is MookArmouredGuy ) )
            {
                Mook replacePrefab = getRandomMookPrefab();
                if ( replacePrefab != null )
                {
                    // NetworkedInstantiate returns null for prefabs missing from this list
                    if ( InstantiationController.GetPrefabIndex( replacePrefab.gameObject ) < 0 )
                    {
                        InstantiationController.PrefabList.Add( replacePrefab.gameObject );
                    }
                    mookPrefab = replacePrefab;
                    __state = true;
                }
            }
        }

        public static void Postfix( Mook __result, bool __state )
        {
            if ( __state && __result != null )
            {
                __result.gameObject.AddComponent<RandomizedUnit>();
            }
        }
    }

    [HarmonyPatch( typeof( MapController ), "SpawnMook_Local" )]
    internal static class MapController_SpawnMook_Local
    {
        public static void Prefix( ref Mook mookPrefab, float x, float y, float xI, float yI, bool tumble, bool useParachuteDelay, bool useParachute, bool onFire, bool isAlert,
            out bool __state )
        {
            __state = false;
            if ( !Main.enabled || !Main.settings.enableSpawnedEnemiesRandomization )
            {
                return;
            }

            Mook replacePrefab = MapController_SpawnMook_Networked.getRandomMookPrefab();
            if ( replacePrefab != null )
            {
                mookPrefab = replacePrefab;
                __state = true;
            }
        }

        public static void Postfix( Mook __result, bool __state )
        {
            if ( __state && __result != null )
            {
                __result.gameObject.AddComponent<RandomizedUnit>();
            }
        }
    }

    [HarmonyPatch( typeof( CharacterAction ), "GetCurrentCommand", typeof( int ) )]
    internal static class CharacterAction_GetCurrentCommand_Patch
    {
        public static void Postfix( CharacterAction __instance, int characterIndex, ref CharacterCommand __result )
        {
            Unit unit = __instance.characters[characterIndex];
            if ( Main.enabled && __result != null && RandomizedUnit.IsRandomized( unit ) && unit.GetComponent<PathAgent>() == null &&
                 ( __result.type == CharacterCommandType.Move || __result.aiCommandType == EnemyActionType.FollowPath ) )
            {
                // The game ends an AI order as soon as its action has run out
                __result = new CharacterCommand { type = CharacterCommandType.AICommand, target = new GridPoint(), maxTime = 0f };
            }
        }
    }

    // Entering either fight undoes what the level did at an earlier death
    [HarmonyPatch( typeof( TriggerManager ), "ExecuteTrigger_Local" )]
    internal static class TriggerManager_ExecuteTrigger_Local_Patch
    {
        public static void Prefix( Trigger trigger )
        {
            if ( !Main.enabled || ( trigger.name != "Activate Worms" && trigger.name != "Brute Fight" ) )
            {
                return;
            }

            foreach ( Trigger death in TriggerManager.Triggers.Values )
            {
                bool belongs = trigger.name == "Brute Fight" ? death.tag == "Brute" : death.tag == "Worm1" || death.tag == "Worm2";
                if ( belongs && death.type == TriggerType.Entity && death.hasBeenTriggered && Map_PlaceDoodad.swappedTags.Contains( death.tag ) )
                {
                    trigger.actions.RemoveAll( undoing => death.actions.Exists( done => undoing.Info.type == done.Info.type &&
                                                                                        ( undoing.Info as VariableActionInfo )?.variableName ==
                                                                                        ( done.Info as VariableActionInfo )?.variableName ) );
                }
            }
        }
    }

    [HarmonyPatch( typeof( HellDogEgg ), "MakeEffects" )]
    internal static class HellDogEgg_MakeEffects
    {
        public static bool Prefix( HellDogEgg __instance, float x, float y, Vector3 hitNormal )
        {
            if ( !Main.enabled )
            {
                return true;
            }

            Mook hatched = MapController.SpawnMook_Networked( __instance.hellDogPrefab, x, y, 20f * hitNormal.x, 20f * hitNormal.y, true, false, false, false, false );
            // Only a Hellhound can grow from the egg, the original throws on anything else
            HellDog hellDog = hatched as HellDog;
            if ( hellDog != null )
            {
                Networking.Networking.RPC( PID.TargetAll, new RpcSignature( hellDog.GrowFromEgg ), true );
            }
            return false;
        }
    }

    [HarmonyPatch( typeof( Map ), "PlaceDoodad" )]
    internal static class Map_PlaceDoodad
    {
        private static readonly System.Random rnd = new System.Random();
        private const int NUMWORMS = 5;
        private const int NUMBOSSES = 2;
        private const int NUMLARGEBOSSES = 4;

        // A dead unit's own mark is gone once the game destroys it
        public static readonly HashSet<string> swappedTags = new HashSet<string>();

        public static Map mapInstance;

        public static bool Prefix( Map __instance, ref DoodadInfo doodad, ref GameObject __result, out DoodadInfo __state )
        {
            __state = null;
            swappedTags.Remove( doodad.tag );
            if ( !Main.enabled )
            {
                return true;
            }

            mapInstance = __instance;

            if ( Main.settings.enableEnemyRandomization && ( doodad.type == DoodadType.Mook || doodad.type == DoodadType.Alien || doodad.type == DoodadType.HellEnemy ) &&
                 ( Main.settings.enableNormal || Main.settings.enableWorms || Main.settings.enableBosses || Main.settings.enableLargeBosses || Main.settings.enableVehicles ) )
            {
                GridPoint position = doodad.position - new GridPoint( Map.lastXLoadOffset, Map.lastYLoadOffset );
                if ( ( doodad.onlyInHardMode && !GameModeController.IsInHardMode() && !Map.isEditing ) || position.c < 0 || position.r < 0 || doodad.position.c >= Map.Width ||
                     doodad.position.r >= Map.Height )
                {
                    return true;
                }

                double enemyConvertChance = rnd.NextDouble() * 100;

                if ( enemyConvertChance > Main.settings.enemyPercent )
                {
                    return true;
                }

                Vector3 vector = new Vector3( (float)( position.c * 16 ), (float)( position.r * 16 ), 5f );

                TestVanDammeAnim original = null;

                float normalWeight = Main.settings.enableNormal && Main.settings.enabledNormal.Count > 0 ? Main.settings.normalEnemyPercent : 0f;
                float wormWeight = Main.settings.enableWorms && Main.settings.enabledWorms.Count > 0 ? Main.settings.wormPercent : 0f;
                float bossWeight = Main.settings.enableBosses && Main.settings.enabledBosses.Count > 0 ? Main.settings.bossPercent : 0f;
                float largeBossWeight = Main.settings.enableLargeBosses && Main.settings.enabledLargeBosses.Count > 0 ? Main.settings.largeBossPercent : 0f;
                float vehicleWeight = Main.settings.enableVehicles && Main.settings.enabledVehicles.Count > 0 ? Main.settings.vehiclePercent : 0f;
                double enemyType = rnd.NextDouble() * ( normalWeight + wormWeight + bossWeight + largeBossWeight + vehicleWeight );

                if ( !Main.settings.DEBUG )
                {
                    if ( normalWeight > 0 && enemyType < normalWeight )
                    {
                        int num = rnd.Next( 0, Main.settings.enabledNormal.Count );
                        num = Main.settings.enabledNormal[num];

                        switch ( num )
                        {
                            // Mooks
                            case 0:
                                original = __instance.activeTheme.mook;
                                break;
                            case 1:
                                original = __instance.activeTheme.mookSuicide;
                                break;
                            case 2:
                                original = __instance.activeTheme.mookBigGuy;
                                break;
                            case 3:
                                original = __instance.activeTheme.mookSuicideBigGuy;
                                break;
                            case 4:
                                __result = Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.mookBigGuyStrong, vector, Quaternion.identity ).gameObject;
                                break;
                            case 5:
                                original = __instance.activeTheme.mookBigGuyElite;
                                break;
                            case 6:
                                original = __instance.activeTheme.mookScout;
                                break;
                            case 7:
                                original = __instance.activeTheme.mookRiotShield;
                                break;
                            case 8:
                                original = __instance.activeTheme.mookArmoured;
                                break;
                            case 9:
                                __result = Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.mechBrown, vector, Quaternion.identity ).gameObject;
                                break;
                            case 10:
                                original = __instance.sharedObjectsReference.Asset.mookJetpack;
                                break;
                            case 11:
                                original = __instance.activeTheme.mookGrenadier;
                                break;
                            case 12:
                                original = __instance.activeTheme.mookBazooka;
                                break;
                            case 13:
                                original = __instance.activeTheme.mookJetpackBazooka;
                                break;
                            case 14:
                                original = __instance.activeTheme.mookNinja;
                                break;
                            case 15:
                                __result = Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.treasureMook, vector, Quaternion.identity ).gameObject;
                                break;
                            case 16:
                                original = __instance.activeTheme.mookDog;
                                break;
                            case 17:
                                original = __instance.activeTheme.skinnedMook;
                                break;
                            case 18:
                                original = __instance.activeTheme.mookGeneral;
                                break;
                            case 19:
                                original = __instance.activeTheme.mookAlarmist;
                                break;
                            case 20:
                                original = __instance.activeTheme.mookStrong;
                                break;
                            case 21:
                                original = __instance.activeTheme.mookScientist;
                                break;
                            case 22:
                                original = __instance.activeTheme.snake;
                                break;
                            // Satan
                            case 23:
                                original = __instance.activeTheme.satan;
                                break;
                            // Aliens
                            case 24:
                                original = __instance.activeTheme.alienFaceHugger;
                                break;
                            case 25:
                                original = __instance.activeTheme.alienXenomorph;
                                break;
                            case 26:
                                original = __instance.activeTheme.alienBrute;
                                break;
                            case 27:
                                original = __instance.activeTheme.alienBaneling;
                                break;
                            case 28:
                                original = __instance.activeTheme.alienMosquito;
                                break;
                            case 29:
                                original = __instance.activeTheme.mookXenomorphBrainbox;
                                break;
                            // HellDog
                            case 30:
                                __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[0], vector, Quaternion.identity );
                                break;
                            // ZMookUndead
                            case 31:
                                __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[1], vector, Quaternion.identity );
                                break;
                            // ZMookUndeadStartDead
                            case 32:
                                __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[2], vector, Quaternion.identity );
                                break;
                            // ZMookWarlock
                            case 33:
                                __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[3], vector, Quaternion.identity );
                                break;
                            // ZMookHellBoomer
                            case 34:
                                __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[4], vector, Quaternion.identity );
                                break;
                            // ZMookUndeadSuicide
                            case 35:
                                __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[5], vector, Quaternion.identity );
                                break;
                            // ZHellBigGuy
                            case 36:
                                __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[6], vector, Quaternion.identity );
                                break;
                            // Lost Soul
                            case 37:
                                vector.y += 5;
                                __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[8], vector, Quaternion.identity );
                                break;
                            // ZMookHellSoulCatcher
                            case 38:
                                __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[10], vector, Quaternion.identity );
                                break;
                        }

                        if ( original != null )
                        {
                            __result = Object.Instantiate<TestVanDammeAnim>( original, vector, Quaternion.identity ).gameObject;
                        }
                    }
                    // Worms
                    else if ( wormWeight > 0 && enemyType < normalWeight + wormWeight )
                    {
                        int num = rnd.Next( 0, Main.settings.enabledWorms.Count );
                        num = Main.settings.enabledWorms[num];

                        switch ( num )
                        {
                            // Sandworm
                            case 0:
                                // Make sure we aren't replacing a boneworm or alien brute so we don't prevent a level end trigger
                                // This is only relevant for Campaign 15 Level 11 and Alien Challenge
                                if ( ( doodad.type == DoodadType.HellEnemy && ( doodad.variation == 12 || doodad.variation == 13 ) ) ||
                                     ( doodad.type == DoodadType.Alien && doodad.variation == 2 ) )
                                {
                                    return true;
                                }
                                else
                                {
                                    __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[7], vector, Quaternion.identity );
                                }
                                break;
                            // Boneworm
                            case 1:
                                __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[12], vector, Quaternion.identity );
                                break;
                            // Boneworm Behind
                            case 2:
                                __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[13], vector, Quaternion.identity );
                                break;
                            // Alien Worm
                            case 3:
                                __result =
                                    ( Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.alienMinibossSandWorm, vector, Quaternion.identity ) as
                                        AlienMinibossSandWorm ).gameObject;
                                break;
                            // Alien Facehugger Worm
                            case 4:
                                __result =
                                    ( Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.alienSandWormFacehuggerSpitter, vector, Quaternion.identity ) as
                                        AlienMinibossSandWorm ).gameObject;
                                break;
                            // Alien Facehugger Worm Behind
                            case 5:
                                __result =
                                    ( Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.alienSandWormFacehuggerSpitterBehind, vector, Quaternion.identity ) as
                                        AlienMinibossSandWorm ).gameObject;
                                break;
                        }
                    }
                    // Bosses
                    else if ( bossWeight > 0 && enemyType < normalWeight + wormWeight + bossWeight )
                    {
                        int num = rnd.Next( 0, Main.settings.enabledBosses.Count );
                        num = Main.settings.enabledBosses[num];


                        switch ( num )
                        {
                            case 0:
                                SatanMiniboss satanMiniboss =
                                    Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.satanMiniboss, vector, Quaternion.identity ) as SatanMiniboss;
                                if ( satanMiniboss != null )
                                {
                                    __result = satanMiniboss.gameObject;
                                }
                                break;
                            case 1:
                                __result = Object.Instantiate<TestVanDammeAnim>( __instance.activeTheme.mookDolfLundgren, vector, Quaternion.identity ).gameObject;
                                break;

                        }
                    }
                    // Large Bosses
                    else if ( largeBossWeight > 0 && enemyType < normalWeight + wormWeight + bossWeight + largeBossWeight )
                    {
                        int num = rnd.Next( 0, Main.settings.enabledLargeBosses.Count );
                        num = Main.settings.enabledLargeBosses[num];

                        switch ( num )
                        {
                            case 0:
                                __result = Object.Instantiate<Unit>( __instance.activeTheme.mookMammothTank, vector, Quaternion.identity ).gameObject;
                                break;
                            case 1:
                                __result = Object.Instantiate<Unit>( __instance.activeTheme.mookKopterMiniBoss, vector, Quaternion.identity ).gameObject;
                                break;
                            case 2:
                                __result = Object.Instantiate<Unit>( __instance.activeTheme.goliathMech, vector, Quaternion.identity ).gameObject;
                                break;
                            // Large Alien Worm
                            case 3:
                                __result =
                                    ( Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.alienGiantSandWormBoss, vector, Quaternion.identity ) as
                                        AlienMinibossSandWorm ).gameObject;
                                break;
                        }
                    }
                    // Vehicles
                    else if ( vehicleWeight > 0 && enemyType < normalWeight + wormWeight + bossWeight + largeBossWeight + vehicleWeight )
                    {
                        int num = rnd.Next( 0, Main.settings.enabledVehicles.Count );
                        num = Main.settings.enabledVehicles[num];

                        switch ( num )
                        {
                            case 0:
                                __result = Object.Instantiate<Unit>( __instance.activeTheme.mookTankMookLauncher, vector, Quaternion.identity ).gameObject;
                                break;
                            case 1:
                                __result = Object.Instantiate<Unit>( __instance.activeTheme.mookTankCannon, vector, Quaternion.identity ).gameObject;
                                break;
                            case 2:
                                __result = Object.Instantiate<Unit>( __instance.activeTheme.mookTankRockets, vector, Quaternion.identity ).gameObject;
                                break;
                            case 3:
                                __result = Object.Instantiate<Unit>( __instance.activeTheme.mookArtilleryTruck, vector, Quaternion.identity ).gameObject;
                                break;
                            case 4:
                                __result = Object.Instantiate<Unit>( __instance.activeTheme.mookBlimp, vector, Quaternion.identity ).gameObject;
                                break;
                            case 5:
                                __result = Object.Instantiate<Unit>( __instance.activeTheme.mookDrillCarrier, vector, Quaternion.identity ).gameObject;
                                break;
                            case 6:
                                __result = Object.Instantiate<Unit>( __instance.activeTheme.mookTruck, vector, Quaternion.identity ).gameObject;
                                break;
                            case 7:
                                __result = Object.Instantiate<Unit>( __instance.activeTheme.sandbag, vector, Quaternion.identity ).gameObject;
                                break;
                            case 8:
                                __result = Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.mookMotorBike, vector, Quaternion.identity ).gameObject;
                                break;
                            case 9:
                                __result = Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.mookMotorBikeNuclear, vector, Quaternion.identity ).gameObject;
                                break;
                            case 10:
                                __result = Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.mookDumpTruck, vector, Quaternion.identity ).gameObject;
                                break;
                        }
                    }
                }
                else
                {
                    switch ( Main.settings.debugMookType )
                    {
                        case 0:
                            original = __instance.activeTheme.mook;
                            break;
                        case 1:
                            original = __instance.activeTheme.mookSuicide;
                            break;
                        case 2:
                            original = __instance.activeTheme.mookRiotShield;
                            break;
                        case 3:
                            original = __instance.activeTheme.mookBigGuy;
                            break;
                        case 4:
                            original = __instance.activeTheme.mookScout;
                            break;
                        case 5:
                            original = __instance.activeTheme.mookDog;
                            break;
                        case 6:
                            original = __instance.activeTheme.mookArmoured;
                            break;
                        case 7:
                            original = __instance.activeTheme.mookGrenadier;
                            break;
                        case 8:
                            original = __instance.activeTheme.mookBazooka;
                            break;
                        case 9:
                            original = __instance.activeTheme.mookNinja;
                            break;
                        case 10:
                            original = __instance.sharedObjectsReference.Asset.mookJetpack;
                            break;
                        case 11:
                            original = __instance.activeTheme.mookXenomorphBrainbox;
                            break;
                        case 12:
                            original = __instance.activeTheme.skinnedMook;
                            break;
                        case 13:
                            original = __instance.activeTheme.mookGeneral;
                            break;
                        // Satan
                        case 14:
                            original = __instance.activeTheme.satan;
                            break;
                        // Aliens
                        case 15:
                            original = __instance.activeTheme.alienFaceHugger;
                            break;
                        case 16:
                            original = __instance.activeTheme.alienXenomorph;
                            break;
                        case 17:
                            original = __instance.activeTheme.alienBrute;
                            break;
                        case 18:
                            original = __instance.activeTheme.alienBaneling;
                            break;
                        case 19:
                            original = __instance.activeTheme.alienMosquito;
                            break;
                        // HellDog
                        case 20:
                            __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[0], vector, Quaternion.identity );
                            break;
                        // ZMookUndead
                        case 21:
                            __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[1], vector, Quaternion.identity );
                            break;
                        // ZMookUndeadStartDead
                        case 22:
                            __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[2], vector, Quaternion.identity );
                            break;
                        // ZMookWarlock
                        case 23:
                            __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[3], vector, Quaternion.identity );
                            break;
                        // ZMookHellBoomer
                        case 24:
                            __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[4], vector, Quaternion.identity );
                            break;
                        // ZMookUndeadSuicide
                        case 25:
                            __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[5], vector, Quaternion.identity );
                            break;
                        // ZHellBigGuy
                        case 26:
                            __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[6], vector, Quaternion.identity );
                            break;
                        // Lost Soul
                        case 27:
                            vector.y += 5;
                            __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[8], vector, Quaternion.identity );
                            break;
                        // ZMookHellSoulCatcher
                        case 28:
                            __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[10], vector, Quaternion.identity );
                            break;
                        // Sandworm
                        case 29:
                            __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[7], vector, Quaternion.identity );
                            break;
                        // Boneworm
                        case 30:
                            __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[12], vector, Quaternion.identity );
                            break;
                        // Boneworm Behind
                        case 31:
                            __result = Object.Instantiate<GameObject>( __instance.sharedObjectsReference.Asset.hellEnemies[13], vector, Quaternion.identity );
                            break;
                        // Alien Worm
                        case 32:
                            __result =
                                ( Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.alienMinibossSandWorm, vector, Quaternion.identity ) as AlienMinibossSandWorm )
                                .gameObject;
                            break;
                        // Alien Facehugger Worm
                        case 33:
                            __result =
                                ( Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.alienSandWormFacehuggerSpitter, vector, Quaternion.identity ) as
                                    AlienMinibossSandWorm ).gameObject;
                            break;
                        // Alien Facehugger Worm Behind
                        case 34:
                            __result =
                                ( Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.alienSandWormFacehuggerSpitterBehind, vector, Quaternion.identity ) as
                                    AlienMinibossSandWorm ).gameObject;
                            break;
                        case 35:
                            SatanMiniboss satanMiniboss =
                                Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.satanMiniboss, vector, Quaternion.identity ) as SatanMiniboss;
                            if ( satanMiniboss != null )
                            {
                                __result = satanMiniboss.gameObject;
                            }
                            break;
                        case 36:
                            __result = Object.Instantiate<TestVanDammeAnim>( __instance.activeTheme.mookDolfLundgren, vector, Quaternion.identity ).gameObject;
                            break;
                        case 37:
                            __result = Object.Instantiate<Unit>( __instance.activeTheme.mookMammothTank, vector, Quaternion.identity ).gameObject;
                            break;
                        case 38:
                            __result = Object.Instantiate<Unit>( __instance.activeTheme.mookKopterMiniBoss, vector, Quaternion.identity ).gameObject;
                            break;
                        case 39:
                            __result = Object.Instantiate<Unit>( __instance.activeTheme.goliathMech, vector, Quaternion.identity ).gameObject;
                            break;
                        // Large Alien Worm
                        case 40:
                            __result =
                                ( Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.alienGiantSandWormBoss, vector, Quaternion.identity ) as AlienMinibossSandWorm )
                                .gameObject;
                            break;
                        case 41:
                            original = __instance.activeTheme.evilAgent; // Glitchy textures
                            break;
                        case 42:
                            original = __instance.activeTheme.mookMortar; // Fake enemy used for summoning mortar strikes it appears
                            break;
                        case 43:
                            original = __instance.activeTheme.mookJetpackBazooka;
                            break;
                        case 44:
                            original = __instance.activeTheme.mookAlarmist; // Ends the level if you kill him next to checkpoint
                            break;
                        case 45:
                            original = __instance.activeTheme.mookStrong;
                            break;
                        case 46:
                            original = __instance.activeTheme.mookBigGuyElite;
                            break;
                        case 47:
                            original = __instance.activeTheme.mookScientist;
                            break;
                        case 48:
                            original = __instance.activeTheme.mookSuicideBigGuy;
                            break;
                        case 49:
                            original = __instance.activeTheme.snake;
                            break;
                        case 50:
                            __result = Object.Instantiate<Unit>( __instance.activeTheme.mookTankMookLauncher, vector, Quaternion.identity ).gameObject;
                            break;
                        case 51:
                            __result = Object.Instantiate<Unit>( __instance.activeTheme.mookTankCannon, vector, Quaternion.identity ).gameObject;
                            break;
                        case 52:
                            __result = Object.Instantiate<Unit>( __instance.activeTheme.mookTankRockets, vector, Quaternion.identity ).gameObject;
                            break;
                        case 53:
                            __result = Object.Instantiate<Unit>( __instance.activeTheme.mookArtilleryTruck, vector, Quaternion.identity ).gameObject;
                            break;
                        case 54:
                            __result = Object.Instantiate<Unit>( __instance.activeTheme.mookBlimp, vector, Quaternion.identity ).gameObject;
                            break;
                        case 55:
                            __result = Object.Instantiate<Unit>( __instance.activeTheme.mookDrillCarrier, vector, Quaternion.identity ).gameObject;
                            break;
                        case 56:
                            __result = Object.Instantiate<Unit>( __instance.activeTheme.mookTruck, vector, Quaternion.identity ).gameObject;
                            break;
                        case 57:
                            __result = Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.mechBrown, vector, Quaternion.identity ).gameObject;
                            break;
                        case 58:
                            __result = Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.treasureMook, vector, Quaternion.identity ).gameObject;
                            break;
                        case 59:
                            __result = Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.mookBigGuyStrong, vector, Quaternion.identity ).gameObject;
                            break;
                        case 60:
                            __result = Object.Instantiate<Unit>( __instance.activeTheme.sandbag, vector, Quaternion.identity ).gameObject;
                            break;
                        case 61:
                            __result = Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.mookMotorBike, vector, Quaternion.identity ).gameObject;
                            break;
                        case 62:
                            __result = Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.mookMotorBikeNuclear, vector, Quaternion.identity ).gameObject;
                            break;
                        case 63:
                            __result = Object.Instantiate<Unit>( __instance.sharedObjectsReference.Asset.mookDumpTruck, vector, Quaternion.identity ).gameObject;
                            break;
                    }

                    if ( original != null )
                    {
                        __result = Object.Instantiate<TestVanDammeAnim>( original, vector, Quaternion.identity ).gameObject;
                    }
                }

                if ( __result != null )
                {
                    __result.AddComponent<RandomizedUnit>();
                    swappedTags.Add( doodad.tag );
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
            }
            else if ( ( doodad.type == DoodadType.AmmoCrate || doodad.type == DoodadType.Crate ) && Main.settings.enableAmmoRandomization &&
                      Main.settings.enabledAmmoTypes.Count > 0 )
            {
                if ( Main.settings.ammoRandomizationPercent > rnd.NextDouble() * 100 )
                {
                    // The game places the same DoodadInfo again on every restart of the level
                    __state = doodad;
                    doodad = new DoodadInfo( doodad ) { type = DoodadType.AmmoCrate };
                    doodad.variation = Main.settings.enabledAmmoTypes[rnd.Next( 0, Main.settings.enabledAmmoTypes.Count )];
                }
            }

            return true;
        }

        public static void Postfix( GameObject __result, DoodadInfo __state )
        {
            if ( __state != null )
            {
                __state.entity = __result;
            }
        }
    }

    // Worms stand on the large objects' layer while a level's elevators look for the ground
    [HarmonyPatch( typeof( Elevator ), "Start" )]
    internal static class Elevator_Start_Patch
    {
        public static void Prefix( out LayerMask __state )
        {
            __state = Map.groundLayer;
            if ( Main.enabled )
            {
                Map.groundLayer = Map.groundLayerStrict;
            }
        }

        public static void Postfix( LayerMask __state )
        {
            Map.groundLayer = __state;
        }
    }

    [HarmonyPatch( typeof( Map ), "PlaceGround" )]
    internal static class Map_PlaceGround
    {
        private static readonly System.Random rnd = new System.Random();

        public static Block getRandomBlockPrefab()
        {
            Block blockPrefab = null;

            if ( Map_PlaceDoodad.mapInstance != null )
            {
                int ammoType = rnd.Next( 0, Main.settings.enabledAmmoTypes.Count );

                switch ( Main.settings.enabledAmmoTypes[ammoType] )
                {
                    case 0:
                        blockPrefab = Map_PlaceDoodad.mapInstance.activeTheme.crateAmmo;
                        break;
                    case 1:
                        blockPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.crateTimeCop;
                        break;
                    case 2:
                        blockPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.crateRCCar;
                        break;
                    case 3:
                        blockPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.crateAirstrike;
                        break;
                    case 4:
                        blockPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.crateMechDrop;
                        break;
                    case 5:
                        blockPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.crateAlienPheromonesDrop;
                        break;
                    case 6:
                        blockPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.crateSteroids;
                        break;
                    case 7:
                        blockPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.cratePiggy;
                        break;
                    case 8:
                        blockPrefab = Map_PlaceDoodad.mapInstance.sharedObjectsReference.Asset.cratePerk;
                        break;
                }
            }

            return blockPrefab;
        }

        public static bool Prefix( Map __instance, ref GroundType placeGroundType, ref int x, ref int y, ref Block[,] newBlocks, ref bool addToRegistry, ref Block __result,
            ref GroundType[,] ___groundTypes, ref Block ___currentBlock )
        {
            if ( !Main.enabled )
            {
                return true;
            }

            if ( Main.settings.enableCratesTurningIntoAmmo && Main.settings.enabledAmmoTypes.Count > 0 && placeGroundType == GroundType.WoodenBlock &&
                 Main.settings.cratesToAmmoPercent > rnd.NextDouble() * 100 )
            {
                Map_PlaceDoodad.mapInstance = __instance;

                Vector3 vector = new Vector3( (float)( x * 16 ), (float)( y * 16 ), 5f );
                Block currentBlock = Object.Instantiate<Block>( getRandomBlockPrefab(), vector, Quaternion.identity );
                if ( placeGroundType != GroundType.Cage && ( placeGroundType != GroundType.AlienFlesh || newBlocks != Map.backGroundBlocks ) )
                {
                    newBlocks[x, y] = currentBlock;
                    ___groundTypes[x, y] = placeGroundType;
                }
                if ( currentBlock != null )
                {
                    currentBlock.OnSpawned();
                    if ( currentBlock.groundType == GroundType.Earth && currentBlock.size == 2 )
                    {
                        Map.SetBlockEmpty( newBlocks[x + 1, y], x + 1, y );
                        newBlocks[x + 1, y] = currentBlock;
                        Map.SetBlockEmpty( newBlocks[x, y - 1], x, y - 1 );
                        newBlocks[x, y - 1] = currentBlock;
                        Map.SetBlockEmpty( newBlocks[x + 1, y - 1], x + 1, y - 1 );
                        newBlocks[x + 1, y - 1] = currentBlock;
                    }
                }
                if ( currentBlock != null )
                {
                    currentBlock.transform.parent = __instance.transform;
                    __result = currentBlock;
                    ___currentBlock = currentBlock;
                }
                return false;
            }
            return true;
        }
    }

    // Makes satan death field spawn when he dies
    [HarmonyPatch( typeof( SatanMiniboss ), "AnimateDeath" )]
    internal static class SatanMiniboss_AnimateDeath
    {
        public static void Prefix( SatanMiniboss __instance )
        {
            if ( !Main.enabled || !Main.settings.enableDeathField || !RandomizedUnit.IsRandomized( __instance ) )
            {
                return;
            }

            __instance.primedToSelfDestruct = true;
        }
    }


    // Allows disabling Dolph Lundgren's instant win
    [HarmonyPatch( typeof( DolphLundrenSoldier ), "Gib" )]
    internal static class DolphLundrenSoldier_Gib
    {
        public static void Prefix( DolphLundrenSoldier __instance )
        {
            if ( !Main.enabled || Main.settings.enableInstantWin || !RandomizedUnit.IsRandomized( __instance ) )
            {
                return;
            }

            Main.ignoreNextWin = true;
        }
    }

    // Allows disabling Terrorkopter and MammothTank instant wins
    [HarmonyPatch( typeof( MinibossEndCheck ), "Update" )]
    internal static class MinibossEndCheck_Update
    {
        public static void Prefix( MinibossEndCheck __instance, Unit ___miniBossUnit, int ___explosionDeathCount, ref float ___explosionDeathCounter )
        {
            if ( !Main.enabled || Main.settings.enableInstantWin || !RandomizedUnit.IsRandomized( __instance ) )
            {
                return;
            }

            if ( ___miniBossUnit.health <= 0 )
            {
                if ( ___explosionDeathCount > 0 )
                {

                    if ( ___explosionDeathCounter + Time.deltaTime > 0.33f )
                    {

                        if ( ___explosionDeathCount - 1 <= 0 )
                        {
                            Main.ignoreNextWin = true;
                        }
                    }
                }

            }

        }

        public static void Postfix( MinibossEndCheck __instance, int ___explosionDeathCount )
        {
            if ( !Main.enabled || Main.settings.enableInstantWin || !RandomizedUnit.IsRandomized( __instance ) || ___explosionDeathCount > 0 )
            {
                return;
            }

            __instance.enabled = false;
            if ( BossCamera.MayRelease( __instance ) )
            {
                SortOfFollow.ControlledByTriggerAction = false;
            }
        }
    }

    // Allows disabling GoliathMech instant win
    [HarmonyPatch( typeof( GoliathMech ), "Death" )]
    internal static class GoliathMech_Death
    {
        public static void Prefix( GoliathMech __instance )
        {
            if ( !Main.enabled || Main.settings.enableInstantWin || !RandomizedUnit.IsRandomized( __instance ) )
            {
                return;
            }

            __instance.SetCausesLevelVictory( false );
        }
    }

    // Checks if we need to skip this win because it was from a miniboss death
    [HarmonyPatch( typeof( GameModeController ), "LevelFinish" )]
    internal static class GameModeController_LevelFinish
    {
        public static bool Prefix()
        {
            if ( !Main.enabled || !Main.ignoreNextWin )
            {
                return true;
            }

            Main.ignoreNextWin = false;

            return false;
        }
    }

    // An exit area wins the level again after a boss's death has, which would skip the next level
    [HarmonyPatch( typeof( GameModeController ), "DetermineLevelOutcome" )]
    internal static class GameModeController_DetermineLevelOutcome_Patch
    {
        private static GameModeController wonLevel;

        public static bool Prefix( GameModeController __instance, LevelResult ___levelResult, ref float ___switchLevelDelay )
        {
            if ( !Main.enabled || wonLevel != __instance || ___levelResult != LevelResult.Success )
            {
                return true;
            }

            Map.ClearSuperCheckpointStatus();
            if ( __instance.switchSilently )
            {
                // The game's wait after a silent ending, unless the next level is already closer
                ___switchLevelDelay = Mathf.Min( ___switchLevelDelay, 2f );
            }

            return false;
        }

        public static void Postfix( GameModeController __instance, LevelResult ___levelResult )
        {
            if ( Main.enabled && Main.settings.enableInstantWin && GameModeController.GameMode == GameMode.Campaign && ___levelResult == LevelResult.Success )
            {
                wonLevel = __instance;
            }
        }
    }

    // The map gives a won place's pickup again if the save lacks it, but names another temple's flex for Muscle Temple 4
    [HarmonyPatch( typeof( WorldMapProgressController ), "CheckProgressDiscrepancies" )]
    internal static class WorldMapProgressController_CheckProgressDiscrepancies_Patch
    {
        public static void Postfix()
        {
            if ( Main.enabled && WorldMapProgressController.currentProgress.GetTerritoryProgress( "chileTerrainMuscle" ).state == TerritoryState.Liberated )
            {
                PlayerProgress.UnlockPickupable( PickupType.FlexTeleport );
            }
        }
    }

    // Enables all pickup powers if setting is checked
    [HarmonyPatch( typeof( PlayerProgress ), "GetUnlockedFlexPickups" )]
    internal static class PlayerProgress_GetUnlockedFlexPickups
    {
        public static bool Prefix( ref List<PickupType> __result )
        {
            if ( !Main.enabled || !Main.settings.unlockAllFlexPowers )
            {
                return true;
            }

            __result = new List<PickupType>();

            __result.Add( PickupType.FlexAirJump );
            __result.Add( PickupType.FlexGoldenLight );
            __result.Add( PickupType.FlexInvulnerability );
            __result.Add( PickupType.FlexTeleport );

            return false;
        }
    }
}
