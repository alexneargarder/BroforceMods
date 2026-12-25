using System.Collections.Generic;
using HarmonyLib;

namespace IronBro_Multiplayer_Mod
{
    [HarmonyPatch( typeof( GameModeController ), "AllowPlayerDropIn", MethodType.Getter )]
    internal static class GameModeController_AllowPlayerDropIn_Patch
    {
        public static void Postfix( GameModeController __instance, ref bool __result )
        {
            if ( !Main.enabled )
            {
                return;
            }
            __result = HeroController.InstanceExists && ( GameModeController.GameMode == GameMode.DeathMatch || GameModeController.GameMode == GameMode.Campaign ||
                                                          GameModeController.GameMode == GameMode.ExplosionRun || GameModeController.IsHardcoreMode ||
                                                          ( GameModeController.GameMode == GameMode.Race && false ) );
        }
    }

    [HarmonyPatch( typeof( GameModeController ), "LevelFinish" )]
    internal static class GameModeController_LevelFinish_Patch
    {
        public static bool Prefix( GameModeController __instance, LevelResult result )
        {
            if ( !Main.enabled || !Main.settings.helicopterWait )
            {
                return true;
            }

            if ( result != LevelResult.Success || HeroController.GetPlayersOnHelicopterAmount() == 0 )
            {
                return true;
            }

            if ( HeroController.GetPlayersOnHelicopterAmount() == HeroController.GetPlayersAliveCount() )
            {
                Helicopter_Leave_Patch.attachCalled = false;
                // Null on portal levels
                if ( Main.heli != null )
                {
                    Main.heli.Leave();
                }
                return true;
            }
            else
            {
                Main.control = __instance;
                return false;
            }


        }
    }

    [HarmonyPatch( typeof( HeroController ), "AttachHeroToHelicopter" )]
    internal static class HeroController_AttachHeroToHelicopter_Patch
    {
        // The RPC runs heli.Leave() before the hero is aboard, and AttachToHelicopter only runs on the boarding player's machine
        public static void Prefix( TestVanDammeAnim hero, Helicopter heli )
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

        public static void Postfix( TestVanDammeAnim hero, Helicopter heli, bool startExplosions )
        {
            // startExplosions is false on HelicopterFake and trigger-won levels, where boarding doesn't finish the level
            if ( !Main.enabled || !Main.settings.helicopterWait || hero == null || heli == null || !startExplosions )
            {
                return;
            }

            HeroController_Update_Patch.playerArrived = true;
            Main.FinishLevelIfAllAboard();
        }
    }

    [HarmonyPatch( typeof( TestVanDammeAnim ), "AttachToHelicopter" )]
    internal static class TestVanDammeAnim_AttachToHelicopter_Patch
    {
        public static void Prefix( TestVanDammeAnim __instance )
        {
            Helicopter_Leave_Patch.attachCalled = true;
        }
    }

    [HarmonyPatch( typeof( Helicopter ), "Leave" )]
    internal static class Helicopter_Leave_Patch
    {
        public static bool attachCalled = false;

        public static bool Prefix( Helicopter __instance )
        {
            if ( !Main.enabled || !Main.settings.helicopterWait )
            {
                return true;
            }

            if ( HeroController.GetPlayersOnHelicopterAmount() == HeroController.GetPlayersAliveCount() || ( HeroController.GetPlayersOnHelicopterAmount() == 0 && !attachCalled ) )
            {
                return true;
            }
            else
            {
                Main.heli = __instance;
                return false;
            }
        }
    }

    [HarmonyPatch( typeof( Map ), "Awake" )]
    internal static class Map_Awake_Patch
    {
        public static void Postfix()
        {
            Helicopter_Leave_Patch.attachCalled = false;
            HeroController_Update_Patch.playerArrived = false;
            Player_RemoveLife_Patch.lostBros.Clear();
            Main.heli = null;
        }
    }

