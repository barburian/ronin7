using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Editor.Art;
using Ronin7.World;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Art
{
    /// <summary>The low cover standing in the shipped rooms: never against a wall, a gate, a hazard or the player's arrival spot.</summary>
    public class RoomCoverTests
    {
        private static IEnumerable<string> Patched => RoomShellBuilder.CoverSpots.Select(s => s.kit).Distinct()
            .SelectMany(k => Enumerable.Range(1, RoomShellBuilder.Layouts(k)).Where(l => RoomShellBuilder.CoverFor(k, l).Length > 0).Select(l => RoomShellBuilder.ScenePath(k, l, 8)));

        [Test] public void OnlyThePlannedRoomsHaveCover()
        {
            var with = Directory.GetFiles("Assets/Ronin7/Scenes", "*.unity", SearchOption.AllDirectories)
                .Where(f => File.ReadAllText(f).Contains("_Cover_")).Select(f => f.Replace('\\', '/'));
            CollectionAssert.AreEquivalent(Patched, with);
            Assert.IsFalse(Patched.Any(p => p.Contains("11m")), "bosses and Training stay open");
            Assert.AreEqual(9, RoomShellBuilder.CoverSpots.Select(s => s.kit).Distinct().Count(), "every biome has one");
        }

        [TestCaseSource(nameof(Patched))]
        public void CoverIsClearOfEverything(string path)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Collider>(true)).ToArray();
                Assert.IsEmpty(all.OfType<MeshCollider>());
                var covers = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Cover>(true)).Where(c => c.name.Contains("_Cover_")).ToArray(); // not the silo's corner keep-outs
                Assert.AreEqual(RoomShellBuilder.CoverSpots.Select(s => s.kit).Distinct().Sum(k => Enumerable.Range(1, RoomShellBuilder.Layouts(k)).Where(l => RoomShellBuilder.ScenePath(k, l, 8) == path).Sum(l => RoomShellBuilder.CoverFor(k, l).Length)), covers.Length);
                var mine = all.Where(c => c.GetComponentInParent<Cover>() != null).ToArray();
                Physics.SyncTransforms();

                foreach (var cover in covers)
                {
                    Vector3 at = cover.transform.position;
                    var boxes = cover.GetComponents<BoxCollider>();
                    Assert.That(boxes.Max(b => b.bounds.max.y), Is.InRange(1f, 1.2f), "low enough to look and strike over");
                    foreach (var b in boxes)
                        for (int k = 0; k < 4; k++)
                        {
                            var corner = b.center + Vector3.Scale(b.size / 2, new Vector3((k & 1) * 2 - 1, 0, (k & 2) - 1));
                            Assert.LessOrEqual(new Vector2(corner.x, corner.z).magnitude, cover.Radius + 0.01f, "enemies would clip a corner");
                        }

                    Assert.Greater(Flat(at, Vector3.zero) - cover.Radius, 2f, "arrival spot");
                    foreach (var c in all.Except(mine))
                        if (c.bounds.max.y > 0.05f && c.bounds.min.y < 2f) // not the floor, not the roof
                            foreach (var b in boxes) Assert.GreaterOrEqual(Gap(b.bounds, c.bounds), 1.5f, $"{cover.name} to {c.name}");

                    // Hazards, spot jitter (+-0.5 m) included. Vents and braziers are held against every room: they can only be stricter.
                    const float Jitter = 0.71f;
                    foreach (float x in new[] { -1f, 1f })
                    {
                        foreach (float z in new[] { -1f, 1f }) Assert.Greater(Flat(at, new Vector3(3.6f * x, 0, 3.6f * z)), 1f + Jitter + cover.Radius, "vent");
                        Assert.Greater(Flat(at, new Vector3(4.4f * x, 0, -4.4f * x)), 1.5f + Jitter + cover.Radius, "brazier");
                        if (path.Contains("Ninefold"))
                            foreach (float z in new[] { -1f, 1f }) Assert.Greater(Flat(at, new Vector3(4f * x, 0, 4f * z)), 1.5f + Jitter + cover.Radius, "crystal");
                        if (path.Contains("Garden")) Assert.Greater(Flat(at, new Vector3(4f * x, 0, 4f)), 1.2f + cover.Radius, "pollen");
                    }
                    if (path.Contains("Garden")) Assert.Greater(Flat(at, new Vector3(0, 0, -4f)), 1.2f + cover.Radius, "pollen");
                }

                bool[] Gates()
                {
                    Physics.SyncTransforms();
                    return (from wall in Enumerable.Range(0, 4) from n in Enumerable.Range(1, 3)
                            select ArenaGeometryBuilder.GateWallClear(scene.GetRootGameObjects()[0].transform, n, 8f, wall)).ToArray();
                }
                var gates = Gates();
                foreach (var c in mine) c.enabled = false;
                CollectionAssert.AreEqual(Gates(), gates, "cover blocks an exit wall");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        private static float Gap(Bounds a, Bounds b) => new Vector2(
            Mathf.Max(0, Mathf.Max(a.min.x - b.max.x, b.min.x - a.max.x)), Mathf.Max(0, Mathf.Max(a.min.z - b.max.z, b.min.z - a.max.z))).magnitude;
    }
}
