using System.Collections.Generic;
using Ronin7.Combat;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Player
{
    /// <summary>P10-04a Spirit Blade (pure): tap the holstered 2nd katana's hilt, it guards <see cref="GuardSeconds"/> s
    /// and auto-parries ONE hit; <see cref="Cooldown"/> s (AbilityHaste scales it) starts when the guard ENDS
    /// (hit eaten or timed out). All times are the caller's unscaled clock.</summary>
    public class SpiritBladeLogic
    {
        public const float TapRadius = 0.15f; // first guess, tune on headset: hand-to-hilt distance that counts as a tap
        public const float GuardSeconds = 5f, Cooldown = 20f;

        public enum Tap { None, Cast, Gripped, Cooldown }

        private SkillCooldown cooldown;
        private float guardEnd, scale = 1f;
        private bool wasNear;

        public bool Guarding { get; private set; }

        /// <summary>Full cooldown while the guard is up (it has not started counting yet).</summary>
        public float ReadyIn(float now) => Guarding ? Cooldown : cooldown.ReadyIn(now);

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
            Guarding = true; guardEnd = now + GuardSeconds; scale = cooldownScale;
            return Tap.Cast;
        }

        /// <summary>True the frame the 5 s ran out unused (the guard has just ended and the cooldown started).</summary>
        public bool Tick(float now)
        {
            if (!Guarding || now < guardEnd) return false;
            End(now);
            return true;
        }

        /// <summary>An incoming hit: true if the guard eats it (once), which ends the guard.</summary>
        public bool TryConsume(float now)
        {
            if (!Guarding || now >= guardEnd) return false;
            End(now);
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
    /// <see cref="KatanaHolster.OffhandAnchorName"/> holster) while armed; the blade then hovers in front of the chest for
    /// 5 s, code-animated, and the single <see cref="IncomingGuard"/> slot lets it eat one melee or projectile hit (never an
    /// unparryable strike). While out its colliders and BladeDamagers are off: it cannot be grabbed, cannot push the
    /// CharacterController or the camera, and cannot hurt anything, so drawing it by hand mid-guard cannot happen.
    /// </summary>
    public class SpiritBladeController : MonoBehaviour
    {
        private const float FlyOutSeconds = 0.2f, ReturnSeconds = 0.3f, SpinDegPerSec = 120f;
        private static readonly Vector3 GuardOffset = new Vector3(0f, -0.35f, 0.4f); // from the head, yaw-aligned

        private readonly SpiritBladeLogic logic = new SpiritBladeLogic();
        private readonly List<Collider> colliders = new List<Collider>();
        private readonly List<BladeDamager> blades = new List<BladeDamager>();
        private PlayerCombatModifiers mods;
        private KatanaHolster holster;
        private Transform sword, anchor, head;
        private float startedAt = -1f, returnedAt = -1f;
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
            if (logic.Tick(now)) Retire(); // 5 s unused
            if (Returning && now - returnedAt >= ReturnSeconds) Park();
            if (logic.Guarding) return;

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
            if (holster == null || holster.transform.parent != rig.transform)
                holster = rig.transform.Find(KatanaHolster.OffhandAnchorName)?.GetComponent<KatanaHolster>();
            var grab = holster != null ? holster.Sword : null;
            if (grab == null || !grab.gameObject.activeInHierarchy || !holster.IsSheathed || Returning) { notHolstered = true; return; }
            notHolstered = false;
            Transform offHand = HandednessRig.OffHand(rig, GameSettings.Active.LeftHanded);
            if (offHand == null) return;
            var grabber = offHand.GetComponent<Grabber>();
            if (mods == null) mods = GetComponentInParent<PlayerCombatModifiers>();
            float dist = Vector3.Distance(offHand.position, grab.transform.position);
            var tap = logic.Sample(dist, grabber != null && (grabber.GripHeld || grabber.Held != null), now, SkillRig.CooldownScale(mods));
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
            startedAt = now; returnedAt = -1f;
            colliders.Clear(); blades.Clear();
            foreach (var c in sword.GetComponentsInChildren<Collider>(true)) if (c.enabled) { colliders.Add(c); c.enabled = false; }
            foreach (var b in sword.GetComponentsInChildren<BladeDamager>(true)) if (b.enabled) { blades.Add(b); b.enabled = false; }
            IncomingGuard.Handler = Block;
            Haptics.Pulse(HandednessRig.OffHand(GameSettings.Active.LeftHanded), 0.6f, 0.1f);
            EventBus.Publish(new AbilityActivated(ArtId.SpiritBlade));
        }

        private bool Block(GameObject attacker, Vector3 point)
        {
            if (!logic.TryConsume(Time.unscaledTime)) return false;
            Vector3 at = sword != null ? sword.position : point;
            EventBus.Publish(new SwordDeflected(at, attacker)); // same sound + slow-mo as a normal parry
            Haptics.Pulse(HandednessRig.OffHand(GameSettings.Active.LeftHanded), 1f, 0.15f);
            Haptics.Pulse(HandednessRig.MainHand(GameSettings.Active.LeftHanded), 0.6f, 0.1f);
            Retire();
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
            Vector3 f = head.forward; f.y = 0f;
            f = f.sqrMagnitude < 1e-4f ? Vector3.forward : f.normalized;
            Vector3 hover = head.position + Quaternion.LookRotation(f) * GuardOffset + Vector3.up * (Mathf.Sin(now * 3f) * 0.02f);
            // ponytail: spins around the vertical, blade axis unknown; per-model orientation if it reads wrong on the headset.
            Quaternion rot = Quaternion.AngleAxis(now * SpinDegPerSec, Vector3.up) * anchor.rotation;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((now - startedAt) / FlyOutSeconds));
            sword.SetPositionAndRotation(Vector3.Lerp(anchor.position, hover, t), Quaternion.Slerp(anchor.rotation, rot, t));
        }
    }
}
