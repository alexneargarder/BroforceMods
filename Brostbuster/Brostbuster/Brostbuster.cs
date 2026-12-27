using System;
using System.Collections.Generic;
using System.Reflection;
using BroMakerLib;
using BroMakerLib.CustomObjects.Bros;
using BroMakerLib.CustomObjects.Projectiles;
using HarmonyLib;
using UnityEngine;

namespace Brostbuster
{
    [HeroPreset( "Brostbuster", HeroType.Rambro )]
    public class Brostbuster : CustomHero
    {
        // Proton beam
        private LineRenderer protonLine1;
        private LineRenderer protonLine1Cap;
        private LineRenderer protonLine2;
        private Material[] protonLine2Mats;
        protected Vector3 protonLineHitpoint;
        protected const float protonLineRange = 500;
        protected const float offsetSpeed = 4f;
        protected const float swaySpeedLerpM = 1f;
        protected const int protonUnitDamage = 1;
        protected const int protonWallDamage = 1;
        protected float currentOffset = 0f;
        protected float currentOffset2 = 0f;
        protected float sparkCooldown = 0;
        protected float flameCooldown = 0;
        protected float muzzleFlashCooldown = 0f;
        protected int protonLine2Frame = 0;
        protected float protonLine2FrameCounter = 0f;
        protected float protonDamageCooldown = 0f;
        protected float fireKnockbackCooldown = 0f;
        protected float effectCooldown = 0f;
        public static System.Random rnd = new System.Random();
        protected LayerMask fragileGroundLayer;
        public AudioClip protonStartup;
        public AudioClip protonBeamStartup;
        public AudioClip protonLoop;
        public AudioClip protonEnd;
        public AudioSource protonAudio;
        protected bool playedBeamStartup = false;
        protected float startupTime = 0f;
        protected float shutdownTime = 0f;
        protected float currentGunPosition = 0f;

        // Ghost Trap
        private GhostTrap trapPrefab, currentTrap;

        // Melee
        protected int SlimerTraps = 0;
        protected bool usingSlimerMelee = false;
        protected bool playedSlimerAudio = false;
        protected bool alreadySpawnedSlimer = false;
        private Slimer slimerPrefab, currentSlimer;
        public static Color SlimerColor = new Color( 0.058824f, 1f, 0f );
        protected bool throwingMook = false;
        public AudioClip slimerTrapOpen;
        public AudioSource slimerPortalSource;

        // Variants
        [SaveableSetting] public static bool filterVariants = false;
        [SaveableSetting] public static List<int> enabledVariants = new List<int> { 0, 1, 2, 3 };

        private static readonly List<Brostbuster> allBrostbusters = new List<Brostbuster>();

        #region General
        public override void PreloadAssets()
        {
            PreloadSprites( DirectoryPath,
                new List<string> { "protonLine1.png", "protonLine1End.png", "protonLine21.png", "protonLine22.png", "protonLine23.png", "protonLine24.png" } );
            PreloadSprites( ProjectilePath, new List<string> { "GhostTrap.png", "Slimer.png" } );

            PreloadSounds( SoundPath, new List<string>
            {
                "protonStartup.wav", "protonStartup2.wav", "protonLoop.wav", "protonEnd.wav", "slimerTrapOpen.wav", "freeze1.wav", "freeze2.wav", "freeze3.wav", "freeze4.wav",
                "freeze5.wav", "freeze6.wav", "freeze7.wav", "freeze8.wav", "slimer1.wav", "slimer2.wav", "slimer3.wav", "slimer4.wav", "trapOpen.wav", "trapMain.wav",
                "trapClosing.wav", "trapClosed.wav"
            } );
        }

        public override void HarmonyPatches( Harmony harmony )
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            harmony.PatchAll( assembly );
        }

        public override int GetVariant()
        {
            List<int> allowedVariants;
            if ( filterVariants )
            {
                allowedVariants = new List<int>( enabledVariants );
            }
            else
            {
                allowedVariants = new List<int> { 0, 1, 2, 3 };
            }

            return GetUniqueVariant( allowedVariants );
        }

