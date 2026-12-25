using System;
using System.Collections.Generic;
using BroMakerLib;
using BroMakerLib.CustomObjects.Bros;
using BroMakerLib.CustomObjects.Projectiles;
using HarmonyLib;
using RocketLib;
using UnityEngine;
using ResourcesController = BroMakerLib.ResourcesController;

namespace Mission_Impossibro
{
    [HeroPreset( "Mission Impossibro", HeroType.Rambro )]
    public class MissionImpossibro : CustomHero
    {
        // Sprite variables
        private Material normalMaterial, stealthMaterial, normalGunMaterial, stealthGunMaterial, normalAvatarMaterial, stealthAvatarMaterial;

        // Audio Variables
        public AudioClip[] tranqGunSounds;
        public AudioClip[] detonatorSound;

        // Primary variables
        private TranqDart lastFiredTranq;
        private float fireCooldown;
        protected const float bulletSpeed = 600f;
        protected bool wallHangFiring = false;
        public static Dictionary<Unit, int> bossHitCounter = new Dictionary<Unit, int>();
        protected const float originalFireRate = 0.3f;

        // Grapple variables
        private LineRenderer grappleLine;
        protected Vector3 grappleHitPoint;
        protected const float grappleRange = 300f;
        protected const float grappleSpeed = 200f;
        protected float grappleMaterialScale = 0.25f;
        protected float grappleMaterialOffset = 0.25f;
        protected Vector3 grappleOffset = new Vector3( 0f, 14f, 0f );
        protected bool grappleAttached = false;
        protected float grappleCooldown = 0f;
        protected bool exitingGrapple = false;
        protected int grappleFrame = 0;
        protected bool wasAttachedToBlock = false;
        protected Block grappleAttachBlock = null;
        public int checkCeilingForHangRadius = 6;

        // Special variables
        protected float specialTime = 0f;
        protected bool stealthActive = false;
        protected bool triggeringExplosives = false;
        protected bool readyToDetonate = false;
        protected int usingSpecialFrame = 0;
        protected List<Explosive> currentExplosives;
        protected const int MaxExplosives = 5;
        protected Explosive explosivePrefab;
        protected bool isElbowSlamming = false;
        protected bool playedTriggerSound = false;

        // Melee Variables
        protected ExplosiveGum gumPrefab;
        protected float sachelPackCooldown = 0f;

        // Misc Variables
        public static bool jsonLoaded = false;
        [SaveableSetting] public static bool JumpToToggleGrapple = true;
        [SaveableSetting] public static bool PressKeyToToggleGrapple = false;
        public static KeyBindingForPlayers toggleGrappleKey = AllModKeyBindings.LoadKeyBinding( "Mission Impossibro", "Toggle Grapple" );

        #region General
        protected override void Awake()
        {
            base.Awake();

            projectile = CustomProjectile.CreatePrefab<TranqDart>();

            explosivePrefab = CustomSachelPack.CreatePrefab<Explosive>();

            gumPrefab = CustomSachelPack.CreatePrefab<ExplosiveGum>();

            grappleLine = new GameObject( "GrappleLine", new Type[] { typeof( LineRenderer ) } ).GetComponent<LineRenderer>();
            grappleLine.transform.parent = transform;
            grappleLine.material = ResourcesController.GetMaterial( DirectoryPath, "line.png" );
            grappleLine.material.mainTexture.wrapMode = TextureWrapMode.Repeat;

            meleeType = MeleeType.Punch;
            currentMeleeType = MeleeType.Punch;

            gunSpriteHangingFrame = 9;

            canCeilingHang = true;
        }

        public override void PreloadAssets()
        {
            PreloadSprites( DirectoryPath, new List<string> { "spriteStealth.png", "gunSpriteStealth.png", "avatar.png", "avatarStealth.png" } );
            PreloadSprites( ProjectilePath, new List<string> { "TranqDart.png", "Explosive.png", "ExplosiveGum.png" } );

            PreloadSounds( SoundPath, new List<string>
            {
                "gun1.wav", "gun2.wav", "gun3.wav", "gun4.wav", "gun5.wav", "gun6.wav", "gun7.wav", "Click_Metal1.wav", "Click_Metal2.wav", "Click_Metal3.wav",
                "Click_Metal5.wav", "Click_Metal6.wav"
            } );
        }

