using System.Collections.Generic;
using UnityEngine;

namespace Utility_Mod
{
    public class TestDummy : Mook
    {
        public TestDummyMode mode = TestDummyMode.Locked;

        public Vector3 spawnPosition;
        public bool showDPSOverlay = true;

        private readonly List<DamageEvent> damageHistory = new List<DamageEvent>();
        private const float dpsWindowSeconds = 5f;

        public float currentDPS { get; private set; }
        public float averageDPS { get; private set; }
        public int totalDamage { get; private set; }
        public int hitCount { get; private set; }
        public int lastHitDamage { get; private set; }
        public int minHitDamage { get; private set; }
        public int maxHitDamage { get; private set; }
        public float firstHitTime { get; private set; }
        public float lastHitTime { get; private set; }
        public float engagementTime { get; private set; }

        private bool needsReset;
        private int baseDamageDepth;
        private bool statsDirty;
        private float lastActivityTime;
        private bool wasPersistent;
        private bool prefabCanTumble;
        private bool prefabCanBackSomersault;

        public void Setup( Vector3 position )
        {
            prefabCanTumble = canTumble;
            prefabCanBackSomersault = canBackSomersault;

            showDPSOverlay = Main.settings.showTestDummyDPS ?? true;
            mode = Main.settings.testDummyDefaultMode;

            health = 1000;
            maxHealth = 1000;
            playerNum = -1;
            invulnerable = false;
            gameObject.layer = LayerMask.NameToLayer( "Units" );
            name = "TestDummy";

            if ( enemyAI != null )
            {
                enemyAI.enabled = false;
            }

            // DWOC runs in Mook.Awake and may have already disabled us if spawned off-camera.
            enabled = true;
            DisableWhenOffCamera dwoc = GetComponent<DisableWhenOffCamera>();
            if ( dwoc != null )
            {
                // Destroy is deferred to end of frame; a surviving Update would re-enable the AI.
                dwoc.enabled = false;
                Destroy( dwoc );
            }

            exitingDoor = false;
            originDoor = null;

            canBeAssasinated = false;
            canBeRevived = false;
            canBeCoveredInAcid = false;
            ApplyTumbleFlags();
            // Mook.Damage's Fire branch sets burnTime only when PanicAI returns true, which ours never does.
            willPanicWhenOnFire = false;
            // Prefab ships this at 2f, already past the quicksand drown threshold.
            quicksandChokeCounter = 0f;

            spawnPosition = position;
            lastActivityTime = Time.time;
            ResetStats();

            if ( gameObject.GetComponent<TestDummyDisplay>() == null )
            {
                gameObject.AddComponent<TestDummyDisplay>();
            }
        }

        private void ApplyTumbleFlags()
        {
            bool free = mode == TestDummyMode.Free;
            canTumble = free && prefabCanTumble;
            canBackSomersault = free && prefabCanBackSomersault;
        }

        protected override void OnDestroy()
        {
            TestDummyManager.activeDummies.Remove( this );
            base.OnDestroy();
        }

        public override void RegisterUnit()
        {
            // The base override also registers with statistics, inflating the level mook total.
            Map.RegisterUnit( this, false );
        }