        public override void UIOptions()
        {
            base.UIOptions();

            filterVariants = GUILayout.Toggle( filterVariants, "Only spawn with certain skins" );
            if ( filterVariants )
            {
                GUILayout.Space( 15 );
                bool rayStantz = enabledVariants.Contains( 0 );
                bool peterVenkman = enabledVariants.Contains( 1 );
                bool egonSpengler = enabledVariants.Contains( 2 );
                bool winstonZeddemore = enabledVariants.Contains( 3 );

                if ( rayStantz != ( rayStantz = GUILayout.Toggle( rayStantz, "Ray Stantz" ) ) )
                {
                    if ( rayStantz )
                    {
                        enabledVariants.Add( 0 );
                    }
                    else
                    {
                        enabledVariants.Remove( 0 );
                    }
                }

                if ( peterVenkman != ( peterVenkman = GUILayout.Toggle( peterVenkman, "Peter Venkman" ) ) )
                {
                    if ( peterVenkman )
                    {
                        enabledVariants.Add( 1 );
                    }
                    else
                    {
                        enabledVariants.Remove( 1 );
                    }
                }

                if ( egonSpengler != ( egonSpengler = GUILayout.Toggle( egonSpengler, "Egon Spengler" ) ) )
                {
                    if ( egonSpengler )
                    {
                        enabledVariants.Add( 2 );
                    }
                    else
                    {
                        enabledVariants.Remove( 2 );
                    }
                }

                if ( winstonZeddemore != ( winstonZeddemore = GUILayout.Toggle( winstonZeddemore, "Winston Zeddemore" ) ) )
                {
                    if ( winstonZeddemore )
                    {
                        enabledVariants.Add( 3 );
                    }
                    else
                    {
                        enabledVariants.Remove( 3 );
                    }
                }
            }
        }

        public override void BeforePrefabSetup()
        {
            SoundHolderVoiceType = SoundHolderVoiceTypes.MaleLight;
        }

        public override void AfterPrefabSetup()
        {
            protonStartup = ResourcesController.GetAudioClip( SoundPath, "protonStartup.wav" );
            protonBeamStartup = ResourcesController.GetAudioClip( SoundPath, "protonStartup2.wav" );
            protonLoop = ResourcesController.GetAudioClip( SoundPath, "protonLoop.wav" );
            protonEnd = ResourcesController.GetAudioClip( SoundPath, "protonEnd.wav" );
            slimerTrapOpen = ResourcesController.GetAudioClip( SoundPath, "slimerTrapOpen.wav" );

            protonAudio = gameObject.AddComponent<AudioSource>();
            protonAudio.rolloffMode = AudioRolloffMode.Linear;
            protonAudio.minDistance = 200f;
            protonAudio.dopplerLevel = 0.1f;
            protonAudio.maxDistance = 500f;
            protonAudio.spatialBlend = 1f;
            protonAudio.volume = 0.33f;
        }

        protected override void Awake()
        {
            deduplicateVariants = true;
            useCustomMelee = true;
            base.Awake();
            allBrostbusters.Add( this );

            protonLine1 = new GameObject( "ProtonLine1", new Type[] { typeof( LineRenderer ) } ).GetComponent<LineRenderer>();
            protonLine1.transform.parent = transform;
            protonLine1.material = ResourcesController.GetMaterial( DirectoryPath, "protonLine1.png" );
            protonLine1.material.mainTexture.wrapMode = TextureWrapMode.Repeat;

            protonLine1Cap = new GameObject( "ProtonLine1End", new Type[] { typeof( LineRenderer ) } ).GetComponent<LineRenderer>();
            protonLine1Cap.transform.parent = transform;
            protonLine1Cap.material = ResourcesController.GetMaterial( DirectoryPath, "protonLine1End.png" );
            protonLine1Cap.material.mainTexture.wrapMode = TextureWrapMode.Repeat;

            protonLine2 = new GameObject( "ProtonLine2", new Type[] { typeof( LineRenderer ) } ).GetComponent<LineRenderer>();
            protonLine2.transform.parent = transform;
            protonLine2Mats = new Material[4];
            for ( int i = 0; i < 4; ++i )
            {
                protonLine2Mats[i] = ResourcesController.GetMaterial( DirectoryPath, "protonLine2" + ( i + 1 ) + ".png" );
                protonLine2Mats[i].mainTexture.wrapMode = TextureWrapMode.Repeat;
            }
            protonLine2.material = protonLine2Mats[0];

            fragileGroundLayer = fragileLayer | groundLayer;

            trapPrefab = CustomGrenade.CreatePrefab<GhostTrap>();

            slimerPrefab = CustomProjectile.CreatePrefab<Slimer>();
        }

        protected override void OnDestroy()
        {
            allBrostbusters.Remove( this );
            base.OnDestroy();
        }

        protected override void Update()
        {
            base.Update();
            if ( acceptedDeath )
            {
                return;
            }

            if ( usingSlimerMelee && !doingMelee )
            {
                CancelMelee();
            }

            // Stop proton gun when getting on helicopter
            if ( isOnHelicopter )
            {
                StopProtonGun();
                protonAudio.enabled = false;
            }
        }

        protected override void OnDeath()
        {
            base.OnDeath();
            StopProtonGun();
            protonAudio.enabled = false;
        }
        #endregion

        // Proton Gun methods

