using System;
using System.Collections.Generic;
using System.Xml.Serialization;
using RocketLib.Utils;
using UnityEngine;

namespace Utility_Mod
{
    [Serializable]
    public enum LevelEditActionType
    {
        SpawnUnit,
        SpawnBlock,
        DestroyBlock,
        SpawnDoodad,
        Teleport,
        SpawnZipline,
        MassDelete,
        SpawnTestDummy,
        ClearTestDummies
    }

    [Serializable]
    public class LevelEditAction
    {
        [XmlAttribute] public LevelEditActionType ActionType { get; set; }

        [XmlAttribute] public float X { get; set; }

        [XmlAttribute] public float Y { get; set; }

        // For zipline - second point position
        [XmlAttribute] public float X2 { get; set; }

        [XmlAttribute] public float Y2 { get; set; }

        // For spawn actions - XML serializer doesn't handle nullable enums well
        [XmlIgnore] public UnitType? UnitType { get; set; }

        [XmlIgnore] public BlockType? BlockType { get; set; }

        [XmlIgnore] public SpawnableDoodadType? DoodadType { get; set; }

        // Workarounds for XML serialization of nullable enums
        [XmlAttribute( "UnitType" )]
        public string UnitTypeString
        {
            get { return UnitType.HasValue ? UnitType.Value.ToString() : null; }
            set
            {
                if ( !string.IsNullOrEmpty( value ) )
                {
                    try
                    {
                        UnitType = (UnitType)Enum.Parse( typeof( UnitType ), value );
                    }
                    catch
                    {
                        UnitType = null;
                    }
                }
                else
                {
                    UnitType = null;
                }
            }
        }

        [XmlAttribute( "BlockType" )]
        public string BlockTypeString
        {
            get { return BlockType.HasValue ? BlockType.Value.ToString() : null; }
            set
            {
                if ( !string.IsNullOrEmpty( value ) )
                {
                    try
                    {
                        BlockType = (BlockType)Enum.Parse( typeof( BlockType ), value );
                    }
                    catch
                    {
                        BlockType = null;
                    }
                }
                else
                {
                    BlockType = null;
                }
            }
        }

        [XmlAttribute( "DoodadType" )]
        public string DoodadTypeString
        {
            get { return DoodadType.HasValue ? DoodadType.Value.ToString() : null; }
            set
            {
                if ( !string.IsNullOrEmpty( value ) )
                {
                    try
                    {
                        DoodadType = (SpawnableDoodadType)Enum.Parse( typeof( SpawnableDoodadType ), value );
                    }
                    catch
                    {
                        DoodadType = null;
                    }
                }
                else
                {
                    DoodadType = null;
                }
            }
        }

        // Parameterless constructor required for XML serialization
        public LevelEditAction()
        {
        }

        // Constructor for unit spawn
        public static LevelEditAction CreateUnitSpawn( Vector3 position, UnitType unitType )
        {
            return new LevelEditAction
            {
                ActionType = LevelEditActionType.SpawnUnit,
                X = position.x,
                Y = position.y,
                UnitType = unitType
            };
        }

        // Constructor for block spawn
        public static LevelEditAction CreateBlockSpawn( Vector3 position, BlockType blockType )
        {
            return new LevelEditAction
            {
                ActionType = LevelEditActionType.SpawnBlock,
                X = position.x,
                Y = position.y,
                BlockType = blockType
            };
        }

        // Constructor for block destroy
        public static LevelEditAction CreateBlockDestroy( Vector3 position )
        {
            return new LevelEditAction
            {
                ActionType = LevelEditActionType.DestroyBlock,
                X = position.x,
                Y = position.y
            };
        }

        // Constructor for doodad spawn
        public static LevelEditAction CreateDoodadSpawn( Vector3 position, SpawnableDoodadType doodadType )
        {
            return new LevelEditAction
            {
                ActionType = LevelEditActionType.SpawnDoodad,
                X = position.x,
                Y = position.y,
                DoodadType = doodadType
            };
        }

        // Constructor for teleport
        public static LevelEditAction CreateTeleport( Vector3 position )
        {
            return new LevelEditAction
            {
                ActionType = LevelEditActionType.Teleport,
                X = position.x,
                Y = position.y
            };
        }

        // Constructor for zipline
        public static LevelEditAction CreateZipline( Vector3 position1, Vector3 position2 )
        {
            return new LevelEditAction
            {
                ActionType = LevelEditActionType.SpawnZipline,
                X = position1.x,
                Y = position1.y,
                X2 = position2.x,
                Y2 = position2.y
            };
        }

        // Constructor for mass delete
        public static LevelEditAction CreateMassDelete( Vector3 startPos, Vector3 endPos )
        {
            return new LevelEditAction
            {
                ActionType = LevelEditActionType.MassDelete,
                X = startPos.x,
                Y = startPos.y,
                X2 = endPos.x,
                Y2 = endPos.y
            };
        }

        // Constructor for test dummy spawn
        public static LevelEditAction CreateTestDummySpawn( Vector3 position )
        {
            return new LevelEditAction
            {
                ActionType = LevelEditActionType.SpawnTestDummy,
                X = position.x,
                Y = position.y
            };
        }

