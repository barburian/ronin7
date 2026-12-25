using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike
{
    /// <summary>N0-7: a bolt or bomb never jumps over a held blade between two frames, on either blade of the Double Katana.</summary>
    public class BladeMeetsBoltTests
    {
        private const BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly Vector3 Far = new Vector3(500f, 0f, 500f);
        private readonly List<GameObject> made = new List<GameObject>();
        private int eaten, back;

        [SetUp]
        public void SetUp()
        {
            eaten = back = 0;
            EventBus.Subscribe<ProjectileImpact>(OnImpact);
            EventBus.Subscribe<ShotReflected>(OnBack);
        }

        [TearDown]
        public void TearDown()
        {
            EventBus.Unsubscribe<ProjectileImpact>(OnImpact);
            EventBus.Unsubscribe<ShotReflected>(OnBack);
            foreach (var g in made) if (g != null) Object.DestroyImmediate(g);
            made.Clear();
        }

        private void OnImpact(ProjectileImpact e) => eaten++;
        private void OnBack(ShotReflected e) => back++;

        /// <summary>A copy of the shipped sword, its blade standing upright at <see cref="Far"/>.</summary>
        private BladeDamager Sword(string name, float speed, bool held)
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Ronin7/Scenes/RunArena.unity");
            try
            {
                Grabbable source = null;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var g in root.GetComponentsInChildren<Grabbable>(true)) if (g.name == name) source = g;
                Assert.IsNotNull(source, name);
                var copy = Object.Instantiate(source.gameObject);
                made.Add(copy);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(copy, UnityEngine.SceneManagement.SceneManager.GetActiveScene());
                copy.SetActive(true);
                copy.transform.SetPositionAndRotation(Far, Quaternion.LookRotation(Vector3.up));
                var hand = new GameObject("Hand");
                made.Add(hand);
                hand.transform.SetPositionAndRotation(copy.transform.position, copy.transform.rotation);
                var grab = copy.GetComponent<Grabbable>();
                typeof(Grabbable).GetMethod("Awake", BF).Invoke(grab, null);
                if (held) grab.Grab(hand.transform); else copy.transform.SetParent(hand.transform, true);
                var blade = copy.GetComponentInChildren<BladeDamager>(true);
                typeof(BladeDamager).GetMethod("Awake", BF).Invoke(blade, null);
                typeof(BladeDamager).GetMethod("LateUpdate", BF).Invoke(blade, null);
                typeof(BladeDamager).GetField("speed", BF).SetValue(blade, speed);
                return blade;
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private Projectile Bolt(Vector3 at, float gravity, float blast)
        {
            var g = new GameObject("Bolt", typeof(Rigidbody), typeof(SphereCollider), typeof(TrailRenderer));
            made.Add(g);
            var p = g.AddComponent<Projectile>();
            typeof(Projectile).GetMethod("Awake", BF).Invoke(p, null);
            p.Launch(null, null, at, Quaternion.LookRotation(Vector3.back), 16f, 10f, 4f, 0.06f, Color.yellow, null, gravity, BulletShape.Orb, blast);
            return p;
        }

        /// <summary>One slow frame (32 cm at 16 m/s) from well before the blade to well behind it.</summary>
        private bool FlyThrough(BladeDamager blade, float gravity = 0f, float blast = 0f)
        {
            Vector3 mid = blade.transform.position;
            return Bolt(mid + Vector3.forward * 0.16f, gravity, blast).MeetBlade(blade, mid + Vector3.forward * 0.16f, mid + Vector3.back * 0.16f, 0.06f);
        }

        [Test]
        public void FastBolt_IsEatenByAStillBlade_AndBattedByAFastOne([Values("Sword", "SwordLeft")] string sword, [Values(0f, 5f)] float speed)
        {
            Assert.IsTrue(FlyThrough(Sword(sword, speed, true)));
            Assert.AreEqual(speed > 0f ? 1 : 0, back);
            Assert.AreEqual(speed > 0f ? 0 : 1, eaten);
        }

        [Test]
        public void Bomb_IsBattedByAFastBlade([Values("Sword", "SwordLeft")] string sword)
        {
            Assert.IsTrue(FlyThrough(Sword(sword, 5f, true), 9f, 1.3f));
            Assert.AreEqual(1, back);
            Assert.AreEqual(0, eaten, "it must not go off on the blade");
        }

        [Test]
        public void SwordOnTheHip_IsNoGuard() => Assert.IsFalse(FlyThrough(Sword("SwordLeft", 5f, false)));

        [Test]
        public void TheBladesOwnMove_Counts()
        {
            var blade = Sword("SwordLeft", 5f, true);
            Vector3 bolt = blade.transform.position + Vector3.right * 0.2f;
            Assert.IsFalse(blade.Meets(bolt, bolt, 0.06f, out _));
            blade.transform.root.position += Vector3.right * 0.4f; // the swing passed over a bolt that hung still
            Assert.IsTrue(blade.Meets(bolt, bolt, 0.06f, out _));
        }
    }
}
