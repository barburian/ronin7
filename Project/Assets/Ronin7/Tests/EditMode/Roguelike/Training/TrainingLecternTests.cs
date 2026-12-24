using NUnit.Framework;
using Ronin7.Flow;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike.Training
{
    /// <summary>B6-11: the Training sign shows its front to the player from every side.</summary>
    public class TrainingLecternTests
    {
        private static readonly Vector3 Sign = new Vector3(0f, 0f, 0.2f);

        [TestCase(0f, 2f, TestName = "LecternFacesPlayer_AtTheStart")]
        [TestCase(0.3f, -1.6f, TestName = "LecternFacesPlayer_FromTheOtherSide")]
        [TestCase(-1.7f, 0.2f, TestName = "LecternFacesPlayer_FromTheSide")]
        public void Facing_ShowsTheFront_Upright(float x, float z)
        {
            var head = new Vector3(x, 1.6f, z);
            Assert.IsTrue(TrainingLectern.Facing(head, Sign, out var rot));
            // world UI reads the right way round when its forward points away from the reader
            Vector3 away = Vector3.ProjectOnPlane(Sign - head, Vector3.up).normalized;
            Assert.Less(Vector3.Angle(rot * Vector3.forward, away), 0.1f);
            Assert.Less(Vector3.Angle(rot * Vector3.up, Vector3.up), 0.1f);
        }

        [Test]
        public void Facing_IsOff_WhileStandingInTheStand()
        {
            Assert.IsFalse(TrainingLectern.Facing(new Vector3(0.1f, 1.6f, 0.4f), Sign, out _));
            Assert.IsFalse(TrainingLectern.Facing(new Vector3(0f, 1.6f, 0.2f), Sign, out _));
        }
    }
}
