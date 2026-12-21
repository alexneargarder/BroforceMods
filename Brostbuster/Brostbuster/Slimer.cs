using System.Collections.Generic;
using BroMakerLib;
using BroMakerLib.CustomObjects.Projectiles;
using UnityEngine;

namespace Brostbuster
{
    internal class Slimer : CustomProjectile
    {
        private readonly BloodColor bloodColor = BloodColor.Green;
        public static int overrideBloodColor = 0;
        public List<Unit> frozenUnits = new List<Unit>();
        protected const float frameRate = 0.1f;
        protected int frame = 0;
        protected float counter = 0f;
        protected float startingY;
        protected float startingX;
        public AudioClip[] freezeSounds;
        public AudioClip[] slimerGroans;
        public AudioSource slimerAudio;

        protected override void Awake()
        {
            if ( Sprite == null )
            {
                SpriteLowerLeftPixel = new Vector2( 0, 32 );
                SpritePixelDimensions = new Vector2( 32, 32 );
                SpriteWidth = 32;
                SpriteHeight = 32;
                SpriteColor = new Color( 1f, 1f, 1f, 0.75f );
            }

            base.Awake();

            damageType = DamageType.Freeze;

            damage = 0;

            damageInternal = damage;
            fullDamage = damage;

            life = 4f;

            if ( slimerAudio == null )
            {
                if ( gameObject.GetComponent<AudioSource>() == null )
                {
                    slimerAudio = gameObject.AddComponent<AudioSource>();
                    slimerAudio.rolloffMode = AudioRolloffMode.Logarithmic;
                    slimerAudio.minDistance = 150f;
                    slimerAudio.maxDistance = 2000f;
                    slimerAudio.dopplerLevel = 0.1f;
                    slimerAudio.spatialBlend = 1f;
                    slimerAudio.volume = 0.6f;
                }
                else
                {
                    slimerAudio = GetComponent<AudioSource>();
                }
            }

            gameObject.layer = 28;
        }

        public override void PrefabSetup()
        {
            // Load sounds
            freezeSounds = new AudioClip[8];
            freezeSounds[0] = ResourcesController.GetAudioClip( SoundPath, "freeze1.wav" );
            freezeSounds[1] = ResourcesController.GetAudioClip( SoundPath, "freeze2.wav" );
            freezeSounds[2] = ResourcesController.GetAudioClip( SoundPath, "freeze3.wav" );
            freezeSounds[3] = ResourcesController.GetAudioClip( SoundPath, "freeze4.wav" );
            freezeSounds[4] = ResourcesController.GetAudioClip( SoundPath, "freeze5.wav" );
            freezeSounds[5] = ResourcesController.GetAudioClip( SoundPath, "freeze6.wav" );
            freezeSounds[6] = ResourcesController.GetAudioClip( SoundPath, "freeze7.wav" );
            freezeSounds[7] = ResourcesController.GetAudioClip( SoundPath, "freeze8.wav" );

            slimerGroans = new AudioClip[4];
            slimerGroans[0] = ResourcesController.GetAudioClip( SoundPath, "slimer1.wav" );
            slimerGroans[1] = ResourcesController.GetAudioClip( SoundPath, "slimer2.wav" );
            slimerGroans[2] = ResourcesController.GetAudioClip( SoundPath, "slimer3.wav" );
            slimerGroans[3] = ResourcesController.GetAudioClip( SoundPath, "slimer4.wav" );
        }

        public override void Fire( float newX, float newY, float xI, float yI, float _zOffset, int playerNum, MonoBehaviour FiredBy )
        {
            base.Fire( newX, newY, xI, yI, _zOffset, playerNum, FiredBy );

            transform.localScale = new Vector3( transform.localScale.x * -1f, transform.localScale.y, transform.localScale.z );
            startingY = Y;
            startingX = X;

            slimerAudio.clip = slimerGroans[Random.Range( 0, slimerGroans.Length )];
            slimerAudio.loop = false;
            slimerAudio.Play();
        }

        protected override void Update()
        {
            base.Update();

            counter += t;
            if ( counter > frameRate )
            {
                counter -= frameRate;
                ++frame;
                if ( frame > 7 )
                {
                    frame = 0;
                }
                Sprite.SetLowerLeftPixel( frame * 32, 32 );
            }

            Y = startingY + 25.0f * Math.Sin( Mathf.Abs( X - startingX ) / 25.0f );
        }

