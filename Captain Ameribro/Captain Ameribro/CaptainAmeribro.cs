using System;
using System.Collections.Generic;
using BroMakerLib;
using BroMakerLib.CustomObjects.Bros;
using BroMakerLib.CustomObjects.Projectiles;
using UnityEngine;

namespace Captain_Ameribro
{
    [HeroPreset( "Captain Ameribro", HeroType.Nebro )]
    internal class CaptainAmeribro : SwordHero
    {
        // Sprite variables
        public Material materialNormal, materialNormalShield, materialNormalNoShield, materialArmless;
        public Material gunMaterialNormal, gunMaterialNoShield;

        // Audio variables
        public AudioClip shieldChargeShing;
        public AudioClip[] shieldMeleeSwing;
        public AudioClip[] shieldMeleeHit;
        public AudioClip[] shieldMeleeTerrain;
        public AudioClip airDashSound;
        public AudioClip[] effortSounds;
        public AudioClip[] ricochetSounds;
        public AudioClip[] pistolSounds;
        public int currentMeleeSound = 0;
        public float sliceVolume = 0.7f;
        public float wallHitVolume = 0.6f;

        // Special variables
        protected Shield shield;
        public const float shieldSpeed = 400f;
        protected bool grabbingShield;
        protected int grabbingFrame;
        protected int specialFrame = 0;
        protected float specialFrameRate = 0.0334f;
        protected float specialFrameCounter = 0f;
        protected bool animateSpecial = false;
        protected float specialAttackDashCounter;
        protected bool isHoldingSpecial = false;
        protected float maxSpecialCharge = 1f;
        public float currentSpecialCharge = 0f;
        public bool playedShingNoise = false;
        public bool finishedStartup = false;
        public bool caughtShieldFromPrevious = false;

        // Default attack variables
        protected int punchingIndex = 0;
        protected const int normalAttackDamage = 7;
        protected bool heldGunFrame = false;
        private Vector2 hangCell;
        private bool resetHangArm;
        private Vector3 hangGunPosition;

        // Melee variables
        protected const int meleeAttackDamage = 8;
        public float specialAttackDashTime = 0f;
        protected float airdashFadeCounter;
        public float airdashFadeRate = 0.1f;
        protected bool usingShieldMelee = false;
        protected Projectile pistolBullet;
        protected float airDashCooldown = 0f;
        protected bool alreadySpawnedBullet = false;
        protected bool chargedAirDash = false;

        // Misc Variables
        protected List<Unit> currentlyHitting;
        protected const int defaultSpeed = 130;

        protected InvulnerabilityFlash invulnerabilityFlash;

        #region General
        protected override void Awake()
        {
            useCustomMelee = true;
            shield = CustomProjectile.CreatePrefab<Shield>( new List<Type> { typeof( SphereCollider ) } );

            pistolBullet = ( HeroController.GetHeroPrefab( HeroType.DoubleBroSeven ) as DoubleBroSeven ).projectile;

            base.Awake();
        }

        public override void PreloadAssets()
        {
            PreloadSprites( DirectoryPath, new List<string> { "captainAmeribroArmless.png", "captainAmeribroGunNoShield.png", "captainAmeribroMainNoShield.png" } );
            PreloadSprites( ProjectilePath, new List<string> { "Shield.png" } );
            PreloadSounds( SoundPath, new List<string>
            {
                "grunt1.wav", "grunt2.wav", "grunt3.wav", "grunt4.wav", "grunt5.wav", "melee1part1.wav", "melee1part2.wav", "melee3part1.wav", "melee3part2.wav",
                "meleeterrainhit1.wav", "meleeterrainhit2.wav", "pistol1.wav", "pistol2.wav", "pistol3.wav", "pistol4.wav", "ricochet1.wav", "ricochet2.wav", "ricochet3.wav",
                "ricochet4.wav", "ShieldShing.wav", "special1.wav", "special2.wav", "special3.wav", "swish.wav"
            } );
        }

        public override void BeforePrefabSetup()
        {
            SoundHolderVoiceType = SoundHolderVoiceTypes.MaleDeep;
        }

