using BroMakerLib;
using BroMakerLib.CustomObjects.Projectiles;
using UnityEngine;

namespace RJBrocready
{
    public class Dynamite : CustomGrenade
    {
        protected float flashCounter = 0f;
        protected float flashRate = 0.03f;
        protected int flashFrame = 0;
        protected bool flashReversing = false;
        private Rigidbody rigidbody;
        public AudioClip explosionSound;

        protected override void Awake()
        {
            if ( DefaultSoundHolder == null )
            {
                DefaultSoundHolder = HeroController.GetHeroPrefab( HeroType.McBrover ).projectile.soundHolder;
                SpritePixelDimensions = new Vector2( 16f, 16f );
                spriteWidth = 18;
                spriteHeight = 22;
            }

            base.Awake();

            // Setup Variables
            bounceM = 0.3f;
            disabledAtStart = false;
            shrink = false;
            trailType = TrailType.None;
            lifeLossOnBounce = false;
            deathOnBounce = false;
            destroyInsideWalls = false;
            rotateAtRightAngles = false;
            fades = false;
            fadeUVs = false;
            useAngularFriction = true;
            shrapnelControlsMotion = false;
        }

        public override void PrefabSetup()
        {
            explosionSound = ResourcesController.GetAudioClip( SoundPath, "dynamiteExplosion.wav" );
        }

        public override void ThrowGrenade( float XI, float YI, float newX, float newY, int _playerNum )
        {
            enabled = true;
            transform.parent = null;
            SetXY( newX, newY );
            if ( Mathf.Abs( XI ) > 100 )
            {
                xI = Mathf.Sign( XI ) * 300f;
                yI = 250f;
            }
            else
            {
                xI = XI;
                yI = YI;
            }

            playerNum = _playerNum;
            rigidbody.position = new Vector3( newX, newY );
            if ( Mathf.Abs( xI ) > 100 )
            {
                rI = -Mathf.Sign( xI ) * Random.Range( 20, 25 );
            }
            else
            {
                rI = -Mathf.Sign( xI ) * Random.Range( 10, 15 );
            }
            rigidbody.AddForce( new Vector3( xI, yI, 0f ), ForceMode.VelocityChange );
            rigidbody.AddTorque( new Vector3( 0f, 0f, rI ), ForceMode.VelocityChange );
            SetMinLife( 0.7f );
        }

