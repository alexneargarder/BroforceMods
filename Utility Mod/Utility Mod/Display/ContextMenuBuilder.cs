using System;
using System.Collections.Generic;
using System.Linq;
using RocketLib.Utils;
using UnityEngine;

namespace Utility_Mod
{
    /// <summary>Handles building all menu content for the context menu system</summary>
    public class ContextMenuBuilder
    {
        #region Fields and Properties
        private readonly ContextMenuManager manager;
        private ContextMenuManager.MenuContext menuContext = ContextMenuManager.MenuContext.Live;

        private bool IsLive => menuContext == ContextMenuManager.MenuContext.Live;
        private bool HasLevel => menuContext != ContextMenuManager.MenuContext.NoLevel;

        private static bool showProfileNameDialog = false;
        private static string profileNameInput = "";
        private static bool isOverwriteMode = false;
        private static string profileToOverwrite = "";
        private static Action<string> profileNameCallback = null;

        private static List<CustomCampaignInfo> cachedCustomCampaigns = null;

        private class CustomCampaignInfo
        {
            public string FileName;
            public string DisplayName;
            public bool IsPublished;
            public int LevelCount;
        }
        #endregion

        #region Constructor
        public ContextMenuBuilder( ContextMenuManager manager )
        {
            this.manager = manager;
        }
        #endregion

        #region Custom Campaign Helpers
        private List<CustomCampaignInfo> GetAvailableCustomCampaigns()
        {
            if ( cachedCustomCampaigns == null )
            {
                RefreshCustomCampaignCache();
            }
            return cachedCustomCampaigns;
        }

        public static void RefreshCustomCampaignCache()
        {
            cachedCustomCampaigns = new List<CustomCampaignInfo>();

            try
            {
                // Find published campaigns (.bfg)
                string[] publishedFiles = FileIO.FindPublishedCampaignFiles();
                if ( publishedFiles != null )
                {
                    foreach ( string file in publishedFiles )
                    {
                        try
                        {
                            Campaign campaign = FileIO.LoadPublishedCampaignFromDisk( file, ".bfg" );
                            if ( campaign != null )
                            {
                                cachedCustomCampaigns.Add( new CustomCampaignInfo
                                {
                                    FileName = file,
                                    DisplayName = campaign.header?.name ?? file,
                                    IsPublished = true,
                                    LevelCount = campaign.Length
                                } );
                            }
                        }
                        catch { }
                    }
                }

                // Find unpublished campaigns (.bfc)
                string[] unpublishedFiles = FileIO.FindCampaignFiles();
                if ( unpublishedFiles != null )
                {
                    foreach ( string file in unpublishedFiles )
                    {
                        try
                        {
                            Campaign campaign = FileIO.LoadCampaignFromDisk( file );
                            if ( campaign != null )
                            {
                                cachedCustomCampaigns.Add( new CustomCampaignInfo
                                {
                                    FileName = file,
                                    DisplayName = campaign.header?.name ?? file,
                                    IsPublished = false,
                                    LevelCount = campaign.Length
                                } );
                            }
                        }
                        catch { }
                    }
                }
            }
            catch ( Exception ex )
            {
                Main.mod.Logger.Error( $"Error refreshing custom campaign cache: {ex.Message}" );
            }
        }
        #endregion

        #region Menu Building
        public void BuildMenuItems( ContextMenuManager.MenuContext context )
        {
            if ( manager.CurrentMenu == null )
            {
                return;
            }

            menuContext = context;

            // Check what's under the cursor for context-sensitive actions
            bool hasContextActions = false;
            if ( IsLive )
            {
                GameObject targetObject = manager.GetObjectUnderCursor();
                if ( targetObject != null )
                {
                    hasContextActions = BuildContextActions( targetObject );
                }
            }

            // Add General Actions header if we have context actions
            if ( hasContextActions )
            {
                manager.CurrentMenu.AddItem( MenuItem.CreateHeader( "General Actions" ) );
                manager.CurrentMenu.AddSeparator();
            }

            // Add recently used items at the top (if enabled or if quick action is set)
            if ( Main.settings.enableRecentItems || Main.settings.selectedQuickAction != null )
            {
                BuildRecentlyUsedSection();
            }

            if ( IsLive )
            {
                MenuAction teleportAction = MenuAction.CreateTeleport();
                MenuItem teleportItem = new MenuItem( teleportAction.DisplayName, () =>
                {
                    manager.ExecuteAction( teleportAction );
                } )
                {
                    ActionId = teleportAction.Id,
                    MenuAction = teleportAction
                };
                manager.CurrentMenu.AddItem( teleportItem );

                manager.CurrentMenu.AddSeparator();

                // Add Spawn Enemy submenu
                MenuItem spawnEnemyMenu = new MenuItem( "Spawn Enemy" );
                BuildEnemySubmenu( spawnEnemyMenu );
                manager.CurrentMenu.AddItem( spawnEnemyMenu );

                // Add Spawn Object submenu
                MenuItem spawnObjectMenu = new MenuItem( "Spawn Object" );
                BuildObjectSubmenu( spawnObjectMenu );
                PruneSeparators( spawnObjectMenu.SubItems );
                manager.CurrentMenu.AddItem( spawnObjectMenu );
            }

            // Add Player Cheats submenu
            MenuItem playerCheatsMenu = new MenuItem( "Player Cheats" );
            BuildPlayerCheatsSubmenu( playerCheatsMenu );
            manager.CurrentMenu.AddItem( playerCheatsMenu );

            // Add Level Control submenu
            MenuItem levelControlMenu = new MenuItem( "Level Control" );
            BuildLevelControlSubmenu( levelControlMenu );
            manager.CurrentMenu.AddItem( levelControlMenu );

            // Add Teleport submenu
            MenuItem teleportMenu = new MenuItem( "Teleport" );
            BuildTeleportSubmenu( teleportMenu );
            manager.CurrentMenu.AddItem( teleportMenu );

            // Add Level Edit Recording submenu
            MenuItem levelEditMenu = new MenuItem( "Level Edit Recording" );
            BuildLevelEditRecordingSubmenu( levelEditMenu );
            manager.CurrentMenu.AddItem( levelEditMenu );

            // Add Debug Options submenu
            MenuItem debugOptionsMenu = new MenuItem( "Debug Options" );
            BuildDebugOptionsSubmenu( debugOptionsMenu );
            manager.CurrentMenu.AddItem( debugOptionsMenu );

            manager.CurrentMenu.AddSeparator();

            // Add Help option
            manager.CurrentMenu.AddItem( new MenuItem( "Help", () =>
            {
                manager.ShowHelpDialog();
            } ) );

            // Add Cancel option
            manager.CurrentMenu.AddItem( new MenuItem( "Cancel", () =>
            {
                manager.CloseMenu();
            } ) );

            if ( !IsLive )
            {
                PruneSeparators( manager.CurrentMenu.GetItems() );
            }
        }

        private static void PruneSeparators( List<MenuItem> items )
        {
            for ( int i = items.Count - 1; i >= 0; i-- )
            {
                if ( items[i].IsSeparator && ( i == 0 || i == items.Count - 1 || items[i - 1].IsSeparator ) )
                {
                    items.RemoveAt( i );
                }
                else if ( items[i].SubItems != null )
                {
                    PruneSeparators( items[i].SubItems );
                }
            }
        }

        public static bool IsActionAvailable( MenuAction action, ContextMenuManager.MenuContext context )
        {
            if ( context == ContextMenuManager.MenuContext.Live )
            {
                if ( action.Type == MenuActionType.SpawnBlock && action.BlockType.HasValue )
                {
                    return Main.HasThemePrefab( action.BlockType.Value );
                }
                if ( action.Type == MenuActionType.SpawnDoodad && action.DoodadType.HasValue )
                {
                    return Main.HasThemePrefab( action.DoodadType.Value );
                }
                return true;
            }

            switch ( action.Type )
            {
                case MenuActionType.GoToLevel:
                case MenuActionType.GoToCustomCampaignLevel:
                case MenuActionType.GoToStartingLevel:
                case MenuActionType.SetSpecificLevel:
                case MenuActionType.SetSpecificCustomCampaignLevel:
                case MenuActionType.ClearStartingLevel:
                    return true;
                case MenuActionType.SetCurrentLevel:
                case MenuActionType.GoToCustomSpawn:
                case MenuActionType.GoToWaypoint1:
                case MenuActionType.GoToWaypoint2:
                case MenuActionType.GoToWaypoint3:
                case MenuActionType.GoToFinalCheckpoint:
                case MenuActionType.PreviousLevel:
                case MenuActionType.NextLevel:
                case MenuActionType.RestartLevel:
                    return context == ContextMenuManager.MenuContext.LevelPaused;
                default:
                    return false;
            }
        }

        public void BuildRecentlyUsedSection()
        {
            bool hasItems = false;

            if ( !Main.settings.enableRecentItems )
            {
                if ( Main.settings.selectedQuickAction != null && IsRecentItemListed( Main.settings.selectedQuickAction ) )
                {
                    AddRecentlyUsedItem( Main.settings.selectedQuickAction );
                    hasItems = true;
                }
            }
            else
            {
                // If quick action is set but not in recently used, add it
                if ( Main.settings.selectedQuickAction != null )
                {
                    bool found = false;
                    foreach ( MenuAction item in Main.settings.recentlyUsedItems )
                    {
                        if ( item.Id == Main.settings.selectedQuickAction.Id )
                        {
                            found = true;
                            break;
                        }
                    }
                    if ( !found )
                    {
                        Main.settings.recentlyUsedItems.Insert( 0, Main.settings.selectedQuickAction );
                    }
                }

                // Add recently used items with checkboxes
                foreach ( MenuAction action in Main.settings.recentlyUsedItems.Take( Main.settings.maxRecentItems ) )
                {
                    if ( !IsRecentItemListed( action ) )
                    {
                        continue;
                    }

                    AddRecentlyUsedItem( action );
                    hasItems = true;
                }
            }

            if ( hasItems )
            {
                manager.CurrentMenu.AddSeparator();
            }
        }

        private void AddRecentlyUsedItem( MenuAction action )
        {
            MenuItem item = new MenuItem( action.DisplayName, () =>
            {
                manager.ExecuteAction( action );
            } )
            {
                ActionId = action.Id,
                MenuAction = action,
                ShowCheckbox = true,
                IsChecked = IsQuickAction( action ),
                Enabled = IsActionAvailable( action, menuContext )
            };
            manager.CurrentMenu.AddItem( item );
        }

        private bool IsRecentItemListed( MenuAction action )
        {
            return IsActionAvailable( action, menuContext ) || ( IsLive && IsQuickAction( action ) );
        }

        private static bool IsQuickAction( MenuAction action )
        {
            return Main.settings.selectedQuickAction != null && action.Id == Main.settings.selectedQuickAction.Id;
        }

