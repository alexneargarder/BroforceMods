using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BroMakerLib;
using BroMakerLib.CustomObjects.Bros;
using BroMakerLib.CustomObjects.Projectiles;
using HarmonyLib;
using Rogueforce;
using UnityEngine;

namespace RJBrocready
{
    [HeroPreset( "R.J. Brocready", HeroType.Rambro )]
    public class RJBrocready : CustomHero
    {
        // Primary
        private Projectile[] projectiles;
        public AudioSource flameSource;
        public AudioClip flameStart, flameLoop, flameBurst;
        protected float fireFlashCounter = 0f;
        protected float burstCooldown = 0f;
        protected int burstCount = 0;
        protected const float originalFirerate = 0.2f;

        // Special
        private Dynamite dynamitePrefab;
        protected bool spawnedDynamite = false;

        // Melee
        protected bool throwingMook = false;
        public AudioClip[] fireAxeSound;
        public AudioClip[] axeHitSound;
        protected bool playedAxeSound = false;
        protected bool meleeBufferedPress = false;
        protected bool meleeHasHitTerrain = false;

        // The Thing
        public enum ThingState
        {
            Human = 0,
            FakeDeath = 1,
            HumanForm = 2,
            EnteringMonsterForm = 3,
            MonsterForm = 4,
            Reforming = 5
        }

        protected bool gibbed = false;
        protected bool canBecomeThing = true;
        protected bool theThing = false;
        public ThingState currentState = ThingState.Human;
        protected float fakeDeathTime = 0f;
        protected const float fakeDeathMaxTime = 1.25f;
        private Material thingMaterial, thingGunMaterial, thingSpecialIconMaterial, thingArmlessMaterial, thingAvatarMaterial, thingMonsterFormMaterial;
        protected float MonsterFormCounter = 0f;
        protected const float MaxMonsterFormTime = 3f;
        protected const float MaxMonsterFormTimeReduced = 0.2f;
        protected float SpriteOffsetX = 0f;
        protected float SpriteOffsetY = 0f;
        protected bool wasAnticipatingWallClimb = false;
        protected bool currentlyAnticipatingWallClimb = false;
        public AudioClip[] thingTransformSounds;
        public AudioClip reformSound;
        protected float scareDelay = 0f;

        // The Thing Primary
        protected List<Unit> alreadyHitUnits;
        protected bool hasHitTerrain = false;
        protected bool releasedFire = false;
        protected bool firedOnce = false;
        protected float firePressed = 0f;
        protected bool playedHitSound = false;
        protected bool playedMissSound = false;
        public AudioClip[] whipStartSounds;
        public AudioClip whipStartSound;
        public AudioClip[] tentacleHitSounds;
        public AudioClip[] tentacleHitTerrainSounds;
        public AudioClip[] whipHitSounds;
        public AudioClip[] whipHitSounds2;
        public AudioClip[] whipMissSounds;

        // The Thing Melee
        public AudioClip[] biteSound;

        // The Thing Special
        private SpriteSM tentacleWhipSprite;
        private LineRenderer tentacleLine;

        public enum TentacleState
        {
            Inactive = 0,
            Extending = 1,
            Attached = 2,
            Retracting = 3,
            ReadyToEat = 4
        }

        protected bool tentacleHitUnit = false;
        protected bool tentacleHitGround = false;
        protected Unit unitHit;
        protected RaycastHit groundHit;
        protected Vector3 tentacleHitPoint, tentacleDirection;
        protected Vector3 tentacleOffset = new Vector3( 0f, 13f, 0f );
        protected float tentacleMaterialScale = 0.25f;
        protected float tentacleMaterialOffset = -0.125f;
        protected TentacleState currentTentacleState = TentacleState.Inactive;
        protected float tentacleExtendTime = 0f;
        protected float tentacleRange = 128f;
        protected LayerMask fragileGroundLayer;
        protected int tentacleDamage = 10;
        protected bool impaled = false;
        protected Transform tentacleImpaler;
        protected float tentacleRetractTimer = 0f;
        protected bool actuallyUsingSpecial = false;
        public AudioClip[] tentacleImpaleSounds;

        // Misc
        protected const float OriginalSpeed = 130f;
        protected const float MonsterFormSpeed = 100f;
        protected const float AttackingMonsterFormSpeed = 50f;
        protected bool startAsTheThing = false;
        public static bool jsonLoaded = false;
        [SaveableSetting] public static List<bool> previouslyDiedInIronBro = new List<bool> { false, false, false, false, false };
        [SaveableSetting] public static bool permanentlyBecomeThingInIronBro = true;

        #region General
        public override void PreloadAssets()
        {
            PreloadSprites( DirectoryPath, new List<string>
            {
                "tentacle.png", "tentacleLine.png", "thingSprite.png", "thingGunSprite.png", "thingSpecial.png", "armlessSprite.png", "thingAvatar.png",
                "thingMonsterSprite.png"
            } );
            PreloadSprites( ProjectilePath, new List<string> { "Dynamite.png" } );
            PreloadSounds( SoundPath, new List<string>
            {
                "dynamiteExplosion.wav", "flameStart.wav", "flameLoop.wav", "fireAxe1.wav", "fireAxe2.wav", "fireAxe3.wav", "axeHit1.wav", "axeHit2.wav", "axeHit3.wav"
            } );
            PreloadSounds( Path.Combine( SoundPath, "ThingSounds" ), new List<string>
            {
                "transform1.wav", "transform2.wav", "transform3.wav", "transformBack.wav", "whipStart1.wav", "whipStart2.wav", "whipStart3.wav", "KnifeStab2.wav",
                "tentacleHit1.wav", "tentacleHit2.wav", "tentacleHit3.wav", "tentacleHitTerrain1.wav", "tentacleHitTerrain2.wav", "whipHit11.wav", "whipHit12.wav",
                "whipHit13.wav", "whipHit21.wav", "whipHit22.wav", "whipHit23.wav", "whipMiss1.wav", "whipMiss2.wav", "whipMiss3.wav", "bite.wav", "bite2.wav", "bite3.wav",
                "tentacleImpale1.wav", "tentacleImpale2.wav", "tentacleImpale3.wav"
            } );
        }

        public override void HarmonyPatches( Harmony harmony )
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            harmony.PatchAll( assembly );
        }

        public override void RegisterCustomTriggers()
        {
            base.RegisterCustomTriggers();

            RocketLib.CustomTriggers.CustomTriggerManager.RegisterCustomTrigger( typeof( RJBrocreadyAction ), typeof( RJBrocreadyActionInfo ), "R.J. Brocready - Disable The Thing",
                "Custom Bros" );
        }

        protected override void Start()
        {
            useCustomMelee = true;
            base.Start();

            BaBroracus bro = HeroController.GetHeroPrefab( HeroType.BaBroracus ) as BaBroracus;
            projectiles = new Projectile[] { bro.projectile, bro.projectile2, bro.projectile3 };
            flameBurst = bro.flameSoundEnd;

            dynamitePrefab = CustomGrenade.CreatePrefab<Dynamite>();

            tentacleWhipSprite = new GameObject( "TentacleWhip", new Type[] { typeof( MeshRenderer ), typeof( MeshFilter ), typeof( SpriteSM ) } ).GetComponent<SpriteSM>();
            MeshRenderer renderer = tentacleWhipSprite.GetComponent<MeshRenderer>();
            renderer.material = ResourcesController.GetMaterial( DirectoryPath, "tentacle.png" );
            renderer.material.mainTexture.wrapMode = TextureWrapMode.Clamp;
            tentacleWhipSprite.transform.parent = transform;
            tentacleWhipSprite.lowerLeftPixel = new Vector2( 0, 16 );
            tentacleWhipSprite.pixelDimensions = new Vector2( 128, 16 );
            tentacleWhipSprite.plane = SpriteBase.SPRITE_PLANE.XY;
            tentacleWhipSprite.width = 128;
            tentacleWhipSprite.height = 8;
            tentacleWhipSprite.transform.localPosition = new Vector3( 65f, 12f, -2f );
            tentacleWhipSprite.SetTextureDefaults();
            tentacleWhipSprite.gameObject.SetActive( false );

            tentacleLine = new GameObject( "TentacleLine", new Type[] { typeof( LineRenderer ) } ).GetComponent<LineRenderer>();
            tentacleLine.transform.parent = transform;
            tentacleLine.material = ResourcesController.GetMaterial( DirectoryPath, "tentacleLine.png" );
            tentacleLine.material.mainTexture.wrapMode = TextureWrapMode.Repeat;

            tentacleImpaler = new GameObject( "TentacleImpaler" ).transform;

            fragileGroundLayer = fragileLayer | groundLayer;

            thingMaterial = ResourcesController.GetMaterial( DirectoryPath, "thingSprite.png" );
            thingGunMaterial = ResourcesController.GetMaterial( DirectoryPath, "thingGunSprite.png" );
            thingSpecialIconMaterial = ResourcesController.GetMaterial( DirectoryPath, "thingSpecial.png" );
            thingArmlessMaterial = ResourcesController.GetMaterial( DirectoryPath, "armlessSprite.png" );
            thingAvatarMaterial = ResourcesController.GetMaterial( DirectoryPath, "thingAvatar.png" );
            thingMonsterFormMaterial = ResourcesController.GetMaterial( DirectoryPath, "thingMonsterSprite.png" );

            flameSource = gameObject.AddComponent<AudioSource>();
            flameSource.rolloffMode = AudioRolloffMode.Linear;
            flameSource.maxDistance = 500f;
            flameSource.spatialBlend = 1f;
            flameSource.volume = 0.4f;
            flameSource.playOnAwake = false;
            flameSource.Stop();

            if ( GameModeController.IsHardcoreMode && permanentlyBecomeThingInIronBro )
            {
                startAsTheThing = previouslyDiedInIronBro[PlayerProgress.currentWorldMapSaveSlot];
            }

            if ( startAsTheThing )
            {
                theThing = true;
                BecomeTheThing();
            }
        }

