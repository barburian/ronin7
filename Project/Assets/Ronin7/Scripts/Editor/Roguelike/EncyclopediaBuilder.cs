using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ronin7.Core;
using Ronin7.Enemies;
using Ronin7.Flow;
using Ronin7.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Entry = Ronin7.Flow.EncyclopediaData.Entry;

namespace Ronin7.EditorTools
{
    /// <summary>N8: one menu makes the encyclopedia again: data from the spawn table and pictures of every enemy, boss and weapon from
    /// their prefabs. Run it after a balance change or new models. Sector pictures are screenshots of the running game: put a new
    /// one over <c>Art/Encyclopedia/&lt;sector&gt;.png</c>.</summary>
    public static class EncyclopediaBuilder
    {
        internal const string PictureFolder = "Assets/Ronin7/Art/Encyclopedia";
        private const string DataPath = "Assets/Ronin7/Resources/" + EncyclopediaData.ResourcePath + ".asset";
        private const string TablePath = "Assets/Ronin7/Data/Roguelike/EnemySpawnTable.asset";
        private const int Size = 256;
        private static readonly string[] FromFront = { "EW_Banner", "EW_Crossbow", "EW_Shield" }; // flat ones, edge-on from the side

        [MenuItem("Tools/Space Samurai/Roguelike/Build Encyclopedia (data + pictures)", priority = 523)]
        public static void Build()
        {
            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>(TablePath);
            EditorUtil.EnsureFolder(PictureFolder);
            foreach (var e in table.trash.Where(e => e.weight > 0)) Body(e.definition.name, e.prefab, e.mainHand, e.offHand);
            foreach (var b in table.bosses) Body(b.definition.name, b.prefab, b.mainHand, null);
            foreach (var w in Kits(table)) Model(w.name, w.prefab, FromFront.Contains(w.name) ? new Vector3(0f, 0.25f, 1f) : new Vector3(1f, 0.25f, 0f));
            var cards = Resources.Load<WeaponCardModels>(WeaponCardModels.ResourcePath);
            for (int i = 0; i < WeaponSelectPanel.CardIds.Length; i++)
                if (!WeaponId.ComingSoon(WeaponSelectPanel.CardIds[i])) Model(WeaponSelectPanel.CardIds[i], cards.Get(i), Vector3.back);
            AssetDatabase.Refresh();
            foreach (string file in Directory.GetFiles(PictureFolder, "*.png")) Import(file.Replace('\\', '/'));

            var data = AssetDatabase.LoadAssetAtPath<EncyclopediaData>(DataPath);
            if (data == null) AssetDatabase.CreateAsset(data = ScriptableObject.CreateInstance<EncyclopediaData>(), DataPath);
            Fill(data, table);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Everything a player can meet. Weight 0 = retired; claws and the like are part of a body, so they have no entry.</summary>
        internal static void Fill(EncyclopediaData data, EnemySpawnTable table)
        {
            var trash = table.trash.Where(e => e.weight > 0).ToArray();
            float Damage(EnemySpawnTable.Entry e) => e.prefab.GetComponent<SupportDrone>() != null ? 0f : e.definition.damage * (e.fixedKit && e.mainHand != null ? e.mainHand.damage : 1f);
            float health = trash.Max(e => e.definition.maxHealth), speed = trash.Max(e => e.definition.moveSpeed), damage = trash.Max(Damage);
            data.enemies = trash.Select(e => Make(e.definition.name, e.definition.maxHealth / health, e.definition.moveSpeed / speed,
                Damage(e) / damage, Weakness(e.prefab, e.definition))).ToArray();
            // Same scale as the enemies; a boss's health is its place in the run (RunScaling), far past the end of that bar.
            data.bosses = table.bosses.OrderBy(b => b.sector).Select(b => Make(b.definition.name, 1f, b.definition.moveSpeed / speed,
                b.definition.damage * (b.mainHand != null ? b.mainHand.damage : 1f) / damage,
                Weakness(b.prefab, new[] { b.definition }.Concat(b.phases ?? new EnemyDefinition[0]).ToArray()))).ToArray();
            data.sectors = table.sectors.Select(s => Make(s.id.ToString())).ToArray();
            data.weapons = WeaponSelectPanel.CardIds.Where(id => !WeaponId.ComingSoon(id)).Select(id => Make(id)).ToArray();
            data.enemyWeapons = Kits(table).Select(w => Make(w.name)).ToArray();
        }

        private static IEnumerable<EnemyWeaponDefinition> Kits(EnemySpawnTable table) =>
            table.kits.SelectMany(k => new[] { k.main, k.off })
                .Concat(table.trash.Where(e => e.weight > 0).SelectMany(e => new[] { e.mainHand, e.offHand }))
                .Concat(table.bosses.Select(b => b.mainHand)).Where(w => w != null && w.prefab != null).Distinct();

        private static Entry Make(string id, float health = 0f, float speed = 0f, float damage = 0f, string weakness = "") => new Entry
        {
            id = id, health = health, speed = Mathf.Min(1f, speed), damage = Mathf.Min(1f, damage), weakness = weakness,
            picture = AssetDatabase.LoadAssetAtPath<Sprite>($"{PictureFolder}/{id}.png"),
        };

        /// <summary>Every phase's own answer, once. The drone's hint is for fighting its ally, not the drone.</summary>
        private static string Weakness(GameObject prefab, params EnemyDefinition[] phases)
        {
            string own = prefab.GetComponent<Enemy>().TeachHint;
            return own ?? string.Join("\n", phases.Where(p => p.weakness != WeaknessKind.Linchpin).Select(p => WeaknessTeach.Hint(p.weakness)).Where(h => h != "").Distinct());
        }

        private static void Import(string path)
        {
            var im = (TextureImporter)AssetImporter.GetAtPath(path);
            if (im.textureType == TextureImporterType.Sprite && im.maxTextureSize == Size) return;
            im.textureType = TextureImporterType.Sprite;
            im.spriteImportMode = SpriteImportMode.Single;
            im.alphaIsTransparency = true;
            im.mipmapEnabled = true; // read from a metre away
            im.maxTextureSize = Size;
            im.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = Size, format = TextureImporterFormat.ASTC_6x6 });
            im.SaveAndReimport();
        }