        protected override void TryHitUnitsAtSpawn()
        {
        }

        protected override bool HitWalls()
        {
            ++overrideBloodColor;

            float num = Mathf.Abs( xI ) * t;
            if ( Physics.Raycast( new Vector3( X - Mathf.Sign( xI ) * projectileSize, Y + projectileSize * 0.5f, 0f ), new Vector3( xI, yI, 0f ), out raycastHit,
                    projectileSize * 2f + num, groundLayer ) && raycastHit.distance < projectileSize + num )
            {
                if ( raycastHit.collider.gameObject.GetComponent<Block>() == null )
                {
                    ProjectileApplyDamageToBlock( raycastHit.collider.gameObject, 15, damageType, xI, yI );
                    MakeEffects( true, raycastHit.point.x + raycastHit.normal.x * 3f, raycastHit.point.y + raycastHit.normal.y * 3f, true, raycastHit.normal, raycastHit.point );
                }

            }


            // Don't perform hit detection when out of bounds 
            if ( X < 0 || Y < 0 )
            {
                return false;
            }

            int column = (int)( ( X + 8f ) / 16f );
            int row = (int)( ( Y + 8f ) / 16f );

            for ( int i = 0; i < 2; ++i )
            {
                if ( Map.IsBlockSolid( column, row + 1 ) )
                {
                    Block block = Map.GetBlock( column, row + 1 );
                    if ( block != null )
                    {
                        block.Bloody( DirectionEnum.Down, bloodColor, true );
                    }
                }
                if ( Map.IsBlockSolid( column - 1, row ) )
                {
                    Block block2 = Map.GetBlock( column - 1, row );
                    if ( block2 != null )
                    {
                        block2.Bloody( DirectionEnum.Right, bloodColor, true );
                    }
                }
                if ( Map.IsBlockSolid( column + 1, row ) )
                {
                    Block block3 = Map.GetBlock( column + 1, row );
                    if ( block3 != null )
                    {
                        block3.Bloody( DirectionEnum.Left, bloodColor, true );
                    }
                }
                if ( Map.IsBlockSolid( column, row - 1 ) )
                {
                    Block block4 = Map.GetBlock( column, row - 1 );
                    if ( block4 != null )
                    {
                        block4.Bloody( DirectionEnum.Up, bloodColor, true );
                    }
                }
                ++column;
            }

            --overrideBloodColor;
            return base.HitWalls();
        }

        public bool FreezeUnits( MonoBehaviour firedBy, int playerNum, float x, float y, float range, float freezeTime )
        {
            if ( Map.units == null )
            {
                return false;
            }
            bool result = false;
            for ( int i = Map.units.Count - 1; i >= 0; i-- )
            {
                Unit unit = Map.units[i];
                if ( unit != null && !unit.invulnerable && GameModeController.DoesPlayerNumDamage( playerNum, unit.playerNum ) )
                {
                    float num = unit.X - x;
                    if ( Mathf.Abs( num ) - range < unit.width && ( unit.Y != y || num != 0f ) )
                    {
                        float f = unit.Y + unit.height / 2f + 3f - y;
                        if ( Mathf.Abs( f ) - range < unit.height && !frozenUnits.Contains( unit ) )
                        {
                            if ( unit.CanFreeze() )
                            {
                                unit.Freeze( freezeTime );
                                Sound.GetInstance().PlaySoundEffectAt( freezeSounds, 0.6f, unit.transform.position, 1f, true, true, false, 0f );
                            }
                            else
                            {
                                unit.Damage( 15, DamageType.Freeze, 0f, 10f, 0, firedBy, x, y );
                            }
                            frozenUnits.Add( unit );
                            result = true;
                        }
                    }
                }
            }
            return result;
        }

        protected override void HitUnits()
        {
            FreezeUnits( firedBy, playerNum, X, Y - 3f, 18f, 3f );
        }

        protected override void HitHorizontalWalls()
        {
        }

        protected override void HitFragile()
        {
        }

        protected override void HitGrenades()
        {
        }

        protected override void HitProjectiles()
        {
        }
    }
}
