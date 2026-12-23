using System.Reflection;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>Low cover in the rooms: enemies go round it, bolts stop on it, empty rooms are untouched.</summary>
    public class CoverTests
    {
        const BindingFlags Bf = BindingFlags.NonPublic | BindingFlags.Instance;
        const float Body = 0.4f, Piece = 0.85f;
        private GameObject go;

        [SetUp] public void Up() => Cover.Active.Clear();
        [TearDown] public void Down() { if (go != null) Object.DestroyImmediate(go); Cover.Active.Clear(); }

        private void Place(Vector3 at)
        {
            go = new GameObject("cover");
            go.transform.position = at;
            var c = go.AddComponent<Cover>();
            c.Radius = Piece;
            if (!Cover.Active.Contains(c)) Cover.Active.Add(c); // OnEnable does not run in EditMode
        }

        [Test] public void NoCover_ChangesNothing()
        {
            Vector3 p = new Vector3(1.23f, 0f, -4.56f), t = new Vector3(-3f, 0f, 2f);
            Assert.IsTrue(p.Equals(Cover.PushOut(p, Body)));
            Assert.IsTrue(t.Equals(Cover.Way(p, t, Body)));
        }

        [Test] public void LineClearOfThePiece_IsKept()
        {
            Place(new Vector3(0f, 0f, 4f));
            Vector3 t = new Vector3(3f, 0f, 6f);
            Assert.AreEqual(t, Cover.Way(new Vector3(3f, 0f, 0f), t, Body), "beside");
            Assert.AreEqual(Vector3.back, Cover.Way(Vector3.zero, Vector3.back, Body), "behind");
            Assert.AreEqual(Vector3.forward, Cover.Way(Vector3.zero, Vector3.forward, Body), "beyond the target");
        }

        // The enemy's own turn rate, turn easing and walk rule; the player stands still, hugs the piece, or is dead in line.
        [Test] public void Walker_ReachesThePlayer_FromEverySide(
            [Values(0f, 1f, 45f, 90f, 135f, 180f, 270f)] float bearing, [Values(1.2f, 2f, 4f)] float playerGap, [Values(1.2f, 2.8f)] float speed)
        {
            Vector3 c = new Vector3(0f, 0f, 4f), player = c + Vector3.back * playerGap;
            Place(c);
            Vector3 p = c + Quaternion.Euler(0f, bearing, 0f) * Vector3.forward * 3.5f;
            const float dt = 1f / 72f, range = 1.7f;
            float yaw = Quaternion.LookRotation(player - p).eulerAngles.y;
            float time = 0f;
            for (; time < 12f && Vector3.Distance(p, player) > range; time += dt)
            {
                Vector3 to = Cover.Way(p, player, Body) - p;
                yaw = MovementSmoothing.StepYaw(yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 150f, 8f, dt);
                Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                p += fwd * (Mathf.Clamp01(Vector3.Dot(fwd, to.normalized)) * speed * dt);
                p = Vector3.MoveTowards(p, Cover.PushOut(p, Body), 12f * dt);
                Assert.Greater(Vector3.Distance(p, c), Piece + Body - 0.05f, "walked into the piece");
            }
            Assert.Less(time, 12f, "stuck at " + p);
        }

        // 0.18.4 headset: in reach (1.7 m or a spear's 2.1 m) behind a pillar the player stands close to, it stopped there and swung through it.
        [Test] public void Enemy_InReachBehindAPiece_WalksRoundInsteadOfSwingingThroughIt([Values(1.7f, 2.1f)] float reach)
        {
            Place(Vector3.zero);
            GameObject body = new GameObject("enemy"), player = new GameObject("player");
            var def = ScriptableObject.CreateInstance<EnemyDefinition>();
            try
            {
                body.SetActive(false);
                var e = body.AddComponent<Enemy>();
                def.attackRange = reach;
                e.Configure(def);
                body.transform.SetPositionAndRotation(new Vector3(0f, 0f, Piece + Body), Quaternion.Euler(0f, 180f, 0f));
                player.transform.position = new Vector3(0.02f, 0f, Piece + Body - reach + 0.05f);
                typeof(MeleeAttacker).GetField("target", Bf).SetValue(e, player.AddComponent<Health>());
                FieldInfo state = typeof(MeleeAttacker).GetField("state", Bf);
                state.SetValue(e, System.Enum.Parse(state.FieldType, "Chase"));
                MethodInfo tick = typeof(Enemy).GetMethod("OnChaseTick", Bf);

                tick.Invoke(e, null);
                Assert.AreEqual("Chase", state.GetValue(e).ToString(), "the piece is in the way");
                Vector3 way = (Vector3)typeof(Enemy).GetProperty("FacePoint", Bf).GetValue(e) - body.transform.position;
                Assert.Less(Vector3.Angle(way, Vector3.back), 91f);
                Assert.Greater(Vector3.Angle(way, Vector3.back), 60f, "along the piece, not into it");

                Cover.Active.Clear();
                tick.Invoke(e, null);
                Assert.AreEqual("Windup", state.GetValue(e).ToString(), "free line: it strikes");
            }
            finally { Object.DestroyImmediate(body); Object.DestroyImmediate(player); Object.DestroyImmediate(def); }
        }

        [Test] public void PushOut_FromTheCentre_LandsOutside_KeepsHeight()
        {
            Place(new Vector3(2f, 0f, 1f));
            Vector3 p = Cover.PushOut(new Vector3(2f, 0.3f, 1f), Body);
            Assert.AreEqual(0.3f, p.y);
            Assert.AreEqual(Piece + Body, new Vector2(p.x - 2f, p.z - 1f).magnitude, 1e-4f);
        }

        [Test] public void Bolt_StopsOnCover()
        {
            Place(Vector3.zero);
            var col = go.AddComponent<BoxCollider>();
            var boltGo = new GameObject("bolt");
            try
            {
                var bolt = boltGo.AddComponent<Projectile>();
                typeof(Projectile).GetMethod("Awake", Bf).Invoke(bolt, null);
                bolt.Launch(null, null, new Vector3(0f, 0f, 3f), Quaternion.LookRotation(Vector3.back), 4f, 5f, 4f, 0.12f, Color.red, null);
                Assert.IsTrue((bool)typeof(Projectile).GetMethod("TryHit", Bf).Invoke(bolt, new object[] { col, Vector3.zero, Vector3.back }));
                Object.DestroyImmediate(go.GetComponent<Cover>());
                Assert.IsFalse((bool)typeof(Projectile).GetMethod("TryHit", Bf).Invoke(bolt, new object[] { col, Vector3.zero, Vector3.back }), "plain walls as before");
            }
            finally { Object.DestroyImmediate(boltGo); }
        }
    }
}
