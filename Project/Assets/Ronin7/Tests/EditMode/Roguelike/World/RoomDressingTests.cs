using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Ronin7.Core;
using Ronin7.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike.World
{
    /// <summary>N0-12: random props in every shell of every dressed biome: seeded, varied, and never in the way.</summary>
    public class RoomDressingTests
    {
        private static ArenaRoomLibrary Library => AssetDatabase.LoadAssetAtPath<ArenaRoomLibrary>("Assets/Ronin7/Data/Roguelike/ArenaRoomLibrary.asset");
        private static IEnumerable<string> Rooms => Library.biomes.Where(b => b.wallProps != null && b.wallProps.Length > 0).SelectMany(b => b.roomScenes);

        [TestCaseSource(nameof(Rooms))]
        public void PropsKeepClear(string room)
        {
            string path = EditorBuildSettings.scenes.First(s => s.path.EndsWith("/" + room + ".unity")).path;
            var biome = Library.biomes.First(b => b.roomScenes.Contains(room));
            float half = room.EndsWith("11m") ? 11f : 8f;
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            var arena = new GameObject("arena").transform;
            try
            {
                foreach (var g in scene.GetRootGameObjects()) foreach (var c in g.GetComponentsInChildren<Cover>()) if (!Cover.Active.Contains(c)) Cover.Active.Add(c);
                bool lowInShell = Cover.Active.Any(c => c.name.Contains("_Cover_"));
                bool[] shellGates = Gates(arena, half);
                var looks = new HashSet<string>();
                int total = 0, eyes = 0, low = 0, small = 0;
                for (uint seed = 1; seed <= 30; seed++)
                {
                    RunRng a = RunRng.ForNode(seed, 1), b = RunRng.ForNode(seed, 1);
                    var root = RoomDressing.Place(arena, biome, half, true, ref a);
                    string look = Look(root);
                    looks.Add(look);
                    Assert.IsEmpty(root.GetComponentsInChildren<MeshCollider>(true));
                    bool eye = false;
                    foreach (Transform p in root)
                    {
                        if (p.name.Contains("_Hang_")) { Assert.Greater(p.position.y, 4f, p.name); Assert.IsNull(p.GetComponentInChildren<Collider>()); continue; }
                        Vector3 at = p.position;
                        bool slanted = Mathf.Abs(at.x) + Mathf.Abs(at.z) > 1.35f * half && Mathf.Abs(p.eulerAngles.y % 90f - 45f) < 12f;
                        if (p.name.Contains("_Cover_")) { low++; Assert.IsFalse(lowInShell); Assert.AreEqual(8f, half); Assert.That(new Vector2(at.x, at.z).magnitude, Is.InRange(3.8f, 4.1f)); continue; }
                        if (p.name.Contains("_Small_"))
                        {
                            small++;
                            Assert.IsNull(p.GetComponentInChildren<Collider>(), p.name + ": nothing to trip over");
                            Assert.IsTrue(slanted || Mathf.Max(Mathf.Abs(at.x), Mathf.Abs(at.z)) >= half - 0.5f, $"{p.name} at {at}: small props lie at the foot of a wall");
                            continue;
                        }
                        total++;
                        eye |= p.name.Contains("_Eye_");
                        Assert.IsNotNull(p.GetComponent<Cover>(), p.name + ": enemies would walk through it");
                        // At a wall: past the line enemies' centres are clamped to, so the way round is always the open side.
                        Assert.IsTrue(slanted || Mathf.Max(Mathf.Abs(at.x), Mathf.Abs(at.z)) >= half - 0.5f, $"{p.name} at {at} yaw {p.eulerAngles.y:0}");
                    }
                    // Nobody is fenced in: from every corner a body gets out to the middle of the room.
                    var solid = root.GetComponentsInChildren<Cover>();
                    foreach (int cx in new[] { -1, 1 })
                        foreach (int cz in new[] { -1, 1 })
                        {
                            Vector3 corner = new Vector3(cx, 0f, cz) * (half - 1f);
                            int near = solid.Count(c => (c.transform.position - corner).magnitude < 1.9f);
                            Assert.LessOrEqual(near, 1, $"seed {seed}: {near} props around corner {cx},{cz}");
                        }
                    if (eye) eyes++;
                    Physics.SyncTransforms();
                    bool[] gates = Gates(arena, half);
                    Assert.LessOrEqual(Enumerable.Range(0, 4).Count(w => shellGates[w] && !gates[w]), 1, "seed " + seed + ": gates blocked " + Look(root));
                    Assert.AreEqual(shellGates[0], gates[0], $"seed {seed}: north is the fallback {Look(root)}");
                    Object.DestroyImmediate(root.gameObject);
                    var again = RoomDressing.Place(arena, biome, half, true, ref b);
                    Assert.AreEqual(look, Look(again), "same seed, same room");
                    Object.DestroyImmediate(again.gameObject);
                }
                Debug.Log($"[RoomDressing] {room}: {total / 30f:0.0} props a room, {small / 30f:0.0} small, {eyes} of 30 with a big one, {low} with low cover");
                Assert.AreEqual(30, looks.Count, "no two alike");
                Assert.Greater(total, 30 * 3, "bare");
                Assert.Greater(small, 30, "no small props");
                Assert.GreaterOrEqual(eyes, 25, "a big piece in practically every room");
            }
            finally
            {
                Object.DestroyImmediate(arena.gameObject);
                EditorSceneManager.CloseScene(scene, true);
                Cover.Active.RemoveAll(c => c == null);
            }
        }

        private static string Look(Transform root) => string.Join("|", root.Cast<Transform>().Select(p => p.name + p.position.ToString("F2") + p.eulerAngles.y.ToString("F0")));

        private static bool[] Gates(Transform arena, float half) =>
            Enumerable.Range(0, 4).Select(w => Enumerable.Range(1, 3).All(n => ArenaGeometryBuilder.GateWallClear(arena, n, half, w))).ToArray();
    }
}
