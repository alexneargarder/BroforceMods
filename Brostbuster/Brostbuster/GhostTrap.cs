using System;
using System.Collections.Generic;
using BroMakerLib;
using BroMakerLib.CustomObjects.Projectiles;
using BroMakerLib.Loggers;
using Effects;
using UnityEngine;

namespace Brostbuster
{
    internal class GhostTrap : CustomGrenade
    {
        // Audio
        public AudioClip trapOpen;
        public AudioClip trapMain;
        public AudioClip trapClosing;
        public AudioClip trapClosed;
        protected AudioSource trapAudio;
        protected int currentClip = 0;
        protected float shutdownTime = 0f;

        // Visuals
        protected int frame = 0;
        protected float counter = 0f;
        protected const float trapWidth = 224f;
        protected const float trapHeight = 128f;

        protected float trapFramerate = 0.145f;

        // Starting from 0
        protected const int lastOpeningFrame = 9;
        protected const int lastFrame = 19;

        // State
        public enum TrapState
        {
            Thrown = 0,
            Opening = 1,
            Open = 2,
            Closing = 3,
            ClosingAnimation = 4,
            Closed = 5
        }

        public TrapState state = TrapState.Thrown;
        public float runTime = 0f;
        protected float attractCounter = 0f;
        public bool expediteClose = false;

        // Hit detection
        public float topLeftX, topLeftY, topRightX, topRightY, bottomX, bottomY;
        public float topFloatingY, leftFloatingX, rightFloatingX;
        public const float width = 120f;
        public const float height = 130f;
        public static Dictionary<Unit, FloatingObject> grabbedUnits = new Dictionary<Unit, FloatingObject>();
        public static Dictionary<BroforceObject, FloatingObject> grabbedObjects = new Dictionary<BroforceObject, FloatingObject>();
        public List<FloatingObject> floatingObjects = new List<FloatingObject>();
        public List<Unit> ignoredUnits = new List<Unit>();
        public int killedUnits = 0;
        public int thrownBy = -1;

        protected override void Awake()
        {
            try
            {
                if ( sprite == null )
                {
                    SpriteLowerLeftPixel = new Vector2( 0, trapHeight );
                    SpritePixelDimensions = new Vector2( trapWidth, trapHeight );
                    spriteWidth = trapWidth;
                    spriteHeight = trapHeight;
                    SpriteOffset = new Vector3( 9, 60, 0 );
                }

                DefaultSoundHolder = ( HeroController.GetHeroPrefab( HeroType.SnakeBroSkin ) as SnakeBroskin ).specialGrenade.soundHolder;

                base.Awake();

                // Setup Variables
                disabledAtStart = false;
                shrink = false;
                trailType = TrailType.ColorTrail;
                rotationSpeedMultiplier = 0f;
                lifeLossOnBounce = false;
                deathOnBounce = false;
                destroyInsideWalls = false;
                startLife = 10000f;
                life = 10000f;

                if ( trapAudio == null )
                {
                    if ( gameObject.GetComponent<AudioSource>() == null )
                    {
                        trapAudio = gameObject.AddComponent<AudioSource>();
                        trapAudio.rolloffMode = AudioRolloffMode.Logarithmic;
                        trapAudio.minDistance = 300f;
                        trapAudio.dopplerLevel = 0.1f;
                        trapAudio.maxDistance = 3000f;
                        trapAudio.spatialBlend = 1f;
                        trapAudio.volume = 0.33f;
                    }
                    else
                    {
                        trapAudio = GetComponent<AudioSource>();
                    }
                }

                // Needed for transparent sprites
                gameObject.layer = 28;
            }
            catch ( Exception ex )
            {
                BMLogger.Error( "GhostTrap projectile failed in Awake", bro: "Brostbuster", ex: ex );
            }
        }

        public override void PrefabSetup()
        {
            trapOpen = ResourcesController.GetAudioClip( SoundPath, "trapOpen.wav" );
            trapMain = ResourcesController.GetAudioClip( SoundPath, "trapMain.wav" );
            trapClosing = ResourcesController.GetAudioClip( SoundPath, "trapClosing.wav" );
            trapClosed = ResourcesController.GetAudioClip( SoundPath, "trapClosed.wav" );
        }

        // Called when picking up and throwing already thrown grenade
        public override void ThrowGrenade( float XI, float YI, float newX, float newY, int _playerNum )
        {
            //base.ThrowGrenade(XI, YI, newX, newY, _playerNum);
        }

