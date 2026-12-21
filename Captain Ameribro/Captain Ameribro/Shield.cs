using System.Collections.Generic;
using BroMakerLib;
using BroMakerLib.CustomObjects.Projectiles;
using UnityEngine;

namespace Captain_Ameribro
{
    public class Shield : CustomProjectile
    {
        // General
        public float returnTime = 0.25f;
        protected bool hasReachedApex;
        protected float shieldSpeed;
        public float rotationSpeed = 2.0f;
        protected float hitUnitsDelay;
        protected int hitUnitsCount;
        public bool dropping = false;
        public SphereCollider shieldCollider;
        public float shieldLoopPitchM = 1f;
        protected float collectDelayTime = 0.1f;
        protected float windCounter;
        protected int windCount;
        public float windRotationSpeedM = 1f;
        protected float xStart;
        protected float lastXI;
        public float bounceXM = 0.5f;
        public float bounceYM = 0.33f;
        public float frictionM = 0.5f;
        public float bounceVolumeM = 1.0f;
        public float heightOffGround = 8f;
        protected List<Unit> alreadyHit = new List<Unit>();
        protected const float groundRotationSpeed = -10.0f;
        public TestVanDammeAnim throwingPlayer;
        protected bool shouldBoomerang = true;

        // Charging Variables
        public float shieldCharge = 0f;
        protected const float ChargeReturnScalar = 0.25f;
        public const float ChargeSpeedScalar = 100f;
        protected const int BaseDamage = 3;
        protected int bossDamage = 3;
        protected float knockbackXI = 150;
        protected float knockbackYI = 300;

        // Homing Variables
        protected float targetAngle;
        protected float targetX;
        protected float targetY;
        protected float originalAngle;
        public float seekRange = 75f;
        protected bool foundMook = false;
        protected float originalSpeed;
        protected float seekSpeedCurrent = 2f;
        protected float speed;
        public float seekTurningSpeedLerpM = 5f;
        public float seekTurningSpeedM = 20f;
        protected float angle;
        protected float seekCounter = 0.1f;
        public bool stopSeeking = false;
        protected int bounceCount = 5;
        protected bool startedSnap = false;
        protected float startingThrowX;
        protected float startingThrowY;
        protected Vector3 startingThrowVector;
        protected LayerMask ladderLayer;

        // Custom Trigger Variables
        public bool spawnedByTrigger = false;
        public bool permanentlyGrantShield = false;

        // Sounds
        public AudioClip[] shieldUnitBounce;

        protected override void Awake()
        {
            SpriteWidth = 16;
            SpriteHeight = 16;

            ladderLayer = 1 << LayerMask.NameToLayer( "Ladders" );

            shieldCollider = GetComponent<SphereCollider>();

            if ( DefaultSoundHolder == null )
            {
                DefaultSoundHolder = ( HeroController.GetHeroPrefab( HeroType.BroMax ) as BroMax ).boomerang.soundHolder;
            }

            soundVolume = 0.09f;

            base.Awake();
        }

        public override void PrefabSetup()
        {
            if ( shieldUnitBounce == null )
            {
                shieldUnitBounce = new AudioClip[3];
                shieldUnitBounce[0] = ResourcesController.GetAudioClip( SoundPath, "special1.wav" );
                shieldUnitBounce[1] = ResourcesController.GetAudioClip( SoundPath, "special2.wav" );
                shieldUnitBounce[2] = ResourcesController.GetAudioClip( SoundPath, "special3.wav" );
            }
        }