        private static void Body(string id, GameObject prefab, EnemyWeaponDefinition main, EnemyWeaponDefinition off) => Shoot(id, Vector3.Normalize(new Vector3(0.45f, 0.12f, 1f)), scene =>
        {
            var go = Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var (kit, socket) in new[] { (main, EnemyWeaponDefinition.MainSocket), (off, EnemyWeaponDefinition.OffSocket) })
            {
                var hand = go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == socket);
                if (kit != null && kit.prefab != null && hand != null) kit.Attach(hand);
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (r.name.StartsWith("WeakMark")) r.enabled = false; // a fight shows them, not a portrait
            var walk = go.GetComponent<NpcWalkAnimator>();
            if (walk != null) // the arms are modelled held out; the game lowers them the same way
            {
                float down = new SerializedObject(walk).FindProperty("armsDownDegrees").floatValue;
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    if (t.name == NpcWalkAnimator.ArmRBoneName || t.name == NpcWalkAnimator.ArmLBoneName)
                        t.localRotation = Quaternion.AngleAxis(t.name == NpcWalkAnimator.ArmRBoneName ? -down : down, Vector3.forward) * t.localRotation;
            }
            return go;
        });

        private static void Model(string id, GameObject prefab, Vector3 from) => Shoot(id, from.normalized, scene =>
        {
            var go = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            SceneManager.MoveGameObjectToScene(go, scene);
            return go;
        });

        /// <summary>One picture on a clear background: the same shot on black and on white gives the alpha, whatever a shader writes there.</summary>
        private static void Shoot(string id, Vector3 from, System.Func<Scene, GameObject> make)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = make(scene);
                go.SetActive(true);
                var parts = go.GetComponentsInChildren<Renderer>().Where(r => r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer)).ToArray();
                Bounds box = parts[0].bounds;
                foreach (var r in parts) box.Encapsulate(r.bounds);
                foreach (var (dir, power) in new[] { (from, 1.6f), (Quaternion.Euler(0f, 100f, 0f) * from, 1.1f), (Vector3.up, 0.6f) })
                {
                    var light = new GameObject("Light").AddComponent<Light>();
                    light.type = LightType.Directional;
                    light.intensity = power;
                    light.transform.rotation = Quaternion.LookRotation(-dir);
                    SceneManager.MoveGameObjectToScene(light.gameObject, scene);
                }
                var cam = new GameObject("Camera").AddComponent<Camera>();
                SceneManager.MoveGameObjectToScene(cam.gameObject, scene);
                cam.scene = scene;
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.transform.rotation = Quaternion.LookRotation(-from);
                Vector3 e = box.extents, right = cam.transform.right, up = cam.transform.up;
                float Half(Vector3 axis) => Mathf.Abs(axis.x) * e.x + Mathf.Abs(axis.y) * e.y + Mathf.Abs(axis.z) * e.z;
                cam.orthographicSize = Mathf.Max(Half(right), Half(up)) * 1.04f;
                cam.transform.position = box.center + from * 10f;
                cam.farClipPlane = 30f;
                cam.backgroundColor = Color.black;
                var dark = EditorUtil.RenderToTexture(cam, Size * 2, Size * 2);
                cam.backgroundColor = Color.white;
                var light2 = EditorUtil.RenderToTexture(cam, Size * 2, Size * 2);
                int x0 = Size * 2, x1 = 0, y0 = Size * 2, y1 = 0;
                Color[] b = dark.GetPixels(), w = light2.GetPixels();
                for (int i = 0; i < b.Length; i++)
                {
                    float a = Mathf.Clamp01(1f - (w[i].g - b[i].g));
                    if (a < 0.02f) { b[i] = Color.clear; continue; }
                    b[i] = new Color(b[i].r / a, b[i].g / a, b[i].b / a, a);
                    int x = i % (Size * 2), y = i / (Size * 2);
                    x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                }
                // Only the object itself: a long weapon then fills the wide tile, a tall body its height.
                var cut = new Texture2D(x1 - x0 + 1, y1 - y0 + 1, TextureFormat.RGBA32, false);
                for (int y = y0; y <= y1; y++) cut.SetPixels(0, y - y0, cut.width, 1, new System.ArraySegment<Color>(b, y * Size * 2 + x0, cut.width).ToArray());
                File.WriteAllBytes($"{PictureFolder}/{id}.png", cut.EncodeToPNG());
                foreach (var t in new[] { dark, light2, cut }) Object.DestroyImmediate(t);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