        public override void Launch( float newX, float newY, float xI, float yI )
        {
            if ( this == null )
            {
                return;
            }
            SetXY( newX, newY );
            this.xI = xI;
            this.yI = yI;
            r = 0;
            life = 2f;
            startLife = life;
            if ( sprite != null )
            {
                spriteWidth = sprite.width;
                spriteHeight = sprite.height;
            }
            spriteWidthI = -spriteWidth / life * 1f;
            spriteHeightI = -spriteHeight / life * 1f;
            if ( Mathf.Abs( xI ) > 100 )
            {
                rI = -Mathf.Sign( xI ) * Random.Range( 20, 25 );
            }
            else
            {
                rI = -Mathf.Sign( xI ) * Random.Range( 10, 15 );
            }
            SetPosition();
            if ( !shrapnelControlsMotion && GetComponent<Rigidbody>() == null )
            {
                BoxCollider boxCollider = gameObject.GetComponent<BoxCollider>();
                if ( boxCollider == null )
                {
                    boxCollider = gameObject.AddComponent<BoxCollider>();
                }
                boxCollider.size = new Vector3( 20, 6, 6f );
                rigidbody = gameObject.AddComponent<Rigidbody>();
                rigidbody.AddForce( new Vector3( xI, yI, 0f ), ForceMode.VelocityChange );
                rigidbody.constraints = (RigidbodyConstraints)56;
                rigidbody.maxAngularVelocity = float.MaxValue;
                rigidbody.AddTorque( new Vector3( 0f, 0f, rI ), ForceMode.VelocityChange );
                rigidbody.drag = 0.8f;
                rigidbody.angularDrag = 0.1f;
                rigidbody.mass = 200;
                Quaternion rotation = rigidbody.rotation;
                rotation.eulerAngles = new Vector3( 0f, 0f, 90f );
                rigidbody.rotation = rotation;
            }
            enabled = true;
            lastTrailX = newX;
            lastTrailY = newY;
            if ( Map.InsideWall( newX, newY, size, false ) )
            {
                if ( xI > 0f && !Map.InsideWall( newX - 8f, newY, size, false ) )
                {
                    float num = 8f;
                    float num2 = 0f;
                    bool flag = false;
                    bool flag2 = false;
                    if ( Map.ConstrainToBlocks( this, newX - 8f, newY, size, ref num, ref num2, ref flag, ref flag2, false ) )
                    {
                        newX = newX - 8f + num;
                        newY += num2;
                    }
                    xI = -xI * 0.6f;
                }
                else if ( xI > 0f )
                {
                    float num3 = xI * 0.03f;
                    float num4 = yI * 0.03f;
                    bool bounceX = false;
                    bool bounceY = false;
                    if ( Map.ConstrainToBlocks( this, newX, newY, size, ref num3, ref num4, ref bounceX, ref bounceY, false ) )
                    {
                        Bounce( bounceX, bounceY );
                    }
                    newX += num3;
                    newY += num4;
                    xI = -xI * 0.6f;
                }
                if ( xI < 0f && !Map.InsideWall( newX + 8f, newY, size, false ) )
                {
                    float num5 = -8f;
                    float num6 = 0f;
                    bool flag3 = false;
                    bool flag4 = false;
                    if ( Map.ConstrainToBlocks( this, newX + 8f, newY, size, ref num5, ref num6, ref flag3, ref flag4, false ) )
                    {
                        newX = newX + 8f + num5;
                        newY += num6;
                    }
                    xI = -xI * 0.6f;
                }
                else if ( xI < 0f )
                {
                    float num7 = xI * 0.03f;
                    float num8 = yI * 0.03f;
                    bool bounceX2 = false;
                    bool bounceY2 = false;
                    if ( Map.ConstrainToBlocks( this, newX, newY, size, ref num7, ref num8, ref bounceX2, ref bounceY2, false ) )
                    {
                        Bounce( bounceX2, bounceY2 );
                    }
                    newX += num7;
                    newY += num8;
                    xI = -xI * 0.6f;
                }
            }
            SetPosition();
            sprite.offset = new Vector3( 0f, -0.5f, 0f );
        }

        protected override bool Update()
        {
            bool retVal = base.Update();

            flashCounter += t;
            if ( flashCounter > flashRate )
            {
                flashCounter -= flashRate;
                if ( !flashReversing )
                {
                    ++flashFrame;
                }
                else
                {
                    --flashFrame;
                }

                if ( flashFrame > 9 )
                {
                    flashFrame = 8;
                    flashReversing = true;
                }
                else if ( flashFrame < 0 )
                {
                    flashFrame = 1;
                    flashReversing = false;
                }
                sprite.SetLowerLeftPixel( flashFrame * 16, 16 );
            }

            X = rigidbody.position.x;
            Y = rigidbody.position.y;
            return retVal;
        }

        public override void Death()
        {
            MakeEffects();
            DestroyGrenade();
        }

        protected override void RunWarnings()
        {
        }