        public override void Fire( float x, float y, float xI, float yI, float _zOffset, int playerNum, MonoBehaviour FiredBy )
        {
            shieldSpeed = xI;
            if ( xI > 0f )
            {
                rotationSpeed *= -1f;
            }
            shieldCollider.transform.parent = transform.parent;

            //Calling projectile base fire
            //base.Fire( x, y, X, yI, _zOffset, playerNum, FiredBy);
            t = Time.deltaTime;
            damageInternal = damage;
            fullLife = life;
            fullDamage = damage;
            SetXY( x, y );
            this.xI = xI;
            this.yI = yI;

            // Init targetting variables
            speed = Mathf.Abs( this.xI );
            bounceCount = 5;

            originalSpeed = speed;
            if ( xI > 0f )
            {
                angle = 1.57079637f;
            }
            else
            {
                angle = -1.57079637f;
            }
            targetAngle = angle;
            originalAngle = angle;

            this.playerNum = playerNum;
            SetPosition();
            SetRotation();
            firedBy = FiredBy;
            Vector3 vector = new Vector3( xI, yI, 0f );
            startProjectileSpeed = vector.magnitude;
            if ( playerNum >= 0 && playerNum <= 3 )
            {
                ScaleProjectileWithPerks component = GetComponent<ScaleProjectileWithPerks>();
                component?.Setup( this );
            }
            CheckSpawnPoint();
            zOffset = _zOffset;
            CheckFriendlyFireMaterial();
            // End projectile base fire

            gameObject.AddComponent<AudioSource>();
            GetComponent<AudioSource>().playOnAwake = false;
            GetComponent<AudioSource>().rolloffMode = AudioRolloffMode.Linear;
            GetComponent<AudioSource>().minDistance = 100f;
            GetComponent<AudioSource>().dopplerLevel = 0.02f;
            GetComponent<AudioSource>().maxDistance = 220f;
            GetComponent<AudioSource>().spatialBlend = 1f;
            GetComponent<AudioSource>().volume = soundVolume;
            GetComponent<AudioSource>().loop = true;
            GetComponent<AudioSource>().clip = soundHolder.specialSounds[Random.Range( 0, soundHolder.specialSounds.Length )];
            GetComponent<AudioSource>().Play();
            Sound.GetInstance().PlaySoundEffectAt( soundHolder.effortSounds, 0.4f, transform.position, 1.15f + Random.value * 0.1f, true, false, false, 0f );
            xStart = x - Mathf.Sign( xI ) * 48f;
            lastXI = xI;
        }

        public void Setup( TestVanDammeAnim player, float currentSpecialCharge = 0f, bool enableBoomerang = true )
        {
            throwingPlayer = player;
            shouldBoomerang = enableBoomerang;

            shieldCharge = currentSpecialCharge;

            damageType = DamageType.Crush;

            damage = BaseDamage + (int)System.Math.Round( BaseDamage * currentSpecialCharge );

            damageInternal = damage;
            fullDamage = damage;
            bossDamage = 3 * damage + 4;

            knockbackXI = knockbackXI + knockbackXI * currentSpecialCharge;
            knockbackYI = knockbackYI + knockbackYI * currentSpecialCharge;

            if ( throwingPlayer != null )
            {
                startingThrowX = throwingPlayer.X;
                startingThrowY = throwingPlayer.Y;
                startingThrowVector = throwingPlayer.transform.position;
            }
            else
            {
                startingThrowX = 0f;
                startingThrowY = 0f;
                startingThrowVector = Vector3.zero;
            }

            transform.eulerAngles = new Vector3( 0f, 0f, 0f );

            enabled = true;

            returnTime += ChargeReturnScalar * shieldCharge;
        }

        protected override void CheckSpawnPoint()
        {
            Collider[] array = Physics.OverlapSphere( new Vector3( X, Y, 0f ), 5f, groundLayer );
            if ( array.Length > 0 )
            {
                MakeEffects( false, X, Y, false, raycastHit.normal, raycastHit.point );
                for ( int i = 0; i < array.Length; i++ )
                {
                    ProjectileApplyDamageToBlock( array[i].gameObject, damageInternal, damageType, xI, yI );
                }
                returnTime = 0f;
                xI = 0f;
            }
            RegisterProjectile();
            CheckReturnZones();
            if ( ( canReflect && playerNum >= 0 && horizontalProjectile && Physics.Raycast( new Vector3( X - Mathf.Sign( xI ) * projectileSize * 2f, Y, 0f ),
                    new Vector3( xI, yI, 0f ), out raycastHit, projectileSize * 3f, barrierLayer ) ) || ( !horizontalProjectile && Physics.Raycast( new Vector3( X, Y, 0f ),
                    new Vector3( xI, yI, 0f ), out raycastHit, projectileSize + startProjectileSpeed * t, barrierLayer ) ) )
            {
                ReflectProjectile( raycastHit );
            }
            else if ( ( canReflect && playerNum < 0 && horizontalProjectile && Physics.Raycast( new Vector3( X - Mathf.Sign( xI ) * projectileSize * 2f, Y, 0f ),
                         new Vector3( xI, yI, 0f ), out raycastHit, projectileSize * 3f, friendlyBarrierLayer ) ) || ( !horizontalProjectile &&
                                                                                                                       Physics.Raycast( new Vector3( X, Y, 0f ),
                                                                                                                           new Vector3( xI, yI, 0f ), out raycastHit,
                                                                                                                           projectileSize + startProjectileSpeed * t,
                                                                                                                           friendlyBarrierLayer ) ) )
            {
                ReflectProjectile( raycastHit );
            }
            CheckSpawnPointFragile();
        }

