using Ronin7.Combat;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ronin7.EditorTools
{
    /// <summary>
    /// P8-02 (D-17): builds the enemy weapon prefabs + <see cref="EnemyWeaponDefinition"/>s, procedural from primitives
    /// (like EnemySwordVisual) on a 3-material shared palette, no colliders, lights or shadows. The heavy, shield and
    /// staff are stand-ins for the user's image-to-3D meshes: drop the mesh prefab into the definition's
    /// <c>prefab</c> field (name its renderers "Blade"/"Shield" to keep the tint and guard hooks) and a re-run leaves it.
    /// Prefabs are authored in the socket frame: origin = hand, +Z forward, +Y up at the arm's rest.
    /// </summary>
    public static class EnemyWeaponBuilder
    {
        internal const string DefFolder = "Assets/Ronin7/Data/Roguelike/Weapons";
        private const string PrefabFolder = "Assets/Ronin7/Prefabs/Roguelike/Weapons";
        private const string MatFolder = "Assets/Ronin7/Art/Materials/EnemyWeapons";
        private const string SpawnTablePath = "Assets/Ronin7/Data/Roguelike/EnemySpawnTable.asset";

        private const string GenFolder = "Assets/Ronin7/Art/Generated/AI/Weapons";

        /// <summary>How a Tripo mesh (<c>GenFolder/name.prefab</c>, 1 m on its longest axis, arbitrary pose) sits in the weapon frame.
        /// fwd/up/anchor are in the generated prefab's own (Y-up, root-rotation applied) frame: the anchor (the grip) lands on
        /// <c>at</c>, fwd on +Z, up on +Y, scaled to <c>scale</c>; <c>aimed</c> kits are then turned like <see cref="Aimed(Vector3)"/>.
        /// tip/edge are in the pre-scale natural frame relative to the anchor (x right, y up, z fwd). node = renderer name hook.</summary>
        private struct MeshFit { public Vector3 fwd, up, anchor, at, tip, edge; public float scale; public bool aimed; public string node; }

        // Orientation/anchors measured from the meshes (PCA of the haft; blade side = the flared, tapering side). Verified by the lineup capture.
        private static readonly System.Collections.Generic.Dictionary<string, MeshFit> Fits = new System.Collections.Generic.Dictionary<string, MeshFit>
        {
            ["HeavyAxe"] = new MeshFit { fwd = new Vector3(-0.784f, 0.474f, -0.402f), up = new Vector3(0.491f, 0.077f, -0.868f), anchor = new Vector3(0.287f, -0.197f, 0.172f),
                scale = 1.08f, tip = new Vector3(0f, 0.18f, 0.82f), edge = new Vector3(0.04f, 0.23f, 0.52f), node = "Blade" }, // 1.2 m; grip 0.27 m above the butt; edge = blade's outer line, toe to top corner
            ["Shield"] = new MeshFit { fwd = Vector3.forward, up = Vector3.up, anchor = Vector3.zero, at = new Vector3(0f, 0f, 0.05f), scale = 0.55f, node = "Shield" }, // 0.41 x 0.55 m, convex face out (+Z)
            ["Staff"] = new MeshFit { fwd = Vector3.up, up = Vector3.forward, anchor = new Vector3(0f, -0.222f, 0f), scale = 1.8f,
                tip = new Vector3(0f, 0f, 0.70f), edge = new Vector3(0f, 0f, 0.067f), node = "Blade" }, // 1.8 m; hand 0.5 m above the butt, lantern forward
            ["Bow"] = new MeshFit { fwd = Vector3.left, up = Vector3.up, anchor = new Vector3(-0.07f, 0f, 0f), scale = 1.3f, aimed = true,
                tip = new Vector3(0f, 0f, 0.03f), node = "Blade" }, // 1.3 m, shoots out the belly side (-X in mesh), hand on the riser
            ["Crossbow"] = new MeshFit { fwd = Vector3.forward, up = Vector3.up, anchor = new Vector3(0f, -0.04f, -0.15f), scale = 0.75f, aimed = true,
                tip = new Vector3(0f, 0.075f, 0.64f), node = "Blade" }, // 0.75 m, bolt head forward
            ["Blaster"] = new MeshFit { fwd = Vector3.left, up = Vector3.up, anchor = new Vector3(0.22f, -0.08f, 0f), scale = 0.6f, aimed = true,
                tip = new Vector3(0f, 0.18f, 0.70f), node = "Blade" }, // 0.6 m, muzzle at -X in mesh, hand on the pistol grip
        };

        private static Quaternion FitRot(MeshFit f) =>
            (f.aimed ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity) * Quaternion.Inverse(Quaternion.LookRotation(f.fwd, f.up));
        private static Vector3 FitLocal(MeshFit f, Vector3 natural) => f.scale * (f.aimed ? Aimed(natural) : natural);

        private enum M { Steel, Grip, Brass }
        private static readonly Color[] Palette = { new Color(0.92f, 0.95f, 1f), new Color(0.12f, 0.1f, 0.18f), new Color(0.78f, 0.55f, 0.18f) };

        private struct Part
        {
            public string name; public PrimitiveType type; public M mat; public Vector3 pos, scale, euler;
            public Part(string n, PrimitiveType t, M m, Vector3 p, Vector3 s, Vector3 e = default) { name = n; type = t; mat = m; pos = p; scale = s; euler = e; }
        }

        // P8-02c: the Aim pose swings the arm -75 deg about X, which carries weapon +Z to world up and -Y to world forward.
        // Ranged kits are authored the natural way (barrel +Z, up +Y) then turned 90 deg about X so the barrel lands on -Y.
        private static Vector3 Aimed(Vector3 v) => new Vector3(v.x, -v.z, v.y);
        private static Part[] Aimed(params Part[] ps)
        {
            for (int i = 0; i < ps.Length; i++)
                ps[i] = new Part(ps[i].name, ps[i].type, ps[i].mat, Aimed(ps[i].pos), ps[i].scale, (Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(ps[i].euler)).eulerAngles);
            return ps;
        }

        private static readonly Vector3 Roll = new Vector3(90f, 0f, 0f); // cylinder long axis Y -> +Z

        // name, tip, reach multiplier, ranged, parts (null = natural/meshless)
        private static readonly (string name, Vector3 tip, float reach, bool ranged, Part[] parts)[] Specs =
        {
            ("Sword", new Vector3(0f, 0f, 0.875f), 1f, false, new Part[0]), // mesh: EnemySwordModel; the other empty ones: EnemyWeaponModels
            ("Spear", new Vector3(0f, 0f, 1.47f), 1.25f, false, new Part[0]),
            ("HeavyAxe", new Vector3(0f, 0.2f, 0.76f), 1f, false, new[] { // stand-in: user image-to-3D mesh later
                new Part("Haft", PrimitiveType.Cylinder, M.Grip, new Vector3(0f, 0f, 0.3f), new Vector3(0.04f, 0.45f, 0.04f), Roll),
                new Part("Blade", PrimitiveType.Cube, M.Steel, new Vector3(0f, 0.09f, 0.68f), new Vector3(0.06f, 0.24f, 0.16f)) }),
            ("Dagger", new Vector3(0f, 0f, 0.34f), 1f, false, new Part[0]),
            ("Baton", new Vector3(0f, 0f, 0.52f), 1f, false, new Part[0]),
            ("Shield", Vector3.zero, 1f, false, new[] { // stand-in: user image-to-3D mesh later. Socket_Shield faces it out-forward, sized to a 0.25 m forearm.
                new Part("Shield", PrimitiveType.Cube, M.Steel, new Vector3(0f, 0f, 0.015f), new Vector3(0.32f, 0.42f, 0.03f)) }),
            ("Staff", new Vector3(0f, 0f, 1.2f), 1f, true, new[] { // stand-in: user image-to-3D mesh later
                new Part("Shaft", PrimitiveType.Cylinder, M.Grip, new Vector3(0f, 0f, 0.35f), new Vector3(0.03f, 0.75f, 0.03f), Roll),
                new Part("Blade", PrimitiveType.Sphere, M.Brass, new Vector3(0f, 0f, 1.15f), new Vector3(0.1f, 0.1f, 0.1f)) }),
            ("Bow", Aimed(new Vector3(0f, 0f, 0.7f)), 1f, true, Aimed(new[] { // limbs vertical, string toward the archer, arrow along the aim line
                new Part("Grip", PrimitiveType.Cube, M.Grip, Vector3.zero, new Vector3(0.035f, 0.12f, 0.04f)),
                new Part("LimbU", PrimitiveType.Cylinder, M.Grip, new Vector3(0f, 0.26f, -0.06f), new Vector3(0.025f, 0.267f, 0.025f), new Vector3(-13f, 0f, 0f)),
                new Part("LimbL", PrimitiveType.Cylinder, M.Grip, new Vector3(0f, -0.26f, -0.06f), new Vector3(0.025f, 0.267f, 0.025f), new Vector3(13f, 0f, 0f)),
                new Part("String", PrimitiveType.Cylinder, M.Steel, new Vector3(0f, 0f, -0.12f), new Vector3(0.006f, 0.52f, 0.006f)),
                new Part("Blade", PrimitiveType.Cylinder, M.Brass, new Vector3(0f, 0f, 0.35f), new Vector3(0.012f, 0.35f, 0.012f), Roll) })),
            ("Crossbow", Aimed(new Vector3(0f, 0.03f, 0.7f)), 1f, true, Aimed(new[] {
                new Part("Stock", PrimitiveType.Cube, M.Grip, new Vector3(0f, 0f, 0.25f), new Vector3(0.045f, 0.055f, 0.55f)),
                new Part("Prod", PrimitiveType.Cube, M.Steel, new Vector3(0f, 0.01f, 0.5f), new Vector3(0.5f, 0.025f, 0.04f)),
                new Part("String", PrimitiveType.Cube, M.Steel, new Vector3(0f, 0.01f, 0.45f), new Vector3(0.48f, 0.008f, 0.008f)),
                new Part("Blade", PrimitiveType.Cube, M.Brass, new Vector3(0f, 0.04f, 0.45f), new Vector3(0.015f, 0.015f, 0.5f)) })),
            ("Blaster", Aimed(new Vector3(0f, 0.02f, 0.55f)), 1f, true, Aimed(new[] {
                new Part("Body", PrimitiveType.Cube, M.Grip, new Vector3(0f, 0f, 0.12f), new Vector3(0.07f, 0.1f, 0.26f)),
                new Part("Handle", PrimitiveType.Cube, M.Grip, new Vector3(0f, -0.07f, 0.05f), new Vector3(0.045f, 0.11f, 0.055f), new Vector3(-12f, 0f, 0f)),
                new Part("Blade", PrimitiveType.Cylinder, M.Steel, new Vector3(0f, 0.02f, 0.38f), new Vector3(0.04f, 0.16f, 0.04f), Roll),
                new Part("Cell", PrimitiveType.Cube, M.Brass, new Vector3(0f, 0.065f, 0.15f), new Vector3(0.05f, 0.03f, 0.14f)) })),
            ("Claws", new Vector3(0f, 0f, 0.25f), 1f, false, null),
            // B6-10: his forearms are the blades. Real tip in the right hand socket's frame; Equip mirrors it for the left.
            ("MantisBlades", new Vector3(0.146f, -0.203f, 0f), 1f, false, null),
            // B6-10 Void Jelly: its shots leave the core, where its Rig_ArmR sits.
            ("JellyCore", Vector3.zero, 1f, true, null),
            // Juggernaut: the Gravelkin mesh has its club sculpted in; the kit is meshless (no second held weapon), tip at the sculpted club head.
            ("Club", new Vector3(0f, 0f, 0.8f), 1f, false, null),
            // P8-06 Banner Commander (fixed kit, never rolled): an upright pole from the hand (~2.8 m tall in the rest pose), its bright
            // cloth (reads by value in greyscale) out to the bearer's right, facing the player full-on. Spear head = tip ("Blade": tint hook).
            ("Banner", new Vector3(0f, 2f, 0f), 1f, false, new Part[0]),
            // P13-09 Sapper (fixed kit, never rolled): a dark bomb in the fist with a brass fuse; the lobbed bolt leaves from its centre.
            ("Bomb", new Vector3(0f, 0f, 0.08f), 1f, true, new Part[0]),
            // 2026-12-22 replacements (fixed kits, never rolled): Rust Jackal, Slag Hauler, Chain Marshal.
            ("TwinBlade", new Vector3(0f, 0f, 0.52f), 1f, false, new Part[0]),
            ("Hammer", new Vector3(0f, 0f, 0.9f), 1f, false, new Part[0]),
            ("Glaive", new Vector3(0f, 0.04f, 1.42f), 1.15f, false, new Part[0]),
        };

        /// <summary>Fallback kit per trash body (main, off), used when the table has no roll list. Natural bodies get claws.</summary>
        internal static (string main, string off) KitFor(string prefabName) => prefabName switch
        {
            "Ash-World_Scavenger" => ("Spear", null),
            "Coil_Syndicate_Ganger" => ("Dagger", "Dagger"),
            "Dominion_Trooper" => ("Baton", "Shield"),
            "Program_Operative_Grunt" => ("Sword", null),
            "Humanoid_Automaton" => ("HeavyAxe", null),
            "Iron_Dojo_Warden-Cadre" => ("Staff", null),
            "Sapper" => ("Bomb", null), // P13-09
            _ => ("Claws", null),
        };

        /// <summary>P8-02b: the loadouts an armed body can roll: every weapon, in an order tests rely on.</summary>
        private static readonly (string main, string off)[] RollKits =
        {
            ("Sword", null), ("Spear", null), ("HeavyAxe", null), ("Dagger", "Dagger"), ("Baton", "Shield"), ("Spear", "Shield"), ("Staff", null),
            ("Bow", null), ("Crossbow", null), ("Blaster", null),
        };

        private static AttackPattern Pat(string name, int weight, params Strike[] strikes) =>
            new AttackPattern { name = name, weight = weight, strikes = new System.Collections.Generic.List<Strike>(strikes) };

        private static Strike Shot(float windup, float recovery, float speed, float gravity, float radius, bool charged = false) => new Strike
        {
            direction = StrikeDirection.Aim, windup = windup, active = 1f, recovery = recovery,
            boltSpeed = speed, boltGravity = gravity, boltRadius = radius, charged = charged,
        };

        /// <summary>Beta B3: upper end of the bow's string (local; the lower one mirrors it).</summary>
        public static readonly Vector3 BowString = new Vector3(0f, 0.215f, 0.6f);

        private delegate void Tune(ref Strike s);
        private static Strike Style(Strike s, StrikeDirection pose, Tune tune = null) { s.direction = pose; tune?.Invoke(ref s); return s; }
        private static void Walk(ref Strike s) { s.strafe = 0.6f; s.reload = 1f; s.rangeMin = 4f; s.rangeMax = 6f; }

        // P8-03 melee strike: windup multiplier on the body's telegraph; dodge = unparryable (a blade parry won't stop it).
        private static Strike Hit(StrikeDirection d, float windup, bool dodge = false, float recovery = 1f) => new Strike
        {
            direction = d, windup = windup, active = 1f, recovery = recovery, unparryable = dodge,
        };

        private static Strike OffHand(Strike s) { s.offHand = true; return s; }

        /// <summary>P8-03: each weapon's moveset (the approved table), rewritten on every compose. Ranged weapons carry
        /// their bolt data. An off-hand's patterns (Shield bash) are merged into the main hand's at Equip.</summary>
        internal static AttackPattern[] PatternsFor(string weapon) => weapon switch
        {
            "Sword" => new[] { Pat("Overhead", 2, Hit(StrikeDirection.Overhead, 1f)),
                               Pat("L-R", 1, Hit(StrikeDirection.Left, 0.8f), Hit(StrikeDirection.Right, 0.8f)) },
            "Spear" => new[] { Pat("Thrust", 2, Hit(StrikeDirection.Thrust, 1f)),
                               Pat("Double thrust", 1, Hit(StrikeDirection.Thrust, 0.7f), Hit(StrikeDirection.Thrust, 0.7f)),
                               Pat("Low sweep", 1, Hit(StrikeDirection.Low, 1.3f, dodge: true)) },
            "HeavyAxe" => new[] { Pat("Overhead slam", 1, Hit(StrikeDirection.Overhead, 1.6f, dodge: true)),
                                  Pat("Side sweep", 2, Hit(StrikeDirection.Left, 1.4f)) },
            "Dagger" => new[] { Pat("Flurry", 2, Hit(StrikeDirection.Right, 0.5f), Hit(StrikeDirection.Left, 0.5f), Hit(StrikeDirection.Thrust, 0.5f)),
                                Pat("Cross slash", 1, Hit(StrikeDirection.Left, 1f)) },
            "Baton" => new[] { Pat("Baton strike", 2, Hit(StrikeDirection.Overhead, 1f)) },
            "Shield" => new[] { Pat("Shield bash", 1, Hit(StrikeDirection.Thrust, 0.7f, dodge: true)) },
            "Club" => PatternsFor("HeavyAxe"),
            // A short recovery on every cut but the last keeps a combo moving; the full one after it is the opening.
            "TwinBlade" => new[] { Pat("Two-cut", 2, Hit(StrikeDirection.Right, 0.8f, recovery: 0.3f), Hit(StrikeDirection.Left, 0.55f)),
                                   Pat("Slash", 1, Hit(StrikeDirection.Left, 0.9f)) },
            "Hammer" => new[] { Pat("Side swings", 2, Hit(StrikeDirection.Left, 1.2f, recovery: 0.5f), Hit(StrikeDirection.Right, 1f)),
                                Pat("Overhead slam", 1, Hit(StrikeDirection.Overhead, 1.6f, dodge: true, recovery: 1.5f)) },
            "Glaive" => new[] { Pat("Three-hit chain", 2, Hit(StrikeDirection.Left, 1f, recovery: 0.35f), Hit(StrikeDirection.Right, 0.65f, recovery: 0.35f), Hit(StrikeDirection.Thrust, 0.8f)),
                                Pat("Low sweep", 1, Hit(StrikeDirection.Low, 1.3f, dodge: true)) },
            "MantisBlades" => new[] { Pat("Double cut", 1, Hit(StrikeDirection.Overhead, 1f, recovery: 0.3f), OffHand(Hit(StrikeDirection.Overhead, 0.6f))) },
            // Its reload is the weak window. 28 degrees: at 20 all three hit someone 2 m away, at 40 the outer ones follow a sidestep.
            "JellyCore" => new[] { Pat("Fan", 1, Style(Shot(1f, 1f, 6f, 0f, 0.1f), StrikeDirection.Aim, (ref Strike s) => { s.shots = 3; s.spread = 28f; s.reload = 0.8f; })),
                                   Pat("Orb ring", 1, Style(Shot(1.3f, 1f, 4.5f, 0f, 0.1f), StrikeDirection.Aim, (ref Strike s) => { s.shots = 6; s.spread = 360f; s.reload = 0.8f; })) },
            "Claws" => new[] { Pat("Swipe", 2, Hit(StrikeDirection.Right, 1f)),
                               Pat("Double swipe", 1, Hit(StrikeDirection.Left, 0.8f), Hit(StrikeDirection.Right, 0.8f)) },
            // Beta B3: damage x shots per full cycle stays at what each weapon did before (RangedStyleTests pins it).
            "Bow" => new[] { Pat("Draw", 1, Style(Shot(1.2f, 1f, 8f, 6f, 0.1f), StrikeDirection.Draw)) },
            "Crossbow" => new[] { Pat("Locked bolt", 1, Style(Shot(0.75f, 3.3f, 16f, 0f, 0.06f), StrikeDirection.Level, (ref Strike s) => { s.lockAim = true; s.power = 1.25f; s.rangeMin = 6f; s.rangeMax = 8f; })) },
            "Blaster" => new[] { Pat("Burst", 2, Style(Shot(0.8f, 1f, 6f, 0f, 0.1f), StrikeDirection.Aim, (ref Strike s) => { s.shots = 3; s.shotGap = 0.17f; s.spread = 4f; Walk(ref s); })),
                                 Pat("Charged", 1, Style(Shot(1.4f, 1f, 3f, 0f, 0.25f, charged: true), StrikeDirection.Aim, Walk)) },
            "Banner" => new[] { Pat("Banner jab", 1, Hit(StrikeDirection.Thrust, 1.3f)) }, // P8-06: weak, slow
            // P13-09 Sapper: a high lob that a swing bats back. Always 1.1 s in the air: without a fuse the flight is the only warning.
            "Bomb" => new[] { Pat("Lob", 1, Style(Shot(1.65f, 1.2f, 7f, 9f, 0.16f), StrikeDirection.Lob, (ref Strike s) => { s.active = 0.3f; s.aimAhead = true; s.blastRadius = 1.3f; s.airTime = 1.1f; })) },
            "Staff" => new[] { Pat("Orbs", 1, Style(Shot(1.2f, 1f, 4f, 0f, 0.12f), StrikeDirection.Plant, (ref Strike s) => { s.shots = 2; s.shotGap = 0.35f; s.power = 0.7f; s.reload = 1.2f; })),
                               new AttackPattern { name = "Jab", weight = 1, inReachOnly = true, strikes = new System.Collections.Generic.List<Strike> { Hit(StrikeDirection.Thrust, 1f) } } },
            _ => new[] { new AttackPattern() },
        };

        /// <summary>Beta B4: how one enemy fights with one weapon; null = the weapon's base style. Rank and file differ in what they do between
        /// shots, not in how much they hurt: damage per second stays at the weapon's old level (PairStyleTests pins it).</summary>
        internal static AttackPattern[] PairFor(string body, string weapon) => (body, weapon) switch
        {
            // Scavenger: sneaky, never stays where it shot from.
            ("RL_AshScavenger", "Bow") => Pair("Shoot and run", Shot(1.2f, 1f, 8f, 6f, 0.1f), StrikeDirection.Draw, (ref Strike s) => { s.power = 1.5f; s.reload = 1.3f; s.move = ShotMove.NewSpot; }),
            ("RL_AshScavenger", "Crossbow") => Pair("Bolt from hiding", Shot(0.75f, 1f, 16f, 0f, 0.06f), StrikeDirection.Level, (ref Strike s) => { s.lockAim = true; s.power = 1.5f; s.reload = 3.2f; s.rangeMin = 5f; s.rangeMax = 7f; s.move = ShotMove.Cover; }),
            ("RL_AshScavenger", "Blaster") => Pair("Wild spray", Shot(0.8f, 1f, 6f, 0f, 0.1f), StrikeDirection.Aim, (ref Strike s) => { s.active = 1.5f; s.shots = 7; s.shotGap = 0.08f; s.spread = 21f; s.wild = true; s.power = 1.2f; s.reload = 4f; s.rangeMin = 3f; s.rangeMax = 4.5f; s.move = ShotMove.Retreat; }),
            ("RL_AshScavenger", "Staff") => Pair("Orb and away", Shot(1.2f, 1f, 4f, 0f, 0.12f), StrikeDirection.Plant, (ref Strike s) => { s.power = 1.5f; s.reload = 1.4f; s.rangeMin = 4f; s.rangeMax = 6f; s.move = ShotMove.BackOff; }),
            // Trooper: drilled, slow and exact.
            ("RL_DominionTrooper", "Bow") => Pair("Full draw", Shot(2.6f, 1f, 11f, 6f, 0.1f), StrikeDirection.Draw, (ref Strike s) => { s.power = 1.5f; s.reload = 0.4f; s.rangeMin = 6f; s.rangeMax = 8f; }),
            ("RL_DominionTrooper", "Crossbow") => Pair("Kneeling bolt", Shot(1f, 1f, 16f, 0f, 0.06f), StrikeDirection.Kneel, (ref Strike s) => { s.lockAim = true; s.power = 1.25f; s.reload = 1.08f; s.rangeMin = 6f; s.rangeMax = 8f; s.takeTurns = true; }),
            ("RL_DominionTrooper", "Blaster") => Pair("Three clean shots", Shot(0.8f, 1f, 7f, 0f, 0.1f), StrikeDirection.Aim, (ref Strike s) => { s.shots = 3; s.shotGap = 0.4f; s.power = 0.55f; s.reload = 0.78f; s.move = ShotMove.Sidestep; }),
            ("RL_DominionTrooper", "Staff") => Pair("Lane orb", Shot(1.5f, 1f, 2.5f, 0f, 0.35f), StrikeDirection.Plant, (ref Strike s) => { s.power = 1.5f; s.reload = 1.2f; }),
            // Grunt: a machine, stands still and covers angles.
            ("RL_ProgramGrunt", "Bow") => Pair("Two arrows", Shot(1.15f, 1f, 8f, 6f, 0.1f), StrikeDirection.Draw, (ref Strike s) => { s.shots = 2; s.spread = 4f; s.power = 0.5f; }),
            ("RL_ProgramGrunt", "Crossbow") => Pair("Leading bolt", Shot(0.75f, 1f, 16f, 0f, 0.06f), StrikeDirection.Level, (ref Strike s) => { s.lockAim = true; s.aimAhead = true; s.power = 1f; s.reload = 1f; s.rangeMin = 6f; s.rangeMax = 8f; }),
            ("RL_ProgramGrunt", "Blaster") => Pair("Fan", Shot(0.9f, 1f, 6f, 0f, 0.1f), StrikeDirection.Aim, (ref Strike s) => { s.shots = 3; s.spread = 20f; s.power = 1.3f; }),
            ("RL_ProgramGrunt", "Staff") => Pair("Orb ring", Shot(1.2f, 1f, 4.5f, 0f, 0.08f), StrikeDirection.Plant, (ref Strike s) => { s.shots = 6; s.spread = 360f; }),
            // The four fixed pairs (B4-4).
            ("RL_IronWarden", "Staff") => Pair("Rising orbs", Shot(1.2f, 1f, 4f, 0f, 0.12f), StrikeDirection.Plant, (ref Strike s) => { s.active = 2.1f; s.shots = 3; s.shotGap = 0.5f; s.power = 0.55f; s.reload = 1f; s.risen = true; }),
            ("RL_BoneCaller", "Staff") => Pair("Bone orbs", Shot(1.2f, 1f, 4f, 0f, 0.12f), StrikeDirection.Plant, (ref Strike s) => { s.shots = 2; s.shotGap = 0.35f; s.power = 0.7f; s.reload = 1.2f; s.bone = true; }),
            ("RL_Sapper", "Bomb") => Pair("Two lobs", Shot(1.65f, 1.2f, 7f, 9f, 0.16f), StrikeDirection.Lob, (ref Strike s) => { s.active = 0.6f; s.shots = 2; s.shotGap = 0.25f; s.forked = true; s.blastRadius = 1.3f; s.airTime = 1.1f; }),
            // Phase 1 is the blaster's base style (walking bursts and the charged shot); phase 2 stands still for one long volley.
            ("RL_Broker_P2", "Blaster") => Pair("Long volley", Shot(1.2f, 1f, 6f, 0f, 0.1f), StrikeDirection.Aim, (ref Strike s) => { s.shots = 5; s.shotGap = 0.15f; s.spread = 4f; s.power = 0.9f; }),
            _ => null,
        };
        private static AttackPattern[] Pair(string name, Strike s, StrikeDirection pose, Tune tune) => new[] { Pat(name, 1, Style(s, pose, tune)) };

        internal static readonly string[] PairBodies = { "RL_AshScavenger", "RL_DominionTrooper", "RL_ProgramGrunt" };
        internal static readonly string[] PairWeapons = { "Bow", "Crossbow", "Blaster", "Staff" };

        internal static readonly (string body, string weapon)[] FixedPairs = { ("RL_IronWarden", "Staff"), ("RL_BoneCaller", "Staff"), ("RL_Sapper", "Bomb"), ("RL_Broker_P2", "Blaster") };

        /// <summary>Beta B4 (additive, idempotent): writes <see cref="PairFor"/> into the enemies' definitions, nothing else.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Apply Weapon Pair Styles (additive)")]
        public static void ApplyPairStyles()
        {
            foreach (var body in System.Linq.Enumerable.Concat(PairBodies, System.Array.ConvertAll(FixedPairs, p => p.body)))
            {
                var d = AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/Ronin7/Data/Roguelike/Enemies/" + body + ".asset");
                SetPairStyles(d, body);
                EditorUtility.SetDirty(d);
                AssetDatabase.SaveAssetIfDirty(d);
            }
        }

        internal static void SetPairStyles(EnemyDefinition d, string body)
        {
            d.styles.Clear();
            foreach (var w in System.Linq.Enumerable.Append(PairWeapons, "Bomb"))
                if (PairFor(body, w) is { } p) d.styles.Add(new WeaponStyle { weapon = Load(w), patterns = new System.Collections.Generic.List<AttackPattern>(p) });
        }

        internal static BulletShape BulletFor(string weapon) => weapon switch
        {
            "Bow" => BulletShape.Arrow,
            "Crossbow" => BulletShape.Bolt,
            "Blaster" => BulletShape.Energy,
            "Staff" => BulletShape.Swirl,
            "Bomb" => BulletShape.Grenade,
            _ => BulletShape.Orb,
        };

        internal static void AssignKits(EnemySpawnTable table)
        {
            table.kits = System.Array.ConvertAll(RollKits, k => new EnemySpawnTable.Kit { main = Load(k.main), off = Load(k.off) });
            EditorUtility.SetDirty(table);
        }

        internal static EnemyWeaponDefinition Load(string weapon) =>
            weapon == null ? null : AssetDatabase.LoadAssetAtPath<EnemyWeaponDefinition>(DefFolder + "/EW_" + weapon + ".asset");

        internal static void Assign(EnemySpawnTable.Entry e)
        {
            var (main, off) = KitFor(e.prefab.name);
            e.mainHand = Load(main);
            e.offHand = Load(off);
            e.fixedKit = e.prefab.name == "Humanoid_Automaton" || e.prefab.name == "Iron_Dojo_Warden-Cadre" || e.prefab.name == "Sapper"; // sculpted weapon must match; the Sapper only throws bombs
        }

        /// <summary>P8-02 (additive, idempotent): weapons, socketed bodies (Sword/slab stripped) and the spawn-table kits.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Compose Enemy Weapons (additive)")]
        public static void ComposeAll()
        {
            BuildWeapons();
            EnemyPrefabBaker.ComposeBakedBodies();
            EnemyFistBuilder.ApplyAll(); // the compose resets the hand sockets
            EnemyPrefabBaker.ComposeClawedBoss();
            foreach (var boss in new[] { "Maelgorn" }) // armed boss keeps the P8-01 baked katana (the Warden is clawed)
            {
                string path = "Assets/Ronin7/Prefabs/Roguelike/Enemies/" + boss + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try { PaintKatana(root.transform); PrefabUtility.SaveAsPrefabAsset(root, path); }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            BuildEyeMaterial();
            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>(SpawnTablePath);
            if (table != null)
            {
                foreach (var b in table.bosses) if (b.prefab != null && b.prefab.name == EnemyPrefabBaker.ClawedBoss) b.mainHand = Load("Claws");
                foreach (var e in table.trash) Assign(e);
                EnemyPrefabBaker.ApplyArchetypeKits(table); // Assign knows only the P8-02 bodies; keep the P8-06 archetype kits
                AssignKits(table);
                EditorUtility.SetDirty(table);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[EnemyWeaponBuilder] Composed enemy weapons.");
        }

        /// <summary>The shared HDR unlit dodge-eye / back-core materials as real Resources assets (so the shader ships on Quest).</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Build Dodge Eye Material")]
        public static void BuildEyeMaterial()
        {
            BuildGlowMaterial(DodgeEyes.MaterialResource, DodgeEyes.DodgeColor * 6f);
            BuildGlowMaterial(BackCore.MaterialResource, BackCore.CoreColor * 2f);       // P10-00b, B6-2: gold at 5x blooms to white
            AssetDatabase.SaveAssets();
        }

        private static void BuildGlowMaterial(string resource, Color hdr)
        {
            string path = "Assets/Ronin7/Resources/" + resource + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", hdr);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
        }

        /// <param name="only">P8-06: build just this weapon (the additive archetype bake), leaving the others untouched.</param>
        internal static void BuildWeapons(string only = null)
        {
            foreach (var f in new[] { DefFolder, PrefabFolder, MatFolder }) EditorUtil.EnsureFolder(f);
            var mats = new Material[Palette.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                string path = MatFolder + "/EnemyWeapon_" + (M)i + ".mat";
                mats[i] = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mats[i] == null) { mats[i] = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(mats[i], path); }
                mats[i].SetColor("_BaseColor", Palette[i]); mats[i].SetFloat("_QueueOffset", -5f); mats[i].renderQueue = 1995; // before the room shell, so it does not split its batches; URP resets the queue to 2000 + offset on import
                mats[i].enableInstancing = true;
                EditorUtility.SetDirty(mats[i]);
            }

            foreach (var spec in Specs)
            {
                if (only != null && spec.name != only) continue;
                string defPath = DefFolder + "/EW_" + spec.name + ".asset";
                var def = AssetDatabase.LoadAssetAtPath<EnemyWeaponDefinition>(defPath);
                if (def == null) { def = ScriptableObject.CreateInstance<EnemyWeaponDefinition>(); AssetDatabase.CreateAsset(def, defPath); }
                def.tip = spec.tip;
                def.edgeBase = spec.name == "HeavyAxe" ? new Vector3(0f, 0.2f, 0.58f) // along the head's top (striking) edge, not floating beside the haft
                    : spec.name == "Hammer" ? new Vector3(0f, 0f, 0.7f) // the head
                    : spec.name == "Glaive" ? new Vector3(0f, 0.04f, 1.08f) // the blade
                    : spec.name == "MantisBlades" ? new Vector3(0.113f, 0.254f, -0.114f) // the wrist
                    : spec.name == "Banner" ? new Vector3(0f, 0.3f, 0f) // along the pole, above the fist
                    : new Vector3(spec.tip.x, spec.tip.y, Mathf.Min(spec.tip.z, 0.12f));
                var gen = Fits.TryGetValue(spec.name, out var fit) ? AssetDatabase.LoadAssetAtPath<GameObject>(GenFolder + "/" + spec.name + ".prefab") : null;
                if (gen != null)
                {
                    def.tip = FitLocal(fit, fit.tip);
                    def.edgeBase = fit.aimed ? def.tip : FitLocal(fit, fit.edge); // ranged: the edge runs from the weapon root
                    if (spec.name == "Shield") def.tip = def.edgeBase = Vector3.zero;
                }
                def.reach = spec.reach;
                def.patterns = new System.Collections.Generic.List<AttackPattern>(PatternsFor(spec.name));
                def.ranged = def.patterns.Exists(p => p.strikes.Exists(k => k.Ranged));
                def.loosed = spec.name is "Bow" or "Crossbow" or "Bomb";
                def.bullet = BulletFor(spec.name);
                if (spec.name == "Bow") { def.stringTop = BowString; def.stringBottom = Vector3.Scale(BowString, new Vector3(1f, 1f, -1f)); }
                def.forearm = spec.name == "Shield";
                if (spec.parts != null)
                {
                    string prefabPath = PrefabFolder + "/EW_" + spec.name + ".prefab";
                    var root = new GameObject("EW_" + spec.name);
                    if (spec.name == "Sword") EnemySwordModel.Build(root.transform);
                    else if (EnemyWeaponModels.Build(spec.name, root.transform)) { }
                    else if (gen != null) MakeMesh(root.transform, gen, fit);
                    else foreach (var p in spec.parts) MakePart(root.transform, p, mats[(int)p.mat]);
                    if (gen != null && spec.name == "Bow") SplitString(root.transform, gen);
                    if (gen != null && spec.name == "HeavyAxe") SlimGrip(root.transform, gen);
                    var built = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                    Object.DestroyImmediate(root);
                    // A user mesh swapped into def.prefab survives a re-run.
                    if (def.prefab == null || AssetDatabase.GetAssetPath(def.prefab) == prefabPath) def.prefab = built;
                }
                else def.prefab = null;
                EditorUtility.SetDirty(def);
            }
        }

        /// <summary>The baked EnemySwordVisual katana got a runtime (unsaved) material, so the saved boss prefabs
        /// referenced none (magenta). Point Handle/Guard/Blade at the palette.</summary>
        internal static void PaintKatana(Transform root)
        {
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                int m = r.name == "Handle" ? (int)M.Grip : r.name == "Guard" ? (int)M.Brass : r.name == "Blade" ? (int)M.Steel : -1;
                if (m >= 0) r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/EnemyWeapon_" + (M)m + ".mat");
            }
        }

        /// <summary>P8-05: saved URP Unlit palette material for baked weak-point marks (Enemy swaps to SharedUnlit at runtime).</summary>
        internal static Material MarkMaterial => AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/EnemyWeapon_" + M.Brass + ".mat");

        /// <summary>The Tripo prefab as a nested instance, posed by <paramref name="f"/>; its renderer takes the hook name
        /// (Blade/Shield). The shield also gets its white edge (N0-1).</summary>
        private static void MakeMesh(Transform parent, GameObject gen, MeshFit f)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(gen, parent);
            inst.name = "Mesh";
            var t = inst.transform;
            t.localRotation = FitRot(f) * gen.transform.localRotation; // the node's own pose is the prefab root's rotation
            t.localScale = Vector3.one * f.scale;
            t.localPosition = f.at - f.scale * (FitRot(f) * f.anchor);
            var r = inst.GetComponentInChildren<MeshRenderer>(true);
            r.gameObject.name = f.node;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (f.node == "Shield") AddShieldEdge(parent, r);
        }

        /// <summary>N0-1: a closed white frame, 14 mm wide, that follows the shield's outline as seen from the front.</summary>
        private static void AddShieldEdge(Transform root, MeshRenderer shield)
        {
            const int points = 64;
            const float half = 0.007f;
            Matrix4x4 toRoot = root.worldToLocalMatrix * shield.transform.localToWorldMatrix;
            Vector3[] at = System.Array.ConvertAll(shield.GetComponent<MeshFilter>().sharedMesh.vertices, v => toRoot.MultiplyPoint3x4(v));
            Vector3 mid = (System.Linq.Enumerable.Aggregate(at, Vector3.Min) + System.Linq.Enumerable.Aggregate(at, Vector3.Max)) * 0.5f;
            var verts = new Vector3[points * 4];
            var tris = new System.Collections.Generic.List<int>(points * 24);
            var line = new Vector3[points];
            for (int i = 0; i < points; i++)
            {
                float a = i * 2f * Mathf.PI / points;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                // Where the ray from the middle leaves the outline's convex hull.
                float reach = float.MaxValue;
                for (int k = 0; k < 180; k++)
                {
                    Vector2 n = new Vector2(Mathf.Cos(k * Mathf.PI / 90f), Mathf.Sin(k * Mathf.PI / 90f));
                    float along = Vector2.Dot(n, dir);
                    if (along < 0.1f) continue;
                    float far = float.MinValue;
                    foreach (var v in at) far = Mathf.Max(far, n.x * (v.x - mid.x) + n.y * (v.y - mid.y));
                    reach = Mathf.Min(reach, far / along);
                }
                Vector3 p = new Vector3(mid.x + dir.x * reach, mid.y + dir.y * reach, 0f);
                float near = float.MaxValue;
                foreach (var v in at)
                {
                    float d = (new Vector2(v.x, v.y) - new Vector2(p.x, p.y)).sqrMagnitude;
                    if (d < near) { near = d; p.z = v.z; }
                }
                line[i] = p;
            }
            // Depth: the best curve z = z0 + bend * x^2 through the rim; its own dents would show as a wobble.
            float sq = 0f, sq2 = 0f, z = 0f, zsq = 0f;
            foreach (var p in line)
            {
                float x2 = (p.x - mid.x) * (p.x - mid.x);
                sq += x2; sq2 += x2 * x2; z += p.z; zsq += p.z * x2;
            }
            float bend = (points * zsq - sq * z) / (points * sq2 - sq * sq), z0 = (z - bend * sq) / points;
            for (int i = 0; i < points; i++) line[i].z = z0 + bend * (line[i].x - mid.x) * (line[i].x - mid.x);
            for (int i = 0; i < points; i++)
            {
                Vector3 p = line[i];
                Vector3 side = line[(i + 1) % points] - line[(i + points - 1) % points];
                Vector3 outward = new Vector3(side.y, -side.x, 0f).normalized * half;
                verts[i * 4] = p + outward + Vector3.forward * half;
                verts[i * 4 + 1] = p + outward - Vector3.forward * half;
                verts[i * 4 + 2] = p - outward - Vector3.forward * half;
                verts[i * 4 + 3] = p - outward + Vector3.forward * half;
                int n = (i + 1) % points * 4;
                for (int k = 0; k < 4; k++)
                {
                    int b = (k + 1) % 4;
                    tris.AddRange(new[] { i * 4 + k, i * 4 + b, n + k, n + k, i * 4 + b, n + b });
                }
            }
            string path = PrefabFolder + "/EW_ShieldEdge.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear();
            mesh.vertices = verts;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);

            var old = root.Find(Enemy.ShieldEdgeName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var edge = new GameObject(Enemy.ShieldEdgeName, typeof(MeshFilter), typeof(MeshRenderer));
            edge.transform.SetParent(root, false);
            edge.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = edge.GetComponent<MeshRenderer>();
            r.sharedMaterial = MarkMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>Only the shield prefab: the old weak-spot strip off, the white edge on.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Shield White Edge (additive)")]
        public static void ShieldWhiteEdge()
        {
            string path = PrefabFolder + "/EW_Shield.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var strip = root.transform.Find("WeakSpot");
                if (strip != null) Object.DestroyImmediate(strip.gameObject);
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.name == "Shield") { r.sharedMaterials = new[] { r.sharedMaterials[0] }; AddShieldEdge(root.transform, r); break; }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>B6-8: the modelled string becomes its own renderer with one blend shape that pulls its middle back 1 m, so a drawn bow shows one string.</summary>
        private static void SplitString(Transform root, GameObject gen)
        {
            var blade = root.Find("Mesh").GetComponentInChildren<MeshFilter>(true);
            Mesh source = gen.GetComponentInChildren<MeshFilter>(true).sharedMesh;
            Matrix4x4 toRoot = root.worldToLocalMatrix * blade.transform.localToWorldMatrix;
            Vector3[] all = source.vertices, at = System.Array.ConvertAll(all, v => toRoot.MultiplyPoint3x4(v));
            var limbs = new System.Collections.Generic.List<int>();
            var used = new System.Collections.Generic.List<int>(); // string vertex -> source vertex
            var line = new System.Collections.Generic.List<int>();
            int[] tris = source.triangles;
            for (int i = 0; i < tris.Length; i += 3)
            {
                bool cord = false;
                for (int k = 0; k < 3; k++) cord |= Mathf.Abs(at[tris[i + k]].z) < 0.3f && at[tris[i + k]].y > 0.2f; // no limb there
                for (int k = 0; k < 3; k++)
                {
                    int v = tris[i + k];
                    if (!cord) { limbs.Add(v); continue; }
                    if (!used.Contains(v)) used.Add(v);
                    line.Add(used.IndexOf(v));
                }
            }
            Mesh bare = Object.Instantiate(source), cordMesh = new Mesh();
            bare.triangles = limbs.ToArray();
            Vector3[] normals = source.normals;
            Vector2[] uv = source.uv;
            cordMesh.vertices = used.ConvertAll(v => all[v]).ToArray();
            cordMesh.normals = used.ConvertAll(v => normals[v]).ToArray();
            cordMesh.uv = used.ConvertAll(v => uv[v]).ToArray();
            cordMesh.triangles = line.ToArray();
            cordMesh.RecalculateTangents();
            float middle = 0f; // the vertices nearest the middle all take the full pull
            foreach (int v in used) if (Mathf.Abs(at[v].z) < 0.3f) middle = Mathf.Max(middle, Mathf.Abs(at[v].z));
            Vector3 back = toRoot.inverse.MultiplyVector(Vector3.up);
            cordMesh.AddBlendShapeFrame("Pull", 100f, used.ConvertAll(v => back * Mathf.Clamp01(Mathf.InverseLerp(BowString.z, middle, Mathf.Abs(at[v].z)))).ToArray(), null, null);

            var strung = root.Find(MeleeAttacker.BowStringName);
            if (strung == null) { strung = new GameObject(MeleeAttacker.BowStringName, typeof(SkinnedMeshRenderer)).transform; strung.SetParent(root, false); }
            strung.localPosition = toRoot.GetColumn(3);
            strung.localRotation = toRoot.rotation;
            strung.localScale = toRoot.lossyScale;
            var skin = strung.GetComponent<SkinnedMeshRenderer>();
            var look = blade.GetComponent<MeshRenderer>();
            blade.sharedMesh = SaveMesh(bare, "EW_Bow_Limbs");
            skin.sharedMesh = SaveMesh(cordMesh, "EW_Bow_String");
            skin.sharedMaterial = look.sharedMaterial;
            Bounds b = cordMesh.bounds;
            b.Encapsulate(b.center + back * 0.6f);
            skin.localBounds = b;
            skin.shadowCastingMode = look.shadowCastingMode;
            skin.receiveShadows = false;
            skin.lightProbeUsage = LightProbeUsage.Off;
            skin.reflectionProbeUsage = ReflectionProbeUsage.Off;
            skin.skinnedMotionVectors = false;
        }

        /// <summary>B6-4: the axe's haft is 7 cm thick and burst through every fist; the whole haft slims to what the fists close round (its triangles are too long to narrow only the grip).</summary>
        private static void SlimGrip(Transform root, GameObject gen)
        {
            var blade = root.Find("Mesh").GetComponentInChildren<MeshFilter>(true);
            var mesh = Object.Instantiate(gen.GetComponentInChildren<MeshFilter>(true).sharedMesh);
            Matrix4x4 toRoot = root.worldToLocalMatrix * blade.transform.localToWorldMatrix, back = toRoot.inverse;
            mesh.vertices = System.Array.ConvertAll(mesh.vertices, v =>
            {
                Vector3 p = toRoot.MultiplyPoint3x4(v);
                var middle = new Vector3(0.008f - 0.038f * p.z, 0.0145f - 0.055f * p.z, p.z); // the haft leans a little
                Vector3 slim = middle + (p - middle) * 0.55f;
                slim -= new Vector3(0.008f, 0.0145f) * (1f - Mathf.Clamp01(p.z / 0.5f)); // onto the handle axis at the hand
                slim.z = p.z;
                return back.MultiplyPoint3x4(Vector3.Lerp(slim, p, Mathf.SmoothStep(0f, 1f, (p.z - 0.5f) / 0.08f)));
            });
            blade.sharedMesh = SaveMesh(mesh, "EW_HeavyAxe_Grip");
        }

        private static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = PrefabFolder + "/" + name + ".asset";
            mesh.name = name;
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, old);
            old.vertices = mesh.vertices; old.RecalculateBounds(); // a loaded mesh keeps its old vertices otherwise
            EditorUtility.SetDirty(old);
            Object.DestroyImmediate(mesh);
            return old;
        }

        /// <summary>Only the axe's haft; nothing else is rebuilt.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Slim Axe Grip (additive)")]
        public static void SlimAxeGrip()
        {
            string path = PrefabFolder + "/EW_HeavyAxe.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            SlimGrip(root.transform, AssetDatabase.LoadAssetAtPath<GameObject>(GenFolder + "/HeavyAxe.prefab"));
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        /// <summary>Only the bow prefab and its two string ends; nothing else is rebuilt.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Split Bow String (additive)")]
        public static void SplitBowString()
        {
            string path = PrefabFolder + "/EW_Bow.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                SplitString(root.transform, AssetDatabase.LoadAssetAtPath<GameObject>(GenFolder + "/Bow.prefab"));
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var def = Load("Bow");
            def.stringTop = BowString; def.stringBottom = Vector3.Scale(BowString, new Vector3(1f, 1f, -1f));
            EditorUtility.SetDirty(def);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The Tripo textures are 2048 px (DXT1 + normal): cap them for Quest (512 ASTC) and PC (1024).</summary>
        internal static void TrimTextures()
        {
            foreach (var name in Fits.Keys)
            {
                var g = AssetDatabase.LoadAssetAtPath<GameObject>(GenFolder + "/" + name + ".prefab");
                if (g == null) continue;
                var mat = g.GetComponentInChildren<MeshRenderer>().sharedMaterial;
                foreach (var id in new[] { "_BaseMap", "_BumpMap" })
                {
                    var tex = mat.GetTexture(id);
                    if (tex == null || !(AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) is TextureImporter ti)) continue;
                    ti.maxTextureSize = id == "_BaseMap" ? 1024 : 512;
                    var a = ti.GetPlatformTextureSettings("Android");
                    a.overridden = true; a.maxTextureSize = 512; a.format = TextureImporterFormat.ASTC_6x6;
                    ti.SetPlatformTextureSettings(a);
                    ti.SaveAndReimport();
                }
            }
        }

        /// <summary>Wires the six Tripo weapon meshes into their EW_* kits (additive: only these weapons, not the bodies or spawn table).</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Apply Tripo Weapon Meshes (additive)")]
        public static void ApplyTripoMeshes()
        {
            TrimTextures();
            foreach (var n in Fits.Keys) BuildWeapons(n);
            AssetDatabase.SaveAssets();
            Debug.Log("[EnemyWeaponBuilder] Tripo weapon meshes applied.");
        }

        private static void MakePart(Transform parent, Part p, Material mat)
        {
            var go = GameObject.CreatePrimitive(p.type);
            go.name = p.name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = p.pos;
            go.transform.localRotation = Quaternion.Euler(p.euler);
            go.transform.localScale = p.scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

    }
}
