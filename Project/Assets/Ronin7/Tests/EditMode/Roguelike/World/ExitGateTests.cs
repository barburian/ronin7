using NUnit.Framework;
using Ronin7.Core;
using Ronin7.World;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike.World
{
    /// <summary>P2-04 diegetic exit gates (<see cref="ArenaGeometryBuilder.BuildExitGates"/>).</summary>
    public class ExitGateTests
    {
        [TestCase(1, 5f)]
        [TestCase(2, 5f)]
        [TestCase(3, 5f)]
        [TestCase(3, 11f)]
        public void Gates_FitTheNorthWall_WithoutOverlap(int count, float half)
        {
            for (int i = 0; i < count; i++)
            {
                float x = ArenaGeometryBuilder.GateX(i, count, half);
                Assert.LessOrEqual(Mathf.Abs(x) + ArenaGeometryBuilder.GateWidth * 0.5f + 0.2f, half - 0.2f, $"gate {i} clips a side wall");
                if (i > 0)
                    Assert.Greater(x - ArenaGeometryBuilder.GateX(i - 1, count, half), ArenaGeometryBuilder.GateWidth + 0.4f, "arches overlap");
            }
        }

        [Test]
        public void GateIndexAt_InsideArch_PicksIt_ElsewhereNone()
        {
            const float half = 5f;
            float z = half - 0.5f; // a step in front of the north wall
            for (int i = 0; i < 3; i++)
                Assert.AreEqual(i, ArenaGeometryBuilder.GateIndexAt(new Vector2(ArenaGeometryBuilder.GateX(i, 3, half), z), 3, half));
            Assert.AreEqual(-1, ArenaGeometryBuilder.GateIndexAt(Vector2.zero, 3, half), "room centre picks nothing");
            Assert.AreEqual(-1, ArenaGeometryBuilder.GateIndexAt(new Vector2(ArenaGeometryBuilder.GateX(0, 3, half), half - 3f), 3, half), "too far from the wall");
            float between = (ArenaGeometryBuilder.GateX(0, 3, half) + ArenaGeometryBuilder.GateX(1, 3, half)) * 0.5f;
            Assert.AreEqual(-1, ArenaGeometryBuilder.GateIndexAt(new Vector2(between, z), 3, half), "between arches picks nothing");
        }

        private static void AssertLabelClearOfTheArch(TMPro.TextMeshPro label)
        {
            float beamTop = ArenaGeometryBuilder.GateHeight + 0.36f, bottom = label.transform.localPosition.y;
            Assert.LessOrEqual(label.textInfo.lineCount, 2, label.text);
            Assert.Greater(bottom + label.textBounds.min.y, beamTop, label.text + " sinks behind the beam");
            Assert.Less(bottom + label.textBounds.max.y, 4.2f, label.text + " runs into the roof");
            Assert.IsNotNull(label.transform.Find("Plate"), "dark plate behind the text");
        }

        [Test]
        public void RoomLabels_StandOnTheBeam_InTwoLines([Values] RoomKind kind)
        {
            var parent = new GameObject("Parent");
            try
            {
                var gates = ArenaGeometryBuilder.BuildExitGates(parent.transform, new[] { kind }, 8f, VrUiMaterials.SharedUnlit);
                var label = gates.GetComponentInChildren<TMPro.TextMeshPro>();
                label.ForceMeshUpdate();
                AssertLabelClearOfTheArch(label);
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [Test]
        public void SectorLabels_StayWithinTheirArchSpacing([Values] SectorId id)
        {
            var parent = new GameObject("Parent");
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            try
            {
                GameObject gates = ArenaGeometryBuilder.BuildExitGates(parent.transform, new[] { RoomKind.Combat, RoomKind.Combat }, 11f, material, new[] { id, id });
                float spacing = ArenaGeometryBuilder.GateX(1, 2, 11f) - ArenaGeometryBuilder.GateX(0, 2, 11f);
                foreach (var label in gates.GetComponentsInChildren<TMPro.TextMeshPro>())
                {
                    label.ForceMeshUpdate();
                    AssertLabelClearOfTheArch(label);
                    Assert.Greater(label.textBounds.size.x, 0.5f, "text was laid out");
                    Assert.Less(label.textBounds.size.x, spacing, label.text);
                }
            }
            finally
            {
                Object.DestroyImmediate(parent);
                Object.DestroyImmediate(material);
            }
        }

        [Test]
        public void GateWall_IsTheOneLookedAt_ElseTheNext_NeverOnTopOfThePlayer()
        {
            System.Func<int, bool> open = w => true;
            var dirs = new[] { Vector2.up, Vector2.right, Vector2.down, Vector2.left };
            for (int w = 0; w < 4; w++) Assert.AreEqual(w, ArenaGeometryBuilder.PickGateWall(Vector2.zero, dirs[w], 8f, open));
            var northEast = new Vector2(0.4f, 1f);
            Assert.AreEqual(1, ArenaGeometryBuilder.PickGateWall(Vector2.zero, northEast, 8f, w => w != 0), "blocked: the next wall in view");
            Assert.AreEqual(1, ArenaGeometryBuilder.PickGateWall(new Vector2(0f, 6f), northEast, 8f, open), "too close to north");
            Assert.AreEqual(0, ArenaGeometryBuilder.PickGateWall(Vector2.zero, Vector2.right, 8f, w => false), "nothing clear: north");
        }

        [Test]
        public void TurnedGates_StandOnTheirWall_AndPickThere([Values(0, 1, 2, 3)] int wall)
        {
            var parent = new GameObject("Parent");
            try
            {
                var root = ArenaGeometryBuilder.BuildExitGates(parent.transform, new[] { RoomKind.Combat, RoomKind.Shop, RoomKind.Elite }, 8f, null, null, wall);
                for (int i = 0; i < 3; i++)
                {
                    Vector3 stand = root.transform.GetChild(i).TransformPoint(new Vector3(0f, 0f, -0.5f)); // just in front of the arch
                    Assert.AreEqual(i, ArenaGeometryBuilder.GateIndexAt(new Vector2(stand.x, stand.z), 3, 8f, wall));
                }
                Assert.AreEqual(-1, ArenaGeometryBuilder.GateIndexAt(Vector2.zero, 3, 8f, wall));
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void GateWallClear_SeesAPillar_OnlyOnItsWall()
        {
            var arena = new GameObject("Arena");
            var pillar = new GameObject("Pillar");
            try
            {
                pillar.transform.position = new Vector3(8f, 1f, 0f); // east rim, middle
                pillar.AddComponent<BoxCollider>().size = new Vector3(1.2f, 4f, 1.2f);
                Physics.SyncTransforms();
                Assert.IsFalse(ArenaGeometryBuilder.GateWallClear(arena.transform, 1, 8f, 1));
                Assert.IsTrue(ArenaGeometryBuilder.GateWallClear(arena.transform, 1, 8f, 3));
            }
            finally
            {
                Object.DestroyImmediate(arena);
                Object.DestroyImmediate(pillar);
            }
        }

        [Test]
        public void Gate_HasAMistyDoorway_AndOnlyThePostsBlock()
        {
            var parent = new GameObject("Parent");
            try
            {
                var gate = ArenaGeometryBuilder.BuildExitGates(parent.transform, new[] { RoomKind.Shop }, 8f, null).transform.GetChild(0);
                Assert.AreEqual("Ronin7/GateSurface", gate.Find("Doorway").GetComponent<Renderer>().sharedMaterial.shader.name);
                foreach (var c in gate.GetComponentsInChildren<Collider>())
                    Assert.AreEqual(c.name.StartsWith("Post"), c.enabled, c.name);
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void Doorway_IsDimBeforeItCanFillTheView()
        {
            float pick = new Vector2(ArenaGeometryBuilder.GateWidth * 0.5f, ArenaGeometryBuilder.GateDepth).magnitude; // furthest picking spot
            Assert.LessOrEqual(ArenaGeometryBuilder.DoorwayGlow(pick), 0.1f + 1e-4f);
            Assert.Greater(ArenaGeometryBuilder.DoorwayGlow(5f), 1f);
        }

        [Test]
        public void SectorArch_LabelAndFrame_CarryTheSectorColour([Values] SectorId id)
        {
            var parent = new GameObject("Parent");
            try
            {
                var root = ArenaGeometryBuilder.BuildExitGates(parent.transform, new[] { RoomKind.Combat }, 11f, null, new[] { id });
                var label = root.GetComponentInChildren<TMPro.TextMeshPro>();
                Assert.AreEqual(SectorText.Name(id), label.text);
                Assert.AreEqual((Color32)SectorText.Color(id), (Color32)label.color);
                var block = new MaterialPropertyBlock();
                root.transform.GetChild(0).Find("Lintel").GetComponent<Renderer>().GetPropertyBlock(block);
                Color expected = SectorText.Color(id) * 0.6f, actual = block.GetColor("_BaseColor");
                Assert.Less(Vector4.Distance(expected, actual), 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void CheckpointPanel_NeverCoversAnArch([Values(1, 2, 3)] int count, [Values(5f, 11f)] float half)
        {
            const float panelHalf = 0.5f, distance = 1.3f; // the 1000 px panel at 0.001 scale
            float wall = half - 0.4f;
            var arches = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < count; i++) arches.Add(new Vector3(ArenaGeometryBuilder.GateX(i, count, half), 0f, wall));

            for (float x = -half + 1f; x <= half - 1f; x += 1f)
            for (float z = -half + 1f; z <= half - 2f; z += 1f)
            {
                var head = new Vector3(x, 1.6f, z);
                Vector3 dir = ArchSightline.ClearDirection(head, arches, Vector3.right, Mathf.Atan2(panelHalf, distance) * Mathf.Rad2Deg, Vector3.forward);
                Vector3 across = Vector3.Cross(Vector3.up, dir);
                for (float s = -panelHalf; s <= panelHalf; s += 0.05f)
                {
                    Vector3 ray = dir * distance + across * s; // eye through this column of the panel
                    if (ray.z <= 0f) continue; // looks away from the north wall
                    float hit = head.x + ray.x * (wall - head.z) / ray.z;
                    foreach (var arch in arches)
                        Assert.Greater(Mathf.Abs(hit - arch.x), ArchSightline.ArchHalfWidth, $"head {head} covers arch at {arch.x}");
                }
            }
        }

        [Test]
        public void ArchAimedPanel_IgnoresHeadTurns()
        {
            var head = new GameObject("head");
            var panel = new GameObject("panel");
            try
            {
                var follow = new Ronin7.Flow.LazyFollow(1.3f) { Aim = (from, fwd) => Vector3.right };
                follow.Snap(panel.transform, head.transform);
                Vector3 parked = panel.transform.position;
                head.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                follow.Tick(panel.transform, head.transform, 1f);
                follow.Tick(panel.transform, head.transform, 1f);
                Assert.AreEqual(1.3f, parked.x, 1e-3f);
                Assert.Less(Vector3.Distance(parked, panel.transform.position), 1e-3f);
            }
            finally
            {
                Object.DestroyImmediate(head);
                Object.DestroyImmediate(panel);
            }
        }

        [Test]
        public void BuildExitGates_OneArchPerChoice_WithKindLabel()
        {
            var parent = new GameObject("Arena");
            try
            {
                var root = ArenaGeometryBuilder.BuildExitGates(parent.transform, new[] { RoomKind.Elite, RoomKind.Shop }, 5f, null);
                Assert.AreEqual(2, root.transform.childCount);
                var label = root.transform.GetChild(0).GetComponentInChildren<TMPro.TextMeshPro>();
                Assert.IsNotNull(label);
                StringAssert.StartsWith("ELITE", label.text);
                StringAssert.Contains("rarer boons", label.text);
                Assert.AreEqual(RoomKindText.Color(RoomKind.Elite), label.color);
                foreach (var c in root.GetComponentsInChildren<Collider>())
                    Assert.IsTrue(c is BoxCollider, "primitive colliders only");
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }
    }
}
