using System.Collections.Generic;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;

namespace Ronin7.Player
{
    /// <summary>
    /// P12-02: the relics that react to combat (Paper Ward, Red Thread, Temple Bell, Duelist's Ribbon, Third Stroke, First Blood,
    /// Headsman's Cord, Giant's Knuckle, Crowd Drum, Spirit Lantern). Added to the rig root by RunDirector on each arena load
    /// when the run carries relics, so its state (the ward, the enemies already struck) is per room. The other relics live in
    /// <see cref="RunState"/>, <see cref="RelicTable.ShopPrice"/>, SkillRig.CastCooldownScale and RunDirector.
    /// </summary>
    public class RelicProcs : MonoBehaviour
    {
        private PlayerCombatModifiers mods;
        private Health health;
        private PlayerCombatModifiers.HitBonus bonus;
        private System.Func<GameObject, bool> ward;

        private bool wardSpent;
        private float ribbonUntil = -1f; // game time, like Riposte
        private int perfectRow;
        private bool thirdStrokeReady;
        private GameObject perfectBy; // the attacker of this frame's perfect parry; its SwordDeflected follows
        private int perfectFrame = -1;
        private readonly HashSet<GameObject> struck = new();

        private static float A(string id) => RunState.RelicValue(id);

        private void Awake() => Init();

        /// <summary>Also called by EditMode tests, where Awake does not run.</summary>
        internal void Init()
        {
            mods = GetComponent<PlayerCombatModifiers>();
            health = GetComponent<Health>();
            bonus = Bonus;
            ward = Ward;
        }

        internal void OnEnable()
        {
            EventBus.Subscribe<PerfectParry>(OnPerfectParry);
            EventBus.Subscribe<SwordDeflected>(OnParry);
            EventBus.Subscribe<PlayerHit>(OnPlayerHit);
            EventBus.Subscribe<EntityDamaged>(OnDamaged);
            EventBus.Subscribe<EntityDied>(OnDied);
            if (mods != null) mods.RelicBonus = bonus;
            IncomingGuard.Ward = ward;
        }

        internal void OnDisable()
        {
            EventBus.Unsubscribe<PerfectParry>(OnPerfectParry);
            EventBus.Unsubscribe<SwordDeflected>(OnParry);
            EventBus.Unsubscribe<PlayerHit>(OnPlayerHit);
            EventBus.Unsubscribe<EntityDamaged>(OnDamaged);
            EventBus.Unsubscribe<EntityDied>(OnDied);
            if (mods != null && mods.RelicBonus == bonus) mods.RelicBonus = null;
            if (IncomingGuard.Ward == ward) IncomingGuard.Ward = null;
        }

        /// <summary>Paper Ward. Strikes, shots and the Volatile blast ask it; guard chips, damage over time and hazards do not, so they do not use it up.</summary>
        private bool Ward(GameObject attacker)
        {
            if (wardSpent || !RunState.HasRelic(RelicId.PaperWard)) return false;
            wardSpent = true;
            Pulse(0.7f);
            return true;
        }

        /// <summary>The damage and posture scale of one landed weapon hit; uses up Duelist's Ribbon and Third Stroke.</summary>
        private float Bonus(GameObject victim, out float postureScale)
        {
            postureScale = 1f;
            if (victim == null || !victim.TryGetComponent<Enemy>(out var enemy)) return 1f;
            float scale = 1f;
            if (TimeScaleArbiter.PlayerTime <= ribbonUntil) { scale *= 1f + A(RelicId.DuelistsRibbon); ribbonUntil = -1f; }
            if (thirdStrokeReady) { postureScale = RelicTable.Find(RelicId.ThirdStroke).B; thirdStrokeReady = false; Pulse(0.8f); }
            if (RunState.HasRelic(RelicId.FirstBlood) && struck.Add(victim)) scale *= 1f + A(RelicId.FirstBlood);
            if (enemy.IsEliteOrBoss) scale *= 1f + A(RelicId.GiantsKnuckle);
            if (RunState.HasRelic(RelicId.CrowdDrum)) scale *= 1f + DrumBonus(LivingEnemies());
            return scale;
        }