        protected override void RunProjectile( float t )
        {
            base.RunProjectile( t ); // Calls move projectile
            returnTime -= t;
            collectDelayTime -= t;

            if ( returnTime <= 0f && !dropping )
            {
                if ( Y < -50 )
                {
                    ReturnShield( firedBy );
                }
                if ( shouldBoomerang )
                {
                    if ( !hasReachedApex && speed < 0.5 * originalSpeed ) // Shield has slowed down enough to be considered at Apex
                    {
                        hasReachedApex = true;

                        seekTurningSpeedLerpM = 3f;
                        seekTurningSpeedM = 20f;
                        seekSpeedCurrent = seekTurningSpeedM / 10;

                        BeginReturnSeek();


                    }
                    else if ( hasReachedApex )
                    {
                        ReturnSeek();
                    }
                    CheckReturnShield();
                }
                else if ( !shouldBoomerang )
                {
                    StartDropping();
                }
                if ( shouldBoomerang && hasReachedApex ) // Check if shield should start snapping
                {
                    if ( !startedSnap && Vector3.Distance( transform.position, throwingPlayer.transform.position ) < 100 )
                    {
                        startedSnap = true;
                        seekTurningSpeedLerpM = 60f;
                        seekTurningSpeedM = 20f;
                    }
                }
            }
            if ( !dropping )
            {
                float num = 140f + Mathf.Abs( xI ) * 0.5f;
                if ( speed != 0f && Time.timeScale > 0f )
                {
                    float pitch = Mathf.Clamp( num / Mathf.Abs( speed ) * 1.2f * shieldLoopPitchM, 0.5f * shieldLoopPitchM, 1f * shieldLoopPitchM ) * Time.timeScale;
                    GetComponent<AudioSource>().pitch = pitch;
                }
                transform.Rotate( 0f, 0f, num * rotationSpeed * t, Space.Self );

                windCounter += t;
                if ( windCounter > 0.0667f )
                {
                    windCount++;
                    windCounter -= 0.0667f;
                    EffectsController.CreateBoomerangWindEffect( X, Y, 5f, 0f, 0f, transform, 0f, (float)( windCount * 27 ) * rotationSpeed );
                }
            }
            else
            {
                transform.Rotate( 0f, 0f, rotationSpeed * t, Space.Self );
                CheckReturnShield();
            }
            if ( Mathf.Sign( lastXI ) != Mathf.Sign( xI ) )
            {
                alreadyHit.Clear();
            }
            lastXI = xI;
        }

        // Handles figuring out where the Shield should return to
        protected void BeginReturnSeek()
        {
            foundMook = true;
            targetX = throwingPlayer.X;
            targetY = throwingPlayer.Y + throwingPlayer.height + 5;

            float y = targetX - X;
            float x = targetY - Y;
            targetAngle = Math.GetAngle( x, y );

            DetermineReturnAngle( throwingPlayer.transform.position );
        }

        protected void ReturnSeek()
        {
            CalculateSeek( throwingPlayer.X, throwingPlayer.Y );
        }