        // Constructor for clear test dummies
        public static LevelEditAction CreateClearTestDummies()
        {
            return new LevelEditAction
            {
                ActionType = LevelEditActionType.ClearTestDummies
            };
        }

        // Execute the action
        public void Execute()
        {
            Vector3 loadOffset = new Vector3( Map.lastXLoadOffset * 16f, Map.lastYLoadOffset * 16f, 0 );
            Vector3 position = new Vector3( X, Y, 0 ) - loadOffset;
            Vector3 position2 = new Vector3( X2, Y2, 0 ) - loadOffset;
            bool isLoaded = Mathf.Round( position.x / 16f ) >= 0 && Mathf.Round( position.y / 16f ) >= 0;

            switch ( ActionType )
            {
                case LevelEditActionType.SpawnUnit:
                    if ( UnitType.HasValue && isLoaded )
                    {
                        Main.SpawnUnit( UnitType.Value, position );
                    }
                    break;

                case LevelEditActionType.SpawnBlock:
                    if ( BlockType.HasValue )
                    {
                        Main.SpawnBlock( position, BlockType.Value );
                    }
                    break;

                case LevelEditActionType.DestroyBlock:
                    // Find and destroy block at position
                    DestroyBlockAtPosition( position );
                    break;

                case LevelEditActionType.SpawnDoodad:
                    if ( DoodadType.HasValue )
                    {
                        Main.SpawnDoodad( position, DoodadType.Value );
                    }
                    break;

                case LevelEditActionType.Teleport:
                    if ( isLoaded )
                    {
                        Main.TeleportToCoords( position.x, position.y );
                    }
                    break;

                case LevelEditActionType.SpawnZipline:
                    SpawnAndConnectZipline( position, position2 );
                    break;

                case LevelEditActionType.MassDelete:
                    if ( Mathf.Round( Mathf.Max( position.x, position2.x ) / 16f ) >= 0 && Mathf.Round( Mathf.Max( position.y, position2.y ) / 16f ) >= 0 )
                    {
                        ExecuteMassDelete( position, position2 );
                    }
                    break;

                case LevelEditActionType.SpawnTestDummy:
                    if ( isLoaded )
                    {
                        TestDummyManager.SpawnTestDummy( position );
                    }
                    break;

                case LevelEditActionType.ClearTestDummies:
                    TestDummyManager.RemoveAllDummies();
                    break;
            }
        }

        private void SpawnAndConnectZipline( Vector3 position1, Vector3 position2 )
        {
            // Spawn first zipline point
            GameObject firstPoint = Main.SpawnDoodad( position1, SpawnableDoodadType.ZiplinePoint );
            if ( firstPoint == null )
            {
                return;
            }

            ZiplinePoint ziplinePoint1 = firstPoint.GetComponent<ZiplinePoint>();
            if ( ziplinePoint1 == null )
            {
                return;
            }

            // Spawn second zipline point
            GameObject secondPoint = Main.SpawnDoodad( position2, SpawnableDoodadType.ZiplinePoint );
            if ( secondPoint == null )
            {
                return;
            }

            ZiplinePoint ziplinePoint2 = secondPoint.GetComponent<ZiplinePoint>();
            if ( ziplinePoint2 == null )
            {
                return;
            }

            // Connect the two points
            ziplinePoint1.otherPoint = ziplinePoint2;
            ziplinePoint1.SetupZipline();
        }

        private void DestroyBlockAtPosition( Vector3 position )
        {
            // Find block at this position
            int blockX = Mathf.RoundToInt( position.x / 16f );
            int blockY = Mathf.RoundToInt( position.y / 16f );

            // Use Map's proper deletion method for foreground blocks (handles all types including ladders and indestructible blocks)
            Map.ClearForegroundBlock( blockX, blockY );
        }

        private void ExecuteMassDelete( Vector3 startPos, Vector3 endPos )
        {
            // Get the context menu manager and execute mass delete
            ContextMenuManager manager = ContextMenuManager.Instance;
            if ( manager != null && manager.modes != null )
            {
                manager.modes.PerformMassDelete( startPos, endPos );
            }
        }
    }

    [Serializable]
    public class LevelEditRecord
    {
        [XmlAttribute] public string LevelKey { get; set; }

        [XmlArray( "Actions" )]
        [XmlArrayItem( "Action" )]
        public List<LevelEditAction> Actions { get; set; }

        public LevelEditRecord()
        {
            Actions = new List<LevelEditAction>();
        }

        public static void RecordAction( LevelEditAction action )
        {
            if ( action == null )
            {
                return;
            }

            string levelKey = Main.GetCurrentLevelKey();
            if ( string.IsNullOrEmpty( levelKey ) )
            {
                return;
            }

            if ( !Main.settings.levelEditRecords.ContainsKey( levelKey ) )
            {
                Main.settings.levelEditRecords[levelKey] = new LevelEditRecord { LevelKey = levelKey };
            }

            action.X += Map.lastXLoadOffset * 16f;
            action.Y += Map.lastYLoadOffset * 16f;
            action.X2 += Map.lastXLoadOffset * 16f;
            action.Y2 += Map.lastYLoadOffset * 16f;
            Main.settings.levelEditRecords[levelKey].Actions.Add( action );
        }
    }
}