        public override void AfterPrefabSetup()
        {
            // Load sounds
            if ( tranqGunSounds == null )
            {
                tranqGunSounds = new AudioClip[7];
                tranqGunSounds[0] = ResourcesController.GetAudioClip( SoundPath, "gun1.wav" );
                tranqGunSounds[1] = ResourcesController.GetAudioClip( SoundPath, "gun2.wav" );
                tranqGunSounds[2] = ResourcesController.GetAudioClip( SoundPath, "gun3.wav" );
                tranqGunSounds[3] = ResourcesController.GetAudioClip( SoundPath, "gun4.wav" );
                tranqGunSounds[4] = ResourcesController.GetAudioClip( SoundPath, "gun5.wav" );
                tranqGunSounds[5] = ResourcesController.GetAudioClip( SoundPath, "gun6.wav" );
                tranqGunSounds[6] = ResourcesController.GetAudioClip( SoundPath, "gun7.wav" );
            }

            if ( detonatorSound == null )
            {
                detonatorSound = new AudioClip[5];
                detonatorSound[0] = ResourcesController.GetAudioClip( SoundPath, "Click_Metal1.wav" );
                detonatorSound[1] = ResourcesController.GetAudioClip( SoundPath, "Click_Metal2.wav" );
                detonatorSound[2] = ResourcesController.GetAudioClip( SoundPath, "Click_Metal3.wav" );
                detonatorSound[3] = ResourcesController.GetAudioClip( SoundPath, "Click_Metal5.wav" );
                detonatorSound[4] = ResourcesController.GetAudioClip( SoundPath, "Click_Metal6.wav" );
            }
        }

        public override void UIOptions()
        {
            GUILayout.Space( 10 );
            // Only display tooltip if it's currently unset (otherwise we'll display BroMaker's tooltips
            if ( toggleGrappleKey.OnGUI( out _, GUI.tooltip == string.Empty ) )
            {
                PressKeyToToggleGrapple = true;
            }
            GUILayout.Space( 10 );

            if ( JumpToToggleGrapple != ( JumpToToggleGrapple = GUILayout.Toggle( JumpToToggleGrapple, "Toggle grapple with jump button" ) ) )
            {
                SaveSettings();
            }

            if ( PressKeyToToggleGrapple != ( PressKeyToToggleGrapple = GUILayout.Toggle( PressKeyToToggleGrapple, "Toggle grapple with custom keybinding" ) ) )
            {
                SaveSettings();
            }
        }

        protected override void Start()
        {
            base.Start();

            normalMaterial = material;
            stealthMaterial = ResourcesController.GetMaterial( DirectoryPath, "spriteStealth.png" );

            normalGunMaterial = gunSprite.meshRender.material;
            stealthGunMaterial = ResourcesController.GetMaterial( DirectoryPath, "gunSpriteStealth.png" );

            normalAvatarMaterial = ResourcesController.GetMaterial( DirectoryPath, "avatar.png" );
            stealthAvatarMaterial = ResourcesController.GetMaterial( DirectoryPath, "avatarStealth.png" );

            RegisterTintMaterial( normalMaterial );
            RegisterTintMaterial( stealthMaterial );
            RegisterTintMaterial( normalGunMaterial );
        }

        protected override void Update()
        {
            base.Update();
            if ( acceptedDeath )
            {
                return;
            }

            sachelPackCooldown -= t;

            if ( fireCooldown > 0 )
            {
                fireCooldown -= t;
            }
            if ( grappleCooldown > 0 )
            {
                grappleCooldown -= t;
            }
            if ( specialTime > 0 )
            {
                specialTime -= t;
                if ( specialTime <= 0 )
                {
                    StartDetonating();
                }
            }

            if ( wallHangFiring && !wallDrag )
            {
                wallHangFiring = false;
            }

            if ( grappleAttached )
            {
                // Detach grapple using jump
                if ( JumpToToggleGrapple && buttonJump && !wasButtonJump && grappleCooldown <= 0 )
                {
                    DetachGrapple();
                }
                // Detach grapple using custom key
                else if ( PressKeyToToggleGrapple && toggleGrappleKey[playerNum].PressedDown() && grappleCooldown <= 0 )
                {
                    DetachGrapple();
                }
                // Switch to climbing along ceiling if close enough and holding left or right
                else if ( ( right || left ) && CloseEnoughToClimbAlongCeiling() )
                {
                    DetachGrapple();
                    StartHanging();
                }
            }

            // Attach grapple using custom key
            if ( PressKeyToToggleGrapple && toggleGrappleKey[playerNum].PressedDown() && !grappleAttached && grappleCooldown <= 0 && !doingMelee && SearchForGrapplePoint() )
            {
                AttachGrapple();
            }
        }

        protected override void OnDeath()
        {
            base.OnDeath();
            InstantDetachGrapple();
            specialTime = 0;
            triggeringExplosives = stealthActive = usingSpecial = false;
        }

        protected override void OnRevived()
        {
            base.OnRevived();
            usingSpecial = false;
            GetComponent<Renderer>().material = normalMaterial;
            gunSprite.meshRender.material = normalGunMaterial;
            stealthActive = false;
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();

            // Detach grapple if block it's attached to is destroyed
            if ( grappleAttached && wasAttachedToBlock && ( grappleAttachBlock == null || grappleAttachBlock.destroyed || grappleAttachBlock.health <= 0 ) )
            {
                DetachGrapple();
            }
        }
        #endregion

        // Grapple methods