        // Called on first throw
        public override void Launch( float newX, float newY, float xI, float yI )
        {
            base.Launch( newX, newY, xI, yI );
            startLife = 10000f;
            life = 10000f;
        }

        // Don't register grenade
        protected override void RegisterGrenade()
        {
        }

        // Don't bounce off door infinitely
        protected override void HitFragile()
        {
            Vector3 vector = new Vector3( xI, yI, 0f );
            Vector3 normalized = vector.normalized;
            Collider[] array = Physics.OverlapSphere( new Vector3( X + normalized.x * 2f, Y + normalized.y * 2f, 0f ), 2f, fragileLayer );
            for ( int i = 0; i < array.Length; i++ )
            {
                EffectsController.CreateProjectilePuff( X, Y );
                if ( array[i].GetComponent<DoorDoodad>() != null && state != TrapState.Closed )
                {
                    Bounce( true, false );
                }
                else
                {
                    array[i].gameObject.SendMessage( "Damage", new DamageObject( 1, damageType, xI, yI, X, Y, this ), SendMessageOptions.DontRequireReceiver );
                }
            }
        }

        protected override bool Update()
        {
            base.Update();

            runTime += t;

            // Opening or Open
            switch ( state )
            {
                case TrapState.Opening:
                case TrapState.Open:
                    {
                        counter += t;
                        if ( counter > trapFramerate )
                        {
                            counter -= trapFramerate;
                            ++frame;
                            if ( state != TrapState.Open && frame == lastOpeningFrame + 1 )
                            {
                                trapFramerate = 0.08f;
                                state = TrapState.Open;
                            }
                            else if ( frame > lastFrame )
                            {
                                frame = lastOpeningFrame + 1;
                            }
                            sprite.SetLowerLeftPixel( frame * trapWidth, trapHeight );
                        }

                        attractCounter += t;
                        if ( runTime < 6f && attractCounter >= 0.0334f )
                        {
                            attractCounter -= 0.0334f;
                            Map.AttractMooks( X, Y, 200f, 100f );
                        }


                        if ( state > TrapState.Opening )
                        {
                            // Don't start grabbing units until trap is open
                            FindObjects();
                        }


                        // Play next clip
                        if ( trapAudio.clip.length - trapAudio.time <= 0.02f )
                        {
                            // Start playing main audio clip
                            if ( currentClip == 0 )
                            {
                                trapAudio.clip = trapMain;
                                trapAudio.Play();
                                ++currentClip;
                            }
                            // Play closing clip
                            else
                            {
                                trapAudio.clip = trapClosing;
                                trapAudio.Play();
                                currentClip = 2;
                            }
                        }

                        // Start closing trap after closing audio clip has played for a second
                        if ( runTime > 8f )
                        {
                            trapFramerate = 0.08f;
                            runTime = 10f;
                            state = TrapState.Closing;
                        }

                        break;
                    }
                case TrapState.Closing:
                    {
                        counter += t;
                        if ( counter > trapFramerate )
                        {
                            counter -= trapFramerate;
                            --frame;
                            if ( frame < lastOpeningFrame + 1 )
                            {
                                frame = lastFrame;
                            }
                            sprite.SetLowerLeftPixel( frame * trapWidth, trapHeight );
                        }

                        if ( runTime < 14f )
                        {
                            FindObjects();
                        }

                        if ( currentClip == 2 && trapAudio.clip.length - trapAudio.time <= 0.02f )
                        {
                            trapAudio.clip = trapClosed;
                            trapAudio.Play();
                            ++currentClip;
                            shutdownTime = trapClosed.length + 0.1f;
                        }

                        // Speed up trap closing by moving to final clip
                        if ( expediteClose && runTime > 12f && floatingObjects.Count == 0 && currentClip == 2 )
                        {
                            trapAudio.clip = trapClosed;
                            trapAudio.Play();
                            ++currentClip;
                            runTime = 15.5f;
                            shutdownTime = trapClosed.length + 0.1f;
                        }

                        if ( runTime > 16f )
                        {
                            CloseTrap();
                        }
                        break;
                    }
                case TrapState.ClosingAnimation:
                    {
                        // Animate closing
                        counter += t;
                        if ( counter > trapFramerate )
                        {
                            counter -= trapFramerate;
                            --frame;
                            // Finished closing
                            if ( frame < 0 )
                            {
                                frame = 0;
                                xI = 0;
                                yI = 0;
                                state = TrapState.Closed;
                            }
                            sprite.SetLowerLeftPixel( frame * trapWidth, trapHeight );
                        }
                        break;
                    }
                case TrapState.Closed:
                    {
                        CheckReturnTrap();
                        sprite.SetLowerLeftPixel( 0, trapHeight );
                        if ( shutdownTime > 0f )
                        {
                            shutdownTime -= t;
                            if ( shutdownTime <= 0 )
                            {
                                trapAudio.enabled = false;
                            }
                        }
                        break;
                    }
                default:
                    break;
            }

            return true;
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();

            MoveUnits();
        }

