using System;
using System.Collections.Generic;
using System.Linq;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEditor;
using UnityEngine;

namespace Ronin7.EditorTools
{
    /// <summary>
    /// Closes both hands of every armed body round the weapon handle. The rigs have no finger bones, so the pose is baked into a
    /// copy of the body mesh (<c>Folder/Body_Fist.asset</c>; the original stays untouched) and the hand sockets move onto the handle axis.
    /// Idempotent: the original mesh and socket poses are remembered in the copy's .meta, and every run starts from them.
    /// </summary>
    public static class EnemyFistBuilder
    {
        internal const string Folder = "Assets/Ronin7/Art/Generated/Characters3D/Enemies/Fists";
        private const string EnemyFolder = "Assets/Ronin7/Prefabs/Roguelike/Enemies/";
        // Not listed: claws and sculpted weapons, and Voll (its big hands already grip the banner).
        internal static readonly string[] Bodies =
        {
            "Program_Operative_Grunt", "Samurai-4", "Vane", "Ash-World_Scavenger", "Dominion_Trooper", "Iron_Dojo_Warden-Cadre", "Stance_Monk",
            "Bone_Caller", "Sapper", "Collector", "Diver", "Glass_Knight", "Rust_Jackal", "Slag_Hauler", "Chain_Marshal", "Maelgorn_Boss",
            "Kaelen", "Aldric", "Sever", "Broker", "Kerrax", "Ronin-7_Edition_Clone",
        };
        private const float HandleRadius = 0.018f, WristTilt = 25f, Deep = 0.033f; // m, degrees, m

        /// <summary>Big right hands whose thumb cannot reach a handle at the finger roots: it goes <see cref="Deep"/> into the palm, and the hand,
        /// not the socket, moves to it. <c>at</c> = middle of the real grip in the socket frame (m), <c>lean</c> = its turn about X (degrees).</summary>
        private static readonly Dictionary<string, (Vector3 at, float lean)> Tight = new Dictionary<string, (Vector3, float)>
        {
            ["Stance_Monk"] = default,
            ["Broker"] = (new Vector3(0f, 0.012f, -0.01f), 10f), // half way to the blaster's pistol grip, behind and below his socket: his baton is in the same hand
        };

        /// <summary>Thumbs that miss the shared goal across the fingers: too short for it (Kerrax) or longer than a thin handle is wide (Edition).
        /// <c>at</c> = where the thumb aims, from the handle axis at the thumb's root (m, hand frame), <c>bend</c> = how far its tip half curls round the handle (degrees).</summary>
        internal static readonly Dictionary<string, (Vector3 at, float bend)> Thumbs = new Dictionary<string, (Vector3, float)>
        {
            ["Kerrax"] = (new Vector3(-0.01f, 0.012f, -0.03f), 30f),
            ["Ronin-7_Edition_Clone"] = (new Vector3(0f, -0.027f, -0.008f), 75f),
        };

        [Serializable] internal class Source { public string mesh; public Vector3 mainPos, offPos; public Quaternion mainRot, offRot; }

        [MenuItem("Tools/Space Samurai/Roguelike/Close Enemy Fists (additive)")]
        public static void ApplyAll() { foreach (var b in Bodies) Apply(b); AssetDatabase.SaveAssets(); }