        public override void AfterPrefabSetup()
        {
            shieldChargeShing = ResourcesController.GetAudioClip( SoundPath, "ShieldShing.wav" );

            shieldMeleeSwing = new AudioClip[2];
            shieldMeleeSwing[0] = ResourcesController.GetAudioClip( SoundPath, "melee1part1.wav" );
            shieldMeleeSwing[1] = ResourcesController.GetAudioClip( SoundPath, "melee3part1.wav" );

            shieldMeleeHit = new AudioClip[2];
            shieldMeleeHit[0] = ResourcesController.GetAudioClip( SoundPath, "melee1part2.wav" );
            shieldMeleeHit[1] = ResourcesController.GetAudioClip( SoundPath, "melee3part2.wav" );

            shieldMeleeTerrain = new AudioClip[2];
            shieldMeleeTerrain[0] = ResourcesController.GetAudioClip( SoundPath, "meleeterrainhit1.wav" );
            shieldMeleeTerrain[1] = ResourcesController.GetAudioClip( SoundPath, "meleeterrainhit2.wav" );

            airDashSound = ResourcesController.GetAudioClip( SoundPath, "swish.wav" );

            effortSounds = new AudioClip[5];
            effortSounds[0] = ResourcesController.GetAudioClip( SoundPath, "grunt1.wav" );
            effortSounds[1] = ResourcesController.GetAudioClip( SoundPath, "grunt2.wav" );
            effortSounds[2] = ResourcesController.GetAudioClip( SoundPath, "grunt3.wav" );
            effortSounds[3] = ResourcesController.GetAudioClip( SoundPath, "grunt4.wav" );
            effortSounds[4] = ResourcesController.GetAudioClip( SoundPath, "grunt5.wav" );

            ricochetSounds = new AudioClip[4];
            ricochetSounds[0] = ResourcesController.GetAudioClip( SoundPath, "ricochet1.wav" );
            ricochetSounds[1] = ResourcesController.GetAudioClip( SoundPath, "ricochet2.wav" );
            ricochetSounds[2] = ResourcesController.GetAudioClip( SoundPath, "ricochet3.wav" );
            ricochetSounds[3] = ResourcesController.GetAudioClip( SoundPath, "ricochet4.wav" );

            pistolSounds = new AudioClip[4];
            pistolSounds[0] = ResourcesController.GetAudioClip( SoundPath, "pistol1.wav" );
            pistolSounds[1] = ResourcesController.GetAudioClip( SoundPath, "pistol2.wav" );
            pistolSounds[2] = ResourcesController.GetAudioClip( SoundPath, "pistol3.wav" );
            pistolSounds[3] = ResourcesController.GetAudioClip( SoundPath, "pistol4.wav" );
        }

        public override void RegisterCustomTriggers()
        {
            RocketLib.CustomTriggers.CustomTriggerManager.RegisterCustomTrigger( typeof( CaptainAmeribroAction ), typeof( CaptainAmeribroActionInfo ),
                "Captain Ameribro - Spawn Shield", "Custom Bros" );
        }

        protected override void Start()
        {
            base.Start();

            materialNormal = material;

            materialNormalShield = materialNormal;
            materialNormalNoShield = ResourcesController.GetMaterial( DirectoryPath, "captainAmeribroMainNoShield.png" );

            materialArmless = ResourcesController.GetMaterial( DirectoryPath, "captainAmeribroArmless.png" );

            gunMaterialNormal = gunMaterial;
            gunMaterialNoShield = ResourcesController.GetMaterial( DirectoryPath, "captainAmeribroGunNoShield.png" );

            RegisterTintMaterial( materialNormalShield );
            RegisterTintMaterial( materialNormalNoShield );
            RegisterTintMaterial( materialArmless );
            RegisterTintMaterial( gunMaterialNormal );
            RegisterTintMaterial( gunMaterialNoShield );

            finishedStartup = true;

            if ( caughtShieldFromPrevious )
            {
                caughtShieldFromPrevious = false;
                ++SpecialAmmo;
            }

            // Check if we've picked up a custom trigger shield this level that is overriding our special ammo count
            if ( RocketLib.CustomTriggers.CustomTriggerStateManager.Get<bool>( "Captain Ameribro Grant Shield" ) && SpecialAmmo == 0 )
            {
                SpecialAmmo = 1;
            }

            // Check if spawning with no special ammo
            if ( SpecialAmmo == 0 )
            {
                SwitchToNoShieldMats();
            }
        }

        protected override void Update()
        {
            base.Update();
            if ( acceptedDeath || IsFrozen )
            {
                return;
            }

            if ( isHoldingSpecial )
            {
                currentSpecialCharge += t;
            }

            // Keep track of special frames
            specialCounter += t;
            if ( specialCounter > specialFrameRate )
            {
                if ( animateSpecial )
                {
                    AnimateSpecial();
                }
                specialCounter -= specialFrameRate;
                ++specialFrame;
            }

            // Reflect projectiles if using melee
            if ( doingMelee && usingShieldMelee && frame > 0 )
            {
                if ( Map.DeflectProjectiles( this, playerNum, 16f, X + Mathf.Sign( transform.localScale.x ) * 6f, Y + 6f, transform.localScale.x * 300, true ) )
                {
                    Sound.GetInstance().PlaySoundEffectAt( ricochetSounds, 0.6f, transform.position, 1f, true, false, false, 0f );
                }
            }

            // Reflect projectiles if airdashing
            if ( airdashTime > 0 )
            {
                if ( chargedAirDash )
                {
                    if ( Map.DeflectProjectiles( this, playerNum, 16f, X + Mathf.Sign( transform.localScale.x ) * 6f, Y + 6f, transform.localScale.x * 300, true ) )
                    {
                        Sound.GetInstance().PlaySoundEffectAt( ricochetSounds, 0.6f, transform.position, 1f, true, false, false, 0f );
                    }
                }
                else if ( airdashTime < 0.27 )
                {
                    if ( Map.DeflectProjectiles( this, playerNum, 16f, X + Mathf.Sign( transform.localScale.x ) * 6f, Y + 6f, transform.localScale.x * 300, true ) )
                    {
                        Sound.GetInstance().PlaySoundEffectAt( ricochetSounds, 0.6f, transform.position, 1f, true, false, false, 0f );
                    }
                }
            }

            if ( airDashCooldown > 0 )
            {
                airDashCooldown -= t;
            }
        }

        protected override void OnDeath()
        {
            base.OnDeath();
            DropThrownShields();
            gunFrame = 0;
            currentSpecialCharge = 0f;
            animateSpecial = usingSpecial = isHoldingSpecial = doingMelee = usingShieldMelee = false;
        }

