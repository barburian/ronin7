using System.Collections.Generic;
using System.Linq;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;
using Rules = Ronin7.Core.SectorMechanicRules;
using Kind = Ronin7.Core.SectorMechanic;

namespace Ronin7.World
{
    /// <summary>A18.7: the running mechanic of one fight room (steam vents, scan beam or pollen clouds). Built at
    /// runtime under the arena root, all visuals are primitives on one shared unlit material per colour (no MPB: keeps the SRP batcher), no colliders, no
    /// lights, nothing covers the view. Positions are arena-local. Every hazard shows a floor cue before it acts.
    /// Hazard damage is <see cref="DamageType.Status"/>: no flinch, no posture, no PlayerHit.</summary>
    public partial class SectorHazards : MonoBehaviour
    {
        private static readonly Color GrateIdle = new(0.16f, 0.14f, 0.13f), GrateWarn = new(3f, 2.2f, 0.4f), Steam = new(1.6f, 1.7f, 1.8f);
        private static readonly Color BeamColor = new(3f, 1.4f, 0.1f), BeamCaught = new(3f, 0.25f, 0.2f), LaneColor = new(1.2f, 0.55f, 0.05f); // amber: the Program room is all cyan
        private static readonly Color PollenFloor = new(0.22f, 0.5f, 0.08f), PollenMote = new(0.75f, 1.6f, 0.55f); // pale green: yellow reads as an enemy projectile
        private const int Jets = 4, Motes = 6;

        private Kind kind;
        private float halfExtent, startTime;

        // vents
        private readonly Vector3[] centres = new Vector3[Mathf.Max(Rules.VentCount, Rules.CloudCount)];
        private Renderer[] plates;
        private GameObject[] jets;
        private VentPhase[] phases;
        private int[] burstDone;

        // beam
        private GameObject beam, lane;
        private Renderer[] beamParts;
        private float sweepStart = Rules.BeamStartDelay;
        private float lastBeamZ;
        private int sweeps;
        private bool caught;

        // pollen
        private Transform[] clouds;
        private readonly Vector3[] velocity = new Vector3[Rules.CloudCount];
        private float nextTick = Rules.PollenWarmup, lastT;

        // cold: braziers sit in centres[0..BrazierCount)
        private Transform frost;
        private Renderer frostDisc;
        private Health player;
        private float chill;
        private bool warned;

        internal float ChillLevel => chill;

        // bones: a pooled mark + ribs per site; boneStart < 0 = free
        private GameObject[] boneSites, ribs;
        private Vector3[] bonePos;
        private float[] boneStart;
        private VentPhase[] bonePhase;

        // crystals: centres[0..CrystalCount); crystalStart < 0 = intact
        private GameObject[] crystalBody, blastRing;
        private float[] crystalStart;
        private VentPhase[] crystalPhase;

        internal bool CrystalIntact(int i) => crystalStart[i] < 0f;

        internal int LiveBoneSites { get { int n = 0; if (boneStart != null) foreach (float s in boneStart) if (s >= 0f) n++; return n; } }

        /// <summary>The room's hazards, or null when <see cref="Rules.IsActive"/> says there are none.</summary>
        public static SectorHazards TrySpawn(Transform arena, SectorId sector, RoomKind room, int depth, float halfExtent, uint seed)
        {
            if (!Rules.IsActive(sector, room, depth)) return null;
            var go = new GameObject("SectorHazards");
            go.transform.SetParent(arena, false);
            var h = go.AddComponent<SectorHazards>();
            h.Build(Rules.For(sector), halfExtent, seed);
            return h;
        }

        internal void Build(Kind mechanic, float half, uint seed)
        {
            kind = mechanic;
            halfExtent = half;
            startTime = Time.time;
            var rng = new RunRng(seed);
            if (kind == Kind.SteamVents) BuildVents(ref rng);
            else if (kind == Kind.ScanBeam) BuildBeam();
            else if (kind == Kind.Pollen) BuildClouds(ref rng);
            else if (kind == Kind.Cold) BuildCold(ref rng);
            else if (kind == Kind.Bones) BuildBones();
            else if (kind == Kind.Crystals) BuildCrystals(ref rng);
            else if (kind == Kind.Bounty) BuildBounty(rng);
            else if (kind == Kind.Tide) BuildTide();
            else BuildMolten(rng);
        }