        protected override void RunMovement()
        {
            if ( state == TrapState.Thrown || state == TrapState.Closed )
            {
                base.RunMovement();
                if ( Y < 0 )
                {
                    DestroyGrenade();
                }
            }
        }

        protected override void Bounce( bool bounceX, bool bounceY )
        {
            if ( state != TrapState.Closed && bounceY && yI <= 0f )
            {
                ActivateTrap();
                yI = 0f;
                xI = 0f;
            }
            else
            {
                base.Bounce( bounceX, bounceY );
            }
        }

        protected override void RunWarnings()
        {
        }

        public override void Death()
        {
            if ( state == TrapState.Closed && runTime > 100f )
            {
                DestroyGrenade();
            }
        }

        protected override void DestroyGrenade()
        {
            Destroy( gameObject );
        }

        protected override void OnDestroy()
        {
            ReleaseUnits();

            base.OnDestroy();
        }

        protected void ActivateTrap()
        {
            runTime = 0.5f;
            state = TrapState.Opening;

            trapAudio.clip = trapOpen;
            trapAudio.loop = false;
            trapAudio.Play();

            // Set triangle bounds
            bottomX = X;
            bottomY = Y - 10f;
            topRightX = bottomX + width;
            topRightY = bottomY + height;
            topLeftX = bottomX - width;
            topLeftY = topRightY;

            // Controls where the enemies are allowed to be
            topFloatingY = Y + 110f;
            leftFloatingX = X - 90f;
            rightFloatingX = X + 90f;
        }

        public void StartClosingTrap()
        {
            expediteClose = true;
            if ( state == TrapState.Thrown )
            {
                ActivateTrap();
            }
            else if ( state < TrapState.Closing )
            {
                trapFramerate = 0.08f;
                runTime = 10f;
                state = TrapState.Closing;
                trapAudio.clip = trapClosing;
                trapAudio.Play();
                currentClip = 2;
            }
        }

        public void CloseTrap()
        {
            frame = lastOpeningFrame;
            counter = 0;
            trapFramerate = 0.11f;
            state = TrapState.ClosingAnimation;
            sprite.SetLowerLeftPixel( frame * trapWidth, trapHeight );
            ReleaseUnits();
        }

        protected void CheckReturnTrap()
        {
            if ( state == TrapState.Closed )
            {
                // Only return to owner if still living
                if ( firedBy != null && ( firedBy as TestVanDammeAnim ).health > 0 )
                {
                    float f = firedBy.transform.position.x - X;
                    float f2 = firedBy.transform.position.y + 10f - Y;
                    if ( Mathf.Abs( f ) < 9f && Mathf.Abs( f2 ) < 14f )
                    {
                        Brostbuster bro = firedBy as Brostbuster;
                        if ( bro && killedUnits > 0 )
                        {
                            bro.ReturnTrap();
                        }
                        Sound.GetInstance().PlaySoundEffectAt( soundHolder.powerUp, 0.7f, transform.position, 0.95f + UnityEngine.Random.value * 0.1f, true, false, false, 0f );
                        EffectsController.CreatePuffDisappearEffect( X, Y + 3f, 0f, 0f );
                        DestroyGrenade();
                    }
                }
                // Return to any brostbuster if original owner is dead
                else
                {
                    for ( int i = 0; i < HeroController.players.Length; ++i )
                    {
                        if ( HeroController.players[i] != null && HeroController.players[i].IsAliveAndSpawnedHero() )
                        {
                            if ( HeroController.players[i].character is Brostbuster bro )
                            {
                                float f = bro.transform.position.x - X;
                                float f2 = bro.transform.position.y + 10f - Y;
                                if ( Mathf.Abs( f ) < 9f && Mathf.Abs( f2 ) < 14f )
                                {
                                    if ( killedUnits > 0 )
                                    {
                                        bro.ReturnTrap();
                                    }
                                    Sound.GetInstance().PlaySoundEffectAt( soundHolder.powerUp, 0.7f, transform.position, 0.95f + UnityEngine.Random.value * 0.1f, true, false,
                                        false, 0f );
                                    EffectsController.CreatePuffDisappearEffect( X, Y + 3f, 0f, 0f );
                                    DestroyGrenade();
                                }
                            }
                        }
                    }
                }
            }
        }