        protected void DropThrownShields()
        {
            foreach ( Shield thrown in FindObjectsOfType<Shield>() )
            {
                if ( thrown.throwingPlayer == this && !thrown.dropping )
                {
                    thrown.StartDropping();
                }
            }
        }

        protected override void OnRevived()
        {
            base.OnRevived();
            int returned = 0;
            foreach ( Shield thrown in FindObjectsOfType<Shield>() )
            {
                if ( thrown.throwingPlayer == this )
                {
                    thrown.ReturnShieldSilent();
                    ++returned;
                }
            }
            SpecialAmmo = Mathf.Max( 1, _specialAmmo + returned );
        }

        protected override void ChangeFrame()
        {
            // Cancel holding special if doing any animation that won't work for the armless sprite
            if ( animateSpecial && ( chimneyFlip || wallClimbing || WallDrag || actionState == ActionState.Dead || inseminatorUnit != null ||
                                     ( impaledByTransform != null && useImpaledFrames ) || attachedToZipline != null ) )
            {
                CancelSpecial();
            }
            base.ChangeFrame();
            if ( doingMelee && !usingShieldMelee )
            {
                frameRate = 0.05f;
            }
        }

        protected override void AnimateInseminationFrames()
        {
            int num = 24 + CalculateInseminationFrame();
            sprite.SetLowerLeftPixel( (float)( num * spritePixelWidth ), (float)( spritePixelHeight * 8 ) );
        }

        protected override void CheckFacingDirection()
        {
            if ( !chimneyFlip && holdStillTime <= 0f && airdashTime <= 0 )
            {
                if ( usingSpecial && !turnAroundWhhileUsingSpecials && pressSpecialFacingDirection != 0 )
                {
                    transform.localScale = new Vector3( (float)pressSpecialFacingDirection, yScale, 1f );
                }
                else if ( xI < 0f || ( left && health > 0 ) )
                {
                    transform.localScale = new Vector3( -1f, yScale, 1f );
                }
                else if ( xI > 0f || ( right && health > 0 ) )
                {
                    transform.localScale = new Vector3( 1f, yScale, 1f );
                }
            }
        }
        #endregion

        #region Primary
        protected override void SetGunSprite( int spriteFrame, int spriteRow )
        {
            if ( !animateSpecial )
            {
                if ( actionState == ActionState.ClimbingLadder && hangingOneArmed )
                {
                    gunSprite.SetLowerLeftPixel( (float)( gunSpritePixelWidth * ( 11 + spriteFrame ) ), (float)( gunSpritePixelHeight * ( 1 + spriteRow ) ) );
                }
                else if ( attachedToZipline != null && actionState == ActionState.Jumping )
                {
                    gunSprite.SetLowerLeftPixel( (float)( gunSpritePixelWidth * 11 ), (float)( gunSpritePixelHeight * 2 ) );
                }
                else
                {
                    base.SetGunSprite( spriteFrame, spriteRow );
                }
            }
        }

        public override void PlaySliceSound()
        {
            if ( sound == null )
            {
                sound = Sound.GetInstance();
            }
            if ( sound != null )
            {
                sound.PlaySoundEffectAt( soundHolder.special2Sounds, sliceVolume, transform.position, 1f, true, false, false, 0f );
            }
        }

        public override void PlayWallSound()
        {
            if ( sound == null )
            {
                sound = Sound.GetInstance();
            }
            if ( sound != null )
            {
                sound.PlaySoundEffectAt( shieldMeleeTerrain, wallHitVolume, transform.position, 1f, true, false, false, 0f );
            }
        }

        protected override void UseFire()
        {
            if ( !animateSpecial && airdashTime <= 0 )
            {
                base.UseFire();
                fireDelay = 0.25f;
            }
        }

        protected override void FireWeapon( float x, float y, float xSpeed, float ySpeed )
        {
            if ( attachedToZipline != null )
            {
                if ( transform.localScale.x > 0f )
                {
                    AirDashRight();
                }
                else
                {
                    AirDashLeft();
                }
                if ( attachedToZipline == null )
                {
                    return;
                }
            }
            Map.HurtWildLife( x + transform.localScale.x * 13f, y + 5f, 12f );
            gunFrame = 1;
            punchingIndex++;
            gunCounter = 0f;
            SetGunFrame();
            RedrawHangFrame();
            if ( !hasBeenCoverInAcid && !WallDrag && gunSprite.gameObject.activeSelf )
            {
                GetComponent<Renderer>().material = materialArmless;
            }
            currentlyHitting = new List<Unit>();
            float num = transform.localScale.x * 12f;
            ConstrainToFragileBarriers( ref num, 16f );
            if ( Physics.Raycast( new Vector3( x - Mathf.Sign( transform.localScale.x ) * 12f, y + 5.5f, 0f ), new Vector3( transform.localScale.x, 0f, 0f ), out raycastHit, 18f,
                    groundLayer | ( 1 << LayerMask.NameToLayer( "FLUI" ) ) ) || Physics.Raycast( new Vector3( x - Mathf.Sign( transform.localScale.x ) * 12f, y + 10.5f, 0f ),
                    new Vector3( transform.localScale.x, 0f, 0f ), out raycastHit, 19f, groundLayer | ( 1 << LayerMask.NameToLayer( "FLUI" ) ) ) )
            {
                MakeEffects( raycastHit.point.x + transform.localScale.x * 4f, raycastHit.point.y );
                MapController.Damage_Local( this, raycastHit.collider.gameObject, normalAttackDamage, DamageType.Bullet, xI + transform.localScale.x * 200f, 0f, x, y );
                hasHitWithWall = true;
                if ( Map.HitUnits( this, playerNum, normalAttackDamage, DamageType.Melee, 12f, x, y, transform.localScale.x * 250, 100f, false, true, false, alreadyHit, false,
                        false ) )
                {
                    hasHitWithSlice = true;
                }
                else
                {
                    hasHitWithSlice = false;
                }
                Map.DisturbWildLife( x, y, 80f, playerNum );
            }
            else
            {
                hasHitWithWall = false;
                if ( Map.HitUnits( this, playerNum, normalAttackDamage, DamageType.Melee, 10, x + transform.localScale.x * 0, y, transform.localScale.x * 250, 100f, false, true,
                        false, alreadyHit, false, false ) )
                {
                    hasHitWithSlice = true;
                }
                else
                {
                    hasHitWithSlice = false;
                }
            }
        }