        internal Vector3 Centre(int i) => centres[i];

        private void BuildVents(ref RunRng rng)
        {
            plates = new Renderer[Rules.VentCount];
            jets = new GameObject[Rules.VentCount];
            phases = new VentPhase[Rules.VentCount];
            burstDone = new int[Rules.VentCount];
            float d = halfExtent * 0.45f;
            for (int i = 0; i < Rules.VentCount; i++)
            {
                centres[i] = new Vector3((i & 1) == 0 ? -d : d, 0f, i < 2 ? d : -d)
                             + new Vector3(rng.NextFloat() - 0.5f, 0f, rng.NextFloat() - 0.5f);
                plates[i] = Part(PrimitiveType.Cylinder, transform, centres[i] + Vector3.up * 0.015f,
                    new Vector3(Rules.VentRadius * 2f, 0.01f, Rules.VentRadius * 2f), GrateIdle);
                for (int s = -1; s <= 1; s++) // slats: it reads as a grate even while idle
                    Part(PrimitiveType.Cube, transform, centres[i] + new Vector3(0f, 0.03f, s * 0.45f),
                        new Vector3(Rules.VentRadius * 1.5f, 0.012f, 0.08f), Color.black);
                jets[i] = new GameObject("Jets");
                jets[i].transform.SetParent(transform, false);
                jets[i].transform.localPosition = centres[i];
                for (int j = 0; j < Jets; j++) // thin columns below eye height: the burst never hides the room
                    Part(PrimitiveType.Cylinder, jets[i].transform, Quaternion.Euler(0f, j * 360f / Jets, 0f) * new Vector3(0.45f, 0.5f, 0f),
                        new Vector3(0.12f, 0.5f, 0.12f), Steam);
                jets[i].SetActive(false);
            }
        }

        private void BuildBeam()
        {
            beam = new GameObject("ScanBeam");
            beam.transform.SetParent(transform, false);
            beamParts = new[]
            {
                Part(PrimitiveType.Cube, beam.transform, new Vector3(0f, 0.03f, 0f), new Vector3(halfExtent, 0.02f, Rules.BeamHalfWidth * 2f), BeamColor),
                Part(PrimitiveType.Cube, beam.transform, new Vector3(0f, 1f, 0f), new Vector3(halfExtent, 0.06f, 0.06f), BeamColor),
            };
            lane = new GameObject("ScanLane"); // the two edges of the half about to be swept
            lane.transform.SetParent(transform, false);
            for (int s = -1; s <= 1; s += 2)
                Part(PrimitiveType.Cube, lane.transform, new Vector3(s * halfExtent * 0.5f, 0.02f, 0f), new Vector3(0.15f, 0.012f, halfExtent * 2f), LaneColor);
            beam.SetActive(false);
            lane.SetActive(false);
        }

        private void BuildClouds(ref RunRng rng)
        {
            clouds = new Transform[Rules.CloudCount];
            float d = halfExtent * 0.5f;
            for (int i = 0; i < Rules.CloudCount; i++)
            {
                centres[i] = i == 0 ? new Vector3(-d, 0f, d) : i == 1 ? new Vector3(d, 0f, d) : new Vector3(0f, 0f, -d);
                velocity[i] = Quaternion.Euler(0f, rng.NextFloat() * 360f, 0f) * Vector3.forward * Rules.CloudSpeed;
                clouds[i] = new GameObject("PollenCloud").transform;
                clouds[i].SetParent(transform, false);
                clouds[i].localPosition = centres[i];
                Part(PrimitiveType.Cylinder, clouds[i], Vector3.up * (0.012f + i * 0.002f),
                    new Vector3(Rules.CloudRadius * 2f, 0.008f, Rules.CloudRadius * 2f), PollenFloor);
                for (int m = 0; m < Motes; m++) // specks, not a solid ball: the view stays clear inside
                {
                    Vector3 p = Quaternion.Euler(0f, m * 360f / Motes, 0f) * new Vector3(Rules.CloudRadius * (m % 2 == 0 ? 0.8f : 0.45f), 0f, 0f);
                    p.y = 0.35f + 0.22f * m;
                    Part(PrimitiveType.Sphere, clouds[i], p, Vector3.one * 0.07f, PollenMote);
                }
                clouds[i].localScale = new Vector3(0.2f, 1f, 0.2f);
            }
        }