        public override void AfterPrefabSetup()
        {
            string thingSoundPath = Path.Combine( SoundPath, "ThingSounds" );

            flameStart = ResourcesController.GetAudioClip( SoundPath, "flameStart.wav" );
            flameLoop = ResourcesController.GetAudioClip( SoundPath, "flameLoop.wav" );

            fireAxeSound = new AudioClip[3];
            fireAxeSound[0] = ResourcesController.GetAudioClip( SoundPath, "fireAxe1.wav" );
            fireAxeSound[1] = ResourcesController.GetAudioClip( SoundPath, "fireAxe2.wav" );
            fireAxeSound[2] = ResourcesController.GetAudioClip( SoundPath, "fireAxe3.wav" );

            axeHitSound = new AudioClip[3];
            axeHitSound[0] = ResourcesController.GetAudioClip( SoundPath, "axeHit1.wav" );
            axeHitSound[1] = ResourcesController.GetAudioClip( SoundPath, "axeHit2.wav" );
            axeHitSound[2] = ResourcesController.GetAudioClip( SoundPath, "axeHit3.wav" );

            thingTransformSounds = new AudioClip[3];
            thingTransformSounds[0] = ResourcesController.GetAudioClip( thingSoundPath, "transform1.wav" );
            thingTransformSounds[1] = ResourcesController.GetAudioClip( thingSoundPath, "transform2.wav" );
            thingTransformSounds[2] = ResourcesController.GetAudioClip( thingSoundPath, "transform3.wav" );

            reformSound = ResourcesController.GetAudioClip( thingSoundPath, "transformBack.wav" );

            whipStartSounds = new AudioClip[3];
            whipStartSounds[0] = ResourcesController.GetAudioClip( thingSoundPath, "whipStart1.wav" );
            whipStartSounds[1] = ResourcesController.GetAudioClip( thingSoundPath, "whipStart2.wav" );
            whipStartSounds[2] = ResourcesController.GetAudioClip( thingSoundPath, "whipStart3.wav" );

            whipStartSound = ResourcesController.GetAudioClip( thingSoundPath, "KnifeStab2.wav" );

            tentacleHitSounds = new AudioClip[3];
            tentacleHitSounds[0] = ResourcesController.GetAudioClip( thingSoundPath, "tentacleHit1.wav" );
            tentacleHitSounds[1] = ResourcesController.GetAudioClip( thingSoundPath, "tentacleHit2.wav" );
            tentacleHitSounds[2] = ResourcesController.GetAudioClip( thingSoundPath, "tentacleHit3.wav" );

            tentacleHitTerrainSounds = new AudioClip[2];
            tentacleHitTerrainSounds[0] = ResourcesController.GetAudioClip( thingSoundPath, "tentacleHitTerrain1.wav" );
            tentacleHitTerrainSounds[1] = ResourcesController.GetAudioClip( thingSoundPath, "tentacleHitTerrain2.wav" );

            whipHitSounds = new AudioClip[3];
            whipHitSounds[0] = ResourcesController.GetAudioClip( thingSoundPath, "whipHit11.wav" );
            whipHitSounds[1] = ResourcesController.GetAudioClip( thingSoundPath, "whipHit12.wav" );
            whipHitSounds[2] = ResourcesController.GetAudioClip( thingSoundPath, "whipHit13.wav" );

            whipHitSounds2 = new AudioClip[3];
            whipHitSounds2[0] = ResourcesController.GetAudioClip( thingSoundPath, "whipHit21.wav" );
            whipHitSounds2[1] = ResourcesController.GetAudioClip( thingSoundPath, "whipHit22.wav" );
            whipHitSounds2[2] = ResourcesController.GetAudioClip( thingSoundPath, "whipHit23.wav" );

            whipMissSounds = new AudioClip[3];
            whipMissSounds[0] = ResourcesController.GetAudioClip( thingSoundPath, "whipMiss1.wav" );
            whipMissSounds[1] = ResourcesController.GetAudioClip( thingSoundPath, "whipMiss2.wav" );
            whipMissSounds[2] = ResourcesController.GetAudioClip( thingSoundPath, "whipMiss3.wav" );

            biteSound = new AudioClip[3];
            biteSound[0] = ResourcesController.GetAudioClip( thingSoundPath, "bite.wav" );
            biteSound[1] = ResourcesController.GetAudioClip( thingSoundPath, "bite2.wav" );
            biteSound[2] = ResourcesController.GetAudioClip( thingSoundPath, "bite3.wav" );

            tentacleImpaleSounds = new AudioClip[3];
            tentacleImpaleSounds[0] = ResourcesController.GetAudioClip( thingSoundPath, "tentacleImpale1.wav" );
            tentacleImpaleSounds[1] = ResourcesController.GetAudioClip( thingSoundPath, "tentacleImpale2.wav" );
            tentacleImpaleSounds[2] = ResourcesController.GetAudioClip( thingSoundPath, "tentacleImpale3.wav" );
        }

        public override int GetVariant()
        {
            // Always start as human variant
            return 0;
        }

        protected override void Update()
        {
            if ( currentState != ThingState.FakeDeath )
            {
                base.Update();
            }
            else
            {
                SetDeltaTime();
                RunMovement();
                counter += t;
                if ( counter > frameRate )
                {
                    counter -= frameRate;
                    IncreaseFrame();
                    AnimateFakeDeath();
                }

                if ( fakeDeathTime < fakeDeathMaxTime )
                {
                    fakeDeathTime += t;
                    if ( fakeDeathTime >= fakeDeathMaxTime )
                    {
                        frame = 0;
                    }
                }
                else
                {
                    scareDelay -= t;
                    if ( scareDelay <= 0f && frame > 4 )
                    {
                        scareDelay = 0.0667f;
                        Map.PanicUnits( X, Y, 100f, 6f, 2f, true, false );
                    }
                }
                CheckFacingDirection();
            }

            if ( acceptedDeath )
            {
                return;
            }

            // Stop flamethrower when getting on helicopter
            if ( isOnHelicopter )
            {
                flameSource.enabled = false;
                tentacleLine.enabled = false;
                tentacleWhipSprite.gameObject.SetActive( false );
                // Release unit if one is impaled
                if ( unitHit != null )
                {
                    unitHit.Unimpale( 3, DamageType.Blade, 0f, 0f, this );
                    if ( unitHit is Mook )
                    {
                        unitHit.useImpaledFrames = false;
                    }
                    unitHit = null;
                    tentacleHitUnit = false;
                }
            }

            // Count down thing timer
            if ( MonsterFormCounter > 0f && !IsFrozen )
            {
                if ( down && ducking )
                {
                    MonsterFormCounter = Mathf.Min( MonsterFormCounter, MaxMonsterFormTimeReduced );
                }
                MonsterFormCounter -= t;
                if ( MonsterFormCounter <= 0f )
                {
                    currentState = ThingState.Reforming;
                    gunFrame = 0;
                    GetComponent<Renderer>().material = thingArmlessMaterial;
                    sprite.pixelDimensions = new Vector2( 32f, 32f );
                    sprite.SetSize( 32, 32 );
                    sprite.RecalcTexture();
                    spritePixelHeight = 32;
                    spritePixelWidth = 32;
                    SpriteOffsetX = 0f;
                    SpriteOffsetY = 0f;
                    sprite.SetLowerLeftPixel( 0f, 32f );
                    ActivateGun();
                    gunSprite.SetLowerLeftPixel( ( gunFrame + 12 ) * 64f, 64f );
                    ChangeFrame();
                    Sound.GetInstance().PlaySoundEffectAt( reformSound, 1f, transform.position, 1f, true, false, false, 0f );
                }
            }

            // Update thing's special tentacle
            if ( usingSpecial && currentTentacleState > TentacleState.Inactive )
            {
                UpdateTentacle();
            }

        }

        public override void UIOptions()
        {
            permanentlyBecomeThingInIronBro = GUILayout.Toggle( permanentlyBecomeThingInIronBro, "Carry over death between levels in IronBro" );
        }
        #endregion

        #region Primary
        protected override void StartFiring()
        {
            if ( !theThing )
            {
                base.StartFiring();
                flameSource.loop = false;
                flameSource.clip = flameStart;
                flameSource.Play();
                fireFlashCounter = 0f;
                burstCooldown = UnityEngine.Random.Range( 1f, 2f );
                burstCount = 0;
                fireRate = originalFirerate;
            }
            else
            {
                ThingStartFiring();
            }
        }

        protected override void StopFiring()
        {
            if ( !theThing )
            {
                base.StopFiring();
                flameSource.Stop();
            }
            else
            {
                ThingStopFiring();
            }
        }

        protected override void RunFiring()
        {
            if ( health <= 0 )
            {
                return;
            }
            if ( !theThing )
            {
                fireDelay -= t;
                if ( fire )
                {
                    StopRolling();
                }
                if ( fire && fireDelay <= 0f )
                {
                    fireCounter += t;
                    fireFlashCounter += t;
                    if ( fireCounter >= fireRate )
                    {
                        fireCounter -= fireRate;
                        UseFire();
                        SetGestureAnimation( GestureElement.Gestures.None );
                    }
                    if ( fireFlashCounter >= 0.1f )
                    {
                        fireFlashCounter -= 0.1f;
                        EffectsController.CreateMuzzleFlashEffect( X + transform.localScale.x * 11f, Y + 10f, -25f, ( transform.localScale.x * 60f + xI ) * 0.01f,
                            ( UnityEngine.Random.value * 60f - 30f ) * 0.01f, transform );
                        FireFlashAvatar();
                    }
                }

                fireDelay -= t;
                if ( fire )
                {
                    // Start flame loop
                    if ( !flameSource.loop && flameSource.clip.length - flameSource.time <= 0.02f )
                    {
                        flameSource.clip = flameLoop;
                        flameSource.loop = true;
                        flameSource.Play();
                    }
                    if ( fireDelay <= 0f )
                    {
                        fireCounter += t;
                        fireFlashCounter += t;
                        if ( burstCooldown > 0 )
                        {
                            burstCooldown -= t;
                            if ( burstCooldown < 0 )
                            {
                                fireRate = 0.1f;
                                burstCount = UnityEngine.Random.Range( 12, 20 );
                                sound.PlaySoundEffectAt( flameBurst, 0.5f, transform.position, 1f, true, false, false, 0f );
                            }
                        }

                        if ( fireCounter >= fireRate )
                        {
                            fireCounter -= fireRate;
                            UseFire();
                        }
                        if ( fireFlashCounter >= 0.1f )
                        {
                            fireFlashCounter -= 0.1f;
                            EffectsController.CreateMuzzleFlashEffect( X + transform.localScale.x * 11f, Y + 10f, -25f, ( transform.localScale.x * 60f + xI ) * 0.01f,
                                ( UnityEngine.Random.value * 60f - 30f ) * 0.01f, transform );
                            FireFlashAvatar();
                        }
                    }
                }
            }
            else
            {
                ThingRunFiring();
            }
        }