        #region Grapple
        protected override void AirJump()
        {
            base.AirJump();

            if ( JumpToToggleGrapple && !grappleAttached && grappleCooldown <= 0 && !doingMelee && SearchForGrapplePoint() )
            {
                AttachGrapple();
            }
        }

        protected override void CalculateMovement()
        {
            if ( grappleAttached )
            {
                base.CalculateMovement();
                if ( up )
                {
                    yI = grappleSpeed;
                }
                else if ( down )
                {
                    yI = -grappleSpeed;
                }
                else
                {
                    yI = 0;
                }
                xI = 0;
            }
            else
            {
                base.CalculateMovement();
            }
        }

        protected override void ApplyFallingGravity()
        {
            if ( !grappleAttached )
            {
                base.ApplyFallingGravity();
            }
            // Make bro able to cling to walls indefinitely
            if ( wallDrag && yI < 0 )
            {
                if ( down )
                {
                    yI = -100;
                }
                else
                {
                    yI = 0;
                }
            }
        }

        protected override void RunMovement()
        {
            base.RunMovement();
            if ( grappleAttached )
            {
                UpdateGrapplePosition();
            }
        }

        public bool SearchForGrapplePoint()
        {
            if ( Physics.Raycast( transform.position, Vector3.up, out raycastHit, grappleRange, groundLayer | barrierLayer ) )
            {
                grappleHitPoint = raycastHit.point;
                return true;
            }
            return false;
        }

        public void AttachGrapple()
        {
            SetGestureAnimation( GestureElement.Gestures.None );
            grappleLine.enabled = true;
            grappleAttachBlock = raycastHit.collider.gameObject.GetComponent<Block>();
            wasAttachedToBlock = grappleAttachBlock != null;
            grappleLine.SetPosition( 0, transform.position + grappleOffset );
            grappleLine.SetPosition( 1, grappleHitPoint );
            float magnitude = ( grappleHitPoint - ( transform.position + grappleOffset ) ).magnitude;
            grappleLine.material.SetTextureScale( "_MainTex", new Vector2( magnitude * grappleMaterialScale, 1f ) );
            grappleLine.material.SetTextureOffset( "_MainTex", new Vector2( magnitude * grappleMaterialOffset, 0f ) );
            grappleLine.startWidth = 1.5f;
            grappleLine.endWidth = 1.5f;
            grappleAttached = true;
            grappleCooldown = 0.1f;
            grappleFrame = 0;
            frameRate = 0.05f;
            chimneyFlip = false;
        }

        public void DetachGrapple()
        {
            grappleLine.enabled = false;
            grappleAttached = false;
            grappleCooldown = 0.1f;
            exitingGrapple = true;
        }

        // Doesn't play detach grapple animation
        public void InstantDetachGrapple()
        {
            DeactivateGun();
            grappleLine.enabled = false;
            grappleAttached = false;
            exitingGrapple = false;
            grappleCooldown = 0.1f;
        }

        public void UpdateGrapplePosition()
        {
            grappleLine.SetPosition( 0, transform.position + grappleOffset );
            float magnitude = ( grappleHitPoint - ( transform.position + grappleOffset ) ).magnitude;
            grappleLine.material.SetTextureScale( "_MainTex", new Vector2( magnitude * grappleMaterialScale, 1f ) );
            grappleLine.material.SetTextureOffset( "_MainTex", new Vector2( magnitude * grappleMaterialOffset, 0f ) );
            // Detach grapple if above hit point
            if ( transform.position.y + 5 > grappleHitPoint.y || Mathf.Abs( transform.position.x - grappleHitPoint.x ) > 20 )
            {
                DetachGrapple();
            }
        }

        protected override void ChangeFrame()
        {
            if ( !( grappleAttached || exitingGrapple ) && !( IsHangingOneArmed() && usingSpecial ) )
            {
                base.ChangeFrame();
            }
            else
            {
                if ( usingSpecial )
                {
                    AnimateSpecial();
                }
                else
                {
                    AnimateGrapple();
                }
            }
        }

        public void AnimateGrapple()
        {
            if ( recalling )
            {
                return;
            }
            SetSpriteOffset( 0f, 0f );

            // Hold frame
            if ( !exitingGrapple && grappleFrame >= 2 )
            {
                if ( !stealthActive )
                {
                    // Tranq gun offset
                    SetGunPosition( 3.4f, -1.1f );
                    ActivateGun();
                }
                else
                {
                    // Explosives offset
                    SetGunPosition( 3f, 0f );
                    ActivateGun();
                }
                grappleFrame = 2;
            }
            else if ( exitingGrapple )
            {
                // Deactivate gun once we've moved to the next frame where he's holding another gun if not in stealth
                if ( !stealthActive && grappleFrame == 3 )
                {
                    DeactivateGun();
                }
                // Finished exiting grapple
                else if ( grappleFrame > 4 )
                {
                    frame = 0;
                    SetGunPosition( 0, 0 );
                    ActivateGun();
                    sprite.SetLowerLeftPixel( 0, spritePixelHeight );
                    exitingGrapple = false;
                    return;
                }
                // First frame of exitingGrapple
                else if ( !stealthActive )
                {
                    SetGunPosition( 3.4f, -1.1f );
                }
                // All frames of exiting grapple
                else
                {
                    SetGunPosition( 3f, 0f );
                }
            }
            // Entering frames deactivate gun if stealth is not active
            else if ( !stealthActive )
            {
                DeactivateGun();
            }
            // Set stealth gun offset
            else
            {
                SetGunPosition( 3f, 0f );
            }
            sprite.SetLowerLeftPixel( grappleFrame * spritePixelWidth, 7 * spritePixelHeight );
            ++grappleFrame;
        }

