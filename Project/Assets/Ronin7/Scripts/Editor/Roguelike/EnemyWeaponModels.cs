using UnityEditor;
using UnityEngine;
using static Ronin7.EditorTools.EnemySwordModel;

namespace Ronin7.EditorTools
{
    /// <summary>The other enemy arms in the style of <see cref="EnemySwordModel"/> and in the same socket frame (+Z out of the fist, edge -Y).
    /// Two renderers each: "Blade" (Unlit steel, takes the attack tint) and the handle, 0.0175 m thick where the fist closes.</summary>
    internal static class EnemyWeaponModels
    {
        private const float Grip = 0.0175f, WrapPerMetre = 4.5f; // same diamond size as the sword
        private static readonly float[] Facets = { 0.02f, 0.5f, 0.9f, 0.5f }; // bright, mid, dark rows of the steel texture: Unlit has no shading of its own

        internal static bool Build(string weapon, Transform root)
        {
            MB steel = new MB(), handle = new MB();
            string name = "Grip"; bool pole = false;
            switch (weapon)
            {
                case "Dagger":
                    Edge(steel, (0.076f, 0.017f, -0.017f, 0.022f), (0.13f, 0.02f, -0.024f, 0.022f), (0.19f, 0.022f, -0.029f, 0.021f), (0.24f, 0.022f, -0.028f, 0.02f), (0.28f, 0.018f, -0.022f, 0.018f), (0.315f, 0.009f, -0.011f, 0.013f), (0.34f, 0f, 0f, 0.002f));
                    Hilt(handle, -0.085f, 0.066f, 0.026f, 0.022f);
                    break;
                case "TwinBlade": // broad, forward-heavy, swept point
                    Edge(steel, (0.096f, 0.016f, -0.016f, 0.022f), (0.17f, 0.012f, -0.022f, 0.022f), (0.24f, 0.007f, -0.031f, 0.022f), (0.31f, 0.006f, -0.041f, 0.021f), (0.38f, 0.010f, -0.047f, 0.02f), (0.43f, 0.016f, -0.043f, 0.019f), (0.48f, 0.014f, -0.026f, 0.015f), (0.52f, 0f, 0f, 0.002f));
                    Hilt(handle, -0.1f, 0.084f, 0.034f, 0.024f);
                    break;
                case "Baton": // steel rod with a heavy ribbed head
                    Rod(steel, 8, (0.085f, 0.015f), (0.35f, 0.014f), (0.365f, 0.026f), (0.395f, 0.026f), (0.402f, 0.021f), (0.412f, 0.021f), (0.419f, 0.027f), (0.445f, 0.027f), (0.452f, 0.021f), (0.462f, 0.021f), (0.469f, 0.026f), (0.5f, 0.024f), (0.52f, 0f));
                    Hilt(handle, -0.1f, 0.074f, 0.028f, 0.028f);
                    break;
                case "Spear":
                    name = "Shaft"; pole = true;
                    Leaf(steel, (1.2f, 0.012f, 0.022f), (1.225f, 0.016f, 0.024f), (1.27f, 0.038f, 0.024f), (1.31f, 0.036f, 0.022f), (1.37f, 0.025f, 0.02f), (1.43f, 0.012f, 0.014f), (1.47f, 0f, 0.002f));
                    Pole(handle, -0.35f, 1.19f, 0.015f);
                    Brass(handle, 8, (1.14f, 0.016f), (1.145f, 0.024f), (1.16f, 0.024f), (1.17f, 0.019f), (1.21f, 0.017f), (1.215f, 0f));
                    break;
                case "Glaive":
                    name = "Shaft"; pole = true;
                    Edge(steel, (1.08f, 0.018f, -0.018f, 0.024f), (1.12f, 0.03f, -0.034f, 0.024f), (1.18f, 0.044f, -0.056f, 0.024f), (1.24f, 0.05f, -0.062f, 0.023f), (1.30f, 0.054f, -0.052f, 0.022f), (1.35f, 0.056f, -0.028f, 0.019f), (1.39f, 0.052f, 0.006f, 0.014f), (1.42f, 0.04f, 0.04f, 0.002f));
                    steel.at = Matrix4x4.TRS(new Vector3(0f, 0.035f, 1.2f), Quaternion.Euler(-65f, 0f, 0f), Vector3.one); // the spur on the back
                    Leaf(steel, (0f, 0.022f, 0.02f), (0.03f, 0.014f, 0.016f), (0.07f, 0f, 0.002f));
                    Pole(handle, -0.4f, 1.07f, 0.016f);
                    Brass(handle, 8, (1.0f, 0.017f), (1.005f, 0.026f), (1.02f, 0.026f), (1.03f, 0.02f), (1.075f, 0.022f), (1.08f, 0.03f), (1.095f, 0.03f), (1.1f, 0f));
                    break;
                case "Hammer":
                    name = "Haft"; pole = true;
                    Rod(steel, 8, (0.885f, 0.026f), (0.9f, 0.014f), (0.9f, 0f)); // the haft's end cap, up to the tip
                    steel.at = Matrix4x4.TRS(new Vector3(0f, 0f, 0.8f), Quaternion.Euler(-90f, 0f, 0f), Vector3.one);
                    Rod(steel, 8, (-0.17f, 0f), (-0.17f, 0.078f), (-0.155f, 0.09f), (-0.105f, 0.09f), (-0.085f, 0.066f), (0.085f, 0.066f), (0.105f, 0.09f), (0.155f, 0.09f), (0.17f, 0.078f), (0.17f, 0f));
                    Pole(handle, -0.2f, 0.72f, 0.021f);
                    Brass(handle, 8, (0.69f, 0.022f), (0.7f, 0.034f), (0.735f, 0.034f), (0.74f, 0.022f));
                    handle.at = steel.at;
                    foreach (float y in new[] { -0.062f, 0.036f }) Brass(handle, 8, (y, 0.066f), (y, 0.073f), (y + 0.026f, 0.073f), (y + 0.026f, 0.066f));
                    break;
                case "Bomb": // on a short stick, so the fist holds something; the tip (where the lob starts) stays inside the ball
                    name = "Fuse";
                    var ball = new (float, float)[9];
                    for (int i = 0; i < 9; i++) ball[i] = (0.115f - 0.072f * Mathf.Cos(i * Mathf.PI / 8), 0.072f * Mathf.Sin(i * Mathf.PI / 8));
                    Tube(steel, 12, Round(ball), 0.3f, 0.3f, 0f, 1f, new[] { 0.9f, 0.5f }); // dark iron segments
                    Hilt(handle, -0.085f, 0.04f, 0.03f, 0.03f);
                    Brass(handle, 12, (0.105f, 0.071f), (0.106f, 0.076f), (0.124f, 0.076f), (0.125f, 0.071f));
                    handle.at = Matrix4x4.TRS(new Vector3(0f, 0f, 0.115f), Quaternion.Euler(-60f, 0f, 0f), Vector3.one);
                    Brass(handle, 8, (0.066f, 0.024f), (0.084f, 0.022f), (0.086f, 0.008f), (0.125f, 0.006f), (0.126f, 0f));
                    break;
                case "Banner": // upright (+Y): the spear head on top is the tint hook, the cloth hangs from a crossbar
                    name = "Pole"; pole = true;
                    handle.at = Matrix4x4.Rotate(Quaternion.Euler(-90f, 0f, 0f));
                    Pole(handle, -0.3f, 1.8f, 0.0175f);
                    Brass(handle, 8, (1.77f, 0.018f), (1.775f, 0.03f), (1.8f, 0.03f), (1.81f, 0.02f), (1.82f, 0f));
                    handle.at = Matrix4x4.TRS(new Vector3(0f, 1.755f, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
                    Tube(handle, 6, Round(new[] { (-0.04f, 0f), (-0.04f, 0.012f), (0.63f, 0.012f), (0.63f, 0f) }), 0f, 1f, 0.28f, 0.57f);
                    steel.at = Matrix4x4.Rotate(Quaternion.Euler(-90f, 0f, 0f) * Quaternion.Euler(0f, 0f, 90f)); // broad side to the player
                    Leaf(steel, (1.8f, 0.016f, 0.03f), (1.85f, 0.05f, 0.075f), (1.89f, 0.046f, 0.075f), (2f, 0f, 0.004f));
                    Part(root, Ronin7.Enemies.BannerCommander.FlagName, Save(Cloth()), Mat("EnemyBanner_Cloth", "Universal Render Pipeline/Unlit", ClothTexture()));
                    root.Find(Ronin7.Enemies.BannerCommander.FlagName).localPosition = new Vector3(0.32f, 1.2f, 0f);
                    break;
                default: return false;
            }
            Part(root, "Blade", Save(steel.Build("EW_" + weapon + "Blade")), AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/EnemySword_Blade.mat"));
            Part(root, name, Save(handle.Build("EW_" + weapon + "Handle")), pole ? PoleMaterial() : AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/EnemySword_Hilt.mat"));
            return true;
        }

        /// <summary>The sword's brass and cord, plus a band of brown wood for the long shafts.</summary>
        private static Material PoleMaterial() => Lit("EnemyPole_Shaft", Tex("EnemyPole_Wood", 256, 64, (u, v) =>
        {
            if (v < 0.23f) return u < 0.5f ? new Color(0.62f, 0.43f, 0.16f) : new Color(0.55f, 0.38f, 0.14f);
            if (v > 0.62f) return Diamonds(u, (v - 0.62f) / 0.38f);
            float grain = 0.5f + 0.5f * Mathf.Sin(v * 110f + 1.5f * Mathf.Sin(u * Mathf.PI * 4f));
            return Color.Lerp(new Color(0.3f, 0.17f, 0.09f), new Color(0.46f, 0.28f, 0.15f), grain);
        }));

        /// <summary>The rally banner, two-sided with a torn lower edge. Its origin sits low on the cloth: the rally cue stands a small copy on an ally's head.</summary>
        private static Mesh Cloth()
        {
            const float Half = 0.28f, Low = 0.23f, Top = 0.55f; const int Rows = 4;
            float[] torn = { -0.2f, -0.23f, -0.11f, -0.19f, -0.14f, -0.22f, -0.03f, -0.2f, -0.23f, -0.15f, -0.21f, -0.08f, -0.17f };
            var b = new MB(); int cols = torn.Length - 1;
            Vector3 P(int c, int r)
            {
                float u = c / (float)cols, y = Mathf.Lerp(Top, torn[c], r / (float)Rows);
                return new Vector3((u - 0.5f) * 2f * Half, y, (0.02f + 0.06f * (Top - y)) * Mathf.Sin(u * Mathf.PI * 4f));
            }
            Vector2 UV(Vector3 p) => new Vector2(p.x / (2f * Half) + 0.5f, (p.y + Low) / (Top + Low));
            for (int c = 0; c < cols; c++) for (int r = 0; r < Rows; r++)
            {
                Vector3 a = P(c, r + 1), d = P(c, r), e = P(c + 1, r), f = P(c + 1, r + 1);
                b.Quad(a, d, e, f, UV(a), UV(d), UV(e), UV(f)); b.Quad(f, e, d, a, UV(f), UV(e), UV(d), UV(a));
            }
            return b.Build("EW_BannerCloth");
        }

        /// <summary>Bone cloth (the signal is its brightness) with two dark chevrons pointing up: rally. Unlit, so the folds are painted.</summary>
        private static Texture2D ClothTexture() => Tex("EnemyBanner_Cloth", 128, 256, (u, v) =>
        {
            float x = Mathf.Abs(u - 0.5f), y = v + x * 0.45f;
            bool ink = v > 0.96f || (x < 0.3f && ((y > 0.70f && y < 0.80f) || (y > 0.50f && y < 0.60f)));
            var c = ink ? new Color(0.13f, 0.1f, 0.24f) : new Color(1f, 0.99f, 0.95f);
            float fold = 0.95f + 0.05f * Mathf.Sin(u * Mathf.PI * 4f), dirt = Mathf.Lerp(0.8f, 1f, Mathf.Clamp01(v / 0.25f + 0.12f * Mathf.Sin(u * 23f)));
            return c * (fold * dirt);
        });

        /// <summary>One cutting edge (-Y), a flat spine (+Y). Sections: z, spine y, edge y, thickness.</summary>
        private static void Edge(MB b, params (float z, float top, float edge, float th)[] s) => Loft(b, s.Length, i =>
        {
            var q = s[i]; float ridge = Mathf.Lerp(q.edge, q.top, 0.6f);
            return new[] { new Vector3(-q.th * 0.22f, q.top, q.z), new Vector3(-q.th * 0.5f, ridge, q.z), new Vector3(0f, q.edge, q.z), new Vector3(q.th * 0.5f, ridge, q.z), new Vector3(q.th * 0.22f, q.top, q.z), new Vector3(-q.th * 0.22f, q.top, q.z) };
        }, new[] { 1f, 0.62f, 0f, 0.62f, 1f, 0.97f });

        /// <summary>Two cutting edges round a middle ridge. Sections: z, half width, thickness.</summary>
        private static void Leaf(MB b, params (float z, float half, float th)[] s) => Loft(b, s.Length, i =>
        {
            var q = s[i];
            return new[] { new Vector3(0f, q.half, q.z), new Vector3(-q.th * 0.5f, 0f, q.z), new Vector3(0f, -q.half, q.z), new Vector3(q.th * 0.5f, 0f, q.z), new Vector3(0f, q.half, q.z) };
        }, new[] { 0f, 0.9f, 0f, 0.9f, 0f });

        private static void Loft(MB b, int n, System.Func<int, Vector3[]> ring, float[] v)
        {
            for (int i = 0; i + 1 < n; i++)
            {
                var a = ring(i); var c = ring(i + 1); float u0 = a[0].z * 5f, u1 = c[0].z * 5f;
                for (int j = 0; j + 1 < a.Length; j++) b.Quad(a[j], a[j + 1], c[j + 1], c[j], new Vector2(u0, v[j]), new Vector2(u0, v[j + 1]), new Vector2(u1, v[j + 1]), new Vector2(u1, v[j]));
            }
        }

        private static (float, float, float)[] Round((float z, float r)[] s) => System.Array.ConvertAll(s, q => (q.z, q.r, q.r));
        private static void Rod(MB b, int sides, params (float z, float r)[] s) => Tube(b, sides, Round(s), 0.3f, 0.3f, 0f, 1f, Facets); // one texel per facet: no mip blur far away
        private static void Brass(MB b, int sides, params (float z, float r)[] s) => Tube(b, sides, Round(s), 0.05f, 0.45f, 0.05f, 0.18f);
        private static void Wrap(MB b, float z0, float z1, float v0) => Tube(b, 8, new[] { (z0, Grip * 0.85f, Grip * 1.05f), (z1, Grip * 0.85f, Grip * 1.05f) }, z0 * WrapPerMetre, z1 * WrapPerMetre, v0, 0.98f);

        /// <summary>Cord-wrapped grip, brass pommel and an oval guard (half sizes gx, gy) at <paramref name="z1"/>.</summary>
        private static void Hilt(MB b, float z0, float z1, float gy, float gx)
        {
            Wrap(b, z0, z1, 0.27f);
            Brass(b, 8, (z0 - 0.018f, 0f), (z0 - 0.017f, 0.016f), (z0 - 0.002f, 0.021f), (z0 + 0.004f, 0.017f));
            Tube(b, 10, new[] { (z1 - 0.001f, 0.014f, 0.017f), (z1 - 0.001f, gx, gy), (z1 + 0.007f, gx, gy), (z1 + 0.013f, 0.013f, 0.019f), (z1 + 0.016f, 0f, 0f) }, 0.05f, 0.45f, 0.05f, 0.18f);
        }

        /// <summary>Wooden shaft from z0 to z1 with a cord-wrapped grip at the fist and a brass butt.</summary>
        private static void Pole(MB b, float z0, float z1, float r)
        {
            foreach (var (a, c) in new[] { (z0, -0.1f), (0.13f, z1) }) Tube(b, 8, new[] { (a, r, r), (c, r, r) }, a * 2f, c * 2f, 0.28f, 0.57f);
            Wrap(b, -0.1f, 0.13f, 0.66f);
            foreach (float z in new[] { -0.105f, 0.125f }) Brass(b, 8, (z, r), (z + 0.001f, r + 0.006f), (z + 0.01f, r + 0.006f), (z + 0.011f, r));
            Brass(b, 8, (z0 - 0.012f, 0f), (z0, r + 0.004f), (z0 + 0.03f, r + 0.006f), (z0 + 0.034f, r));
        }
    }
}