        #region ProtonGun
        protected override void StartFiring()
        {
            base.StartFiring();
            fireKnockbackCooldown = 0f;
            protonAudio.enabled = true;
            protonAudio.clip = protonStartup;
            protonAudio.loop = false;
            protonAudio.volume = 0.33f;
            protonAudio.Play();
            // Shorten beam startup if shutdown hasn't fully finished and beam was previously active
            if ( shutdownTime - 0.2f > 0f && playedBeamStartup )
            {
                startupTime = shutdownTime / 2f;
                protonAudio.time = startupTime / 2f;
            }
            else
            {
                startupTime = 0f;
                protonAudio.time = 0f;
            }
            playedBeamStartup = false;
        }

        protected override void RunFiring()
        {
            protonDamageCooldown -= t;
            effectCooldown -= t;
            flameCooldown -= t;
            fireKnockbackCooldown -= t;
            if ( fire )
            {
                if ( !playedBeamStartup )
                {
                    startupTime += t;
                    // Play beam startup, start beam
                    if ( startupTime > 1.1f || !protonAudio.isPlaying )
                    {
                        protonAudio.clip = protonBeamStartup;
                        protonAudio.time = 0f;
                        protonAudio.Play();
                        StartProtonGun();
                        playedBeamStartup = true;
                    }
                }
                else
                {
                    // Start proton loop
                    if ( !protonAudio.isPlaying )
                    {
                        protonAudio.clip = protonLoop;
                        protonAudio.loop = true;
                        protonAudio.Play();
                    }
                    currentOffset += t * offsetSpeed;
                    currentOffset2 += t * offsetSpeed * 1.9f;
                    UpdateProtonGun();
                    StopRolling();
                    FireFlashAvatar();
                    if ( currentGesture != GestureElement.Gestures.None )
                    {
                        SetGestureAnimation( GestureElement.Gestures.None );
                    }
                }
            }
            else
            {
                if ( playedBeamStartup && protonLine1.enabled )
                {
                    StopFiring();
                }
                if ( shutdownTime > 0f )
                {
                    shutdownTime -= t;
                    if ( shutdownTime <= 0f )
                    {
                        protonAudio.enabled = false;
                        playedBeamStartup = false;
                    }
                }
            }
        }

        public override void StartPilotingUnit( Unit pilottedUnit )
        {
            // Update doesn't run while piloting
            fire = false;
            RunFiring();
            base.StartPilotingUnit( pilottedUnit );
        }

        protected override void AddSpeedLeft()
        {
            if ( usingSlimerMelee )
            {
                return;
            }
            base.AddSpeedLeft();
            if ( xIBlast > speed * 1.6f )
            {
                xIBlast = speed * 1.6f;
            }
        }

        protected override void AddSpeedRight()
        {
            if ( usingSlimerMelee )
            {
                return;
            }
            base.AddSpeedRight();
            if ( xIBlast < speed * -1.6f )
            {
                xIBlast = speed * -1.6f;
            }
        }

        protected override void RunGun()
        {
            if ( !wallDrag && fire && playedBeamStartup )
            {
                gunCounter += t;
                if ( gunCounter > 0.07f )
                {
                    gunCounter -= 0.07f;
                    gunFrame--;
                    if ( gunFrame < 1 )
                    {
                        gunFrame = 3;
                    }
                    SetGunSprite( gunFrame, 0 );
                }
            }
            else if ( gunFrame > 0 )
            {
                gunCounter += t;
                if ( gunCounter > 0.0334f )
                {
                    gunCounter -= 0.0334f;
                    gunFrame--;
                    SetGunSprite( gunFrame, 0 );
                }
            }
            else
            {
                SetGunSprite( gunFrame, 0 );
            }
        }

        protected override void SetGunPosition( float xOffset, float yOffset )
        {
            currentGunPosition = yOffset;
            base.SetGunPosition( xOffset, yOffset );
        }

        protected override void StopFiring()
        {
            base.StopFiring();
            StopProtonGun();
            protonAudio.clip = protonEnd;
            protonAudio.loop = false;
            protonAudio.volume = 0.08f;
            protonAudio.Play();
            shutdownTime = protonEnd.length + 0.2f;
        }

        protected void StartProtonGun()
        {
            currentOffset = 0;
            currentOffset2 = 0;
            protonLine2Frame = 0;
            protonLine2FrameCounter = 0f;
            protonDamageCooldown = 0f;
            effectCooldown = 0f;

            protonLine1.enabled = true;
            protonLine1.startWidth = 8f;
            protonLine1.endWidth = 13f;
            protonLine1.textureMode = LineTextureMode.RepeatPerSegment;

            protonLine1Cap.enabled = true;
            protonLine1Cap.startWidth = 3f;
            protonLine1Cap.textureMode = LineTextureMode.RepeatPerSegment;
            protonLine1Cap.numCornerVertices = 10;
            protonLine1Cap.positionCount = 3;

            protonLine2.enabled = true;
            protonLine2.startWidth = 13f;
            protonLine2.endWidth = 18f;
            protonLine2.textureMode = LineTextureMode.RepeatPerSegment;

            DrawProtonLine();
        }

