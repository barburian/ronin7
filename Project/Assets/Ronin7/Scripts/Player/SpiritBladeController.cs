using System.Collections.Generic;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;

namespace Ronin7.Player
{
    /// <summary>P10-04a Spirit Blade (pure): tap the holstered 2nd katana's hilt, it guards <see cref="GuardSeconds"/> s
    /// and auto-parries ONE hit; <see cref="Cooldown"/> s (AbilityHaste scales it) starts when the guard ENDS
    /// (timed out). All times are the caller's unscaled clock.</summary>
    public class SpiritBladeLogic
    {
        public const float TapRadius = 0.15f; // first guess, tune on headset: hand-to-hilt distance that counts as a tap
        public const float GuardSeconds = 5f, Cooldown = 20f;
        // User 2026-12-21: the blade circles the player and cuts. First guesses, tune on headset.
        public const float OrbitRadius = 1.5f, LapSeconds = 1.2f, CutRadius = 0.6f, RehitSeconds = 0.5f, DamageFraction = 0.4f;
        // User 2026-12-21: with an enemy near the player it hunts the closest one instead of circling.
        public const float HuntRange = 6f, StrikeRadius = 0.8f, StrikeSeconds = 1f, FlySpeed = 12f, MidBlade = 0.5f;
        private const float HiltLength = 0.16f;

        /// <summary>Hilt offset from the enemy: slashing back and forth on its flank (40 to 100 deg off the line to the player),
        /// so the blade never sits between the player's eyes and the enemy.</summary>
        public static Vector3 StrikeOffset(Vector3 enemyToPlayer, float elapsed)
        {
            enemyToPlayer.y = 0f;
            if (enemyToPlayer.sqrMagnitude < 1e-6f) enemyToPlayer = Vector3.forward;
            float angle = 70f + 30f * Mathf.Sin(elapsed / StrikeSeconds * 2f * Mathf.PI);
            return Quaternion.Euler(0f, angle, 0f) * enemyToPlayer.normalized * StrikeRadius;
        }

        public enum Tap { None, Cast, Gripped, Cooldown }

        private SkillCooldown cooldown;
        private float guardEnd, scale = 1f;
        private bool wasNear, blockUsed;

        /// <summary>Distance from the hand to the handle, not just its pommel end: a tap near the guard counts too. Pure.</summary>
        public static float HiltDistance(Vector3 hand, Vector3 pivot, Vector3 forward) =>
            Vector3.Distance(hand, pivot + forward * Mathf.Clamp(Vector3.Dot(hand - pivot, forward), 0f, HiltLength));

        public bool Guarding { get; private set; }

        private readonly Dictionary<object, float> lastCut = new Dictionary<object, float>();

        /// <summary>Horizontal offset from the player <paramref name="elapsed"/> s into the guard.</summary>
        public static Vector3 OrbitOffset(float elapsed)
        {
            float a = elapsed / LapSeconds * 2f * Mathf.PI;
            return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * OrbitRadius;
        }

        /// <summary>True when the blade cuts <paramref name="victim"/> now: within <see cref="CutRadius"/> (horizontal) and
        /// not already cut in the last <see cref="RehitSeconds"/>.</summary>
        public bool TryCut(object victim, Vector3 blade, Vector3 at, float now)
        {
            Vector3 d = at - blade;
            d.y = 0f;
            if (!Guarding || d.sqrMagnitude > CutRadius * CutRadius) return false;
            if (lastCut.TryGetValue(victim, out float last) && now - last < RehitSeconds) return false;
            lastCut[victim] = now;
            return true;
        }

        /// <summary>Full (haste-scaled) cooldown while the guard is up (it has not started counting yet), as Imbue/Rapid Lash show.</summary>
        public float ReadyIn(float now) => Guarding ? Cooldown * scale : cooldown.ReadyIn(now);