        public override void Damage( int damage, DamageType damageType, float xI, float yI, int direction, MonoBehaviour damageSender, float hitX, float hitY )
        {
            // GibArea deals OutOfBounds every frame with no sender, while mines send it with themselves as the sender.
            if ( mode != TestDummyMode.Free && damageType == DamageType.OutOfBounds && ( damageSender == null || (object)damageSender == this ) )
            {
                RestoreState();
                needsReset = false;
                return;
            }

            // Self-sent hits are the game re-sending damage it already dealt (landings, wall slams, deferred lumps), except the burn lump.
            bool selfSent = (object)damageSender == this;
            if ( selfSent && mode != TestDummyMode.Free && ( damageType == DamageType.Fall || damageType == DamageType.Knock ) )
            {
                return;
            }
            bool record = damage > 0 && ( !selfSent || damageType == DamageType.Fizzle );
            // Acid never reaches a mook's health.
            if ( damageType == DamageType.Acid )
            {
                record = false;
            }
            // In Free the game defers a Fire hit into the burn lump under this condition, so the lump is the recorded hit.
            if ( mode == TestDummyMode.Free && damageType == DamageType.Fire && !selfSent && canBeSetOnFire && health > 0 && burnDamage <= health * 5 )
            {
                record = false;
            }

            if ( mode == TestDummyMode.Free )
            {
                base.Damage( damage, damageType, xI, yI, direction, damageSender, hitX, hitY );
            }
            else
            {
                // Mook.Damage skins a Knifed unit that fails IsAlive() after the hit.
                int realHealth = health;
                health = damageType == DamageType.Knifed ? damage + 1 : 0;
                try
                {
                    baseDamageDepth++;
                    base.Damage( damage, damageType, xI, yI, direction, damageSender, hitX, hitY );
                }
                finally
                {
                    baseDamageDepth--;
                    health = record ? Mathf.Max( 1, realHealth - damage ) : realHealth;
                }

                // Mook.Damage's Fire branch is gated on health > 0, which the pinned HP skips.
                if ( damageType == DamageType.Fire && canBeSetOnFire )
                {
                    burnTime = Mathf.Clamp( burnTime + 0.1f, 1f, 2f );
                }
            }

            // Vanilla never clears burnDamage after StopBurning, so the next lump would re-send it.
            if ( selfSent && damageType == DamageType.Fizzle )
            {
                burnDamage = 0;
            }

            if ( !record )
            {
                return;
            }

            float now = Time.time;
            if ( hitCount == 0 )
            {
                firstHitTime = now;
                minHitDamage = damage;
                maxHitDamage = damage;
            }
            else
            {
                if ( damage < minHitDamage )
                {
                    minHitDamage = damage;
                }
                if ( damage > maxHitDamage )
                {
                    maxHitDamage = damage;
                }
            }

            damageHistory.Add( new DamageEvent
            {
                timestamp = now,
                damage = damage,
                damageType = damageType,
                position = new Vector3( hitX, hitY, 0 ),
                damageSender = damageSender
            } );

            totalDamage += damage;
            hitCount++;
            lastHitDamage = damage;
            lastHitTime = now;
            statsDirty = true;

            // Map.HitUnits passes knock=false for bullets, so nothing else moves the dummy.
            if ( mode == TestDummyMode.AutoReset && health > 0 && (object)damageSender != this )
            {
                if ( Mathf.Abs( this.xI ) < 50f && Mathf.Abs( xI ) > 1f )
                {
                    this.xI = Mathf.Clamp( this.xI + xI * 0.5f, -200f, 200f );
                }
                if ( Mathf.Abs( this.yI ) < 50f && Mathf.Abs( yI ) > 1f )
                {
                    this.yI = Mathf.Clamp( this.yI + yI * 0.5f, -20000f, 400f );
                }
            }

            needsReset = true;
            lastActivityTime = now;
        }

        public override void Death( float xI, float yI, DamageObject damage )
        {
            // Mook.Damage keeps running after Death returns.
            if ( mode == TestDummyMode.Free )
            {
                base.Death( xI, yI, damage );
            }
        }

        protected override void Gib( DamageType damageType, float xI, float yI )
        {
            if ( mode == TestDummyMode.Free )
            {
                base.Gib( damageType, xI, yI );
                return;
            }

            // Kill planes Gib instead of dealing damage.
            if ( damageType == DamageType.OutOfBounds && baseDamageDepth == 0 )
            {
                RestoreState();
                needsReset = false;
            }
        }

        public override void GibNow( DamageType damageType, float xI, float yI )
        {
            if ( mode == TestDummyMode.Free )
            {
                base.GibNow( damageType, xI, yI );
            }
        }

        public override void Reenable()
        {
            base.Reenable();
            // TestVanDammeAnim's throw path calls Reenable, and Mook.Reenable turns the AI back on.
            if ( enemyAI != null )
            {
                enemyAI.enabled = false;
            }
        }

        public override bool CanBeThrown()
        {
            return mode != TestDummyMode.Locked && base.CanBeThrown();
        }

        public override void Knock( DamageType damageType, float xI, float yI, bool forceTumble )
        {
            if ( mode == TestDummyMode.Locked )
            {
                return;
            }
            base.Knock( damageType, xI, yI, forceTumble );
        }

        protected override void Update()
        {
            base.Update();
            UpdateStats();
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();

            if ( HasTransientActivity() )
            {
                lastActivityTime = Time.time;
                needsReset = true;
            }

            bool persistent = HasPersistentState();
            if ( persistent )
            {
                if ( !wasPersistent )
                {
                    lastActivityTime = Time.time;
                }
                needsReset = true;
            }
            wasPersistent = persistent;

            switch ( mode )
            {
                case TestDummyMode.Locked:
                    RestoreState();
                    needsReset = false;
                    break;

                case TestDummyMode.AutoReset:
                    if ( needsReset && Time.time - lastActivityTime >= Main.settings.testDummyAutoResetDelay )
                    {
                        RestoreState();
                        needsReset = false;
                    }
                    break;

                case TestDummyMode.Free:
                    break;
            }
        }

        private bool HasTransientActivity()
        {
            if ( IsHeldByHero() )
            {
                return true;
            }
            if ( tumbling || backSomersaulting || frontSomersaulting || backTumbling )
            {
                return true;
            }
            // Strung-up and impaled units are parked in actionState Jumping with nothing to clear it.
            if ( actionState != ActionState.Idle && !HasPersistentState() )
            {
                return true;
            }
            if ( Mathf.Abs( xI ) > 0.5f || Mathf.Abs( yI ) > 0.5f )
            {
                return true;
            }
            if ( burnTime > 0f || stunTime > 0f || blindTime > 0f || scaredTime > 0f )
            {
                return true;
            }
            return false;
        }