        public void BuildEnemySubmenu( MenuItem parentMenu )
        {
            // Add normal enemies submenu
            MenuItem normalSubmenu = new MenuItem( "Normal" );
            foreach ( UnitType unitType in UnitTypes.NormalUnits )
            {
                UnitType unit = unitType; // Capture for closure
                MenuAction action = MenuAction.CreateSpawnEnemy( unit );
                normalSubmenu.AddSubItem( new MenuItem( action.DisplayName.Replace( "Spawn ", "" ), () =>
                {
                    manager.ExecuteAction( action );
                } )
                {
                    ActionId = action.Id,
                    MenuAction = action
                } );
            }
            parentMenu.AddSubItem( normalSubmenu );

            // Add alien enemies submenu
            MenuItem alienSubmenu = new MenuItem( "Aliens" );
            foreach ( UnitType unitType in UnitTypes.AlienUnits )
            {
                UnitType unit = unitType; // Capture for closure
                MenuAction action = MenuAction.CreateSpawnEnemy( unit );
                alienSubmenu.AddSubItem( new MenuItem( action.DisplayName.Replace( "Spawn ", "" ), () =>
                {
                    manager.ExecuteAction( action );
                } )
                {
                    ActionId = action.Id,
                    MenuAction = action
                } );
            }
            parentMenu.AddSubItem( alienSubmenu );

            // Add hell enemies submenu
            MenuItem hellSubmenu = new MenuItem( "Hell" );
            foreach ( UnitType unitType in UnitTypes.HellUnits )
            {
                UnitType unit = unitType; // Capture for closure
                MenuAction action = MenuAction.CreateSpawnEnemy( unit );
                hellSubmenu.AddSubItem( new MenuItem( action.DisplayName.Replace( "Spawn ", "" ), () =>
                {
                    manager.ExecuteAction( action );
                } )
                {
                    ActionId = action.Id,
                    MenuAction = action
                } );
            }
            parentMenu.AddSubItem( hellSubmenu );

            // Add worm enemies submenu
            MenuItem wormSubmenu = new MenuItem( "Worms" );
            foreach ( UnitType unitType in UnitTypes.WormUnits )
            {
                UnitType unit = unitType; // Capture for closure
                MenuAction action = MenuAction.CreateSpawnEnemy( unit );
                wormSubmenu.AddSubItem( new MenuItem( action.DisplayName.Replace( "Spawn ", "" ), () =>
                {
                    manager.ExecuteAction( action );
                } )
                {
                    ActionId = action.Id,
                    MenuAction = action
                } );
            }
            parentMenu.AddSubItem( wormSubmenu );

            // Add bosses submenu
            MenuItem bossSubmenu = new MenuItem( "Bosses" );
            foreach ( UnitType unitType in UnitTypes.BossUnits )
            {
                UnitType unit = unitType; // Capture for closure
                MenuAction action = MenuAction.CreateSpawnEnemy( unit );
                bossSubmenu.AddSubItem( new MenuItem( action.DisplayName.Replace( "Spawn ", "" ), () =>
                {
                    manager.ExecuteAction( action );
                } )
                {
                    ActionId = action.Id,
                    MenuAction = action
                } );
            }
            parentMenu.AddSubItem( bossSubmenu );

            // Add vehicles submenu
            MenuItem vehicleSubmenu = new MenuItem( "Vehicles" );
            foreach ( UnitType unitType in UnitTypes.VehicleEnemies )
            {
                UnitType unit = unitType; // Capture for closure
                MenuAction action = MenuAction.CreateSpawnEnemy( unit );
                vehicleSubmenu.AddSubItem( new MenuItem( action.DisplayName.Replace( "Spawn ", "" ), () =>
                {
                    manager.ExecuteAction( action );
                } )
                {
                    ActionId = action.Id,
                    MenuAction = action
                } );
            }
            parentMenu.AddSubItem( vehicleSubmenu );

            // Add friendly units submenu
            MenuItem friendlySubmenu = new MenuItem( "Friendly" );
            foreach ( UnitType unitType in UnitTypes.FriendlyUnits )
            {
                UnitType unit = unitType; // Capture for closure
                MenuAction action = MenuAction.CreateSpawnEnemy( unit );
                friendlySubmenu.AddSubItem( new MenuItem( action.DisplayName.Replace( "Spawn ", "" ), () =>
                {
                    manager.ExecuteAction( action );
                } )
                {
                    ActionId = action.Id,
                    MenuAction = action
                } );
            }
            parentMenu.AddSubItem( friendlySubmenu );

            // Add other units submenu
            MenuItem otherSubmenu = new MenuItem( "Other" );
            foreach ( UnitType unitType in UnitTypes.OtherUnits )
            {
                UnitType unit = unitType; // Capture for closure
                MenuAction action = MenuAction.CreateSpawnEnemy( unit );
                otherSubmenu.AddSubItem( new MenuItem( action.DisplayName.Replace( "Spawn ", "" ), () =>
                {
                    manager.ExecuteAction( action );
                } )
                {
                    ActionId = action.Id,
                    MenuAction = action
                } );
            }
            parentMenu.AddSubItem( otherSubmenu );
        }

        public void BuildObjectSubmenu( MenuItem parentMenu )
        {
            // Block categories
            MenuItem terrainSubmenu = new MenuItem( "Terrain Blocks" );
            BuildTerrainBlocksSubmenu( terrainSubmenu );
            parentMenu.AddSubItem( terrainSubmenu );

            MenuItem structuresSubmenu = new MenuItem( "Building & Structures" );
            BuildStructuresSubmenu( structuresSubmenu );
            parentMenu.AddSubItem( structuresSubmenu );

            MenuItem platformsSubmenu = new MenuItem( "Bridges, Platforms & Ladders" );
            BuildPlatformsSubmenu( platformsSubmenu );
            parentMenu.AddSubItem( platformsSubmenu );

            MenuItem specialBlocksSubmenu = new MenuItem( "Special Blocks" );
            BuildSpecialBlocksSubmenu( specialBlocksSubmenu );
            parentMenu.AddSubItem( specialBlocksSubmenu );

            parentMenu.AddSeparator();

            // Object categories
            MenuItem destructiblesSubmenu = new MenuItem( "Destructibles & Organics" );
            BuildDestructiblesSubmenu( destructiblesSubmenu );
            parentMenu.AddSubItem( destructiblesSubmenu );

            MenuItem cratesSubmenu = new MenuItem( "Crates" );
            BuildCratesSubmenu( cratesSubmenu );
            parentMenu.AddSubItem( cratesSubmenu );

            MenuItem interactiveSubmenu = new MenuItem( "Interactive Objects" );
            BuildInteractiveObjectsSubmenu( interactiveSubmenu );
            parentMenu.AddSubItem( interactiveSubmenu );

            MenuItem hazardsSubmenu = new MenuItem( "Hazards" );
            BuildHazardsSubmenu( hazardsSubmenu );
            parentMenu.AddSubItem( hazardsSubmenu );

            MenuItem environmentSubmenu = new MenuItem( "Environment & Props" );
            BuildEnvironmentSubmenu( environmentSubmenu );
            parentMenu.AddSubItem( environmentSubmenu );
        }

        public void BuildTerrainBlocksSubmenu( MenuItem parentMenu )
        {
            // Basic terrain
            AddBlockMenuItem( parentMenu, BlockType.Dirt, "Dirt" );
            AddBlockMenuItem( parentMenu, BlockType.CaveRock, "Cave Rock" );
            AddBlockMenuItem( parentMenu, BlockType.SandyEarth, "Sandy Earth" );
            AddBlockMenuItem( parentMenu, BlockType.DesertSand, "Desert Sand" );

            parentMenu.AddSeparator();

            // Environment-specific terrain
            AddBlockMenuItem( parentMenu, BlockType.CaveEarth, "Cave Earth" );
            AddBlockMenuItem( parentMenu, BlockType.HellRock, "Hell Rock" );
            AddBlockMenuItem( parentMenu, BlockType.DesertCaveRock, "Desert Cave Rock" );
            AddBlockMenuItem( parentMenu, BlockType.DesertCaveEarth, "Desert Cave Earth" );
            AddBlockMenuItem( parentMenu, BlockType.DesertEarth, "Desert Earth" );
            AddBlockMenuItem( parentMenu, BlockType.CityEarth, "City Earth" );
            AddBlockMenuItem( parentMenu, BlockType.Skulls, "Skulls" );
            AddBlockMenuItem( parentMenu, BlockType.Bones, "Bones" );

            parentMenu.AddSeparator();

            // Alien Terrain
            AddBlockMenuItem( parentMenu, BlockType.AlienEarth, "Alien Earth" );
            AddBlockMenuItem( parentMenu, BlockType.AlienFlesh, "Alien Flesh" );
            AddBlockMenuItem( parentMenu, BlockType.AlienExplodingFlesh, "Alien Exploding Flesh" );
            AddBlockMenuItem( parentMenu, BlockType.AlienDirt, "Alien Dirt" );

            parentMenu.AddSeparator();

            // Large terrain blocks
            AddBlockMenuItem( parentMenu, BlockType.BigBlock, "Big Block" );
            AddBlockMenuItem( parentMenu, BlockType.SacredBigBlock, "Sacred Big Block" );
        }

        public void BuildStructuresSubmenu( MenuItem parentMenu )
        {
            // Basic building materials
            AddBlockMenuItem( parentMenu, BlockType.Brick, "Brick" );
            AddBlockMenuItem( parentMenu, BlockType.BrickTop, "Brick Top" );
            AddBlockMenuItem( parentMenu, BlockType.Metal, "Metal" );
            AddBlockMenuItem( parentMenu, BlockType.Steel, "Steel (Indestructible)" );

            parentMenu.AddSeparator();

            // Military structures
            AddBlockMenuItem( parentMenu, BlockType.Bunker, "Urban Brick" );
            AddBlockMenuItem( parentMenu, BlockType.WatchTower, "Watch Tower Floor" );

            parentMenu.AddSeparator();

            // Roofs and covers
            AddBlockMenuItem( parentMenu, BlockType.Roof, "Roof" );
            AddBlockMenuItem( parentMenu, BlockType.ThatchRoof, "Thatch Roof" );
            AddBlockMenuItem( parentMenu, BlockType.FactoryRoof, "Factory Roof" );
            AddBlockMenuItem( parentMenu, BlockType.DesertRoof, "Desert Roof" );
            AddBlockMenuItem( parentMenu, BlockType.DesertRoofRed, "Desert Roof Red" );
            AddBlockMenuItem( parentMenu, BlockType.TentRoof, "Tent Roof" );

            parentMenu.AddSeparator();

            // City/Desert/Sacred structures
            AddBlockMenuItem( parentMenu, BlockType.CityBrick, "City Brick" );
            AddBlockMenuItem( parentMenu, BlockType.DesertBrick, "Desert Brick" );
            AddBlockMenuItem( parentMenu, BlockType.SacredTemple, "Sacred Temple" );
            AddBlockMenuItem( parentMenu, BlockType.SacredTempleGold, "Sacred Temple Gold" );
            AddBlockMenuItem( parentMenu, BlockType.CityRoad, "City Road" );

            parentMenu.AddSeparator();

            // Miscellaneous structures
            AddBlockMenuItem( parentMenu, BlockType.Pipe, "Pipe" );
            AddBlockMenuItem( parentMenu, BlockType.OilPipe, "Oil Pipe" );
            AddBlockMenuItem( parentMenu, BlockType.Statue, "Statue" );
            AddBlockMenuItem( parentMenu, BlockType.TyreBlock, "Tire Block" );
            AddBlockMenuItem( parentMenu, BlockType.CityAssMouth, "City Ass Mouth" );
        }

        public void BuildPlatformsSubmenu( MenuItem parentMenu )
        {
            // Bridges
            AddBlockMenuItem( parentMenu, BlockType.Bridge, "Bridge" );
            AddBlockMenuItem( parentMenu, BlockType.Bridge2, "Bridge 2" );
            AddBlockMenuItem( parentMenu, BlockType.MetalBridge, "Metal Bridge" );
            AddBlockMenuItem( parentMenu, BlockType.MetalBridge2, "Metal Bridge 2" );
            AddBlockMenuItem( parentMenu, BlockType.SacredBridge, "Sacred Bridge" );
            AddBlockMenuItem( parentMenu, BlockType.AlienBridge, "Alien Bridge" );

            parentMenu.AddSeparator();

            // Ladders
            AddBlockMenuItem( parentMenu, BlockType.Ladder, "Ladder" );
            AddBlockMenuItem( parentMenu, BlockType.MetalLadder, "Metal Ladder" );
            AddBlockMenuItem( parentMenu, BlockType.CityLadder, "City Ladder" );
            AddBlockMenuItem( parentMenu, BlockType.DesertLadder, "Desert Ladder" );
            AddBlockMenuItem( parentMenu, BlockType.AlienLadder, "Alien Ladder" );
        }

