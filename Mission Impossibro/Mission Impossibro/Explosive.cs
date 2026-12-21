using BroMakerLib.CustomObjects.Projectiles;
using UnityEngine;

namespace Mission_Impossibro
{
    public class Explosive : CustomSachelPack
    {
        protected bool stickToDeadUnit;
        protected float previousSpeed;

        protected override void Awake()
        {
            if ( DefaultSoundHolder == null )
            {
                DefaultSoundHolder = HeroController.GetHeroPrefab( HeroType.McBrover ).projectile.soundHolder;
            }

            base.Awake();

            // Setup Variables
            life = 100f;
            range = 65f;
            blastForce = 50f;
            sticky = true;
            stickyToUnits = true;
            damage = 12;
            damageInternal = 12;
            fullDamage = 12;
            damageType = DamageType.Fire;
            canHitGrenades = false;
            soundVolume = 0.4f;
            bounceXM = 0.1f;
            bounceYM = 0.1f;
        }

        public override void PrefabSetup()
        {
            SachelPack other = ( HeroController.GetHeroPrefab( HeroType.McBrover ) as McBrover ).projectile as SachelPack;
            fire1 = other.fire1;
            fire2 = other.fire2;
            fire3 = other.fire3;
            smoke1 = other.smoke1;
            smoke2 = other.smoke2;
            explosion = other.explosion;
            explosionSmall = other.explosionSmall;
            shrapnel = other.shrapnel;
            shrapnelSpark = other.shrapnelSpark;
            flickPuff = other.flickPuff;
        }

        protected override void Update()
        {
            base.Update();
            if ( xI != 0 )
            {
                previousSpeed = xI;
            }
        }

        public override void TryStickToUnit( Unit unit, bool _stickToDeadUnit = false )
        {
            stickToDeadUnit = _stickToDeadUnit;
            if ( unit != null )
            {
                stuckToUnit = unit;
                PlayStuckSound( 0.7f );
                Vector3 arg = stuckToUnit.transform.InverseTransformPoint( transform.position );
                StickToUnit( stuckToUnit, arg );
            }
        }

