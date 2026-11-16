using NUnit.Framework;
using Ronin7.Player;

namespace Ronin7.Tests.EditMode
{
    public class SkillCooldownTests
    {
        [Test]
        public void Fresh_IsReady()
        {
            var c = new SkillCooldown();
            Assert.IsTrue(c.IsReady(0f));
            Assert.AreEqual(0f, c.ReadyIn(0f));
        }

        [Test]
        public void Started_NotReadyAndCountsDown()
        {
            var c = new SkillCooldown();
            c.Start(10f, 5f);
            Assert.IsFalse(c.IsReady(12f));
            Assert.AreEqual(3f, c.ReadyIn(12f), 1e-6f);
        }

        [Test]
        public void Started_ReadyAfterSecondsOrReset()
        {
            var c = new SkillCooldown();
            c.Start(10f, 5f);
            Assert.IsTrue(c.IsReady(15f));
            Assert.AreEqual(0f, c.ReadyIn(20f));
            c.Start(20f, 5f);
            c.Reset();
            Assert.IsTrue(c.IsReady(20f));
        }
    }
}