        protected override void UseFire()
        {
            if ( !theThing )
            {
                if ( burstCooldown <= 0f )
                {
                    FireWeapon( X + transform.localScale.x * 11f, Y + 10f, transform.localScale.x * 180f + xI, UnityEngine.Random.value * 30 - 15f );
                    FireWeapon( X + transform.localScale.x * 11f, Y + 11f, transform.localScale.x * 210f + xI, UnityEngine.Random.value * 40f - 20f );
                    --burstCount;
                    if ( burstCount <= 0 )
                    {
                        fireRate = originalFirerate;
                        burstCooldown = UnityEngine.Random.Range( 0.5f, 2f );
                    }
                }
                else
                {
                    FireWeapon( X + transform.localScale.x * 11f, Y + 10f, transform.localScale.x * 30f + xI, UnityEngine.Random.value * 20f - 15f );
                    FireWeapon( X + transform.localScale.x * 11f, Y + 11f, transform.localScale.x * 40f + xI, UnityEngine.Random.value * 30f - 20f );
                }
                Map.DisturbWildLife( X, Y, 60f, playerNum );
            }
            else
            {
                ThingUseFire();
            }
        }

        protected override void FireWeapon( float x, float y, float xSpeed, float ySpeed )
        {
            gunFrame = 3;
            SetGunSprite( gunFrame, 0 );
            ProjectileController.SpawnProjectileLocally( projectiles[UnityEngine.Random.Range( 0, 3 )], this, x, y, xSpeed, ySpeed, playerNum );
        }

        protected override void RunGun()
        {
            if ( !theThing )
            {
                if ( fire )
                {
                    gunFrame = 3;
                    SetGunSprite( gunFrame, 0 );
                }
                else if ( gunFrame > 0 )
                {
                    gunCounter += t;
                    if ( gunCounter > 0.05f )
                    {
                        gunCounter -= 0.05f;
                        gunFrame--;
                        SetGunSprite( gunFrame, 0 );
                    }
                }
            }
            else
            {
                ThingRunGun();
            }
        }

        protected override void SetGunSprite( int spriteFrame, int spriteRow )
        {
            if ( !theThing )
            {
                base.SetGunSprite( spriteFrame, spriteRow );
            }
            else
            {
                // Mess with gunsprite in Monster form
                if ( currentState != ThingState.HumanForm )
                {
                    return;
                }
                if ( actionState == ActionState.Hanging )
                {
                    gunSprite.SetLowerLeftPixel( 64f, 128f );
                }
                else if ( actionState == ActionState.ClimbingLadder && hangingOneArmed )
                {
                    gunSprite.SetLowerLeftPixel( 64f, 128f );
                }
                else if ( attachedToZipline != null && actionState == ActionState.Jumping )
                {
                    gunSprite.SetLowerLeftPixel( 64f, 128f );
                }
                else
                {
                    gunSprite.SetLowerLeftPixel( (float)( 64f * spriteFrame ), 128 );
                }
            }
        }
        #endregion

        #region Special
        protected override void PressSpecial()
        {
            if ( !theThing )
            {
                spawnedDynamite = false;
                base.PressSpecial();
            }
            else
            {
                ThingPressSpecial();
            }
        }

        protected override void UseSpecial()
        {
            if ( SpecialAmmo > 0 )
            {
                if ( !theThing )
                {
                    if ( !spawnedDynamite )
                    {
                        if ( down && IsOnGround() && ducking )
                        {
                            dynamitePrefab.SpawnGrenadeLocally( this, X + Mathf.Sign( transform.localScale.x ) * 6f, Y + 10f, 0.001f, 0.011f,
                                Mathf.Sign( transform.localScale.x ) * 30f, 70f, playerNum, 0 );
                        }
                        else
                        {
                            dynamitePrefab.SpawnGrenadeLocally( this, X + Mathf.Sign( transform.localScale.x ) * 6f, Y + 10f, 0.001f, 0.011f,
                                Mathf.Sign( transform.localScale.x ) * 300f, 250f, playerNum, 0 );
                        }
                        --SpecialAmmo;
                        spawnedDynamite = true;
                    }
                }
                else
                {
                    ThingUseSpecial();
                }
            }
            else
            {
                base.UseSpecial();
            }
        }

        protected override void AnimateSpecial()
        {
            if ( !theThing )
            {
                base.AnimateSpecial();
            }
            else
            {
                ThingAnimateSpecial();
            }
        }

        public override void Knock( DamageType damageType, float xI, float yI, bool forceTumble )
        {
            // Override knock function to allow greater knockback from dynamite
            if ( damageType == DamageType.SelfEsteem )
            {
                impaledBy = null;
                impaledByTransform = null;
                if ( frozenTime > 0f )
                {
                    return;
                }
                this.xI = Mathf.Clamp( this.xI + xI / 2f, -1200f, 1200f );
                xIBlast = Mathf.Clamp( xIBlast + xI / 2f, -1200f, 1200f );
                this.yI = this.yI + yI;
                if ( IsParachuteActive && yI > 0f )
                {
                    IsParachuteActive = false;
                    Tumble();
                }
            }
            else
            {
                base.Knock( damageType, xI, yI, forceTumble );
            }
        }
        #endregion

        #region Melee
        protected void MeleeAttack( bool shouldTryHitTerrain, bool playMissSound )
        {
            bool flag;
            Map.DamageDoodads( 3, DamageType.Fire, X + (float)( Direction * 4 ), Y, 0f, 0f, 8f, playerNum, out flag, null );
            KickDoors( 24f );
            Unit hitUnit;
            if ( hitUnit = Map.HitClosestUnit( this, playerNum, 2, DamageType.Blade, 12f, 24f, X + transform.localScale.x * 8f, Y + 8f, transform.localScale.x * 100f, 100f, true,
                    true, IsMine, false, true ) )
            {
                if ( hitUnit.health > 30 )
                {
                    hitUnit.Damage( 7, DamageType.Fire, transform.localScale.x * 100f, 100f, (int)transform.localScale.x, this, X + transform.localScale.x * 8f, Y + 8f );
                }
                else
                {
                    hitUnit.Damage( 5, DamageType.Fire, transform.localScale.x * 100f, 100f, (int)transform.localScale.x, this, X + transform.localScale.x * 8f, Y + 8f );
                }
                // Don't play hit sound multiple times
                if ( !meleeHasHit )
                {
                    // Play default knife sound if we hit a metal enemy
                    if ( hitUnit.gameObject.CompareTag( "Metal" ) )
                    {
                        sound.PlaySoundEffectAt( soundHolder.meleeHitTerrainSound, 0.5f, transform.position, 1f, true, false, false, 0f );
                    }
                    else
                    {
                        sound.PlaySoundEffectAt( axeHitSound, 0.8f, transform.position, 1f, true, false, false, 0f );
                    }
                }
                meleeHasHit = true;
            }
            else if ( playMissSound )
            {
            }
            meleeChosenUnit = null;
            if ( shouldTryHitTerrain && TryMeleeTerrain( 0, 20 ) )
            {
                meleeHasHit = true;
            }
            TriggerBroMeleeEvent();
        }

        protected override bool TryMeleeTerrain( int offset = 0, int meleeDamage = 2 )
        {
            if ( !Physics.Raycast( new Vector3( X - transform.localScale.x * 4f, Y + 4f, 0f ), new Vector3( transform.localScale.x, 0f, 0f ), out raycastHit,
                    (float)( 22 + offset ), groundLayer ) && !Physics.Raycast( new Vector3( X - transform.localScale.x * 4f, Y + 12f, 0f ),
                    new Vector3( transform.localScale.x, 0f, 0f ), out raycastHit, (float)( 22 + offset ), groundLayer ) )
            {
                return false;
            }
            Cage component = raycastHit.collider.GetComponent<Cage>();
            if ( component == null && raycastHit.collider.transform.parent != null )
            {
                component = raycastHit.collider.transform.parent.GetComponent<Cage>();
            }
            if ( component != null )
            {
                MapController.Damage_Networked( this, raycastHit.collider.gameObject, component.health, DamageType.Melee, 0f, 40f, raycastHit.point.x, raycastHit.point.y );
                return true;
            }
            if ( raycastHit.collider.GetComponent<Block>() != null )
            {
                meleeDamage *= 4;
            }
            // Hit non block entity so don't continue dealing damage
            else
            {
                meleeHasHitTerrain = true;
            }
            MapController.Damage_Networked( this, raycastHit.collider.gameObject, meleeDamage, DamageType.Melee, 0f, 40f, raycastHit.point.x, raycastHit.point.y );
            if ( !meleeHasHit )
            {
                sound.PlaySoundEffectAt( soundHolder.meleeHitTerrainSound, 0.3f, transform.position, 1f, true, false, false, 0f );
                EffectsController.CreateProjectilePopWhiteEffect( X + width * transform.localScale.x, Y + height + 4f );
            }
            return true;
        }

        protected override void StartMelee()
        {
            // Make it so we use the knife melee when touching walls so we don't fall off and have no way to get through
            if ( !doingMelee && theThing && ( wallDrag || currentlyAnticipatingWallClimb ) )
            {
                meleeType = MeleeType.Knife;
            }
            else if ( doingMelee )
            {
                meleeType = currentMeleeType;
            }
            base.StartMelee();
            meleeType = MeleeType.Custom;
        }

        // Sets up melee attack
        protected override void StartCustomMelee()
        {
            if ( IsInseminated() || HasFaceHugger() )
            {
                return;
            }
            if ( CanStartNewMelee() )
            {
                frame = 1;
                counter = -0.05f;
                AnimateMelee();
                throwingMook = nearbyMook != null && nearbyMook.CanBeThrown();
                playedAxeSound = false;
                meleeBufferedPress = false;
            }
            else if ( CanStartMeleeFollowUp() )
            {
                meleeBufferedPress = true;
            }
            StartMeleeCommon();
        }

        protected override void SetMeleeType()
        {
            base.SetMeleeType();
            // Set dashing melee to true if we're jumping and dashing so that we can transition to dashing on landing
            if ( jumpingMelee && ( right || left ) )
            {
                dashingMelee = true;
            }
        }

