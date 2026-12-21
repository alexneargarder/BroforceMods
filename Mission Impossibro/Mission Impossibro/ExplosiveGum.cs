using BroMakerLib.CustomObjects.Projectiles;
using UnityEngine;

namespace Mission_Impossibro
{
    public class ExplosiveGum : CustomSachelPack
    {
        protected bool stickToDeadUnit;
        protected float previousSpeed;

        protected override void Awake()
        {
            if ( DefaultSoundHolder == null )
            {
                DefaultSoundHolder = ( HeroController.GetHeroPrefab( HeroType.BroGummer ) as BroGummer ).sachelPackProjectile.soundHolder;
            }

            base.Awake();

            // Setup Variables
            life = 1f;
            fullLife = 1f;
            range = 20f;
            blastForce = 8f;
            sticky = true;
            stickyToUnits = true;
            damage = 20;
            damageInternal = 1;
            fullDamage = 1;
            damageType = DamageType.Fire;
            canHitGrenades = false;
            projectileSize = 8;
            soundVolume = 0.6f;
        }

        public override void PrefabSetup()
        {
            SachelPack other = ( HeroController.GetHeroPrefab( HeroType.BroGummer ) as BroGummer ).sachelPackProjectile as SachelPack;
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
            heightOffGround = other.heightOffGround;
            bounceYM = other.bounceYM;
            bounceXM = other.bounceXM;
            frictionM = other.frictionM;
            bounceVolumeM = other.bounceVolumeM;
            soundVolume = other.soundVolume;
            sparkCount = other.sparkCount;
            horizontalProjectile = other.horizontalProjectile;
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
    }
}
