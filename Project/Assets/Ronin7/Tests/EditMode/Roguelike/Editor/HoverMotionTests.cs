using System.Reflection;
using NUnit.Framework;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P13-17: the drones' visual layer moves the hull for the picture and gives the game pose back exactly.</summary>
    public class HoverMotionTests
    {
        private GameObject go;

        [TearDown] public void TearDown() { if (go != null) Object.DestroyImmediate(go); }

        [Test]
        public void KicksBackWhenTheShotLeaves_AndRestoreGivesBackTheMuzzle()
        {
            go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ronin7/Prefabs/Roguelike/Enemies/Hunter_Drone.prefab"));
            go.transform.rotation = Quaternion.Euler(0f, 70f, 0f);
            var enemy = go.GetComponent<Enemy>();
            enemy.Configure(AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/Ronin7/Data/Roguelike/Enemies/RL_HunterDrone.asset"));
            var motion = go.GetComponent<HoverMotion>();
            motion.Bind();
            Transform hull = NpcWalkAnimator.FindDeep(go.transform, NpcWalkAnimator.RootBoneName), centre = NpcWalkAnimator.FindDeep(go.transform, NpcWalkAnimator.BodyBoneName);
            Vector3 at = hull.localPosition, middle = centre.position;
            Quaternion turn = hull.localRotation;
            FieldInfo state = typeof(MeleeAttacker).GetField("state", BindingFlags.Instance | BindingFlags.NonPublic);
            float back = 0f;
            foreach (string phase in new[] { "Active", "Recover" })
            {
                state.SetValue(enemy, System.Enum.Parse(state.FieldType, phase));
                for (int i = 0; i < 36; i++)
                {
                    motion.Tick(1f / 72f);
                    if (phase == "Recover") back = Mathf.Max(back, Vector3.Dot(middle - centre.position, go.transform.forward));
                    motion.Restore();
                    Assert.AreEqual(at, hull.localPosition);
                    Assert.AreEqual(turn, hull.localRotation);
                }
            }
            Assert.That(back, Is.InRange(0.08f, 0.3f));
        }

        [Test]
        public void HunterDrone_MuzzleIsStraightAhead()
        {
            var body = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ronin7/Prefabs/Roguelike/Enemies/Hunter_Drone.prefab").transform;
            Vector3 muzzle = NpcWalkAnimator.FindDeep(body, EnemyWeaponDefinition.MainSocket).position - body.position;
            Assert.AreEqual(0f, muzzle.x, 0.05f);
            Assert.Greater(muzzle.z, 0.7f);
        }

        [TestCase("Hunter_Drone")] [TestCase("Dominion_Scan-Drone")]
        public void Drone_CarriesTheLayer(string body) =>
            Assert.NotNull(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ronin7/Prefabs/Roguelike/Enemies/" + body + ".prefab").GetComponent<HoverMotion>());
    }
}
