using NUnit.Framework;
using Ronin7.Player;

namespace Ronin7.Tests.EditMode
{
    public class HapticsPriorityTests
    {
        [Test]
        public void WeakPulse_WaitsForAStrongerOneToEnd()
        {
            Assert.IsFalse(Haptics.ShouldSend(0.35f, 10.00f, 1.0f, 10.2f), "impact tick during a posture break");
            Assert.IsTrue(Haptics.ShouldSend(0.35f, 10.21f, 1.0f, 10.2f), "the break has ended");
            Assert.IsFalse(Haptics.ShouldSend(0.8f, 5f, 1.0f, 5.15f), "deflect during a blade clash");
        }

        [Test]
        public void EqualOrStrongerPulse_AlwaysGoesThrough()
        {
            Assert.IsTrue(Haptics.ShouldSend(1.0f, 5f, 0.35f, 5.05f));
            Assert.IsTrue(Haptics.ShouldSend(0.35f, 5f, 0.35f, 5.05f), "repeated hits keep ticking");
            Assert.IsTrue(Haptics.ShouldSend(0.1f, 0f, 0f, 0f), "nothing playing");
        }
    }
}
