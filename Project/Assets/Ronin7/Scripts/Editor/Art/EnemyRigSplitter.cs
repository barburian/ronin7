using System.Collections.Generic;
using System.Linq;
using Ronin7.EditorTools;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Editor.Art
{
    /// <summary>
    /// P13-16: gives a 6-bone enemy body elbows, knees, ankles, hips, neck and head by SPLITTING its weights along each
    /// limb (a body whose arms or legs are smeared gets those cleaned first, see <see cref="Body"/>), and bakes face/muscle blend shapes into the same new mesh. The old bones keep their
    /// names, indices 0-5 and poses; the source mesh asset is untouched, so <see cref="Revert"/> restores the old rig.
    /// </summary>
    public static class EnemyRigSplitter
    {
        public const string Hips = "Rig_Hips", Neck = "Rig_Neck", Head = "Rig_Head", ForearmL = "Rig_ForearmL", ForearmR = "Rig_ForearmR", BladeL = "Rig_BladeL", BladeR = "Rig_BladeR",
            ShinL = "Rig_ShinL", ShinR = "Rig_ShinR", FootL = "Rig_FootL", FootR = "Rig_FootR";

        /// <summary>One smooth push on a blend shape: full at <see cref="at"/>, zero at <see cref="radius"/> (mesh units).</summary>
        internal struct Bump
        {
            public string shape; public Vector3 at, push; public float radius; public bool mirror;
            public Bump(string shape, Vector3 at, float radius, Vector3 push, bool mirror = false)
            { this.shape = shape; this.at = at; this.radius = radius; this.push = push; this.mirror = mirror; }
        }

        /// <summary>A box (mesh units) around welded cloth or a bag that hangs from the hips instead of bending with the knees.
        /// Vertices up to <see cref="grow"/> along the mesh from it belong too, never above it: a sheet's rim is found
        /// without reaching the leg behind it. Past that it fades out over 4% of the height, for sheets that are welded to the leg.
        /// <see cref="follow"/> is how much of the thigh's share it keeps at the box's outer edge; none in the middle, so a panel does not split.</summary>
        internal struct Hang
        {
            public Bounds box; public float follow, grow;
            public Hang(Vector3 min, Vector3 max, float follow, float grow)
            { box = new Bounds(); box.SetMinMax(min, max); this.follow = follow; this.grow = grow; }
        }

        /// <summary>Per-body numbers. Heights are shares of the body height from the soles, bands are full blend widths as shares of it.</summary>
        internal class Body
        {
            public string mesh; // the 6-bone source mesh
            public float elbow = 0.5f; // share of the way from the shoulder joint to the hand
            public float knee = 0.27f, ankle = 0.06f, waist = 0.52f, neck = 0.83f, head = 0.87f;
            public float elbowBand = 0.08f, kneeBand = 0.1f, ankleBand = 0.04f, waistBand = 0.1f, neckBand = 0.04f, headBand = 0.04f;
            public float chinTilt = 30f; // degrees the neck/head cuts drop towards the front, so the chin goes with the head
            /// <summary><see cref="ArmWeightCleaner.Solve"/> cut and trust, run first when the arms carry torso weight (the monk's forearms
            /// were 15-20% torso, which breaks at the elbow with 2 bones). 0 keeps the source arm weights.</summary>
            public float armCut, armTrust = 0.3f;
            /// <summary>Right shoulder joint (mesh units, mirrored for the left), 0 keeps the source's. On T-posed bodies the auto rig put it half way
            /// down the upper arm: the rest stayed level with the torso however far the arm was lowered.</summary>
            public Vector3 shoulder;
            /// <summary>The arms own everything farther than this from the middle, above the hips: hard armour with a clear gap to the chest. Replaces the source arm weights.</summary>
            public float armSide;
            public int armSmooth = 4; // more passes spread a shoulder blend that still tears over a wider strip
            public bool stiffShells; // with armCut: loose parts (thorns, bands) move whole with what they sit on
            /// <summary>0 keeps the source leg weights. Bone heat can smear both legs over each other and the torso (the monk's knee was
            /// 35% own leg, 42% other leg): then legs own everything below legFull, nothing above legNone, left and right by side.</summary>
            public float legFull, legNone, crotchBand = 0.02f;
            /// <summary>With <see cref="legNone"/>: half width of the pelvis at the hips, the leg starts beyond it (hip plates that go with the thigh).</summary>
            public float hipCut;
            public float thighCut; // the same below the hip joint, where only the crotch hangs between the thighs
            /// <summary>Right hip joint like <see cref="shoulder"/>, 0 keeps the source's.</summary>
            public Vector3 hip;
            /// <summary>Digitigrade leg: height of the backward joint between knee and ankle, 0 = a human leg.</summary>
            public float hock;
            /// <summary>Knee with a visible drum, mesh units: height, depth, radius. The shin turns around it, the thigh keeps it.</summary>
            public Vector3 kneeDrum;
            /// <summary>Right wrist, mesh units: the forearm ends in a blade that turns there on its own bone. 0 = none.</summary>
            public Vector3 wrist;
            public float wristBand;
            public bool plates; // a machine: arms, thighs and shins are pieces of their own with a rounded stub in the joint, nothing stretches
            public Vector2 stubColour; // with plates: a dark, even spot on the texture for those stubs
            public float stepLength = 0.55f, bodyMotion = 1f, skitter; // RigMotion's own numbers
            /// <summary>Upper body only, for a coat welded to the legs: source leg weights (or <see cref="legNone"/>), shins and feet carry nothing, RigMotion leaves the legs to NpcWalkAnimator.</summary>
            public bool oldLegs;
            /// <summary>With <see cref="oldLegs"/>: one stump or root ball instead of legs, RigMotion holds it still.</summary>
            public bool rooted;
            public bool armStands; // the body stands on its arms: RigMotion keeps the free one down
            /// <summary>Height of the lip line; 0 keeps the source jaw weights (Blender-weighted bodies have none).</summary>
            public float mouth, mouthBand = 0.012f;
            public float jawHalfWidth = 9f; // past this far from the middle the jaw takes nothing, for a collar that turns with the head
            /// <summary>Gives the source jaw weights back to the torso: on some bodies they reach the collar and the pauldrons, which would turn with the head.</summary>
            public bool dropJaw;
            /// <summary>The head is its own shell (neck stump inside a collar): it turns whole, and nothing else turns with it.</summary>
            public bool headShell;
            public float neckHalfWidth = 0.055f; // past this far from the middle, collars and pauldrons stay with the chest
            public float neckYield; // arm share at which the neck takes nothing: chest, arm and neck on one vertex would be 3 bones. 0 = off
            /// <summary>Loose shells at the hips (scabbards, holsters, pouches) each move as one stiff piece with the hips and the thigh.</summary>
            public bool stiffHangers;
            public Hang[] hangs = { };
            public Bump[] bumps = { };
        }

        internal static readonly Dictionary<string, Body> Bodies = new Dictionary<string, Body>
        {
            ["Stance_Monk"] = new Body { mesh = "Assets/Ronin7/Art/Generated/AI/ArmsOut/Rigged/Stance_Monk_Skinned.asset",
                armCut = 0.12f, elbow = 0.43f, knee = 0.27f, ankle = 0.07f, hip = new Vector3(0.1f, -0.045f, 0f), legFull = 0.38f, legNone = 0.51f, waist = 0.57f, neck = 0.832f, neckBand = 0.025f, head = 0.865f, headBand = 0.03f, chinTilt = 35f, mouth = 0.8805f,
                bumps = new[]
                {
                    new Bump("BrowDown", new Vector3(0.014f, 0.431f, 0.078f), 0.022f, new Vector3(-0.002f, -0.006f, 0.001f), true),
                    new Bump("BrowUp", new Vector3(0.016f, 0.434f, 0.077f), 0.025f, new Vector3(0f, 0.006f, 0f), true),
                    new Bump("Snarl", new Vector3(0.015f, 0.392f, 0.07f), 0.018f, new Vector3(0.001f, 0.005f, 0.002f), true),
                    new Bump("Snarl", new Vector3(0.03f, 0.405f, 0.06f), 0.022f, new Vector3(0f, 0.004f, 0.003f), true),
                    new Bump("Squint", new Vector3(0.021f, 0.417f, 0.07f), 0.013f, new Vector3(0f, 0.003f, 0.001f), true),
                    new Bump("Squint", new Vector3(0.021f, 0.431f, 0.073f), 0.012f, new Vector3(0f, -0.003f, 0f), true),
                    // Biceps and triceps; the forearms are under bracers.
                    new Bump("FlexR", new Vector3(0.154f, 0.193f, 0.035f), 0.036f, new Vector3(0f, 0f, 0.007f)),
                    new Bump("FlexR", new Vector3(0.158f, 0.195f, -0.025f), 0.036f, new Vector3(0f, 0f, -0.004f)),
                    new Bump("FlexL", new Vector3(-0.154f, 0.193f, 0.035f), 0.036f, new Vector3(0f, 0f, 0.007f)),
                    new Bump("FlexL", new Vector3(-0.158f, 0.195f, -0.025f), 0.036f, new Vector3(0f, 0f, -0.004f)),
                },
            },
            // P13-17 batch 1. Gas mask or closed helmets and armoured arms: no face or flex shapes. The neck cut lies flat and reaches wide, so hoses and neck guards turn with the head.
            ["Sapper"] = new Body { mesh = "Assets/Ronin7/Art/Generated/AI/ArmsOut/Rigged/Sapper_Skinned.asset",
                armCut = 0.172f, armSmooth = 30, elbow = 0.54f, knee = 0.25f, kneeBand = 0.07f, ankle = 0.08f, ankleBand = 0.08f, hip = new Vector3(0.1f, -0.045f, 0f), legFull = 0.38f, legNone = 0.5f, crotchBand = 0.04f, waist = 0.55f, neck = 0.823f, neckBand = 0.017f, head = 0.847f, headBand = 0.06f, chinTilt = 22f, neckHalfWidth = 0.1f, neckYield = 0.5f },
            ["Diver"] = new Body { mesh = "Assets/Ronin7/Art/Generated/AI/ArmsOut/Rigged/Diver_Skinned.asset",
                armCut = 0.12f, elbow = 0.45f, knee = 0.285f, ankle = 0.065f, hip = new Vector3(0.08f, -0.03f, 0f), legFull = 0.395f, legNone = 0.52f, crotchBand = 0.03f, waist = 0.57f, neck = 0.825f, neckBand = 0.03f, head = 0.843f, headBand = 0.045f, chinTilt = 8f, neckHalfWidth = 0.074f },
            ["Collector"] = new Body { mesh = "Assets/Ronin7/Art/Generated/AI/ArmsOut/Rigged/Collector_Skinned.asset",
                armCut = 0.11f, elbow = 0.42f, knee = 0.283f, ankle = 0.063f, hip = new Vector3(0.07f, -0.033f, 0f), legFull = 0.39f, legNone = 0.52f, waist = 0.57f, neck = 0.815f, neckBand = 0.025f, head = 0.84f, headBand = 0.025f, chinTilt = 15f, neckHalfWidth = 0.058f },
            ["Glass_Knight"] = new Body { mesh = "Assets/Ronin7/Art/Generated/AI/ArmsOut/Rigged/Glass_Knight_Skinned.asset",
                armCut = 0.11f, elbow = 0.43f, knee = 0.283f, ankle = 0.06f, hip = new Vector3(0.07f, -0.015f, 0f), legFull = 0.41f, legNone = 0.535f, waist = 0.59f, neck = 0.825f, neckBand = 0.03f, head = 0.84f, headBand = 0.045f, chinTilt = 15f, neckHalfWidth = 0.1f },
            // P13-17 batch 3. Sculpted jackal mask: no face shapes. Bare arms: biceps and triceps.
            ["Rust_Jackal"] = new Body { mesh = "Assets/Ronin7/Art/Generated/AI/ArmsOut/Rigged/Rust_Jackal_B_Skinned.asset",
                armCut = 0.12f, elbow = 0.45f, knee = 0.27f, ankle = 0.075f, ankleBand = 0.06f, hip = new Vector3(0.075f, -0.045f, 0f), legFull = 0.38f, legNone = 0.5f, crotchBand = 0.014f, waist = 0.55f, neck = 0.79f, neckBand = 0.03f, head = 0.815f, chinTilt = 20f, neckHalfWidth = 0.06f,
                bumps = new[]
                {
                    new Bump("FlexR", new Vector3(0.153f, 0.152f, -0.017f), 0.034f, new Vector3(0f, 0f, 0.007f)),
                    new Bump("FlexR", new Vector3(0.142f, 0.153f, -0.075f), 0.034f, new Vector3(0f, 0f, -0.004f)),
                    new Bump("FlexL", new Vector3(-0.153f, 0.152f, -0.017f), 0.034f, new Vector3(0f, 0f, 0.007f)),
                    new Bump("FlexL", new Vector3(-0.142f, 0.153f, -0.075f), 0.034f, new Vector3(0f, 0f, -0.004f)),
                } },
            // Closed helmet, bare upper arms.
            ["Slag_Hauler"] = new Body { mesh = "Assets/Ronin7/Art/Generated/AI/ArmsOut/Rigged/Slag_Hauler_Skinned.asset",
                armCut = 0.12f, elbow = 0.45f, knee = 0.275f, ankle = 0.075f, ankleBand = 0.06f, hip = new Vector3(0.095f, -0.045f, 0f), legFull = 0.35f, legNone = 0.51f, waist = 0.57f, neck = 0.84f, neckBand = 0.03f, head = 0.88f, headBand = 0.045f, chinTilt = 20f, neckHalfWidth = 0.07f,
                bumps = new[]
                {
                    new Bump("FlexR", new Vector3(0.200f, 0.180f, 0.042f), 0.045f, new Vector3(0f, 0f, 0.008f)),
                    new Bump("FlexR", new Vector3(0.220f, 0.187f, -0.066f), 0.045f, new Vector3(0f, 0f, -0.005f)),
                    new Bump("FlexL", new Vector3(-0.200f, 0.180f, 0.042f), 0.045f, new Vector3(0f, 0f, 0.008f)),
                    new Bump("FlexL", new Vector3(-0.220f, 0.187f, -0.066f), 0.045f, new Vector3(0f, 0f, -0.005f)),
                } },
            // Closed helmet, armoured arms: no face or flex shapes.
            ["Chain_Marshal"] = new Body { mesh = "Assets/Ronin7/Art/Generated/AI/ArmsOut/Rigged/Chain_Marshal_Skinned.asset",
                armCut = 0.12f, elbow = 0.45f, knee = 0.29f, ankle = 0.065f, ankleBand = 0.06f, hip = new Vector3(0.075f, -0.028f, 0f), legFull = 0.395f, legNone = 0.525f, waist = 0.57f, neck = 0.82f, neckBand = 0.03f, head = 0.845f, headBand = 0.045f, chinTilt = 12f, neckHalfWidth = 0.06f },
            // Skull with a real jaw line, bare arms.
            ["Bone_Caller"] = new Body { mesh = "Assets/Ronin7/Art/Generated/AI/ArmsOut/Rigged/Bone_Caller_Skinned.asset",
                armCut = 0.09f, elbow = 0.45f, knee = 0.27f, ankle = 0.075f, ankleBand = 0.06f, hip = new Vector3(0.09f, -0.045f, 0f), legFull = 0.38f, legNone = 0.51f, crotchBand = 0.04f, waist = 0.6f, neck = 0.825f, neckBand = 0.03f, head = 0.852f, headBand = 0.035f, chinTilt = 25f, mouth = 0.87f, neckHalfWidth = 0.08f,
                bumps = new[]
                {
                    new Bump("FlexR", new Vector3(0.150f, 0.176f, 0.007f), 0.034f, new Vector3(0f, 0f, 0.007f)),
                    new Bump("FlexR", new Vector3(0.152f, 0.180f, -0.050f), 0.034f, new Vector3(0f, 0f, -0.004f)),
                    new Bump("FlexL", new Vector3(-0.150f, 0.176f, 0.007f), 0.034f, new Vector3(0f, 0f, 0.007f)),
                    new Bump("FlexL", new Vector3(-0.152f, 0.180f, -0.050f), 0.034f, new Vector3(0f, 0f, -0.004f)),
                } },
            // P13-17 batch 4, the older bodies. Mask and hood: no face shapes. The loincloth hangs from the hips; the satchel is welded to the left thigh and swings with it.
            ["Ash-World_Scavenger"] = new Body { mesh = "Assets/Ronin7/Art/Generated/Characters3D/Enemies/Rigged/Ash-World_Scavenger_Skinned.asset",
                armCut = 0.08f, elbow = 0.35f, knee = 0.27f, hip = new Vector3(0.0827f, -0.02f, 0f), legFull = 0.35f, legNone = 0.53f, crotchBand = 0.01f, waist = 0.62f, neck = 0.82f, head = 0.85f, headBand = 0.06f, chinTilt = 15f, neckHalfWidth = 0.1f, neckYield = 0.5f, kneeBand = 0.1f, ankle = 0.07f, ankleBand = 0.06f, dropJaw = true, stiffHangers = true,
                hangs = new[]
                {
                    new Hang(new Vector3(-0.04f, -0.2f, 0.066f), new Vector3(0.04f, -0.04f, 0.2f), 0.3f, 0.04f),
                    new Hang(new Vector3(-0.07f, -0.29f, -0.2f), new Vector3(0.07f, -0.04f, -0.08f), 0.3f, 0.045f),
                },
                bumps = new[]
                {
                    new Bump("FlexR", new Vector3(0.17f, 0.275f, 0.03f), 0.036f, new Vector3(0f, 0f, 0.007f)),
                    new Bump("FlexR", new Vector3(0.17f, 0.275f, -0.03f), 0.036f, new Vector3(0f, 0f, -0.004f)),
                    new Bump("FlexL", new Vector3(-0.17f, 0.275f, 0.03f), 0.036f, new Vector3(0f, 0f, 0.007f)),
                    new Bump("FlexL", new Vector3(-0.17f, 0.275f, -0.03f), 0.036f, new Vector3(0f, 0f, -0.004f)),
                },
            },
            // Closed helmet, armoured arms.
            ["Dominion_Trooper"] = new Body { mesh = "Assets/Ronin7/Art/Generated/Characters3D/Enemies/Rigged/Dominion_Trooper_Skinned.asset",
                armCut = 0.08f, elbow = 0.35f, knee = 0.29f, hip = new Vector3(0.083f, -0.015f, 0f), legFull = 0.41f, legNone = 0.525f, crotchBand = 0.02f, waist = 0.58f, neck = 0.84f, head = 0.865f, headShell = true, kneeBand = 0.1f, ankle = 0.07f, ankleBand = 0.06f, dropJaw = true, stiffHangers = true,
            },
            // Visible face, armoured arms, modelled in a T-pose.
            ["Program_Operative_Grunt"] = new Body { mesh = "Assets/Ronin7/Art/Generated/Characters3D/Enemies/Rigged/Program_Operative_Grunt_Skinned.asset",
                shoulder = new Vector3(0.155f, 0.275f, 0f), armCut = 0.1f, armSmooth = 8, elbow = 0.45f, knee = 0.28f, hip = new Vector3(0.104f, -0.02f, 0f), legFull = 0.405f, legNone = 0.53f, crotchBand = 0.012f, waist = 0.58f, neck = 0.88f, neckBand = 0.03f, head = 0.895f, headBand = 0.03f, chinTilt = 35f, mouth = 0.896f, neckHalfWidth = 0.065f, kneeBand = 0.1f, ankle = 0.07f, ankleBand = 0.06f, dropJaw = true, stiffHangers = true,
                bumps = new[]
                {
                    new Bump("BrowDown", new Vector3(0.015f, 0.45f, 0.061f), 0.021f, new Vector3(-0.002f, -0.006f, 0.001f), true),
                    new Bump("BrowUp", new Vector3(0.017f, 0.458f, 0.06f), 0.019f, new Vector3(0f, 0.006f, 0f), true),
                    new Bump("Snarl", new Vector3(0.012f, 0.403f, 0.061f), 0.016f, new Vector3(0.001f, 0.005f, 0.002f), true),
                    new Bump("Snarl", new Vector3(0.027f, 0.412f, 0.05f), 0.02f, new Vector3(0f, 0.004f, 0.003f), true),
                    new Bump("Squint", new Vector3(0.02f, 0.431f, 0.056f), 0.012f, new Vector3(0f, 0.003f, 0.001f), true),
                    new Bump("Squint", new Vector3(0.02f, 0.443f, 0.058f), 0.012f, new Vector3(0f, -0.003f, 0f), true),
                },
            },
            // Visible face, sleeves. The front and back panels hang from the hips.
            ["Iron_Dojo_Warden-Cadre"] = new Body { mesh = "Assets/Ronin7/Art/Generated/Characters3D/Enemies/Rigged/Iron_Dojo_Warden-Cadre_Skinned.asset",
                armCut = 0.1f, elbow = 0.35f, knee = 0.28f, hip = new Vector3(0.0827f, -0.02f, 0f), legFull = 0.36f, legNone = 0.53f, crotchBand = 0.01f, waist = 0.62f, neck = 0.85f, head = 0.872f, chinTilt = 35f, headShell = true, mouth = 0.871f, kneeBand = 0.1f, ankle = 0.07f, ankleBand = 0.06f, dropJaw = true, stiffHangers = true,
                hangs = new[]
                {
                    new Hang(new Vector3(-0.055f, -0.3f, 0.066f), new Vector3(0.055f, -0.04f, 0.2f), 0.3f, 0.04f),
                    new Hang(new Vector3(-0.075f, -0.25f, -0.2f), new Vector3(0.075f, -0.04f, -0.079f), 0.3f, 0.045f),
                },
                bumps = new[]
                {
                    new Bump("BrowDown", new Vector3(0.016f, 0.424f, 0.05f), 0.021f, new Vector3(-0.002f, -0.006f, 0.001f), true),
                    new Bump("BrowUp", new Vector3(0.018f, 0.432f, 0.049f), 0.019f, new Vector3(0f, 0.006f, 0f), true),
                    new Bump("Snarl", new Vector3(0.012f, 0.378f, 0.057f), 0.016f, new Vector3(0.001f, 0.005f, 0.002f), true),
                    new Bump("Snarl", new Vector3(0.027f, 0.388f, 0.042f), 0.02f, new Vector3(0f, 0.004f, 0.003f), true),
                    new Bump("Squint", new Vector3(0.02f, 0.407f, 0.045f), 0.012f, new Vector3(0f, 0.003f, 0.001f), true),
                    new Bump("Squint", new Vector3(0.02f, 0.419f, 0.047f), 0.012f, new Vector3(0f, -0.003f, 0f), true),
                },
            },
            // Visible face, armoured suit, arms close to the body.
            ["Samurai-4"] = new Body { mesh = "Assets/Ronin7/Art/Generated/Characters3D/Named/Rigged/Samurai-4_Skinned.asset",
                armCut = 0.12f, elbow = 0.5f, knee = 0.3f, hip = new Vector3(0.038f, -0.01f, 0f), legFull = 0.41f, legNone = 0.545f, crotchBand = 0.02f, waist = 0.6f, neck = 0.86f, neckBand = 0.03f, head = 0.88f, headBand = 0.03f, chinTilt = 35f, mouth = 0.887f, kneeBand = 0.07f, ankle = 0.07f, ankleBand = 0.06f, dropJaw = true, stiffHangers = true,
                bumps = new[]
                {
                    new Bump("BrowDown", new Vector3(0.014f, 0.434f, 0.044f), 0.021f, new Vector3(-0.002f, -0.006f, 0.001f), true),
                    new Bump("BrowUp", new Vector3(0.016f, 0.443f, 0.043f), 0.019f, new Vector3(0f, 0.006f, 0f), true),
                    new Bump("Snarl", new Vector3(0.012f, 0.394f, 0.045f), 0.016f, new Vector3(0.001f, 0.005f, 0.002f), true),
                    new Bump("Snarl", new Vector3(0.027f, 0.402f, 0.036f), 0.02f, new Vector3(0f, 0.004f, 0.003f), true),
                    new Bump("Squint", new Vector3(0.02f, 0.418f, 0.04f), 0.012f, new Vector3(0f, 0.003f, 0.001f), true),
                    new Bump("Squint", new Vector3(0.02f, 0.43f, 0.042f), 0.012f, new Vector3(0f, -0.003f, 0f), true),
                },
            },
            // P13-17 batch 5. Clawed ember body with a sculpted mask of a face: no face shapes. The tail spikes between the legs hang from the hips.
            // Source arm weights are kept: they hold the hand repair.
            ["Obsidian-Synod_variant_03"] = new Body { mesh = "Assets/Ronin7/Art/Generated/Characters3D/Diversity/Obsidian-Synod/Rigged/Obsidian-Synod_variant_03_Skinned.asset",
                elbow = 0.38f, knee = 0.28f, hip = new Vector3(0.0707f, -0.02f, 0f), legFull = 0.39f, legNone = 0.53f, crotchBand = 0.03f, waist = 0.6f, neck = 0.83f, neckBand = 0.03f, head = 0.88f, headBand = 0.06f, chinTilt = 35f, neckHalfWidth = 0.1f, ankle = 0.08f, ankleBand = 0.08f, dropJaw = true,
                hangs = new[] { new Hang(new Vector3(-0.035f, -0.3f, -0.2f), new Vector3(0.035f, -0.05f, -0.05f), 0.3f, 0.03f) },
            },
            // Smooth ghost in a T-pose with a plain human face: small shapes.
            ["Dream_Ghost_Manifestation"] = new Body { mesh = "Assets/Ronin7/Art/Generated/Characters3D/Enemies/Rigged/Dream_Ghost_Manifestation_Skinned.asset",
                shoulder = new Vector3(0.14f, 0.25f, 0f), armCut = 0.1f, armSmooth = 8, elbow = 0.35f, knee = 0.28f, hip = new Vector3(0.102f, -0.02f, 0f), legFull = 0.4f, legNone = 0.53f, crotchBand = 0.012f, waist = 0.6f, neck = 0.84f, neckBand = 0.03f, head = 0.865f, headBand = 0.03f, chinTilt = 30f, mouth = 0.891f, neckHalfWidth = 0.065f, ankle = 0.07f, ankleBand = 0.06f, dropJaw = true,
                bumps = new[]
                {
                    new Bump("BrowDown", new Vector3(0.015f, 0.443f, 0.061f), 0.021f, new Vector3(-0.002f, -0.005f, 0.001f), true),
                    new Bump("BrowUp", new Vector3(0.017f, 0.45f, 0.06f), 0.019f, new Vector3(0f, 0.005f, 0f), true),
                    new Bump("Snarl", new Vector3(0.012f, 0.398f, 0.063f), 0.016f, new Vector3(0.001f, 0.004f, 0.002f), true),
                    new Bump("Snarl", new Vector3(0.027f, 0.405f, 0.052f), 0.02f, new Vector3(0f, 0.003f, 0.002f), true),
                    new Bump("Squint", new Vector3(0.018f, 0.427f, 0.057f), 0.011f, new Vector3(0f, 0.002f, 0.001f), true),
                    new Bump("Squint", new Vector3(0.018f, 0.438f, 0.059f), 0.011f, new Vector3(0f, -0.002f, 0f), true),
                },
            },
            // Coat, belly and boots are one welded shell: upper body only. A grinning, tusked face.
            ["Spectral_Grave-Guardian"] = new Body { mesh = "Assets/Ronin7/Art/Generated/Characters3D/Enemies/Rigged/Spectral_Grave-Guardian_Skinned.asset",
                elbow = 0.32f, elbowBand = 0.05f, waist = 0.5f, waistBand = 0.2f, oldLegs = true, rooted = true, neck = 0.83f, neckBand = 0.06f, head = 0.87f, headBand = 0.09f, chinTilt = 15f, neckHalfWidth = 0.06f, dropJaw = true },
            ["Voll_variant_01"] = new Body { mesh = "Assets/Ronin7/Art/Generated/Characters3D/Diversity/Voll/Rigged/Voll_variant_01_Skinned.asset",
                armCut = 0.15f, armSmooth = 8, elbow = 0.5f, waist = 0.5f, waistBand = 0.2f, oldLegs = true, neck = 0.825f, neckBand = 0.09f, head = 0.89f, headBand = 0.09f, chinTilt = 34f, mouth = 0.862f, mouthBand = 0.03f, neckHalfWidth = 0.101f, dropJaw = true,
                bumps = new[]
                {
                    new Bump("BrowDown", new Vector3(0.022f, 0.437f, 0.183f), 0.028f, new Vector3(-0.003f, -0.008f, 0.001f), true),
                    new Bump("BrowUp", new Vector3(0.035f, 0.445f, 0.177f), 0.03f, new Vector3(0f, 0.008f, 0f), true),
                    new Bump("Snarl", new Vector3(0.018f, 0.396f, 0.204f), 0.022f, new Vector3(0.001f, 0.007f, 0.002f), true),
                    new Bump("Snarl", new Vector3(0.042f, 0.408f, 0.19f), 0.026f, new Vector3(0f, 0.005f, 0.003f), true),
                    new Bump("Squint", new Vector3(0.037f, 0.414f, 0.177f), 0.016f, new Vector3(0f, 0.005f, 0.001f), true),
                    new Bump("Squint", new Vector3(0.037f, 0.434f, 0.171f), 0.015f, new Vector3(0f, -0.005f, 0f), true),
                },
            },
            // Glitching block body: no face, loose blocks at the hips move whole.
            ["Redaction_Construct"] = new Body { mesh = "Assets/Ronin7/Art/Generated/Characters3D/Enemies/Rigged/Redaction_Construct_Skinned.asset",
                shoulder = new Vector3(0.16f, 0.225f, 0f), armCut = 0.1f, armSmooth = 8, elbow = 0.35f, elbowBand = 0.16f, knee = 0.28f, hip = new Vector3(0.11f, -0.015f, 0f), legFull = 0.41f, legNone = 0.54f, crotchBand = 0.012f, waist = 0.6f, neck = 0.81f, neckBand = 0.03f, head = 0.845f, headBand = 0.03f, chinTilt = 20f, neckHalfWidth = 0.065f, ankle = 0.08f, ankleBand = 0.06f, dropJaw = true, stiffHangers = true,
            },
            // Beta B6-10. Armoured insect machine: narrow bands everywhere, metal does not bend. Shoulder and hip plates go with the limb.
            ["Scrap_Mantis"] = new Body { mesh = "Assets/Ronin7/Art/Generated/AI/ArmsOut/Rigged/Scrap_Mantis_Rigged_Skinned.asset",
                shoulder = new Vector3(0.09f, 0.245f, 0f), armSide = 0.085f, elbow = 0.28f, elbowBand = 0.02f, wrist = new Vector3(0.342f, 0.016f, 0.061f), wristBand = 0.008f,
                hip = new Vector3(0.066f, -0.028f, 0f), legFull = 0.56f, legNone = 0.575f, hipCut = 0.056f, thighCut = 0.048f, crotchBand = 0.008f,
                knee = 0.307f, kneeBand = 0.04f, hock = 0.205f, ankle = 0.055f, ankleBand = 0.015f,
                waist = 0.6f, waistBand = 0.08f, neck = 0.835f, neckBand = 0.03f, head = 0.885f, headBand = 0.03f, chinTilt = 35f, neckHalfWidth = 0.12f, dropJaw = true,
                plates = true, stubColour = new Vector2(0.317f, 0.542f), kneeDrum = new Vector3(-0.183f, 0.024f, 0.0245f), stepLength = 0.36f, bodyMotion = 0.7f, skitter = 1f },
            // P13-17 bosses. Visible face, leather jacket.
            ["Kaelen"] = new Body { mesh = "Assets/Ronin7/Art/Generated/AI/ArmsOut/Rigged/Kaelen_Skinned.asset",
                armCut = 0.12f, armSmooth = 8, elbow = 0.45f, knee = 0.27f, ankle = 0.065f, ankleBand = 0.06f, hip = new Vector3(0.085f, -0.04f, 0f), legFull = 0.385f, legNone = 0.515f, crotchBand = 0.025f, waist = 0.57f, neck = 0.828f, neckBand = 0.03f, head = 0.86f, headBand = 0.03f, chinTilt = 35f, mouth = 0.875f,
                bumps = new[]
                {
                    new Bump("BrowDown", new Vector3(0.014f, 0.43f, 0.058f), 0.021f, new Vector3(-0.002f, -0.006f, 0.001f), true),
                    new Bump("BrowUp", new Vector3(0.017f, 0.435f, 0.057f), 0.021f, new Vector3(0f, 0.006f, 0f), true),
                    new Bump("Snarl", new Vector3(0.013f, 0.392f, 0.057f), 0.017f, new Vector3(0.001f, 0.005f, 0.002f), true),
                    new Bump("Snarl", new Vector3(0.028f, 0.402f, 0.045f), 0.021f, new Vector3(0f, 0.004f, 0.003f), true),
                    new Bump("Squint", new Vector3(0.02f, 0.413f, 0.05f), 0.012f, new Vector3(0f, 0.003f, 0.001f), true),
                    new Bump("Squint", new Vector3(0.02f, 0.426f, 0.052f), 0.012f, new Vector3(0f, -0.003f, 0f), true),
                },
            },
            // Visible face; the beard goes with the jaw and the head, the long hair with the head.
            ["Aldric"] = new Body { mesh = "Assets/Ronin7/Art/Generated/AI/ArmsOut/Rigged/Aldric_Skinned.asset",
                armCut = 0.13f, armSmooth = 8, elbow = 0.45f, knee = 0.29f, ankle = 0.065f, ankleBand = 0.06f, hip = new Vector3(0.09f, -0.045f, 0f), legFull = 0.38f, legNone = 0.51f, crotchBand = 0.015f, waist = 0.57f, neck = 0.828f, neckBand = 0.045f, head = 0.86f, headBand = 0.06f, chinTilt = 30f, neckHalfWidth = 0.09f, neckYield = 0.3f, mouth = 0.873f,
                bumps = new[]
                {
                    new Bump("BrowDown", new Vector3(0.014f, 0.43f, 0.068f), 0.021f, new Vector3(-0.002f, -0.006f, 0.001f), true),
                    new Bump("BrowUp", new Vector3(0.017f, 0.435f, 0.067f), 0.021f, new Vector3(0f, 0.006f, 0f), true),
                    new Bump("Snarl", new Vector3(0.013f, 0.393f, 0.066f), 0.017f, new Vector3(0.001f, 0.005f, 0.002f), true),
                    new Bump("Snarl", new Vector3(0.028f, 0.403f, 0.054f), 0.021f, new Vector3(0f, 0.004f, 0.003f), true),
                    new Bump("Squint", new Vector3(0.02f, 0.413f, 0.06f), 0.012f, new Vector3(0f, 0.003f, 0.001f), true),
                    new Bump("Squint", new Vector3(0.02f, 0.426f, 0.062f), 0.012f, new Vector3(0f, -0.003f, 0f), true),
                },
            },
            // Mask over the lower face: brows and eyes only, the jaw stays shut.
            ["Sever"] = new Body { mesh = "Assets/Ronin7/Art/Generated/AI/ArmsOut/Rigged/Sever2_Skinned.asset",
                armCut = 0.12f, elbow = 0.45f, knee = 0.26f, ankle = 0.065f, ankleBand = 0.06f, hip = new Vector3(0.08f, -0.045f, 0f), legFull = 0.38f, legNone = 0.51f, crotchBand = 0.015f, waist = 0.57f, neck = 0.8f, neckBand = 0.03f, head = 0.832f, headBand = 0.03f, chinTilt = 30f,
                bumps = new[]
                {
                    new Bump("BrowDown", new Vector3(0.014f, 0.396f, 0.07f), 0.021f, new Vector3(-0.002f, -0.006f, 0.001f), true),
                    new Bump("BrowUp", new Vector3(0.017f, 0.401f, 0.069f), 0.021f, new Vector3(0f, 0.006f, 0f), true),
                    new Bump("Squint", new Vector3(0.02f, 0.378f, 0.06f), 0.012f, new Vector3(0f, 0.003f, 0.001f), true),
                    new Bump("Squint", new Vector3(0.02f, 0.391f, 0.062f), 0.012f, new Vector3(0f, -0.003f, 0f), true),
                },
            },
            // Visible face; every push stops short of the round glasses, so there is no squint.
            ["Broker"] = new Body { mesh = "Assets/Ronin7/Art/Generated/AI/ArmsOut/Rigged/Broker_Skinned.asset",
                armCut = 0.12f, elbow = 0.45f, knee = 0.285f, ankle = 0.065f, ankleBand = 0.06f, hip = new Vector3(0.06f, -0.043f, 0f), legFull = 0.38f, legNone = 0.51f, crotchBand = 0.03f, waist = 0.57f, neck = 0.812f, neckBand = 0.03f, head = 0.843f, headBand = 0.03f, chinTilt = 35f, neckHalfWidth = 0.08f, mouth = 0.858f,
                bumps = new[]
                {
                    new Bump("BrowDown", new Vector3(0.016f, 0.442f, 0.071f), 0.016f, new Vector3(-0.001f, -0.005f, 0.001f), true),
                    new Bump("BrowUp", new Vector3(0.018f, 0.446f, 0.069f), 0.018f, new Vector3(0f, 0.006f, 0f), true),
                    new Bump("Snarl", new Vector3(0.013f, 0.369f, 0.066f), 0.014f, new Vector3(0.001f, 0.005f, 0.002f), true),
                    new Bump("Snarl", new Vector3(0.025f, 0.37f, 0.055f), 0.013f, new Vector3(0f, 0.004f, 0.003f), true),
                },
            },
            // Visible face, vest and sleeves.
            ["Ronin-7_Edition_Clone"] = new Body { mesh = "Assets/Ronin7/Art/Generated/Characters3D/Named/Rigged/Ronin-7_Edition_Clone_Skinned.asset",
                armCut = 0.1f, armSmooth = 8, elbow = 0.45f, knee = 0.28f, ankle = 0.08f, ankleBand = 0.06f, hip = new Vector3(0.0714f, -0.02f, 0f), legFull = 0.365f, legNone = 0.53f, crotchBand = 0.012f, waist = 0.6f, neck = 0.85f, neckBand = 0.03f, head = 0.875f, headBand = 0.03f, chinTilt = 35f, mouth = 0.883f, dropJaw = true,
                bumps = new[]
                {
                    new Bump("BrowDown", new Vector3(0.014f, 0.434f, 0.061f), 0.021f, new Vector3(-0.002f, -0.006f, 0.001f), true),
                    new Bump("BrowUp", new Vector3(0.017f, 0.442f, 0.058f), 0.019f, new Vector3(0f, 0.006f, 0f), true),
                    new Bump("Snarl", new Vector3(0.012f, 0.39f, 0.054f), 0.016f, new Vector3(0.001f, 0.005f, 0.002f), true),
                    new Bump("Snarl", new Vector3(0.027f, 0.399f, 0.04f), 0.02f, new Vector3(0f, 0.004f, 0.003f), true),
                    new Bump("Squint", new Vector3(0.02f, 0.418f, 0.051f), 0.012f, new Vector3(0f, 0.003f, 0.001f), true),
                    new Bump("Squint", new Vector3(0.02f, 0.43f, 0.054f), 0.012f, new Vector3(0f, -0.003f, 0f), true),
                },
            },
            // Coat welded to the legs: upper body only. The legs fade in towards the coat's sides and hem, so its front does not split.
            // The high collar turns with the head; the lower tusks and the chin go with the jaw.
            ["Kerrax"] = new Body { mesh = "Assets/Ronin7/Art/Generated/Characters3D/Named/Rigged/Kerrax_Skinned.asset",
                armCut = 0.14f, armSmooth = 40, elbow = 0.5f, waist = 0.47f, waistBand = 0.12f, oldLegs = true, legFull = 0.15f, legNone = 0.45f, crotchBand = 0.2f, neck = 0.81f, neckBand = 0.12f, neckYield = 0.11f, neckHalfWidth = 0.19f, head = 0.9f, headBand = 0.09f, chinTilt = 31f, mouth = 0.888f, mouthBand = 0.03f, jawHalfWidth = 0.1f, dropJaw = true,
                bumps = new[]
                {
                    new Bump("BrowDown", new Vector3(0.022f, 0.45f, 0.112f), 0.028f, new Vector3(-0.003f, -0.007f, 0.001f), true),
                    new Bump("BrowUp", new Vector3(0.032f, 0.455f, 0.106f), 0.028f, new Vector3(0f, 0.007f, 0f), true),
                    new Bump("Snarl", new Vector3(0.02f, 0.404f, 0.129f), 0.018f, new Vector3(0.001f, 0.006f, 0.002f), true),
                    new Bump("Snarl", new Vector3(0.045f, 0.408f, 0.116f), 0.024f, new Vector3(0f, 0.005f, 0.003f), true),
                    new Bump("Squint", new Vector3(0.034f, 0.429f, 0.1f), 0.014f, new Vector3(0f, 0.004f, 0.001f), true),
                    new Bump("Squint", new Vector3(0.034f, 0.447f, 0.106f), 0.013f, new Vector3(0f, -0.004f, 0f), true),
                },
            },
            // Sculpted fox mask, armoured body: no face or flex shapes.
            ["Vane"] = new Body { mesh = "Assets/Ronin7/Art/Generated/AI/ArmsOut/Rigged/Vane_Skinned.asset",
                armCut = 0.12f, armSmooth = 8, elbow = 0.45f, knee = 0.29f, ankle = 0.065f, ankleBand = 0.06f, hip = new Vector3(0.06f, -0.037f, 0f), legFull = 0.385f, legNone = 0.52f, crotchBand = 0.02f, waist = 0.6f, neck = 0.835f, neckBand = 0.03f, head = 0.865f, headBand = 0.03f, chinTilt = 30f },
            // Smooth ember head without a mouth, bare thin limbs of glass: no face or flex shapes.
            ["Maelgorn_Boss"] = new Body { mesh = "Assets/Ronin7/Art/Generated/AI/ArmsOut/Rigged/Maelgorn_Skinned.asset",
                armCut = 0.12f, armSmooth = 8, elbow = 0.45f, knee = 0.275f, ankle = 0.065f, ankleBand = 0.06f, hip = new Vector3(0.055f, 0.01f, 0f), legFull = 0.43f, legNone = 0.56f, crotchBand = 0.02f, waist = 0.62f, neck = 0.84f, neckBand = 0.03f, head = 0.87f, headBand = 0.03f, chinTilt = 30f },
            // A rock with crowns of spikes that stands on its long arms, no legs, head or face: the whole trunk turns as one stiff piece (hardly anything on the hips, nothing on legs, neck and head).
            ["The-Warden"] = new Body { mesh = "Assets/Ronin7/Art/Generated/Characters3D/Named/Rigged/The-Warden_Skinned.asset",
                armCut = 0.17f, armTrust = 0.2f, armSmooth = 5, stiffShells = true, elbow = 0.5f, waist = 0.41f, waistBand = 0.02f, oldLegs = true, rooted = true, armStands = true, legFull = 0.001f, legNone = 0.002f, neck = 0.77f, head = 0.85f, neckHalfWidth = 0.000001f, dropJaw = true },
        };

        /// <summary>Splits the baked enemy prefab in place. Repeatable: it always starts from the source mesh.</summary>
        public static void Apply(string name)
        {
            string path = "Assets/Ronin7/Prefabs/Roguelike/Enemies/" + name + ".prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                // What later steps did to the arms stays: the elbows hung by eye, and the fists, which are closed again from the open hand.
                var elbows = new[] { ForearmL, ForearmR }.Select(n => SettingsPanelBuilder.FindChildByName(root.transform, n)).Select(t => t != null ? t.localRotation : Quaternion.identity).ToArray();
                EnemyFistBuilder.Open(root, name);
                Split(root, name);
                SettingsPanelBuilder.FindChildByName(root.transform, ForearmL).localRotation = elbows[0];
                SettingsPanelBuilder.FindChildByName(root.transform, ForearmR).localRotation = elbows[1];
                if (EnemyPrefabBaker.FitsStride(name)) EnemyPrefabBaker.FitStride(root); // the hip joints may have moved
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            if (System.Array.IndexOf(EnemyFistBuilder.Bodies, name) >= 0) EnemyFistBuilder.Apply(name);
        }

        internal static void Split(GameObject root, string name)
        {
            Body body = Bodies[name];
            Revert(root, name);
            var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Mesh source = smr.sharedMesh;
            Vector3[] v = source.vertices;
            var bones = smr.bones.ToList();
            var binds = source.bindposes.ToList();
            Matrix4x4 meshToWorld = bones[0].localToWorldMatrix * binds[0];
            if (body.shoulder != Vector3.zero || body.hip != Vector3.zero)
            {
                foreach (var (bone, side, joint) in new[] { (NpcRigSolver.BoneArmL, -1f, body.shoulder), (NpcRigSolver.BoneArmR, 1f, body.shoulder),
                    (NpcRigSolver.BoneLegL, -1f, body.hip), (NpcRigSolver.BoneLegR, 1f, body.hip) })
                {
                    if (joint == Vector3.zero) continue;
                    bones[bone].position = meshToWorld.MultiplyPoint3x4(Vector3.Scale(joint, new Vector3(side, 1f, 1f)));
                    binds[bone] = bones[bone].worldToLocalMatrix * meshToWorld;
                }
                source = Object.Instantiate(source); // the source asset keeps its own joints
                source.bindposes = binds.ToArray();
                smr.sharedMesh = source;
            }
            BoneWeight[] solved = body.armCut > 0f
                ? ArmWeightCleaner.Solve(source, smr.bones.Select(t => t.name).ToArray(), body.armCut, body.armTrust, body.armSmooth, body.stiffShells) : source.boneWeights;
            float[][] w = solved.Select(b =>
            {
                var x = new float[20]; // most bones a split rig can have
                x[b.boneIndex0] += b.weight0; x[b.boneIndex1] += b.weight1; x[b.boneIndex2] += b.weight2; x[b.boneIndex3] += b.weight3;
                return x;
            }).ToArray();
            if (body.dropJaw) foreach (float[] x in w) { x[NpcRigSolver.BoneBody] += x[NpcRigSolver.BoneJaw]; x[NpcRigSolver.BoneJaw] = 0f; }
            float height = source.bounds.size.y, soles = source.bounds.min.y;

            if (body.armSide > 0f)
                for (int i = 0; i < v.Length; i++)
                {
                    // Below the chest the arms are far out, past the hip plates; the toes reach as far but lie lower than any hand.
                    float x = Mathf.Abs(v[i].x) / height, arm = Mathf.SmoothStep(0f, 1f, (x - Mathf.Lerp(body.armSide, 0.2f, Mathf.InverseLerp(0.65f, 0.6f, (v[i].y - soles) / height))) / 0.01f);
                    if (v[i].y - soles < 0.2f * height) arm = 0f;
                    System.Array.Clear(w[i], 0, w[i].Length);
                    w[i][v[i].x < 0f ? NpcRigSolver.BoneArmL : NpcRigSolver.BoneArmR] = arm;
                    w[i][NpcRigSolver.BoneBody] = 1f - arm;
                }

            if (body.legNone > 0f)
                for (int i = 0; i < v.Length; i++)
                {
                    float sum = w[i][NpcRigSolver.BoneBody] + w[i][NpcRigSolver.BoneLegL] + w[i][NpcRigSolver.BoneLegR];
                    float leg = sum * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(body.legNone, body.legFull, (v[i].y - soles) / height));
                    leg *= Mathf.SmoothStep(0f, 1f, (Mathf.Abs(v[i].x) / height - (v[i].y < body.hip.y && body.thighCut > 0f ? body.thighCut : body.hipCut)) / body.crotchBand); // the hips hold the crotch: left, hips and right on one vertex would be 3 bones
                    w[i][NpcRigSolver.BoneBody] = sum - leg;
                    w[i][NpcRigSolver.BoneLegL] = v[i].x < 0f ? leg : 0f;
                    w[i][NpcRigSolver.BoneLegR] = v[i].x < 0f ? 0f : leg;
                }

            int Index(string bone) => bones.FindIndex(t => t.name == bone);
            Vector3 Joint(int bone) => binds[bone].inverse.GetColumn(3);
            // Middle of what the bone owns in a thin slice at p, across dir.
            Vector3 Middle(int bone, Vector3 p, Vector3 dir)
            {
                Vector3[] near = v.Where((x, i) => w[i][bone] > 0.6f && Mathf.Abs(Vector3.Dot(x - p, dir)) < 0.015f * height).ToArray();
                if (near.Length == 0 && body.oldLegs && bone != 0 && bone != NpcRigSolver.BoneArmL && bone != NpcRigSolver.BoneArmR) return p; // a body without legs: these bones carry nothing
                if (near.Length == 0) throw new System.InvalidOperationException($"[EnemyRigSplitter] {name}: {bones[bone].name} owns nothing at {p}.");
                var b = new Bounds(near[0], Vector3.zero);
                foreach (Vector3 x in near) b.Encapsulate(x);
                return b.center + dir * Vector3.Dot(p - b.center, dir);
            }
            // New bone at the joint; it takes over the parent's weight past the joint along dir.
            void Add(string from, string bone, string parent, Vector3 joint, Vector3 cut, Vector3 dir, float band, float halfWidth = 9f, bool carries = true, float drum = 0f)
            {
                int f = Index(from), n = bones.Count;
                Transform t = new GameObject(bone).transform;
                t.SetParent(bones.Find(b => b.name == parent) ?? smr.rootBone, false);
                t.position = meshToWorld.MultiplyPoint3x4(joint);
                bones.Add(t);
                binds.Add(t.worldToLocalMatrix * meshToWorld);
                for (int i = 0; carries && i < v.Length; i++)
                {
                    float past = Vector3.Dot(v[i] - cut, dir);
                    if (drum > 0f) past = Mathf.Min(past, new Vector2(v[i].y - joint.y, v[i].z - joint.z).magnitude - drum);
                    float moved = w[i][f] * Mathf.SmoothStep(0f, 1f, past / (band * height) + 0.5f)
                                          * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(v[i].x - joint.x) / (halfWidth * height) * 3f - 3f)); // gone at 4/3 of it
                    if (bone == Neck && body.neckYield > 0f)
                        moved *= 1f - Mathf.SmoothStep(0f, 1f, (w[i][NpcRigSolver.BoneArmL] + w[i][NpcRigSolver.BoneArmR]) / body.neckYield);
                    w[i][n] += moved;
                    w[i][f] -= moved;
                }
            }

            foreach (var (arm, forearm) in new[] { (NpcWalkAnimator.ArmLBoneName, ForearmL), (NpcWalkAnimator.ArmRBoneName, ForearmR) })
            {
                int a = Index(arm);
                Vector3 shoulder = Joint(a);
                EnemyPrefabBaker.MeasureArm(smr, arm, out Vector3 dir, out var pts); // bone space is unrotated: same axes as the mesh
                float reach = pts.Max(p => Vector3.Dot(p, dir));
                Vector3 hand = Vector3.zero;
                Vector3[] tip = pts.Where(p => Vector3.Dot(p, dir) > reach * 0.85f).ToArray();
                foreach (Vector3 p in tip) hand += p / tip.Length;
                Vector3 elbow = Middle(a, shoulder + hand * body.elbow, hand.normalized);
                Add(arm, forearm, arm, elbow, elbow, hand.normalized, body.elbowBand);
                Transform bone = bones[bones.Count - 1];
                foreach (Transform held in bones[a].Cast<Transform>().Where(t => t != bone).ToArray()) held.SetParent(bone, true);
                if (body.wrist == Vector3.zero) continue;
                Vector3 wrist = Vector3.Scale(body.wrist, new Vector3(Mathf.Sign(shoulder.x), 1f, 1f));
                Add(forearm, forearm == ForearmL ? BladeL : BladeR, forearm, wrist, wrist, (wrist - elbow).normalized, body.wristBand);
                foreach (Transform held in bone.Cast<Transform>().Where(t => t.name == EnemyWeaponDefinition.MainSocket || t.name == EnemyWeaponDefinition.OffSocket).ToArray())
                    held.SetParent(bones[bones.Count - 1], true); // the blade is the weapon, the shield strap stays on the forearm
            }
            foreach (var (leg, shin, foot) in new[] { (NpcWalkAnimator.LegLBoneName, ShinL, FootL), (NpcWalkAnimator.LegRBoneName, ShinR, FootR) })
            {
                int l = Index(leg);
                Vector3 At(float share) { Vector3 p = Joint(l); p.y = soles + share * height; return Middle(l, p, Vector3.up); }
                Vector3 knee = At(body.knee), hock = body.hock > 0f ? At(body.hock) : knee, ankle = At(body.ankle);
                if (body.kneeDrum.z > 0f) { knee.y = body.kneeDrum.x; knee.z = body.kneeDrum.y; }
                Add(leg, shin, leg, knee, knee + Vector3.up * (body.kneeDrum.z * 0.3f), Vector3.down, body.kneeBand, carries: !body.oldLegs, drum: body.kneeDrum.z);
                string shank = shin;
                if (body.hock > 0f)
                    Add(shin, shank = leg == NpcWalkAnimator.LegLBoneName ? RigMotion.HockL : RigMotion.HockR, shin, hock, hock, Vector3.down, body.kneeBand);
                Add(shank, foot, shank, ankle, ankle, Vector3.down, body.ankleBand, carries: !body.oldLegs);
            }
            string torso = NpcWalkAnimator.BodyBoneName;
            Vector3 On(float share) => Middle(0, new Vector3(0f, soles + share * height, 0f), Vector3.up);
            Vector3 waist = On(body.waist), neck = On(body.neck), head = On(body.head);
            Vector3 up = Quaternion.AngleAxis(body.chinTilt, Vector3.right) * Vector3.up;
            Vector3 pelvis = waist; pelvis.y = Joint(Index(NpcWalkAnimator.LegLBoneName)).y;
            Add(torso, Hips, null, pelvis, waist, Vector3.down, body.waistBand);
            Add(torso, Neck, torso, neck, neck, up, body.neckBand, body.neckHalfWidth);
            Add(Neck, Head, Neck, head, head, up, body.headBand);
            if (body.headShell)
            {
                int[] own = Shells(v, source.triangles).OrderByDescending(s => s.Max(i => v[i].y)).First();
                int chest = Index(torso), n = Index(Neck), h = Index(Head);
                for (int i = 0; i < v.Length; i++) { w[i][chest] += w[i][n] + w[i][h]; w[i][n] = w[i][h] = 0f; }
                foreach (int i in own) { System.Array.Clear(w[i], 0, w[i].Length); w[i][h] = 1f; }
            }
            int jaw = Index(NpcWalkAnimator.JawBoneName), skull = Index(Head);
            bones[jaw].SetParent(bones[skull], true);
            if (body.mouth > 0f)
                for (int i = 0; i < v.Length; i++)
                {
                    float open = w[i][skull] * Mathf.SmoothStep(0f, 1f, (soles + body.mouth * height - v[i].y) / (body.mouthBand * height) + 0.5f)
                                             * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.01f, 0.05f, (v[i].z - head.z) / height)) // front of the face only
                                             * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(v[i].x) / (body.jawHalfWidth * height) * 3f - 3f));
                    w[i][jaw] += open;
                    w[i][skull] -= open;
                }

            int hips = Index(Hips);
            int[] legs = new[] { NpcWalkAnimator.LegLBoneName, NpcWalkAnimator.LegRBoneName, ShinL, ShinR, FootL, FootR }.Select(Index).ToArray();
            foreach (Hang hang in body.hangs)
            {
                float[] inside = Reached(v, source.triangles, hang, 0.04f * height);
                float edge = v.Where((x, i) => inside[i] > 0f).Max(x => Mathf.Abs(x.x));
                for (int i = 0; i < v.Length; i++)
                {
                    if (inside[i] <= 0f || w[i][NpcRigSolver.BoneArmL] + w[i][NpcRigSolver.BoneArmR] > 0f) continue;
                    float thigh = legs.Sum(b => w[i][b]) * hang.follow * Mathf.Abs(v[i].x) / edge;
                    for (int b = 0; b < w[i].Length; b++) w[i][b] *= 1f - inside[i];
                    w[i][v[i].x < 0f ? NpcRigSolver.BoneLegL : NpcRigSolver.BoneLegR] += thigh * inside[i];
                    w[i][hips] += (1f - thigh) * inside[i];
                }
            }
            if (body.stiffHangers) StiffenHangers(v, source.triangles, w, soles, height, hips, legs);

            string path = System.IO.Path.GetDirectoryName(body.mesh).Replace('\\', '/') + "/" + name + "_Split.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) AssetDatabase.CreateAsset(mesh = Object.Instantiate(source), path);
            else EditorUtility.CopySerialized(source, mesh); // keeps the GUID on a re-run
            mesh.name = name + "_Split";
            mesh.bindposes = binds.ToArray();
            if (!body.plates) mesh.boneWeights = w.Select(Strongest2).ToArray(); // after the copy: skin data set before it is not carried over
            if (body.plates)
            {
                // The trunk bends, and so do elbow, hock and ankle: those bands stay whole. Shoulder, wrist, hip and knee are cut.
                int Part(string bone) => bone.StartsWith("Rig_Arm") || bone.StartsWith("Rig_Leg") || bone == ShinL || bone == ShinR || bone == BladeL || bone == BladeR ? Index(bone)
                    : bones[Index(bone)].parent is Transform up && bones.Contains(up) && !bone.StartsWith("Rig_Body") && bone != Hips && bone != Neck && bone != Head ? Part(up.name) : 0;
                CutPlates(source, mesh, w, bones.Select(b => Part(b.name)).ToArray(), body.stubColour);
            }
            AddShapes(mesh, body.bumps);
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
            smr.sharedMesh = mesh;
            smr.bones = bones.ToArray();
            var motion = new SerializedObject(root.AddComponent<RigMotion>());
            motion.FindProperty("oldLegs").boolValue = body.oldLegs;
            motion.FindProperty("rooted").boolValue = body.rooted;
            motion.FindProperty("armStands").boolValue = body.armStands;
            motion.FindProperty("stepLength").floatValue = body.stepLength;
            motion.FindProperty("bodyMotion").floatValue = body.bodyMotion;
            motion.FindProperty("skitter").floatValue = body.skitter;
            motion.FindProperty("armsCarried").boolValue = body.wrist != Vector3.zero;
            motion.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Back to the 6-bone rig and its source mesh (no-op on a body that was never split).</summary>
        public static void Revert(GameObject root, string name)
        {
            var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Transform[] bones = smr.bones;
            Transform Bone(string n) => bones.FirstOrDefault(t => t.name == n);
            if (Bone(Hips) == null) return;
            Object.DestroyImmediate(root.GetComponent<RigMotion>());
            Bone(ForearmL).localRotation = Bone(ForearmR).localRotation = Quaternion.identity; // EnemyPrefabBaker.HungByEye opens elbows
            foreach (var (arm, forearm, blade) in new[] { (NpcWalkAnimator.ArmLBoneName, ForearmL, BladeL), (NpcWalkAnimator.ArmRBoneName, ForearmR, BladeR) })
            {
                if (Bone(blade) == null) continue;
                Bone(arm).localRotation = Bone(blade).localRotation = Quaternion.identity; // EnemyPrefabBaker.MantisRest folds them
                foreach (Transform held in Bone(blade).Cast<Transform>().ToArray()) held.SetParent(Bone(forearm), true);
                Object.DestroyImmediate(Bone(blade).gameObject);
                bones = bones.Where(t => t != null).ToArray();
            }
            foreach (var (arm, forearm) in new[] { (NpcWalkAnimator.ArmLBoneName, ForearmL), (NpcWalkAnimator.ArmRBoneName, ForearmR) })
                foreach (Transform held in Bone(forearm).Cast<Transform>().ToArray()) held.SetParent(Bone(arm), true);
            Bone(NpcWalkAnimator.JawBoneName).SetParent(Bone(NpcWalkAnimator.BodyBoneName), true);
            foreach (Transform t in new[] { ForearmL, ForearmR, ShinL, ShinR, Hips, Neck }.Select(Bone).ToArray()) Object.DestroyImmediate(t.gameObject);
            smr.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Bodies[name].mesh);
            smr.bones = bones.Take(NpcRigSolver.BoneCount).ToArray();
        }

        /// <summary>One shared weight per loose shell whose middle lies at hip height: its mean, on the hips and the thigh of its side only.</summary>
        private static void StiffenHangers(Vector3[] v, int[] tris, float[][] w, float soles, float height, int hips, int[] legs)
        {
            foreach (int[] shell in Shells(v, tris).Where(s => s.Length < v.Length / 5))
            {
                float middle = (shell.Average(i => v[i].y) - soles) / height, side = shell.Average(i => v[i].x);
                if (middle < 0.3f || middle > 0.66f) continue;
                int leg = side < 0f ? NpcRigSolver.BoneLegL : NpcRigSolver.BoneLegR;
                float below = shell.Average(i => legs.Sum(b => w[i][b])); // thigh, shin and foot
                foreach (int i in shell) { System.Array.Clear(w[i], 0, w[i].Length); w[i][leg] = below; w[i][hips] = 1f - below; }
            }
        }

        /// <summary>1 in the hang's box and within its grow distance along the edges (across UV seams), then down to 0 over the fade.</summary>
        private static float[] Reached(Vector3[] v, int[] tris, Hang hang, float fade)
        {
            var far = new Dictionary<Vector3, float>();
            foreach (Vector3 p in v) far[p] = hang.box.Contains(p) ? 0f : float.MaxValue;
            for (bool moved = true; moved;)
            {
                moved = false;
                for (int i = 0; i < tris.Length; i++)
                {
                    Vector3 a = v[tris[i]], b = v[tris[i % 3 == 2 ? i - 2 : i + 1]];
                    if (far[a] > far[b]) (a, b) = (b, a);
                    float d = far[a] + (a - b).magnitude;
                    if (d < far[b] && d <= hang.grow + fade && b.y <= hang.box.max.y) { far[b] = d; moved = true; }
                }
            }
            return v.Select(p => Mathf.Clamp01(1f - (far[p] - hang.grow) / fade)).ToArray();
        }

        /// <summary>Vertex indices per connected part, joined across UV seams.</summary>
        private static IEnumerable<int[]> Shells(Vector3[] v, int[] tris)
        {
            var ids = new Dictionary<Vector3, int>();
            int[] weld = v.Select(p => { if (!ids.TryGetValue(p, out int k)) ids[p] = k = ids.Count; return k; }).ToArray();
            int[] up = Enumerable.Range(0, ids.Count).ToArray();
            int Top(int a) { while (up[a] != a) a = up[a] = up[up[a]]; return a; }
            for (int i = 0; i < tris.Length; i += 3)
                for (int k = 1; k < 3; k++) up[Top(weld[tris[i]])] = Top(weld[tris[i + k]]);
            return Enumerable.Range(0, v.Length).GroupBy(i => Top(weld[i])).Select(g => g.ToArray());
        }

        /// <summary>Cuts the skin where two parts meet (half weight each) and closes both sides with a dome that reaches into the neighbour,
        /// so the parts turn in each other like a ball joint. Source vertices keep their index, everything new is appended.</summary>
        private static void CutPlates(Mesh from, Mesh mesh, float[][] w, int[] partOf, Vector2 stubColour)
        {
            const float Bulge = 0.6f; // dome height per loop radius: enough to fill the joint when it opens
            var v = from.vertices.ToList();
            var normals = from.normals.ToList();
            var uv = from.uv.ToList();
            var skin = new List<BoneWeight>();
            int[] source = from.triangles;
            var ids = new Dictionary<Vector3, int>();
            int Weld(Vector3 p) { if (!ids.TryGetValue(p, out int k)) ids[p] = k = ids.Count; return k; }
            List<int> weld = v.Select(Weld).ToList();
            int NewVertex(Vector3 at, Vector3 normal, Vector2 colour, BoneWeight on)
            {
                v.Add(at); normals.Add(normal); uv.Add(colour); skin.Add(on); weld.Add(Weld(at));
                return v.Count - 1;
            }

            float Share(int i, int part) => Enumerable.Range(0, partOf.Length).Sum(b => partOf[b] == part ? w[i][b] : 0f);
            int[] parts = partOf.Distinct().ToArray();
            int[] home = Enumerable.Range(0, w.Length).Select(i => parts.OrderByDescending(p => Share(i, p)).First()).ToArray();
            for (int i = 0; i < w.Length; i++) skin.Add(Strongest2(w[i].Select((x, b) => b < partOf.Length && partOf[b] == home[i] ? x : 0f).ToArray()));

            var made = new Dictionary<(int, int), int>(); // (corner, corner across the cut) or (corner, -1 - part): one vertex for all triangles that share it
            // The point of the edge where both parts own the same, on a's side of the cut.
            int Cut(int a, int b)
            {
                if (made.TryGetValue((a, b), out int k)) return k;
                bool turn = weld[a] > weld[b]; // the same sum from both sides, so both rims land on one position
                int c = turn ? b : a, d = turn ? a : b;
                float fc = Share(c, home[c]) - Share(c, home[d]), fd = Share(d, home[d]) - Share(d, home[c]), t = fc / (fc + fd);
                return made[(a, b)] = NewVertex(Vector3.Lerp(v[c], v[d], t), Vector3.Lerp(normals[c], normals[d], t).normalized, Vector2.Lerp(uv[c], uv[d], t), skin[a]);
            }
            var tris = new List<int>();
            for (int t = 0; t < source.Length; t += 3)
            {
                int[] c = { source[t], source[t + 1], source[t + 2] };
                int kinds = c.Select(i => home[i]).Distinct().Count();
                if (kinds == 1) { tris.AddRange(c); continue; }
                if (kinds == 3) // three parts in one triangle: whole to the first
                {
                    int part = home[c[0]];
                    for (int k = 1; k < 3; k++)
                        c[k] = made.TryGetValue((c[k], -1 - part), out int own) ? own : made[(c[k], -1 - part)] = NewVertex(v[c[k]], normals[c[k]], uv[c[k]], skin[c[0]]);
                    tris.AddRange(c);
                    continue;
                }
                int lone = Enumerable.Range(0, 3).First(k => c.Count(i => home[i] == home[c[k]]) == 1);
                int l = c[lone], m = c[(lone + 1) % 3], n = c[(lone + 2) % 3];
                tris.AddRange(new[] { l, Cut(l, m), Cut(l, n), Cut(m, l), m, n, Cut(m, l), n, Cut(n, l) });
            }

            int[] owner = Enumerable.Range(0, tris.Count / 3).Select(t => partOf[skin[tris[t * 3]].boneIndex0]).ToArray();
            var all = tris.ToList();
            foreach (int part in parts)
            {
                var edges = Enumerable.Range(0, tris.Count).Where(c => owner[c / 3] == part)
                    .Select(c => (a: tris[c], b: tris[c % 3 == 2 ? c - 2 : c + 1])).ToList();
                var inner = new HashSet<(int, int)>(edges.Select(e => (weld[e.a], weld[e.b])));
                var next = edges.Where(e => weld[e.a] != weld[e.b] && !inner.Contains((weld[e.b], weld[e.a]))).GroupBy(e => weld[e.b]).ToDictionary(g => g.Key, g => new Queue<(int a, int b)>(g));
                foreach (int start in next.Keys.ToArray())
                    while (next[start].Count > 0)
                    {
                        var loop = new List<int>(); // against the surface's edges, so the dome faces out
                        for (int at = start; next.TryGetValue(at, out var q) && q.Count > 0; at = weld[loop[loop.Count - 1]]) loop.Add(q.Dequeue().a);
                        if (loop.Count < 3) continue;
                        Vector3 middle = loop.Aggregate(Vector3.zero, (sum, i) => sum + v[i]) / loop.Count, area = Vector3.zero;
                        for (int k = 0; k < loop.Count; k++) area += Vector3.Cross(v[loop[k]] - middle, v[loop[(k + 1) % loop.Count]] - middle);
                        area.Normalize();
                        float radius = loop.Average(i => (v[i] - middle).magnitude);
                        int[] rim = loop.Select(i => NewVertex(v[i], (v[i] - middle).normalized, stubColour, skin[i])).ToArray();
                        int tip = NewVertex(middle + area * (radius * Bulge), area, stubColour, skin[loop[0]]);
                        for (int k = 0; k < rim.Length; k++) all.AddRange(new[] { rim[k], rim[(k + 1) % rim.Length], tip });
                    }
            }
            Matrix4x4[] binds = mesh.bindposes;
            mesh.Clear(); // a re-run finds more vertices here than the source has
            mesh.SetVertices(v);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.boneWeights = skin.ToArray();
            mesh.bindposes = binds;
            mesh.SetTriangles(all, 0);
        }

        private static BoneWeight Strongest2(float[] w)
        {
            int a = System.Array.IndexOf(w, w.Max()), b = a == 0 ? 1 : 0;
            for (int k = 0; k < w.Length; k++) if (k != a && w[k] > w[b]) b = k;
            float sum = w[a] + w[b];
            return new BoneWeight { boneIndex0 = a, weight0 = w[a] / sum, boneIndex1 = w[b] > 0f ? b : 0, weight1 = w[b] / sum };
        }

        private static void AddShapes(Mesh mesh, Bump[] bumps)
        {
            Vector3[] v = mesh.vertices;
            mesh.ClearBlendShapes();
            Vector3[] flat = SmoothNormals(mesh, v);
            foreach (var shape in bumps.GroupBy(b => b.shape))
            {
                var move = new Vector3[v.Length];
                foreach (Bump b in shape)
                    for (int side = 0; side < (b.mirror ? 2 : 1); side++)
                    {
                        Vector3 flip = new Vector3(side == 0 ? 1f : -1f, 1f, 1f), at = Vector3.Scale(b.at, flip), push = Vector3.Scale(b.push, flip);
                        for (int i = 0; i < v.Length; i++)
                        {
                            float k = Mathf.Clamp01(1f - (v[i] - at).sqrMagnitude / (b.radius * b.radius));
                            move[i] += push * (k * k);
                        }
                    }
                Vector3[] bent = SmoothNormals(mesh, v.Select((x, i) => x + move[i]).ToArray());
                mesh.AddBlendShapeFrame(shape.Key, 100f, move, bent.Select((x, i) => x - flat[i]).ToArray(), null);
            }
        }

        /// <summary>Normals shared across UV seams, so a shape does not light a seam up.</summary>
        private static Vector3[] SmoothNormals(Mesh mesh, Vector3[] at)
        {
            Vector3[] v = mesh.vertices;
            var sum = new Dictionary<Vector3, Vector3>();
            int[] t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 n = Vector3.Cross(at[t[i + 1]] - at[t[i]], at[t[i + 2]] - at[t[i]]);
                for (int k = 0; k < 3; k++) { sum.TryGetValue(v[t[i + k]], out Vector3 s); sum[v[t[i + k]]] = s + n; }
            }
            return v.Select(x => sum.TryGetValue(x, out Vector3 n) ? n.normalized : Vector3.up).ToArray();
        }
    }
}
