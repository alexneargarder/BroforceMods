/**
 * TODO
 *
 * Fix other player dying when one player finishes level via zip line in hell
 *
 * Helicopter stays and level doesn't end on special challenge levels
 *
**/

using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityModManagerNet;

namespace IronBro_Multiplayer_Mod
{
    internal static class Main
    {
        public static UnityModManager.ModEntry mod;
        public static bool enabled;
        public static Settings settings;
        public static int playersFinished = 0;
        public static GameModeController control;
        public static Map map;
        public static Helicopter heli;

        private static bool Load( UnityModManager.ModEntry modEntry )
        {
            modEntry.OnGUI = OnGUI;
            modEntry.OnSaveGUI = OnSaveGUI;
            modEntry.OnToggle = OnToggle;
            settings = Settings.Load<Settings>( modEntry );


            Harmony harmony = new Harmony( modEntry.Info.Id );
            Assembly assembly = Assembly.GetExecutingAssembly();
            harmony.PatchAll( assembly );
            mod = modEntry;

            return true;
        }

        private static void OnGUI( UnityModManager.ModEntry modEntry )
        {
            settings.helicopterWait = GUILayout.Toggle( settings.helicopterWait, "Helicopter waits for all players", GUILayout.Width( 300f ) );
        }

        private static void OnSaveGUI( UnityModManager.ModEntry modEntry )
        {
            settings.Save( modEntry );
        }

        private static bool OnToggle( UnityModManager.ModEntry modEntry, bool value )
        {
            enabled = value;
            return true;
        }

        public static void Log( String str )
        {
            if ( mod != null )
            {
                mod.Logger.Log( str );
            }
        }

        public static bool AllPlayersAboard()
        {
            return HeroController.GetPlayersOnHelicopterAmount() > 0 && HeroController.GetPlayersOnHelicopterAmount() == HeroController.GetPlayersAliveCount();
        }

        // IsOverFinish only calls LevelFinish on the boarding player's own machine
        public static void FinishLevelIfAllAboard()
        {
            if ( !GameModeController.LevelFinished && AllPlayersAboard() )
            {
                GameModeController.LevelFinish( LevelResult.Success );
                Map.StartLevelEndExplosionsOverNetwork();
            }
        }
    }
}
