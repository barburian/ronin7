using System.Collections.Generic;
using NUnit.Framework;
using Ronin7.Audio.Vfx;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>N4: the killing swing cuts the body along the plane of the blade.</summary>
    public class BodyCutTests
    {
        [Test]
        public void Plane_FollowsTheSwing_AndAThrustIsNoCut()
        {
            Assert.IsTrue(BodyCut.TryPlane(Vector3.forward, Vector3.left * 0.1f, out var n));
            Assert.Greater(n.y, 0.99f, "a level swing cuts level");
            Assert.IsTrue(BodyCut.TryPlane(Vector3.forward, Vector3.down * 0.1f, out n));
            Assert.Greater(Mathf.Abs(n.x), 0.99f, "a downward swing splits left from right");
            Assert.IsFalse(BodyCut.TryPlane(Vector3.forward, Vector3.forward * 0.1f, out _), "a thrust");
            Assert.IsFalse(BodyCut.TryPlane(Vector3.forward, Vector3.zero, out _), "a blade at rest");
        }

        [TestCase(1.1f, 2)]  // waist
        [TestCase(0.45f, 3)] // both legs, one by one
        [TestCase(50f, 0)]   // nowhere near
        public void Trooper_FallsInPieces(float height, int pieces)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ronin7/Prefabs/Roguelike/Enemies/Dominion_Trooper.prefab");
            var body = Object.Instantiate(prefab);
            BodyCut cut = null;
            try
            {
                cut = BodyCut.Begin(body, Resources.Load<Material>("Vfx/EnemyCut"), body.transform.position + Vector3.up * height, Vector3.up, Vector3.right);
                Assert.AreEqual(pieces, cut == null ? 0 : cut.transform.childCount);
                if (cut != null) Assert.IsEmpty(cut.GetComponentsInChildren<Collider>(), "nothing to trip over");
            }
            finally
            {
                if (cut != null) Object.DestroyImmediate(cut.gameObject);
                Object.DestroyImmediate(body);
            }
        }

        [Test]
        public void EveryEnemySkin_CanBeReadInABuild()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Ronin7/Prefabs/Roguelike/Enemies" }))
                foreach (var skin in AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)).GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (skin.sharedMesh != null) Assert.IsTrue(skin.sharedMesh.isReadable, AssetDatabase.GUIDToAssetPath(guid) + ": Read/Write is off, a killing swing would not cut it");
        }

        /// <summary>0.19.1 crashed on the Quest: the bow's string is a skin without bones, and it came before the archer's own.</summary>
        [Test]
        public void Archer_IsReadByItsBody_NotByItsBowstring()
        {
            GameObject Load(string p) => Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ronin7/Prefabs/Roguelike/" + p));
            var body = Load("Enemies/Dominion_Trooper.prefab");
            var bow = Load("Weapons/EW_Bow.prefab");
            try
            {
                bow.transform.SetParent(body.transform, false);
                bow.transform.SetAsFirstSibling();
                Assert.AreEqual("String", body.GetComponentInChildren<SkinnedMeshRenderer>().name, "the string is the first skin found");
                Assert.DoesNotThrow(() => BodyCut.Prepare(body));
                Assert.AreNotEqual("String", BodyCut.SkinOn(body).name);
                Assert.DoesNotThrow(() => BodyCut.Prepare(bow), "a skin without bones, on its own");
            }
            finally { Object.DestroyImmediate(body); }
        }

        [Test]
        public void Piece_FallsOntoTheFloor_AndStaysThere()
        {
            var box = new List<Vector3>();
            for (int i = 0; i < 8; i++) box.Add(new Vector3((i & 1) - 0.5f, (i >> 1 & 1) - 0.5f, (i >> 2) - 0.5f) * 0.4f);
            var piece = new CutPiece(Vector3.up * 1.4f, box);
            piece.Launch(Vector3.up, Vector3.right);
            for (int i = 0; i < 270; i++)
            {
                piece.Step(CutPiece.MaxStep);
                Assert.Greater(piece.Clearance, -0.02f, "sank into the floor at step " + i);
            }
            Assert.Less(piece.Clearance, 0.02f, "still in the air");
            Assert.Less(piece.velocity.magnitude, 0.3f, "still sliding");
        }

        [Test]
        public void Shaft_TakesThree_NoGiants_AndNothingOnItHasACollider()
        {
            GameObject Load(string n) => Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Ronin7/Prefabs/Roguelike/Enemies/{n}.prefab"));
            var pole = new GameObject("Pole", typeof(BoxCollider), typeof(Ronin7.Combat.BladeDamager));
            pole.GetComponent<BoxCollider>().size = new Vector3(0.05f, 0.05f, 1.1f);
            var made = new List<GameObject> { pole };
            try
            {
                var blade = pole.GetComponent<Ronin7.Combat.BladeDamager>();
                var burn = Resources.Load<Material>("Vfx/EnemyPBR_Dissolve");
                var giant = Load("Gravelkin_variant_02"); made.Add(giant);
                Assert.IsNull(BodySkewer.TryStick(giant, blade, burn, Vector3.up), "a giant");
                for (int i = 0; i < 4; i++)
                {
                    var foe = Load("Dominion_Trooper"); made.Add(foe);
                    var stuck = BodySkewer.TryStick(foe, blade, burn, Vector3.up);
                    if (stuck != null) made.Add(stuck);
                    Assert.AreEqual(i < BodySkewer.Limit, stuck != null, "body " + (i + 1));
                    if (stuck != null) Assert.IsEmpty(stuck.GetComponentsInChildren<Collider>());
                }
                Assert.AreEqual(BodySkewer.Limit, blade.GetComponent<BodySkewer>().Count);
            }
            finally
            {
                foreach (var weapon in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (weapon != null && weapon.name == "DroppedWeapon") made.Add(weapon.gameObject);
                foreach (var go in made) if (go != null) Object.DestroyImmediate(go);
            }
        }

        // One hand moved side to side: strokes of the given length (s) and speed (m/s).
        private static int ShakenOff(int strokes, float seconds, float speed)
        {
            var d = new ShakeDetector();
            int off = 0;
            float now = 0f;
            for (int i = 0; i < strokes; i++)
                for (float t = 0f; t < seconds; t += 1f / 72f, now += 1f / 72f)
                    if (d.Step(Vector3.right * ((i % 2 == 0 ? 1f : -1f) * speed), now)) off++;
            return off;
        }

        [Test]
        public void Wiggle_ShakesOff_ButASwingAParryOrASlowSwayDoesNot()
        {
            Assert.AreEqual(3, ShakenOff(6, 0.12f, 2f), "a wiggle: one body per turn after the first turns");
            Assert.AreEqual(0, ShakenOff(3, 0.15f, 5f), "a swing, back, and another");
            Assert.AreEqual(0, ShakenOff(8, 0.5f, 3f), "slow full swings");
            Assert.AreEqual(0, ShakenOff(8, 0.12f, 0.8f), "a trembling hand");
        }
    }
}
