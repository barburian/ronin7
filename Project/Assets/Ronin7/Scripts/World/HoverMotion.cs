using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;

namespace Ronin7.World
{
    /// <summary>
    /// P13-17: weight for a rigid hover hull (drones). Tips the hull into acceleration and braking, tenses while a shot charges,
    /// kicks back when it leaves, rocks on a hit and drifts at idle, on top of the game's own bank, bob and attack lean. Same contract as
    /// <see cref="RigMotion"/>: applied last and only for the picture, taken off by <see cref="MeleeAttacker.RestoreGamePose"/>
    /// before the game reads the muzzle.
    /// </summary>
    [DefaultExecutionOrder(100)] // after NpcWalkAnimator and MeleeAttacker
    public class HoverMotion : MonoBehaviour
    {
        private const float Spring = 13f, Damping = 8f; // rad/s, 1/s: a light hull rocks back once or twice
        private const float PitchDegrees = 12f;         // at MovementSmoothing.BankAccelForMax

        private Transform hull, centre;
        private Vector3 gamePos;
        private Quaternion gameRot;
        private bool applied, tracking;
        private MeleeAttacker melee;
        private Health health;
        private Renderer skin;

        private Vector3 lastPos, velocity;                // world
        private float pitch, charge, idle, sag, clock;
        private Vector3 tilt, tiltSpeed, shove, shoveSpeed; // body space: degrees, metres
        private MeleeAttacker.PosePhase phase;

        private void Awake() => Bind();

        internal void Bind()
        {
            melee = GetComponent<MeleeAttacker>();
            health = GetComponent<Health>();
            skin = GetComponentInChildren<SkinnedMeshRenderer>(true);
            hull = NpcWalkAnimator.FindDeep(transform, NpcWalkAnimator.RootBoneName);
            centre = NpcWalkAnimator.FindDeep(transform, NpcWalkAnimator.BodyBoneName);
            if (melee == null || hull == null || centre == null) { enabled = false; return; }
            clock = Random.value * 10f; // two drones must not drift in step
            melee.RestoreGamePose = Restore;
        }

        private void OnEnable()
        {
            tracking = false;
            pitch = charge = idle = sag = 0f;
            tilt = tiltSpeed = shove = shoveSpeed = Vector3.zero;
            phase = MeleeAttacker.PosePhase.None;
            if (health != null) health.Damaged += OnDamaged;
        }

        private void OnDisable() { Restore(); if (health != null) health.Damaged -= OnDamaged; }

        private void OnDamaged(DamageInfo info)
        {
            if (info.Type == DamageType.Status) return;
            Vector3 push = transform.InverseTransformDirection(info.Direction);
            push.y = 0f;
            push = push.sqrMagnitude < 1e-4f ? Vector3.back : push.normalized;
            tiltSpeed += new Vector3(push.z, 0.4f * push.x, -push.x) * 280f; // peaks near 14 degrees
            shoveSpeed += push * 2f; // near 10 cm
        }

        private void LateUpdate()
        {
            if (skin != null && !skin.isVisible) return; // off screen the hull stays in the game pose
            Tick(Time.deltaTime);
        }

        /// <summary>Back to the pose the game logic wrote.</summary>
        internal void Restore()
        {
            if (!applied) return;
            applied = false;
            hull.localPosition = gamePos;
            hull.localRotation = gameRot;
        }

        internal void Tick(float dt)
        {
            Restore();
            dt = Mathf.Min(dt, 0.05f);
            if (dt > 0f) Drive(dt);

            gamePos = hull.localPosition;
            gameRot = hull.localRotation;
            applied = true;
            float drift = idle * 1.5f;
            var turn = Quaternion.Euler(tilt.x + pitch + 16f * sag + drift * Mathf.Sin(clock * 1.1f), tilt.y + 2f * drift * Mathf.Sin(clock * 0.7f), tilt.z);
            // Charging: drawn back and trembling harder as the shot nears.
            Vector3 move = shove + new Vector3(0.03f * idle * Mathf.Sin(clock * 0.9f) + 0.006f * charge * charge * Mathf.Sin(clock * 70f), 0f, -0.09f * charge);
            turn = transform.rotation * turn * Quaternion.Inverse(transform.rotation);
            Vector3 pivot = centre.position; // the hull turns about its middle, not about the bone
            hull.SetPositionAndRotation(pivot + turn * (hull.position - pivot) + transform.rotation * move, turn * hull.rotation);
            melee.DrawEdge();
        }

        private void Drive(float dt)
        {
            clock += dt;
            Vector3 pos = transform.position, v = (pos - lastPos) / dt;
            v.y = 0f;
            if (!tracking || v.sqrMagnitude > 144f) v = velocity = Vector3.zero; // spawned or teleported
            tracking = true;
            lastPos = pos;
            Vector3 smooth = Vector3.Lerp(velocity, v, 1f - Mathf.Exp(-14f * dt));
            float ahead = Vector3.Dot((smooth - velocity) / dt, transform.forward);
            velocity = smooth;

            var now = melee.Phase;
            float p = melee.PhaseProgress;
            bool windup = now == MeleeAttacker.PosePhase.Windup, strike = now == MeleeAttacker.PosePhase.Strike;
            if (phase == MeleeAttacker.PosePhase.Strike && now == MeleeAttacker.PosePhase.Recover) // the bolt just left
            {
                shoveSpeed += Vector3.back * 3f; // near 15 cm
                tiltSpeed += Vector3.left * 200f; // nose up 10 degrees
            }
            phase = now;
            bool dead = now == MeleeAttacker.PosePhase.Dead;
            pitch = MovementSmoothing.StepEase(pitch, dead ? 0f : Mathf.Clamp(ahead / MovementSmoothing.BankAccelForMax, -1f, 1f) * PitchDegrees, MovementSmoothing.BankEase, dt);
            charge = windup ? Mathf.SmoothStep(0f, 1f, p) : Mathf.MoveTowards(charge, strike ? 1f : 0f, dt * 12f);
            idle = MovementSmoothing.StepEase(idle, now == MeleeAttacker.PosePhase.None ? 1f - Mathf.Clamp01(velocity.magnitude) : 0f, 4f, dt);
            sag = MovementSmoothing.StepEase(sag, now == MeleeAttacker.PosePhase.Stagger ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, p)) : 0f, 9f, dt);
            tiltSpeed += (-Spring * Spring * tilt - Damping * tiltSpeed) * dt;
            tilt += tiltSpeed * dt;
            shoveSpeed += (-Spring * Spring * shove - Damping * shoveSpeed) * dt;
            shove += shoveSpeed * dt;
        }
    }
}
