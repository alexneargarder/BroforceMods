using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Swap_Bros_Mod
{
    public class HarmonyPatches
    {
        [HarmonyPatch( typeof( Player ), "SpawnHero" )]
        private static class Player_SpawnHero_Patch
        {
            public static void Prefix( Player __instance, ref HeroType nextHeroType )
            {
                if ( !Main.enabled )
                {
                    return;
                }

                try
                {
                    if ( Main.manualSpawn )
                    {
                        Main.manualSpawn = false;
                        return;
                    }

                    int curPlayer = __instance.playerNum;

                    // Give BroMaker unlocks priority over everything else
                    if ( Main.settings.enableBromaker && Main.CheckIfCustomBroJustUnlocked( curPlayer ) )
                    {
                        return;
                    }

                    // Give BroMaker forced bros priority over everything else
                    if ( Main.settings.enableBromaker && Main.CheckIfForcedCustomBro() )
                    {
                        return;
                    }

                    if ( !Main.settings.alwaysChosen )
                    {
                        if ( GameState.Instance.hardCoreMode && !Main.settings.ignoreCurrentUnlocked )
                        {
                            Main.CreateBroList();
                        }

                        if ( Main.currentBroList.Count() == 0 )
                        {
                            return;
                        }

                        // Set next hero to one of the enabled ones to ensure we don't spawn as a disabled character
                        if ( Main.settings.filterBros && Main.brosRemoved && !GameModeController.IsHardcoreMode )
                        {
                            // Check if ignore is disabled and map has a forced bro or this is a versus mode's pick
                            if ( !Main.settings.ignoreForcedBros && ( IsVersusPickMode() || Map.MapData.forcedBro != HeroType.Random ) )
                            {
                                if ( !IsVersusPickMode() )
                                {
                                    nextHeroType = Map.MapData.forcedBro;
                                }

                                int nextHero = Main.currentBroList.IndexOf( API.HeroTypeToString( nextHeroType ) );

                                if ( nextHero == -1 )
                                {
                                    nextHero = 0;
                                }

                                Main.settings.selGridInt[curPlayer] = nextHero;
                            }
                            // Check if ignore is disabled and map has multiple forced bros
                            else if ( !Main.settings.ignoreForcedBros && Map.MapData.forcedBros != null && Map.MapData.forcedBros.Count() > 0 )
                            {
                                string nextHeroName = Main.currentBroListUnseen[UnityEngine.Random.Range( 0, Main.currentBroListUnseen.Count() )];

                                nextHeroType = API.StringToHeroType( nextHeroName );

                                int nextHero = Main.currentBroList.IndexOf( nextHeroName );

                                if ( nextHero == -1 )
                                {
                                    nextHero = 0;
                                }

                                Main.settings.selGridInt[curPlayer] = nextHero;
                            }
                            else
                            {
                                int nextHero = 0;

                                // If we're using vanilla bro selection and there are still bros that we haven't spawned as, prioritize those first
                                if ( Main.settings.useVanillaBroSelection && Main.currentBroListUnseen.Count() > 0 )
                                {
                                    // Check if a previous character exists and ensure we don't spawn as them if possible
                                    string previousCharacter = string.Empty;
                                    if ( __instance.character != null )
                                    {
                                        if ( !( Main.settings.enableBromaker && Main.CheckIfCustomBro( __instance.character, ref previousCharacter ) ) )
                                        {
                                            previousCharacter = API.HeroTypeToString( __instance.character.heroType );
                                        }

                                        // Don't remove bro unless this is a new list
                                        if ( Main.currentBroListUnseen.Contains( previousCharacter ) && Main.currentBroListUnseen.Count() > 1 )
                                        {
                                            Main.currentBroListUnseen.Remove( previousCharacter );
                                        }
                                        else
                                        {
                                            previousCharacter = string.Empty;
                                        }
                                    }
                                    nextHero = Main.currentBroList.IndexOf( Main.currentBroListUnseen[UnityEngine.Random.Range( 0, Main.currentBroListUnseen.Count() )] );
                                    if ( previousCharacter != string.Empty )
                                    {
                                        Main.currentBroListUnseen.Add( previousCharacter );
                                    }

                                    if ( nextHero == -1 )
                                    {
                                        nextHero = 0;
                                    }
                                }
                                else
                                {
                                    nextHero = UnityEngine.Random.Range( 0, Main.currentBroList.Count() );
                                }

                                // Check if bro is custom or not
                                if ( Main.IsBroCustom( nextHero ) )
                                {
                                    Main.MakeCustomBroSpawn( curPlayer, Main.currentBroList[nextHero] );
                                    nextHeroType = HeroType.Rambro;
                                }
                                else
                                {
                                    if ( Main.settings.enableBromaker )
                                    {
                                        Main.DisableCustomBroSpawning( curPlayer );
                                    }

                                    nextHeroType = API.StringToHeroType( Main.currentBroList[nextHero] );
                                }

                                Main.settings.selGridInt[curPlayer] = nextHero;
                            }
                        }
                        else
                        {
                            API.SetSelectedBro( __instance.playerNum, nextHeroType );
                        }
                        return;
                    }
                    // Ensure we aren't overwriting forced bros or a versus mode's pick, even if always chosen is enabled
                    else if ( !Main.settings.ignoreForcedBros && ( IsVersusPickMode() || ( Map.MapData != null &&
                                                                                           ( Map.MapData.forcedBro != HeroType.Random ||
                                                                                             ( Map.MapData.forcedBros != null && Map.MapData.forcedBros.Count() > 0 ) ) ) ) )
                    {
                        return;
                    }

                    // If we're in IronBro and don't want to force spawn a bro we haven't unlocked
                    if ( GameState.Instance.hardCoreMode && !Main.settings.ignoreCurrentUnlocked )
                    {
                        // Make sure list of available hardcore bros is up-to-date
                        Main.CreateBroList();
                    }

                    int selected = Main.settings.selGridInt[curPlayer];
                    if ( selected < 0 || selected >= Main.currentBroList.Count() )
                    {
                        return;
                    }

                    // If bro spawning is a custom bro
                    if ( Main.settings.enableBromaker && Main.IsBroCustom( selected ) )
                    {
                        Main.MakeCustomBroSpawn( curPlayer, API.GetSelectedBroName( curPlayer ) );
                        // Ensure we don't spawn boondock bros because one gets left over
                        nextHeroType = HeroType.Rambro;
                    }
                    // If we're just spawning a normal character
                    else
                    {
                        if ( Main.settings.enableBromaker )
                        {
                            Main.DisableCustomBroSpawning( curPlayer );
                        }
                        nextHeroType = API.GetSelectedBroHeroType( curPlayer );
                    }

                }
                catch ( Exception ex )
                {
                    Main.Log( "Exception occurred while spawning bro: " + ex.ToString() );
                }
            }

            private static bool IsVersusPickMode()
            {
                if ( GameModeController.GameMode == GameMode.BroDown )
                {
                    // A Bro Down after an Explosion Run tie spawns the bro vanilla rolled there, not a pick
                    GameMode before = Traverse.Create( typeof( GameModeController ) ).Field( "gameModeBeforeBrodown" ).GetValue<GameMode>();
                    return before == GameMode.DeathMatch || before == GameMode.Race;
                }
                return GameModeController.IsDeathMatchMode || GameModeController.GameMode == GameMode.Race;
            }

            private static void Postfix( Player __instance, ref HeroType nextHeroType )
            {
                if ( !Main.enabled )
                {
                    return;
                }

                if ( Main.settings.enableBromaker )
                {
                    Main.EnableCustomBroSpawning();
                    string name = "";
                    if ( Main.CheckIfCustomBro( __instance.character, ref name ) )
                    {
                        if ( name != API.GetSelectedBroName( __instance.playerNum ) )
                        {
                            Main.settings.selGridInt[__instance.playerNum] = Main.currentBroList.IndexOf( name );
                            if ( Main.settings.selGridInt[__instance.playerNum] == -1 )
                            {
                                Main.CreateBroList();
                                Main.settings.selGridInt[__instance.playerNum] = Main.currentBroList.IndexOf( name );
                            }
                        }

                        Main.currentBroListUnseen.Remove( name );
                    }
                    else
                    {
                        Main.currentBroListUnseen.Remove( API.HeroTypeToString( nextHeroType ) );
                    }
                }
                else
                {
                    Main.currentBroListUnseen.Remove( API.HeroTypeToString( nextHeroType ) );
                }

                if ( Main.currentBroListUnseen.Count() == 0 )
                {
                    if ( !Main.settings.ignoreForcedBros && Map.MapData != null && Map.MapData.forcedBros != null && Map.MapData.forcedBros.Count > 0 )
                    {
                        Main.currentBroListUnseen.Clear();
                        for ( int i = 0; i < Map.MapData.forcedBros.Count(); ++i )
                        {
                            Main.currentBroListUnseen.Add( API.HeroTypeToString( Map.MapData.forcedBros[i] ) );
                        }
                    }
                    else
                    {
                        Main.currentBroListUnseen.AddRange( Main.currentBroList );
                    }
                }
            }
        }


        [HarmonyPatch( typeof( Player ), "GetInput" )]
        private static class Player_GetInput_Patch
        {
            public static void Postfix( Player __instance )
            {
                if ( !Main.enabled )
                {
                    return;
                }

                int curPlayer = __instance.playerNum;
                bool leftPressed = Main.swapLeftKey.IsDown( __instance.playerNum );
                bool rightPressed = Main.swapRightKey.IsDown( __instance.playerNum );

                if ( ( ( ( leftPressed || rightPressed ) && Main.cooldown == 0f && __instance.IsAlive() ) || ( Main.settings.clickingEnabled && Main.switched[curPlayer] ) ) &&
                     __instance.character.pilottedUnit == null )
                {
                    // If clicking is enabled and player clicked a bro
                    if ( Main.settings.clickingEnabled && Main.switched[curPlayer] )
                    {
                        API.SwapToSpecificBro( curPlayer, Main.settings.selGridInt[curPlayer] );
                        Main.switched[curPlayer] = false;
                        return;
                    }

                    // If our list of characters is out of date, update it
                    API.EnsureBroListUpdated();

                    int targetIndex = Main.settings.selGridInt[curPlayer];

                    if ( leftPressed )
                    {
                        targetIndex--;
                        if ( targetIndex < 0 )
                        {
                            targetIndex = Main.maxBroNum;
                        }
                    }
                    else if ( rightPressed )
                    {
                        targetIndex++;
                        if ( targetIndex > Main.maxBroNum )
                        {
                            targetIndex = 0;
                        }
                    }

                    if ( API.SwapToSpecificBro( curPlayer, targetIndex ) )
                    {
                        Main.cooldown = Main.settings.swapCoolDown;
                    }
                }
                return;
            }
        }

        [HarmonyPatch( typeof( Player ), "Update" )]
        private static class Player_Update_Patch
        {
            private static void Prefix( Player __instance )
            {
                if ( !Main.enabled )
                {
                    return;
                }
                if ( Main.cooldown > 0f )
                {
                    __instance.character.SetInvulnerable( 0f, false );
                    Main.cooldown -= Time.unscaledDeltaTime;
                    if ( Main.cooldown < 0f )
                    {
                        Main.cooldown = 0f;
                    }
                }
            }
        }

        [HarmonyPatch( typeof( TestVanDammeAnim ), "SetInvulnerable" )]
        private static class TestVanDammeAnim_SetInvulnerable_Patch
        {
            private static bool Prefix( TestVanDammeAnim __instance, float time, bool restartBubble = true )
            {
                if ( !Main.enabled )
                {
                    return true;
                }
                if ( time == 0f && !restartBubble )
                {
                    Traverse.Create( typeof( TestVanDammeAnim ) ).Field( "invulnerableTime" ).SetValue( 0 );
                    __instance.invulnerable = false;
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch( typeof( Map ), "Awake" )]
        private static class Map_Awake_Patch
        {
            private static void Postfix()
            {
                if ( !Main.enabled )
                {
                    return;
                }

                // Clear bro list
                Main.currentBroListUnseen.Clear();

                if ( !Main.settings.ignoreForcedBros && Map.MapData != null && Map.MapData.forcedBros != null && Map.MapData.forcedBros.Count > 0 )
                {
                    Main.currentBroListUnseen.Clear();
                    for ( int i = 0; i < Map.MapData.forcedBros.Count(); ++i )
                    {
                        Main.currentBroListUnseen.Add( API.HeroTypeToString( Map.MapData.forcedBros[i] ) );
                    }
                }
                else
                {
                    Main.currentBroListUnseen.AddRange( Main.currentBroList );
                }
            }
        }
    }
}
