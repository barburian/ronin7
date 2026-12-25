using Ronin7.EditorTools;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Editor.Art
{
    /// <summary>N14-4: the forearm shield in the polearm's steel and gold: a slim ring with a thin cyan outer edge around one
    /// nearly clear film with faint hexagons at the rim and a small steel boss, so enemies and their attack signals stay readable behind it. Looks only: the block box stays.</summary>
    public static partial class ArtPrefabBuilder
    {
        [MenuItem("Tools/Space Samurai/Art/Patch Shield Look", priority = 57)]
        public static void PatchShieldLook()
        {
            var film = LoadMaterial(WeaponMeshFit.EnergyMatPath);
            film.SetFloat("_Fade", 0.26f);
            film.SetFloat("_Power", 2.5f);
            film.SetFloat("_Pattern", 0.3f);
            EditorUtility.SetDirty(film);
            SetWeaponPrefab("Shield", SaveMesh(ShieldMesh(), "PlayerShield"), ArmsSteel(), film);
            var prefab = WeaponMeshFit.Prefab("Shield");
            prefab.GetComponentInChildren<MeshRenderer>(true).shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            PrefabUtility.SavePrefabAsset(prefab);
            ReplaceWeapon("Shield", "ShieldVisual", WeaponMeshFit.Shield());
        }

        /// <summary>Metres, hand at the origin, front +z. Submesh 0 = steel and gold, submesh 1 = film.</summary>
        private static Mesh ShieldMesh()
        {
            const int Sides = 64;
            const float Outer = WeaponMeshFit.ShieldSize * 0.5f, Inner = 0.277f, Rim = 0.055f, Front = WeaponMeshFit.ShieldFaceZ;
            var b = new EnemySwordModel.MB();

            // Steel ring, back face first; the light sits on the sharp outer edge (u 0.5), seen from both sides.
            var ring = new (float z, float r)[] { (Rim - 0.008f, Inner), (Rim - 0.008f, 0.291f), (Rim, Outer), (Rim + 0.008f, 0.291f), (Rim + 0.008f, Inner), (Rim - 0.008f, Inner) };
            float U(float r) => 0.5f + 0.5f * (Outer - r) / 0.03f;
            for (int i = 0; i + 1 < ring.Length; i++)
                Turn(b, Sides, new Rect(U(ring[i].r), 0.51f, U(ring[i + 1].r) - U(ring[i].r), 0.48f), ring[i].z, ring[i].r, ring[i + 1].z, ring[i + 1].r);

            // Four gold clamps over the ring.
            var clamp = new (float z, float r)[] { (Rim - 0.012f, 0.271f), (Rim - 0.012f, 0.294f), (Rim - 0.005f, 0.302f), (Rim + 0.005f, 0.302f), (Rim + 0.012f, 0.294f), (Rim + 0.012f, 0.271f) };
            const int Steps = 3;
            const float Half = 0.075f; // radians
            for (int c = 0; c < 4; c++)
            {
                Vector3 At(int i, int step)
                {
                    float a = c * Mathf.PI * 0.5f + Mathf.Lerp(-Half, Half, step / (float)Steps);
                    return new Vector3(Mathf.Cos(a) * clamp[i].r, Mathf.Sin(a) * clamp[i].r, clamp[i].z);
                }
                Vector2 G(float x, float y) => new Vector2(Mathf.Lerp(Gold.xMin, Gold.xMax, x), Mathf.Lerp(Gold.yMin, Gold.yMax, y));
                int n = clamp.Length;
                for (int s = 0; s < Steps; s++)
                    for (int i = 0; i < n; i++)
                        b.Quad(At(i, s), At(i, s + 1), At((i + 1) % n, s + 1), At((i + 1) % n, s), G(0f, 0f), G(0f, 1f), G(1f, 1f), G(1f, 0f));
                for (int i = 1; i + 1 < n; i += 2) // the two ends
                {
                    b.Quad(At(0, 0), At(i, 0), At(i + 1, 0), At(Mathf.Min(i + 2, n - 1), 0), G(0f, 0f), G(0f, 1f), G(1f, 1f), G(1f, 0f));
                    b.Quad(At(Mathf.Min(i + 2, n - 1), Steps), At(i + 1, Steps), At(i, Steps), At(0, Steps), G(0f, 0f), G(0f, 1f), G(1f, 1f), G(1f, 0f));
                }
            }

            // Boss in the middle of the film: a steel dome, front and back, in a gold collar. Beside the fist for the player, so kept small.
            var steel = new Rect(0.7f, 0.51f, 0.2f, 0.48f);
            Turn(b, 32, steel, 1f, (Front - 0.015f, 0f), (Front - 0.014f, 0.012f), (Front - 0.01f, 0.025f));
            Turn(b, 32, Gold, 1f, (Front - 0.01f, 0.025f), (Front - 0.012f, 0.027f), (Front - 0.008f, 0.031f), (Front + 0.001f, 0.031f), (Front + 0.004f, 0.027f), (Front + 0.002f, 0.025f));
            Turn(b, 32, steel, 1f, (Front + 0.002f, 0.025f), (Front + 0.006f, 0.019f), (Front + 0.0085f, 0.01f), (Front + 0.009f, 0f));
            var frame = b.Build("PlayerShield");

            // Film: a shallow dome. Its normals lean inward towards the ring, so the player sees a soft glow there and a clear middle.
            var f = new EnemySwordModel.MB();
            var normals = new System.Collections.Generic.List<Vector3>();
            const int Bands = 6;
            for (int i = 0; i <= Bands; i++)
                for (int j = 0; j <= Sides; j++)
                {
                    float k = i / (float)Bands, a = j * 2f * Mathf.PI / Sides, lean = 45f * Mathf.Deg2Rad * k * k * k;
                    var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    f.v.Add(dir * (Inner * k) + Vector3.forward * Mathf.Lerp(Front, Rim, k * k));
                    f.u.Add(new Vector2(0.5f + dir.x * k * 0.5f, 0.5f + dir.y * k * 0.5f));
                    normals.Add(Vector3.forward * Mathf.Cos(lean) - dir * Mathf.Sin(lean));
                    if (i == Bands || j == Sides) continue;
                    int q = i * (Sides + 1) + j, up = q + Sides + 1;
                    if (i > 0) f.t.AddRange(new[] { q, up, q + 1 });
                    f.t.AddRange(new[] { q + 1, up, up + 1 });
                }
            var film = f.Build("Film");
            film.SetNormals(normals);

            var mesh = new Mesh { name = "PlayerShield" };
            mesh.CombineMeshes(new[] { new CombineInstance { mesh = frame }, new CombineInstance { mesh = film } }, false, false);
            Object.DestroyImmediate(frame);
            Object.DestroyImmediate(film);
            return mesh;
        }
    }
}
