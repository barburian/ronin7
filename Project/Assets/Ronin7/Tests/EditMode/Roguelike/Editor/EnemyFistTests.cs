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
    }
}