        protected void NormalAttackDamage( float x, float y, float xSpeed, float ySpeed )
        {
            float num = transform.localScale.x * 12f;
            ConstrainToFragileBarriers( ref num, 16f );
            if ( Physics.Raycast( new Vector3( x - Mathf.Sign( transform.localScale.x ) * 12f, y + 5.5f, 0f ), new Vector3( transform.localScale.x, 0f, 0f ), out raycastHit, 18f,
                    groundLayer | ( 1 << LayerMask.NameToLayer( "FLUI" ) ) ) || Physics.Raycast( new Vector3( x - Mathf.Sign( transform.localScale.x ) * 12f, y + 10.5f, 0f ),
                    new Vector3( transform.localScale.x, 0f, 0f ), out raycastHit, 19f, groundLayer | ( 1 << LayerMask.NameToLayer( "FLUI" ) ) ) )
            {
            }
            else
            {
                hasHitWithWall = false;
                if ( Map.HitUnits( this, playerNum, normalAttackDamage, DamageType.Melee, 10, x + transform.localScale.x * 0, y, transform.localScale.x * 250, 100f, false, true,
                        false, alreadyHit, false, false ) )
                {
                    hasHitWithSlice = true;
                }
                else
                {
                    hasHitWithSlice = false;
                }
            }
        }

        protected override void RunGun()
        {
            if ( IsFrozen )
            {
                return;
            }
            if ( specialAttackDashTime > 0f )
            {
                gunFrame = 11;
                SetGunFrame();
            }
            else if ( !WallDrag && !animateSpecial )
            {
                if ( gunFrame > 0 )
                {
                    if ( !hasBeenCoverInAcid )
                    {
                        GetComponent<Renderer>().material = materialArmless;
                    }
                    gunCounter += t;
                    if ( gunCounter > 0.05f )
                    {
                        gunCounter -= 0.05f;
                        gunFrame++;
                        if ( gunFrame > 4 && !heldGunFrame )
                        {
                            NormalAttackDamage( X + transform.localScale.x * 10f, Y + 6.5f, transform.localScale.x * 400f, (float)UnityEngine.Random.Range( -20, 20 ) );
                            if ( hasHitWithSlice )
                            {
                                PlaySliceSound();
                                hasHitWithSlice = false;
                            }
                            else if ( hasHitWithWall )
                            {
                                PlayWallSound();
                                hasHitWithWall = false;
                            }
                            gunFrame = 4;
                            heldGunFrame = true;
                        }
                        if ( gunFrame >= 6 && heldGunFrame )
                        {
                            gunFrame = 0;
                        }
                        if ( gunFrame == 0 && punchingIndex % 2 == 1 )
                        {
                            gunSprite.SetLowerLeftPixel( (float)( 32 * gunFrame ), 32f );
                        }
                        else
                        {
                            SetGunFrame();
                        }
                        if ( gunFrame == 0 )
                        {
                            RedrawHangFrame();
                        }
                        if ( gunFrame == 2 )
                        {
                            if ( hasHitWithSlice )
                            {
                                PlaySliceSound();
                                hasHitWithSlice = false;
                            }
                            else if ( hasHitWithWall )
                            {
                                PlayWallSound();
                                hasHitWithWall = false;
                            }
                        }
                    }
                }
            }
            if ( !animateSpecial && ( !gunSprite.gameObject.activeSelf || gunFrame == 0 ) && !hasBeenCoverInAcid )
            {
                GetComponent<Renderer>().material = materialNormal;
                if ( gunFrame == 0 )
                {
                    heldGunFrame = false;
                }
            }
        }

        protected void SetGunFrame()
        {
            if ( !ducking )
            {
                int num = punchingIndex % 2;
                if ( num != 0 )
                {
                    if ( num == 1 )
                    {
                        gunSprite.SetLowerLeftPixel( (float)( 32 * ( 5 + gunFrame ) ), 32f );
                    }
                }
                else
                {
                    gunSprite.SetLowerLeftPixel( (float)( 32 * gunFrame ), 32f );
                }
            }
            else
            {
                int num2 = punchingIndex % 2;
                if ( num2 != 0 )
                {
                    if ( num2 == 1 )
                    {
                        gunSprite.SetLowerLeftPixel( (float)( 32 * ( 15 + gunFrame ) ), 32f );
                    }
                }
                else
                {
                    gunSprite.SetLowerLeftPixel( (float)( 32 * ( 10 + gunFrame ) ), 32f );
                }
            }
        }