        protected override void StartMeleeCommon()
        {
            if ( !meleeFollowUp && CanStartNewMelee() )
            {
                if ( theThing )
                {
                    frame = 0;
                    counter = -0.05f;
                    ResetMeleeValues();
                    lerpToMeleeTargetPos = 0f;
                    doingMelee = true;
                    showHighFiveAfterMeleeTimer = 0f;
                    SetMeleeType();
                    meleeStartPos = transform.position;
                    ThingStartMelee();
                    AnimateMelee();
                }
                else
                {
                    frame = 0;
                    counter = -0.05f;
                    ResetMeleeValues();
                    lerpToMeleeTargetPos = 0f;
                    doingMelee = true;
                    showHighFiveAfterMeleeTimer = 0f;
                    DeactivateGun();
                    SetMeleeType();
                    meleeStartPos = transform.position;
                    AnimateMelee();
                }
            }
        }

        protected override void ResetMeleeValues()
        {
            base.ResetMeleeValues();
            meleeHasHitTerrain = false;
        }

        protected override bool CanStartNewMelee()
        {
            return !( doingMelee || usingSpecial );
        }

        protected override bool CanStartMeleeFollowUp()
        {
            return true;
        }

        // Calls MeleeAttack
        protected override void AnimateCustomMelee()
        {
            // AnimateMeleeCommon except throwing mooks is disabled for the thing
            SetSpriteOffset( 0f, 0f );
            rollingFrames = 0;
            if ( frame == 1 )
            {
                counter -= 0.0334f;
            }
            if ( frame == 6 && meleeFollowUp )
            {
                counter -= 0.08f;
                frame = 1;
                meleeFollowUp = false;
                ResetMeleeValues();
            }
            frameRate = 0.025f;
            if ( !theThing && frame == 2 && nearbyMook != null && nearbyMook.CanBeThrown() && highFive )
            {
                CancelMelee();
                ThrowBackMook( nearbyMook );
                nearbyMook = null;
            }

            if ( !theThing )
            {
                if ( !throwingMook )
                {
                    frameRate = 0.06f;
                }
                int num = 24 + Mathf.Clamp( frame, 0, 7 );
                int num2 = 10;
                sprite.SetLowerLeftPixel( (float)( num * spritePixelWidth ), (float)( num2 * spritePixelHeight ) );
                if ( !throwingMook && ( frame == 0 || frame == 1 ) && !playedAxeSound )
                {
                    sound.PlaySoundEffectAt( fireAxeSound, 1f, transform.position, 1f, true, false, false, 0f );
                    playedAxeSound = true;
                }
                else if ( frame == 3 )
                {
                    counter -= 0.066f;
                    MeleeAttack( true, true );
                }
                else if ( frame > 3 && frame < 6 )
                {
                    if ( !meleeHasHit )
                    {
                        MeleeAttack( false, false );
                    }
                    else if ( !meleeHasHitTerrain )
                    {
                        TryMeleeTerrain( 0, 15 );
                    }
                }
                if ( frame >= 8 )
                {
                    frame = 0;
                    CancelMelee();
                    if ( meleeBufferedPress )
                    {
                        meleeBufferedPress = false;
                        StartCustomMelee();
                    }
                }
            }
            else
            {
                ThingAnimateMelee();
            }
        }

        protected override void RunCustomMeleeMovement()
        {
            if ( !theThing )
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
                    else if ( frame <= 7 )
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
            else
            {
                ThingRunMeleeMovement();
            }
        }

        public override void Stop()
        {
            CancelMelee();
            base.Stop();
        }

        protected override void CancelMelee()
        {
            if ( theThing && currentMeleeType != MeleeType.Knife )
            {
                ThingCancelMelee();
            }
            playedAxeSound = false;
            base.CancelMelee();
        }

        // Don't cancel melee when hitting wall
        protected override void HitLeftWall()
        {
        }

        // Don't cancel melee when hitting wall
        protected override void HitRightWall()
        {
        }
        #endregion

        #region TheThing
        public void SetCanBecomeThing( bool enabled )
        {
            canBecomeThing = enabled;
        }

        protected override void Gib( DamageType damageType, float xI, float yI )
        {
            gibbed = true;
            // Cancel out of fake death state to allow character to actually die
            if ( currentState == ThingState.FakeDeath )
            {
                currentState = ThingState.Human;
            }
            base.Gib( damageType, xI, yI );
        }

        public override void Death( float xI, float yI, DamageObject damage )
        {
            if ( !theThing && canBecomeThing && !gibbed && damage.damageType != DamageType.Acid && damage.damageType != DamageType.Spikes )
            {
                if ( IsInseminated() || HasFaceHugger() )
                {
                    DisConnectFaceHugger();
                    inseminatedCounter = 0f;
                }
                FakeDeath( xI, yI, damage );
            }
            else if ( theThing )
            {
                ThingState previousState = currentState;
                ExitMonsterForm();
                // Explode into blood if we're in monster form and not coming back to life
                if ( previousState > ThingState.HumanForm && !willComeBackToLife )
                {
                    damage.damageType = DamageType.Crush;
                    Gib( damage.damageType, Mathf.Sign( xI ) * 50, yI );
                    EffectsController.CreateSlimeExplosion( X, Y + 5f, 10f, 10f, 140f, 0f, 0f, 0f, 0.5f, 0, 20, 120f, 0f, Vector3.up, BloodColor.Red );
                }
                base.Death( xI, yI, damage );
            }
            else
            {
                base.Death( xI, yI, damage );
            }
            flameSource.Stop();
        }

        public void FakeDeath( float xI, float yI, DamageObject damage )
        {
            flameSource.Stop();
            DeactivateGun();

            health = 1;
            currentState = ThingState.FakeDeath;
            CancelMelee();
            usingSpecial = usingPockettedSpecial = false;
            rollingFrames = 0;
            doRollOnLand = false;
            canWallClimb = false;
            canChimneyFlip = false;
            theThing = true;
            if ( damage != null )
            {
                if ( damage.damageType != DamageType.Fall && damage.damageType != DamageType.ChainsawImpale && damage.damageType != DamageType.SilencedBullet &&
                     damage.damageType != DamageType.Disembowel && damage.damageType != DamageType.Acid )
                {
                    this.xI = xI * 0.3f;
                    if ( yI < 0f )
                    {
                        yI = 0f;
                    }
                    if ( damage.damageType != DamageType.Melee )
                    {
                        this.yI = yI * 0.3f;
                    }
                    else
                    {
                        this.yI = yI * 0.5f;
                    }
                }
            }
            if ( impaledByTransform == null && !isInQuicksand && damage != null && damage.damageType != DamageType.Acid && damage.damageType != DamageType.SilencedBullet &&
                 damage.damageType != DamageType.Disembowel && damage.damageType != DamageType.ChainsawImpale )
            {
                this.yI += 25f;
                float num2 = CalculateCeilingHeight();
                if ( Y + headHeight < num2 - 5f && damage != null && damage.damageType != DamageType.Chainsaw && damage.damageType != DamageType.Shock && !isInQuicksand )
                {
                    Y += 5f;
                }
            }
            if ( damage != null && damage.damageType != DamageType.SelfEsteem && damage.damageType != DamageType.SilencedBullet && damage.damageType != DamageType.Disembowel &&
                 damage.damageType != DamageType.Acid && damage.damageType != DamageType.Shock && frozenTime <= 0f )
            {
                EffectsController.CreateBloodParticles( bloodColor, X, Y + 6f, 10, 4f, 5f, 60f, this.xI * 0.5f, this.yI * 0.5f );
            }
            ReleaseHeldObject( false );
            if ( GetComponent<Collider>() != null )
            {
                GetComponent<Collider>().enabled = false;
            }
            Map.ForgetPlayer( playerNum, false, false );
            GetComponent<Renderer>().material = thingMaterial;
            frame = 0;
            up = down = left = right = wasUp = wasDown = wasLeft = wasRight = dashing = false;
            throwingHeldObject = throwingMook = false;
            actionState = ActionState.Idle;
            HeroController.SetAvatarCalm( playerNum, usePrimaryAvatar );
            SetGestureAnimation( GestureElement.Gestures.None );
            if ( GameModeController.IsHardcoreMode && permanentlyBecomeThingInIronBro )
            {
                previouslyDiedInIronBro[PlayerProgress.currentWorldMapSaveSlot] = true;
                SaveSettings();
            }

            GetComponent<InvulnerabilityFlash>().enabled = false;
            invulnerable = true;
            AnimateFakeDeath();
        }

        public override void Damage( int damage, DamageType damageType, float xI, float yI, int direction, MonoBehaviour damageSender, float hitX, float hitY )
        {
            if ( currentState != ThingState.FakeDeath && !( theThing && usingSpecial ) )
            {
                base.Damage( damage, damageType, xI, yI, direction, damageSender, hitX, hitY );
            }
        }

        public override bool IsInStealthMode()
        {
            return currentState == ThingState.FakeDeath || base.IsInStealthMode();
        }

        protected override void AlertNearbyMooks()
        {
            if ( currentState != ThingState.FakeDeath )
            {
                base.AlertNearbyMooks();
            }
        }

        protected override void RunMovement()
        {
            if ( currentState != ThingState.FakeDeath )
            {
                base.RunMovement();
            }
            else
            {
                ActionState currentState = actionState;
                actionState = ActionState.Dead;
                base.RunMovement();
                actionState = currentState;
            }
        }

        protected void AnimateFakeDeath()
        {
            frameRate = 0.0334f;
            if ( fakeDeathTime >= fakeDeathMaxTime )
            {
                frameRate = 0.12f;
                sprite.SetLowerLeftPixel( ( frame - 1 ) * spritePixelWidth, 10 * spritePixelHeight );
                // Finished turning
                if ( frame == 11 )
                {
                    GetComponent<InvulnerabilityFlash>().enabled = true;
                    invulnerable = false;
                    BecomeTheThing();
                }
            }
            else if ( Y > groundHeight + 0.2f && impaledByTransform == null )
            {
                AnimateFallingDeath();
            }
            else
            {
                AnimateActualDeath();
            }
        }

