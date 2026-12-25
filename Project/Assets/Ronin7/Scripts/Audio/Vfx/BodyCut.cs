using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ronin7.Audio.Vfx
{
    /// <summary>
    /// N4: the killing blow cuts the body apart. The pose of the moment is baked once and every triangle goes to the piece on its side
    /// of the blade's plane (<c>EnemyCut.shader</c> clips the ones in between); the pieces fall as rigid bodies of their own, without
    /// colliders, then burn away. Arms stay whole on their shoulder's side, and legs cut off below the hips fall one by one.
    /// </summary>
    public class BodyCut : MonoBehaviour
    {
        private const float BurnDelay = 1f, BurnTime = 0.6f, CoolTime = 1.4f;
        private const float MinShare = 0.02f;  // of the skin: a thinner slice is no cut
        private const float MinCross = 0.35f;  // sine between blade and swing: below it the blade was pushed along itself, a thrust
        private const float ArmDepth = 0.05f;
        private const int Limit = 3; // cut bodies at once (Quest); the next one burns whole

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap"), BaseColorId = Shader.PropertyToID("_BaseColor"),
            DissolveId = Shader.PropertyToID("_Dissolve"), HeatId = Shader.PropertyToID("_Heat"),
            HotId = Shader.PropertyToID("_HotColor"), CrustId = Shader.PropertyToID("_CrustColor"),
            PlanePId = Shader.PropertyToID("_PlaneP"), PlaneNId = Shader.PropertyToID("_PlaneN");
        private static MaterialPropertyBlock mpb;
        private static Mesh baked;
        // Reused: a cut must not cost a frame.
        private static readonly List<Vector3> v = new(), nrm = new(), pv = new(), pn = new(), own = new();
        private static readonly List<Vector2> uv = new(), pu = new(), pd = new();
        private static readonly List<int> idx = new();
        private static float[] d = System.Array.Empty<float>();
        private static byte[] owner = System.Array.Empty<byte>();
        private static int[] newOf = System.Array.Empty<int>();
        private static int alive;

        /// <summary>What a body is made of inside: molten metal unless it says otherwise.</summary>
        public static Color Inside(string body) =>
            body.Contains("Drone") || body.StartsWith("Humanoid_Automaton") || body.StartsWith("Redaction") ? new Color(0.35f, 1.5f, 3f) // live current
            : body.StartsWith("Void_Jelly") ? new Color(1.6f, 0.4f, 2.8f)
            : body.StartsWith("Dream_Ghost") || body.StartsWith("Spectral") ? new Color(0.5f, 2.2f, 1.7f)
            : body.StartsWith("Glass_Knight") ? new Color(1.2f, 2.2f, 3f)
            : new Color(3.2f, 0.85f, 0.12f);

        private sealed class Skin { public byte[] limb; public int[] tris; }
        private const byte Torso = 0, ArmL = 1, ArmR = 2, LegL = 3, LegR = 4;
        private static readonly Dictionary<Mesh, Skin> skins = new();

        private sealed class Piece
        {
            public Transform body;
            public Renderer[] renderers;
            public Mesh mesh;
            public CutPiece motion;
            public Vector3 planeP, planeN; // in the piece
        }
        private readonly List<Piece> pieces = new();
        private float t;

        /// <summary>The plane a blade sweeps: its own direction and the way it moved. False for a thrust or no swing at all.</summary>
        public static bool TryPlane(Vector3 blade, Vector3 swing, out Vector3 normal)
        {
            normal = Vector3.Cross(blade.normalized, swing.normalized);
            float m = normal.magnitude;
            if (m < MinCross) return false;
            normal /= m;
            if (normal.y < 0f) normal = -normal;
            return true;
        }

        /// <summary>Cuts what the enemy looks like right now. Null when the plane misses the body or only shaves it.</summary>
        public static BodyCut Begin(GameObject enemy, Material material, Vector3 point, Vector3 normal, Vector3 swing, bool again = false)
        {
            if (alive >= Limit) return null;
            var smr = SkinOn(enemy);
            if (smr == null || material == null || !smr.sharedMesh.isReadable) return null;
            Skin skin = SkinOf(smr);

            if (baked == null) baked = new Mesh { hideFlags = HideFlags.HideAndDontSave };
            smr.BakeMesh(baked, true);
            baked.GetVertices(v); baked.GetNormals(nrm); baked.GetUVs(0, uv);
            Matrix4x4 toWorld = smr.transform.localToWorldMatrix;
            float shoulderL = Side(smr, "Rig_ArmL", point, normal), shoulderR = Side(smr, "Rig_ArmR", point, normal), hips = Side(smr, "Rig_Root", point, normal);
            float keep = hips >= 0f ? 1f : -1f; // the side with the hips stays one piece

            int count = v.Count, over = 0, torsoOff = 0;
            if (d.Length < count) { d = new float[count]; owner = new byte[count]; newOf = new int[count]; }
            for (int i = 0; i < count; i++)
            {
                v[i] = toWorld.MultiplyPoint3x4(v[i]);
                nrm[i] = toWorld.MultiplyVector(nrm[i]).normalized;
                float at = Vector3.Dot(v[i] - point, normal);
                byte limb = skin.limb[i];
                if (limb == ArmL || limb == ArmR) at = ((limb == ArmL ? shoulderL : shoulderR) >= 0f ? 1f : -1f) * Mathf.Max(ArmDepth, Mathf.Abs(at));
                d[i] = at;
                if (at > 0f) over++;
                if (limb == Torso && at * keep < 0f) torsoOff++;
            }
            if (over < MinShare * count || over > (1f - MinShare) * count) // only shaved: once more, closer to the middle
            {
                float off = Vector3.Dot(smr.bounds.center - point, normal);
                return again ? null : Begin(enemy, material, point + normal * (off * 0.6f), normal, swing, true);
            }
            bool legsApart = torsoOff < MinShare * count;

            var root = new GameObject("CutBody");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, enemy.scene);
            var cut = root.AddComponent<BodyCut>();
            Color tint = Color.white, hot = Inside(enemy.name);
            Texture map = null;
            var skinned = smr.sharedMaterial;
            if (skinned != null && skinned.HasProperty(BaseMapId)) map = skinned.GetTexture(BaseMapId);
            if (skinned != null && skinned.HasProperty(BaseColorId)) tint = skinned.GetColor(BaseColorId);
            for (int i = 0; i < count; i++) owner[i] = (byte)(d[i] * keep > 0f ? 0 : legsApart && skin.limb[i] == LegR ? 2 : 1);

            float floor = enemy.transform.position.y;
            for (int k = 0; k < 3; k++) // 0 = the hips' side, 1 = the other (or its left leg), 2 = its right leg
            {
                if (k == 2 && !legsApart) break;
                float side = k == 0 ? keep : -keep;
                var p = cut.Make(count, skin.tris, (byte)k, side, material, map, tint, hot);
                if (p == null) continue;
                p.planeP = Vector3.ProjectOnPlane(p.motion.position - point, normal) + point - p.motion.position;
                p.planeN = -side * normal;
                p.motion.floor = floor;
                p.motion.Launch(side * normal, swing.normalized);
                cut.pieces.Add(p);
            }
            cut.TakeAlong(enemy, smr, point, normal, shoulderL, shoulderR, keep);
            cut.Show();
            return cut;
        }

        /// <summary>Reads the mesh ahead of the kill, on the first hit: the slow part, once per kind of body.</summary>
        public static void Prepare(GameObject enemy)
        {
            var smr = SkinOn(enemy);
            if (smr != null && smr.sharedMesh.isReadable) SkinOf(smr);
        }

        /// <summary>The body's own skin: the biggest one. An archer's bowstring is a skin too, and it can come first.</summary>
        internal static SkinnedMeshRenderer SkinOn(GameObject enemy)
        {
            SkinnedMeshRenderer smr = null;
            foreach (var s in enemy.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (s.enabled && s.sharedMesh != null && (smr == null || s.sharedMesh.vertexCount > smr.sharedMesh.vertexCount)) smr = s;
            return smr;
        }

        private static float Side(SkinnedMeshRenderer smr, string bone, Vector3 point, Vector3 normal)
        {
            foreach (var b in smr.bones) if (b != null && b.name == bone) return Vector3.Dot(b.position - point, normal);
            return 1f;
        }

        /// <summary>Which limb each vertex hangs on; kept per mesh.</summary>
        private static Skin SkinOf(SkinnedMeshRenderer smr)
        {
            Mesh mesh = smr.sharedMesh;
            if (skins.TryGetValue(mesh, out var skin)) return skin;
            var bones = smr.bones;
            var limbOf = new byte[bones.Length];
            for (int b = 0; b < bones.Length; b++)
            {
                string n = bones[b] != null ? bones[b].name : "";
                bool right = n.EndsWith("R");
                if (n.Contains("Arm") || n.Contains("Forearm") || n.Contains("Blade")) limbOf[b] = right ? ArmR : ArmL;
                else if (n.Contains("Leg") || n.Contains("Shin") || n.Contains("Foot")) limbOf[b] = right ? LegR : LegL;
            }
            skin = new Skin { limb = new byte[mesh.vertexCount], tris = mesh.triangles };
            NativeArray<byte> per = mesh.GetBonesPerVertex();
            NativeArray<BoneWeight1> all = mesh.GetAllBoneWeights(); // heaviest first
            // per is empty for a skin without bones, and a player build reads past the end without an error: it crashes.
            for (int i = 0, at = 0; i < per.Length; at += per[i], i++) if (per[i] > 0) skin.limb[i] = limbOf[all[at].boneIndex];
            return skins[mesh] = skin;
        }

        private Piece Make(int count, int[] tris, byte me, float side, Material material, Texture map, Color tint, Color hot)
        {
            pv.Clear(); pn.Clear(); pu.Clear(); pd.Clear(); own.Clear(); idx.Clear();
            Vector3 middle = Vector3.zero;
            int solid = 0;
            for (int i = 0; i < count; i++) { newOf[i] = -1; if (owner[i] == me) { middle += v[i]; solid++; } }
            if (solid < 12) return null;
            middle /= solid;
            for (int i = 0; i < tris.Length; i += 3)
            {
                if (owner[tris[i]] != me && owner[tris[i + 1]] != me && owner[tris[i + 2]] != me) continue;
                for (int c = 0; c < 3; c++)
                {
                    int o = tris[i + c];
                    if (newOf[o] < 0)
                    {
                        newOf[o] = pv.Count;
                        pv.Add(v[o] - middle); pn.Add(nrm[o]); pu.Add(o < uv.Count ? uv[o] : Vector2.zero); pd.Add(new Vector2(d[o] * side, 0f));
                        if (owner[o] == me) own.Add(v[o] - middle);
                    }
                    idx.Add(newOf[o]);
                }
            }
            var mesh = new Mesh { name = "CutPiece", indexFormat = pv.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(pv); mesh.SetNormals(pn); mesh.SetUVs(0, pu); mesh.SetUVs(1, pd); mesh.SetTriangles(idx, 0);
            var go = new GameObject("Piece");
            go.transform.SetParent(transform, false);
            go.transform.position = middle;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            Dress(r, material, map, tint, hot);
            return new Piece { body = go.transform, renderers = new Renderer[] { r }, mesh = mesh, motion = new CutPiece(middle, own) };
        }

        private static void Dress(Renderer r, Material material, Texture map, Color tint, Color hot)
        {
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            if (map != null) mpb.SetTexture(BaseMapId, map);
            mpb.SetColor(BaseColorId, tint);
            mpb.SetColor(HotId, hot);
            mpb.SetColor(CrustId, hot * 0.11f);
            r.SetPropertyBlock(mpb);
        }

        /// <summary>The weapon and other loose parts go with the piece that holds them, in their own material.</summary>
        private void TakeAlong(GameObject enemy, Renderer skin, Vector3 point, Vector3 normal, float shoulderL, float shoulderR, float keep)
        {
            foreach (var r in enemy.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || r == skin || !r.TryGetComponent(out MeshFilter f) || f.sharedMesh == null) continue;
                float side = Vector3.Dot(r.bounds.center - point, normal);
                for (Transform up = r.transform; up != null && up != enemy.transform; up = up.parent)
                    if (up.name == "Rig_ArmL") side = shoulderL; else if (up.name == "Rig_ArmR") side = shoulderR;
                Piece best = null;
                foreach (var p in pieces)
                    if (Vector3.Dot(p.planeN, normal) * side < 0f && (best == null || (p.body.position - r.bounds.center).sqrMagnitude < (best.body.position - r.bounds.center).sqrMagnitude)) best = p;
                if (best == null) continue;
                var copy = new GameObject(r.name);
                copy.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                copy.transform.localScale = r.transform.lossyScale;
                copy.transform.SetParent(best.body, true);
                copy.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                var c = copy.AddComponent<MeshRenderer>();
                c.sharedMaterials = r.sharedMaterials;
                c.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private void Update()
        {
            t += Time.deltaTime;
            for (float left = Mathf.Min(Time.deltaTime, 0.05f); left > 0f; left -= CutPiece.MaxStep)
                foreach (var p in pieces) p.motion.Step(Mathf.Min(left, CutPiece.MaxStep));
            if (t >= BurnDelay + BurnTime) { Destroy(gameObject); return; }
            Show();
        }

        private void Show()
        {
            float burn = Mathf.Clamp01((t - BurnDelay) / BurnTime), heat = Mathf.Clamp01(1f - t / CoolTime);
            foreach (var p in pieces)
            {
                p.body.SetPositionAndRotation(p.motion.position, p.motion.rotation);
                var r = p.renderers[0];
                r.GetPropertyBlock(mpb);
                mpb.SetFloat(DissolveId, burn);
                mpb.SetFloat(HeatId, heat);
                mpb.SetVector(PlanePId, p.motion.position + p.motion.rotation * p.planeP);
                mpb.SetVector(PlaneNId, p.motion.rotation * p.planeN);
                r.SetPropertyBlock(mpb);
                if (burn > 0.35f) for (int i = 0; i < p.body.childCount; i++) p.body.GetChild(i).gameObject.SetActive(false); // the weapon goes with the flames
            }
        }

        private void OnEnable() => alive++;
        private void OnDisable() => alive--;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetStatics() => alive = 0;
        private void OnDestroy() { foreach (var p in pieces) if (p.mesh != null) Destroy(p.mesh); }
    }

    /// <summary>One falling piece: a rigid body that only knows the floor. Pure.</summary>
    public sealed class CutPiece
    {
        public const float MaxStep = 1f / 90f;
        private const float Gravity = 9.81f, Friction = 0.6f, Slide = 0.24f; // m the upper piece slides on the cut before it falls off

        public Vector3 position, velocity, spin;
        public Quaternion rotation = Quaternion.identity;
        public float floor;
        private readonly Vector3 start;
        private Vector3 rest; // normal of the cut it still lies on, zero once it slid off
        private readonly Vector3[] feet; // its outermost points
        private readonly float inertia;

        public CutPiece(Vector3 middle, List<Vector3> points)
        {
            position = start = middle;
            feet = new Vector3[26];
            var far = new float[26];
            for (int i = 0; i < 26; i++) far[i] = float.MinValue;
            foreach (var p in points)
            {
                inertia += p.sqrMagnitude;
                for (int i = 0, k = 0; i < 27; i++)
                {
                    if (i == 13) continue;
                    float at = p.x * (i % 3 - 1) + p.y * (i / 3 % 3 - 1) + p.z * (i / 9 - 1);
                    if (at > far[k]) { far[k] = at; feet[k] = p; }
                    k++;
                }
            }
            inertia = Mathf.Max(1e-3f, 0.5f * inertia / points.Count);
        }

        /// <param name="away">From the cut into this piece.</param>
        public void Launch(Vector3 away, Vector3 swing)
        {
            bool onTop = away.y > 0.25f;
            rest = onTop ? away : Vector3.zero;
            velocity = away * (onTop ? 0.15f : 0.55f) + swing * (onTop ? 1.5f : 0.25f);
            if (away.y < -0.25f) velocity = Vector3.zero; // the standing half is only tipped
            Vector3 flat = Vector3.ProjectOnPlane(onTop ? swing : away.y < -0.25f ? -swing : away, Vector3.up);
            spin = Vector3.Cross(Vector3.up, flat.normalized) * (onTop ? 1.4f : away.y < -0.25f ? 2.2f : 1.1f);
        }

        public void Step(float dt)
        {
            velocity += Vector3.down * (Gravity * dt);
            if (rest != Vector3.zero)
            {
                velocity -= rest * Mathf.Min(0f, Vector3.Dot(velocity, rest));
                if (Vector3.ProjectOnPlane(position - start, Vector3.up).magnitude > Slide) rest = Vector3.zero;
            }
            position += velocity * dt;
            float turn = spin.magnitude * dt;
            if (turn > 1e-6f) rotation = Quaternion.AngleAxis(turn * Mathf.Rad2Deg, spin) * rotation;

            float deepest = 0f;
            foreach (var f in feet)
            {
                Vector3 r = rotation * f;
                float under = floor - (position.y + r.y);
                if (under <= 0f) continue;
                deepest = Mathf.Max(deepest, under);
                Vector3 at = velocity + Vector3.Cross(spin, r);
                if (at.y >= 0f) continue;
                float push = -at.y / (1f + Vector3.Cross(r, Vector3.up).sqrMagnitude / inertia);
                Kick(r, Vector3.up * push);
                Vector3 slip = velocity + Vector3.Cross(spin, r); slip.y = 0f;
                float s = slip.magnitude;
                if (s < 1e-4f) continue;
                slip /= s;
                Kick(r, -slip * Mathf.Min(Friction * push, s / (1f + Vector3.Cross(r, slip).sqrMagnitude / inertia)));
            }
            position.y += deepest;
            if (deepest > 0f) spin *= Mathf.Exp(-3f * dt);
        }

        private void Kick(Vector3 r, Vector3 impulse)
        {
            velocity += impulse;
            spin += Vector3.Cross(r, impulse) / inertia;
        }

        /// <summary>Lowest point above the floor (m).</summary>
        public float Clearance { get { float low = float.MaxValue; foreach (var f in feet) low = Mathf.Min(low, position.y + (rotation * f).y); return low - floor; } }
    }
}