        protected override void PressHighFiveMelee( bool forceHighFive = false )
        {
            if ( right && CanAirDash( DirectionEnum.Right ) && _specialAmmo > 0 )
            {
                if ( !wasHighFive )
                {
                    Airdash( true );
                }
            }
            else if ( left && CanAirDash( DirectionEnum.Left ) && _specialAmmo > 0 )
            {
                if ( !wasHighFive )
                {
                    Airdash( true );
                }
            }
            else if ( airdashTime <= 0f )
            {
                base.PressHighFiveMelee( forceHighFive );
            }
        }
        #endregion

        #region Melee
        // Performs melee attack
        protected void MeleeAttack( bool shouldTryHitTerrain, bool playMissSound )
        {
            bool flag;
            Map.DamageDoodads( meleeAttackDamage - 2, DamageType.Knock, X + (float)( Direction * 4 ), Y, 0f, 0f, 6f, playerNum, out flag, null );
            KickDoors( 24f );
            if ( Map.HitClosestUnit( this, playerNum, meleeAttackDamage, DamageType.Knock, 14f, 24f, X + transform.localScale.x * 8f, Y + 8f, transform.localScale.x * 300f, 600f,
                    true, false, IsMine, false, true ) )
            {
                sound.PlaySoundEffectAt( shieldMeleeHit[currentMeleeSound], 0.5f, transform.position, 1f, true, false, false, 0f );
                meleeHasHit = true;
            }
            else if ( playMissSound )
            {
                //this.sound.PlaySoundEffectAt(this.soundHolder.missSounds, 0.3f, base.transform.position, 1f, true, false, false, 0f);
            }
            meleeChosenUnit = null;
            if ( shouldTryHitTerrain && TryMeleeTerrain( 0, meleeAttackDamage - 2 ) )
            {
                meleeHasHit = true;
                sound.PlaySoundEffectAt( shieldMeleeTerrain, 0.5f, transform.position, 1f, true, false, false, 0f );
            }
            TriggerBroMeleeEvent();
        }

        // Sets up melee attack
        protected override void StartCustomMelee()
        {
            if ( animateSpecial )
            {
                return;
            }
            if ( CanStartNewMelee() )
            {
                usingShieldMelee = _specialAmmo > 0;
                alreadySpawnedBullet = false;
                if ( !( nearbyMook != null && nearbyMook.CanBeThrown() ) && usingShieldMelee )
                {
                    currentMeleeSound = UnityEngine.Random.Range( 0, shieldMeleeSwing.Length );
                    sound.PlaySoundEffectAt( shieldMeleeSwing[currentMeleeSound], 0.6f, transform.position, 1f, true, false, false, 0f );
                }
                frame = 1;
                counter = -0.05f;

                AnimateMelee();
            }
            else if ( CanStartMeleeFollowUp() )
            {
                meleeFollowUp = true;
                alreadySpawnedBullet = false;
            }
            if ( !jumpingMelee && usingShieldMelee )
            {
                dashingMelee = true;
                xI = (float)Direction * speed;
            }
            StartMeleeCommon();
        }

