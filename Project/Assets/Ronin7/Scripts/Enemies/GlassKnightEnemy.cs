using Ronin7.Combat;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// P13-13 Glass Knight (A18.6, Obsidian Throne). Its glass armour takes <see cref="ArmourHits"/> hits: each one rings, does
    /// <see cref="ArmourDamage"/> of its damage and never makes it flinch (blue-grey rim). The last one shatters it: shards, a
    /// stagger, and the body swaps to its bare dark material. From then on it is exposed (gold rim): every hit does
    /// <see cref="ExposedDamage"/> and it flinches. Status ticks and lasso collisions ignore the armour and do not crack it.
    /// </summary>
    public class GlassKnightEnemy : Enemy
    {
        public const int ArmourHits = 3;
        public const float ArmourDamage = 0.1f, ExposedDamage = 1.5f;

        [Tooltip("Baked: the body without its glass.")]
        [SerializeField] private Material exposedMaterial;

        private Material glassMaterial;
        private PostureMeter posture;
        private int hits;

        internal bool Armoured => hits < ArmourHits;

        public override string TeachHint => "Shatter its armour";
        protected override bool FlinchEnabled => !Armoured && base.FlinchEnabled;
        protected override bool FlinchCancelsWindup => !Armoured && base.FlinchCancelsWindup;
        protected override bool WeakOpen => !Armoured && state != State.Windup && state != State.Active; // the orange telegraph wins
        protected override bool WeakGuarded => Armoured;

        protected override void Awake()
        {
            base.Awake();
            posture = GetComponent<PostureMeter>();
            if (bodyRenderer != null) glassMaterial = bodyRenderer.sharedMaterial;
        }

        protected override float FilterDamage(DamageInfo info)
        {
            if (info.Type == DamageType.Status || info.Type == DamageType.Collision || (posture != null && posture.ApplyingBonus))
                return base.FilterDamage(info);
            if (!Armoured) return info.Amount * ExposedDamage;

            if (posture != null) posture.NextHitGainScale = 0f;
            if (++hits < ArmourHits) EventBus.Publish(new HitResisted(info.Point, gameObject)); // the armour rings
            else Shatter(info.Point);
            return info.Amount * ArmourDamage;
        }

        private void Shatter(Vector3 point)
        {
            if (bodyRenderer != null && exposedMaterial != null) bodyRenderer.sharedMaterial = exposedMaterial;
            EventBus.Publish(new PostureBroken(gameObject)); // shard burst, blue ring, haptics
            EventBus.Publish(new WeaknessExploited(point, gameObject, (int)Definition.weakness)); // the crack sound, gold sparks, body flash
            ForceStagger();
        }

        public override void Respawn(Vector3 position)
        {
            hits = 0;
            if (glassMaterial != null) bodyRenderer.sharedMaterial = glassMaterial;
            base.Respawn(position);
        }
    }
}