        /// <summary>Forget the previous hand position (the skill was just armed): a hand already at the hip counts as a fresh entry.</summary>
        public void Rearm() => wasNear = false;

        /// <summary>One hand sample. A tap is the hand ENTERING <see cref="TapRadius"/> of the hilt with the grip open;
        /// entering with the grip squeezed is a normal draw (<see cref="Tap.Gripped"/>, no cast).</summary>
        public Tap Sample(float handToHilt, bool gripHeld, float now, float cooldownScale)
        {
            bool near = handToHilt <= TapRadius, entered = near && !wasNear;
            wasNear = near;
            if (!entered) return Tap.None;
            if (gripHeld) return Tap.Gripped;
            if (Guarding || !cooldown.IsReady(now)) return Tap.Cooldown;
            lastCut.Clear();
            blockUsed = false;
            Guarding = true; guardEnd = now + GuardSeconds; scale = cooldownScale;
            return Tap.Cast;
        }

        /// <summary>True the frame the 5 s ran out (the guard has just ended and the cooldown started).</summary>
        public bool Tick(float now)
        {
            if (!Guarding || now < guardEnd) return false;
            End(now);
            return true;
        }

        /// <summary>An incoming hit: true if the guard eats it (once). The blade keeps attacking for the rest of its time.</summary>
        public bool TryConsume(float now)
        {
            if (!Guarding || blockUsed || now >= guardEnd) return false;
            blockUsed = true;
            return true;
        }

        /// <summary>Ends the guard early (disabled / run reset); the cooldown still starts.</summary>
        public void End(float now)
        {
            if (!Guarding) return;
            Guarding = false;
            cooldown.Start(now, Cooldown * scale);
        }
    }

    /// <summary>
    /// P10-04a Spirit Blade (<see cref="ArtId.SpiritBlade"/>). Watches the off hand tap the holstered 2nd katana (the
    /// <see cref="KatanaHolster.OffhandAnchorName"/> holster) while armed; the blade then hunts the enemy closest to the player for
    /// 5 s (circling the player at chest height while none is near), code-animated, and the single <see cref="IncomingGuard"/> slot lets it eat one melee or projectile hit (never an
    /// unparryable strike). While out its colliders and BladeDamagers are off: it cannot be grabbed, cannot push the
    /// CharacterController or the camera (its cuts are a distance check), so drawing it by hand mid-guard cannot happen.
    /// </summary>
    public class SpiritBladeController : MonoBehaviour
    {
        private const float FlyOutSeconds = 0.2f, ReturnSeconds = 0.3f;
        private const float OrbitDrop = 0.5f; // below the head: chest height, under the eye line

        private readonly SpiritBladeLogic logic = new SpiritBladeLogic();
        private readonly List<Collider> colliders = new List<Collider>();
        private readonly List<BladeDamager> blades = new List<BladeDamager>();
        private PlayerCombatModifiers mods;
        private KatanaHolster holster;
        private Transform sword, anchor, head;
        private float startedAt = -1f, returnedAt = -1f, cutDamage;
        private bool slowChecked;
        private Enemy prey; // closest to the player, null = circle
        private Vector3 returnFrom;
        private Quaternion returnFromRot;

        private bool wasArmed, fired, notHolstered, gripped, enteredOnce;

        private void OnEnable()
        {
            ArtSlots.RegisterCooldown(ArtId.SpiritBlade, () => logic.ReadyIn(Time.unscaledTime));
        }

        private void OnDisable()
        {
            wasArmed = false;
            if (logic.Guarding) { logic.End(Time.unscaledTime); Park(); }
            ReleaseHandler();
        }

        private bool Returning => returnedAt >= 0f;