        protected void BecomeTheThing()
        {
            if ( GetComponent<Collider>() != null )
            {
                GetComponent<Collider>().enabled = true;
            }
            SwitchVariant( 1 );
            headHeight = standingHeadHeight;
            waistHeight = standingWaistHeight;
            doRollOnLand = true;
            canWallClimb = true;
            canChimneyFlip = true;
            currentState = ThingState.HumanForm;
            xI = 0;
            xIBlast = 0;
            counter = 1;
            lastParentedToTransform = null;
            gunFrame = 0;
            gunSprite.meshRender.material = thingGunMaterial;
            gunSprite.pixelDimensions = new Vector2( 64f, 64f );
            gunSprite.SetSize( 64, 64 );
            gunSprite.RecalcTexture();
            SpecialAmmo = 2;
            originalSpecialAmmo = 2;
        }

        protected void EnterMonsterForm()
        {
            if ( hasBeenCoverInAcid )
            {
                return;
            }

            if ( currentState < ThingState.EnteringMonsterForm )
            {
                // Start entering monster form
                currentState = ThingState.EnteringMonsterForm;
                gunFrame = 0;
                Sound.GetInstance().PlaySoundEffectAt( thingTransformSounds, 1f, transform.position, 1f, true, false, false, 0f );
            }
            else if ( currentState == ThingState.Reforming )
            {
                // Turn back into a monster
                if ( gunFrame < 2 )
                {
                    currentState = ThingState.MonsterForm;
                }
                else
                {
                    gunFrame = 0;
                    currentState = ThingState.EnteringMonsterForm;
                }
                Sound.GetInstance().PlaySoundEffectAt( thingTransformSounds, 1f, transform.position, 1f, true, false, false, 0f );
            }

            releasedFire = false;
            holdingHighFive = false;
            firedOnce = false;

            if ( attachedToZipline != null )
            {
                attachedToZipline.DetachUnit( this );
            }
            // Disable counter so we don't revert in the middle of an attack
            MonsterFormCounter = -1f;
            speed = MonsterFormSpeed;
            doRollOnLand = false;
            canWallClimb = false;
            canChimneyFlip = false;
            canCeilingHang = false;
            SetGestureAnimation( GestureElement.Gestures.None );

            ActivateGun();

            // Switch to armless sprite
            if ( GetComponent<Renderer>().material != thingArmlessMaterial )
            {
                GetComponent<Renderer>().material = thingArmlessMaterial;
                sprite.pixelDimensions = new Vector2( 32f, 32f );
                sprite.SetSize( 32, 32 );
                sprite.RecalcTexture();
                spritePixelHeight = 32;
                spritePixelWidth = 32;
                SpriteOffsetX = 0f;
                SpriteOffsetY = 0f;
            }
            sprite.SetLowerLeftPixel( 0f, 32f );
            ChangeFrame();
            gunCounter = 1f;
            ThingRunGun();
            gunCounter = 0f;
        }

        protected void EnterMonsterFormIdle()
        {
            if ( hasBeenCoverInAcid )
            {
                return;
            }

            releasedFire = false;
            firedOnce = false;

            if ( attachedToZipline != null )
            {
                attachedToZipline.DetachUnit( this );
            }
            speed = MonsterFormSpeed;
            currentState = ThingState.MonsterForm;
            MonsterFormCounter = MaxMonsterFormTime;
            doRollOnLand = false;
            canWallClimb = false;
            canChimneyFlip = false;
            SetGestureAnimation( GestureElement.Gestures.None );

            gunFrame = 0;
            DeactivateGun();

            if ( GetComponent<Renderer>().material != thingMonsterFormMaterial )
            {
                GetComponent<Renderer>().material = thingMonsterFormMaterial;
                sprite.pixelDimensions = new Vector2( 64f, 64f );
                sprite.SetSize( 64, 64 );
                sprite.RecalcTexture();
                spritePixelHeight = 64;
                spritePixelWidth = 64;
                SpriteOffsetX = 16f;
                SpriteOffsetY = 16f;
            }
            ChangeFrame();
        }

        protected void ExitMonsterForm()
        {
            CancelMelee();
            MonsterFormCounter = -1f;
            speed = OriginalSpeed;
            currentState = ThingState.HumanForm;
            doRollOnLand = true;
            canWallClimb = true;
            canChimneyFlip = true;
            canCeilingHang = true;

            SetGunPosition( 0, 0 );
            CurrentGunSpriteOffset = new Vector2( -2f, 0f );
            SetGunSprite( 0, 0 );

            GetComponent<Renderer>().material = thingMaterial;
            sprite.pixelDimensions = new Vector2( 32f, 32f );
            sprite.SetSize( 32, 32 );
            sprite.RecalcTexture();
            spritePixelHeight = 32;
            spritePixelWidth = 32;
            SpriteOffsetX = 0f;
            SpriteOffsetY = 0f;
            ChangeFrame();
        }

        protected void AnimateBecomingMonster()
        {
            if ( gunFrame >= 6 )
            {
                currentState = ThingState.MonsterForm;
            }

            gunSprite.SetLowerLeftPixel( gunFrame * 64f, 64f );
        }

        protected void AnimateBecomingHuman()
        {
            gunCounter += t;
            if ( gunCounter > 0.08f )
            {
                gunCounter -= 0.08f;
                ++gunFrame;
                if ( gunFrame > 5 )
                {
                    ExitMonsterForm();
                }
                else
                {
                    gunSprite.SetLowerLeftPixel( ( gunFrame + 12 ) * 64f, 64f );
                }
            }
        }

        protected override void SetSpriteOffset( float xOffset, float yOffset )
        {
            base.SetSpriteOffset( SpriteOffsetX + xOffset, SpriteOffsetY + yOffset );
        }

        protected override void AnimateWallAnticipation()
        {
            // Don't animate wall anticipation if in monster form
            if ( currentState <= ThingState.HumanForm )
            {
                base.AnimateWallAnticipation();
            }
            else
            {
                AnimateJumping();
                MonsterFormCounter = Mathf.Min( MonsterFormCounter, MaxMonsterFormTimeReduced );
            }
            wasAnticipatingWallClimb = true;
        }

        protected override void Jump( bool wallJump )
        {
            if ( currentState > ThingState.HumanForm && wallJump )
            {
                return;
            }
            base.Jump( wallJump );
        }

        protected override void ChangeFrame()
        {
            base.ChangeFrame();
            if ( theThing && !( usingSpecial || doingMelee ) && currentState == ThingState.MonsterForm )
            {
                frameRate = Mathf.Max( 0.0334f, frameRate );
            }
            if ( wasAnticipatingWallClimb )
            {
                currentlyAnticipatingWallClimb = true;
            }
            else
            {
                currentlyAnticipatingWallClimb = false;
            }
            wasAnticipatingWallClimb = false;
        }

        public override void SetGestureAnimation( GestureElement.Gestures gesture )
        {
            if ( !( gesture != GestureElement.Gestures.None && theThing && currentState > ThingState.HumanForm ) )
            {
                base.SetGestureAnimation( gesture );
            }
            else
            {
                MonsterFormCounter = Mathf.Min( MonsterFormCounter, MaxMonsterFormTimeReduced );
            }
        }

        protected override void CoverInAcidRPC()
        {
            // if current state is greater than human form, exit monster form before covering in acid
            if ( currentState > ThingState.HumanForm )
            {
                ExitMonsterForm();
            }
            base.CoverInAcidRPC();
        }

        public override bool Inseminate( AlienFaceHugger unit, float xForce, float yForce )
        {
            if ( theThing )
            {
                ExitMonsterForm();
            }
            return base.Inseminate( unit, xForce, yForce );
        }

        protected override void PressHighFiveMelee( bool forceHighFive = false )
        {
            if ( health <= 0 )
            {
                return;
            }
            if ( MustIgnoreHighFiveMeleePress() || ( forceHighFive && currentState > ThingState.HumanForm ) )
            {
                return;
            }
            SetGestureAnimation( GestureElement.Gestures.None );
            Grenade nearbyGrenade = Map.GetNearbyGrenade( 20f, X, Y + waistHeight );
            FindNearbyMook();
            TeleportDoor nearbyTeleportDoor = Map.GetNearbyTeleportDoor( X, Y );
            if ( nearbyTeleportDoor != null && CanUseSwitch() && nearbyTeleportDoor.Activate( this ) )
            {
                return;
            }
            Switch nearbySwitch = Map.GetNearbySwitch( X, Y );
            if ( GameModeController.IsDeathMatchMode || GameModeController.GameMode == GameMode.BroDown )
            {
                if ( nearbySwitch != null && CanUseSwitch() )
                {
                    nearbySwitch.Activate( this );
                }
                else
                {
                    bool flag = false;
                    for ( int i = -1; i < 4; i++ )
                    {
                        if ( i != playerNum && Map.IsUnitNearby( i, X + transform.localScale.x * 16f, Y + 8f, 28f, 14f, true, out meleeChosenUnit ) )
                        {
                            StartMelee();
                            flag = true;
                        }
                    }
                    if ( !flag && nearbySwitch != null && CanUseSwitch() )
                    {
                        nearbySwitch.Activate( this );
                    }
                }
            }
            if ( nearbyGrenade != null && currentState <= ThingState.HumanForm )
            {
                doingMelee = dashingMelee = false;
                ThrowBackGrenade( nearbyGrenade );
            }
            else if ( !GameModeController.IsDeathMatchMode || !doingMelee )
            {
                if ( currentState <= ThingState.HumanForm && Map.IsCitizenNearby( X, Y, 32, 32 ) )
                {
                    if ( !doingMelee )
                    {
                        StartHighFive();
                    }
                }
                else if ( forceHighFive && !doingMelee )
                {
                    StartHighFive();
                }
                else if ( nearbySwitch != null && CanUseSwitch() )
                {
                    nearbySwitch.Activate( this );
                }
                else if ( meleeChosenUnit == null && Map.IsUnitNearby( -1, X + transform.localScale.x * 16f, Y + 8f, 28f, 14f, false, out meleeChosenUnit ) )
                {
                    StartMelee();
                }
                else if ( CheckBustCage() )
                {
                    StartMelee();
                }
                else if ( currentState <= ThingState.HumanForm && HeroController.IsAnotherPlayerNearby( playerNum, X, Y, 32f, 32f ) )
                {
                    if ( !doingMelee )
                    {
                        StartHighFive();
                    }
                }
                else
                {
                    StartMelee();
                }
            }
        }
        #endregion