        protected void UpdateProtonGun()
        {
            DrawProtonLine();
        }

        protected void StopProtonGun()
        {
            protonLine1.enabled = false;
            protonLine1Cap.enabled = false;
            protonLine2.enabled = false;
        }

        protected void DrawProtonLine()
        {
            Vector3 startPoint = new Vector3( X + transform.localScale.x * 10f, Y + 7f + currentGunPosition, 0 );
            Vector3 endPoint = Vector3.zero;
            Vector3 startPointCap = startPoint;
            startPoint.x += transform.localScale.x * 10f;
            Vector3 startPointCapEnd = startPoint;
            startPointCapEnd.x += transform.localScale.x * 0.5f;
            float capOffset = transform.localScale.x * ( 1.9f * Math.Sin( Math.PI2 * currentOffset ) );
            startPointCapEnd.y += capOffset;
            Vector3 startPointCapMid = new Vector3( transform.localScale.x * Mathf.Abs( startPointCap.x - startPointCapEnd.x ) / 2 + startPointCap.x,
                startPointCap.y + 0.75f * capOffset );

            // Create sparks at tip of gun
            if ( sparkCooldown <= 0 )
            {
                int particleCount = rnd.Next( 3, 5 );
                for ( int i = 0; i < particleCount; ++i )
                {
                    EffectsController.CreateSparkParticles( EffectsController.instance.sparkParticleShower, startPointCap.x, startPoint.y, 1, 0,
                        30f + UnityEngine.Random.value * 20f, UnityEngine.Random.value * 50f, UnityEngine.Random.value * 50f, 0.5f, 0.2f + UnityEngine.Random.value * 0.2f );
                }
                sparkCooldown = UnityEngine.Random.Range( 0.25f, 0.5f );
            }
            sparkCooldown -= t;

            // Run hit detection
            Vector3 hitDetectionStart = new Vector3( X, Y + 7f, 0 );
            ProtonLineHitDetection( hitDetectionStart, ref endPoint );

            // Check if hit point is too close to have both segments of proton line 1
            float DistanceToEnd = Vector3.Distance( hitDetectionStart, endPoint );

            // Update proton line 2 material
            protonLine2.material = protonLine2Mats[protonLine2Frame];
            protonLine2FrameCounter += t;
            if ( protonLine2FrameCounter >= 0.1f )
            {
                protonLine2FrameCounter -= 0.1f;
                ++protonLine2Frame;
                if ( protonLine2Frame > 3 )
                {
                    protonLine2Frame = 0;
                }
            }

            float magnitude = ( endPoint - startPoint ).magnitude;

            if ( DistanceToEnd > 30f )
            {
                protonLine1.SetPosition( 0, startPoint );
                protonLine1.SetPosition( 1, endPoint );
                protonLine1.material.SetTextureScale( "_MainTex", new Vector2( magnitude * 0.035f, 1f ) );
                protonLine1.material.SetTextureOffset( "_MainTex", new Vector2( -currentOffset, 0 ) );

                protonLine1Cap.SetPosition( 0, startPointCap );
                protonLine1Cap.SetPosition( 1, startPointCapMid );
                protonLine1Cap.SetPosition( 2, startPointCapEnd );

                startPointCap.z = -10f;
                endPoint.z = -10f;
                protonLine2.SetPosition( 0, startPointCap );
                protonLine2.SetPosition( 1, endPoint );
                protonLine2.material.SetTextureScale( "_MainTex", new Vector2( magnitude * 0.035f, 1f ) );
                protonLine2.material.SetTextureOffset( "_MainTex", new Vector2( -currentOffset2, 0f ) );
            }
            else if ( DistanceToEnd > 15f )
            {
                protonLine1.SetPosition( 0, startPoint );
                protonLine1.SetPosition( 1, startPoint );

                protonLine1Cap.SetPosition( 0, startPointCap );
                protonLine1Cap.SetPosition( 1, startPointCapMid );
                protonLine1Cap.SetPosition( 2, endPoint );

                startPointCap.z = -10f;
                endPoint.z = -10f;
                protonLine2.SetPosition( 0, startPointCap );
                protonLine2.SetPosition( 1, endPoint );
                protonLine2.material.SetTextureScale( "_MainTex", new Vector2( magnitude * 0.035f, 1f ) );
                protonLine2.material.SetTextureOffset( "_MainTex", new Vector2( -currentOffset2, 0f ) );
            }
            else
            {
                protonLine1.SetPosition( 0, startPoint );
                protonLine1.SetPosition( 1, startPoint );

                protonLine1Cap.SetPosition( 0, startPoint );
                protonLine1Cap.SetPosition( 1, startPoint );
                protonLine1Cap.SetPosition( 2, startPoint );

                protonLine2.SetPosition( 0, startPoint );
                protonLine2.SetPosition( 1, startPoint );
            }
        }