        private void Update()
        {
            float now = Time.unscaledTime;
            if (logic.Tick(now)) Retire(); // 5 s over
            if (Returning && now - returnedAt >= ReturnSeconds) Park();
            if (logic.Guarding)
            {
                if (head != null) prey = SkillRig.NearestEnemy(head.position, Vector3.forward, 180f, SpiritBladeLogic.HuntRange);
                Cut(now);
                // User 2026-12-21: time felt slow for the whole guard; it does not reproduce in the editor, so name the culprit on device.
                if (!slowChecked && now - startedAt >= 0.5f)
                {
                    slowChecked = true;
                    Debug.Log($"[Arts] {ArtId.SpiritBlade} 0.5 s after the tap: time x{Time.timeScale:0.00} {TimeScaleArbiter.Describe()}");
                }
                return;
            }

            if (ArtSlots.Armed != ArtId.SpiritBlade || ArtSlots.Blocked)
            {
                if (wasArmed && !fired)
                    Debug.Log($"[Arts] {ArtId.SpiritBlade} failed: " + (notHolstered ? "second katana not holstered"
                        : gripped ? "grip squeezed on the hilt (that draws the blade; tap with an open hand)"
                        : logic.ReadyIn(now) > 0f ? $"on cooldown {logic.ReadyIn(now):0.0}s"
                        : enteredOnce ? "tap not registered" : "hand never reached the hilt"));
                wasArmed = false;
                return;
            }
            if (!wasArmed) { wasArmed = true; fired = notHolstered = gripped = enteredOnce = false; logic.Rearm(); }
            if (fired) return;
            var rig = VRRig.Instance;
            if (rig == null) return;
            if (holster == null || !holster.transform.IsChildOf(rig.transform))
                holster = HipBelt.Find(rig.transform, KatanaHolster.OffhandAnchorName)?.GetComponent<KatanaHolster>();
            var grab = holster != null ? holster.Sword : null;
            if (grab == null || !grab.gameObject.activeInHierarchy || !holster.IsSheathed || Returning) { notHolstered = true; return; }
            notHolstered = false;
            Transform offHand = HandednessRig.OffHand(rig, GameSettings.Active.LeftHanded);
            if (offHand == null) return;
            var grabber = offHand.GetComponent<Grabber>();
            if (mods == null) mods = GetComponentInParent<PlayerCombatModifiers>();
            float dist = SpiritBladeLogic.HiltDistance(offHand.position, grab.transform.position, grab.transform.forward);
            var tap = logic.Sample(dist, grabber != null && (grabber.GripHeld || grabber.Held != null), now, SkillRig.CastCooldownScale(mods));
            if (tap != SpiritBladeLogic.Tap.None) enteredOnce = true;
            if (tap == SpiritBladeLogic.Tap.Gripped) gripped = true;
            if (tap != SpiritBladeLogic.Tap.Cast) return;
            fired = true;
            Launch(grab, rig, now);
        }

        private void Launch(Grabbable grab, VRRig rig, float now)
        {
            sword = grab.transform; anchor = sword.parent;
            head = rig.Head != null ? rig.Head : transform;
            startedAt = now; returnedAt = -1f; slowChecked = false;
            var damager = grab.GetComponentInChildren<BladeDamager>(true);
            cutDamage = damager != null && damager.Definition != null ? damager.Definition.maxDamage * SpiritBladeLogic.DamageFraction : 0f;
            colliders.Clear(); blades.Clear();
            foreach (var c in sword.GetComponentsInChildren<Collider>(true)) if (c.enabled) { colliders.Add(c); c.enabled = false; }
            foreach (var b in sword.GetComponentsInChildren<BladeDamager>(true)) if (b.enabled) { blades.Add(b); b.enabled = false; }
            IncomingGuard.Handler = Block;
            Haptics.Pulse(HandednessRig.OffHand(GameSettings.Active.LeftHanded), 0.6f, 0.1f);
            EventBus.Publish(new AbilityActivated(ArtId.SpiritBlade));
        }