        // Check whether there are blocks above / below to determine whether shield needs to return in a straight line or if it can circle around
        protected void DetermineReturnAngle( Vector3 playerPos )
        {
            bool above = false, below = false;
            float distanceBelow, distanceAbove;
            // Check below shield
            if ( Physics.Raycast( new Vector3( X, Y, 0f ), Vector3.down, out raycastHit, 100f, groundLayer ) )
            {
                distanceBelow = Vector3.Distance( transform.position, raycastHit.point );
                below = distanceBelow < 100;
            }
            // Check above shield
            if ( Physics.Raycast( new Vector3( X, Y, 0f ), Vector3.up, out raycastHit, 100f, groundLayer ) )
            {
                distanceAbove = Vector3.Distance( transform.position, raycastHit.point );
                above = distanceAbove < 100;
            }

            // We check the terrain around the player in case the shield entered an area with no ground above or below
            if ( Physics.Raycast( playerPos, Vector3.down, out raycastHit, 100f, groundLayer ) )
            {
                distanceBelow = Vector3.Distance( playerPos, raycastHit.point );
                below = below || distanceBelow < 50;
            }
            if ( Physics.Raycast( playerPos, Vector3.down, out raycastHit, 100f, ladderLayer ) )
            {
                distanceBelow = Vector3.Distance( playerPos, raycastHit.point );
                below = below || distanceBelow < 50;
            }

            if ( Physics.Raycast( playerPos, Vector3.up, out raycastHit, 100f, groundLayer ) )
            {
                distanceAbove = Vector3.Distance( playerPos, raycastHit.point );
                if ( distanceAbove < 100 )
                {
                    above = below = true;
                }
            }
            if ( Physics.Raycast( playerPos, Vector3.up, out raycastHit, 100f, ladderLayer ) )
            {
                distanceAbove = Vector3.Distance( playerPos, raycastHit.point );
                if ( distanceAbove < 100 )
                {
                    above = below = true;
                }
            }

            // Blocks above and below, or path to player is blocked, or shield is already heading towards player, so return shield straight
            if ( ( below && above ) || Mathf.Sign( xI ) == Mathf.Sign( playerPos.x - X ) )
            {
                angle = targetAngle;
            }
            else if ( below ) // Blocks below return shield up
            {
                Vector3 currentPlayerPos = playerPos;
                currentPlayerPos.y += throwingPlayer.height + 2;
                Vector3 direction = currentPlayerPos - transform.position;

                // Check if anything is in the way between area above shield and player
                if ( Physics.Raycast( transform.position + new Vector3( 0, 30, 0 ), direction, out raycastHit, Vector3.Distance( transform.position, currentPlayerPos ),
                        groundLayer ) )
                {
                    angle = targetAngle;
                }
                else
                {
                    if ( xI > 0 ) // Right
                    {
                        angle -= Mathf.PI / 4;
                    }
                    else if ( xI < 0 ) // Left
                    {
                        angle += Mathf.PI / 4;
                    }
                }
            }
            else if ( above ) // Blocks above return shield down
            {
                Vector3 currentPlayerPos = playerPos;
                currentPlayerPos.y += throwingPlayer.height + 2;
                Vector3 direction = currentPlayerPos - transform.position;

                // Check if anything is in the way between area below shield and player
                if ( Physics.Raycast( transform.position - new Vector3( 0, 30, 0 ), direction, out raycastHit, Vector3.Distance( transform.position, currentPlayerPos ),
                        groundLayer ) )
                {
                    angle = targetAngle;
                }
                else
                {
                    if ( xI > 0 ) // Right
                    {
                        angle += Mathf.PI / 4;
                    }
                    else if ( xI < 0 ) // Left
                    {
                        angle -= Mathf.PI / 4;
                    }
                }

            }
        }

        // Called by RunProjectile Base method
        protected override void MoveProjectile()
        {
            if ( !stopSeeking && !dropping )
            {
                RunSeeking();
                if ( targetAngle > angle + 3.14159274f )
                {
                    angle += 6.28318548f;
                }
                else if ( targetAngle < angle - 3.14159274f )
                {
                    angle -= 6.28318548f;
                }
                if ( reversing )
                {
                    if ( IsHeldByZone() )
                    {
                        speed *= 1f - t * 8f;
                    }
                    else
                    {
                        speed = Mathf.Lerp( speed, originalSpeed, t * 8f );
                    }
                }
                else if ( returnTime >= 0f || hasReachedApex ) // If moving forward or towards player and hasn't reached return time
                {
                    speed = Mathf.Lerp( speed, originalSpeed, t * 10f );
                }
                else if ( shouldBoomerang )
                {
                    speed = Mathf.Lerp( speed, 0, t * 10f );
                }
                else
                {
                    speed *= 1f - t * 0.5f;
                }
                if ( !dropping )
                {
                    seekSpeedCurrent = Mathf.Lerp( seekSpeedCurrent, seekTurningSpeedM, seekTurningSpeedLerpM * t );
                    angle = Mathf.Lerp( angle, targetAngle, t * seekSpeedCurrent );
                    Vector2 vector = Math.Point2OnCircle( angle, speed );
                    xI = vector.x;
                    yI = vector.y;
                }
                else
                {
                    xI *= 1f - t * 0.3f;
                }
            }

            base.MoveProjectile();
            shieldCollider.transform.position = transform.position;
            if ( dropping )
            {
                // If the shield was spawned by a trigger, ensure it doesn't fall through the ground while offscreen
                if ( spawnedByTrigger && !SortOfFollow.IsItSortOfVisible( transform.position ) )
                {
                    xI = yI = 0;
                }
                else
                {
                    ApplyGravity();
                }
            }
        }