    [HarmonyPatch( typeof( TestVanDammeAnim ), "SuckIntoPortal" )]
    internal static class TestVanDammeAnim_SuckIntoPortal_Patch
    {
        public static void Postfix( TestVanDammeAnim __instance )
        {
            if ( !Main.enabled || !Main.settings.helicopterWait )
            {
                return;
            }

            // IsOverFinish only sets this after calling LevelFinish and starting the level end explosions
            __instance.isOnHelicopter = true;
            HeroController_Update_Patch.playerArrived = true;
            Main.FinishLevelIfAllAboard();
        }
    }

    [HarmonyPatch( typeof( Map ), "StartLevelEndExplosions" )]
    internal static class Map_StartLevelEndExplosions_Patch
    {
        public static bool Prefix( Map __instance )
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
                Main.map = __instance;
                return false;
            }
        }
    }

    [HarmonyPatch( typeof( Player ), "RemoveLife" )]
    internal static class Player_RemoveLife_Patch
    {
        public static readonly Dictionary<string, int> lostBros = new Dictionary<string, int>();

        public static void Prefix( Player __instance )
        {
            if ( !Main.enabled || !GameModeController.IsHardcoreMode )
            {
                return;
            }

            string bro = __instance.character.heroType + Traverse.Create( __instance.character ).Property( "Info" ).Field( "name" ).GetValue<string>();
            // The game takes a life right after this
            if ( lostBros.TryGetValue( bro, out int player ) && player != __instance.playerNum )
            {
                GameState.Instance.currentWorldmapSave.hardcoreLives++;
            }
            lostBros[bro] = __instance.playerNum;
        }

        public static void Postfix( Player __instance )
        {
            if ( !Main.enabled )
            {
                return;
            }

            // The Broniversal Soldier and Predabro can still count as alive here; the game ends the run once they don't
            if ( GameModeController.IsHardcoreMode && ( Main.AllPlayersAboard() ||
                                                        ( HeroController.GetTotalLives() == 0 && !( __instance.IsAlive() && HeroController.GetPlayersAliveCount() == 1 ) ) ) )
            {
                GameModeController.LevelFinish( LevelResult.ForcedFail );
            }
            if ( !GameModeController.IsHardcoreMode && Main.AllPlayersAboard() )
            {
                GameModeController.LevelFinish( LevelResult.Success );
            }

        }
    }

    [HarmonyPatch( typeof( TestVanDammeAnim ), "Revive" )]
    internal static class TestVanDammeAnim_Revive_Patch
    {
        public static void Prefix( bool ___reducedLife, out int __state )
        {
            __state = ___reducedLife && GameModeController.IsHardcoreMode ? GameState.Instance.currentWorldmapSave.hardcoreLives : -1;
        }

        public static void Postfix( TestVanDammeAnim __instance, bool ___reducedLife, ref bool ___hasReportedKill, int __state )
        {
            // The game clears this when it gives a raised player his life back
            if ( !Main.enabled || __state < 0 || ___reducedLife )
            {
                return;
            }

            string customName = Traverse.Create( __instance ).Property( "Info" ).Field( "name" ).GetValue<string>();
            bool lost = Player_RemoveLife_Patch.lostBros.Remove( __instance.heroType + customName );
            if ( lost && customName == null )
            {
                GameState.Instance.currentWorldmapSave.hardcoreModeAvailableBros.Add( __instance.heroType );
            }
            else if ( lost )
            {
                Traverse.CreateWithType( "BroMakerLib.Storages.BroSpawnManager" ).Property( "HardcoreAvailableBros" ).GetValue<List<string>>().Add( customName );
            }
            // BroMaker can refuse the life the game has just given
            HeroController.players[__instance.playerNum].Lives = __state + ( lost ? 1 : 0 );
            ___hasReportedKill = false;
        }
    }

    [HarmonyPatch( typeof( HeroController ), "Update" )]
    internal static class HeroController_Update_Patch
    {
        public static bool playerArrived = false;

        public static void Postfix()
        {
            if ( !Main.enabled || !Main.settings.helicopterWait || !playerArrived || Map.MapData == null || GameModeController.LevelFinished || !Main.AllPlayersAboard() )
            {
                return;
            }

            if ( GameModeController.IsHardcoreMode && HeroController.GetPlayersPlayingCount() > HeroController.GetPlayersAliveCount() )
            {
                GameModeController.LevelFinish( LevelResult.ForcedFail );
            }
            else
            {
                Main.FinishLevelIfAllAboard();
            }
        }
    }

    // Fix other players live counters not updating
    [HarmonyPatch( typeof( Player ), "SetLivesRPC" )]
    internal static class Player_SetLivesRPC_Patch
    {
        public static void Prefix( Player __instance, ref int _lives )
        {
            if ( !Main.enabled )
            {
                return;
            }

            if ( GameModeController.IsHardcoreMode && HeroController.GetPlayersPlayingCount() > 1 )
            {
                for ( int i = 0; i < 4; ++i )
                {
                    if ( i != __instance.playerNum && HeroController.IsPlayerPlaying( i ) )
                    {
                        HeroController.players[i].hud.SetLives( _lives );
                    }
                }
            }
        }
    }

    [HarmonyPatch( typeof( GameModeController ), "IsHardcoreMode", MethodType.Getter )]
    internal static class GameModeController_IsHardcoreMode_Patch
    {
        public static bool disableHardcoreCheck = false;

        public static void Postfix( GameModeController __instance, ref bool __result )
        {
            if ( disableHardcoreCheck )
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch( typeof( PauseMenu ), "HandlegamePausedChangedEvent" )]
    internal static class PauseMenu_ReturnToMenu_Patch
    {
        public static void Prefix()
        {
            GameModeController_IsHardcoreMode_Patch.disableHardcoreCheck = true;
        }

        public static void Postfix()
        {
            GameModeController_IsHardcoreMode_Patch.disableHardcoreCheck = false;
        }
    }

    // Allow join screen to show multiple players in ironbro mode
    [HarmonyPatch( typeof( JoinScreen ), "Start" )]
    internal static class JoinScreen_Start_Patch
    {
        public static void Prefix()
        {
            if ( !Main.enabled )
            {
                return;
            }

            GameModeController_IsHardcoreMode_Patch.disableHardcoreCheck = true;
        }

        public static void Postfix()
        {
            if ( !Main.enabled )
            {
                return;
            }

            GameModeController_IsHardcoreMode_Patch.disableHardcoreCheck = false;
        }
    }

    // Allow multiple players to join on join screen in ironbro mode
    [HarmonyPatch( typeof( JoinScreen ), "Update" )]
    internal static class JoinScreen_Update_Patch
    {
        public static void Prefix()
        {
            if ( !Main.enabled )
            {
                return;
            }

            GameModeController_IsHardcoreMode_Patch.disableHardcoreCheck = true;
        }

        public static void Postfix()
        {
            if ( !Main.enabled )
            {
                return;
            }

            GameModeController_IsHardcoreMode_Patch.disableHardcoreCheck = false;
        }
    }

    // Allow multiple players to join on join screen in ironbro mode
    [HarmonyPatch( typeof( JoinScreen ), "Join" )]
    internal static class JoinScreen_Join_Patch
    {
        public static void Prefix( JoinScreen __instance )
        {
            if ( !Main.enabled )
            {
                return;
            }

            GameModeController_IsHardcoreMode_Patch.disableHardcoreCheck = true;
        }

        public static void Postfix( JoinScreen __instance )
        {
            if ( !Main.enabled )
            {
                return;
            }

            GameModeController_IsHardcoreMode_Patch.disableHardcoreCheck = false;
        }
    }

    // Fix rejoining after dropping out causing you to lose all lives
    [HarmonyPatch( typeof( HeroController ), "DropoutRPC" )]
    internal static class HeroController_DropoutRPC_Patch
    {
        public static void Postfix( HeroController __instance )
        {
            if ( !Main.enabled )
            {
                return;
            }

            if ( GameModeController.IsHardcoreMode )
            {
                HeroController.Instance.IDroppedOutThisRound = false;
            }
        }
    }
}