        private void BuildCold(ref RunRng rng)
        {
            float d = halfExtent * 0.55f;
            for (int i = 0; i < Rules.BrazierCount; i++)
            {
                centres[i] = new Vector3(i == 0 ? -d : d, 0f, i == 0 ? d : -d) + new Vector3(rng.NextFloat() - 0.5f, 0f, rng.NextFloat() - 0.5f);
                Part(PrimitiveType.Cylinder, transform, centres[i] + Vector3.up * 0.012f,
                    new Vector3(Rules.BrazierRadius * 2f, 0.008f, Rules.BrazierRadius * 2f), Res("WarmRing")); // the warm area, on the floor
                Part(PrimitiveType.Cylinder, transform, centres[i] + Vector3.up * 0.45f, new Vector3(0.5f, 0.45f, 0.5f), Res("BrazierStone"));
                Part(PrimitiveType.Sphere, transform, centres[i] + Vector3.up * 1.1f, new Vector3(0.4f, 0.55f, 0.4f), Res("BrazierFlame"));
            }
            frost = new GameObject("Frost").transform; // a ring at the player's feet that grows as the chill builds
            frost.SetParent(transform, false);
            frostDisc = Part(PrimitiveType.Cylinder, frost, Vector3.up * 0.02f, new Vector3(1f, 0.008f, 1f), Res("Frost"));
            frost.gameObject.SetActive(false);
        }

        private void BuildBones()
        {
            boneSites = new GameObject[Rules.BoneSites];
            ribs = new GameObject[Rules.BoneSites];
            bonePos = new Vector3[Rules.BoneSites];
            boneStart = new float[Rules.BoneSites];
            bonePhase = new VentPhase[Rules.BoneSites];
            for (int i = 0; i < Rules.BoneSites; i++)
            {
                boneStart[i] = -1f;
                boneSites[i] = new GameObject("BoneSite");
                boneSites[i].transform.SetParent(transform, false);
                Part(PrimitiveType.Cylinder, boneSites[i].transform, Vector3.up * (0.014f + i * 0.001f),
                    new Vector3(Rules.BoneRadius * 2f, 0.008f, Rules.BoneRadius * 2f), Res("BoneMark")); // where the ribs will come up
                ribs[i] = new GameObject("Ribs");
                ribs[i].transform.SetParent(boneSites[i].transform, false);
                for (int r = 0; r < 5; r++) // thin spikes leaning out: nothing reaches eye height
                {
                    Quaternion yaw = Quaternion.Euler(0f, r * 72f, 0f);
                    Transform rib = Part(PrimitiveType.Cube, ribs[i].transform, yaw * new Vector3(0.5f, 0.4f, 0f),
                        new Vector3(0.07f, 0.9f, 0.07f), Res("Rib")).transform;
                    rib.localRotation = yaw * Quaternion.Euler(0f, 0f, -20f);
                }
                boneSites[i].SetActive(false);
            }
        }

        private void BuildCrystals(ref RunRng rng)
        {
            crystalBody = new GameObject[Rules.CrystalCount];
            blastRing = new GameObject[Rules.CrystalCount];
            crystalStart = new float[Rules.CrystalCount];
            crystalPhase = new VentPhase[Rules.CrystalCount];
            float d = halfExtent * 0.5f;
            for (int i = 0; i < Rules.CrystalCount; i++)
            {
                crystalStart[i] = -1f;
                centres[i] = new Vector3((i & 1) == 0 ? -d : d, 0f, i < 2 ? d : -d) + new Vector3(rng.NextFloat() - 0.5f, 0f, rng.NextFloat() - 0.5f);
                Renderer body = Part(PrimitiveType.Cube, transform, centres[i] + Vector3.up * 0.55f, new Vector3(0.35f, 1.1f, 0.35f), Res("Crystal"));
                body.transform.localRotation = Quaternion.Euler(8f, 45f + i * 30f, 0f);
                body.GetComponent<MeshFilter>().sharedMesh = CrystalMesh(body.transform.localScale);
                body.gameObject.AddComponent<BoxCollider>(); // solid, no Health: the blade's world hit (SwordWorldHit) is the strike
                crystalBody[i] = body.gameObject;
                blastRing[i] = Part(PrimitiveType.Cylinder, transform, centres[i] + Vector3.up * (0.014f + i * 0.001f),
                    new Vector3(Rules.CrystalBlastRadius * 2f, 0.008f, Rules.CrystalBlastRadius * 2f), Res("BlastRing")).gameObject;
                blastRing[i].SetActive(false);
            }
        }