        protected void RunSeeking()
        {
            if ( !IsHeldByZone() )
            {
                seekCounter += t;
                if ( seekCounter > 0.1f )
                {
                    seekCounter -= 0.03f;
                    CalculateSeek();
                }
            }
        }

        protected void CalculateSeek( float manualTargetX, float manualTargetY )
        {
            foundMook = true;
            targetX = manualTargetX;
            targetY = manualTargetY + throwingPlayer.height + 2;

            float y = targetX - X;
            float x = targetY - Y;
            targetAngle = Math.GetAngle( x, y );
        }

        protected void CalculateSeek()
        {
            if ( !foundMook )
            {
                Unit nearestVisibleUnitDamagebleBy = Map.GetNearestVisibleUnitDamagebleBy( playerNum, (int)seekRange, X, Y, false );
                // Check that we found a unit, it hasn't already been hit, and it is in the direction the shield is traveling.
                if ( nearestVisibleUnitDamagebleBy != null && nearestVisibleUnitDamagebleBy.gameObject.activeInHierarchy && !alreadyHit.Contains( nearestVisibleUnitDamagebleBy ) &&
                     Mathf.Sign( nearestVisibleUnitDamagebleBy.X - X ) == Mathf.Sign( xI ) )
                {
                    foundMook = true;
                    targetX = nearestVisibleUnitDamagebleBy.X;
                    targetY = nearestVisibleUnitDamagebleBy.Y + throwingPlayer.height + 4;
                }
                else
                {
                    targetX = X + xI;
                    targetY = Y + yI;
                }
            }
            float y = targetX - X;
            float x = targetY - Y;
            targetAngle = Math.GetAngle( x, y );
        }

        protected override void HitProjectiles()
        {
            if ( Map.HitProjectiles( playerNum, damageInternal, damageType, projectileSize, X, Y, xI, yI, 0.1f ) )
            {
                MakeEffects( false, X, Y, false, raycastHit.normal, raycastHit.point );
            }
        }