        // Calls MeleeAttack
        protected override void AnimateCustomMelee()
        {
            AnimateMeleeCommon();
            // Shield bash
            if ( usingShieldMelee )
            {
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
            // Fire gun
            else
            {
                int num = 25 + Mathf.Clamp( frame, 0, 6 );
                int num2 = 1;
                sprite.SetLowerLeftPixel( (float)( num * spritePixelWidth ), (float)( num2 * spritePixelHeight ) );
                if ( frame == 3 && !alreadySpawnedBullet )
                {
                    sound.PlaySoundEffectAt( pistolSounds, 0.5f, transform.position, 1f, true, false, false, 0f );
                    Projectile bullet = ProjectileController.SpawnProjectileLocally( pistolBullet, this, X + transform.localScale.x * 12, Y + 13.5f, transform.localScale.x * 250,
                        0, playerNum );
                    EffectsController.CreateMuzzleFlashEffect( X + transform.localScale.x * 14, Y + 13.5f, -25f, transform.localScale.x * 100, 0, transform );
                    alreadySpawnedBullet = true;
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
            if ( !useNewKnifingFrames )
            {
                if ( Y > groundHeight + 1f )
                {
                    ApplyFallingGravity();
                }
            }
            else if ( jumpingMelee )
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
                        if ( !isInQuicksand && usingShieldMelee )
                        {
                            xI = speed * 1f * transform.localScale.x;
                        }
                        yI = 0f;
                    }
                    else if ( !isInQuicksand && usingShieldMelee )
                    {
                        xI = speed * 0.5f * transform.localScale.x + ( meleeChosenUnit.X - X ) * 6f;
                    }
                }
                else if ( frame <= 5 )
                {
                    if ( !isInQuicksand && usingShieldMelee )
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
        #endregion

        #region Special
        protected override void AnimateWallAnticipation()
        {
            // Cancel holding special if we are about to grab a wall
            if ( animateSpecial )
            {
                CancelSpecial();
            }
            base.AnimateWallAnticipation();
        }

        public override int SpecialAmmo
        {
            get => base.SpecialAmmo;
            set
            {
                // Handle changes in special ammo amount by updating shield visuals
                if ( _specialAmmo != value )
                {
                    if ( value > 0 )
                    {
                        SwitchToWithShieldMats();
                    }
                    else
                    {
                        SwitchToNoShieldMats();
                    }
                }

                base.SpecialAmmo = value;
            }
        }

        protected override void UseSpecial()
        {
            if ( SpecialAmmo > 0 && !isHoldingSpecial )
            {
                if ( currentSpecialCharge > maxSpecialCharge )
                {
                    currentSpecialCharge = maxSpecialCharge;
                }

                SpecialAmmo = _specialAmmo - 1;

                float chargedShieldSpeed = shieldSpeed + Shield.ChargeSpeedScalar * currentSpecialCharge;

                Shield thrownShield;
                if ( Physics.Raycast( transform.position, Vector3.up, out raycastHit, 22, groundLayer ) )
                {
                    thrownShield = ProjectileController.SpawnProjectileLocally( shield, this, X + transform.localScale.x * 6f, Y + 10f, transform.localScale.x * chargedShieldSpeed,
                        0f, false, playerNum, false, false, 0f ) as Shield;
                }
                else
                {
                    thrownShield = ProjectileController.SpawnProjectileLocally( shield, this, X + transform.localScale.x * 6f, Y + 15f, transform.localScale.x * chargedShieldSpeed,
                        0f, false, playerNum, false, false, 0f ) as Shield;
                }

                thrownShield.Setup( this, currentSpecialCharge );

                currentSpecialCharge = 0;
            }
            else
            {
                base.UseSpecial();
            }
        }

        protected void SwitchToNoShieldMats()
        {
            if ( !hasBeenCoverInAcid && finishedStartup )
            {
                materialNormal = materialNormalNoShield;
                gunSprite.meshRender.material = gunMaterialNoShield;
            }
        }

        protected void SwitchToWithShieldMats()
        {
            if ( !hasBeenCoverInAcid && finishedStartup )
            {
                materialNormal = materialNormalShield;
                gunSprite.meshRender.material = gunMaterialNormal;

                if ( !animateSpecial )
                {
                    GetComponent<Renderer>().material = materialNormalShield;
                }
            }
        }

        protected override void RemoveAcidRPC()
        {
            base.RemoveAcidRPC();
            if ( _specialAmmo > 0 )
            {
                SwitchToWithShieldMats();
            }
            else
            {
                SwitchToNoShieldMats();
            }
        }

        public void ReturnShield( Shield shield )
        {
            if ( hasBeenCoverInAcid )
            {
                SpecialAmmo = _specialAmmo + 1;
                return;
            }
            if ( doingMelee )
            {
                doingMelee = false;
                jumpingMelee = false;
                dashingMelee = false;
                standingMelee = false;
                meleeFollowUp = false;
                meleeChosenUnit = null;
                counter = 0f;
                hasPlayedMissSound = false;
                if ( actionState != ActionState.ClimbingLadder )
                {
                    if ( Y > groundHeight )
                    {
                        actionState = ActionState.Jumping;
                    }
                    else if ( left || right )
                    {
                        actionState = ActionState.Running;
                    }
                    else
                    {
                        SetActionstateToIdle();
                    }
                }
            }
            if ( !( usingSpecial || animateSpecial ) )
            {
                usingSpecial = true;
                grabbingFrame = 0;
                grabbingShield = true;
                ChangeFrame();
            }
            SpecialAmmo = _specialAmmo + 1;
        }

        // Make shield drop if character is destroyed
        protected override void OnDestroy()
        {
            DropThrownShields();
            base.OnDestroy();
        }

        protected override void PressSpecial()
        {
            // Don't start holding special unless we actually have a shield to prevent shield from charging
            if ( SpecialAmmo > 0 && !( usingSpecial || animateSpecial || wallClimbing || wallDrag || attachedToZipline != null || IsGesturing() || frontSomersaulting ) )
            {
                if ( !hasBeenCoverInAcid && !doingMelee )
                {
                    speed = 80;
                    isHoldingSpecial = true;
                    specialFrame = 0;
                    specialFrameRate = 0.05f;
                    specialCounter = specialFrameRate;
                    animateSpecial = true;
                    gunFrame = 0;
                    playedShingNoise = false;
                    frame = 0;
                    pressSpecialFacingDirection = (int)transform.localScale.x;
                    RedrawHangFrame();
                }
            }
        }

        protected override void ReleaseSpecial()
        {
            isHoldingSpecial = false;
            base.ReleaseSpecial();
        }

        protected override void CheckInput()
        {
            base.CheckInput();
            // The game clears the button in a stun, a freeze, acid, a melee or a scripted move, so its release never arrives
            if ( isHoldingSpecial && !special && !hasBeenCoverInAcid && !IsLockedInMelee() )
            {
                ReleaseSpecial();
            }
        }

        protected void CancelSpecial()
        {
            isHoldingSpecial = false;
            speed = defaultSpeed;
            animateSpecial = false;
            currentSpecialCharge = 0f;
            gunFrame = 0;
            if ( !hasBeenCoverInAcid )
            {
                GetComponent<Renderer>().material = materialNormal;
            }
        }

        public override void AttachToZipline( ZipLine zipLine )
        {
            if ( animateSpecial )
            {
                CancelSpecial();
            }
            resetHangArm = false;
            base.AttachToZipline( zipLine );
        }

        protected override void StartHanging()
        {
            if ( actionState != ActionState.Hanging )
            {
                resetHangArm = false;
            }
            base.StartHanging();
        }

        protected override void AnimateZipline()
        {
            base.AnimateZipline();
            if ( gunFrame > 0 )
            {
                AnimateHangPunch();
            }
            else
            {
                SetGunSprite( 0, 0 );
                ResetHangArm();
            }
            hangCell = sprite.lowerLeftPixel;
        }

        protected override void AnimateHanging()
        {
            // The Hanging branch of ChangeFrame never runs AnimateSpecial, so a shield catch ends here without its animation
            if ( grabbingShield )
            {
                grabbingShield = false;
                usingSpecial = false;
            }
            if ( ( gunFrame > 0 || animateSpecial ) && !chimneyFlip )
            {
                frameRate = 0.0667f;
                SetSpriteOffset( 0f, 0f );
                AnimateHangPunch();
            }
            else
            {
                base.AnimateHanging();
                if ( !chimneyFlip && ResetHangArm() )
                {
                    SetGunSprite( 0, 1 );
                }
            }
            hangCell = sprite.lowerLeftPixel;
        }

        protected void AnimateHangPunch()
        {
            if ( !resetHangArm )
            {
                resetHangArm = true;
                hangGunPosition = gunSprite.transform.localPosition;
            }
            AnimateActualJumpingFrames();
        }

        protected bool ResetHangArm()
        {
            if ( !resetHangArm )
            {
                return false;
            }
            resetHangArm = false;
            gunSprite.transform.localPosition = hangGunPosition;
            return true;
        }

        protected void RedrawHangFrame()
        {
            if ( sprite.lowerLeftPixel != hangCell )
            {
                return;
            }
            if ( attachedToZipline != null )
            {
                if ( gunFrame > 0 )
                {
                    AnimateHangPunch();
                }
                else
                {
                    // Base AnimateZipline makes sparks on every call while sliding
                    if ( !slidingOnZipline && ( ( left && ( attachedToZipline.Direction.x > 0f || attachedToZipline.IsHorizontalZipline ) ) ||
                                                ( right && ( attachedToZipline.Direction.x < 0f || attachedToZipline.IsHorizontalZipline ) ) ) && !fire )
                    {
                        DeactivateGun();
                        sprite.SetLowerLeftPixel( (float)( ( 11 + frame % 12 ) * spritePixelWidth ), (float)( spritePixelHeight * 4 ) );
                    }
                    else
                    {
                        ActivateGun();
                        sprite.SetLowerLeftPixel( (float)( ( 23 + Mathf.Clamp( frame, 0, 5 ) ) * spritePixelWidth ), (float)( spritePixelHeight * 4 ) );
                    }
                    SetGunSprite( 0, 0 );
                    ResetHangArm();
                }
                hangCell = sprite.lowerLeftPixel;
            }
            else if ( actionState == ActionState.Hanging )
            {
                AnimateHanging();
            }
        }

        public override void SetGestureAnimation( GestureElement.Gestures gesture )
        {
            if ( !doingMelee && animateSpecial && gesture != GestureElement.Gestures.None )
            {
                CancelSpecial();
            }
            base.SetGestureAnimation( gesture );
        }

        protected override void AnimateSpecial()
        {
            if ( grabbingShield )
            {
                SetSpriteOffset( 0f, 0f );
                DeactivateGun();
                frameRate = 0.05f;
                sprite.SetLowerLeftPixel( (float)( ( 26 + grabbingFrame ) * spritePixelWidth ), (float)( spritePixelHeight * 5 ) );
                ++grabbingFrame;
                if ( grabbingFrame > 3 )
                {
                    frame = 0;
                    usingSpecial = false;
                    grabbingShield = false;
                    ChangeFrame();
                }
            }
            else
            {
                if ( !hasBeenCoverInAcid )
                {
                    GetComponent<Renderer>().material = materialArmless;
                }
                if ( isHoldingSpecial && SpecialAmmo > 0 )
                {
                    if ( specialFrame > 2 && currentSpecialCharge < 0.25f )
                    {
                        specialFrameRate = 0.05f;
                        specialFrame = 2;
                    }
                    else if ( specialFrame > 5 && currentSpecialCharge < 1f )
                    {
                        specialFrame = 3;
                    }
                    else if ( specialFrame == 5 && currentSpecialCharge > 1f )
                    {
                        specialFrame = 6;
                    }
                    else if ( specialFrame > 5 )
                    {
                        specialFrameRate = 0.0333f;
                        specialFrame = 3;
                    }

                    if ( !playedShingNoise && currentSpecialCharge > 1f )
                    {
                        Sound.GetInstance().PlaySoundEffectAt( shieldChargeShing, 0.3f, transform.position, 1f, true, false, false, 0f );
                        playedShingNoise = true;
                    }

                    gunSprite.SetLowerLeftPixel( (float)( 32 * ( 1 + specialFrame ) ), 128f );
                }
                else
                {
                    if ( specialFrame > 2 && specialFrame < 7 )
                    {
                        specialFrame = 7;
                    }
                    else if ( specialFrame == 9 )
                    {
                        UseSpecial();
                        speed = defaultSpeed;
                    }

                    if ( specialFrame >= 11 )
                    {
                        frame = 0;
                        animateSpecial = usingPockettedSpecial = false;
                        if ( !hasBeenCoverInAcid )
                        {
                            GetComponent<Renderer>().material = materialNormal;
                        }
                        ChangeFrame();
                    }
                    else
                    {
                        specialFrameRate = 0.05f;
                        gunSprite.SetLowerLeftPixel( (float)( 32 * ( 1 + specialFrame ) ), 128f );
                    }
                }
            }
        }
        #endregion

        #region AirDash
        protected override void AirDashLeft()
        {
            // Airdash if we have the shield and are not charging, unless we've fully charged
            if ( ( !animateSpecial || playedShingNoise ) && _specialAmmo > 0 && airDashCooldown <= 0 )
            {
                SetAirDashTime();
                if ( attachedToZipline != null )
                {
                    attachedToZipline.DetachUnit( this );
                    ActivateGun();
                }
                gunFrame = 0;
                SetGunSprite( 0, 0 );
                if ( invulnerabilityFlash == null )
                {
                    invulnerabilityFlash = GetComponent<InvulnerabilityFlash>();
                }
                if ( invulnerabilityFlash != null && invulnerableTime <= 0 )
                {
                    invulnerabilityFlash.enabled = false;
                }
                currentlyHitting = new List<Unit>();
                base.AirDashLeft();
                airDashCooldown = airdashTime + 0.2f;
            }
        }

        protected override void AirDashRight()
        {
            // Airdash if we have the shield and are not charging, unless we've fully charged
            if ( ( !animateSpecial || playedShingNoise ) && _specialAmmo > 0 && airDashCooldown <= 0 )
            {
                SetAirDashTime();
                if ( attachedToZipline != null )
                {
                    attachedToZipline.DetachUnit( this );
                    ActivateGun();
                }
                gunFrame = 0;
                SetGunSprite( 0, 0 );
                if ( invulnerabilityFlash == null )
                {
                    invulnerabilityFlash = GetComponent<InvulnerabilityFlash>();
                }
                if ( invulnerabilityFlash != null && invulnerableTime <= 0 )
                {
                    invulnerabilityFlash.enabled = false;
                }
                currentlyHitting = new List<Unit>();
                base.AirDashRight();
                airDashCooldown = airdashTime + 0.2f;
            }
        }

        protected override void RunAirDashing()
        {
            base.RunAirDashing();
            // Re-enable invulnerability flash when finished air-dashing
            if ( airdashTime <= 0 && invulnerabilityFlash != null )
            {
                invulnerabilityFlash.enabled = true;
            }
        }

        protected override void RunLeftAirDash()
        {
            if ( airDashDelay > 0f )
            {
                airDashDelay -= t;
                yI = 0f;
                xI = 50f;
                transform.localScale = new Vector3( -1f, yScale, 1f );
                if ( airDashDelay <= 0f )
                {
                    ChangeFrame();
                    PlayAidDashSound();
                }
            }
            else
            {
                SetAirDashLeftSpeed();
            }
            specialAttackDashCounter += t;
            if ( specialAttackDashCounter > 0f )
            {
                specialAttackDashCounter -= 0.0333f;
                if ( Map.HitUnits( this, playerNum, 3, DamageType.Crush, 9f, X, Y, transform.localScale.x * ( 200 + UnityEngine.Random.value * 50f ), 350, true, true, false,
                        currentlyHitting, true, false ) )
                {
                    sound.PlaySoundEffectAt( shieldMeleeHit, 0.3f, transform.position, 1f, true, false, false, 0f );
                }
            }
            if ( airDashDelay <= 0f )
            {
                airdashFadeCounter += Time.deltaTime;
                if ( airdashFadeCounter > airdashFadeRate )
                {
                    airdashFadeCounter -= airdashFadeRate;
                    CreateFaderTrailInstance();
                }
            }
        }

        protected override void RunRightAirDash()
        {
            if ( airDashDelay > 0f )
            {
                airDashDelay -= t;
                yI = 0f;
                xI = -50f;
                transform.localScale = new Vector3( 1f, yScale, 1f );
                if ( airDashDelay <= 0f )
                {
                    ChangeFrame();
                    PlayAidDashSound();
                }
            }
            else
            {
                SetAirDashRightSpeed();
            }
            specialAttackDashCounter += t;
            if ( specialAttackDashCounter > 0f )
            {
                specialAttackDashCounter -= 0.0333f;
                if ( Map.HitUnits( this, playerNum, 3, DamageType.Crush, 9f, X, Y, transform.localScale.x * ( 200 + UnityEngine.Random.value * 50f ), 350, true, true, false,
                        currentlyHitting, true, false ) )
                {
                    sound.PlaySoundEffectAt( shieldMeleeHit, 0.3f, transform.position, 1f, true, false, false, 0f );
                }
            }
            if ( airDashDelay <= 0f )
            {
                airdashFadeCounter += Time.deltaTime;
                if ( airdashFadeCounter > airdashFadeRate )
                {
                    airdashFadeCounter -= airdashFadeRate;
                    CreateFaderTrailInstance();
                }
            }
        }

        protected override void PlayAidDashSound()
        {
            sound.PlaySoundEffectAt( effortSounds, 0.25f, transform.position, 1f, true, false, false, 0f );
            sound.PlaySoundEffectAt( airDashSound, 0.75f, transform.position, 1f, true, false, false, 0f );
        }

        protected virtual void SetAirDashTime()
        {
            if ( isHoldingSpecial && playedShingNoise )
            {
                chargedAirDash = true;
                airdashMaxTime = 0.40f;
                CancelSpecial();
            }
            else
            {
                chargedAirDash = false;
                airdashMaxTime = 0.23f;
            }
        }

        // Don't try to create fader trails
        protected override void CreateFaderTrailInstance()
        {
        }
        #endregion
    }
}