        private void Cut(float now)
        {
            if (sword == null || cutDamage <= 0f || now - startedAt < FlyOutSeconds) return;
            Vector3 mid = sword.position + sword.forward * SpiritBladeLogic.MidBlade;
            var all = Health.Active;
            for (int i = all.Count - 1; i >= 0; i--) // backwards: a cut can kill and unregister
            {
                if (i >= all.Count) continue;
                var h = all[i];
                if (h == null || !h.IsAlive || h.transform.root == transform.root) continue;
                Vector3 at = h.transform.position;
                if (!logic.TryCut(h, mid, at, now)) continue;
                Vector3 point = new Vector3(at.x, sword.position.y, at.z);
                // Status: a helper blade has no swing speed or facing, so weaknesses neither resist nor reward it.
                h.ApplyDamage(new DamageInfo(cutDamage * (mods != null ? mods.DamageMultiplier : 1f), point, (at - sword.position).normalized,
                    transform.root.gameObject, DamageType.Status));
                EventBus.Publish(new SkillVfx(SkillVfx.Iaido, point, Vector3.zero));
            }
        }

        private bool Block(GameObject attacker, Vector3 point)
        {
            if (!logic.TryConsume(Time.unscaledTime)) return false;
            Vector3 at = sword != null ? sword.position : point;
            EventBus.Publish(new SwordDeflected(at, attacker)); // same sound + slow-mo as a normal parry
            Haptics.Pulse(HandednessRig.OffHand(GameSettings.Active.LeftHanded), 1f, 0.15f);
            Haptics.Pulse(HandednessRig.MainHand(GameSettings.Active.LeftHanded), 0.6f, 0.1f);
            ReleaseHandler(); // one block; the blade fights on
            return true;
        }

        /// <summary>The guard just ended: stop blocking and fly the blade home.</summary>
        private void Retire()
        {
            ReleaseHandler();
            if (sword == null) return;
            returnFrom = sword.position; returnFromRot = sword.rotation;
            returnedAt = Time.unscaledTime;
        }

        private void ReleaseHandler()
        {
            if (IncomingGuard.Handler != null && IncomingGuard.Handler.Target == (object)this) IncomingGuard.Handler = null;
        }

        /// <summary>Back on the holster exactly as KatanaHolster.Resheathe leaves it; components restored.</summary>
        private void Park()
        {
            returnedAt = -1f;
            if (sword == null) return;
            sword.localPosition = Vector3.zero;
            sword.localRotation = Quaternion.identity;
            foreach (var c in colliders) if (c != null) c.enabled = true;
            foreach (var b in blades) if (b != null) b.enabled = true;
            colliders.Clear(); blades.Clear();
            sword = null;
        }

        private void LateUpdate()
        {
            if (sword == null || anchor == null) return;
            float now = Time.unscaledTime;
            if (Returning)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((now - returnedAt) / ReturnSeconds));
                sword.SetPositionAndRotation(Vector3.Lerp(returnFrom, anchor.position, k), Quaternion.Slerp(returnFromRot, anchor.rotation, k));
                return;
            }
            if (!logic.Guarding || head == null) return;
            Vector3 centre = head.position, offset;
            Quaternion rot; // the blade runs along +Z
            if (prey != null)
            {
                centre = prey.transform.position;
                offset = SpiritBladeLogic.StrikeOffset(head.position - centre, now - startedAt);
                rot = Quaternion.LookRotation(-offset); // tip into the enemy
            }
            else
            {
                offset = SpiritBladeLogic.OrbitOffset(now - startedAt);
                rot = Quaternion.LookRotation(Vector3.Cross(Vector3.up, offset)); // tip first along the circle
            }
            centre.y = head.position.y - OrbitDrop;
            float dt = Time.unscaledDeltaTime;
            sword.SetPositionAndRotation(Vector3.MoveTowards(sword.position, centre + offset, SpiritBladeLogic.FlySpeed * dt),
                Quaternion.RotateTowards(sword.rotation, rot, 1080f * dt));
        }
    }
}