        public override void PlayChimneyFlipSound( float volume )
        {
            base.PlayChimneyFlipSound( volume );

            if ( grappleAttached )
            {
                DetachGrapple();
            }
        }

        protected override void PressHighFiveMelee( bool forceHighFive = false )
        {
            if ( grappleAttached || exitingGrapple )
            {
                InstantDetachGrapple();
            }
            base.PressHighFiveMelee( forceHighFive );
        }

        protected override void PlayFootStepSound( AudioClip[] clips, float v, float p )
        {
            if ( !grappleAttached )
            {
                base.PlayFootStepSound( clips, v, p );
            }
        }

        public override void SetGestureAnimation( GestureElement.Gestures gesture )
        {
            if ( !( grappleAttached || exitingGrapple ) )
            {
                base.SetGestureAnimation( gesture );
                // Check if elbow slamming
                if ( gesture == GestureElement.Gestures.Flex )
                {
                    isElbowSlamming = (bool)Traverse.Create( this ).Field( "isElbowSlamming" ).GetValue();
                }
            }
        }

        protected override void Land()
        {
            if ( !grappleAttached )
            {
                // Prevent mooks from noticing land
                if ( stealthActive && !isElbowSlamming )
                {
                    yI = -100f;
                    base.Land();
                }
                else
                {
                    base.Land();
                }
                isElbowSlamming = false;
            }
        }

        protected override bool CanCheckClimbAlongCeiling()
        {
            return health > 0 && !down && !grappleAttached &&
                   Physics.CheckSphere( new Vector3( X, Y + headHeight, 0f ), (float)( checkCeilingForHangRadius + ( yI <= 0f ? 0 : -2 ) ), Map.groundLayer );
        }

        protected virtual bool CloseEnoughToClimbAlongCeiling()
        {
            return health > 0 && !usingSpecial &&
                   Physics.CheckSphere( new Vector3( X, Y + headHeight, 0f ), (float)( checkCeilingForHangRadius + ( yI <= 0f ? 0 : -2 ) ), Map.groundLayer );
        }

        protected virtual bool IsHangingOneArmed()
        {
            return actionState == ActionState.Hanging || ( actionState == ActionState.ClimbingLadder && hangingOneArmed ) ||
                   ( attachedToZipline != null && actionState == ActionState.Jumping );
        }
        #endregion

        // Primary fire methods

        #region Primary
        protected override void SetGunPosition( float xOffset, float yOffset )
        {
            // Fixes arms being offset from body
            if ( !stealthActive )
            {
                base.SetGunPosition( xOffset, yOffset );
            }
            else
            {
                gunSprite.transform.localPosition = new Vector3( xOffset, yOffset + 0.4f, -.001f );
            }

        }

        protected override void StartFiring()
        {
            if ( fireDelay <= 0f )
            {
                if ( fireCooldown <= 0 )
                {
                    fireCounter = fireRate;
                }
            }
            if ( !readyToDetonate )
            {
                readyToDetonate = true;
            }
        }

        protected override void RunFiring()
        {
            if ( !( triggeringExplosives || usingSpecial ) )
            {
                base.RunFiring();
            }
        }

        protected override void UseFire()
        {
            if ( doingMelee )
            {
                CancelMelee();
            }
            float num = transform.localScale.x;
            if ( !IsMine && Syncronize )
            {
                num = (float)syncedDirection;
            }
            if ( Connect.IsOffline )
            {
                syncedDirection = (int)transform.localScale.x;
            }

            // Fire while on zipline / hanging
            if ( IsHangingOneArmed() )
            {
                FireWeapon( X + num * 4f, Y + 5f, num * bulletSpeed, 0 );
            }
            // Fire while on grapple
            else if ( grappleAttached || exitingGrapple )
            {
                FireWeapon( X + num * 14f, Y + 10f, num * bulletSpeed, 0 );
            }
            // Fire while wall dragging
            else if ( WallDrag )
            {
                num *= -1;
                FireWeapon( X + num * 14f, Y + 10f, num * bulletSpeed, 0 );
            }
            // Stealth fire
            else if ( stealthActive )
            {
                FireWeapon( X + num * 12f, Y + 10f, num * bulletSpeed, 0 );
            }
            // Normal fire ducking
            else if ( ducking )
            {
                FireWeapon( X + num * 14f, Y + 7f, num * bulletSpeed, 0 );
            }
            // Normal fire
            else
            {
                FireWeapon( X + num * 12f, Y + 10f, num * bulletSpeed, 0 );
            }

            if ( !stealthActive )
            {
                Map.DisturbWildLife( X, Y, 60f, playerNum );
            }

            fireCooldown = fireRate - 0.12f;
        }