        #region ThingPrimary
        protected void ThingStartFiring()
        {
            if ( !IsInseminated() && !HasFaceHugger() && !hasBeenCoverInAcid && !releasedFire && !( usingSpecial || doingMelee ) )
            {
                // Switch sprites to monster sprites
                EnterMonsterForm();
            }
            else if ( releasedFire )
            {
                firedOnce = false;
            }
            firePressed = 0f;
        }

        protected void ThingStopFiring()
        {
            if ( !( usingSpecial || doingMelee ) )
            {
                if ( currentState == ThingState.EnteringMonsterForm || currentState == ThingState.MonsterForm )
                {
                    releasedFire = true;
                }
            }
        }

        protected void ThingRunFiring()
        {
        }

        protected void ThingUseFire()
        {
            ThingFireWeapon( X, Y + 8f, transform.localScale.x * 300f, 600f );
            Map.DisturbWildLife( X, Y, 60f, playerNum );
        }

        public static bool HitUnits( MonoBehaviour damageSender, int playerNum, int damage, DamageType damageType, float xRange, float yRange, float x, float y, float xI, float yI,
            bool penetrates, bool knock, bool canGib, bool canHeadShot, List<Unit> hitUnits, bool onlyDamageInRadius = false )
        {
            if ( Map.units == null )
            {
                return false;
            }
            bool result = false;
            int num = 999999;
            bool flag = false;
            for ( int i = Map.units.Count - 1; i >= 0; i-- )
            {
                Unit unit = Map.units[i];
                if ( unit != null && ( GameModeController.DoesPlayerNumDamage( playerNum, unit.playerNum ) || ( unit.playerNum < 0 && unit.CatchFriendlyBullets() ) ) &&
                     !unit.invulnerable && unit.health <= num )
                {
                    float num2 = unit.X - x;
                    if ( Mathf.Abs( num2 ) - xRange < unit.width )
                    {
                        float num3 = unit.Y + unit.height / 2f + 4f - y;
                        if ( Mathf.Abs( num3 ) - yRange < unit.height && ( !onlyDamageInRadius || Mathf.Sqrt( num2 * num2 + num3 * num3 ) <= xRange + unit.width ) )
                        {
                            if ( !hitUnits.Contains( unit ) )
                            {
                                if ( hitUnits != null )
                                {
                                    hitUnits.Add( unit );
                                }
                                if ( !penetrates && unit.health > 0 )
                                {
                                    num = 0;
                                    flag = true;
                                }
                                // Deal extra damage to bosses
                                if ( unit.health > 30 )
                                {
                                    damage += 3;
                                }
                                if ( !canGib && unit.health <= 0 )
                                {
                                    Map.KnockAndDamageUnit( damageSender, unit, 0, damageType, xI, yI, (int)Mathf.Sign( xI ), knock, x, y, false );
                                }
                                else if ( num3 < -unit.height && canHeadShot && unit.CanHeadShot() )
                                {
                                    Map.HeadShotUnit( damageSender, unit, ValueOrchestrator.GetModifiedDamage( damage, playerNum ), damageType, xI, yI, (int)Mathf.Sign( xI ),
                                        knock, x, y );
                                }
                                else
                                {
                                    Map.KnockAndDamageUnit( damageSender, unit, ValueOrchestrator.GetModifiedDamage( damage, playerNum ), damageType, xI, yI, (int)Mathf.Sign( xI ),
                                        knock, x, y, false );
                                }
                                result = true;
                                if ( flag )
                                {
                                    return result;
                                }
                            }
                        }
                    }
                }
            }
            return result;
        }

        protected void ThingFireWeapon( float x, float y, float xSpeed, float ySpeed )
        {
            Map.DamageDoodads( 5, DamageType.Blade, x, y, xSpeed, ySpeed, 14f, playerNum, out _, null );
            if ( Physics.Raycast( new Vector3( X - 6f * transform.localScale.x, Y + waistHeight, 0f ), new Vector3( transform.localScale.x, 0f, 0f ), out raycastHit, 33f,
                    fragileLayer ) && raycastHit.collider.gameObject.GetComponent<Parachute>() == null )
            {
                raycastHit.collider.gameObject.SendMessage( "Open", (int)transform.localScale.x );
                MapController.Damage_Networked( this, raycastHit.collider.gameObject, 1, DamageType.Crush, transform.localScale.x * 500f, 50f, X, Y );
            }
            if ( HitUnits( this, playerNum, 9, DamageType.Blade, 20f, 24f, x + transform.localScale.x * 5f, y, xSpeed, ySpeed, true, true, true, false, alreadyHitUnits ) )
            {
            }

            if ( !hasHitTerrain )
            {
                hasHitTerrain = ThingHitTerrain( 33f, 4f, 0, 14f, 5, false );
            }
        }

        protected override void ClearFireInput()
        {
            if ( theThing && fire )
            {
                releasedFire = true;
            }
            base.ClearFireInput();
        }

        public override void ClearAllInput()
        {
            if ( theThing && fire )
            {
                releasedFire = true;
            }
            base.ClearAllInput();
        }

        protected void ThingRunGun()
        {
            firePressed += t;
            if ( ( IsFrozen && ( releasedFire || currentState != ThingState.MonsterForm ) ) || hasBeenCoverInAcid || doingMelee || usingSpecial ||
                 actionState == ActionState.Recalling )
            {
                // Do nothing
            }
            else if ( currentState == ThingState.EnteringMonsterForm )
            {
                gunCounter += t;
                if ( gunCounter > 0.08f )
                {
                    gunCounter -= 0.08f;
                    ++gunFrame;

                    AnimateBecomingMonster();
                }
                if ( currentState == ThingState.MonsterForm )
                {
                    gunFrame = 0;
                }
            }
            // Going from monster back to human
            else if ( currentState == ThingState.Reforming )
            {
                AnimateBecomingHuman();
            }
            // Human form
            else if ( currentState == ThingState.HumanForm )
            {
                releasedFire = false;
                gunFrame = 0;
                SetGunSprite( 0, 0 );
            }
            // Attacking
            else if ( fire || ( releasedFire && !firedOnce ) )
            {
                // Animate thing attack
                gunCounter += t;
                if ( gunCounter > 0.065f )
                {
                    gunCounter -= 0.065f;
                    ++gunFrame;
                    if ( gunFrame < 2 )
                    {
                        gunFrame = 2;
                    }
                    if ( gunFrame > 11 )
                    {
                        gunFrame = 5;
                    }

                    if ( gunFrame == 5 )
                    {
                        alreadyHitUnits = new List<Unit>();
                        hasHitTerrain = false;
                        playedHitSound = false;
                        playedMissSound = false;
                        Sound.GetInstance().PlaySoundEffectAt( whipStartSounds, 0.4f, transform.position, 1f + pitchShiftAmount, true, false, false, 0f );
                    }

                    if ( gunFrame > 8 && gunFrame < 11 )
                    {
                        ThingUseFire();
                    }

                    // Play whip sound
                    if ( gunFrame >= 9 && gunFrame < 11 )
                    {
                        if ( !playedHitSound && alreadyHitUnits.Count > 0 )
                        {
                            playedHitSound = true;
                            Sound.GetInstance().PlaySoundEffectAt( tentacleHitSounds, 0.7f, transform.position, 1f + pitchShiftAmount, true, false, false, 0f );
                        }
                        else if ( !playedHitSound && hasHitTerrain )
                        {
                            playedHitSound = true;
                            Sound.GetInstance().PlaySoundEffectAt( tentacleHitTerrainSounds, 0.4f, transform.position, 1f + pitchShiftAmount, true, false, false, 0f );
                        }
                        else if ( !playedMissSound && !playedHitSound )
                        {
                            playedMissSound = true;
                            Sound.GetInstance().PlaySoundEffectAt( whipMissSounds, 0.2f, transform.position, 1f + pitchShiftAmount, true, false, false, 0f );
                        }
                    }
                    // If we're on the last frame of the firing animation and the fire button hasn't been pressed since the last loop,
                    // then allow firing to stop if the button is no longer being held
                    else if ( gunFrame == 11 && firePressed > 0.3f )
                    {
                        firedOnce = true;
                    }

                    gunSprite.SetLowerLeftPixel( gunFrame * 64f, 192f );
                }
            }
            else if ( releasedFire )
            {
                if ( gunFrame > 4 )
                {
                    gunFrame = 4;
                }
                gunCounter += t;
                if ( gunCounter > 0.07f )
                {
                    gunCounter -= 0.07f;
                    --gunFrame;
                }
                if ( gunFrame > 1 )
                {
                    gunSprite.SetLowerLeftPixel( gunFrame * 64f, 192f );
                }
                else
                {
                    releasedFire = false;
                    EnterMonsterFormIdle();
                }
            }
            // Monster form
            else if ( currentState == ThingState.MonsterForm )
            {
                gunFrame = 0;
                DeactivateGun();
            }
        }

        protected override void SetGunPosition( float xOffset, float yOffset )
        {
            if ( theThing )
            {
                base.SetGunPosition( 16f + xOffset, 16f + yOffset );
            }
            else
            {
                base.SetGunPosition( xOffset, yOffset );
            }
        }
        #endregion

        #region ThingSpecial
        protected override void StartPockettedSpecial()
        {
            // Don't use special if in thing form
            if ( !( theThing && currentState != ThingState.HumanForm ) )
            {
                base.StartPockettedSpecial();
            }
            else
            {
                // Hasten turning back into human form so we can use the pocketted special
                MonsterFormCounter = Mathf.Min( MonsterFormCounter, MaxMonsterFormTimeReduced );
            }
        }

        protected void ThingPressSpecial()
        {
            if ( !usingSpecial && SpecialAmmo > 0 && !hasBeenCoverInAcid && !doingMelee && !acceptedDeath && !IsInseminated() && !HasFaceHugger() &&
                 controllingProjectileDelay <= 0f )
            {
                SetGestureAnimation( GestureElement.Gestures.None );
                usingSpecial = true;
                actuallyUsingSpecial = true;
                canDuck = false;
                ducking = false;
                pressSpecialFacingDirection = (int)transform.localScale.x;

                currentTentacleState = TentacleState.Inactive;
                tentacleHitUnit = false;

                EnterMonsterForm();
                gunFrame = -1;
                speed = AttackingMonsterFormSpeed;
                --SpecialAmmo;
                GetComponent<InvulnerabilityFlash>().enabled = false;
                invulnerable = true;
            }
            else if ( SpecialAmmo <= 0 )
            {
                HeroController.FlashSpecialAmmo( playerNum );
            }
        }