        protected override bool HitWalls()
        {
            int layerMask = groundLayer | ( 1 << LayerMask.NameToLayer( "DirtyHippie" ) );
            if ( stuckToUnit == null && ( stuckUp || stuckLeft || stuckRight ) )
            {
                if ( stuckUp )
                {
                    if ( Physics.Raycast( new Vector3( X, Y - 6f, 0f ), Vector3.up, out raycastHit, 14f + heightOffGround, layerMask ) )
                    {
                        Y = raycastHit.point.y - heightOffGround;
                        xI = yI = 0f;
                    }
                    else
                    {
                        stuckUp = false;
                    }
                }
                if ( stuckLeft )
                {
                    if ( Physics.Raycast( new Vector3( X + 6f, Y, 0f ), Vector3.left, out raycastHit, 10f + heightOffGround, layerMask ) )
                    {
                        X = raycastHit.point.x + heightOffGround;
                        xI = yI = 0f;
                    }
                    else
                    {
                        stuckLeft = false;
                    }
                }
                if ( stuckRight )
                {
                    if ( Physics.Raycast( new Vector3( X - 6f, Y, 0f ), Vector3.right, out raycastHit, 10f + heightOffGround, layerMask ) )
                    {
                        X = raycastHit.point.x - heightOffGround;
                        xI = yI = 0f;
                    }
                    else
                    {
                        stuckRight = false;
                    }
                }
            }
            else
            {
                if ( xI < 0f )
                {
                    if ( Physics.Raycast( new Vector3( X + 4f, Y, 0f ), Vector3.left, out raycastHit, 6f + heightOffGround, layerMask ) )
                    {
                        if ( raycastHit.collider.GetComponent<SawBlade>() != null )
                        {
                            Death();
                        }
                        if ( raycastHit.collider.GetComponent<Unit>() != null )
                        {
                            TryStickToUnit( raycastHit.collider.GetComponent<Unit>() );
                            xI = yI = 0f;
                            PlayStuckSound( 0.7f );
                        }
                        else if ( raycastHit.collider.GetComponent<DamageRelay>() != null )
                        {
                            stuckLeft = true;
                            xI = yI = 0f;
                            PlayStuckSound( 0.7f );
                        }
                        else if ( raycastHit.collider.GetComponent<BossBlockPiece>() != null || raycastHit.collider.GetComponent<BossBlockWeapon>() != null )
                        {
                            stuckLeft = true;
                            xI = yI = 0f;
                            PlayStuckSound( 0.7f );
                        }
                        else if ( raycastHit.collider.GetComponent<Block>() != null )
                        {
                            stuckLeft = true;
                            xI = yI = 0f;
                            PlayStuckSound( 0.7f );
                        }
                        else
                        {
                            xI *= -bounceXM;
                            MakeBounceEffect( DirectionEnum.Left, raycastHit.point );
                            PlayBounceSound( xI );
                        }
                        stickyToUnits = false;
                    }
                }
                else if ( xI > 0f && Physics.Raycast( new Vector3( X - 4f, Y, 0f ), Vector3.right, out raycastHit, 4f + heightOffGround, layerMask ) )
                {
                    if ( raycastHit.collider.GetComponent<SawBlade>() != null )
                    {
                        Death();
                    }
                    if ( raycastHit.collider.GetComponent<Unit>() != null )
                    {
                        TryStickToUnit( raycastHit.collider.GetComponent<Unit>() );
                        xI = yI = 0f;
                        PlayStuckSound( 0.7f );
                    }
                    else if ( raycastHit.collider.GetComponent<DamageRelay>() != null )
                    {
                        stuckRight = true;
                        xI = yI = 0f;
                        PlayStuckSound( 0.7f );
                    }
                    else if ( raycastHit.collider.GetComponent<BossBlockPiece>() != null || raycastHit.collider.GetComponent<BossBlockWeapon>() != null )
                    {
                        stuckRight = true;
                        xI = yI = 0f;
                        PlayStuckSound( 0.7f );
                    }
                    else if ( raycastHit.collider.GetComponent<Block>() != null )
                    {
                        stuckRight = true;
                        xI = yI = 0f;
                        PlayStuckSound( 0.7f );
                    }
                    else
                    {
                        stickyToUnits = false;
                        xI *= -bounceXM;
                        MakeBounceEffect( DirectionEnum.Right, raycastHit.point );
                        PlayBounceSound( xI );
                    }
                }
                if ( yI < 0f )
                {
                    if ( Physics.Raycast( new Vector3( X, Y + 6f, 0f ), Vector3.down, out raycastHit, 6f + heightOffGround - yI * t, layerMask ) )
                    {
                        if ( raycastHit.collider.GetComponent<SawBlade>() != null )
                        {
                            Death();
                        }
                        stickyToUnits = false;
                        xI *= frictionM;
                        if ( yI < -40f )
                        {
                            yI *= -bounceYM;
                            MakeBounceEffect( DirectionEnum.Down, raycastHit.point );
                        }
                        else
                        {
                            yI = 0f;
                            Y = raycastHit.point.y + heightOffGround;
                        }
                        PlayBounceSound( yI );
                    }
                }
                else if ( yI > 0f && Physics.Raycast( new Vector3( X, Y - 6f, 0f ), Vector3.up, out raycastHit, 6f + heightOffGround + yI * t, layerMask ) )
                {
                    if ( raycastHit.collider.GetComponent<SawBlade>() != null )
                    {
                        Death();
                    }
                    if ( raycastHit.collider.GetComponent<Unit>() != null )
                    {
                        TryStickToUnit( raycastHit.collider.GetComponent<Unit>() );
                        xI = yI = 0f;
                        PlayStuckSound( 0.7f );
                    }
                    else if ( raycastHit.collider.GetComponent<DamageRelay>() != null )
                    {
                        stuckUp = true;
                        xI = yI = 0f;
                        PlayStuckSound( 0.7f );
                    }
                    else if ( raycastHit.collider.GetComponent<BossBlockPiece>() != null || raycastHit.collider.GetComponent<BossBlockWeapon>() != null )
                    {
                        stuckUp = true;
                        xI = yI = 0f;
                        PlayStuckSound( 0.7f );
                    }
                    else if ( raycastHit.collider.GetComponent<Block>() != null )
                    {
                        stuckUp = true;
                        xI = yI = 0f;
                        PlayStuckSound( 0.7f );
                    }
                    else
                    {
                        stickyToUnits = false;
                        yI *= -( bounceYM + 0.1f );
                        MakeBounceEffect( DirectionEnum.Up, raycastHit.point );
                        PlayBounceSound( yI );
                    }
                }
            }
            if ( stuckToUnit != null )
            {
                Vector3 vector = stuckToUnit.transform.TransformPoint( stuckTolocalPos );
                SetXY( vector.x, vector.y );
                xI = stuckToUnit.xI;
                yI = stuckToUnit.yI;
                if ( stuckToUnit.health <= 0 && !stickToDeadUnit && Mathf.Abs( stuckToUnit.xI ) + Mathf.Abs( stuckToUnit.yI ) < 100f )
                {
                    DetachFromUnit();
                }
                return false;
            }
            return true;
        }

        protected override void SetRotation()
        {
            if ( stuckToUnit != null )
            {
                transform.localScale = new Vector3( 1f, 1f, 1f );
                transform.eulerAngles = new Vector3( 0f, 0f, 0f );
            }
            else if ( xI > 0f )
            {
                transform.localScale = new Vector3( -1f, 1f, 1f );
                transform.eulerAngles = new Vector3( 0f, 0f, Math.GetAngle( yI, -xI ) * 180f / 3.14159274f );
            }
            else if ( xI < 0f || stuckLeft || stuckRight )
            {
                transform.localScale = new Vector3( 1f, 1f, 1f );
                transform.eulerAngles = new Vector3( 0f, 0f, Math.GetAngle( yI, -xI ) * 180f / 3.14159274f );
            }
            else if ( previousSpeed > 0 )
            {
                transform.localScale = new Vector3( -1f, 1f, 1f );
                transform.eulerAngles = new Vector3( 0f, 0f, -( Mathf.PI / 2 ) * 180f / 3.14159274f );
            }
            else
            {
                transform.localScale = new Vector3( 1f, 1f, 1f );
                transform.eulerAngles = new Vector3( 0f, 0f, Mathf.PI / 2 * 180f / 3.14159274f );
            }
        }
    }
}