        protected override bool HitWalls()
        {
            if ( xI < 0f )
            {
                if ( Physics.Raycast( new Vector3( X + 4f, Y + 4f, 0f ), Vector3.left, out raycastHit, 6f + heightOffGround, groundLayer ) ||
                     Physics.Raycast( new Vector3( X + 4f, Y - 4f, 0f ), Vector3.left, out raycastHit, 6f + heightOffGround, groundLayer ) )
                {
                    collectDelayTime = 0f;
                    if ( Mathf.Abs( xI ) > Mathf.Abs( shieldSpeed ) * 0.33f && !hasReachedApex )
                    {
                        EffectsController.CreateSuddenSparkShower( raycastHit.point.x + raycastHit.normal.x * 3f, raycastHit.point.y + raycastHit.normal.y * 3f, sparkCount / 2, 2f,
                            40f + Random.value * 80f, raycastHit.normal.x * ( 100f + Random.value * 210f ), raycastHit.normal.y * 120f + ( -60f + Random.value * 350f ), 0.2f );
                    }
                    float bounceMultiplier = dropping ? 0.3f : 1f;
                    xI *= -bounceXM * bounceMultiplier;
                    if ( raycastHit.collider.gameObject.GetComponent<Block>() != null && !hasReachedApex ) // Hit a block / wall
                    {
                        raycastHit.collider.gameObject.GetComponent<Block>().Damage( new DamageObject( 2, DamageType.Knock, xI, yI, X, Y, this ) );

                        HitBlock( raycastHit );
                    }
                    else if ( raycastHit.collider.gameObject.GetComponent<BossBlockPiece>() != null && !hasReachedApex ) // Hit boss block
                    {
                        raycastHit.collider.gameObject.GetComponent<BossBlockPiece>().Damage( new DamageObject( bossDamage, DamageType.Knock, xI, yI, X, Y, this ) );

                        HitBlock( raycastHit );
                    }
                    else if ( raycastHit.collider.gameObject.GetComponent<BossBlockWeapon>() != null && !hasReachedApex ) // Hit boss weapon
                    {
                        raycastHit.collider.gameObject.GetComponent<BossBlockWeapon>().Damage( new DamageObject( bossDamage, DamageType.Knock, xI, yI, X, Y, this ) );

                        HitBlock( raycastHit );
                    }
                    else if ( !hasReachedApex ) // Hit helicopter / certain boss blocks
                    {
                        HitBlock( raycastHit );

                        ProjectileApplyDamageToBlock( raycastHit.collider.gameObject, bossDamage, damageType, xI, yI );
                    }
                    if ( !hasReachedApex )
                    {
                        PlayBounceSoundWall();
                    }
                }
            }
            else if ( xI > 0f && ( Physics.Raycast( new Vector3( X - 4f, Y + 4f, 0f ), Vector3.right, out raycastHit, 4f + heightOffGround, groundLayer ) ||
                                   Physics.Raycast( new Vector3( X - 4f, Y - 4f, 0f ), Vector3.right, out raycastHit, 4f + heightOffGround, groundLayer ) ) )
            {
                collectDelayTime = 0f;
                if ( Mathf.Abs( xI ) > Mathf.Abs( shieldSpeed ) * 0.33f && !hasReachedApex )
                {
                    EffectsController.CreateSuddenSparkShower( raycastHit.point.x + raycastHit.normal.x * 3f, raycastHit.point.y + raycastHit.normal.y * 3f, sparkCount / 2, 2f,
                        40f + Random.value * 80f, raycastHit.normal.x * ( 100f + Random.value * 210f ), raycastHit.normal.y * 120f + ( -60f + Random.value * 350f ), 0.2f );
                }
                xI *= -bounceXM;
                if ( raycastHit.collider.gameObject.GetComponent<Block>() != null && !hasReachedApex ) // Hit a block / wall
                {
                    raycastHit.collider.gameObject.GetComponent<Block>().Damage( new DamageObject( 2, DamageType.Knock, xI, yI, X, Y, this ) );

                    HitBlock( raycastHit );
                }
                else if ( raycastHit.collider.gameObject.GetComponent<BossBlockPiece>() != null && !hasReachedApex ) // Hit boss block
                {
                    raycastHit.collider.gameObject.GetComponent<BossBlockPiece>().Damage( new DamageObject( bossDamage, DamageType.Knock, xI, yI, X, Y, this ) );

                    HitBlock( raycastHit );
                }
                else if ( raycastHit.collider.gameObject.GetComponent<BossBlockWeapon>() != null && !hasReachedApex ) // Hit boss weapon
                {
                    raycastHit.collider.gameObject.GetComponent<BossBlockWeapon>().Damage( new DamageObject( bossDamage, DamageType.Knock, xI, yI, X, Y, this ) );

                    HitBlock( raycastHit );
                }
                else if ( !hasReachedApex )
                {
                    HitBlock( raycastHit );

                    ProjectileApplyDamageToBlock( raycastHit.collider.gameObject, bossDamage, damageType, xI, yI );
                }
                if ( !hasReachedApex )
                {
                    PlayBounceSoundWall();
                }
            }
            if ( dropping )
            {
                if ( yI < 0f )
                {
                    if ( Physics.Raycast( new Vector3( X, Y + 6f, 0f ), Vector3.down, out raycastHit, 6f + heightOffGround - yI * t, groundLayer ) )
                    {
                        stopSeeking = true;

                        if ( raycastHit.collider.gameObject.GetComponent<Block>() != null && yI < -30f )
                        {
                            raycastHit.collider.gameObject.GetComponent<Block>().Damage( new DamageObject( 0, DamageType.Knock, xI, yI, X, Y, this ) );
                        }
                        xI *= frictionM;
                        if ( yI < -40f )
                        {
                            float vertBounceMultiplier = dropping ? 0.4f : 1f;
                            yI *= -bounceYM * vertBounceMultiplier;
                        }
                        else
                        {
                            yI = 0f;
                            Y = raycastHit.point.y + heightOffGround;
                        }
                        rotationSpeed = groundRotationSpeed * xI;
                        PlayBounceSoundWall();
                    }
                }
                else if ( yI > 0f && Physics.Raycast( new Vector3( X, Y - 6f, 0f ), Vector3.up, out raycastHit, 6f + heightOffGround + yI * t, groundLayer ) )
                {
                    stopSeeking = true;
                    if ( raycastHit.collider.gameObject.GetComponent<Block>() != null )
                    {
                        raycastHit.collider.gameObject.GetComponent<Block>().Damage( new DamageObject( 0, DamageType.Knock, xI, yI, X, Y, this ) );
                    }
                    float vertBounceMultiplier = dropping ? 0.4f : 1f;
                    yI *= -( bounceYM + 0.1f ) * vertBounceMultiplier;
                    PlayBounceSoundWall();
                    rotationSpeed = groundRotationSpeed * xI;
                }
            }
            return true;
        }