        protected override void FireWeapon( float x, float y, float xSpeed, float ySpeed )
        {
            // Fire tranq dart
            if ( !stealthActive )
            {
                y += 3;

                if ( grappleAttached )
                {
                    gunFrame = 1;
                    SetGunSprite( gunFrame + 22, 0 );
                }
                else if ( !wallDrag )
                {
                    gunFrame = 3;
                    SetGunSprite( gunFrame, 0 );
                }
                else
                {
                    gunFrame = 3;
                }

                TriggerBroFireEvent();
                EffectsController.CreateMuzzleFlashEffect( x, y, -25f, xSpeed * 0.15f, ySpeed * 0.15f, transform );
                lastFiredTranq = ProjectileController.SpawnProjectileLocally( projectile, this, x, y, xSpeed, ySpeed, playerNum ) as TranqDart;
                lastFiredTranq.Setup();

                // Play tranq dart gun sound
                Sound.GetInstance().PlaySoundEffectAt( tranqGunSounds, 0.5f, transform.position, 1f + pitchShiftAmount, true, false, false, 0f );
            }
            // Place explosive
            else if ( !triggeringExplosives && currentExplosives.Count < MaxExplosives )
            {
                gunFrame = 3;
                SetGunSprite( gunFrame, 0 );

                Explosive explosive;
                float horizontalSpeed = 100f;
                float verticalSpeed = 50f;
                if ( down )
                {
                    horizontalSpeed = 0f;
                    verticalSpeed = -100f;
                }
                else if ( up )
                {
                    horizontalSpeed = 0f;
                    verticalSpeed = 175f;
                }
                currentExplosives.Add( explosive = ProjectileController.SpawnProjectileLocally( explosivePrefab, this, X + transform.localScale.x * 6f, Y + 10f,
                    transform.localScale.x * horizontalSpeed + xI / 2, verticalSpeed + yI / 2, playerNum ) as Explosive );
                explosive.life = specialTime + 4f;
                explosive.enabled = true;

                // Play explosives throw sound

                if ( currentExplosives.Count == MaxExplosives )
                {
                    readyToDetonate = false;
                }
            }
            // Trigger explosives
            else if ( readyToDetonate )
            {
                StartDetonating();
            }
        }

