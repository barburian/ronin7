using NUnit.Framework;
using Ronin7.Core;

namespace Ronin7.Tests.EditMode
{
    public class PassiveProcLogicTests
    {
        [Test] public void SameIdWithinGap_IsLimited()
        {
            var l = new PassiveProcLogic();
            Assert.IsTrue(l.TryProc(AbilityId.Riposte, 1f));
            Assert.IsFalse(l.TryProc(AbilityId.Riposte, 1f + PassiveProcLogic.MinGap * 0.5f));
            Assert.IsTrue(l.TryProc(AbilityId.Riposte, 1f + PassiveProcLogic.MinGap));
        }
        [Test] public void OtherIds_AreIndependent_AndClockResetIsAllowed()
        {
            var l = new PassiveProcLogic();
            Assert.IsTrue(l.TryProc(AbilityId.Riposte, 5f));
            Assert.IsTrue(l.TryProc(AbilityId.Zanshin, 5f));
            Assert.IsTrue(l.TryProc(AbilityId.Riposte, 0.1f)); // time went backwards (new play session)
            Assert.IsFalse(l.TryProc(null, 1f));
        }
        [Test] public void Envelope_FallsFromOneToZero()
        {
            Assert.AreEqual(1f, PassiveProcLogic.Envelope(0f), 1e-5f);
            Assert.AreEqual(0.5f, PassiveProcLogic.Envelope(PassiveProcLogic.PulseSeconds * 0.5f), 1e-5f);
            Assert.AreEqual(0f, PassiveProcLogic.Envelope(PassiveProcLogic.PulseSeconds), 1e-5f);
            Assert.AreEqual(0f, PassiveProcLogic.Envelope(-1f));
        }
        [Test] public void Chimes_SkipsPassivesThatAlreadyHaveACue()
        {
            Assert.IsFalse(PassiveProcLogic.Chimes(AbilityId.Mirror));
            Assert.IsFalse(PassiveProcLogic.Chimes(AbilityId.WeakpointSight));
            Assert.IsTrue(PassiveProcLogic.Chimes(AbilityId.QuickDraw));
        }
    }
}