        protected void HitBlock( RaycastHit raycastHit )
        {
            // Calculate new angle
            Bounce( raycastHit );

            if ( returnTime > 0f ) // Hasn't started returning
            {
                returnTime = 0f;
            }

            --bounceCount;
        }

        // Fix AssMouthOrifice and other doodads destroying shield
        protected override void RunDamageBackground( float t )
        {
            if ( !damagedBackground )
            {
                damageBackgroundCounter += t;
                if ( damageBackgroundCounter > 0f )
                {
                    damageBackgroundCounter -= t * 2f;
                    if ( Map.DamageDoodads( damageInternal, damageType, X, Y, xI, yI, projectileSize, playerNum, out _, this ) )
                    {
                        damagedBackground = true;
                        EffectsController.CreateEffect( flickPuff, X, Y );
                    }
                    if ( affectScenery && Map.PassThroughScenery( X, Y, xI, yI ) )
                    {
                        damageBackgroundCounter -= 0.33f;
                    }
                }
            }
        }

        public void StartDropping()
        {
            dropping = true;
            collectDelayTime = 0f;
            rotationSpeed = groundRotationSpeed * xI;
            GetComponent<AudioSource>().Stop();
            shieldCollider.enabled = false;
            stopSeeking = true;
        }

        protected void PlayBounceSoundWall()
        {
            float num = Mathf.Abs( xI ) + Mathf.Abs( yI );
            if ( num > 33f )
            {
                float num2 = num / 210f;
                float num3 = 0.05f + Mathf.Clamp( num2 * num2, 0f, 0.25f );

                if ( dropping )
                {
                    float speedRatio = Mathf.Clamp01( num / 300f );
                    num3 *= speedRatio * 0.5f;
                }

                Sound.GetInstance().PlaySoundEffectAt( shieldUnitBounce, num3 * bounceVolumeM, transform.position, 1f, true, false, false, 0f );
            }
        }

        protected void PlayBounceSoundUnit()
        {
            float num = Mathf.Abs( xI ) + Mathf.Abs( yI );
            if ( num > 33f )
            {
                float num2 = num / 210f;
                float num3 = 0.05f + Mathf.Clamp( num2 * num2, 0f, 0.25f );

                if ( dropping )
                {
                    float speedRatio = Mathf.Clamp01( num / 300f );
                    num3 *= speedRatio * 0.5f;
                }

                //Sound.GetInstance().PlaySoundEffectAt(this.soundHolder.hitSounds[CaptainAmeribro.hitSound], num3 * this.bounceVolumeM, base.transform.position, 1f, true, false, false, 0f);
                Sound.GetInstance().PlaySoundEffectAt( shieldUnitBounce, num3 * bounceVolumeM, transform.position, 1f, true, false, false, 0f );
            }
        }

        protected override void RunLife()
        {
        }

        protected override void Bounce( RaycastHit raycastHit )
        {
            if ( returnTime > 0f )
            {
                xI = 0f;
                returnTime = 0f;
            }

            Vector3 curAngle = new Vector3( Math.Cos( angle ), Math.Sin( angle ), 0 );
            Vector3 bounceAngle = curAngle - 2 * Vector3.Dot( curAngle, raycastHit.normal ) * raycastHit.normal;
            angle = Mathf.Atan( bounceAngle.y / bounceAngle.x );
            targetAngle = angle;
            speed = 0.9f * speed;
            Vector2 vector = Math.Point2OnCircle( angle, speed );
            xI = vector.x;
            yI = vector.y;
            foundMook = false;
        }