        private bool IsHeldByHero()
        {
            // TestVanDammeAnim.ThrowBackMook carries a mook by parenting it to the hero.
            return transform.parent != null && transform.parent.GetComponent<TestVanDammeAnim>() != null;
        }

        private bool HasPersistentState()
        {
            if ( transform.parent != null && !IsHeldByHero() )
            {
                return true;
            }
            if ( IsFrozen )
            {
                return true;
            }
            if ( impaledByTransform != null || strungUpBy != null )
            {
                return true;
            }
            // Vanilla never clears isBeingThrown.
            if ( assasinated || disemboweled || decapitated || isBeingThrown )
            {
                return true;
            }
            // Unit.Death parks actionState at Dead and nothing clears it.
            if ( actionState == ActionState.Dead || health <= 0 )
            {
                return true;
            }
            return false;
        }

        public void RestoreState()
        {
            if ( transform.parent != null )
            {
                transform.SetParent( null, true );
            }
            lastParentedToTransform = null;
            onBackOf = null;

            // Map.HitUnits reads unit.X/Y, not transform.
            transform.position = spawnPosition;
            transform.rotation = Quaternion.identity;
            SetXY( spawnPosition.x, spawnPosition.y );

            actionState = ActionState.Idle;
            xI = 0f;
            yI = 0f;
            xIBlast = 0f;
            yIBlast = 0f;

            tumbling = false;
            backSomersaulting = false;
            frontSomersaulting = false;
            backTumbling = false;
            hasTumbled = false;
            fallenTime = 0f;
            backSomersaultFrames = 0;

            holdUpTime = 0f;
            holdLeftTime = 0f;
            holdRightTime = 0f;
            holdDownTime = 0f;
            holdStillTime = 0f;

            UnFreeze();

            stunTime = 0f;
            stunVocalDelay = 0f;
            blindTime = 0f;
            scaredTime = 0f;
            tearGasChoking = false;
            dancingTime = 0f;

            // Clearing burnTime alone makes StopBurning fire with the accumulated burnDamage.
            burnTime = 0f;
            burnDamage = 0;
            burnCounter = 0f;
            fireSpreadCounter = 0f;

            quicksandChokeCounter = 0f;

            // Plasma / shock tick in Mook.Update and self-damage if not zeroed.
            plasmaCounter = 0f;
            plasmaDamage = 0;
            shockCounter = 0f;
            shockDamage = 0;

            isBeingThrown = false;
            catchFriendlyBullets = false;
            temporarilyCatchFriendBullets = false;
            disableCatchFriendBulletsCounter = 0f;

            if ( impalementCollider != null )
            {
                Destroy( impalementCollider );
                impalementCollider = null;
            }
            impaledByTransform = null;
            impaledBy = null;
            impaledDirection = 0;
            useImpaledFrames = false;
            impaledCounter = 0f;
            bloodTime = 0f;
            bloodTimeOut = 0f;

            if ( rope != null )
            {
                Destroy( rope.gameObject );
                rope = null;
            }
            strungUpBy = null;
            strungUpX = 0f;

            assasinated = false;
            assasinatedFrame = 0;
            disemboweled = false;
            disemboweledFrame = 0;
            disembowelHoldFrames = 0;
            decapitated = false;
            decapitationCounter = 0f;
            hasDied = false;
            deathNotificationSent = false;
            hasReportedKill = false;
            hasNotifiedDeathType = false;
            deathType = DeathType.Unassigned;
            deathTime = 0f;

            animatingRevealPosition = false;

            somersaultScreamDelay = 0f;
            if ( fallingSoundSource != null )
            {
                ReusableOneShotSound pooledSound = fallingSoundSource.GetComponent<ReusableOneShotSound>();
                if ( pooledSound != null )
                {
                    pooledSound.Repool();
                }
                else
                {
                    Destroy( fallingSoundSource.gameObject );
                }
                fallingSoundSource = null;
            }

            Renderer r = GetComponent<Renderer>();
            if ( r != null && defaultMaterial != null )
            {
                r.material = defaultMaterial;
            }

            // Mook.Death leaves invulnerable set and TestVanDammeAnim.Death disables the collider and gun sprite, and none of it self-clears.
            invulnerable = false;
            invulnerableTime = 0f;
            Collider deathCollider = GetComponent<Collider>();
            if ( deathCollider != null )
            {
                deathCollider.enabled = true;
            }
            ActivateGun();

            health = maxHealth;
            Rigidbody rb = GetComponent<Rigidbody>();
            if ( rb != null )
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        protected override void GetEnemyMovement()
        {
            // Mook calls this directly, so disabling enemyAI does not stop it.
        }

        protected override void RunFiring()
        {
        }

        protected override void UseFire()
        {
        }

        protected override void UseSpecial()
        {
        }

        protected override void PlayHitSound( float v = 0.4f )
        {
            if ( mode != TestDummyMode.Locked )
            {
                base.PlayHitSound( v );
            }
        }

        protected override void PlayDeathSound()
        {
            if ( mode != TestDummyMode.Locked )
            {
                base.PlayDeathSound();
            }
        }

        protected override void BurnOthers()
        {
        }

        public override void BurnInternal( int damage, int direction )
        {
            // Mook.BurnInternal starts the burn only when PanicAI succeeds, which ours never does.
            burnDamage += damage;
            if ( health > 0 && burnTime <= 0f )
            {
                burnTime = Mathf.Clamp( burnTime + 0.4f, 1f, 2f );
            }
        }

        protected override bool PanicAI( bool forgetPlayer )
        {
            return false;
        }

        protected override bool PanicAI( int direction, bool forgetPlayer )
        {
            return false;
        }

        public override void Panic( bool forgetPlayer )
        {
        }

        public override void Panic( float time, bool forgetPlayer )
        {
        }

        public override void Panic( int direction, float time, bool forgetPlayer )
        {
        }

        public override void Attract( float xTarget, float yTarget )
        {
        }

        public override void Alert( float alertX, float alertY )
        {
        }

        public override void FullyAlert( float x, float y, int playerNum )
        {
        }

        public override void HearSound( float alertX, float alertY )
        {
        }

        protected override void CheckForQuicksand()
        {
        }

        protected override void AnimateFallen()
        {
            if ( mode != TestDummyMode.Locked )
            {
                base.AnimateFallen();
            }
        }

        protected override bool ConstrainToFloor( ref float yIT )
        {
            bool onFloor = base.ConstrainToFloor( ref yIT );
            // The base clears yI only for a jumping, dead or meleeing unit, so a standing one keeps any downward knock.
            if ( onFloor && yI < 0f )
            {
                yI = 0f;
            }
            return onFloor;
        }

        protected override void Land()
        {
            if ( mode == TestDummyMode.Locked )
            {
                tumbling = false;
                backSomersaulting = false;
                frontSomersaulting = false;
                backTumbling = false;
                yI = 0f;
                xI = 0f;
            }
            else
            {
                base.Land();
            }
        }

        public override void CheckDestroyed()
        {
            if ( mode == TestDummyMode.Free )
            {
                base.CheckDestroyed();
            }
        }

        private void UpdateStats()
        {
            float now = Time.time;
            float cutoff = now - dpsWindowSeconds;

            damageHistory.RemoveAll( d => d.timestamp < cutoff );

            int recent = 0;
            for ( int i = 0; i < damageHistory.Count; i++ )
            {
                recent += damageHistory[i].damage;
            }
            currentDPS = recent / dpsWindowSeconds;

            if ( hitCount == 0 )
            {
                engagementTime = 0f;
                averageDPS = 0f;
            }
            else
            {
                engagementTime = Mathf.Max( 0f, lastHitTime - firstHitTime );
                averageDPS = engagementTime > 0f ? totalDamage / engagementTime : 0f;
            }

            if ( statsDirty && hitCount > 0 && now - lastHitTime > Main.settings.testDummyStatsAutoClearDelay )
            {
                ResetStats();
            }
        }

        public void ResetStats()
        {
            damageHistory.Clear();
            currentDPS = 0f;
            averageDPS = 0f;
            totalDamage = 0;
            hitCount = 0;
            lastHitDamage = 0;
            minHitDamage = 0;
            maxHitDamage = 0;
            firstHitTime = 0f;
            lastHitTime = 0f;
            engagementTime = 0f;
            statsDirty = false;
        }

        public void SetMode( TestDummyMode newMode )
        {
            mode = newMode;
            ApplyTumbleFlags();
            // TestVanDammeAnim.Damage stamps deathType whenever HP reads 0, which Locked/AutoReset hits always do.
            deathType = DeathType.Unassigned;
        }

        public void CycleMode()
        {
            switch ( mode )
            {
                case TestDummyMode.Locked: SetMode( TestDummyMode.AutoReset ); break;
                case TestDummyMode.AutoReset: SetMode( TestDummyMode.Free ); break;
                default: SetMode( TestDummyMode.Locked ); break;
            }
        }

        public static string GetModeShortLabel( TestDummyMode mode )
        {
            switch ( mode )
            {
                case TestDummyMode.Locked: return "[Lock]";
                case TestDummyMode.Free: return "[Free]";
                default: return "[Auto]";
            }
        }
    }
}