        private static Mesh crystalMesh;

        /// <summary>N0-5: five leaning six-sided spikes instead of a plain block, inside a part of <paramref name="scale"/> whose
        /// middle is <c>scale.y / 2</c> above the floor. The material is unlit: U picks how bright a face is, V rises from foot to tip.</summary>
        internal static Mesh CrystalMesh(Vector3 scale)
        {
            if (crystalMesh != null) return crystalMesh;
            var pos = new List<Vector3>();
            var uv = new List<Vector2>();
            foreach (var (foot, lean, turn, r, h) in new[] { (0f, 0f, 0f, 0.15f, 1.2f), (0.1f, 16f, 40f, 0.1f, 0.85f), (0.1f, 20f, 160f, 0.09f, 0.7f), (0.12f, 24f, 250f, 0.08f, 0.55f), (0.13f, 30f, 320f, 0.06f, 0.4f) })
            {
                Quaternion way = Quaternion.Euler(0f, turn, 0f), tilt = way * Quaternion.Euler(lean, 0f, 0f);
                Vector3 At(int side, float y, float radius) => way * Vector3.forward * foot + tilt * (Quaternion.Euler(0f, side * 60f, 0f) * Vector3.forward * radius + Vector3.up * y);
                void Tri(Vector3 a, Vector3 b, Vector3 c, float va, float vb, float vc)
                {
                    float light = 0.5f + 0.5f * Vector3.Dot(Vector3.Cross(b - a, c - a).normalized, new Vector3(0.5f, 0.6f, -0.62f));
                    foreach (var (p, v) in new[] { (a, va), (b, vb), (c, vc) })
                    {
                        pos.Add(new Vector3(p.x / scale.x, p.y / scale.y - 0.5f, p.z / scale.z));
                        uv.Add(new Vector2(Mathf.Lerp(0.05f, 0.95f, light), v));
                    }
                }
                for (int s = 0; s < 6; s++)
                {
                    Vector3 a = At(s, 0f, r * 0.8f), b = At(s + 1, 0f, r * 0.8f), c = At(s, h * 0.72f, r), d = At(s + 1, h * 0.72f, r);
                    Tri(a, c, b, 0.02f, 0.72f, 0.02f);
                    Tri(b, c, d, 0.02f, 0.72f, 0.72f);
                    Tri(c, At(0, h, 0f), d, 0.72f, 0.98f, 0.72f);
                }
            }
            crystalMesh = new Mesh { name = "Ronin7_Crystal", hideFlags = HideFlags.DontSave };
            crystalMesh.SetVertices(pos);
            crystalMesh.SetUVs(0, uv);
            crystalMesh.SetTriangles(Enumerable.Range(0, pos.Count).ToArray(), 0);
            crystalMesh.RecalculateNormals();
            crystalMesh.RecalculateBounds();
            return crystalMesh;
        }

        /// <summary>The blade struck world geometry at <paramref name="world"/>: lights the fuse of an intact crystal there.</summary>
        internal void OnSwordHit(Vector3 world)
        {
            Vector3 p = transform.InverseTransformPoint(world);
            if (p.y > 1.6f) return;
            for (int i = 0; i < Rules.CrystalCount; i++)
            {
                if (crystalStart[i] >= 0f || !Inside(p, centres[i], Rules.CrystalHitRadius)) continue;
                crystalStart[i] = lastT;
                crystalPhase[i] = VentPhase.Warn;
                crystalBody[i].GetComponent<Renderer>().sharedMaterial = Res("CrystalHot");
                blastRing[i].GetComponent<Renderer>().sharedMaterial = Res("BlastRing");
                blastRing[i].SetActive(true);
                return;
            }
        }

        private void OnSwordWorldHit(SwordWorldHit e)
        {
            if (kind == Kind.Crystals) OnSwordHit(e.Point);
        }