        protected override void HitUnits()
        {
            if ( dropping && Mathf.Abs( xI ) < 10f && Mathf.Abs( yI ) < 10f )
            {
                return;
            }

            if ( hitUnitsDelay > 0f )
            {
                hitUnitsDelay -= t;
            }
            else
            {
                if ( reversing || hasReachedApex )
                {
                    if ( Map.HitLivingUnits( this, playerNum, damageInternal, damageType, projectileSize, projectileSize, X, Y, Mathf.Sign( xI ) * knockbackXI, knockbackYI, true,
                            true, true, false ) )
                    {
                        PlayBounceSoundUnit();
                        MakeEffects( false, X, Y, false, raycastHit.normal, raycastHit.point );
                        hitUnitsDelay = 0.0667f;

                        hitUnitsCount++;
                    }
                }
                else if ( Map.HitUnits( firedBy, playerNum, damageInternal, 1, damageType, projectileSize, projectileSize * 1.3f, X, Y, Mathf.Sign( xI ) * knockbackXI, knockbackYI,
                             true, true, true, alreadyHit, false, true ) )
                {
                    PlayBounceSoundUnit();
                    MakeEffects( false, X, Y, false, raycastHit.normal, raycastHit.point );
                    hitUnitsDelay = 0.0667f;
                    hitUnitsCount++;

                    if ( !hasReachedApex )
                    {
                        foundMook = false;

                        angle = originalAngle;
                        targetAngle = originalAngle;
                    }
                }
            }
        }

        protected override void HitWildLife()
        {
        }

        protected void CheckReturnShield()
        {
            if ( collectDelayTime <= 0f || hitUnitsCount > 2 )
            {
                // If throwing player is still alive only return to them
                if ( firedBy != null && throwingPlayer.health > 0 )
                {
                    float f = firedBy.transform.position.x - X;
                    float f2 = firedBy.transform.position.y + 10f - Y;
                    if ( Mathf.Abs( f ) < 9f && Mathf.Abs( f2 ) < 14f )
                    {
                        if ( this != null )
                        {
                            ReturnShield( firedBy );
                        }
                    }
                }
                // Return to any player
                else
                {
                    for ( int i = 0; i < HeroController.players.Length; ++i )
                    {
                        if ( HeroController.players[i] != null && HeroController.players[i].IsAliveAndSpawnedHero() )
                        {
                            TestVanDammeAnim character = HeroController.players[i].character;
                            float f = character.transform.position.x - X;
                            float f2 = character.transform.position.y + 10f - Y;
                            if ( Mathf.Abs( f ) < 9f && Mathf.Abs( f2 ) < 14f )
                            {
                                if ( this != null )
                                {
                                    ReturnShield( character );
                                }
                            }
                        }
                    }
                }
            }
        }

        private void ReturnShield( MonoBehaviour receiver )
        {
            if ( receiver is CaptainAmeribro captainAmeribro )
            {
                // Only play return animation if finished startup and sprites have loaded
                if ( captainAmeribro.finishedStartup )
                {
                    captainAmeribro.ReturnShield( this );
                }
                else
                {
                    captainAmeribro.caughtShieldFromPrevious = true;
                    ReturnShieldSilent();
                }
            }
            else if ( receiver is TestVanDammeAnim character )
            {
                CustomPockettedSpecial.AddPockettedSpecial( character, new PockettedShield() );
            }
            if ( dropping )
            {
                EffectsController.CreatePuffDisappearEffect( X, Y + 2f, 0f, 0f );
            }

            // If spawned by trigger, grant 
            if ( spawnedByTrigger && permanentlyGrantShield )
            {
                RocketLib.CustomTriggers.CustomTriggerStateManager.SetDuringLevel( "Captain Ameribro Grant Shield", true );
            }

            Sound.GetInstance().PlaySoundEffectAt( soundHolder.powerUp, 0.7f, transform.position, 0.95f + Random.value * 0.1f, true, false, false, 0f );
            DeregisterProjectile();
            Destroy( gameObject );
        }

        public void ReturnShieldSilent()
        {
            DeregisterProjectile();
            Destroy( gameObject );
        }

        protected virtual void ApplyGravity()
        {
            yI -= 600f * t;
        }

        public override void Death()
        {
        }
    }
}