        public Unit HitClosestUnit( MonoBehaviour damageSender, int playerNum, float xRange, float yRange, float x, float y, int direction, Vector3 startPoint, bool haveHitGround,
            Vector3 groundVector )
        {
            if ( Map.units == null )
            {
                return null;
            }
            int num = 999999;
            float num2 = Mathf.Max( xRange, yRange );
            Unit unit = null;
            for ( int i = Map.units.Count - 1; i >= 0; i-- )
            {
                Unit unit3 = Map.units[i];
                if ( unit3 != null && !unit3.invulnerable && unit3.health <= num && GameModeController.DoesPlayerNumDamage( playerNum, unit3.playerNum ) )
                {
                    float f = unit3.X - x;
                    if ( Mathf.Abs( f ) - xRange < unit3.width && Mathf.Sign( f ) == direction )
                    {
                        float f2 = unit3.Y + unit3.height / 2f + 3f - y;
                        if ( Mathf.Abs( f2 ) - yRange < unit3.height )
                        {
                            float num4 = Mathf.Abs( f ) + Mathf.Abs( f2 );
                            if ( num4 < num2 )
                            {
                                if ( unit3.health > 0 )
                                {
                                    unit = unit3;
                                    num2 = num4;
                                }
                            }
                        }
                    }
                }
            }

            if ( unit != null && ( !haveHitGround || Mathf.Abs( unit.X - x ) < Mathf.Abs( groundVector.x - x ) ) )
            {
                DamageUnit( unit, startPoint );
                return unit;
            }
            return null;
        }

        public bool HitProjectiles( int playerNum, int damage, DamageType damageType, float xRange, float yRange, float x, float y, float xI, float yI, int direction )
        {
            bool result = false;
            for ( int i = Map.damageableProjectiles.Count - 1; i >= 0; i-- )
            {
                Projectile projectile = Map.damageableProjectiles[i];
                if ( projectile != null && GameModeController.DoesPlayerNumDamage( playerNum, projectile.playerNum ) )
                {
                    float f = projectile.X - x;
                    if ( Mathf.Abs( f ) - xRange < projectile.projectileSize && Mathf.Sign( f ) == direction )
                    {
                        float f2 = projectile.Y - y;
                        if ( Mathf.Abs( f2 ) - yRange < projectile.projectileSize )
                        {
                            Map.DamageProjectile( projectile, damage, damageType, xI, yI, 0f, playerNum );
                            result = true;
                        }
                    }
                }
            }
            return result;
        }

        protected void ProtonLineHitDetection( Vector3 startPoint, ref Vector3 endPoint )
        {
            RaycastHit groundHit = raycastHit;
            bool haveHitGround = false;
            bool haveCrossedStreams = false;
            float currentRange = protonLineRange;

            // Hit ground
            if ( Physics.Raycast( startPoint, transform.localScale.x > 0 ? Vector3.right : Vector3.left, out raycastHit, currentRange, fragileGroundLayer ) )
            {
                groundHit = raycastHit;
                // Shorten the range we check for raycast hits, we don't care about hitting anything past the current terrain.
                currentRange = raycastHit.distance;
                haveHitGround = true;
            }

            // Check for streams crossing
            if ( allBrostbusters.Count > 1 )
            {
                try
                {
                    foreach ( Brostbuster bro in allBrostbusters )
                    {
                        if ( !bro.gameObject.activeInHierarchy )
                        {
                            continue;
                        }

                        // Check both are firing and are around the same y level
                        if ( bro.fire && bro.playedBeamStartup && Tools.FastAbsWithinRange( Y - bro.Y, 10 ) )
                        {
                            float distance = X - bro.X;
                            // Check they are firing towards each other
                            if ( Tools.FastAbsWithinRange( distance, currentRange ) && -1 * Mathf.Sign( distance ) == transform.localScale.x &&
                                 Mathf.Sign( distance ) == bro.transform.localScale.x )
                            {
                                currentRange = Mathf.Abs( distance / 2.0f );
                                haveCrossedStreams = true;
                                haveHitGround = false;
                            }
                        }
                    }
                }
                catch { }
            }

            Unit unit;
            if ( ( unit = HitClosestUnit( this, playerNum, currentRange, 6, startPoint.x, startPoint.y, (int)transform.localScale.x, startPoint, haveHitGround,
                    groundHit.point ) ) != null )
            {
                endPoint = new Vector3( unit.X, startPoint.y, 0 );
            }
            // Damage ground since no unit hit
            else if ( haveHitGround )
            {
                DamageCollider( groundHit );
                endPoint = new Vector3( groundHit.point.x, groundHit.point.y, 0 );
            }
            // Crossed streams with another Brostbuster
            else if ( haveCrossedStreams )
            {
                endPoint = new Vector3( startPoint.x + transform.localScale.x * currentRange, startPoint.y, 0 );
                // Create explosion
                CreateExplosion( endPoint );
            }
            // Nothing hit
            else
            {
                endPoint = new Vector3( startPoint.x + transform.localScale.x * protonLineRange, startPoint.y, 0 );
            }

            HitProjectiles( playerNum, protonUnitDamage, DamageType.Fire, Mathf.Abs( endPoint.x - startPoint.x ), 6f, startPoint.x, startPoint.y, transform.localScale.x * 30, 20,
                (int)transform.localScale.x );
        }