        protected override void RunGun()
        {
            if ( !WallDrag && !acceptedDeath )
            {
                // Firing tranq gun
                if ( !stealthActive && !( grappleAttached || exitingGrapple ) )
                {
                    if ( gunFrame > 0 )
                    {
                        gunCounter += t;
                        if ( gunCounter > 0.0334f )
                        {
                            gunCounter -= 0.0334f;
                            gunFrame--;
                            if ( gunFrame < 1 && fire )
                            {
                                gunFrame = 1;
                            }
                            SetGunSprite( gunFrame, 0 );
                        }
                    }
                    else
                    {
                        SetGunSprite( 0, 0 );
                    }
                }
                // Trigerring explosives
                else if ( triggeringExplosives )
                {
                    gunCounter += t;
                    if ( gunCounter > 0.12f )
                    {
                        gunCounter -= 0.12f;
                        ++gunFrame;
                    }
                    // Use other animation when hanging
                    if ( IsHangingOneArmed() )
                    {
                        if ( gunFrame < 4 )
                        {
                            // Use lowerleftpixel function to ignore hanging frames
                            gunSprite.SetLowerLeftPixel( ( 27 + gunFrame ) * gunSpritePixelWidth, 32f );
                            if ( gunFrame == 3 && !recalling && !playedTriggerSound )
                            {
                                Sound.GetInstance().PlaySoundEffectAt( detonatorSound, 0.8f, transform.position, 1f, true, true, false, 0f );
                                //this.gunCounter -= 0.06f;
                                playedTriggerSound = true;
                            }
                        }
                        else
                        {
                            if ( !usingSpecial )
                            {
                                StopSpecial();
                            }
                            gunFrame = 3;
                            // Use lowerleftpixel function to ignore hanging frames
                            gunSprite.SetLowerLeftPixel( ( 27 + gunFrame ) * gunSpritePixelWidth, 32f );
                        }
                    }
                    else
                    {
                        if ( gunFrame < 3 )
                        {
                            // Use lowerleftpixel function to ignore hanging frames
                            gunSprite.SetLowerLeftPixel( ( 18 + gunFrame ) * gunSpritePixelWidth, 32f );
                            if ( gunFrame == 2 && !recalling && !playedTriggerSound )
                            {
                                Sound.GetInstance().PlaySoundEffectAt( detonatorSound, 0.8f, transform.position, 1f, true, true, false, 0f );
                                //this.gunCounter -= 0.06f;
                                playedTriggerSound = true;
                            }
                        }
                        else
                        {
                            if ( !usingSpecial )
                            {
                                StopSpecial();
                            }
                            gunFrame = 2;
                            // Use lowerleftpixel function to ignore hanging frames
                            gunSprite.SetLowerLeftPixel( ( 18 + gunFrame ) * gunSpritePixelWidth, 32f );
                        }
                    }
                }
                // Placing explosives
                else if ( stealthActive && currentExplosives.Count < MaxExplosives )
                {
                    if ( gunFrame > 0 )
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
                        SetGunSprite( 0, 0 );
                    }
                }
                // Shoot while on grapple
                else if ( !stealthActive && ( grappleAttached || exitingGrapple ) )
                {
                    if ( gunFrame > 0 && grappleFrame > 0 )
                    {
                        gunCounter += t;
                        if ( gunCounter > 0.0334f )
                        {
                            gunCounter -= 0.0334f;
                            gunFrame--;
                            SetGunSprite( gunFrame + 22, 0 );
                        }
                    }
                    else if ( grappleFrame > 0 )
                    {
                        SetGunSprite( 22, 0 );
                    }
                    else
                    {
                        SetGunSprite( 0, 0 );
                    }
                }
                // Out of explosives, wait to trigger
                else
                {
                    SetGunSprite( 18, 0 );
                }
            }
            // Shoot while wall clinging
            else if ( !stealthActive && !triggeringExplosives && !acceptedDeath )
            {
                if ( gunFrame > 0 )
                {
                    wallHangFiring = true;

                    gunCounter += t;
                    if ( gunCounter > 0.0334f )
                    {
                        gunCounter -= 0.0334f;
                        gunFrame--;
                        if ( gunFrame < 2 && fire )
                        {
                            gunFrame = 2;
                        }
                        sprite.SetLowerLeftPixel( ( gunFrame + 7 ) * spritePixelWidth, spritePixelHeight * 7 );
                    }
                }
                // Keep animation ready to fire if we have fired previously
                else if ( wallHangFiring )
                {
                    sprite.SetLowerLeftPixel( ( gunFrame + 7 ) * spritePixelWidth, spritePixelHeight * 7 );
                }
            }
        }

        protected override void AnimateWallDrag()
        {
            if ( wallHangFiring )
            {
                return;
            }
            wallClimbAnticipation = false;
            if ( useNewKnifeClimbingFrames )
            {
                if ( yI > 100f )
                {
                    if ( knifeHand % 2 == 0 )
                    {
                        if ( frame > 1 )
                        {
                            frame = 1;
                        }
                        int num = 12 + Mathf.Clamp( frame, 0, 1 );
                        sprite.SetLowerLeftPixel( (float)( num * spritePixelWidth ), (float)( spritePixelHeight * 3 ) );
                    }
                    else
                    {
                        if ( frame > 1 )
                        {
                            frame = 1;
                        }
                        int num2 = 22 + Mathf.Clamp( frame, 0, 1 );
                        sprite.SetLowerLeftPixel( (float)( num2 * spritePixelWidth ), (float)( spritePixelHeight * 3 ) );
                    }
                }
                else
                {
                    if ( frame == 2 )
                    {
                        PlayKnifeClimbSound();
                    }
                    if ( knifeHand % 2 == 0 )
                    {
                        int num3 = 12 + Mathf.Clamp( frame, 0, 4 );
                        if ( !FluidController.IsSubmerged( this ) && down )
                        {
                            EffectsController.CreateFootPoofEffect( X + transform.localScale.x * 6f, Y + 16f, 0f, Vector3.up * 1f, BloodColor.None );
                        }
                        sprite.SetLowerLeftPixel( (float)( num3 * spritePixelWidth ), (float)( spritePixelHeight * 3 ) );
                    }
                    else
                    {
                        int num4 = 22 + Mathf.Clamp( frame, 0, 4 );
                        if ( !FluidController.IsSubmerged( this ) && down )
                        {
                            EffectsController.CreateFootPoofEffect( X + transform.localScale.x * 6f, Y + 16f, 0f, Vector3.up * 1f, BloodColor.None );
                        }
                        sprite.SetLowerLeftPixel( (float)( num4 * spritePixelWidth ), (float)( spritePixelHeight * 3 ) );
                    }
                }
            }
            else if ( knifeHand % 2 == 0 )
            {
                int num5 = 11 + Mathf.Clamp( frame, 0, 2 );
                if ( !FluidController.IsSubmerged( this ) && down )
                {
                    EffectsController.CreateFootPoofEffect( X + transform.localScale.x * 6f, Y + 12f, 0f, Vector3.up * 1f, BloodColor.None );
                }
                sprite.SetLowerLeftPixel( (float)( num5 * spritePixelWidth ), (float)spritePixelHeight );
            }
            else
            {
                int num6 = 14 + Mathf.Clamp( frame, 0, 2 );
                if ( !FluidController.IsSubmerged( this ) && down )
                {
                    EffectsController.CreateFootPoofEffect( X + transform.localScale.x * 6f, Y + 12f, 0f, Vector3.up * 1f, BloodColor.None );
                }
                sprite.SetLowerLeftPixel( (float)( num6 * spritePixelWidth ), (float)spritePixelHeight );
            }
        }