        internal static void Apply(string body)
        {
            string prefab = EnemyFolder + body + ".prefab", path = Folder + "/" + body + "_Fist.asset";
            var root = PrefabUtility.LoadPrefabContents(prefab);
            try
            {
                var (mesh, src, smr) = Build(root, body);
                EditorUtil.EnsureFolder(Folder);
                var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (saved == null) { AssetDatabase.CreateAsset(mesh, path); saved = mesh; }
                else // not CopySerialized: on a loaded mesh it only updates the bounds, the vertices stay old
                {
                    saved.vertices = mesh.vertices; saved.normals = mesh.normals; saved.bounds = mesh.bounds; saved.bindposes = mesh.bindposes; saved.boneWeights = mesh.boneWeights;
                    EditorUtility.SetDirty(saved);
                    UnityEngine.Object.DestroyImmediate(mesh);
                }
                AssetDatabase.SaveAssetIfDirty(saved);
                var importer = AssetImporter.GetAtPath(path);
                string json = JsonUtility.ToJson(src);
                if (importer.userData != json) { importer.userData = json; importer.SaveAndReimport(); saved = AssetDatabase.LoadAssetAtPath<Mesh>(path); }
                smr.sharedMesh = saved;
                PrefabUtility.SaveAsPrefabAsset(root, prefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>Closes the fists of a loaded prefab into a new mesh; nothing is saved.</summary>
        /// <summary>Puts a closed body's sockets back where the open hand had them: only from there may it be closed again.</summary>
        internal static void Open(GameObject root, string body)
        {
            var smr = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "Visual_Skinned");
            string path = Folder + "/" + body + "_Fist.asset";
            if (smr == null || AssetDatabase.GetAssetPath(smr.sharedMesh) != path) return;
            var src = JsonUtility.FromJson<Source>(AssetImporter.GetAtPath(path).userData);
            SettingsPanelBuilder.FindChildByName(root.transform, EnemyWeaponDefinition.MainSocket).SetLocalPositionAndRotation(src.mainPos, src.mainRot);
            SettingsPanelBuilder.FindChildByName(root.transform, EnemyWeaponDefinition.OffSocket).SetLocalPositionAndRotation(src.offPos, src.offRot);
        }

        internal static (Mesh mesh, Source src, SkinnedMeshRenderer smr) Build(GameObject root, string body)
        {
            string path = Folder + "/" + body + "_Fist.asset";
            var smr = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Visual_Skinned");
            var main = SettingsPanelBuilder.FindChildByName(root.transform, EnemyWeaponDefinition.MainSocket);
            var off = SettingsPanelBuilder.FindChildByName(root.transform, EnemyWeaponDefinition.OffSocket);
            string current = AssetDatabase.GetAssetPath(smr.sharedMesh);
            var src = current == path ? JsonUtility.FromJson<Source>(AssetImporter.GetAtPath(path).userData)
                : new Source { mesh = current, mainPos = main.localPosition, mainRot = main.localRotation, offPos = off.localPosition, offRot = off.localRotation };
            main.localPosition = src.mainPos; main.localRotation = src.mainRot; off.localPosition = src.offPos; off.localRotation = src.offRot;

            var original = AssetDatabase.LoadAssetAtPath<Mesh>(src.mesh);
            var mesh = UnityEngine.Object.Instantiate(original);
            mesh.name = body + "_Fist";
            var sword = SettingsPanelBuilder.FindChildByName(main.parent, "Sword"); // Kerrax and the Edition: baked, not equipped at spawn
            // Level handle: the Broker's barrel is square to it and would aim at the floor; a baked sword's tip is that boss's parry line.
            float drop = body == "Broker" || sword != null ? 0f : WristTilt;
            bool grunt = body == "Program_Operative_Grunt"; // at the full tilt his blade passes under a guard on right-side cuts
            // That line was measured with his arms rolled down 75 degrees; they hang lower now, the blade must not turn with them.
            var (roll, elbow) = grunt ? EnemyPrefabBaker.HungByEye[body] : default;
            Quaternion lower = Quaternion.AngleAxis(roll - elbow - NpcWalkAnimator.DefaultArmsDownDegrees, Vector3.forward);
            if (grunt) main.localRotation = lower * Quaternion.Euler(0f, 6f, 0f) * Quaternion.Inverse(lower) * main.localRotation;
            var thumb = Thumbs.TryGetValue(body, out var set) ? set : ((Vector3, float)?)null;
            Close(mesh, smr, main, true, grunt ? 14f : drop, Tight.TryGetValue(body, out var grip) ? grip : ((Vector3, float)?)null, grunt ? lower * Vector3.up : (Vector3?)null, thumb);
            Close(mesh, smr, off, false, drop, thumb: thumb);
            SmoothNormals(mesh, original);
            if (sword != null) HoldKatana(sword, main, src);
            return (mesh, src, smr);
        }

        /// <summary>Seats a baked sword in the closed fist and swaps its cubes for the EW_Sword model. The point stays where the open hand had it: shoulder to BladeTip is that boss's parry line.</summary>
        private static void HoldKatana(Transform sword, Transform socket, Source open)
        {
            var holder = sword.Find("Blade");
            float length = holder.Find(EnemyWeaponDefinition.TipName).localPosition.z;
            Vector3 tip = open.mainPos + open.mainRot * Vector3.forward * length, line = (tip - socket.localPosition).normalized;
            sword.SetLocalPositionAndRotation(tip - line * length, Quaternion.FromToRotation(socket.localRotation * Vector3.forward, line) * socket.localRotation);
            foreach (var old in holder.GetComponentsInChildren<MeshRenderer>(true)) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var kit = EnemyWeaponBuilder.Load("Sword");
            float scale = length / kit.tip.z;
            foreach (var part in kit.prefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                var copy = UnityEngine.Object.Instantiate(part.gameObject, holder).transform;
                copy.name = part.name;
                copy.localPosition = part.transform.localPosition * scale;
                copy.localScale = part.transform.localScale * scale;
            }
        }

        /// <summary>The body mesh a fist copy was made from (the mesh itself when it is not a copy).</summary>
        internal static Mesh Original(Mesh mesh)
        {
            string path = AssetDatabase.GetAssetPath(mesh);
            return path.StartsWith(Folder + "/") ? AssetDatabase.LoadAssetAtPath<Mesh>(JsonUtility.FromJson<Source>(AssetImporter.GetAtPath(path).userData).mesh) : mesh;
        }

        /// <summary>One hand, worked in its forearm bone's space.</summary>
        private static void Close(Mesh mesh, SkinnedMeshRenderer smr, Transform socket, bool right, float drop, (Vector3 at, float lean)? grip = null, Vector3? upward = null, (Vector3 at, float bend)? thumb = null)
        {
            Transform bone = socket.parent;
            int b = Array.IndexOf(smr.bones, bone);
            var bind = mesh.bindposes[b];
            var verts = mesh.vertices;
            var weights = mesh.boneWeights;
            var index = new int[verts.Length];
            var points = new List<Vector3>();
            var weld = new Dictionary<Vector3, int>();
            for (int i = 0; i < verts.Length; i++)
            {
                var w = weights[i];
                float g = (w.boneIndex0 == b ? w.weight0 : 0f) + (w.boneIndex1 == b ? w.weight1 : 0f) + (w.boneIndex2 == b ? w.weight2 : 0f) + (w.boneIndex3 == b ? w.weight3 : 0f);
                index[i] = -1;
                if (g < 0.5f) continue;
                if (!weld.TryGetValue(verts[i], out index[i])) { index[i] = weld[verts[i]] = points.Count; points.Add(bind.MultiplyPoint3x4(verts[i])); }
            }
            var links = points.Select(_ => new HashSet<int>()).ToArray();
            var tris = mesh.triangles;
            for (int i = 0; i < tris.Length; i += 3)
                for (int k = 0; k < 3; k++)
                {
                    int p = index[tris[i + k]], q = index[tris[i + (k + 1) % 3]];
                    if (p >= 0 && q >= 0 && index[tris[i + (k + 2) % 3]] >= 0 && p != q) { links[p].Add(q); links[q].Add(p); }
                }

            Vector3 arm = socket.localPosition.normalized, forward = socket.localRotation * Vector3.forward, up = upward ?? bone.InverseTransformDirection(Vector3.up);
            float scale = bone.lossyScale.x;
            var fist = Curl(points.ToArray(), links, arm, forward, up, scale, right, drop, thumbTo: thumb);
            socket.localRotation = Quaternion.FromToRotation(forward, fist.axis) * socket.localRotation;
            socket.localPosition = fist.grip;
            if (grip is (Vector3 at, float lean))
            {
                // The socket (tip, aim and parry line) stays; the forearm stretches by the few centimetres the hand moves.
                var tight = Curl(points.ToArray(), links, arm, forward, up, scale, right, drop, Deep);
                Vector3 middle = fist.grip + socket.localRotation * at / scale;
                var turn = Quaternion.FromToRotation(tight.axis, socket.localRotation * Quaternion.Euler(lean, 0f, 0f) * Vector3.forward);
                float low = points.Min(p => Vector3.Dot(p, arm)), hand = Vector3.Dot(tight.grip, arm) - 0.1f / scale;
                for (int i = 0; i < points.Count; i++)
                    fist.points[i] = Vector3.Lerp(tight.points[i], middle + turn * (tight.points[i] - tight.grip), Smooth((Vector3.Dot(points[i], arm) - low) / (hand - low)));
            }
            var back = bind.inverse;
            for (int i = 0; i < verts.Length; i++) if (index[i] >= 0) verts[i] = back.MultiplyPoint3x4(fist.points[index[i]]);
            mesh.vertices = verts;
        }

        /// <summary>Pure: bends an open five-finger hand round a handle. Finds the fingers as the far ends of the surface (distance along the
        /// skin from the elbow), wraps each one round the handle by its own length, lays the thumb across, then turns the wrist until the
        /// handle points along <paramref name="forward"/> and lowers it <paramref name="drop"/> degrees, bending the wrist <see cref="WristTilt"/> at most. <paramref name="scale"/> = metres per unit.</summary>
        internal static (Vector3[] points, Vector3 grip, Vector3 axis) Curl(Vector3[] v, HashSet<int>[] links, Vector3 arm, Vector3 forward, Vector3 up, float scale, bool right, float drop = WristTilt, float deep = 0f, (Vector3 at, float bend)? thumbTo = null)
        {
            int n = v.Length;
            float m = 1f / scale; // one metre
            var along = v.Select(p => Vector3.Dot(p, arm)).ToArray();

            // The hand's own surface: the connected piece that reaches furthest (props and cuffs are left alone).
            var piece = Enumerable.Repeat(-1, n).ToArray();
            for (int i = 0; i < n; i++)
            {
                if (piece[i] >= 0) continue;
                var todo = new Stack<int>(); todo.Push(i); piece[i] = i;
                while (todo.Count > 0) foreach (int j in links[todo.Pop()]) if (piece[j] < 0) { piece[j] = i; todo.Push(j); }
            }
            int far = Enumerable.Range(0, n).GroupBy(i => piece[i]).Where(g => g.Count() > 60).SelectMany(g => g).OrderByDescending(i => along[i]).First();
            var hand = Enumerable.Range(0, n).Where(i => piece[i] == piece[far]).ToArray();
            var inHand = new bool[n]; foreach (int i in hand) inHand[i] = true;
            float reach = hand.Max(i => along[i]), low = hand.Min(i => along[i]);

            // Distance along the surface from the elbow end.
            var d = Enumerable.Repeat(float.MaxValue, n).ToArray();
            var open = new SortedSet<(float, int)>();
            foreach (int i in hand) if (along[i] < low + 0.02f) { d[i] = along[i]; open.Add((d[i], i)); }
            while (open.Count > 0)
            {
                var (q, i) = open.Min; open.Remove((q, i));
                foreach (int j in links[i])
                {
                    float e = q + (v[i] - v[j]).magnitude;
                    if (e >= d[j]) continue;
                    open.Remove((d[j], j)); d[j] = e; open.Add((e, j));
                }
            }

            // Peaks of that distance = finger tips; "merge" = where a finger joins the rest.
            var label = Enumerable.Repeat(-1, n).ToArray();
            var parent = new Dictionary<int, int>(); var merge = new Dictionary<int, float>();
            int Root(int x) { while (parent[x] != x) x = parent[x]; return x; }
            foreach (int i in hand.OrderByDescending(i => d[i]))
            {
                var done = links[i].Where(j => label[j] >= 0).ToList();
                if (done.Count == 0) { parent[i] = i; label[i] = i; continue; }
                var roots = done.Select(j => Root(label[j])).Distinct().OrderByDescending(x => d[x]).ToList();
                label[i] = label[done.OrderBy(j => (v[i] - v[j]).sqrMagnitude).First()];
                foreach (int k in roots.Skip(1)) { parent[k] = roots[0]; merge[k] = d[i]; }
            }
            int longest = parent.Keys.First(k => !merge.ContainsKey(k));
            var peaks = merge.Keys.Where(x => along[x] > reach - 0.15f * m && d[x] - merge[x] > 0.0085f * m).OrderByDescending(x => d[x] - merge[x]).Take(4).ToList();
            int thumb = peaks.OrderBy(x => merge[x]).First();
            var tips = peaks.Where(x => x != thumb).Prepend(longest).ToList();
            bool split = tips.Count > 2; // else the fingers are one welded sheet
            int Own(int l) { while (l != thumb && !tips.Contains(l)) l = parent[l]; return l; }
            var own = new int[n]; foreach (int i in hand) own[i] = Own(label[i]);
            float web = merge[thumb];

            // Hand frame: x = palm to finger tips, y = back of the hand, z = towards the thumb.
            Vector3 wrist = Mean(hand.Where(i => d[i] < web && d[i] > web - 0.03f).Select(i => v[i])), tip = Mean(tips.Select(i => v[i]));
            Vector3 x = (tip - wrist).normalized;
            float tipEnd = tips.Max(i => Vector3.Dot(v[i], x));
            var row = (split ? tips : hand.Where(i => own[i] != thumb && Vector3.Dot(v[i], x) > tipEnd - 0.045f)).Select(i => Vector3.ProjectOnPlane(v[i], x)).ToList();
            Vector3 z = Vector3.ProjectOnPlane(Widest(row), x).normalized;
            if (Vector3.Dot(z, v[thumb] - tip) < 0f) z = -z;
            Vector3 y = Vector3.Cross(z, x) * (right ? 1f : -1f);
            Vector3 In(Vector3 p) => new Vector3(Vector3.Dot(p, x), Vector3.Dot(p, y), Vector3.Dot(p, z));
            Vector3 Out(Vector3 p) => x * p.x + y * p.y + z * p.z;
            var c = v.Select(In).ToArray();
            var o = (Vector3[])c.Clone();

            // Fingers: knuckle line, one centre curve per finger, wrapped round the handle.
            float end = tips.Max(i => c[i].x);
            var width = hand.Where(i => own[i] != thumb && c[i].x > end - 0.09f * m).Select(i => c[i].z).ToList();
            float w0 = Percentile(width, 0.97f) - Percentile(width, 0.03f);
            float length = 0.095f * m;
            if (split) length = end - Percentile(tips.Skip(1).Select(t => hand.Where(i => own[i] == t && d[i] > merge[t] - 1e-6f).Min(i => c[i].x)).ToList(), 0.5f) + 0.004f;
            length = Mathf.Clamp(length, Mathf.Max(0.085f * m, 0.62f * w0), Mathf.Max(0.105f * m, 0.66f * w0)) + deep * m;
            float knuckle = end - length;
            var fingers = hand.Where(i => own[i] != thumb && c[i].x > knuckle).GroupBy(i => split ? own[i] : 0).ToList();
            var bent = new List<(int i, float s, float off, float z, float baseY)>();
            var middle = new List<float>();
            foreach (var f in fingers)
            {
                var ids = f.ToList();
                float span = ids.Max(i => c[i].x) - knuckle;
                var t = new List<float>(); var cy = new List<float>(); var cz = new List<float>();
                for (int k = 0; k < 8; k++)
                {
                    float at = span * k / 7f;
                    var slice = ids.Where(i => Mathf.Abs(c[i].x - knuckle - at) < Mathf.Max(0.007f, length * 0.14f)).ToList();
                    if (slice.Count == 0) slice.Add(ids.OrderBy(i => Mathf.Abs(c[i].x - knuckle - at)).First());
                    t.Add(at / length); cy.Add((slice.Min(i => c[i].y) + slice.Max(i => c[i].y)) * 0.5f); cz.Add((slice.Min(i => c[i].z) + slice.Max(i => c[i].z)) * 0.5f);
                }
                Vector3 py = Quadratic(t, cy), pz = split ? Quadratic(t, cz) : Vector3.zero;
                middle.Add(py.x);
                var curve = Enumerable.Range(0, 120).Select(k => k / 119f * 1.3f).Select(u => new Vector3(knuckle + u * length, py.x + py.y * u + py.z * u * u, pz.x + pz.y * u + pz.z * u * u)).ToArray();
                var run = new float[120];
                for (int k = 1; k < 120; k++) run[k] = run[k - 1] + (curve[k] - curve[k - 1]).magnitude;
                foreach (int i in ids)
                {
                    Vector3 p = c[i]; if (!split) p.z = 0f;
                    int k = Enumerable.Range(0, 120).OrderBy(q => (curve[q] - p).sqrMagnitude).First();
                    Vector3 dir = (curve[Mathf.Min(k + 1, 119)] - curve[Mathf.Max(k - 1, 0)]).normalized, e = p - curve[k];
                    Vector3 up2 = new Vector3(-dir.y, dir.x, 0f).normalized;
                    bent.Add((i, run[k] + Vector3.Dot(e, dir), Vector3.Dot(e, up2), split ? pz.x + e.z : c[i].z, py.x));
                }
            }
            float knuckleY = Percentile(middle, 0.5f), half = Percentile(bent.Select(q => Mathf.Abs(q.off)).ToList(), 0.8f);
            float radius = HandleRadius * m, r = radius + half;
            float middleZ = bent.GroupBy(q => split ? own[q.i] : 0).Average(g => g.Average(q => q.z));
            float indexZ = bent.GroupBy(q => split ? own[q.i] : 0).Max(g => Percentile(g.Select(q => q.z).ToList(), 0.5f));
            var axis = new Vector3(knuckle, knuckleY - r, middleZ);
            var finger = new bool[n];
            foreach (var q in bent)
            {
                finger[q.i] = true;
                float a = Mathf.Min(q.s / r, 285f * Mathf.Deg2Rad), rr = r + q.off + (q.baseY - knuckleY) * (1f - Smooth(q.s / (length * 0.5f)));
                o[q.i] = new Vector3(axis.x + rr * Mathf.Sin(a), axis.y + rr * Mathf.Cos(a), middleZ + (q.z - middleZ) * (1f - 0.1f * Mathf.Clamp01(q.s / 0.02f)));
            }

            // Thumb: turned about its root until it lies across the fingers.
            Vector3 root = Mean(hand.Where(i => own[i] == thumb && d[i] < web + 0.008f && d[i] > web - 0.012f).Select(i => c[i])), line = (c[thumb] - root).normalized;
            root -= line * (0.018f * m);
            var goal = new Vector3(axis.x + 0.004f, axis.y - radius - 0.0085f, Mathf.Max(indexZ, root.z + 0.012f)) - root;
            if (thumbTo != null) goal = new Vector3(axis.x, axis.y, root.z) + thumbTo.Value.at * m - root;
            Vector3 hinge = Vector3.Cross(line, goal).normalized; float turn = Mathf.Min(Vector3.Angle(line, goal), 70f);
            float thumbLength = Vector3.Dot(c[thumb] - root, line);
            Vector3 joint = root + Quaternion.AngleAxis(turn * Smooth(0.5f * thumbLength * scale / 0.045f), hinge) * line * (0.5f * thumbLength);
            foreach (int i in hand)
            {
                Vector3 p = c[i] - root; float u = Vector3.Dot(p, line);
                if (finger[i] || u <= 0f || (p - line * u).magnitude > 0.034f * m || (own[i] != thumb && u > 0.035f * m)) continue;
                o[i] = root + Quaternion.AngleAxis(turn * Smooth(u * scale / 0.045f), hinge) * p;
                if (thumbTo != null) o[i] = joint + Quaternion.AngleAxis(thumbTo.Value.bend * Smooth((u / thumbLength - 0.35f) / 0.3f), Vector3.forward) * (o[i] - joint);
            }

            // Wrist: roll the forearm until the handle points forward, then lower it.
            Vector3 flat = Vector3.ProjectOnPlane(forward, x).normalized;
            float roll = Vector3.SignedAngle(z, flat, x);
            Vector3 rolled = Quaternion.AngleAxis(roll, x) * z, down = forward * Mathf.Cos(drop * Mathf.Deg2Rad) - up * Mathf.Sin(drop * Mathf.Deg2Rad);
            Vector3 tiltAxis = Vector3.Cross(rolled, down).normalized; float tilt = Mathf.Min(Vector3.Angle(rolled, down), WristTilt);
            Vector3 Turn(Vector3 p, float kr, float kt) => wrist + Quaternion.AngleAxis(tilt * kt, tiltAxis) * (Quaternion.AngleAxis(roll * kr, x) * (p - wrist));
            var result = (Vector3[])v.Clone();
            float wx = Vector3.Dot(wrist, x);
            foreach (int i in hand) result[i] = Turn(Out(o[i]), Smooth((c[i].x - wx + 0.075f) / 0.075f), Smooth((c[i].x - wx + 0.012f) / 0.04f));
            return (result, Turn(Out(axis), 1f, 1f), Quaternion.AngleAxis(tilt, tiltAxis) * rolled);
        }

        private static float Smooth(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }
        private static Vector3 Mean(IEnumerable<Vector3> p) { Vector3 s = Vector3.zero; int n = 0; foreach (var q in p) { s += q; n++; } return s / Mathf.Max(1, n); }
        private static float Percentile(List<float> v, float k) { v.Sort(); float at = k * (v.Count - 1); int i = (int)at; return Mathf.Lerp(v[i], v[Mathf.Min(i + 1, v.Count - 1)], at - i); }

        /// <summary>Direction of the largest spread (power iteration on the covariance).</summary>
        private static Vector3 Widest(List<Vector3> p)
        {
            Vector3 mean = Mean(p), a = (p.OrderByDescending(q => (q - mean).sqrMagnitude).First() - mean).normalized;
            for (int k = 0; k < 40; k++) { Vector3 s = Vector3.zero; foreach (var q in p) s += (q - mean) * Vector3.Dot(q - mean, a); a = s.normalized; }
            return a;
        }

        /// <summary>Least-squares y = a + b x + c x^2.</summary>
        internal static Vector3 Quadratic(List<float> x, List<float> y)
        {
            var a = Matrix4x4.identity; var r = Vector3.zero;
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) a[i, j] = x.Sum(q => Mathf.Pow(q, i + j));
            for (int i = 0; i < 3; i++) r[i] = Enumerable.Range(0, x.Count).Sum(k => y[k] * Mathf.Pow(x[k], i));
            return a.inverse.MultiplyVector(r);
        }

        /// <summary>New normals where the skin moved, welded across UV seams by the original position.</summary>
        private static void SmoothNormals(Mesh mesh, Mesh original)
        {
            Vector3[] v = mesh.vertices, old = original.vertices, normals = mesh.normals; var t = mesh.triangles;
            var sum = new Dictionary<Vector3, Vector3>();
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                for (int k = 0; k < 3; k++) { sum.TryGetValue(old[t[i + k]], out var s); sum[old[t[i + k]]] = s + n; }
            }
            for (int i = 0; i < v.Length; i++) if ((v[i] - old[i]).sqrMagnitude > 1e-12f && sum.TryGetValue(old[i], out var s) && s.sqrMagnitude > 0f) normals[i] = s.normalized;
            mesh.normals = normals;
            mesh.RecalculateBounds();
        }
    }
}