        /// <summary>An enemy died at <paramref name="world"/>: mark the spot, ribs in <see cref="Rules.BoneDelay"/> s.</summary>
        internal void OnEnemyDied(Vector3 world)
        {
            int pick = 0;
            for (int i = 0; i < Rules.BoneSites; i++)
            {
                if (boneStart[i] < 0f) { pick = i; break; }
                if (boneStart[i] < boneStart[pick]) pick = i;
            }
            Vector3 p = transform.InverseTransformPoint(world);
            bonePos[pick] = new Vector3(p.x, 0f, p.z);
            boneStart[pick] = lastT;
            bonePhase[pick] = VentPhase.Warn;
            boneSites[pick].transform.localPosition = bonePos[pick];
            boneSites[pick].SetActive(true);
            ribs[pick].SetActive(false);
        }

        internal void OnEntityDied(EntityDied e)
        {
            if (e.Entity != null && e.Entity.TryGetComponent(out CharacterController _)) { gameObject.SetActive(false); return; } // player dead: the hazards stop
            if (kind == Kind.Bones && e.Entity != null && e.Entity.TryGetComponent(out Enemy _)) OnEnemyDied(e.Entity.transform.position);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<EntityDied>(OnEntityDied);
            EventBus.Subscribe<SwordWorldHit>(OnSwordWorldHit);
        }

        private static Renderer Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Color colour) =>
            Part(type, parent, pos, scale, Mat(colour));

