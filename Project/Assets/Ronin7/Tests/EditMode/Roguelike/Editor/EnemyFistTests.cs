using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Ronin7.EditorTools;
using Ronin7.Enemies;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    public class EnemyFistTests
    {
        [Test]
        public void Quadratic_RecoversTheCurve()
        {
            var x = new List<float> { 0f, 0.25f, 0.5f, 0.75f, 1f };
            Vector3 fit = EnemyFistBuilder.Quadratic(x, x.Select(q => 0.1f - 0.3f * q + 0.2f * q * q).ToList());
            Assert.Less((fit - new Vector3(0.1f, -0.3f, 0.2f)).magnitude, 1e-3f);
        }

        [Test]
        public void Broker_HoldsHisHandleLevel_SoTheBlasterDoesNotAimAtTheFloor()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ronin7/Prefabs/Roguelike/Enemies/Broker.prefab");
            var socket = SettingsPanelBuilder.FindChildByName(prefab.transform, EnemyWeaponDefinition.MainSocket);
            Assert.Less(Vector3.Angle(socket.forward, prefab.transform.forward), 3f);
        }

        // Measured against a still guard, 36 poses a side: right cuts parried 21 with this blade line, 12 with the full wrist tilt.
        [Test]
        public void Grunt_HoldsHisBladeHigherAndFurtherOut_SoRightCutsMeetAGuard()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ronin7/Prefabs/Roguelike/Enemies/Program_Operative_Grunt.prefab");
            var socket = SettingsPanelBuilder.FindChildByName(prefab.transform, EnemyWeaponDefinition.MainSocket);
            // Judged in the body frame at rest: his arms hung 75 degrees lower than modelled then, lower still since B6-6.
            Quaternion rest = Quaternion.AngleAxis(-Roguelike.EnemyArmRestTests.Down(prefab), Vector3.forward) * socket.parent.localRotation;
            Vector3 measured = Quaternion.AngleAxis(-75f, Vector3.forward) * Quaternion.Euler(14f, 6f, 0f) * Vector3.forward;
            Assert.Less(Vector3.Angle(rest * socket.localRotation * Vector3.forward, measured), 1f);
        }

        // The Broker shipped with an old hand once: his socket had moved, his saved vertices had not.
        [TestCaseSource(typeof(EnemyFistBuilder), nameof(EnemyFistBuilder.Bodies))]
        public void SavedFist_IsWhatTheBuilderMakes(string body)
        {
            var root = PrefabUtility.LoadPrefabContents("Assets/Ronin7/Prefabs/Roguelike/Enemies/" + body + ".prefab");
            try
            {
                var saved = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Visual_Skinned").sharedMesh.vertices;
                var socket = SettingsPanelBuilder.FindChildByName(root.transform, EnemyWeaponDefinition.MainSocket);
                Vector3 grip = socket.position, line = socket.forward;
                var mesh = EnemyFistBuilder.Build(root, body).mesh;
                var fresh = mesh.vertices;
                Object.DestroyImmediate(mesh);
                Assert.AreEqual(fresh.Length, saved.Length);
                Assert.Less(Enumerable.Range(0, saved.Length).Max(i => Vector3.Distance(saved[i], fresh[i])), 1e-4f);
                Assert.Less(Vector3.Distance(grip, socket.position) + Vector3.Distance(line, socket.forward), 1e-3f, "the weapon would move");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [TestCaseSource(typeof(EnemyFistBuilder), nameof(EnemyFistBuilder.Bodies))]
        public void ArmedBody_BothHandsCloseRoundTheHandle(string body)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ronin7/Prefabs/Roguelike/Enemies/" + body + ".prefab");
            var smr = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Visual_Skinned");
            var mesh = smr.sharedMesh;
            Assert.AreEqual(EnemyFistBuilder.Folder + "/" + body + "_Fist.asset", AssetDatabase.GetAssetPath(mesh));
            var verts = mesh.vertices;
            foreach (var name in new[] { EnemyWeaponDefinition.MainSocket, EnemyWeaponDefinition.OffSocket })
            {
                var socket = SettingsPanelBuilder.FindChildByName(prefab.transform, name);
                var bind = mesh.bindposes[System.Array.IndexOf(smr.bones, socket.parent)];
                var toSocket = Matrix4x4.TRS(socket.localPosition, socket.localRotation, Vector3.one / socket.parent.lossyScale.x).inverse * bind; // metres
                var sectors = new HashSet<int>();
                foreach (var v in verts)
                {
                    Vector3 p = toSocket.MultiplyPoint3x4(v);
                    if (Mathf.Abs(p.z) < 0.06f && new Vector2(p.x, p.y).magnitude < 0.07f) sectors.Add((int)((Mathf.Atan2(p.y, p.x) + Mathf.PI) / (Mathf.PI / 4f)) % 8);
                }
                Assert.GreaterOrEqual(sectors.Count, 6, name + ": the hand does not wrap the handle"); // of 8 directions round it
            }
        }

        // B6-4: at 35 mm the axe's haft burst through every fist.
        [Test]
        public void AxeHaft_FitsInTheClosedFist()
        {
            var filter = EnemyWeaponBuilder.Load("HeavyAxe").prefab.GetComponentInChildren<MeshFilter>(true);
            var root = filter.transform.root;
            var haft = filter.sharedMesh.vertices.Select(v => root.InverseTransformPoint(filter.transform.TransformPoint(v))).Where(p => Mathf.Abs(p.z) < 0.06f).ToList();
            Assert.Greater(haft.Count, 0);
            Assert.Less(haft.Max(p => new Vector2(p.x, p.y).magnitude), 0.026f);
        }

        // The two bosses with a baked sword: shoulder to BladeTip is their parry line (numbers from before the fists).
        [TestCase("Kerrax", 0.7314f, 0.8298f, 1.1012f)] [TestCase("Ronin-7_Edition_Clone", 0.5570f, 0.8815f, 0.9878f)]
        public void BakedSwordBoss_HoldsTheNewSword_WithItsTipWhereItWas(string body, float x, float y, float z)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ronin7/Prefabs/Roguelike/Enemies/" + body + ".prefab");
            var tip = SettingsPanelBuilder.FindChildByName(prefab.transform, EnemyWeaponDefinition.TipName);
            Assert.Less(Vector3.Distance(new Vector3(x, y, z), tip.position), 5e-3f); // B6-6 refitted the sockets: Kerrax moved 3 mm
            var parts = tip.parent.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh);
            var model = EnemyWeaponBuilder.Load("Sword").prefab.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh);
            CollectionAssert.AreEquivalent(model, parts);
        }
        // Tips are the parry and shot data: the models must follow them, never the other way round.
        [TestCase("Dagger", 0f, 0.34f)] [TestCase("TwinBlade", 0f, 0.52f)] [TestCase("Spear", 0f, 1.47f)] [TestCase("Baton", 0f, 0.52f)]
        [TestCase("Hammer", 0f, 0.9f)] [TestCase("Glaive", 0.04f, 1.42f)] [TestCase("Bomb", 0f, 0.08f)]
        public void WeaponModel_KeepsItsTip_AndIsCheapAndThickEnoughToSee(string weapon, float tipY, float tipZ)
        {
            var def = EnemyWeaponBuilder.Load(weapon);
            Assert.Less(Vector3.Distance(new Vector3(0f, tipY, tipZ), def.tip), 1e-5f);
            var filters = def.prefab.GetComponentsInChildren<MeshFilter>(true);
            Assert.AreEqual(2, filters.Length);
            Assert.LessOrEqual(filters.Sum(f => f.sharedMesh.triangles.Length / 3), 600);
            Assert.IsEmpty(def.prefab.GetComponentsInChildren<Collider>(true));

            var blade = EnemySwordVisual.FindBladeRenderer(def.prefab.transform);
            Assert.AreEqual("Universal Render Pipeline/Unlit", blade.sharedMaterial.shader.name, "the blade carries the attack tint");
            var steel = blade.GetComponent<MeshFilter>().sharedMesh;
            Assert.GreaterOrEqual(steel.bounds.size.x, 0.02f, "a thin blade vanishes from the player's view");
            if (weapon == "Bomb") Assert.IsTrue(steel.bounds.Contains(def.tip), "the lob starts inside the ball");
            else Assert.Less(steel.vertices.Min(v => Vector3.Distance(v, def.tip)), 0.002f, "the point is not at the tip");

            var handle = filters.First(f => f.name != "Blade");
            foreach (var r in new[] { blade, handle.GetComponent<Renderer>() }) Assert.Less(r.sharedMaterial.renderQueue, 2000, "before the room shell");
            var mesh = handle.sharedMesh;
            Assert.Less(mesh.bounds.min.z, -0.08f); // runs right through the fist
            var tris = mesh.triangles; var verts = mesh.vertices; bool through = false;
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
                if (Mathf.Min(a.z, b.z, c.z) > -0.05f || Mathf.Max(a.z, b.z, c.z) < 0.03f) continue;
                through = true;
                foreach (var v in new[] { a, b, c }) Assert.LessOrEqual(new Vector2(v.x, v.y).magnitude, 0.02f, "thicker than the closed fist");
            }
            Assert.IsTrue(through, "no handle inside the fist");
        }
    }
}