        public void BuildSpecialBlocksSubmenu( MenuItem parentMenu )
        {
            // Physics blocks
            AddBlockMenuItem( parentMenu, BlockType.FallingBlock, "Falling Block" );
            AddBlockMenuItem( parentMenu, BlockType.Quicksand, "Quicksand" );

            parentMenu.AddSeparator();

            // Large blocks
            AddBlockMenuItem( parentMenu, BlockType.Boulder, "Boulder" );
            AddBlockMenuItem( parentMenu, BlockType.BoulderBig, "Boulder Big" );

            parentMenu.AddSeparator();

            // Defensive blocks
            AddBlockMenuItem( parentMenu, BlockType.Sandbag, "Sandbag" );
            AddBlockMenuItem( parentMenu, BlockType.Vault, "Vault" );

            parentMenu.AddSeparator();

            // Cage blocks
            AddBlockMenuItem( parentMenu, BlockType.SmallCageBlock, "Small Cage Block" );
            AddBlockMenuItem( parentMenu, BlockType.StandardCage, "Standard Cage" );

        }

        public void BuildDestructiblesSubmenu( MenuItem parentMenu )
        {
            // Barrels/Explosives
            AddBlockMenuItem( parentMenu, BlockType.ExplosiveBarrel, "Explosive Barrel" );
            AddBlockMenuItem( parentMenu, BlockType.RedExplosiveBarrel, "Red Explosive Barrel" );
            AddBlockMenuItem( parentMenu, BlockType.PropaneTank, "Propane Tank" );
            AddBlockMenuItem( parentMenu, BlockType.DesertOilBarrel, "Desert Oil Barrel" );
            AddBlockMenuItem( parentMenu, BlockType.OilTank, "Oil Tank" );

            parentMenu.AddSeparator();

            // Organic Destructibles
            AddBlockMenuItem( parentMenu, BlockType.BeeHive, "Beehive" );
            AddBlockMenuItem( parentMenu, BlockType.AlienEgg, "Alien Egg" );
            AddBlockMenuItem( parentMenu, BlockType.AlienEggExplosive, "Alien Egg (Explosive)" );
        }

        public void BuildCratesSubmenu( MenuItem parentMenu )
        {
            AddBlockMenuItem( parentMenu, BlockType.Crate, "Wooden Crate" );
            AddBlockMenuItem( parentMenu, BlockType.AmmoCrate, "Ammo Crate" );
            AddBlockMenuItem( parentMenu, BlockType.TimeAmmoCrate, "Time Slow Crate" );
            AddBlockMenuItem( parentMenu, BlockType.RCCarAmmoCrate, "RC Car Crate" );
            AddBlockMenuItem( parentMenu, BlockType.AirStrikeAmmoCrate, "Airstrike Crate" );
            AddBlockMenuItem( parentMenu, BlockType.MechDropAmmoCrate, "Mech Drop Crate" );
            AddBlockMenuItem( parentMenu, BlockType.AlienPheromonesAmmoCrate, "Alien Pheromones Crate" );
            AddBlockMenuItem( parentMenu, BlockType.SteroidsAmmoCrate, "Steroids Crate" );
            AddBlockMenuItem( parentMenu, BlockType.PigAmmoCrate, "Pig Crate" );
            AddBlockMenuItem( parentMenu, BlockType.FlexAmmoCrate, "Flex Crate" );
            AddBlockMenuItem( parentMenu, BlockType.MoneyCrate, "Money Crate" );
            AddBlockMenuItem( parentMenu, BlockType.PillsCrate, "Pills Crate" );
        }

        public void BuildInteractiveObjectsSubmenu( MenuItem parentMenu )
        {
            // Checkpoint
            MenuAction checkpointAction = MenuAction.CreateSpawnDoodad( SpawnableDoodadType.CheckPoint );
            parentMenu.AddSubItem( new MenuItem( "Checkpoint Flag", () =>
            {
                manager.ExecuteAction( checkpointAction );
            } )
            {
                ActionId = checkpointAction.Id,
                MenuAction = checkpointAction
            } );

            parentMenu.AddSeparator();

            // Doors
            MenuAction doorAction = MenuAction.CreateSpawnDoodad( SpawnableDoodadType.Door );
            parentMenu.AddSubItem( new MenuItem( "Door", () =>
            {
                manager.ExecuteAction( doorAction );
            } )
            {
                ActionId = doorAction.Id,
                MenuAction = doorAction
            } );

            MenuAction mookDoorAction = MenuAction.CreateSpawnDoodad( SpawnableDoodadType.MookDoor );
            parentMenu.AddSubItem( new MenuItem( "Mook Door", () =>
            {
                manager.ExecuteAction( mookDoorAction );
            } )
            {
                ActionId = mookDoorAction.Id,
                MenuAction = mookDoorAction
            } );

            parentMenu.AddSeparator();

            // Hanging Objects
            MenuAction hangingVinesAction = MenuAction.CreateSpawnDoodad( SpawnableDoodadType.HangingVines );
            parentMenu.AddSubItem( new MenuItem( "Hanging Vines", () =>
            {
                manager.ExecuteAction( hangingVinesAction );
            } )
            {
                ActionId = hangingVinesAction.Id,
                MenuAction = hangingVinesAction
            } );

            MenuAction hangingBrazierAction = MenuAction.CreateSpawnDoodad( SpawnableDoodadType.HangingBrazier );
            parentMenu.AddSubItem( new MenuItem( "Hanging Brazier", () =>
            {
                manager.ExecuteAction( hangingBrazierAction );
            } )
            {
                ActionId = hangingBrazierAction.Id,
                MenuAction = hangingBrazierAction
            } );

        }

        public void BuildHazardsSubmenu( MenuItem parentMenu )
        {
            // Spikes
            MenuAction spikesAction = MenuAction.CreateSpawnDoodad( SpawnableDoodadType.Spikes );
            parentMenu.AddSubItem( new MenuItem( "Spikes", () =>
            {
                manager.ExecuteAction( spikesAction );
            } )
            {
                ActionId = spikesAction.Id,
                MenuAction = spikesAction
            } );

            // Mines
            MenuAction minesAction = MenuAction.CreateSpawnDoodad( SpawnableDoodadType.Mines );
            parentMenu.AddSubItem( new MenuItem( "Mine Field", () =>
            {
                manager.ExecuteAction( minesAction );
            } )
            {
                ActionId = minesAction.Id,
                MenuAction = minesAction
            } );

            // Saw Blade
            MenuAction sawBladeAction = MenuAction.CreateSpawnDoodad( SpawnableDoodadType.SawBlade );
            parentMenu.AddSubItem( new MenuItem( "Saw Blade", () =>
            {
                manager.ExecuteAction( sawBladeAction );
            } )
            {
                ActionId = sawBladeAction.Id,
                MenuAction = sawBladeAction
            } );

            // Hidden Explosives
            MenuAction hiddenExplosivesAction = MenuAction.CreateSpawnDoodad( SpawnableDoodadType.HiddenExplosives );
            parentMenu.AddSubItem( new MenuItem( "Hidden Explosives", () =>
            {
                manager.ExecuteAction( hiddenExplosivesAction );
            } )
            {
                ActionId = hiddenExplosivesAction.Id,
                MenuAction = hiddenExplosivesAction
            } );

            parentMenu.AddSeparator();

            // Alien Hazards
            AddBlockMenuItem( parentMenu, BlockType.AlienBarbShooter, "Alien Barb Shooter" );

            parentMenu.AddSeparator();

            // Explosive Hazards
            AddBlockMenuItem( parentMenu, BlockType.BuriedRocket, "Buried Rocket" );
        }

        public void BuildEnvironmentSubmenu( MenuItem parentMenu )
        {
            // Destructible Props
            MenuAction scaffoldingAction = MenuAction.CreateSpawnDoodad( SpawnableDoodadType.Scaffolding );
            parentMenu.AddSubItem( new MenuItem( "Scaffolding", () =>
            {
                manager.ExecuteAction( scaffoldingAction );
            } )
            {
                ActionId = scaffoldingAction.Id,
                MenuAction = scaffoldingAction
            } );

            MenuAction fenceAction = MenuAction.CreateSpawnDoodad( SpawnableDoodadType.Fence );
            parentMenu.AddSubItem( new MenuItem( "Fence", () =>
            {
                manager.ExecuteAction( fenceAction );
            } )
            {
                ActionId = fenceAction.Id,
                MenuAction = fenceAction
            } );

            parentMenu.AddSeparator();

            // Zipline - Two-click placement for connected ziplines
            MenuAction ziplineAction = MenuAction.CreateZiplinePlacement();
            parentMenu.AddSubItem( new MenuItem( manager.CurrentMode == ContextMenuManager.ContextMenuMode.ZiplinePlacement ? "Zipline (Place second point)" : "Zipline", () =>
            {
                manager.ExecuteAction( ziplineAction );
            } )
            {
                ShowCheckbox = manager.CurrentMode == ContextMenuManager.ContextMenuMode.ZiplinePlacement,
                IsChecked = manager.CurrentMode == ContextMenuManager.ContextMenuMode.ZiplinePlacement,
                ActionId = ziplineAction.Id,
                MenuAction = ziplineAction
            } );

            parentMenu.AddSeparator();

            // Trees/Foliage
            MenuAction treeAction = MenuAction.CreateSpawnDoodad( SpawnableDoodadType.Tree );
            if ( IsActionAvailable( treeAction, menuContext ) )
            {
                parentMenu.AddSubItem( new MenuItem( "Tree", () =>
                {
                    manager.ExecuteAction( treeAction );
                } )
                {
                    ActionId = treeAction.Id,
                    MenuAction = treeAction
                } );
            }

            MenuAction bushAction = MenuAction.CreateSpawnDoodad( SpawnableDoodadType.Bush );
            parentMenu.AddSubItem( new MenuItem( "Bush", () =>
            {
                manager.ExecuteAction( bushAction );
            } )
            {
                ActionId = bushAction.Id,
                MenuAction = bushAction
            } );
        }

        public void BuildPlayerCheatsSubmenu( MenuItem parentMenu )
        {
            // Invincibility
            parentMenu.AddSubItem( new MenuItem( "Invincibility", (Action)null )
            {
                ShowCheckbox = true,
                IsToggleAction = true,
                IsChecked = Main.settings.invulnerable,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.invulnerable = isChecked;
                    // Apply invincibility immediately like the mod UI does
                    if ( Main.currentCharacter != null )
                    {
                        if ( isChecked )
                        {
                            Main.currentCharacter.SetInvulnerable( float.MaxValue, false );
                        }
                        else
                        {
                            Main.currentCharacter.SetInvulnerable( 0, false );
                        }
                    }
                }
            } );

            // Infinite Lives
            parentMenu.AddSubItem( new MenuItem( "Infinite Lives", (Action)null )
            {
                ShowCheckbox = true,
                IsToggleAction = true,
                IsChecked = Main.settings.infiniteLives,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.infiniteLives = isChecked;
                    // Apply infinite lives immediately like the mod UI does
                    if ( Main.currentCharacter != null )
                    {
                        if ( isChecked )
                        {
                            for ( int i = 0; i < 4; ++i )
                            {
                                HeroController.SetLives( i, int.MaxValue );
                            }
                        }
                        else
                        {
                            for ( int i = 0; i < 4; ++i )
                            {
                                HeroController.SetLives( i, 1 );
                            }
                        }
                    }
                }
            } );

