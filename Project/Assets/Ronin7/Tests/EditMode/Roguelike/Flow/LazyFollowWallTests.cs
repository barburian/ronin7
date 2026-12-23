using System.Collections.Generic;
using NUnit.Framework;
using Ronin7.Flow;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>Menu panels must not open inside or behind a wall (world UI is depth-tested).</summary>
    public class LazyFollowWallTests
    {
        // Far from anything in whatever scene the editor has open.
        static readonly Vector3 Origin = new Vector3(500f, 100f, 500f);
        readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        GameObject Cube(Vector3 pos, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.position = pos; go.transform.localScale = size;
            created.Add(go);
            return go;
        }

        Transform Head()
        {
            var go = new GameObject("Head");
            go.transform.position = Origin;
            created.Add(go);
            return go.transform;
        }

        Transform Panel()
        {
            var go = new GameObject("Panel");
            created.Add(go);
            return go.transform;
        }

        [Test]
        public void Snap_WallAhead_PanelStaysInFront()
        {
            Cube(Origin + new Vector3(0f, 0f, 1.0f), new Vector3(4f, 4f, 0.2f)); // near face at 0.9 m
            Physics.SyncTransforms();
            var panel = Panel();
            new LazyFollow(1.3f).Snap(panel, Head());
            float z = panel.position.z - Origin.z;
            Assert.Less(z, 0.9f, "in front of the wall face");
            Assert.GreaterOrEqual(z, 0.6f - 1e-4f, "never closer than the minimum");
        }

        [Test]
        public void OpenedMidDuck_IsLevel_AndComesUpWhenThePlayerStands()
        {
            var head = Head();
            var panel = Panel();
            var follow = new LazyFollow(1.3f);
            head.position -= Vector3.up * 0.15f;
            follow.Snap(panel, head);
            Assert.AreEqual(0f, panel.forward.y, 1e-4f, "upright");
            head.position = Origin;
            follow.Tick(panel, head, 0f);
            follow.Tick(panel, head, LazyFollow.Duration);
            Assert.AreEqual(Origin.y - LazyFollow.HeightDrop, panel.position.y, 1e-3f);
        }

        [Test]
        public void Snap_NoWall_UsesFullDistance()
        {
            var panel = Panel();
            new LazyFollow(1.3f).Snap(panel, Head());
            Assert.AreEqual(1.3f, panel.position.z - Origin.z, 1e-3f);
        }

        [Test]
        public void ClearDistance_IgnoresRigidbodiesAndThePlayerRig()
        {
            var held = Cube(Origin + new Vector3(0f, 0f, 0.4f), Vector3.one * 0.2f);
            held.AddComponent<Rigidbody>().isKinematic = true;
            var head = Head();
            var hand = Cube(Origin + new Vector3(0f, 0f, 0.7f), Vector3.one * 0.2f);
            hand.transform.SetParent(head, true);
            Physics.SyncTransforms();
            Assert.AreEqual(1.3f, LazyFollow.ClearDistance(Origin, Vector3.forward, 1.3f, head), 1e-4f);
        }

        [Test]
        public void Tick_AfterWallClamp_DoesNotKeepRecentering()
        {
            Cube(Origin + new Vector3(0f, 0f, 1.0f), new Vector3(4f, 4f, 0.2f));
            Physics.SyncTransforms();
            var panel = Panel(); var head = Head();
            var follow = new LazyFollow(1.3f);
            follow.Snap(panel, head);
            Vector3 placed = panel.position;
            for (int i = 0; i < 10; i++) follow.Tick(panel, head, 0.1f);
            Assert.AreEqual(placed, panel.position, "a wall-clamped panel is not 'drifted'");
        }
    }
}
