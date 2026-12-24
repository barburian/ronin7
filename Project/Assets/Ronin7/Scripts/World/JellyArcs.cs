using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;

namespace Ronin7.World
{
    /// <summary>B6-10: the lightning round the Void Jelly's tendril tips. A few small sparks while it floats, more and longer ones while it
    /// charges, down to the floor inside the ring for a zap, all the way to the ring's edge at the discharge, none while it is weak.
    /// Fixed pool, the charged shot's spark meshes and the shared bullet material. Driven by <see cref="TendrilSway"/>.</summary>
    internal sealed class JellyArcs
    {
        internal const int Max = 10, Idle = 3;
        private static readonly Color Violet = new Color(0.7f, 0.68f, 1.4f); // reflected bullets are cyan, shots gold, warnings red

        private readonly JellyEnemy jelly;
        private readonly Transform[] tips;
        private readonly Renderer[] arcs = new Renderer[Max];
        private readonly float[] left = new float[Max], roll = new float[Max];
        private readonly int[] from = new int[Max], to = new int[Max]; // to < 0: down to the floor

        internal JellyArcs(JellyEnemy jelly, Transform[] tips)
        {
            this.jelly = jelly;
            this.tips = tips;
            var mat = Resources.Load<Material>("Vfx/BoltOrb");
            for (int i = 0; i < Max; i++)
            {
                var go = new GameObject("Arc", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(jelly.transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = BulletModels.ArcMesh(i % 3);
                arcs[i] = go.GetComponent<Renderer>();
                arcs[i].sharedMaterial = mat;
                arcs[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                arcs[i].enabled = false;
                RendererTint.Apply(arcs[i], Violet);
            }
        }

        /// <summary>Pure: arcs that may be lit at once. <paramref name="charge"/> 0..1 through any charge-up.</summary>
        internal static int Count(MeleeAttacker.PosePhase phase, float charge) => phase switch
        {
            MeleeAttacker.PosePhase.None => Idle,
            MeleeAttacker.PosePhase.Windup => Mathf.RoundToInt(Mathf.Lerp(Idle, Max, charge)),
            MeleeAttacker.PosePhase.Strike => Max,
            _ => 0,
        };

        internal void Tick(float dt)
        {
            bool steady = GameSettings.Active.ReduceFlashes, zap = jelly.Zapping, burst = jelly.Discharging;
            var phase = jelly.Phase;
            float charge = phase == MeleeAttacker.PosePhase.Windup ? jelly.PhaseProgress : phase == MeleeAttacker.PosePhase.Strike ? 1f : 0f;
            int count = Count(phase, charge);
            for (int i = 0; i < Max; i++)
            {
                bool floor = burst || (zap && i % 2 == 1);
                if (i >= count) { arcs[i].enabled = false; left[i] = 0f; continue; }
                left[i] -= dt;
                if (arcs[i].enabled && to[i] < 0 != floor) left[i] = 0f;
                if (left[i] <= 0f)
                {
                    if (arcs[i].enabled && !steady && !burst && charge < 1f) // a pause, shorter the more it is charged
                    {
                        arcs[i].enabled = false;
                        left[i] = Random.Range(0.3f, 1.2f) * (1f - charge);
                        continue;
                    }
                    int step = floor ? 0 : 1 + (i + (int)(charge * 3f)) % 3;
                    from[i] = steady || burst ? i * tips.Length / Max : Random.Range(0, tips.Length);
                    to[i] = floor ? -1 : (from[i] + step) % tips.Length;
                    roll[i] = steady ? i * 137f : Random.Range(0f, 360f);
                    left[i] = steady || burst ? 1f : Random.Range(0.12f, 0.25f);
                    arcs[i].enabled = true;
                }
                Place(i, burst ? 1f : charge);
            }
        }

        private void Place(int i, float charge)
        {
            Vector3 a = tips[from[i]].position, b;
            if (to[i] >= 0) b = tips[to[i]].position;
            else
            {
                Vector3 centre = jelly.transform.position, o = a - centre;
                o.y = 0f;
                b = centre + o.normalized * (JellyEnemy.ZapRadius * Mathf.Lerp(0.45f, 1f, charge));
                b.y = centre.y + 0.04f;
            }
            Vector3 d = b - a;
            float length = d.magnitude;
            if (length < 0.01f) return;
            Transform t = arcs[i].transform;
            t.SetPositionAndRotation((a + b) * 0.5f, Quaternion.LookRotation(d) * Quaternion.Euler(0f, 0f, roll[i]));
            float wide = Mathf.Lerp(0.3f, 0.5f, length);
            t.localScale = new Vector3(wide, wide, length / BulletModels.ArcLength) / jelly.transform.lossyScale.x;
        }

        internal void Hide()
        {
            for (int i = 0; i < Max; i++) arcs[i].enabled = false;
        }
    }
}
