using System.Reflection;
using NUnit.Framework;
using Ronin7.Enemies;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike.Editor
{
    /// <summary>N0-3: the Hunter Drone's shot is seen growing at its nose, and leaves from there.</summary>
    public class DroneShotTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameObject go;

        [TearDown] public void TearDown() => Object.DestroyImmediate(go);

        private static object Call(RangedEnemy e, System.Type owner, string name) => owner.GetMethod(name, Private).Invoke(e, null);

        private Renderer Charge(RangedEnemy e, string state)
        {
            var f = typeof(MeleeAttacker).GetField("state", Private);
            f.SetValue(e, System.Enum.Parse(f.FieldType, state));
            typeof(MeleeAttacker).GetField("telegraph", Private).SetValue(e, 1f);
            Call(e, typeof(RangedEnemy), "TickMarkers");
            return (Renderer)typeof(RangedEnemy).GetField("charge", Private).GetValue(e);
        }

        [Test]
        public void TheShotGrowsAtTheNose_AndIsGoneAfterwards()
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true; // the drone has no blade tip
            go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ronin7/Prefabs/Roguelike/Enemies/Hunter_Drone.prefab"));
            var e = go.GetComponent<RangedEnemy>();
            var entry = System.Array.Find(AssetDatabase.LoadAssetAtPath<Ronin7.World.EnemySpawnTable>("Assets/Ronin7/Data/Roguelike/EnemySpawnTable.asset").trash, x => x.prefab.name == "Hunter_Drone");
            e.Equip(entry.mainHand, entry.offHand); // as the arena spawns it: 0.19.0 to 0.19.2 it swiped with these from afar and never fired
            Call(e, typeof(RangedEnemy), "Awake");

            Assert.IsTrue(e.NextStrike().Ranged);
            var ball = Charge(e, "Windup");
            Assert.IsTrue(ball.enabled);
            float early = ball.transform.lossyScale.x;
            Vector3 muzzle = (Vector3)typeof(RangedEnemy).GetProperty("Muzzle", Private).GetValue(e);
            Assert.Greater(go.transform.InverseTransformPoint(muzzle).z * go.transform.lossyScale.z, 0.95f, "in front of the hull");

            Assert.Greater(Charge(e, "Active").transform.lossyScale.x, early);
            Assert.AreEqual(e.NextStrike().boltRadius * 2f, ball.transform.lossyScale.x, 1e-3f, "full size when it leaves");
            Assert.IsFalse(Charge(e, "Recover").enabled);
        }
    }
}