        protected override void Jump( bool wallJump )
        {
            if ( grappleAttached )
            {
                return;
            }
            if ( wallJump )
            {
                wallHangFiring = false;
            }

            base.Jump( wallJump );
        }
        #endregion

        // Special methods

        #region Special
        protected override void PressSpecial()
        {
            if ( !usingSpecial && !stealthActive && !hasBeenCoverInAcid && SpecialAmmo > 0 )
            {
                if ( grappleAttached )
                {
                    usingSpecialFrame = 1;
                }
                else
                {
                    usingSpecialFrame = 0;
                }
                wallHangFiring = false;
                usingSpecial = true;
                specialTime = 7f;
                stealthActive = true;
                Map.ForgetPlayer( playerNum, true, false );
                currentExplosives = new List<Explosive>();
                fireRate = 0.3f;
            }
            else if ( specialTime > 0 && !usingSpecial )
            {
                StartDetonating();
            }
            else if ( SpecialAmmo <= 0 )
            {
                HeroController.FlashSpecialAmmo( playerNum );
                ActivateGun();
            }
        }

        protected override void UseSpecial()
        {
            --SpecialAmmo;
        }

        public override bool IsInStealthMode()
        {
            return stealthActive || base.IsInStealthMode();
        }

        protected override void AlertNearbyMooks()
        {
            if ( !stealthActive )
            {
                base.AlertNearbyMooks();
            }
        }

        protected void StartDetonating()
        {
            if ( !triggeringExplosives )
            {
                specialTime = 0;
                gunCounter = 0;
                triggeringExplosives = true;
                gunFrame = 0;
                gunCounter = 0;
                RunGun();
            }
        }

        protected void StopSpecial()
        {
            usingSpecial = true;
            if ( grappleAttached )
            {
                usingSpecialFrame = 4;
            }
            else
            {
                usingSpecialFrame = 5;
            }
            fireRate = originalFireRate;
            // Detonate explosives
            foreach ( Explosive explosive in currentExplosives )
            {
                explosive.life = 0.2f;
            }
            triggeringExplosives = false;
            ChangeFrame();
            RunGun();
            playedTriggerSound = false;
        }

        protected override void AnimateSpecial()
        {
            frameRate = 0.0667f;
            if ( recalling )
            {
                return;
            }
            if ( grappleAttached || exitingGrapple )
            {
                DeactivateGun();

                // Put on balaclava
                if ( specialTime > 0 )
                {
                    if ( usingSpecialFrame > 4 )
                    {
                        usingSpecial = false;
                        GetComponent<Renderer>().material = stealthMaterial;
                        gunSprite.meshRender.material = stealthGunMaterial;
                        HeroController.SetAvatarMaterial( playerNum, stealthAvatarMaterial );
                        stealthActive = true;
                        gunFrame = 0;
                        ActivateGun();
                        SetGunPosition( 3f, 0f );
                        gunFrame = 0;
                        UseSpecial();
                        ChangeFrame();
                        return;
                    }

                    sprite.SetLowerLeftPixel( ( 26 + usingSpecialFrame ) * spritePixelWidth, 9 * spritePixelHeight );

                    ++usingSpecialFrame;
                }
                // Take off balaclava
                else
                {

                    if ( usingSpecialFrame < 1 )
                    {
                        usingSpecial = false;
                        GetComponent<Renderer>().material = normalMaterial;
                        gunSprite.meshRender.material = normalGunMaterial;
                        HeroController.SetAvatarMaterial( playerNum, normalAvatarMaterial );
                        stealthActive = false;
                        gunFrame = 0;
                        ActivateGun();
                        ChangeFrame();
                        return;
                    }

                    sprite.SetLowerLeftPixel( ( 26 + usingSpecialFrame ) * spritePixelWidth, 9 * spritePixelHeight );

                    --usingSpecialFrame;
                }
            }
            else
            {
                DeactivateGun();
                // Put on balaclava
                if ( specialTime > 0 )
                {
                    if ( usingSpecialFrame > 5 )
                    {
                        frame = 0;
                        usingSpecial = false;
                        GetComponent<Renderer>().material = stealthMaterial;
                        gunSprite.meshRender.material = stealthGunMaterial;
                        HeroController.SetAvatarMaterial( playerNum, stealthAvatarMaterial );
                        stealthActive = true;
                        gunFrame = 0;
                        ActivateGun();
                        ChangeFrame();
                        UseSpecial();
                        return;
                    }

                    // Use alternate animation if hanging one armed
                    if ( IsHangingOneArmed() )
                    {
                        sprite.SetLowerLeftPixel( ( 26 + usingSpecialFrame ) * spritePixelWidth, 7 * spritePixelHeight );
                    }
                    else
                    {
                        sprite.SetLowerLeftPixel( ( 26 + usingSpecialFrame ) * spritePixelWidth, 8 * spritePixelHeight );
                    }

                    ++usingSpecialFrame;
                }
                // Take off balaclava
                else
                {

                    if ( usingSpecialFrame < 0 )
                    {
                        frame = 0;
                        usingSpecial = false;
                        GetComponent<Renderer>().material = normalMaterial;
                        gunSprite.meshRender.material = normalGunMaterial;
                        HeroController.SetAvatarMaterial( playerNum, normalAvatarMaterial );
                        stealthActive = false;
                        gunFrame = 0;
                        ActivateGun();
                        ChangeFrame();
                        return;
                    }

                    // Use alternate animation if hanging one armed
                    if ( IsHangingOneArmed() )
                    {
                        sprite.SetLowerLeftPixel( ( 26 + usingSpecialFrame ) * spritePixelWidth, 7 * spritePixelHeight );
                    }
                    else
                    {
                        sprite.SetLowerLeftPixel( ( 26 + usingSpecialFrame ) * spritePixelWidth, 8 * spritePixelHeight );
                    }

                    --usingSpecialFrame;
                }
            }
        }
        #endregion