            // Infinite Specials
            parentMenu.AddSubItem( new MenuItem( "Infinite Specials", (Action)null )
            {
                ShowCheckbox = true,
                IsToggleAction = true,
                IsChecked = Main.settings.infiniteSpecials,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.infiniteSpecials = isChecked;
                }
            } );

            // Flight Mode
            parentMenu.AddSubItem( new MenuItem( "Flight Mode", (Action)null )
            {
                ShowCheckbox = true,
                IsToggleAction = true,
                IsChecked = Main.settings.enableFlight,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.enableFlight = isChecked;
                }
            } );

            // Disable Gravity
            parentMenu.AddSubItem( new MenuItem( "Disable Gravity", (Action)null )
            {
                ShowCheckbox = true,
                IsToggleAction = true,
                IsChecked = Main.settings.disableGravity,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.disableGravity = isChecked;
                }
            } );
        }

        public void BuildLevelControlSubmenu( MenuItem parentMenu )
        {
            if ( HasLevel )
            {
                // Add current level display at the top
                string currentCampaignDisplay = Main.GetCurrentCampaignDisplayName();
                int currentLevelNum = LevelSelectionController.CurrentLevelNum + 1; // Convert to 1-based

                // Add header showing current level
                parentMenu.AddSubItem( MenuItem.CreateHeader( $"Current: {currentCampaignDisplay} - Level {currentLevelNum}" ) );
                parentMenu.AddSeparator();
            }

            // Go to Level submenu
            MenuItem goToLevelMenu = new MenuItem( "Go to Level" );
            BuildCampaignLevelList( goToLevelMenu, false );
            parentMenu.AddSubItem( goToLevelMenu );

            // Starting Level submenu
            MenuItem startingLevelMenu = new MenuItem( "Starting Level" );
            BuildStartingLevelSubmenu( startingLevelMenu );
            parentMenu.AddSubItem( startingLevelMenu );

            if ( HasLevel )
            {
                BuildLevelNavigationItems( parentMenu );
            }

            // Loop Current Level
            parentMenu.AddSubItem( new MenuItem( "Loop Current Level", (Action)null )
            {
                ShowCheckbox = true,
                IsToggleAction = true,
                IsChecked = Main.settings.loopCurrent,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.loopCurrent = isChecked;
                }
            } );
        }

        private void BuildLevelNavigationItems( MenuItem parentMenu )
        {
            // Level navigation controls on one line
            MenuItem levelNav = new MenuItem( "", (Action)null );
            levelNav.MultiButtons = new List<MenuItem.ButtonInfo>
            {
                new MenuItem.ButtonInfo
                {
                    Text = "◄",
                    Tooltip = "Previous Level",
                    OnClick = () =>
                    {
                        MenuAction action = MenuAction.CreatePreviousLevel();
                        manager.ExecuteAction( action, false );
                    }
                },
                new MenuItem.ButtonInfo
                {
                    Text = "↻",
                    Tooltip = "Restart Current Level",
                    OnClick = () =>
                    {
                        MenuAction action = MenuAction.CreateRestartLevel();
                        manager.ExecuteAction( action, false );
                    }
                },
                new MenuItem.ButtonInfo
                {
                    Text = "►",
                    Tooltip = "Next Level",
                    OnClick = () =>
                    {
                        MenuAction action = MenuAction.CreateNextLevel();
                        manager.ExecuteAction( action, false );
                    }
                }
            };
            parentMenu.AddSubItem( levelNav );

            // Return to World Map
            if ( GameState.Instance.currentWorldmapSave != null || Main.FindCampaignSaveSlot() >= 0 )
            {
                parentMenu.AddSubItem( new MenuItem( "Return to World Map", () =>
                {
                    manager.CloseMenu();
                    ContextMenuManager.ReleasePause();
                    if ( GameState.Instance.currentWorldmapSave == null )
                    {
                        int saveSlot = Main.FindCampaignSaveSlot();
                        if ( saveSlot < 0 )
                        {
                            return;
                        }
                        PlayerProgress.currentWorldMapSaveSlot = saveSlot;
                        GameState.Instance.currentWorldmapSave = PlayerProgress.Instance.saveSlots[saveSlot];
                    }
                    else if ( PlayerProgress.currentWorldMapSaveSlot < 0 && !GameState.Instance.hardCoreMode && !GameState.Instance.startNewWorldMapGame )
                    {
                        PlayerProgress.currentWorldMapSaveSlot = Array.IndexOf( PlayerProgress.Instance.saveSlots, GameState.Instance.currentWorldmapSave );
                    }
                    GameModeController.Instance.ReturnToWorldMap();
                } ) );
            }
        }

        private void BuildCampaignLevelList( MenuItem parentMenu, bool isStartingLevelMenu )
        {
            const int whiteHouseIndex = 15;

            // Add campaigns 0-15 (Campaign 1 through White House)
            for ( int i = 0; i <= whiteHouseIndex && i < Main.campaignDisplayNames.Length; i++ )
            {
                BuildCampaignSubmenu( parentMenu, i, isStartingLevelMenu );
            }

            // Add Custom Campaigns submenu after White House
            BuildCustomCampaignsSubmenu( parentMenu, isStartingLevelMenu );

            // Add campaigns 16+ (Alien Challenge through Muscle Temple 4)
            for ( int i = whiteHouseIndex + 1; i < Main.campaignDisplayNames.Length; i++ )
            {
                BuildCampaignSubmenu( parentMenu, i, isStartingLevelMenu );
            }
        }

        private void BuildCampaignSubmenu( MenuItem parentMenu, int campaignIndex, bool isStartingLevelMenu )
        {
            MenuItem campaignMenu = new MenuItem( Main.campaignDisplayNames[campaignIndex] );

            int levelCount = Main.GetLevelCountForCampaign( campaignIndex );
            for ( int j = 0; j < levelCount; j++ )
            {
                int levelIndex = j;

                if ( isStartingLevelMenu )
                {
                    MenuAction action = MenuAction.CreateSetSpecificLevelAsStarting( campaignIndex, levelIndex );

                    bool isCurrentStartingLevel = !Main.settings.isCustomCampaignStarting && campaignIndex == Main.settings.campaignNum && levelIndex == Main.settings.levelNum;

                    campaignMenu.AddSubItem( new MenuItem( ( isCurrentStartingLevel ? "✓ " : "" ) + $"Level {j + 1}", () =>
                    {
                        Main.settings.isCustomCampaignStarting = false;
                        manager.ExecuteAction( action );
                        manager.CloseMenu();
                    } )
                    {
                        MenuAction = action
                    } );
                }
                else
                {
                    MenuAction action = MenuAction.CreateGoToLevel( campaignIndex, levelIndex );
                    campaignMenu.AddSubItem( new MenuItem( $"Level {j + 1}", () =>
                    {
                        manager.ExecuteAction( action );
                    } )
                    {
                        MenuAction = action
                    } );
                }
            }

            parentMenu.AddSubItem( campaignMenu );
        }

        private void BuildCustomCampaignsSubmenu( MenuItem parentMenu, bool isStartingLevelMenu )
        {
            MenuItem customCampaignsMenu = new MenuItem( "Custom Campaigns" );

            List<CustomCampaignInfo> customCampaigns = GetAvailableCustomCampaigns();

            foreach ( CustomCampaignInfo campaign in customCampaigns )
            {
                string fileName = campaign.FileName;
                string displayName = campaign.DisplayName;
                bool isPublished = campaign.IsPublished;
                int levelCount = campaign.LevelCount;

                if ( levelCount <= 0 )
                {
                    continue;
                }

                MenuItem campaignMenu = new MenuItem( displayName );

                for ( int j = 0; j < levelCount; j++ )
                {
                    int levelIndex = j;

                    if ( isStartingLevelMenu )
                    {
                        MenuAction action = MenuAction.CreateSetSpecificCustomCampaignLevelAsStarting( fileName, displayName, levelIndex, isPublished );

                        // Add checkmark if this is the current starting level
                        bool isCurrentStartingLevel = Main.settings.isCustomCampaignStarting && Main.settings.customCampaignName == fileName &&
                                                      Main.settings.levelNum == levelIndex;

                        campaignMenu.AddSubItem( new MenuItem( ( isCurrentStartingLevel ? "✓ " : "" ) + $"Level {j + 1}", () =>
                        {
                            manager.ExecuteAction( action );
                            manager.CloseMenu();
                        } )
                        {
                            MenuAction = action
                        } );
                    }
                    else
                    {
                        MenuAction action = MenuAction.CreateGoToCustomCampaignLevel( fileName, displayName, levelIndex, isPublished );
                        campaignMenu.AddSubItem( new MenuItem( $"Level {j + 1}", () =>
                        {
                            manager.ExecuteAction( action );
                        } )
                        {
                            MenuAction = action
                        } );
                    }
                }

                customCampaignsMenu.AddSubItem( campaignMenu );
            }

            // Add separator and Refresh option at the bottom
            customCampaignsMenu.AddSeparator();
            customCampaignsMenu.AddSubItem( new MenuItem( "Refresh", () =>
            {
                RefreshCustomCampaignCache();
                manager.CloseMenu();
            } ) );

            parentMenu.AddSubItem( customCampaignsMenu );
        }

        public void BuildStartingLevelSubmenu( MenuItem parentMenu )
        {
            // Toggle for go to level on startup
            parentMenu.AddSubItem( new MenuItem( "Go to Level on Startup", () => { } )
            {
                IsToggleAction = true,
                ShowCheckbox = true,
                IsChecked = Main.settings.goToLevelOnStartup,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.goToLevelOnStartup = isChecked;
                }
            } );

            parentMenu.AddSeparator();

            // Current starting level with dropdown selector
            string currentCampaignName;
            if ( Main.settings.isCustomCampaignStarting )
            {
                currentCampaignName = Main.settings.customCampaignName;
            }
            else
            {
                currentCampaignName = Main.settings.campaignNum < Main.campaignDisplayNames.Length
                    ? Main.campaignDisplayNames[Main.settings.campaignNum]
                    : $"Campaign {Main.settings.campaignNum + 1}";
            }

            MenuItem setStartingLevelMenu = new MenuItem( $"Starting Level: {currentCampaignName} - Level {Main.settings.levelNum + 1}" );
            BuildCampaignLevelList( setStartingLevelMenu, true );
            parentMenu.AddSubItem( setStartingLevelMenu );

            parentMenu.AddSeparator();

            // Go to starting level
            MenuAction goToStartingAction = MenuAction.CreateGoToStartingLevel();
            parentMenu.AddSubItem( new MenuItem( goToStartingAction.DisplayName, () =>
            {
                manager.ExecuteAction( goToStartingAction );
            } )
            {
                MenuAction = goToStartingAction
            } );

            if ( HasLevel )
            {
                // Set current level as starting level
                MenuAction setCurrentAction = MenuAction.CreateSetCurrentLevelAsStarting();
                parentMenu.AddSubItem( new MenuItem( setCurrentAction.DisplayName, () =>
                {
                    manager.ExecuteAction( setCurrentAction );
                    manager.CloseMenu();
                } )
                {
                    MenuAction = setCurrentAction
                } );
            }

            // Clear starting level (reset to defaults)
            MenuAction clearAction = MenuAction.CreateClearStartingLevel();
            parentMenu.AddSubItem( new MenuItem( clearAction.DisplayName, () =>
            {
                manager.ExecuteAction( clearAction );
                manager.CloseMenu();
            } )
            {
                MenuAction = clearAction
            } );
        }

        public void BuildDebugOptionsSubmenu( MenuItem parentMenu )
        {
            // Test Dummy submenu
            MenuItem testDummyMenu = new MenuItem( "Test Dummy" );
            BuildTestDummySubmenu( testDummyMenu );
            parentMenu.AddSubItem( testDummyMenu );

            // Audio submenu
            MenuItem audioMenu = new MenuItem( "Audio" );
            BuildAudioSubmenu( audioMenu );
            parentMenu.AddSubItem( audioMenu );

            // Mouse submenu
            MenuItem mouseMenu = new MenuItem( "Mouse" );
            BuildMouseSubmenu( mouseMenu );
            parentMenu.AddSubItem( mouseMenu );

            parentMenu.AddSeparator();

            // Game Modifiers submenu
            MenuItem gameModifiersMenu = new MenuItem( "Game Modifiers" );
            BuildGameModifiersSubmenu( gameModifiersMenu );
            parentMenu.AddSubItem( gameModifiersMenu );

            // Slow Time changes Time.timeScale at once, which stalls the game's menus.
            if ( IsLive )
            {
                MenuItem slowTimeMenu = new MenuItem( "Slow Time" );
                BuildSlowTimeSubmenu( slowTimeMenu );
                parentMenu.AddSubItem( slowTimeMenu );
            }

            // Set Zoom submenu
            MenuItem setZoomMenu = new MenuItem( "Set Zoom" );
            BuildSetZoomSubmenu( setZoomMenu );
            parentMenu.AddSubItem( setZoomMenu );

            parentMenu.AddSeparator();

            MenuItem settingsProfilesMenu = new MenuItem( "Settings Profiles" );
            BuildSettingsProfilesSubmenu( settingsProfilesMenu );
            parentMenu.AddSubItem( settingsProfilesMenu );

            // Save Unity Mod Manager Settings
            parentMenu.AddSubItem( new MenuItem( "Save All Mod Settings", () =>
            {
                UnityModManagerNet.UnityModManager.SaveSettingsAndParams();
                manager.CloseMenu();
            } ) );
        }

        public void BuildTestDummySubmenu( MenuItem parentMenu )
        {
            if ( IsLive )
            {
                MenuAction spawnTestDummy = MenuAction.CreateSpawnTestDummy();
                parentMenu.AddSubItem( new MenuItem( "Spawn Test Dummy", () =>
                {
                    manager.ExecuteAction( spawnTestDummy );
                } )
                {
                    ActionId = spawnTestDummy.Id,
                    MenuAction = spawnTestDummy
                } );
            }

            bool hasLevel = HasLevel;
            parentMenu.AddSubItem( new MenuItem( "Clear All Test Dummies", () =>
            {
                TestDummyManager.RemoveAllDummies();

                // Track the clear action if recording
                if ( Main.settings.isRecordingLevelEdits && hasLevel )
                {
                    LevelEditRecord.RecordAction( LevelEditAction.CreateClearTestDummies() );
                }

                manager.CloseMenu();
            } ) );

            parentMenu.AddSubItem( new MenuItem( "Reset All Dummies", () =>
            {
                TestDummyManager.ResetAllDummies();
                manager.CloseMenu();
            } ) );

            MenuItem setAllMenu = new MenuItem( "Set All Dummies" );
            AddSetAllDummiesModeItem( setAllMenu, "Auto-Reset", TestDummyMode.AutoReset );
            AddSetAllDummiesModeItem( setAllMenu, "Locked", TestDummyMode.Locked );
            AddSetAllDummiesModeItem( setAllMenu, "Free", TestDummyMode.Free );
            parentMenu.AddSubItem( setAllMenu );

            parentMenu.AddSeparator();

            parentMenu.AddSubItem( new MenuItem( "Show DPS Overlay", (Action)null )
            {
                ShowCheckbox = true,
                IsToggleAction = true,
                IsChecked = Main.settings.showTestDummyDPS ?? true,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.showTestDummyDPS = isChecked;
                    TestDummyManager.SetDPSOverlayVisibility( isChecked );
                }
            } );
        }

        private void AddSetAllDummiesModeItem( MenuItem parentMenu, string label, TestDummyMode itemMode )
        {
            MenuItem item = new MenuItem( label, (Action)null )
            {
                ShowCheckbox = true,
                IsToggleAction = true,
                IsChecked = TestDummyManager.AllDummiesInMode( itemMode )
            };

            item.OnToggle = ( isChecked ) =>
            {
                TestDummyManager.SetAllDummiesMode( itemMode );
                foreach ( MenuItem sibling in parentMenu.SubItems )
                {
                    sibling.IsChecked = sibling == item;
                }
            };

            parentMenu.AddSubItem( item );
        }

        public void BuildAudioSubmenu( MenuItem parentMenu )
        {
            // Print Audio Played
            parentMenu.AddSubItem( new MenuItem( "Print Audio Played", (Action)null )
            {
                ShowCheckbox = true,
                IsToggleAction = true,
                IsChecked = Main.settings.printAudioPlayed,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.printAudioPlayed = isChecked;
                }
            } );

            // Suppress Announcer
            parentMenu.AddSubItem( new MenuItem( "Suppress Announcer", (Action)null )
            {
                ShowCheckbox = true,
                IsToggleAction = true,
                IsChecked = Main.settings.suppressAnnouncer,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.suppressAnnouncer = isChecked;
                }
            } );

            // Disable Flag Noise
            parentMenu.AddSubItem( new MenuItem( "Disable Flag Noise", (Action)null )
            {
                ShowCheckbox = true,
                IsToggleAction = true,
                IsChecked = Main.settings.disableFlagNoise,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.disableFlagNoise = isChecked;
                }
            } );

            // Disable Helicopter Noise
            parentMenu.AddSubItem( new MenuItem( "Disable Helicopter Noise", (Action)null )
            {
                ShowCheckbox = true,
                IsToggleAction = true,
                IsChecked = Main.settings.disableHelicopterNoise,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.disableHelicopterNoise = isChecked;
                }
            } );
        }

        public void BuildMouseSubmenu( MenuItem parentMenu )
        {
            // Show Mouse Position
            parentMenu.AddSubItem( new MenuItem( "Show Mouse Position", (Action)null )
            {
                ShowCheckbox = true,
                IsToggleAction = true,
                IsChecked = Main.settings.showMousePosition,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.showMousePosition = isChecked;
                }
            } );

            if ( IsLive )
            {
                // Copy Mouse Position to Clipboard
                MenuAction copyPositionAction = MenuAction.CreateCopyMousePosition();
                parentMenu.AddSubItem( new MenuItem( "Copy Mouse Position", () =>
                {
                    manager.ExecuteAction( copyPositionAction );
                } )
                {
                    ActionId = copyPositionAction.Id,
                    MenuAction = copyPositionAction
                } );
            }
        }

        public void BuildGameModifiersSubmenu( MenuItem parentMenu )
        {
            // One Hit Enemies
            parentMenu.AddSubItem( new MenuItem( "One Hit Enemies", (Action)null )
            {
                ShowCheckbox = true,
                IsToggleAction = true,
                IsChecked = Main.settings.oneHitEnemies,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.oneHitEnemies = isChecked;
                }
            } );

            // Disable Enemy Spawns
            parentMenu.AddSubItem( new MenuItem( "Disable Enemy Spawns", (Action)null )
            {
                ShowCheckbox = true,
                IsToggleAction = true,
                IsChecked = Main.settings.disableEnemySpawn,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.disableEnemySpawn = isChecked;
                }
            } );

            // Max Cage Spawns
            parentMenu.AddSubItem( new MenuItem( "Max Cage Spawns", (Action)null )
            {
                ShowCheckbox = true,
                IsToggleAction = true,
                IsChecked = Main.settings.maxCageSpawns,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.maxCageSpawns = isChecked;
                }
            } );

            // On-Screen Log
            parentMenu.AddSubItem( new MenuItem( "On-Screen Log", (Action)null )
            {
                ShowCheckbox = true,
                IsToggleAction = true,
                IsChecked = RocketLib.RocketMain.settings.ShowLogOnScreen,
                OnToggle = ( isChecked ) =>
                {
                    RocketLib.RocketMain.settings.ShowLogOnScreen = isChecked;
                    if ( isChecked )
                    {
                        RocketLib.Loggers.ScreenLogger.Load();
                    }
                }
            } );
        }

        public void BuildSlowTimeSubmenu( MenuItem parentMenu )
        {
            // Enable Slow Time toggle
            parentMenu.AddSubItem( new MenuItem( "Enable Slow Time", (Action)null )
            {
                ShowCheckbox = true,
                IsToggleAction = true,
                IsChecked = Main.settings.slowTime,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.slowTime = isChecked;
                    if ( isChecked )
                    {
                        Main.StartTimeSlow();
                    }
                    else
                    {
                        Main.StopTimeSlow();
                    }
                }
            } );

            parentMenu.AddSeparator();

            // Get current slow time factor for checkmarks
            float currentSlowTimeFactor = Main.settings.slowTimeFactor;

            // 0.25x
            parentMenu.AddSubItem( new MenuItem( ( Mathf.Approximately( currentSlowTimeFactor, 0.25f ) ? "✓ " : "" ) + "0.25x", () =>
            {
                Main.settings.slowTimeFactor = 0.25f;
                Main.settings.slowTime = true;
                Main.StartTimeSlow();
                manager.CloseMenu();
            } ) );

            // 0.5x
            parentMenu.AddSubItem( new MenuItem( ( Mathf.Approximately( currentSlowTimeFactor, 0.5f ) ? "✓ " : "" ) + "0.5x", () =>
            {
                Main.settings.slowTimeFactor = 0.5f;
                Main.settings.slowTime = true;
                Main.StartTimeSlow();
                manager.CloseMenu();
            } ) );

            // 0.75x
            parentMenu.AddSubItem( new MenuItem( ( Mathf.Approximately( currentSlowTimeFactor, 0.75f ) ? "✓ " : "" ) + "0.75x", () =>
            {
                Main.settings.slowTimeFactor = 0.75f;
                Main.settings.slowTime = true;
                Main.StartTimeSlow();
                manager.CloseMenu();
            } ) );

            // 1.0x (Default) - selecting this disables slow time
            parentMenu.AddSubItem( new MenuItem( ( Mathf.Approximately( currentSlowTimeFactor, 1.0f ) ? "✓ " : "" ) + "1.0x (Default)", () =>
            {
                Main.settings.slowTime = false;
                Main.StopTimeSlow();
                Main.settings.slowTimeFactor = 1.0f;
                manager.CloseMenu();
            } ) );
        }

        public void BuildSetZoomSubmenu( MenuItem parentMenu )
        {
            // Enable Zoom toggle
            parentMenu.AddSubItem( new MenuItem( "Enable Zoom", (Action)null )
            {
                ShowCheckbox = true,
                IsToggleAction = true,
                IsChecked = Main.settings.setZoom,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.setZoom = isChecked;
                    if ( isChecked )
                    {
                        SortOfFollow.zoomLevel = Main.settings.zoomLevel;
                    }
                    else
                    {
                        SortOfFollow.zoomLevel = 1.0f;
                    }
                }
            } );

            parentMenu.AddSeparator();

            // Get current zoom level for checkmarks
            float currentZoomLevel = Main.settings.zoomLevel;

            // 0.25x
            parentMenu.AddSubItem( new MenuItem( ( Mathf.Approximately( currentZoomLevel, 0.25f ) ? "✓ " : "" ) + "0.25x", () =>
            {
                SortOfFollow.zoomLevel = 0.25f;
                Main.settings.zoomLevel = 0.25f;
                Main.settings.setZoom = true;
                manager.CloseMenu();
            } ) );

            // 0.5x
            parentMenu.AddSubItem( new MenuItem( ( Mathf.Approximately( currentZoomLevel, 0.5f ) ? "✓ " : "" ) + "0.5x", () =>
            {
                SortOfFollow.zoomLevel = 0.5f;
                Main.settings.zoomLevel = 0.5f;
                Main.settings.setZoom = true;
                manager.CloseMenu();
            } ) );

            // 0.75x
            parentMenu.AddSubItem( new MenuItem( ( Mathf.Approximately( currentZoomLevel, 0.75f ) ? "✓ " : "" ) + "0.75x", () =>
            {
                SortOfFollow.zoomLevel = 0.75f;
                Main.settings.zoomLevel = 0.75f;
                Main.settings.setZoom = true;
                manager.CloseMenu();
            } ) );

            // 1.0x (Default) - selecting this disables zoom
            parentMenu.AddSubItem( new MenuItem( ( Mathf.Approximately( currentZoomLevel, 1.0f ) ? "✓ " : "" ) + "1.0x (Default)", () =>
            {
                SortOfFollow.zoomLevel = 1.0f;
                Main.settings.zoomLevel = 1.0f;
                Main.settings.setZoom = false;
                manager.CloseMenu();
            } ) );

            // 1.25x
            parentMenu.AddSubItem( new MenuItem( ( Mathf.Approximately( currentZoomLevel, 1.25f ) ? "✓ " : "" ) + "1.25x", () =>
            {
                SortOfFollow.zoomLevel = 1.25f;
                Main.settings.zoomLevel = 1.25f;
                Main.settings.setZoom = true;
                manager.CloseMenu();
            } ) );

            // 1.5x
            parentMenu.AddSubItem( new MenuItem( ( Mathf.Approximately( currentZoomLevel, 1.5f ) ? "✓ " : "" ) + "1.5x", () =>
            {
                SortOfFollow.zoomLevel = 1.5f;
                Main.settings.zoomLevel = 1.5f;
                Main.settings.setZoom = true;
                manager.CloseMenu();
            } ) );

            // 1.75x
            parentMenu.AddSubItem( new MenuItem( ( Mathf.Approximately( currentZoomLevel, 1.75f ) ? "✓ " : "" ) + "1.75x", () =>
            {
                SortOfFollow.zoomLevel = 1.75f;
                Main.settings.zoomLevel = 1.75f;
                Main.settings.setZoom = true;
                manager.CloseMenu();
            } ) );

            // 2.0x
            parentMenu.AddSubItem( new MenuItem( ( Mathf.Approximately( currentZoomLevel, 2.0f ) ? "✓ " : "" ) + "2.0x", () =>
            {
                SortOfFollow.zoomLevel = 2.0f;
                Main.settings.zoomLevel = 2.0f;
                Main.settings.setZoom = true;
                manager.CloseMenu();
            } ) );
        }

        public void BuildSettingsProfilesSubmenu( MenuItem parentMenu )
        {
            if ( !string.IsNullOrEmpty( Main.settings.lastLoadedProfileName ) )
            {
                MenuItem currentItem = new MenuItem( $"Current: {Main.settings.lastLoadedProfileName}" );
                currentItem.Enabled = false;
                parentMenu.AddSubItem( currentItem );
                parentMenu.AddSeparator();
            }

            MenuItem loadMenu = new MenuItem( "Load Profile" );
            List<string> profiles = Main.settings.GetAvailableProfiles();
            if ( profiles.Count > 0 )
            {
                foreach ( string profile in profiles )
                {
                    string profileName = profile;
                    loadMenu.AddSubItem( new MenuItem( profileName, () =>
                    {
                        Main.settings.LoadFromProfile( profileName );
                        manager.CloseMenu();
                    } ) );
                }
            }
            else
            {
                MenuItem noProfilesItem = new MenuItem( "(No saved profiles)" );
                noProfilesItem.Enabled = false;
                loadMenu.AddSubItem( noProfilesItem );
            }
            parentMenu.AddSubItem( loadMenu );

            MenuItem saveMenu = new MenuItem( "Save Current As" );

            saveMenu.AddSubItem( new MenuItem( "New Profile...", () =>
            {
                manager.CloseMenu();
                ShowProfileNameDialog( false, "", ( profileName ) =>
                {
                    Main.settings.SaveToProfile( profileName );
                } );
            } ) );

            if ( profiles.Count > 0 )
            {
                saveMenu.AddSeparator();
            }

            foreach ( string profile in profiles )
            {
                string profileName = profile;
                saveMenu.AddSubItem( new MenuItem( $"{profileName} (Overwrite)", () =>
                {
                    Main.settings.SaveToProfile( profileName );
                    manager.CloseMenu();
                } ) );
            }


            parentMenu.AddSubItem( saveMenu );

            if ( profiles.Count > 0 )
            {
                MenuItem deleteMenu = new MenuItem( "Delete Profile" );
                foreach ( string profile in profiles )
                {
                    string profileName = profile;
                    deleteMenu.AddSubItem( new MenuItem( profileName, () =>
                    {
                        Main.settings.DeleteProfile( profileName );
                        manager.CloseMenu();
                    } ) );
                }
                parentMenu.AddSubItem( deleteMenu );
            }
        }

        public void BuildTeleportSubmenu( MenuItem parentMenu )
        {
            // Spawn option toggles (mutually exclusive)
            parentMenu.AddSubItem( new MenuItem( "Spawn at Custom Waypoint", () => { } )
            {
                IsToggleAction = true,
                ShowCheckbox = true,
                IsChecked = Main.settings.changeSpawn,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.changeSpawn = isChecked;
                    // If enabling this option, disable the other
                    if ( isChecked )
                    {
                        Main.settings.changeSpawnFinal = false;
                    }
                    // Update all checkbox states in the menu
                    if ( manager.CurrentMenu != null )
                    {
                        manager.UpdateSpawnToggleStates( manager.CurrentMenu.GetItems() );
                    }
                }
            } );

            parentMenu.AddSubItem( new MenuItem( "Spawn at Final Checkpoint", () => { } )
            {
                IsToggleAction = true,
                ShowCheckbox = true,
                IsChecked = Main.settings.changeSpawnFinal,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.changeSpawnFinal = isChecked;
                    // If enabling this option, disable the other
                    if ( isChecked )
                    {
                        Main.settings.changeSpawn = false;
                    }
                    // Update all checkbox states in the menu
                    if ( manager.CurrentMenu != null )
                    {
                        manager.UpdateSpawnToggleStates( manager.CurrentMenu.GetItems() );
                    }
                }
            } );

            parentMenu.AddSeparator();

            // Custom spawn options
            AddWaypointMenuItem( parentMenu, MenuAction.CreateSetCustomSpawn() );
            AddWaypointMenuItem( parentMenu, MenuAction.CreateGoToCustomSpawn() );

            if ( HasLevel )
            {
                parentMenu.AddSubItem( new MenuItem( "Clear Custom Spawn", () =>
                {
                    Main.ClearCustomSpawnForCurrentLevel();
                    manager.CloseMenu();
                } ) );
            }

            AddWaypointMenuItem( parentMenu, MenuAction.CreateGoToFinalCheckpoint() );

            parentMenu.AddSeparator();

            // Set waypoints
            AddWaypointMenuItem( parentMenu, MenuAction.CreateSetWaypoint( 1 ) );
            AddWaypointMenuItem( parentMenu, MenuAction.CreateSetWaypoint( 2 ) );
            AddWaypointMenuItem( parentMenu, MenuAction.CreateSetWaypoint( 3 ) );

            parentMenu.AddSeparator();

            // Go to waypoints
            AddWaypointMenuItem( parentMenu, MenuAction.CreateGoToWaypoint( 1 ) );
            AddWaypointMenuItem( parentMenu, MenuAction.CreateGoToWaypoint( 2 ) );
            AddWaypointMenuItem( parentMenu, MenuAction.CreateGoToWaypoint( 3 ) );

            // Clear waypoints
            parentMenu.AddSubItem( new MenuItem( "Clear All Waypoints", () =>
            {
                Main.ClearAllWaypoints();
                manager.CloseMenu();
            } ) );
        }

        public void BuildLevelEditRecordingSubmenu( MenuItem parentMenu )
        {
            // Enable automatic replay toggle
            parentMenu.AddSubItem( new MenuItem( "Enable Auto-Replay", () => { } )
            {
                IsToggleAction = true,
                ShowCheckbox = true,
                IsChecked = Main.settings.enableLevelEditReplay,
                OnToggle = ( isChecked ) =>
                {
                    Main.settings.enableLevelEditReplay = isChecked;
                    Main.settings.Save( Main.mod );
                }
            } );

            parentMenu.AddSeparator();

            // Recording controls
            if ( !Main.settings.isRecordingLevelEdits )
            {
                parentMenu.AddSubItem( new MenuItem( "Start Recording", () =>
                {
                    Main.settings.isRecordingLevelEdits = true;
                    manager.CloseMenu();
                } ) );
            }
            else
            {
                parentMenu.AddSubItem( new MenuItem( "Stop Recording", () =>
                {
                    Main.settings.isRecordingLevelEdits = false;
                    Main.settings.Save( Main.mod );
                    manager.CloseMenu();
                } ) );
            }

            parentMenu.AddSeparator();

            // Manage Level Edits
            parentMenu.AddSubItem( new MenuItem( "Manage Level Edits...", () =>
            {
                LevelEditManagerUI.Show();
                manager.CloseMenu();
            } ) );

            if ( IsLive )
            {
                // Mass Delete Tool
                MenuAction massDeleteAction = MenuAction.CreateMassDelete();
                parentMenu.AddSubItem( new MenuItem( massDeleteAction.DisplayName, () =>
                {
                    manager.ExecuteAction( massDeleteAction );
                } )
                {
                    ActionId = massDeleteAction.Id,
                    MenuAction = massDeleteAction
                } );
            }

            parentMenu.AddSeparator();

            if ( HasLevel )
            {
                // Clear edits for current level
                string currentLevelKey = Main.GetCurrentLevelKey();
                bool hasEditsForCurrentLevel = Main.settings.levelEditRecords.ContainsKey( currentLevelKey );

                MenuItem clearCurrentItem = new MenuItem(
                    $"Clear Edits for Current Level{( hasEditsForCurrentLevel ? $" ({Main.settings.levelEditRecords[currentLevelKey].Actions.Count} actions)" : " (none)" )}", () =>
                    {
                        if ( Main.settings.levelEditRecords.ContainsKey( currentLevelKey ) )
                        {
                            Main.settings.levelEditRecords.Remove( currentLevelKey );
                            Main.settings.Save( Main.mod );
                        }
                        manager.CloseMenu();
                    } );
                clearCurrentItem.Enabled = hasEditsForCurrentLevel;
                parentMenu.AddSubItem( clearCurrentItem );
            }

            // Clear all edits
            int totalEditCount = 0;
            foreach ( LevelEditRecord record in Main.settings.levelEditRecords.Values )
            {
                totalEditCount += record.Actions.Count;
            }

            MenuItem clearAllItem = new MenuItem( $"Clear All Level Edits ({Main.settings.levelEditRecords.Count} levels, {totalEditCount} actions)", () =>
            {
                Main.settings.levelEditRecords.Clear();
                Main.settings.Save( Main.mod );
                manager.CloseMenu();
            } );
            clearAllItem.Enabled = Main.settings.levelEditRecords.Count > 0;
            parentMenu.AddSubItem( clearAllItem );
        }

        public bool BuildContextActions( GameObject targetObject )
        {
            if ( targetObject == null )
            {
                return false;
            }

            // Check if it's a unit
            Unit unit = targetObject.GetComponent<Unit>();
            if ( unit != null && unit.IsEnemy && unit.playerNum < 0 )
            {
                manager.CurrentMenu.AddItem( MenuItem.CreateHeader( "Enemy Actions" ) );
                manager.CurrentMenu.AddSeparator();

                MenuAction killAction = MenuAction.CreateKillEnemy( unit );
                MenuItem killItem = new MenuItem( killAction.DisplayName, () =>
                {
                    manager.ExecuteAction( killAction );
                } )
                {
                    ActionId = killAction.Id,
                    MenuAction = killAction,
                    ShowCheckbox = true,
                    IsChecked = Main.settings.selectedQuickAction != null && killAction.Id == Main.settings.selectedQuickAction.Id
                };
                manager.CurrentMenu.AddItem( killItem );

                MenuAction toggleAction = MenuAction.CreateToggleFriendly( unit );
                MenuItem toggleItem = new MenuItem( "Make Friendly", () =>
                {
                    unit.playerNum = 0;

                    // Make the unit forget about players
                    if ( unit.enemyAI != null )
                    {
                        unit.enemyAI.ForgetPlayer();
                    }

                    manager.CloseMenu();
                } )
                {
                    ActionId = toggleAction.Id,
                    MenuAction = toggleAction,
                    ShowCheckbox = true,
                    IsChecked = Main.settings.selectedQuickAction != null && toggleAction.Id == Main.settings.selectedQuickAction.Id
                };
                manager.CurrentMenu.AddItem( toggleItem );

                MenuAction cloneAction = MenuAction.CreateCloneUnit( unit );
                MenuItem cloneItem = new MenuItem( "Clone Enemy", () =>
                {
                    manager.ExecuteAction( cloneAction );
                } )
                {
                    ActionId = cloneAction.Id,
                    MenuAction = cloneAction,
                    ShowCheckbox = true,
                    IsChecked = Main.settings.selectedQuickAction != null && cloneAction.Id == Main.settings.selectedQuickAction.Id
                };
                manager.CurrentMenu.AddItem( cloneItem );

                MenuAction grabAction = MenuAction.CreateGrabEnemy( unit );
                MenuItem grabItem = new MenuItem( grabAction.DisplayName, () =>
                {
                    manager.ExecuteAction( grabAction );
                } )
                {
                    ActionId = grabAction.Id,
                    MenuAction = grabAction,
                    ShowCheckbox = true,
                    IsChecked = Main.settings.selectedQuickAction != null && grabAction.Id == Main.settings.selectedQuickAction.Id
                };
                manager.CurrentMenu.AddItem( grabItem );

                manager.CurrentMenu.AddSeparator();
            }
            // Check if it's a friendly unit (either originally friendly or made friendly)
            else if ( unit != null && ( !unit.IsEnemy || ( unit.IsEnemy && unit.playerNum >= 0 ) ) )
            {
                // Check if it's the player character
                bool isPlayer = false;
                if ( HeroController.players != null )
                {
                    foreach ( Player player in HeroController.players )
                    {
                        if ( player != null && player.character == unit )
                        {
                            isPlayer = true;
                            break;
                        }
                    }
                }

                if ( isPlayer )
                {
                    manager.CurrentMenu.AddItem( MenuItem.CreateHeader( "Player Actions" ) );
                    manager.CurrentMenu.AddSeparator();

                    MenuAction giveLifeAction = MenuAction.CreateGiveExtraLife( unit );
                    MenuItem giveLifeItem = new MenuItem( "Give Extra Life", () =>
                    {
                        manager.ExecuteAction( giveLifeAction );
                    } )
                    {
                        ActionId = giveLifeAction.Id,
                        MenuAction = giveLifeAction,
                        ShowCheckbox = true,
                        IsChecked = Main.settings.selectedQuickAction != null && giveLifeAction.Id == Main.settings.selectedQuickAction.Id
                    };
                    manager.CurrentMenu.AddItem( giveLifeItem );

                    MenuAction refillSpecialAction = MenuAction.CreateRefillSpecial( unit );
                    MenuItem refillSpecialItem = new MenuItem( "Refill Special", () =>
                    {
                        manager.ExecuteAction( refillSpecialAction );
                    } )
                    {
                        ActionId = refillSpecialAction.Id,
                        MenuAction = refillSpecialAction,
                        ShowCheckbox = true,
                        IsChecked = Main.settings.selectedQuickAction != null && refillSpecialAction.Id == Main.settings.selectedQuickAction.Id
                    };
                    manager.CurrentMenu.AddItem( refillSpecialItem );

                    MenuAction grabPlayerAction = MenuAction.CreateGrabPlayer( unit );
                    MenuItem grabPlayerItem = new MenuItem( "Grab Player", () =>
                    {
                        manager.ExecuteAction( grabPlayerAction );
                    } )
                    {
                        ActionId = grabPlayerAction.Id,
                        MenuAction = grabPlayerAction,
                        ShowCheckbox = true,
                        IsChecked = Main.settings.selectedQuickAction != null && grabPlayerAction.Id == Main.settings.selectedQuickAction.Id
                    };
                    manager.CurrentMenu.AddItem( grabPlayerItem );

                    // Only show bro switching options if Swap Bros is available
                    if ( SwapBrosIntegration.IsAvailable )
                    {
                        List<string> availableBros = SwapBrosIntegration.GetAvailableBros();
                        if ( availableBros.Count > 0 )
                        {
                            MenuItem switchToMenu = new MenuItem( "Switch to", () => { } );
                            manager.CurrentMenu.AddItem( switchToMenu );

                            // Find the player number for this unit
                            int playerNum = 0;
                            for ( int i = 0; i < HeroController.players.Length; i++ )
                            {
                                if ( HeroController.players[i] != null && HeroController.players[i].character == unit )
                                {
                                    playerNum = i;
                                    break;
                                }
                            }

                            string currentBroName = SwapBrosIntegration.GetCurrentBroName( playerNum );

                            if ( Main.settings.switchBroMenuGrouped )
                            {
                                BuildGroupedSwitchBroMenu( switchToMenu, availableBros, currentBroName, playerNum );
                            }
                            else
                            {
                                foreach ( string broName in availableBros )
                                {
                                    AddSwitchBroItem( switchToMenu, broName, string.Equals( broName, currentBroName, StringComparison.OrdinalIgnoreCase ), playerNum );
                                }
                            }
                        }
                    }

                    // Add Flex Powers submenu
                    MenuItem flexPowersMenu = new MenuItem( "Flex Powers" );

                    // Air Jump
                    MenuAction airJumpAction = MenuAction.CreateGiveFlexAirJump( unit );
                    MenuItem airJumpItem = new MenuItem( "Give Air Jump", () =>
                    {
                        manager.ExecuteAction( airJumpAction );
                    } )
                    {
                        ActionId = airJumpAction.Id,
                        MenuAction = airJumpAction,
                        ShowCheckbox = true,
                        IsChecked = Main.settings.selectedQuickAction != null && airJumpAction.Id == Main.settings.selectedQuickAction.Id
                    };
                    flexPowersMenu.AddSubItem( airJumpItem );

                    // Invulnerability
                    MenuAction invulnerabilityAction = MenuAction.CreateGiveFlexInvulnerability( unit );
                    MenuItem invulnerabilityItem = new MenuItem( "Give Invulnerability", () =>
                    {
                        manager.ExecuteAction( invulnerabilityAction );
                    } )
                    {
                        ActionId = invulnerabilityAction.Id,
                        MenuAction = invulnerabilityAction,
                        ShowCheckbox = true,
                        IsChecked = Main.settings.selectedQuickAction != null && invulnerabilityAction.Id == Main.settings.selectedQuickAction.Id
                    };
                    flexPowersMenu.AddSubItem( invulnerabilityItem );

                    // Golden Light
                    MenuAction goldenLightAction = MenuAction.CreateGiveFlexGoldenLight( unit );
                    MenuItem goldenLightItem = new MenuItem( "Give Golden Light", () =>
                    {
                        manager.ExecuteAction( goldenLightAction );
                    } )
                    {
                        ActionId = goldenLightAction.Id,
                        MenuAction = goldenLightAction,
                        ShowCheckbox = true,
                        IsChecked = Main.settings.selectedQuickAction != null && goldenLightAction.Id == Main.settings.selectedQuickAction.Id
                    };
                    flexPowersMenu.AddSubItem( goldenLightItem );

                    // Teleport
                    MenuAction teleportAction = MenuAction.CreateGiveFlexTeleport( unit );
                    MenuItem teleportItem = new MenuItem( "Give Teleport", () =>
                    {
                        manager.ExecuteAction( teleportAction );
                    } )
                    {
                        ActionId = teleportAction.Id,
                        MenuAction = teleportAction,
                        ShowCheckbox = true,
                        IsChecked = Main.settings.selectedQuickAction != null && teleportAction.Id == Main.settings.selectedQuickAction.Id
                    };
                    flexPowersMenu.AddSubItem( teleportItem );

                    flexPowersMenu.AddSeparator();

                    // Clear Flex Power
                    MenuAction clearFlexAction = MenuAction.CreateClearFlexPower( unit );
                    MenuItem clearFlexItem = new MenuItem( "Clear Flex Power", () =>
                    {
                        manager.ExecuteAction( clearFlexAction );
                    } )
                    {
                        ActionId = clearFlexAction.Id,
                        MenuAction = clearFlexAction,
                        ShowCheckbox = true,
                        IsChecked = Main.settings.selectedQuickAction != null && clearFlexAction.Id == Main.settings.selectedQuickAction.Id
                    };
                    flexPowersMenu.AddSubItem( clearFlexItem );

                    manager.CurrentMenu.AddItem( flexPowersMenu );

                    // Add Special Ammo submenu
                    MenuItem specialAmmoMenu = new MenuItem( "Special Ammo" );

                    // Airstrike
                    MenuAction airstrikeAction = MenuAction.CreateGiveSpecialAmmoAirstrike( unit );
                    MenuItem airstrikeItem = new MenuItem( "Give Airstrike", () =>
                    {
                        manager.ExecuteAction( airstrikeAction );
                    } )
                    {
                        ActionId = airstrikeAction.Id,
                        MenuAction = airstrikeAction,
                        ShowCheckbox = true,
                        IsChecked = Main.settings.selectedQuickAction != null && airstrikeAction.Id == Main.settings.selectedQuickAction.Id
                    };
                    specialAmmoMenu.AddSubItem( airstrikeItem );

                    // Time Slow
                    MenuAction timeslowAction = MenuAction.CreateGiveSpecialAmmoTimeslow( unit );
                    MenuItem timeslowItem = new MenuItem( "Give Time Slow", () =>
                    {
                        manager.ExecuteAction( timeslowAction );
                    } )
                    {
                        ActionId = timeslowAction.Id,
                        MenuAction = timeslowAction,
                        ShowCheckbox = true,
                        IsChecked = Main.settings.selectedQuickAction != null && timeslowAction.Id == Main.settings.selectedQuickAction.Id
                    };
                    specialAmmoMenu.AddSubItem( timeslowItem );

                    // RC Car
                    MenuAction rcCarAction = MenuAction.CreateGiveSpecialAmmoRemoteControlCar( unit );
                    MenuItem rcCarItem = new MenuItem( "Give RC Car", () =>
                    {
                        manager.ExecuteAction( rcCarAction );
                    } )
                    {
                        ActionId = rcCarAction.Id,
                        MenuAction = rcCarAction,
                        ShowCheckbox = true,
                        IsChecked = Main.settings.selectedQuickAction != null && rcCarAction.Id == Main.settings.selectedQuickAction.Id
                    };
                    specialAmmoMenu.AddSubItem( rcCarItem );

                    // Mech Drop
                    MenuAction mechDropAction = MenuAction.CreateGiveSpecialAmmoMechDrop( unit );
                    MenuItem mechDropItem = new MenuItem( "Give Mech Drop", () =>
                    {
                        manager.ExecuteAction( mechDropAction );
                    } )
                    {
                        ActionId = mechDropAction.Id,
                        MenuAction = mechDropAction,
                        ShowCheckbox = true,
                        IsChecked = Main.settings.selectedQuickAction != null && mechDropAction.Id == Main.settings.selectedQuickAction.Id
                    };
                    specialAmmoMenu.AddSubItem( mechDropItem );

                    // Alien Pheromones
                    MenuAction alienPheromonesAction = MenuAction.CreateGiveSpecialAmmoAlienPheromones( unit );
                    MenuItem alienPheromonesItem = new MenuItem( "Give Alien Pheromones", () =>
                    {
                        manager.ExecuteAction( alienPheromonesAction );
                    } )
                    {
                        ActionId = alienPheromonesAction.Id,
                        MenuAction = alienPheromonesAction,
                        ShowCheckbox = true,
                        IsChecked = Main.settings.selectedQuickAction != null && alienPheromonesAction.Id == Main.settings.selectedQuickAction.Id
                    };
                    specialAmmoMenu.AddSubItem( alienPheromonesItem );

                    // Steroids
                    MenuAction steroidsAction = MenuAction.CreateGiveSpecialAmmoSteroids( unit );
                    MenuItem steroidsItem = new MenuItem( "Give Steroids", () =>
                    {
                        manager.ExecuteAction( steroidsAction );
                    } )
                    {
                        ActionId = steroidsAction.Id,
                        MenuAction = steroidsAction,
                        ShowCheckbox = true,
                        IsChecked = Main.settings.selectedQuickAction != null && steroidsAction.Id == Main.settings.selectedQuickAction.Id
                    };
                    specialAmmoMenu.AddSubItem( steroidsItem );

                    specialAmmoMenu.AddSeparator();

                    // Clear Special Ammo
                    MenuAction clearAmmoAction = MenuAction.CreateClearSpecialAmmo( unit );
                    MenuItem clearAmmoItem = new MenuItem( "Clear Special Ammo", () =>
                    {
                        manager.ExecuteAction( clearAmmoAction );
                    } )
                    {
                        ActionId = clearAmmoAction.Id,
                        MenuAction = clearAmmoAction,
                        ShowCheckbox = true,
                        IsChecked = Main.settings.selectedQuickAction != null && clearAmmoAction.Id == Main.settings.selectedQuickAction.Id
                    };
                    specialAmmoMenu.AddSubItem( clearAmmoItem );

                    manager.CurrentMenu.AddItem( specialAmmoMenu );
                }
                else
                {
                    // Check if this was originally an enemy that was made friendly
                    if ( unit.IsEnemy && unit.playerNum >= 0 )
                    {
                        manager.CurrentMenu.AddItem( MenuItem.CreateHeader( "Friendly Unit Actions" ) );
                        manager.CurrentMenu.AddSeparator();

                        MenuAction makeEnemyAction = MenuAction.CreateToggleFriendly( unit );
                        MenuItem makeEnemyItem = new MenuItem( "Make Enemy", () =>
                        {
                            unit.playerNum = -1;
                            manager.CloseMenu();
                        } )
                        {
                            ActionId = makeEnemyAction.Id,
                            MenuAction = makeEnemyAction,
                            ShowCheckbox = true,
                            IsChecked = Main.settings.selectedQuickAction != null && makeEnemyAction.Id == Main.settings.selectedQuickAction.Id
                        };
                        manager.CurrentMenu.AddItem( makeEnemyItem );

                        MenuAction grabFriendlyAction = MenuAction.CreateGrabEnemy( unit );
                        MenuItem grabFriendlyItem = new MenuItem( "Grab Unit", () =>
                        {
                            manager.ExecuteAction( grabFriendlyAction );
                        } )
                        {
                            ActionId = grabFriendlyAction.Id,
                            MenuAction = grabFriendlyAction,
                            ShowCheckbox = true,
                            IsChecked = Main.settings.selectedQuickAction != null && grabFriendlyAction.Id == Main.settings.selectedQuickAction.Id
                        };
                        manager.CurrentMenu.AddItem( grabFriendlyItem );
                    }
                    else
                    {
                        // Originally friendly unit (like rescued prisoners)
                        manager.CurrentMenu.AddItem( MenuItem.CreateHeader( "Friendly Unit Actions" ) );
                        manager.CurrentMenu.AddSeparator();

                        MenuAction grabFriendlyAction = MenuAction.CreateGrabEnemy( unit );
                        MenuItem grabFriendlyItem = new MenuItem( "Grab Unit", () =>
                        {
                            manager.ExecuteAction( grabFriendlyAction );
                        } )
                        {
                            ActionId = grabFriendlyAction.Id,
                            MenuAction = grabFriendlyAction,
                            ShowCheckbox = true,
                            IsChecked = Main.settings.selectedQuickAction != null && grabFriendlyAction.Id == Main.settings.selectedQuickAction.Id
                        };
                        manager.CurrentMenu.AddItem( grabFriendlyItem );
                    }
                }

                manager.CurrentMenu.AddSeparator();
            }

            // Check if it's a block
            Block block = targetObject.GetComponent<Block>();
            if ( block != null && !block.destroyed )
            {
                manager.CurrentMenu.AddItem( MenuItem.CreateHeader( "Block Actions" ) );
                manager.CurrentMenu.AddSeparator();

                MenuAction destroyAction = MenuAction.CreateDestroyBlock( block );
                MenuItem destroyItem = new MenuItem( destroyAction.DisplayName, () =>
                {
                    manager.ExecuteAction( destroyAction );
                    manager.CloseMenu();
                } )
                {
                    ActionId = destroyAction.Id,
                    MenuAction = destroyAction,
                    ShowCheckbox = true,
                    IsChecked = Main.settings.selectedQuickAction != null && destroyAction.Id == Main.settings.selectedQuickAction.Id
                };
                manager.CurrentMenu.AddItem( destroyItem );

                // Only show clone option for blocks we support
                BlockType? clonableType = manager.GetBlockTypeFromGroundType( block.groundType, block );
                if ( clonableType.HasValue )
                {
                    MenuAction cloneBlockAction = MenuAction.CreateCloneBlock( block );
                    MenuItem cloneBlockItem = new MenuItem( "Clone Block", () =>
                    {
                        manager.ExecuteAction( cloneBlockAction );
                    } )
                    {
                        ActionId = cloneBlockAction.Id,
                        MenuAction = cloneBlockAction,
                        ShowCheckbox = true,
                        IsChecked = Main.settings.selectedQuickAction != null && cloneBlockAction.Id == Main.settings.selectedQuickAction.Id
                    };
                    manager.CurrentMenu.AddItem( cloneBlockItem );
                }

                manager.CurrentMenu.AddSeparator();
            }

            // Return true if any context actions were added
            return unit != null || ( block != null && !block.destroyed );
        }

        // Helper Methods

        public void AddWaypointMenuItem( MenuItem parentMenu, MenuAction action )
        {
            if ( !IsActionAvailable( action, menuContext ) )
            {
                return;
            }

            parentMenu.AddSubItem( new MenuItem( action.DisplayName, () =>
            {
                manager.ExecuteAction( action );
            } ) );
        }

        public void AddBlockMenuItem( MenuItem parentMenu, BlockType blockType, string displayName )
        {
            MenuAction action = MenuAction.CreateSpawnBlock( blockType );
            if ( !IsActionAvailable( action, menuContext ) )
            {
                return;
            }

            parentMenu.AddSubItem( new MenuItem( displayName, () =>
            {
                manager.ExecuteAction( action );
            } )
            {
                ActionId = action.Id,
                MenuAction = action
            } );
        }


        public static void ShowProfileNameDialog( bool overwrite, string existingName, Action<string> callback )
        {
            showProfileNameDialog = true;
            profileNameInput = overwrite ? existingName : "";
            isOverwriteMode = overwrite;
            profileToOverwrite = existingName;
            profileNameCallback = callback;
        }

        public static void DrawProfileNameDialog()
        {
            if ( !showProfileNameDialog )
            {
                return;
            }

            GUI.color = new Color( 0, 0, 0, 0.7f );
            GUI.DrawTexture( new Rect( 0, 0, Screen.width, Screen.height ), Texture2D.whiteTexture );
            GUI.color = Color.white;

            Rect dialogRect = new Rect( ( Screen.width - 400 ) / 2, ( Screen.height - 150 ) / 2, 400, 150 );

            GUI.Window( 99998, dialogRect, DrawProfileDialogContents, isOverwriteMode ? $"Overwrite Profile: {profileToOverwrite}" : "New Profile" );
        }

        private static void DrawProfileDialogContents( int windowID )
        {
            GUILayout.Space( 10 );

            GUILayout.Label( "Profile Name:" );
            profileNameInput = GUILayout.TextField( profileNameInput, 30 );

            GUILayout.Space( 20 );

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            if ( GUILayout.Button( "Save", GUILayout.Width( 100 ) ) )
            {
                if ( !string.IsNullOrEmpty( profileNameInput ) && ValidateProfileName( profileNameInput ) )
                {
                    profileNameCallback?.Invoke( profileNameInput );
                    showProfileNameDialog = false;
                    profileNameInput = "";
                }
            }

            GUILayout.Space( 10 );

            if ( GUILayout.Button( "Cancel", GUILayout.Width( 100 ) ) )
            {
                showProfileNameDialog = false;
                profileNameInput = "";
            }

            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private static bool ValidateProfileName( string name )
        {
            if ( string.IsNullOrEmpty( name ) )
            {
                return false;
            }

            foreach ( char c in name )
            {
                if ( !char.IsLetterOrDigit( c ) && c != ' ' && c != '-' && c != '_' )
                {
                    return false;
                }
            }

            return true;
        }

        private void AddSwitchBroItem( MenuItem parent, string broName, bool isCurrent, int playerNum )
        {
            string displayName = isCurrent ? "✓ " + broName : broName;
            MenuItem item = new MenuItem( displayName, () =>
            {
                if ( SwapBrosIntegration.SwapToBroByName( playerNum, broName ) )
                {
                    manager.CloseMenu();
                }
            } );
            parent.AddSubItem( item );
        }

        private void BuildGroupedSwitchBroMenu( MenuItem switchToMenu, List<string> availableBros, string currentBroName, int playerNum )
        {
            HashSet<string> availableSet = new HashSet<string>( availableBros, StringComparer.OrdinalIgnoreCase );

            List<string> normalBros = SwapBrosIntegration.GetAllNormalBros();
            List<string> expendabros = SwapBrosIntegration.GetAllExpendabros();
            List<string> unfinishedBros = SwapBrosIntegration.GetAllUnfinishedBros();

            // Track every bro that belongs to a known category so the remainder can be treated as Custom
            HashSet<string> categorized = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
            foreach ( string b in normalBros )
            {
                categorized.Add( b );
            }
            foreach ( string b in expendabros )
            {
                categorized.Add( b );
            }
            foreach ( string b in unfinishedBros )
            {
                categorized.Add( b );
            }

            AddCategoryIfNonEmpty( switchToMenu, "Vanilla", normalBros, availableSet, currentBroName, playerNum );
            AddCategoryIfNonEmpty( switchToMenu, "Expendabros", expendabros, availableSet, currentBroName, playerNum );
            AddCategoryIfNonEmpty( switchToMenu, "Unfinished", unfinishedBros, availableSet, currentBroName, playerNum );

            List<string> customBros = availableBros.Where( b => !categorized.Contains( b ) ).ToList();
            if ( customBros.Count > 0 )
            {
                MenuItem customMenu = new MenuItem( "Custom", () => { } );
                switchToMenu.AddSubItem( customMenu );
                foreach ( string broName in customBros )
                {
                    AddSwitchBroItem( customMenu, broName, string.Equals( broName, currentBroName, StringComparison.OrdinalIgnoreCase ), playerNum );
                }
            }
        }

        private void AddCategoryIfNonEmpty( MenuItem switchToMenu, string categoryName, List<string> categoryBros, HashSet<string> availableSet, string currentBroName,
            int playerNum )
        {
            List<string> filtered = categoryBros.Where( b => availableSet.Contains( b ) ).ToList();
            if ( filtered.Count == 0 )
            {
                return;
            }

            MenuItem categoryMenu = new MenuItem( categoryName, () => { } );
            switchToMenu.AddSubItem( categoryMenu );
            foreach ( string broName in filtered )
            {
                AddSwitchBroItem( categoryMenu, broName, string.Equals( broName, currentBroName, StringComparison.OrdinalIgnoreCase ), playerNum );
            }
        }
        #endregion
    }
}