        protected void ThingUseSpecial()
        {

        }

        protected void ThingAnimateSpecial()
        {
            ++gunFrame;
            // Make feet animated
            usingSpecial = false;
            ChangeFrame();
            usingSpecial = true;
            ActivateGun();
            if ( currentState == ThingState.EnteringMonsterForm )
            {
                frameRate = 0.08f;
                AnimateBecomingMonster();
                if ( currentState == ThingState.MonsterForm )
                {
                    gunFrame = 0;
                }
            }
            else
            {
                gunSprite.SetLowerLeftPixel( gunFrame * 64f, 256f );

                frameRate = 0.08f;

                if ( gunFrame == 5 )
                {
                    Sound.GetInstance().PlaySoundEffectAt( whipStartSounds, 0.4f, transform.position, 1f + pitchShiftAmount, true, false, false, 0f );
                }
                else if ( gunFrame == 7 && currentTentacleState == TentacleState.Inactive )
                {
                    StartTentacleWhip();
                }
                else if ( currentTentacleState > TentacleState.Inactive && currentTentacleState < TentacleState.ReadyToEat && gunFrame > 8 )
                {
                    gunFrame = 8;
                }
                else if ( gunFrame == 10 )
                {
                    sound.PlaySoundEffectAt( biteSound, 0.45f, transform.position, 1f, true, false, false, 0f );
                }
                // Eat mook
                else if ( gunFrame == 12 )
                {
                    EatMook();
                }
                else if ( gunFrame > 15 )
                {
                    usingSpecial = usingPockettedSpecial = false;
                    actuallyUsingSpecial = false;
                    canDuck = true;
                    invulnerable = false;
                    GetComponent<InvulnerabilityFlash>().enabled = true;
                    EnterMonsterFormIdle();
                    fire = wasFire = false;
                }

                if ( currentTentacleState == TentacleState.ReadyToEat )
                {
                    frameRate = 0.07f;
                }
            }
        }

        protected void EatMook()
        {
            // Eat Mook
            ThingMeleeAttack( true, true );
            tentacleLine.enabled = false;
            currentTentacleState = TentacleState.Inactive;
            if ( unitHit == null )
            {
                return;
            }
            // Release unit if still alive
            if ( unitHit.health > 0 )
            {
                unitHit.Unimpale( 3, DamageType.Blade, 0f, 0f, this );
                if ( unitHit is Mook )
                {
                    unitHit.useImpaledFrames = false;
                }
            }
            // Blood explosion if enemy was killed
            else
            {
                float range = 25f;
                float blastForce = 15f;
                EffectsController.CreateExplosionRangePop( X + transform.localScale.x * 3f, Y + 3f, -1f, range * 2 );
                Map.ExplodeUnits( this, 13, DamageType.Explosion, range, range, X + transform.localScale.x * 3f, Y + 3f, blastForce * 40f, blastForce * 15f, playerNum, false,
                    false, true );
                EffectsController.CreateSlimeExplosion( X + transform.localScale.x * 3f, Y + 3f, 15f, 15f, 140f, 0f, 0f, 0f, 0f, 0, 20, 120f, 0f, Vector3.up, BloodColor.Red );
                Map.DisturbWildLife( X, Y, 80f, playerNum );
                Map.DamageDoodads( 20, DamageType.Explosion, X, Y, 0f, 0f, range, playerNum, out _, null );
            }
            unitHit = null;
        }

        protected void StartTentacleWhip()
        {
            currentTentacleState = TentacleState.Extending;
            tentacleExtendTime = 0.02f;
            tentacleRetractTimer = 0f;
            tentacleDirection = new Vector3( transform.localScale.x, 0f, 0f );
            tentacleDirection.Normalize();
            tentacleWhipSprite.gameObject.SetActive( true );
            impaled = false;
            tentacleHitGround = false;
            tentacleHitUnit = false;
            unitHit = null;
        }

