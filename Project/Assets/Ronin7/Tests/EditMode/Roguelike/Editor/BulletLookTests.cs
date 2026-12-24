using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.EditorTools;
using Ronin7.Enemies;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike.Editor
{
    /// <summary>Beta B2: every ranged weapon has its own bullet, and a pooled bolt never keeps the last one's.</summary>
    public class BulletLookTests
    {
        private const BindingFlags Bf = BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly Color Gold = new Color(1f, 0.75f, 0.2f);
        private GameObject poolGo, camGo;
        private ProjectilePool pool;
        private Projectile bolt;

        [SetUp]
        public void SetUp()
        {
            poolGo = new GameObject("pool");
            pool = poolGo.AddComponent<ProjectilePool>();
            bolt = (Projectile)typeof(ProjectilePool).GetMethod("CreateBolt", Bf).Invoke(pool, new object[] { 0 });
            typeof(Projectile).GetMethod("Awake", Bf).Invoke(bolt, null);
            if (Camera.main == null) { camGo = new GameObject("cam") { tag = "MainCamera" }; camGo.AddComponent<Camera>(); }
        }

        [TearDown]
        public void TearDown()
        {
            if (bolt != null) Object.DestroyImmediate(bolt.gameObject);
            Object.DestroyImmediate(poolGo);
            if (camGo != null) Object.DestroyImmediate(camGo);
        }

        private void Launch(BulletShape shape, float gravity = 0f) =>
            bolt.Launch(pool, null, Vector3.zero, Quaternion.identity, 4f, 5f, 4f, 0.12f, Gold, null, gravity, shape);

        private object Field(string name) => typeof(Projectile).GetField(name, Bf).GetValue(bolt);

        private void AssertTint(Color want)
        {
            var mpb = new MaterialPropertyBlock();
            bolt.GetComponent<MeshRenderer>().GetPropertyBlock(mpb);
            Vector4 off = (Vector4)(mpb.GetColor("_BaseColor") - want);
            Assert.Less(off.magnitude, 1e-3f, "got " + mpb.GetColor("_BaseColor")); // the block stores it linear: rounding
        }

        [Test]
        public void EveryRangedWeaponNamesItsOwnBullet()
        {
            var seen = new HashSet<BulletShape>();
            var meshes = new HashSet<Mesh>();
            foreach (var w in new[] { "Bow", "Crossbow", "Blaster", "Staff", "Bomb" })
            {
                var def = EnemyWeaponBuilder.Load(w);
                Assert.AreNotEqual(BulletShape.Orb, def.bullet, w + " still fires the drone orb");
                Assert.IsTrue(seen.Add(def.bullet), w + " shares its bullet");
                Assert.IsTrue(meshes.Add(BulletModels.MeshFor(def.bullet)), w + " shares its mesh");
                Assert.AreEqual(EnemyWeaponBuilder.BulletFor(w), def.bullet, w + ": asset and builder agree");
                foreach (var p in def.patterns)
                    foreach (var s in p.strikes) Assert.AreEqual(p.name == "Charged", s.charged, w + " " + p.name);
            }
        }

        [Test]
        public void ReusedBolt_KeepsNothingOfTheLastShot()
        {
            Launch(BulletShape.Orb);
            Mesh orb = bolt.GetComponent<MeshFilter>().sharedMesh;
            var trail = bolt.GetComponent<TrailRenderer>();
            float width = trail.startWidth, time = trail.time;
            Color start = trail.startColor;

            Launch(BulletShape.Swirl);
            Assert.AreSame(BulletModels.MeshFor(BulletShape.Swirl), bolt.GetComponent<MeshFilter>().sharedMesh);
            Assert.IsNotNull(Field("homing"));
            bolt.Reflect(null);

            Launch(BulletShape.Orb);
            Assert.AreSame(orb, bolt.GetComponent<MeshFilter>().sharedMesh);
            Assert.AreEqual(width, trail.startWidth, 1e-5f);
            Assert.AreEqual(time, trail.time, 1e-5f);
            Assert.AreEqual(start, trail.startColor);
            AssertTint(Gold);
            Assert.IsNull(Field("homing"));
            Assert.IsFalse(bolt.Reflected);
        }

        [Test]
        public void SentBack_TurnsBlue_AndStopsCurving([Values] BulletShape shape)
        {
            Launch(shape);
            AssertTint(Gold);
            var mat = bolt.GetComponent<MeshRenderer>().sharedMaterial;
            bolt.Reflect(null);
            AssertTint(Projectile.ReflectedColor);
            Color t = bolt.GetComponent<TrailRenderer>().startColor;
            Assert.Greater(t.b, t.r, "the trail too");
            Assert.IsNull(Field("homing"));
            Assert.AreSame(Resources.Load<Material>("Vfx/BoltOrb"), mat, "one material for every bullet");
        }

        /// <summary>Flies the staff orb from 6 m at a standing-then-stepping player; returns the closest pass (m, centre to centre, flat).</summary>
        private static float ClosestPass(System.Func<float, Vector3> player, out float turned)
        {
            var look = BulletModels.LookFor(BulletShape.Swirl);
            Vector3 p = Vector3.zero, dir = (player(0f) - p).normalized;
            float left = look.TurnMax, best = float.MaxValue;
            turned = 0f;
            const float dt = 1f / 72f;
            for (float t = 0f; t < 4f; t += dt)
            {
                Vector3 before = dir;
                dir = Projectile.Curve(dir, player(t) - p, look.TurnRate * dt, ref left);
                turned += Vector3.Angle(before, dir);
                p += dir * (4f * dt);
                best = Mathf.Min(best, Vector3.Distance(p, player(t)));
            }
            return best;
        }

        [Test]
        public void StaffOrb_CurvesOnlySoFar()
        {
            float pass = ClosestPass(t => new Vector3(Mathf.Min(0.8f, 1.5f * t), 0f, 6f), out float turned);
            Assert.Less(pass, 0.3f, "an early small step is followed");
            ClosestPass(t => new Vector3(3f * t, 0f, 6f), out turned);
            Assert.LessOrEqual(turned, BulletModels.LookFor(BulletShape.Swirl).TurnMax + 0.1f, "the total is capped");
            Assert.Greater(turned, 1f);
        }

        [Test]
        public void Sidestep_StillBeatsTheStaffOrb()
        {
            // Steps 0.8 m aside when the orb is 2.4 m away: 0.3 m body + 0.12 m orb must miss.
            const float at = 3.6f / 4f;
            float pass = ClosestPass(t => new Vector3(Mathf.Clamp((t - at) * 2f, 0f, 0.8f), 0f, 6f), out _);
            Assert.Greater(pass, 0.3f + 0.12f);
            Assert.Less(ClosestPass(_ => new Vector3(0f, 0f, 6f), out float _), 0.05f, "standing still is a hit");
        }

        [Test]
        public void Arrow_SticksThenGoesBack_BombDoesNot()
        {
            foreach (var (shape, sticks) in new[] { (BulletShape.Arrow, true), (BulletShape.Grenade, false) })
            {
                bolt.IsPooled = false;
                Launch(shape, 5f);
                ProjectileImpact? seen = null;
                System.Action<ProjectileImpact> on = e => seen = e;
                Ronin7.Core.EventBus.Subscribe(on);
                try { typeof(Projectile).GetMethod("Land", Bf).Invoke(bolt, new object[] { Vector3.zero }); }
                finally { Ronin7.Core.EventBus.Unsubscribe(on); }
                Assert.AreEqual(shape, seen.Value.Shape);
                Assert.AreEqual(sticks, bolt.gameObject.activeSelf);
                Assert.AreEqual(!sticks, bolt.IsPooled);
                Assert.IsFalse((bool)Field("live"), "never hits while stuck");
            }
        }
    }
}