        // Melee methods

        #region Melee
        protected override void AnimatePunch()
        {
            AnimateMeleeCommon();
            frameRate = 0.03f;
            int num = 25 + Mathf.Clamp( frame, 0, 8 );
            int num2 = 10;
            if ( frame == 5 )
            {
                counter -= 0.0334f;
                counter -= 0.0334f;
                counter -= 0.0334f;
            }
            if ( frame == 3 )
            {
                counter -= 0.0334f;
            }
            sprite.SetLowerLeftPixel( (float)( num * spritePixelWidth ), (float)( num2 * spritePixelHeight ) );
            if ( frame == 3 && !meleeHasHit )
            {
                PerformPunchAttack( true, true );
            }
            if ( currentMeleeType == MeleeType.JetpackPunch && frame >= 4 && frame <= 5 && !meleeHasHit )
            {
                PerformPunchAttack( true, true );
            }
            if ( frame >= 7 )
            {
                frame = 0;
                CancelMelee();
            }
        }

        protected override void PerformPunchAttack( bool shouldTryHitTerrain, bool playMissSound )
        {
            if ( sachelPackCooldown > 0f )
            {
                base.PerformPunchAttack( shouldTryHitTerrain, playMissSound );
                return;
            }
            Unit unit = Map.GeLivingtUnit( playerNum, 8f, 8f, X + (float)( Direction * 6 ), Y + 6f );
            ExplosiveGum proj;
            if ( unit != null )
            {
                proj = ProjectileController.SpawnProjectileLocally( gumPrefab, this, unit.X, unit.Y + 6f, 0f, 0f, false, playerNum, false, false, 0f ) as ExplosiveGum;
                proj.enabled = true;

                sachelPackCooldown = 0.8f;
            }
            else if ( Direction < 0 && Physics.Raycast( new Vector3( X + 6f, Y + 10f, 0f ), Vector3.left, out raycastHit, 16f, groundLayer | fragileLayer ) )
            {
                proj = ProjectileController.SpawnProjectileLocally( gumPrefab, this, X - 6f, Y + 10f, -10f, 10f, false, playerNum, false, false, 0f ) as ExplosiveGum;
                proj.enabled = true;
                sachelPackCooldown = 0.7f;
            }
            else if ( Direction > 0 && Physics.Raycast( new Vector3( X - 6f, Y + 10f, 0f ), Vector3.right, out raycastHit, 12f, groundLayer | fragileLayer ) )
            {
                proj = ProjectileController.SpawnProjectileLocally( gumPrefab, this, X + 6f, Y + 10f, 10f, 10f, false, playerNum, false, false, 0f ) as ExplosiveGum;
                proj.enabled = true;
                sachelPackCooldown = 0.7f;
            }
            else
            {
                base.PerformPunchAttack( shouldTryHitTerrain, playMissSound );
            }
        }

        protected override void ThrowBackMook( Mook mook )
        {
            if ( IsMine )
            {
                ExplosiveGum sachelPack = ProjectileController.SpawnProjectileLocally( gumPrefab, this, mook.X, mook.Y + 10f, transform.localScale.x * 100f + xI * 0.7f, yI, false,
                    playerNum, false, false, 0f ) as ExplosiveGum;
                sachelPack.enabled = true;
                sachelPack.TryStickToUnit( mook, true );
            }
            base.ThrowBackMook( mook );
        }
        #endregion
    }
}