        private float Sign( float p1X, float p1Y, float p2X, float p2Y, float p3X, float p3Y )
        {
            return ( p1X - p3X ) * ( p2Y - p3Y ) - ( p2X - p3X ) * ( p1Y - p3Y );
        }

        private bool ShouldGrabUnit( float x, float y )
        {
            float d1, d2, d3;
            bool has_neg, has_pos;

            d1 = Sign( x, y, topLeftX, topLeftY, topRightX, topRightY );
            d2 = Sign( x, y, topRightX, topRightY, bottomX, bottomY );
            d3 = Sign( x, y, bottomX, bottomY, topLeftX, topLeftY );

            has_neg = d1 < 0 || d2 < 0 || d3 < 0;
            has_pos = d1 > 0 || d2 > 0 || d3 > 0;

            return !( has_neg && has_pos );
        }

        protected void AddUnit( Unit unit )
        {
            FloatingObject floatUnit = new FloatingObject( unit, this );
            floatingObjects.Add( floatUnit );
            grabbedUnits.Add( unit, floatUnit );
            unit.Panic( 1000f, true );
            if ( unit is Mook )
            {
                ( unit as Mook ).SetInvulnerable( float.MaxValue );
            }
            Map.units.Remove( unit );
        }

        protected void AddObject( BroforceObject grabbedObject )
        {
            if ( grabbedObject is Projectile projectile )
            {
                Map.projectiles.Remove( projectile );
            }
            else if ( grabbedObject is Grenade grenade )
            {
                Map.grenades.Remove( grenade );
                grenade.GetFieldValue<ProjectileTrail>( "createdTrail" )?.EffectDie();
            }
            grabbedObject.enabled = false;
            FloatingObject floatObject = new FloatingObject( grabbedObject, this );
            floatingObjects.Add( floatObject );
            grabbedObjects.Add( grabbedObject, floatObject );
        }