        protected void DamageUnit( Unit unit, Vector3 startPoint )
        {
            if ( protonDamageCooldown > 0 )
            {
                return;
            }

            // Only damage visible objects
            if ( unit != null && SortOfFollow.IsItSortOfVisible( unit.transform.position, 24, 24f ) )
            {
                unit.Damage( protonUnitDamage, DamageType.Fire, transform.localScale.x, 0, (int)transform.localScale.x, this, unit.X, unit.Y );
                unit.Knock( DamageType.Fire, transform.localScale.x * 30, 20, false );

                // Deal extra damage to bosses and vehicles
                if ( BroMakerUtilities.IsBoss( unit ) || unit is Tank )
                {
                    protonDamageCooldown = 0.055f;
                }
                else
                {
                    protonDamageCooldown = 0.08f;
                }
            }

            MakeHitEffect( new Vector3( unit.X + transform.localScale.x * 4, startPoint.y ) );
        }

        protected void DamageCollider( RaycastHit hit )
        {
            if ( protonDamageCooldown > 0 )
            {
                return;
            }

            // Only damage visible objects
            if ( SortOfFollow.IsItSortOfVisible( hit.point, 24, 24f ) )
            {
                Unit unit = hit.collider.GetComponent<Unit>();
                // Damage unit
                if ( unit != null )
                {
                    // Add damage if we're hitting a boss
                    unit.Damage( protonUnitDamage + ( unit.health > 30 ? 1 : 0 ), DamageType.Fire, transform.localScale.x, 0, (int)transform.localScale.x, this, hit.point.x,
                        hit.point.y );
                    unit.Knock( DamageType.Fire, transform.localScale.x * 30, 20, false );
                }
                // Damage other
                else
                {
                    hit.collider.SendMessage( "Damage", new DamageObject( protonWallDamage, DamageType.Bullet, 0f, 0f, hit.point.x, hit.point.y, this ) );
                }

                protonDamageCooldown = 0.05f;
            }

            MakeHitEffect( new Vector3( hit.point.x + transform.localScale.x * 4, hit.point.y ) );
        }

        protected void MakeHitEffect( Vector3 hitPoint )
        {
            if ( effectCooldown <= 0 )
            {
                EffectsController.CreateEffect( EffectsController.instance.whiteFlashPopSmallPrefab, hitPoint.x, hitPoint.y + UnityEngine.Random.Range( -3, 3 ), 0f, 0f,
                    Vector3.zero, null );

                effectCooldown = 0.15f;
            }

            if ( flameCooldown <= 0 )
            {
                EffectsController.CreateFire( hitPoint.x, hitPoint.y + UnityEngine.Random.Range( -1f, 1f ) - 2f, 0f, 0f,
                    new Vector3( transform.localScale.x * UnityEngine.Random.Range( 0, 20 ), UnityEngine.Random.Range( 0, 20 ), 0f ) );

                flameCooldown = 0.1f;
            }
        }

        protected void CreateExplosion( Vector3 position )
        {
            if ( effectCooldown > 0 )
            {
                return;
            }
            EffectsController.CreatePlumes( position.x, position.y, 5, 10f, 360f, 0f, 0f );
            if ( IsMine )
            {
                float explodeRange = 90f;
                int explodeDamage = 30;
                MapController.DamageGround( this, explodeDamage, DamageType.Explosion, explodeRange, position.x, position.y, null, false );
                Map.ExplodeUnits( this, explodeDamage, DamageType.Explosion, explodeRange, explodeRange * 0.8f, position.x, position.y - 32f, 200f, 200f, playerNum, true, true,
                    true );
                MapController.BurnUnitsAround_NotNetworked( this, playerNum, 5, explodeRange * 1f, position.x, position.y, true, true );
                Map.HitProjectiles( playerNum, explodeDamage, DamageType.Explosion, explodeRange, position.x, position.y, 0f, 0f, 0.25f );
                Map.ShakeTrees( position.x, position.y, 320f, 64f, 160f );
            }
            SortOfFollow.Shake( 1f );
            EffectsController.CreateHugeExplosion( position.x, position.y, 20f, 20f, 80f, 1f, 32f, 0.7f, 0.9f, 8, 20, 110f, 160f, 0f, 0.9f );
            effectCooldown = 0.3f;
        }
        #endregion