        protected void UpdateTentacle()
        {
            DrawTentacle();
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

        protected void TentacleLineHitDetection( float tentacleRange, Vector3 startPoint )
        {
            RaycastHit groundHit = raycastHit;
            bool haveHitGround = false;
            float currentRange = tentacleRange;
            Vector3 endPoint;

            // Hit ground
            if ( Physics.Raycast( startPoint, transform.localScale.x > 0 ? Vector3.right : Vector3.left, out raycastHit, currentRange, fragileGroundLayer ) )
            {
                // If hitting door, ignore hit and just destroy door instead
                if ( raycastHit.collider.gameObject.GetComponent<DoorDoodad>() != null )
                {
                    raycastHit.collider.gameObject.SendMessage( "Open", (int)transform.localScale.x );
                    DamageCollider( raycastHit );
                    currentRange = raycastHit.distance;
                }
                else
                {
                    groundHit = raycastHit;
                    // Shorten the range we check for raycast hits, we don't care about hitting anything past the current terrain.
                    currentRange = raycastHit.distance;
                    haveHitGround = true;
                }
            }

            Unit unit;
            // Check for unit collision
            if ( ( unit = HitClosestUnit( this, playerNum, currentRange, 6, startPoint.x, startPoint.y, (int)transform.localScale.x, startPoint, haveHitGround,
                    groundHit.point ) ) != null )
            {
                tentacleHitUnit = true;
                unitHit = unit;
                endPoint = new Vector3( unit.X, startPoint.y, 0 );
            }
            // Use ground collsion if no unit was hit
            else if ( haveHitGround )
            {
                tentacleHitGround = true;
                this.groundHit = groundHit;
                endPoint = new Vector3( groundHit.point.x, groundHit.point.y, 0 );
            }
            // Nothing hit
            else
            {
                endPoint = new Vector3( startPoint.x + transform.localScale.x * tentacleRange, startPoint.y, 0 );
            }

            HitProjectiles( playerNum, tentacleDamage, DamageType.Knifed, Mathf.Abs( endPoint.x - startPoint.x ), 6f, startPoint.x, startPoint.y, transform.localScale.x * 30, 20,
                (int)transform.localScale.x );
        }

        protected void DamageCollider( RaycastHit hit )
        {
            // Only damage visible objects
            if ( SortOfFollow.IsItSortOfVisible( hit.point, 24, 24f ) )
            {
                Unit unit = hit.collider.GetComponent<Unit>();
                // Damage unit
                if ( unit != null )
                {
                    // Add damage if we're hitting a boss
                    unit.Damage( tentacleDamage + ( unit.health > 30 ? 5 : 0 ), DamageType.Blade, transform.localScale.x, 0, (int)transform.localScale.x, this, hit.point.x,
                        hit.point.y );
                    unit.Knock( DamageType.Blade, transform.localScale.x * 100, 200, false );
                }
                // Damage other
                else
                {
                    hit.collider.SendMessage( "Damage", new DamageObject( tentacleDamage, DamageType.Blade, 0f, 0f, hit.point.x, hit.point.y, this ) );
                }
            }

            Puff puff = EffectsController.CreateEffect( EffectsController.instance.whiteFlashPopSmallPrefab, hit.point.x + transform.localScale.x * 4,
                hit.point.y + UnityEngine.Random.Range( -3, 3 ), 0f, 0f, Vector3.zero, null );
        }

        protected void DrawTentacle()
        {
            if ( currentTentacleState == TentacleState.Extending )
            {
                float max = tentacleRange;
                Vector2 tentaclePosition = new Vector2( 128f - Mathf.Clamp( tentacleExtendTime * 1280f, 0f, max ), 16f );
                float currentRange = 128f - tentaclePosition.x;
                if ( !tentacleHitUnit && !tentacleHitGround )
                {
                    TentacleLineHitDetection( currentRange, transform.position + tentacleOffset );
                }

                if ( tentacleHitUnit )
                {
                    tentacleHitPoint = new Vector3( unitHit.transform.position.x, transform.position.y + tentacleOffset.y, 0 );
                }
                else if ( tentacleHitGround )
                {
                    tentacleHitPoint = new Vector3( groundHit.point.x, transform.position.y + tentacleOffset.y, 0 );
                }
                else
                {
                    tentacleHitPoint = transform.position + tentacleOffset + tentacleDirection.normalized * tentacleRange;
                }
                float num = tentacleHitPoint.x - ( transform.position.x + tentacleOffset.x );
                if ( num > 0f != transform.localScale.x > 0f )
                {
                    num *= -1f;
                }
                num *= Mathf.Sign( tentacleHitPoint.x - ( transform.position.x + tentacleOffset.x ) );
                tentacleWhipSprite.transform.localEulerAngles = new Vector3( 0f, 0f, 0f );
                tentacleWhipSprite.gameObject.SetActive( true );
                tentacleExtendTime += t / 2f;
                tentacleWhipSprite.SetLowerLeftPixel( tentaclePosition );
                tentacleWhipSprite.UpdateUVs();
                if ( tentaclePosition.x <= 0 || tentacleHitUnit || tentacleHitGround )
                {
                    Sound.GetInstance().PlaySoundEffectAt( whipStartSound, 0.6f, transform.position, 1f + pitchShiftAmount, true, false, false, 0f );
                    if ( tentacleHitUnit || tentacleHitGround )
                    {
                        Sound.GetInstance().PlaySoundEffectAt( whipHitSounds, 0.6f, transform.position, 1f + pitchShiftAmount, true, false, false, 0f );
                        Sound.GetInstance().PlaySoundEffectAt( whipHitSounds2, 0.5f, transform.position, 1f + pitchShiftAmount, true, false, false, 0f );
                    }
                    else
                    {
                        Sound.GetInstance().PlaySoundEffectAt( whipMissSounds, 0.7f, transform.position, 1f + pitchShiftAmount, true, false, false, 0f );
                    }

                    currentTentacleState = TentacleState.Attached;
                    tentacleWhipSprite.gameObject.SetActive( false );
                    tentacleLine.enabled = true;
                    tentacleLine.startWidth = 3f;
                    tentacleLine.endWidth = 3f;
                    tentacleLine.widthMultiplier = 1f;
                    tentacleLine.textureMode = LineTextureMode.Stretch;
                    tentacleLine.SetPosition( 0, transform.position + tentacleOffset );
                    tentacleLine.SetPosition( 1, tentacleHitPoint );
                    float magnitude = ( tentacleHitPoint - ( transform.position + tentacleOffset ) ).magnitude;
                    if ( transform.localScale.x < 0f )
                    {
                        tentacleLine.material.SetTextureScale( "_MainTex", new Vector2( magnitude * tentacleMaterialScale, 1f ) );
                        tentacleLine.material.SetTextureOffset( "_MainTex", new Vector2( magnitude * tentacleMaterialOffset, 0f ) );
                    }
                    else if ( transform.localScale.x > 0f )
                    {
                        tentacleLine.material.SetTextureScale( "_MainTex", new Vector2( magnitude * tentacleMaterialScale, -1f ) );
                        tentacleLine.material.SetTextureOffset( "_MainTex", new Vector2( magnitude * tentacleMaterialOffset, 0f ) );
                    }
                }
            }
            else if ( currentTentacleState == TentacleState.Attached )
            {
                tentacleRetractTimer += t;
                // Impale unit if possible or hit unit / ground if not
                if ( !impaled )
                {
                    if ( tentacleHitUnit )
                    {
                        // If unit is heavy, hit enemy but don't impale
                        if ( unitHit.IsHeavy() )
                        {
                            unitHit.Damage( 25, DamageType.Blade, transform.localScale.x * 500f, 200f, (int)transform.localScale.x, this, tentacleHitPoint.x, tentacleHitPoint.y );
                            unitHit = null;
                        }
                        else
                        {
                            // Play impale sound
                            Sound.GetInstance().PlaySoundEffectAt( tentacleImpaleSounds, 0.7f, transform.position, 1f + pitchShiftAmount, true, false, false, 0f );
                            tentacleImpaler.position = tentacleHitPoint;
                            unitHit.Impale( tentacleImpaler, new Vector3( transform.localScale.x, 0f, 0f ), 0, transform.localScale.x, 0, 0, 0 );
                            unitHit.Y = tentacleHitPoint.y - 8f;
                            if ( unitHit is Mook )
                            {
                                unitHit.useImpaledFrames = true;
                                Traverse.Create( unitHit as Mook ).Field( "impaledPosition" )
                                    .SetValue( new Vector3( transform.localScale.x < 0 ? float.MaxValue : float.MinValue, 0, 0 ) );
                            }
                        }
                    }
                    else if ( tentacleHitGround )
                    {
                        DamageCollider( groundHit );
                    }
                    impaled = true;
                }
                tentacleLine.SetPosition( 0, transform.position + tentacleOffset );
                tentacleLine.SetPosition( 1, tentacleHitPoint );
                tentacleLine.startWidth = 3f;
                tentacleLine.endWidth = 3f;
                tentacleLine.widthMultiplier = 1f;
                if ( tentacleRetractTimer > 0.25f )
                {
                    currentTentacleState = TentacleState.Retracting;
                }
            }
            else if ( currentTentacleState == TentacleState.Retracting || currentTentacleState == TentacleState.ReadyToEat )
            {
                // Move tentacleHitPoint towards player
                tentacleHitPoint = Vector3.MoveTowards( tentacleHitPoint, transform.position + tentacleOffset, ( tentacleHitUnit ? 200f : 400f ) * t );
                // Update tentacleImpaler position
                tentacleImpaler.position = tentacleHitPoint;

                tentacleLine.SetPosition( 0, transform.position + tentacleOffset );
                tentacleLine.SetPosition( 1, tentacleHitPoint );
                tentacleLine.startWidth = 3f;
                tentacleLine.endWidth = 3f;
                tentacleLine.widthMultiplier = 1f;

                // If tentacleHitPoint is close to player, move to ready to eat state
                if ( currentTentacleState != TentacleState.ReadyToEat && Tools.FastAbsWithinRange( tentacleHitPoint.x - transform.position.x, 45f ) )
                {
                    currentTentacleState = TentacleState.ReadyToEat;
                }
            }
        }
        #endregion

        #region ThingMelee
        protected override void DeactivateGun()
        {
            if ( !( theThing && ( doingMelee || actuallyUsingSpecial || fire || releasedFire || currentState == ThingState.EnteringMonsterForm ||
                                  currentState == ThingState.Reforming ) ) )
            {
                base.DeactivateGun();
            }
        }

        protected void ThingStartMelee()
        {
            SetGestureAnimation( GestureElement.Gestures.None );
            EnterMonsterForm();
            gunFrame = 0;
            ActivateGun();
        }

        protected void ThingMeleeAttack( bool shouldTryHitTerrain, bool playMissSound )
        {
            bool flag;
            Map.DamageDoodads( 3, DamageType.Blade, X + (float)( Direction * 4 ), Y, 0f, 0f, 14f, playerNum, out flag, null );
            if ( Physics.Raycast( new Vector3( X - 6f * transform.localScale.x, Y + waistHeight, 0f ), new Vector3( transform.localScale.x, 0f, 0f ), out raycastHit, 20f,
                    fragileLayer ) && raycastHit.collider.gameObject.GetComponent<Parachute>() == null )
            {
                raycastHit.collider.gameObject.SendMessage( "Open", (int)transform.localScale.x );
                MapController.Damage_Networked( this, raycastHit.collider.gameObject, 1, DamageType.Crush, transform.localScale.x * 500f, 50f, X, Y );
            }
            List<BroforceObject> temp = new List<BroforceObject>();

            if ( Map.HitUnits( this, playerNum, 1, 1, DamageType.Blade, 12f, 24f, X + transform.localScale.x * 8f, Y + 8f, transform.localScale.x * 100f, 100f, true, true, true,
                    temp ) )
            {
                temp.Clear();
                Map.HitUnits( this, playerNum, 24, 25, DamageType.GibIfDead, 12f, 24f, X + transform.localScale.x * 8f, Y + 8f, transform.localScale.x * 100f, 100f, true, true,
                    true, temp );
                meleeHasHit = true;
            }
            else if ( playMissSound )
            {
            }
            meleeChosenUnit = null;
            if ( shouldTryHitTerrain && ThingHitTerrain( 20, 4, 0, 12f, 15, true ) )
            {
                meleeHasHit = true;
            }
            TriggerBroMeleeEvent();
            SortOfFollow.Shake( 0.5f );
        }

        protected bool ThingHitTerrain( float xdistance, float ydistance, int offset, float yoffset, int meleeDamage, bool playSound )
        {
            // Check straight
            bool hit = Physics.Raycast( new Vector3( X - transform.localScale.x * 4f, Y + yoffset, 0f ), new Vector3( transform.localScale.x, 0f, 0f ), out raycastHit,
                (float)( xdistance + offset ), groundLayer );

            if ( ydistance > 0 )
            {
                // Check down
                if ( !hit )
                {
                    hit = Physics.Raycast( new Vector3( X - transform.localScale.x * 4f, Y + yoffset - ydistance, 0f ), new Vector3( transform.localScale.x, 0f, 0f ),
                        out raycastHit, (float)( xdistance + offset ), groundLayer );
                }

                // Check up
                if ( !hit )
                {
                    hit = Physics.Raycast( new Vector3( X - transform.localScale.x * 4f, Y + yoffset + ydistance, 0f ), new Vector3( transform.localScale.x, 0f, 0f ),
                        out raycastHit, (float)( xdistance + offset ), groundLayer );
                }
            }

            if ( !hit )
            {
                return false;
            }

            Cage component = raycastHit.collider.GetComponent<Cage>();
            if ( component == null && raycastHit.collider.transform.parent != null )
            {
                component = raycastHit.collider.transform.parent.GetComponent<Cage>();
            }
            if ( component != null )
            {
                MapController.Damage_Networked( this, raycastHit.collider.gameObject, component.health, DamageType.Melee, 0f, 40f, raycastHit.point.x, raycastHit.point.y );
                return true;
            }
            MapController.Damage_Networked( this, raycastHit.collider.gameObject, meleeDamage, DamageType.Melee, 0f, 40f, raycastHit.point.x, raycastHit.point.y );
            // Play hitting terrain sound for the thing
            if ( playSound )
            {
                sound.PlaySoundEffectAt( soundHolder.meleeHitTerrainSound, 0.35f, transform.position, 1f, true, false, false, 0f );
            }
            EffectsController.CreateProjectilePopWhiteEffect( raycastHit.point.x, raycastHit.point.y );
            return true;
        }

        protected void ThingAnimateMelee()
        {
            if ( currentState == ThingState.EnteringMonsterForm )
            {
                frameRate = 0.06f;
                AnimateBecomingMonster();
                if ( currentState == ThingState.MonsterForm )
                {
                    gunFrame = 0;
                }
            }
            else
            {
                if ( gunFrame < 2 )
                {
                    gunFrame = 2;
                }
                frameRate = 0.07f;
                sprite.SetLowerLeftPixel( 0f, 32f );
                gunSprite.SetLowerLeftPixel( gunFrame * 64f, 320f );
                if ( gunFrame == 3 && !playedAxeSound )
                {
                    sound.PlaySoundEffectAt( biteSound, 0.45f, transform.position, 1f, true, false, false, 0f );
                    playedAxeSound = true;
                }
                else if ( gunFrame == 6 )
                {
                    ThingMeleeAttack( true, true );
                }
                else if ( gunFrame > 6 && gunFrame <= 7 && !meleeHasHit )
                {
                    ThingMeleeAttack( false, false );
                }
                if ( gunFrame > 9 )
                {
                    gunFrame = 0;
                    CancelMelee();
                    if ( meleeBufferedPress )
                    {
                        meleeBufferedPress = false;
                        StartCustomMelee();
                    }
                }
            }
            ++gunFrame;
        }

        protected void ThingRunMeleeMovement()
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
                // Stand still during transformation
                if ( currentState == ThingState.EnteringMonsterForm )
                {
                    xI = 0f;
                    yI = 0f;
                }
                else if ( gunFrame <= 1 )
                {
                    xI = speed * 0.1f * transform.localScale.x;
                    yI = 0f;
                }
                else if ( gunFrame <= 5 )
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
                        xI = speed * 0.6f * transform.localScale.x + ( meleeChosenUnit.X - X ) * 2f;
                    }
                }
                else if ( gunFrame <= 9 )
                {
                    if ( !isInQuicksand )
                    {
                        xI = speed * 0.2f * transform.localScale.x;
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

        protected void ThingCancelMelee()
        {
            if ( doingMelee )
            {
                jumpTime = -1f;
                gunSprite.meshRender.material = thingGunMaterial;
                gunSprite.RecalcTexture();
                EnterMonsterFormIdle();
            }
        }
        #endregion
    }
}
