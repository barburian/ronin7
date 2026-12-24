using Ronin7.Combat;
using Ronin7.Enemies;
using UnityEngine;

namespace Ronin7.World
{
    /// <summary>B6-10: the Void Jelly's hanging tendrils. They trail behind its flight and turns, drift at idle, flare out while a shot
    /// charges and fall slack in the weak window. Two springs shared by all tendrils, so the cost is one rotation per bone.</summary>
    [DefaultExecutionOrder(101)] // after HoverMotion: the bell's final place this frame
    public class TendrilSway : MonoBehaviour
    {
        public const string BoneName = "Rig_Tendril", TipName = "Tip";
        private const float Spring = 6f, Damping = 5f;             // the upper halves; the lower halves chase them
        private const float TrailDegrees = 14f, MaxTrail = 40f;    // per m/s of flight
        private const float FlareDegrees = 16f;

        private Transform body;
        private Transform[] upper, lower;
        private Vector3[] outward;
        private Renderer skin;
        private MeleeAttacker melee;
        private Vector3 lastPos;
        private float lastYaw, turn, flare, slack, clock;
        private Vector2 trail, trailSpeed, tail; // body space x/z, degrees
        private bool tracking;
        private JellyEnemy jelly;
        private JellyArcs arcs;
        private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
        private static MaterialPropertyBlock block;

        /// <summary>The body is still fading in after its spawn (DeathDissolve runs its amount from 1 to 0).</summary>
        internal bool FadingIn
        {
            get
            {
                if (!skin.HasPropertyBlock()) return false;
                skin.GetPropertyBlock(block ??= new MaterialPropertyBlock());
                return block.GetFloat(DissolveId) > 0f;
            }
        }

        private void Awake()
        {
            Bind();
            jelly = (JellyEnemy)melee;
            var tips = new Transform[lower.Length];
            for (int i = 0; i < tips.Length; i++) tips[i] = lower[i].Find(TipName);
            arcs = new JellyArcs(jelly, tips);
        }

        internal void Bind()
        {
            melee = GetComponent<MeleeAttacker>();
            skin = GetComponentInChildren<SkinnedMeshRenderer>(true);
            body = NpcWalkAnimator.FindDeep(transform, NpcWalkAnimator.BodyBoneName);
            int n = 0;
            while (body.Find(BoneName + n.ToString("00") + "A") != null) n++;
            upper = new Transform[n];
            lower = new Transform[n];
            outward = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                upper[i] = body.Find(BoneName + i.ToString("00") + "A");
                lower[i] = upper[i].Find(BoneName + i.ToString("00") + "B");
                Vector3 o = upper[i].localPosition;
                o.y = 0f;
                outward[i] = o.normalized;
            }
            clock = Random.value * 10f; // two of them must not sway in step
        }

        private void OnEnable() => tracking = false;

        private void LateUpdate()
        {
            if (!skin.isVisible && !jelly.Zapping) { tracking = false; arcs.Hide(); return; }
            Tick(Time.deltaTime);
            if (FadingIn) arcs.Hide(); // no lightning in empty air
            else arcs.Tick(Time.deltaTime);
        }

        internal void Tick(float dt)
        {
            dt = Mathf.Min(dt, 0.05f);
            if (dt <= 0f) return;
            clock += dt;
            Vector3 pos = body.position, v = (pos - lastPos) / dt;
            float yaw = body.eulerAngles.y, spin = Mathf.DeltaAngle(lastYaw, yaw) / dt;
            if (!tracking || v.sqrMagnitude > 144f) { v = Vector3.zero; spin = 0f; } // spawned or teleported
            tracking = true;
            lastPos = pos;
            lastYaw = yaw;

            var phase = melee.Phase;
            bool charging = phase == MeleeAttacker.PosePhase.Windup || phase == MeleeAttacker.PosePhase.Strike;
            bool limp = phase == MeleeAttacker.PosePhase.Recover || phase == MeleeAttacker.PosePhase.Stagger || phase == MeleeAttacker.PosePhase.Dead;
            flare = MovementSmoothing.StepEase(flare, charging ? 1f : 0f, charging ? 3f : 10f, dt);
            slack = MovementSmoothing.StepEase(slack, limp ? 1f : 0f, 5f, dt);
            turn = MovementSmoothing.StepEase(turn, Mathf.Clamp(spin * 0.12f, -25f, 25f), 5f, dt);

            v = Quaternion.Inverse(body.rotation) * v;
            Vector2 want = Vector2.ClampMagnitude(new Vector2(v.x, v.z) * -TrailDegrees, MaxTrail);
            trailSpeed += ((want - trail) * (Spring * Spring) - trailSpeed * Damping) * dt;
            trail += trailSpeed * dt;
            tail = Vector2.Lerp(tail, trail, 1f - Mathf.Exp(-4f * dt));

            float drift = 5f * (1f - 0.6f * flare) * (1f - 0.7f * slack);
            for (int i = 0; i < upper.Length; i++)
            {
                Vector3 o = outward[i];
                float wave = clock * 1.7f + i * 2.4f, open = FlareDegrees * flare - 9f * slack;
                Vector2 lag = new Vector2(-o.z, o.x) * turn; // the tips stay behind the turn
                upper[i].localRotation = Swing(trail + lag + new Vector2(o.x, o.z) * (open + drift * Mathf.Sin(wave)));
                lower[i].localRotation = Swing(tail * 0.9f + lag + new Vector2(o.x, o.z) * (open + 1.8f * drift * Mathf.Sin(wave - 1.1f))
                    + new Vector2(-o.z, o.x) * (drift * Mathf.Sin(wave * 0.7f)));
            }
        }

        /// <summary>Swings a hanging bone's lower end towards body-space x/z, degrees.</summary>
        private static Quaternion Swing(Vector2 to) => Quaternion.Euler(-to.y, 0f, to.x);
    }
}
