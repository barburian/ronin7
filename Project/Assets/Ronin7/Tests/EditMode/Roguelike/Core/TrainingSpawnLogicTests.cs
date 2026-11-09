using NUnit.Framework;
using Ronin7.Core;

namespace Ronin7.Tests.EditMode.Roguelike.Core
{
    public class TrainingSpawnLogicTests
    {
        [Test]
        public void Rejects_WhileAlive_OrEmpty()
        {
            var rng = new RunRng(1);
            Assert.AreEqual(TrainingSpawnLogic.Rejected, TrainingSpawnLogic.Next(5, ref rng, -1, true));
            Assert.AreEqual(TrainingSpawnLogic.Rejected, TrainingSpawnLogic.Next(0, ref rng, -1, false));
        }

        [Test]
        public void NeverRepeats_AndCoversAll()
        {
            var rng = new RunRng(7);
            int last = -1;
            var seen = new bool[6];
            for (int n = 0; n < 2000; n++)
            {
                int i = TrainingSpawnLogic.Next(6, ref rng, last, false);
                Assert.That(i, Is.InRange(0, 5));
                Assert.AreNotEqual(last, i);
                seen[i] = true;
                last = i;
            }
            CollectionAssert.DoesNotContain(seen, false);
        }

        [Test]
        public void SingleEntry_AlwaysZero()
        {
            var rng = new RunRng(3);
            Assert.AreEqual(0, TrainingSpawnLogic.Next(1, ref rng, 0, false));
        }
    }
}