        // Special Methods

        #region Special
        protected override void UseSpecial()
        {
            if ( currentTrap != null && currentTrap.state != GhostTrap.TrapState.Closed )
            {
                // Close Trap
                currentTrap.StartClosingTrap();
            }
            else if ( SpecialAmmo > 0 )
            {
                PlayThrowLightSound( 0.4f );
                SpecialAmmo--;
                if ( IsMine )
                {
                    Grenade grenade;
                    if ( down && IsOnGround() && ducking )
                    {
                        grenade = ProjectileController.SpawnGrenadeLocally( trapPrefab, this, X + Mathf.Sign( transform.localScale.x ) * 6f, Y + 3f, 0.001f, 0.011f,
                            Mathf.Sign( transform.localScale.x ) * 30f, 70f, playerNum, 0 );
                    }
                    else
                    {
                        grenade = ProjectileController.SpawnGrenadeLocally( trapPrefab, this, X + Mathf.Sign( transform.localScale.x ) * 8f, Y + 8f, 0.001f, 0.011f,
                            Mathf.Sign( transform.localScale.x ) * 200f, 150f, playerNum, 0 );
                    }
                    currentTrap = grenade.GetComponent<GhostTrap>();
                    currentTrap.thrownBy = playerNum;
                    currentTrap.enabled = true;
                }
            }
            else
            {
                HeroController.FlashSpecialAmmo( playerNum );
                ActivateGun();
            }
            pressSpecialFacingDirection = 0;
        }

        public void ReturnTrap()
        {
            ++SlimerTraps;
        }
        #endregion

        // Melee methods

        #region Melee
        // Performs melee attack
        protected void MeleeAttack( bool shouldTryHitTerrain, bool playMissSound )
        {
            bool flag;
            Map.DamageDoodads( 3, DamageType.Knock, X + (float)( Direction * 4 ), Y, 0f, 0f, 6f, playerNum, out flag, null );
            KickDoors( 24f );
            if ( Map.HitClosestUnit( this, playerNum, 4, DamageType.Knock, 14f, 24f, X + transform.localScale.x * 8f, Y + 8f, transform.localScale.x * 200f, 500f, true, false,
                    IsMine, false, true ) )
            {
                sound.PlaySoundEffectAt( soundHolder.alternateMeleeHitSound, 1f, transform.position, 1f, true, false, false, 0f );
                meleeHasHit = true;
            }
            else if ( playMissSound )
            {
                sound.PlaySoundEffectAt( soundHolder.missSounds, 0.3f, transform.position, 1f, true, false, false, 0f );
            }
            meleeChosenUnit = null;
            if ( shouldTryHitTerrain && TryMeleeTerrain( 0, 2 ) )
            {
                meleeHasHit = true;
            }
            TriggerBroMeleeEvent();
        }

        protected void SpawnSlimer()
        {
            currentSlimer = slimerPrefab.SpawnProjectileLocally( this, X, Y + 6f, transform.localScale.x * 175f, 0f, playerNum ) as Slimer;
            --SlimerTraps;
            alreadySpawnedSlimer = true;
        }

        // Sets up melee attack
        protected override void StartCustomMelee()
        {
            if ( usingSlimerMelee )
            {
                return;
            }
            if ( CanStartNewMelee() )
            {
                alreadySpawnedSlimer = false;
                playedSlimerAudio = false;
                frame = 1;
                counter = -0.05f;
                throwingMook = nearbyMook != null && nearbyMook.CanBeThrown();
                usingSlimerMelee = SlimerTraps > 0 && !throwingMook;
                AnimateMelee();
            }
            else if ( CanStartMeleeFollowUp() )
            {
                meleeFollowUp = true;
                alreadySpawnedSlimer = false;
                playedSlimerAudio = false;
                usingSlimerMelee = SlimerTraps > 0;
            }
            if ( !jumpingMelee )
            {
                dashingMelee = true;
                if ( !usingSlimerMelee )
                {
                    xI = (float)Direction * speed;
                }
            }
            StartMeleeCommon();
        }