        private static Renderer Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            var collider = go.GetComponent<Collider>();
            if (Application.isPlaying) Destroy(collider); else DestroyImmediate(collider);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sharedMaterial = material;
            return r;
        }

        private static readonly Dictionary<string, Material> Loaded = new();

        /// <summary>13B hazards: a serialized material from Resources/SectorHazards (made by SectorHazardMaterials).</summary>
        private static Material Res(string name)
        {
            if (Loaded.TryGetValue(name, out Material m) && m != null) return m;
            return Loaded[name] = Resources.Load<Material>("SectorHazards/" + name);
        }

        private static readonly Dictionary<Color, Material> Mats = new();

        /// <summary>One shared unlit material per hazard colour: a handful in all, and they batch.</summary>
        private static Material Mat(Color c)
        {
            if (Mats.TryGetValue(c, out Material m) && m != null) return m;
            m = new Material(VrUiMaterials.SharedUnlit) { name = "SectorHazard_" + ColorUtility.ToHtmlStringRGB(c) };
            m.SetColor("_BaseColor", c);
            m.SetColor("_Color", c);
            return Mats[c] = m;
        }

        private void Update()
        {
            Camera cam = Camera.main;
            Vector3 head = cam != null ? transform.InverseTransformPoint(cam.transform.position) : new Vector3(0f, 1.6f, 0f);
            Tick(Time.time - startTime, head, Health.Active);
        }

        /// <summary>One step at <paramref name="t"/> s into the room. The player is the Health with a
        /// CharacterController (as MeleeAttacker.FindPlayer), located by the head, not the rig root.</summary>
        internal void Tick(float t, Vector3 head, IReadOnlyList<Health> targets)
        {
            if (kind == Kind.SteamVents) TickVents(t, head, targets);
            else if (kind == Kind.ScanBeam) TickBeam(t, head, targets);
            else if (kind == Kind.Pollen) TickClouds(t, head, targets);
            else if (kind == Kind.Cold) TickCold(t, head, targets);
            else if (kind == Kind.Bones) TickBones(t, head, targets);
            else if (kind == Kind.Crystals) TickCrystals(t, head, targets);
            else if (kind == Kind.Bounty) TickBounty(t, targets);
            else if (kind == Kind.Tide) TickTide(t, head, targets);
            else TickMolten(t, head, targets);
            lastT = t;
        }

        private void TickVents(float t, Vector3 head, IReadOnlyList<Health> targets)
        {
            for (int i = 0; i < Rules.VentCount; i++)
            {
                VentPhase phase = Rules.Vent(t, i, out int cycle);
                if (phase != phases[i])
                {
                    phases[i] = phase;
                    plates[i].sharedMaterial = Mat(phase == VentPhase.Idle ? GrateIdle : GrateWarn);
                    jets[i].SetActive(phase == VentPhase.Burst);
                }
                if (phase != VentPhase.Burst || burstDone[i] > cycle) continue;
                burstDone[i] = cycle + 1;
                Blast(centres[i], Rules.VentRadius, Rules.VentDamage, head, targets);
            }
        }

        private void TickClouds(float t, Vector3 head, IReadOnlyList<Health> targets)
        {
            float dt = Mathf.Max(0f, t - lastT), limit = halfExtent - Rules.CloudRadius;
            float grow = Mathf.Clamp(t / Rules.PollenWarmup, 0.2f, 1f);
            bool tick = t >= nextTick;
            if (tick) nextTick = t + Rules.PollenTick;
            for (int i = 0; i < Rules.CloudCount; i++)
            {
                Vector3 p = centres[i] + velocity[i] * dt;
                if (Mathf.Abs(p.x) > limit) velocity[i].x = -Mathf.Sign(p.x) * Mathf.Abs(velocity[i].x);
                if (Mathf.Abs(p.z) > limit) velocity[i].z = -Mathf.Sign(p.z) * Mathf.Abs(velocity[i].z);
                centres[i] = new Vector3(Mathf.Clamp(p.x, -limit, limit), 0f, Mathf.Clamp(p.z, -limit, limit));
                clouds[i].localPosition = centres[i];
                clouds[i].localScale = new Vector3(grow, 1f, grow);
            }
            if (!tick) return;
            // Each body is hit at most once per tick, however many clouds overlap it.
            for (int h = targets.Count - 1; h >= 0; h--)
            {
                if (h >= targets.Count) continue;
                Health hp = targets[h];
                if (hp == null || !hp.IsAlive) continue;
                bool player = hp.TryGetComponent(out CharacterController _);
                if (!player && !hp.TryGetComponent(out Enemy _)) continue;
                Vector3 at = player ? head : transform.InverseTransformPoint(hp.transform.position);
                for (int i = 0; i < Rules.CloudCount; i++)
                {
                    if (!Inside(at, centres[i], Rules.CloudRadius)) continue;
                    if (player) Damage(hp, Rules.PollenDamage);
                    else hp.Heal(Rules.PollenHeal);
                    break;
                }
            }
        }

        private void TickBones(float t, Vector3 head, IReadOnlyList<Health> targets)
        {
            for (int i = 0; i < Rules.BoneSites; i++)
            {
                if (boneStart[i] < 0f) continue;
                VentPhase phase = Rules.Fuse(t - boneStart[i], Rules.BoneDelay, Rules.BoneShow);
                if (phase == bonePhase[i]) continue;
                bonePhase[i] = phase;
                if (phase == VentPhase.Idle) { boneStart[i] = -1f; boneSites[i].SetActive(false); continue; }
                ribs[i].SetActive(true);
                Blast(bonePos[i], Rules.BoneRadius, Rules.BoneDamage, head, targets); // may kill: a new site starts at once
            }
        }

        private void TickCrystals(float t, Vector3 head, IReadOnlyList<Health> targets)
        {
            for (int i = 0; i < Rules.CrystalCount; i++)
            {
                if (crystalStart[i] < 0f) continue;
                float since = t - crystalStart[i];
                if (Rules.CrystalBack(since))
                {
                    crystalStart[i] = -1f;
                    crystalBody[i].GetComponent<Renderer>().sharedMaterial = Res("Crystal");
                    crystalBody[i].SetActive(true);
                    continue;
                }
                VentPhase phase = Rules.Fuse(since, Rules.CrystalFuse, Rules.CrystalFlash);
                if (phase == crystalPhase[i]) continue;
                crystalPhase[i] = phase;
                if (phase == VentPhase.Idle) { blastRing[i].SetActive(false); continue; }
                crystalBody[i].SetActive(false);
                blastRing[i].GetComponent<Renderer>().sharedMaterial = Res("CrystalHot"); // the flash, on the floor only
                Blast(centres[i], Rules.CrystalBlastRadius, Rules.CrystalDamage, head, targets);
            }
        }

        private void TickCold(float t, Vector3 head, IReadOnlyList<Health> targets)
        {
            bool warm = false;
            for (int i = 0; i < Rules.BrazierCount; i++) warm |= Inside(head, centres[i], Rules.BrazierRadius);
            chill = Rules.Chill(chill, Mathf.Max(0f, t - lastT), warm, out bool bite);

            bool show = chill > 0.05f, high = chill >= Rules.ChillWarnAt;
            if (frost.gameObject.activeSelf != show) frost.gameObject.SetActive(show);
            if (show)
            {
                float r = 0.3f + 0.9f * chill;
                frost.localPosition = new Vector3(head.x, 0f, head.z);
                frost.localScale = new Vector3(r, 1f, r);
            }
            if (high == warned && !bite) return;
            warned = high;
            frostDisc.sharedMaterial = Res(high ? "FrostWarn" : "Frost");

            if (player == null || !player.IsAlive) player = FindPlayer(targets);
            if (player == null) return;
            if (high) EventBus.Publish(new HazardCaught(player.transform.position)); // once on crossing: haptic tick
            if (bite) Damage(player, Rules.ChillDamage);
        }

        private static Health FindPlayer(IReadOnlyList<Health> targets)
        {
            for (int i = 0; i < targets.Count; i++)
                if (targets[i] != null && targets[i].IsAlive && targets[i].TryGetComponent(out CharacterController _)) return targets[i];
            return null;
        }

        private void TickBeam(float t, Vector3 head, IReadOnlyList<Health> targets)
        {
            float local = t - sweepStart, travel = halfExtent * 2f / Rules.BeamSpeed;
            if (local >= Rules.BeamWarn + travel)
            {
                sweepStart = t + Rules.BeamInterval;
                sweeps++;
                beam.SetActive(false);
                lane.SetActive(false);
                return;
            }
            if (local < 0f) return;

            float side = (sweeps % 2 == 0 ? -0.5f : 0.5f) * halfExtent;
            float z = halfExtent - Mathf.Max(0f, local - Rules.BeamWarn) * Rules.BeamSpeed;
            bool warning = !beam.activeSelf;
            if (warning)
            {
                beam.SetActive(true);
                lane.SetActive(true);
                lane.transform.localPosition = new Vector3(side, 0f, 0f);
                TintBeam(false);
                lastBeamZ = z = halfExtent; // a late first frame still shows the cue at the wall
                sweepStart = t;
            }
            beam.transform.localPosition = new Vector3(side, 0f, z);
            float previous = lastBeamZ;
            lastBeamZ = z;
            // Swept interval, so a long frame cannot tunnel past the head.
            if (warning || z >= previous || Mathf.Abs(head.x - side) > halfExtent * 0.5f
                || head.z < z - Rules.BeamHalfWidth || head.z > previous + Rules.BeamHalfWidth) return;
            for (int i = 0; i < targets.Count; i++)
            {
                Health hp = targets[i];
                if (hp == null || !hp.IsAlive || !hp.TryGetComponent(out CharacterController _)) continue;
                Enemy.HasteUntil = Time.time + Rules.HasteSeconds;
                if (!caught)
                {
                    TintBeam(true);
                    EventBus.Publish(new HazardCaught(hp.transform.position)); // once per sweep: haptic tick
                }
                return;
            }
        }

        private void TintBeam(bool red)
        {
            caught = red;
            foreach (Renderer r in beamParts) r.sharedMaterial = Mat(red ? BeamCaught : BeamColor);
        }

        private void Blast(Vector3 centre, float radius, float damage, Vector3 head, IReadOnlyList<Health> targets)
        {
            for (int h = targets.Count - 1; h >= 0; h--) // backwards: ApplyDamage may disable a Health
            {
                if (h >= targets.Count) continue;
                Health hp = targets[h];
                if (hp == null || !hp.IsAlive) continue;
                bool player = hp.TryGetComponent(out CharacterController _);
                if (!player && !hp.TryGetComponent(out Enemy _)) continue;
                Vector3 at = player ? head : transform.InverseTransformPoint(hp.transform.position);
                if (Inside(at, centre, radius)) Damage(hp, damage);
            }
        }

        private static bool Inside(Vector3 at, Vector3 centre, float radius)
        {
            float x = at.x - centre.x, z = at.z - centre.z;
            return x * x + z * z <= radius * radius;
        }

        private static void Damage(Health hp, float amount) =>
            hp.ApplyDamage(new DamageInfo(amount, hp.transform.position, Vector3.up, null, DamageType.Status));

        private void OnDisable()
        {
            UnmarkBounty();
            Enemy.HasteUntil = 0f; // room over or unloaded: the haste never carries on
            EventBus.Unsubscribe<EntityDied>(OnEntityDied);
            EventBus.Unsubscribe<SwordWorldHit>(OnSwordWorldHit);
        }
    }
}