        protected void FindObjects()
        {
            // Find nearby units
            for ( int i = 0; i < Map.units.Count; ++i )
            {
                Unit unit = Map.units[i];
                // Check that unit is not null, is not a player, is not dead, and is not already grabbed by this trap or another
                if ( unit != null && unit.gameObject.activeSelf && GameModeController.DoesPlayerNumDamage( thrownBy, unit.playerNum ) && unit.health > 0 &&
                     !grabbedUnits.ContainsKey( unit ) && !ignoredUnits.Contains( unit ) )
                {
                    // Ignore all vehicles and bosses
                    if ( unit.CompareTag( "Boss" ) || unit.CompareTag( "Metal" ) || unit is SatanMiniboss || unit is DolphLundrenSoldier || unit is Tank ||
                         unit is MookVehicleDigger )
                    {
                        ignoredUnits.Add( unit );
                        continue;
                    }
                    // Check unit is in rectangle around trap
                    if ( Tools.FastAbsWithinRange( unit.X - bottomX, 50f ) && Tools.FastAbsWithinRange( unit.Y - bottomY, 20f ) )
                    {
                        AddUnit( unit );
                    }
                    // Check unit is in trap triangle
                    else if ( Tools.FastAbsWithinRange( unit.X - bottomX, width ) )
                    {
                        float num = unit.Y - bottomY;
                        // Check that unit is within the possible vertical range of the trap, is above the trap, and is inside the trap triangle
                        if ( Tools.FastAbsWithinRange( num, height ) && Mathf.Sign( num ) == 1f && ShouldGrabUnit( unit.X, unit.Y ) )
                        {
                            AddUnit( unit );
                        }
                    }
                }
            }

            // Don't catch projectiles when closing
            if ( state < TrapState.Closing )
            {
                // Find nearby projectile
                for ( int i = 0; i < Map.projectiles.Count; ++i )
                {
                    Projectile projectile = Map.projectiles[i];
                    // Check that projectile is not null, damages the player, and is not already grabbed by this trap or another
                    if ( projectile != null && projectile.gameObject.activeSelf && GameModeController.DoesPlayerNumDamage( projectile.playerNum, thrownBy ) &&
                         !grabbedObjects.ContainsKey( projectile ) )
                    {
                        // Check projectile is in rectangle around trap
                        if ( Tools.FastAbsWithinRange( projectile.X - bottomX, 50f ) && Tools.FastAbsWithinRange( projectile.Y - bottomY, 20f ) )
                        {
                            AddObject( projectile );
                        }
                        // Check projectile is in trap triangle
                        else if ( Tools.FastAbsWithinRange( projectile.X - bottomX, width ) )
                        {
                            float num = projectile.Y - bottomY;
                            // Check that projectile is within the possible vertical range of the trap, is above the trap, and is inside the trap triangle
                            if ( Tools.FastAbsWithinRange( num, height ) && Mathf.Sign( num ) == 1f && ShouldGrabUnit( projectile.X, projectile.Y ) )
                            {
                                AddObject( projectile );
                            }
                        }
                    }
                }

                // Find nearby grenades
                for ( int i = 0; i < Map.grenades.Count; ++i )
                {
                    Grenade grenade = Map.grenades[i];
                    // Check that projectile is not null, damages the player, and is not already grabbed by this trap or another
                    if ( grenade != null && grenade.gameObject.activeSelf && GameModeController.DoesPlayerNumDamage( grenade.playerNum, thrownBy ) &&
                         !grabbedObjects.ContainsKey( grenade ) )
                    {
                        // Check projectile is in rectangle around trap
                        if ( Tools.FastAbsWithinRange( grenade.X - bottomX, 50f ) && Tools.FastAbsWithinRange( grenade.Y - bottomY, 20f ) )
                        {
                            AddObject( grenade );
                        }
                        // Check projectile is in trap triangle
                        else if ( Tools.FastAbsWithinRange( grenade.X - bottomX, width ) )
                        {
                            float num = grenade.Y - bottomY;
                            // Check that projectile is within the possible vertical range of the trap, is above the trap, and is inside the trap triangle
                            if ( Tools.FastAbsWithinRange( num, height ) && Mathf.Sign( num ) == 1f && ShouldGrabUnit( grenade.X, grenade.Y ) )
                            {
                                AddObject( grenade );
                            }
                        }
                    }
                }
            }
        }

        protected void MoveUnits()
        {
            if ( state == TrapState.Open )
            {
                // Iterate backwards since units may be destroyed during this loop
                for ( int i = floatingObjects.Count - 1; i >= 0; --i )
                {
                    floatingObjects[i].MoveObject( t );
                }
            }
            else
            {
                // Iterate backwards since units may be destroyed during this loop
                for ( int i = floatingObjects.Count - 1; i >= 0; --i )
                {
                    floatingObjects[i].MoveUnitToCenter( t );
                }
            }
        }

        protected void ReleaseUnits()
        {
            if ( Map.units == null || Map.projectiles == null || Map.grenades == null )
            {
                return;
            }

            for ( int i = 0; i < floatingObjects.Count; ++i )
            {
                BroforceObject trappedObject = floatingObjects[i].trappedObject;
                if ( trappedObject == null )
                {
                    continue;
                }

                floatingObjects[i].ReleaseObject();
                if ( trappedObject is Unit trappedUnit )
                {
                    grabbedUnits.Remove( trappedUnit );
                    ReleaseUnit( trappedUnit );
                    Map.units.Add( trappedUnit );
                }
                else if ( trappedObject is Projectile trappedProjectile )
                {
                    grabbedObjects.Remove( trappedProjectile );
                    Map.projectiles.Add( trappedProjectile );
                }
                else if ( trappedObject is Grenade trappedGrenade )
                {
                    grabbedObjects.Remove( trappedGrenade );
                    Map.grenades.Add( trappedGrenade );
                }
            }
            floatingObjects.Clear();
        }

        protected void ReleaseUnit( Unit unit )
        {
            unit.xI = 0f;
            unit.yI = 0f;

            if ( ( unit is Mook || unit is Animal || unit is Villager ) && unit.health > 0 && unit.GetFieldValue<float>( "blindTime" ) > 0f )
            {
                unit.SetFieldValue( "blindTime", 0f );
                unit.CallMethod( "StopBeingBlind" );
            }

            if ( unit is Mook mook )
            {
                mook.SetFieldValue( "_invulnerableTime", 0f );
                mook.invulnerable = false;
            }
        }
    }
}
