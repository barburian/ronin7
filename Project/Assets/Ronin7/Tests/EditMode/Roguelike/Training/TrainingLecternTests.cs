using NUnit.Framework;
using Ronin7.Flow;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike.Training
{
    /// <summary>User, 0.19.1: the stand stood in the middle of the room. It is a screen at the edge now, in the 8 m tutorial and the 11 m training room.</summary>
    public class TrainingLecternTests
    {
        [TestCase(8f)]
        [TestCase(11f)]
        public void Screen_HangsInTheCorner_FacingTheMiddle(float halfExtent)
        {
            var go = new GameObject("Screen");
            try
            {
                var screen = go.AddComponent<TrainingLectern>();
                screen.Place(halfExtent);
                Vector3 at = go.transform.position;
                Assert.Greater(new Vector2(at.x, at.z).magnitude, halfExtent);
                float halfWidth = 900f * 0.0025f * 1.5f * 0.5f * Mathf.Sqrt(0.5f) * go.transform.localScale.x; // at the largest UI size
                Assert.Less(at.x + halfWidth, halfExtent - 0.5f);
                Assert.Greater(at.z - halfWidth, 3.3f); // beside the wall sign, not over it
                // world UI reads the right way round when its forward points away from the reader
                Assert.Less(Vector3.Angle(go.transform.forward, at), 0.1f);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