        // Calls MeleeAttack
        protected override void AnimateCustomMelee()
        {
            AnimateMeleeCommon();
            // Release Slimer
            if ( usingSlimerMelee )
            {
                frameRate = 0.06f;
                int num = 11 + frame;
                sprite.SetLowerLeftPixel( (float)( num * spritePixelWidth ), (float)( 9 * spritePixelHeight ) );
                if ( frame == 0 && !playedSlimerAudio )
                {
                    slimerPortalSource = sound.PlaySoundEffectAt( slimerTrapOpen, 0.4f, transform.position, 1f, true, false, true, 0f );
                    playedSlimerAudio = true;
                }
                else if ( frame >= 8 && !alreadySpawnedSlimer )
                {
                    counter -= 0.066f;
                    SpawnSlimer();
                }
                else if ( frame >= 9 )
                {
                    frame = 0;
                    CancelMelee();
                }
            }
            // Proton Bash
            else
            {
                if ( !throwingMook )
                {
                    frameRate = 0.04f;
                }
                int num = 25 + Mathf.Clamp( frame, 0, 6 );
                int num2 = 1;
                if ( !standingMelee )
                {
                    if ( jumpingMelee )
                    {
                        num = 17 + Mathf.Clamp( frame, 0, 6 );
                        num2 = 6;
                    }
                    else if ( dashingMelee )
                    {
                        num = 17 + Mathf.Clamp( frame, 0, 6 );
                        num2 = 6;
                        if ( frame == 4 )
                        {
                            counter -= 0.0334f;
                        }
                        else if ( frame == 5 )
                        {
                            counter -= 0.0334f;
                        }
                    }
                }
                sprite.SetLowerLeftPixel( (float)( num * spritePixelWidth ), (float)( num2 * spritePixelHeight ) );
                if ( frame == 3 )
                {
                    counter -= 0.066f;
                    MeleeAttack( true, true );
                }
                else if ( frame > 3 && !meleeHasHit )
                {
                    MeleeAttack( false, false );
                }
                if ( frame >= 6 )
                {
                    frame = 0;
                    CancelMelee();
                }
            }
        }

        protected override void RunCustomMeleeMovement()
        {
            if ( usingSlimerMelee )
            {
                if ( actionState == ActionState.Hanging )
                {
                    StopHanging();
                }

                if ( !jumpingMelee )
                {
                    if ( frame < 9 )
                    {
                        xI = Mathf.Lerp( xI, 0, t * 5 );
                    }
                }

                if ( actionState == ActionState.Jumping )
                {
                    if ( isInQuicksand )
                    {
                        xI *= 1f - t * 20f;
                        xI = Mathf.Clamp( xI, -16f, 16f );
                        xIBlast *= 1f - t * 20f;
                    }
                    if ( jumpTime > 0f )
                    {
                        jumpTime -= t;
                        if ( !buttonJump )
                        {
                            jumpTime = 0f;
                        }
                    }
                    if ( !( impaledByTransform != null ) )
                    {
                        if ( wallClimbing )
                        {
                            ApplyWallClimbingGravity();
                        }
                        else if ( yI > 40f )
                        {
                            ApplyFallingGravity();
                        }
                        else
                        {
                            ApplyFallingGravity();
                        }
                    }
                    if ( yI < maxFallSpeed )
                    {
                        yI = maxFallSpeed;
                    }
                    if ( yI < -50f )
                    {
                        RunFalling();
                    }
                }

                // Have to cancel slimer melee if interacting with walls because the animation gets glitched out with how long it takes
                if ( chimneyFlip || wallClimbing || wallDragTime > 0f )
                {
                    CancelMelee();
                }
            }
            else
            {
                if ( jumpingMelee )
                {
                    ApplyFallingGravity();
                    if ( yI < maxFallSpeed )
                    {
                        yI = maxFallSpeed;
                    }
                }
                else if ( dashingMelee )
                {
                    if ( frame <= 1 )
                    {
                        xI = 0f;
                        yI = 0f;
                    }
                    else if ( frame <= 3 )
                    {
                        if ( meleeChosenUnit == null )
                        {
                            if ( !isInQuicksand )
                            {
                                xI = speed * 1f * transform.localScale.x;
                            }
                            yI = 0f;
                        }
                        else if ( !isInQuicksand )
                        {
                            xI = speed * 0.5f * transform.localScale.x + ( meleeChosenUnit.X - X ) * 6f;
                        }
                    }
                    else if ( frame <= 5 )
                    {
                        if ( !isInQuicksand )
                        {
                            xI = speed * 0.3f * transform.localScale.x;
                        }
                        ApplyFallingGravity();
                    }
                    else
                    {
                        ApplyFallingGravity();
                    }
                }
                else if ( Y > groundHeight + 1f )
                {
                    CancelMelee();
                }
            }
        }

        protected override void CancelMelee()
        {
            // Stop portal sound if melee was canceled before slimer spawned
            if ( slimerPortalSource != null && !alreadySpawnedSlimer && usingSlimerMelee )
            {
                slimerPortalSource.Stop();
            }
            base.CancelMelee();
            usingSlimerMelee = false;
        }

        protected override void AnimateWallAnticipation()
        {
            // Have to cancel slimer melee if interacting with walls because the animation gets glitched out with how long it takes
            if ( usingSlimerMelee )
            {
                CancelMelee();
            }
            base.AnimateWallAnticipation();
        }
        #endregion
    }
}