        public static int ExplodeUnits( MonoBehaviour damageSender, int damage, DamageType damageType, float range, float killRange, float x, float y, float force, float yI,
            int playerNum, bool forceTumble, bool knockSelf, bool knockFriendlies = true )
        {
            int num = 0;
            if ( Worm.worms != null )
            {
                for ( int i = 0; i < Worm.worms.Count; i++ )
                {
                    Worm worm = Worm.worms[i];
                    if ( worm != null )
                    {
                        int num2 = (int)Mathf.Abs( x - worm.X );
                        int num3 = (int)Mathf.Abs( y - worm.Y );
                        if ( (float)num2 < range && (float)num3 < range )
                        {
                            worm.Death();
                        }
                    }
                }
            }
            if ( Map.units == null )
            {
                return 0;
            }
            for ( int j = Map.units.Count - 1; j >= 0; j-- )
            {
                if ( j < Map.units.Count )
                {
                    Unit unit = Map.units[j];
                    if ( unit != null && !unit.invulnerable )
                    {
                        float num4 = unit.X - x;
                        if ( Mathf.Abs( num4 ) < range )
                        {
                            float num5 = unit.Y + unit.height / 2f - y;
                            if ( Mathf.Abs( num5 ) < range )
                            {
                                float num6 = num4 * num4 + num5 * num5;
                                if ( num6 < killRange * killRange )
                                {
                                    num6 = Mathf.Sqrt( num6 );
                                    if ( unit.playerNum < 0 || GameModeController.DoesPlayerNumDamage( playerNum, unit.playerNum ) )
                                    {
                                        if ( Mathf.Abs( num4 ) < range * 0.4f )
                                        {
                                            num4 *= 0.66f;
                                            yI *= 1.5f;
                                        }
                                        bool flag = unit.health > 0;
                                        Map.KnockAndDamageUnit( damageSender, unit, damage, damageType, num4 / num6 * force, num5 / num6 * force + yI, (int)Mathf.Sign( num4 ),
                                            false, x, y, false );
                                        if ( ( flag && unit == null ) || unit.health <= 0 )
                                        {
                                            num++;
                                        }
                                    }
                                    else if ( ( damageSender != unit || knockSelf ) && knockFriendlies )
                                    {
                                        unit.Knock( DamageType.SelfEsteem, num4 / num6 * force * 2, ( num5 / num6 * force + yI ) * 0.5f, forceTumble );
                                    }
                                }
                                else if ( num6 < range * range )
                                {
                                    num6 = Mathf.Sqrt( num6 );
                                    if ( num6 < 65f )
                                    {
                                        num6 = 65f;
                                    }
                                    if ( damageSender != unit || GameModeController.DoesPlayerNumDamage( playerNum, unit.playerNum ) )
                                    {
                                        unit.Knock( damageType, num4 / num6 * force, num5 / num6 * force + yI, true );
                                        bool flag2 = unit.health > 0;
                                        if ( GameModeController.DoesPlayerNumDamage( playerNum, unit.playerNum ) )
                                        {
                                            Map.KnockAndDamageUnit( damageSender, unit, 0, damageType, num4 / num6 * force, num5 / num6 * force + yI, 0, forceTumble, x, y, false );
                                        }
                                        if ( ( flag2 && unit == null ) || unit.health <= 0 )
                                        {
                                            num++;
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            Vector2[] array = new Vector2[]
            {
                new Vector2( 1f, 0f ),
                new Vector2( 0f, 1f ),
                new Vector2( -1f, 0f ),
                new Vector2( 0f, -1f ),
                new Vector2( 1f, 1f ),
                new Vector2( -1f, 1f ),
                new Vector2( 1f, -1f ),
                new Vector2( -1f, -1f )
            };
            return num;
        }

        protected override void MakeEffects()
        {
            if ( sound == null )
            {
                sound = Sound.GetInstance();
            }
            if ( sound != null )
            {
                sound.PlaySoundEffectAt( explosionSound, 0.4f, transform.position, 1f, true, false, false, 0f );
            }
            EffectsController.CreateNuclearExplosion( X, Y - 6, 0f );
            MapController.DamageGround( this, 100, DamageType.Explosion, 128f, X, Y, null, false );
            ExplodeUnits( this, 40, DamageType.Explosion, 144f, 96f, X, Y - 10f, 360f, 400f, playerNum, true, true, true );
            ExplodeUnits( this, 60, DamageType.Crush, 96f, 96f, X, Y - 10f, 360f, 400f, playerNum, true, true, true );
            MapController.BurnUnitsAround_NotNetworked( this, -15, 5, 160f, X, Y, true, true );
            Map.HitProjectiles( playerNum, 15, DamageType.Explosion, 80f, X, Y, 0f, 0f, 0.25f );
            Map.ShakeTrees( X, Y, 320f, 64f, 160f );
        }
    }
}
