using System.Collections.Generic;
using Ronin7.Combat;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Player
{
    /// <summary>The flying slash of Charged Slash and Follow Through: 2 m wide, 6 m, 0.4 s, level at chest height. Hits each living
    /// enemy once, when the front passes over it.</summary>
    internal class BladeWave
    {
        private readonly HashSet<Health> struck = new HashSet<Health>();
        private Vector3 origin, dir, bladeVelocity;
        private float start = -1f, damage, speed; // start < 0 = no wave out
        private bool feedbackOnly;

        /// <param name="feedbackOnly">True: its hits feed neither the combo nor Overdrive.</param>
        public void Launch(Transform head, Vector3 aim, float damage, float speed, Vector3 bladeVelocity, bool feedbackOnly)
        {
            aim.y = 0f; // the wave runs level at chest height, whatever the swing's pitch
            if (aim.sqrMagnitude < 1e-4f) aim = Vector3.ProjectOnPlane(head.up, Vector3.up); // looking straight down
            dir = aim.normalized;
            origin = head.position + Vector3.down * 0.4f;
            this.damage = damage;
            this.speed = speed;
            this.bladeVelocity = bladeVelocity;
            this.feedbackOnly = feedbackOnly;
            start = Time.unscaledTime;
            struck.Clear();
            EventBus.Publish(new SkillVfx(SkillVfx.ChargedSlash, origin, dir));
        }

        public void Cancel() => start = -1f;

        public void Tick(float now, GameObject owner)
        {
            if (start < 0f) return;
            float t = (now - start) / ChargeLogic.WaveSeconds;
            if (t >= 1f) start = -1f; // this is the last sweep, at full range
            if (damage <= 0f) return;
            float front = ChargeLogic.Range * Mathf.Clamp01(t);
            var all = Health.Active;
            for (int i = all.Count - 1; i >= 0; i--) // backwards: a hit can kill and unregister
            {
                if (i >= all.Count) continue;
                var h = all[i];
                if (h == null || !h.IsAlive || h.transform.root == owner.transform.root) continue;
                Vector3 at = h.transform.position;
                if (!ChargeLogic.InWave(origin, dir, at, front) || !struck.Add(h)) continue;
                Vector3 point = new Vector3(at.x, origin.y, at.z);
                h.ApplyDamage(new DamageInfo(damage, point, dir, owner, DamageType.Melee, speed));
                EventBus.Publish(new SwordImpact(point, speed, h.gameObject, bladeVelocity, feedbackOnly));
            }
        }
    }
}
