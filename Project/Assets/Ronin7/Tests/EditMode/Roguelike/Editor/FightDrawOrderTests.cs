using NUnit.Framework;
using Ronin7.Editor;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests
{
    public class FightDrawOrderTests
    {
        [Test]
        public void EveryFightMaterial_KeepsItsQueue_SoAFullFightStaysUnderTheQuestLimit()
        {
            int n = 0;
            foreach (var q in FightDrawOrder.Queues())
            {
                n++;
                var m = AssetDatabase.LoadAssetAtPath<Material>(q.Key);
                Assert.IsNotNull(m, q.Key);
                Assert.AreEqual(q.Value, m.renderQueue, q.Key + ": run Tools/Space Samurai/Perf/Apply Fight Draw Order");
            }
            Assert.GreaterOrEqual(n, 37, "8 floors, 6 weapon models, 19 hazards, 4 effects");
        }
    }
}