        internal static float DrumBonus(int livingEnemies)
        {
            var drum = RelicTable.Find(RelicId.CrowdDrum);
            return Mathf.Clamp(drum.A * (livingEnemies - 1), 0f, drum.B);
        }

        private static int LivingEnemies()
        {
            int n = 0;
            var all = Health.Active;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].IsAlive && all[i].TryGetComponent<Enemy>(out _)) n++;
            return n;
        }

        private void OnPerfectParry(PerfectParry e)
        {
            perfectBy = e.Attacker;
            perfectFrame = Time.frameCount;
            if (RunState.HasRelic(RelicId.ThirdStroke) && ++perfectRow >= A(RelicId.ThirdStroke)) { perfectRow = 0; thirdStrokeReady = true; }

            float radius = A(RelicId.TempleBell);
            if (radius > 0f && StaggerNear(e.Point, radius, e.Attacker)) Pulse(0.6f);
        }

        /// <summary>Staggers every living enemy within <paramref name="radius"/> (flat) but <paramref name="except"/>; true if any was.
        /// Shared with the boon procs.</summary>
        internal static bool StaggerNear(Vector3 point, float radius, GameObject except)
        {
            bool any = false;
            var all = Health.Active;
            for (int i = 0; i < all.Count; i++)
            {
                var h = all[i];
                if (h == null || !h.IsAlive || h.gameObject == except || !h.TryGetComponent<Enemy>(out var other)
                    || other.Submerged || other.IsStaggered) continue; // staggered: a boss phase swap holds its own, longer stagger
                Vector3 to = h.transform.position - point;
                to.y = 0f;
                if (to.sqrMagnitude > radius * radius) continue;
                other.ForceStagger();
                any = true;
            }
            return any;
        }

        /// <summary>Every parry, perfect or not (a perfect one publishes PerfectParry first, in the same frame).</summary>
        private void OnParry(SwordDeflected e)
        {
            bool perfect = perfectFrame == Time.frameCount && perfectBy == e.Attacker;
            perfectBy = null;
            perfectFrame = -1;
            if (!perfect) perfectRow = 0;

            if (RunState.HasRelic(RelicId.DuelistsRibbon)) ribbonUntil = TimeScaleArbiter.PlayerTime + RelicTable.Find(RelicId.DuelistsRibbon).B;
            if (health != null && RunState.HasRelic(RelicId.RedThread) && (float)(health.Current / health.Max) < RelicTable.Find(RelicId.RedThread).B)
                health.Heal(A(RelicId.RedThread));
        }

        private void OnPlayerHit(PlayerHit e) => perfectRow = 0;

        private void OnDamaged(EntityDamaged e)
        {
            // (float): 0.15f * 100 is a hair over 15 in double, which would count "exactly 15%" as under.
            // Headsman's Cord. Status like the boon procs: the kill is credited, never flinches and never re-procs.
            float cord = A(RelicId.HeadsmansCord);
            if (cord <= 0f || e.Info.Source != gameObject || e.Info.Type == DamageType.Status || e.Current <= 0f || (float)(e.Current / e.Max) >= cord) return;
            if (!e.Entity.TryGetComponent<Enemy>(out var enemy) || enemy.IsBossBody || !e.Entity.TryGetComponent<Health>(out var victim)) return;
            victim.ApplyDamage(new DamageInfo(e.Max, victim.transform.position, Vector3.zero, gameObject, DamageType.Status));
            Pulse(0.6f);
        }

        private void OnDied(EntityDied e)
        {
            struck.Remove(e.Entity); // a revived or reused body is a new enemy
            if (e.Killer == gameObject && e.Entity != null && e.Entity.TryGetComponent<Enemy>(out _))
                SkillCooldown.Credit += A(RelicId.SpiritLantern);
        }

        private static void Pulse(float amp) => Haptics.Pulse(HandednessRig.MainHand(GameSettings.Active.LeftHanded), amp, 0.05f);
    }
}
