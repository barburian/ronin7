using System;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;

namespace Ronin7.World
{
    /// <summary>
    /// P13-16: the body motion of an enemy with a split rig (EnemyRigSplitter adds it): stepping feet with leg IK, pelvis
    /// and chest weight, elbows, head tracking, hit reactions, face and muscles. It is a layer on top of what MeleeAttacker and
    /// NpcWalkAnimator posed, applied last and only for the picture: <see cref="MeleeAttacker.RestoreGamePose"/> takes it off
    /// again before the game reads a bone. While the blade can hit or be parried the arm is re-aimed so the drawn blade
    /// stays on the game's blade. Without the split bones it switches itself off.
    /// </summary>
    [DefaultExecutionOrder(100)] // after NpcWalkAnimator and MeleeAttacker
    public class RigMotion : MonoBehaviour
    {
        [Tooltip("Metres per step at walking speed.")]
        [SerializeField] private float stepLength = 0.55f;
        [Tooltip("Foot spread as a share of the rest pose.")]
        [SerializeField] private float stanceWidth = 0.85f;
        [Tooltip("Scales chest, hip, arm and head motion. Lower for heavy or stiff bodies.")]
        [SerializeField] private float bodyMotion = 1f;
        [Tooltip("Upper body only: a coat welded to the legs. NpcWalkAnimator swings the legs as before; no steps, knees, hip turn or pelvis shift.")]
        [SerializeField] private bool oldLegs;
        [Tooltip("With oldLegs: the body stands on one stump. Its base never swings; the trunk heaves and rolls over it instead.")]
        [SerializeField] private bool rooted;
        [Tooltip("The body stands on its arms: the free one steps with the gait, stays upright under the turning trunk and never lifts in an attack.")]
        [SerializeField] private bool armStands;
        [Tooltip("Insect gait, 0..1: the foot hangs, then snaps to its next spot, and lifts higher.")]
        [SerializeField] private float skitter;
        [Tooltip("Both arms are held up and folded at rest (an insect's blades): they only sway a little, against each other.")]
        [SerializeField] private bool armsCarried;

        private const float ShareOfReach = 0.5f; // a foot lands this share of a step ahead of the hips and leaves as far behind them
        private const float FootSnap = 0.9f;   // m; farther behind than this the body was teleported
        private const float FaceRange = 12f;   // m; no face or muscle writes beyond it
        private const float HitSpring = 17f, HitDamping = 13f; // rad/s, 1/s: one clear rebound

        private const float CoilDegrees = 4f;  // blade creep past the game's full draw
        // While the blade can be parried: a smaller creep, and how far (m) the hand and shoulder may be from the game's. Hand + creep
        // stay under 0.1 m at the tip, so the player parries what they see; the shoulder limit keeps the arm long enough for it.
        private const float HeldCoilDegrees = 1f, HeldSlack = 0.06f, HeldShoulder = 0.065f, HeldElbow = 25f;

        private enum B { Root, Hips, Body, LegL, LegR, ShinL, ShinR, FootL, FootR, ArmL, ArmR, ForeL, ForeR, Neck, Head, Jaw, Count }
        private static readonly string[] Names = { NpcWalkAnimator.RootBoneName, "Rig_Hips", NpcWalkAnimator.BodyBoneName,
            NpcWalkAnimator.LegLBoneName, NpcWalkAnimator.LegRBoneName, "Rig_ShinL", "Rig_ShinR", "Rig_FootL", "Rig_FootR",
            NpcWalkAnimator.ArmLBoneName, NpcWalkAnimator.ArmRBoneName, "Rig_ForearmL", "Rig_ForearmR", "Rig_Neck", "Rig_Head", NpcWalkAnimator.JawBoneName };
        private static readonly string[] ShapeNames = { "BrowDown", "BrowUp", "Snarl", "Squint", "FlexL", "FlexR" };

        private struct Foot
        {
            public Vector3 pos, from; // sole point under the ankle, world
            public float yaw, fromYaw, t; // t: 0..1 through a step, 1 = planted
            public bool Stepping => t < 1f;
        }

        public const string HockL = "Rig_HockL", HockR = "Rig_HockR";
        private readonly Transform[] bones = new Transform[(int)B.Count];
        private readonly Transform[] hocks = new Transform[2]; // digitigrade legs only: the backward joint between shin and foot
        private readonly Quaternion[] gameRot = new Quaternion[(int)B.Count];
        private Vector3 gameRootPos;
        private Transform grip; // the forearm's child that carries the held weapon
        private Quaternion gripRot, gameArm;
        private Pose gameGrip;
        private Vector3 gameShoulder;
        private bool applied;

        private MeleeAttacker melee;
        private NpcWalkAnimator walk;
        private Health health;
        private SkinnedMeshRenderer skin;
        private readonly int[] shapeIndex = new int[6];
        private readonly float[] shape = new float[6], shapeWant = new float[6], shapeSet = new float[6];

        private readonly Foot[] feet = new Foot[2];
        private readonly Vector3[] footRest = new Vector3[2]; // ankle rest from the body's floor point, in rig units
        private bool feetReady;
        private float freeArm = 1f; // share of the free arm's swing (NpcWalkAnimator.FreeArmShare)
        private Vector3 lastPos, velocity;
        private float lastYaw, yawRate, clock, drop;
        private int lastFoot;
        private float stride = 1f, swagger = 1f; // this one's own step length and body swing: two of a kind do not walk alike

        // Smoothed channels, degrees or metres.
        private Vector3 pelvis, chest, hips, armL, armR, head;
        private readonly Vector3[] elbowAxis = new Vector3[2];
        private float elbowL, elbowR, jaw, aim, hold, gait, gaitLate, calm, lean, moving, stagger, alive = 1f, stanceL, stanceR;
        private Vector2 hit, hitSpeed, hitHead; // x pitch, y roll
        private float pain;
        private MeleeAttacker.PosePhase phase;
        private Vector3 tipBefore, drawAxis, followAxis; // rig-root space

        // Beta B6-8, bow: weights 0..1 of the bow hand's and the string hand's own pose, share of the pull, seconds since the shot.
        private float bowHand, stringHand, draw, sinceShot;
        private Transform offHand;
        private Pose bowAt; // the bow and the string hand at the last drawn frame, body space
        private Vector3 handAt;
        private readonly Vector3[] armRest = new Vector3[2], hipRest = new Vector3[2];
        private const float BowAside = 0.06f; // m the body and feet move to the bow's side; farther and blades miss the body the player sees, its capsule stays put
        private const float ArrowLead = 0.15f; // m the drawn arrow lies ahead of the muzzle: about where the real one is a frame after the shot
        private const float NockAside = 0.04f; // m beside the feet; a drawn arrow farther out turns to stay in reach
        private const float Shrug = 0.09f; // m a shoulder follows its hand when the arm is too short

        // N0-9: the human walk (HumanWalk) while it moves forwards; the calculated steps do the rest.
        private const float StrideMin = 0.75f, StrideMax = 1.28f; // share of the table's stride, slow to fast
        private bool human;
        private float strideAt, strideShare = 1f, humanShare, humanNow; // humanNow: how much of it shows, attacks taken off
        private readonly Vector3[] ankleKeep = new Vector3[2], ankleLast = new Vector3[2]; // the last ankle, let go of slowly when the kind of step changes
        private readonly Vector3[] footOff = new Vector3[2]; // where the foot is, off the table's spot
        private readonly float[] rollKeep = new float[2], rollLast = new float[2];

        internal Vector3 FootPosition(int i) => feet[i].pos;
        internal bool FootPlanted(int i) => !feet[i].Stepping;
        internal Transform Bone(string name) => bones[Array.IndexOf(Names, name)];

        private void Awake() => Bind();

        internal void Bind()
        {
            melee = GetComponent<MeleeAttacker>();
            health = GetComponent<Health>();
            walk = GetComponent<NpcWalkAnimator>();
            for (int i = 0; i < bones.Length; i++) bones[i] = NpcWalkAnimator.FindDeep(transform, Names[i]);
            hocks[0] = NpcWalkAnimator.FindDeep(transform, HockL);
            hocks[1] = NpcWalkAnimator.FindDeep(transform, HockR);
            if (melee == null || walk == null || Array.IndexOf(bones, null) >= 0) { enabled = false; return; }
            walk.GaitOwned = true;
            walk.KeepsLegs = oldLegs;
            freeArm = walk.FreeArmShare;
            foreach (var s in GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (skin == null || s.name == "Visual_Skinned") skin = s;
            for (int i = 0; i < ShapeNames.Length; i++) shapeIndex[i] = skin != null ? skin.sharedMesh.GetBlendShapeIndex(ShapeNames[i]) : -1;
            for (int i = 0; i < 2; i++) footRest[i] = Quaternion.Inverse(transform.rotation) * (bones[(int)B.FootL + i].position - transform.position) / bones[0].lossyScale.y;
            for (int i = 0; i < 2; i++) { armRest[i] = bones[(int)B.ArmL + i].localPosition; hipRest[i] = bones[(int)B.LegL + i].localPosition; }
            for (int i = 0; i < 2; i++) elbowAxis[i] = ElbowAxis(bones[(int)B.ForeL + i]);
            clock = UnityEngine.Random.value * 10f; // a group must not breathe in step
            stride = UnityEngine.Random.Range(0.92f, 1.08f);
            swagger = UnityEngine.Random.Range(0.85f, 1.15f);
            lastFoot = UnityEngine.Random.Range(0, 2);
            offHand = NpcWalkAnimator.FindDeep(transform, EnemyWeaponDefinition.OffSocket);
            melee.RestoreGamePose = Restore;
        }

        /// <summary>Positive turns about it bend the elbow forwards. An arm modelled near a T-pose lies along X, where a turn about X mostly twists it.</summary>
        public static Vector3 ElbowAxis(Transform forearm)
        {
            Vector3 along = forearm.localPosition.normalized;
            return Mathf.Abs(along.x) > 0.7f ? Vector3.Cross(along, Vector3.forward).normalized : Vector3.left;
        }

        private void OnEnable() { ResetMotion(); if (health != null) health.Damaged += OnDamaged; }
        private void OnDisable() { Restore(); if (health != null) health.Damaged -= OnDamaged; }

        /// <summary>A pooled body starts from rest, not from the swing or hit it was switched off in.</summary>
        private void ResetMotion()
        {
            feetReady = false;
            pelvis = chest = hips = armL = armR = head = tipBefore = drawAxis = followAxis = Vector3.zero;
            hit = hitSpeed = hitHead = Vector2.zero;
            elbowL = elbowR = jaw = aim = hold = gait = gaitLate = lean = moving = stagger = pain = drop = bowHand = stringHand = draw = 0f;
            alive = 1f;
            human = false;
            humanShare = 0f;
            phase = MeleeAttacker.PosePhase.None;
            Array.Clear(shape, 0, shape.Length);
        }

        private void LateUpdate()
        {
            if (skin != null && !skin.isVisible) return; // off screen the bones simply stay in the game pose
            Tick(Time.deltaTime);
        }

        private void OnDamaged(DamageInfo info)
        {
            if (info.Type == DamageType.Status) return;
            Vector3 push = transform.InverseTransformDirection(info.Direction);
            push.y = 0f;
            push = push.sqrMagnitude < 1e-4f ? Vector3.back : push.normalized;
            hitSpeed += new Vector2(push.z, -push.x) * 420f; // peaks near 14 degrees
            pain = 1f;
        }

        /// <summary>Back to the pose the game logic wrote.</summary>
        internal void Restore()
        {
            if (!applied) return;
            applied = false;
            bones[0].localPosition = gameRootPos;
            for (int i = 1; i < bones.Length; i++) bones[i].localRotation = gameRot[i];
            for (int i = 0; i < 2; i++) { bones[(int)B.ArmL + i].localPosition = armRest[i]; bones[(int)B.LegL + i].localPosition = hipRest[i]; }
            if (grip != null) grip.localRotation = gripRot;
        }

        internal void Tick(float dt)
        {
            Restore();
            gameRootPos = bones[0].localPosition;
            for (int i = 1; i < bones.Length; i++) gameRot[i] = bones[i].localRotation;
            applied = true;
            grip = melee.PoseTip;
            while (grip != null && grip.parent != bones[(int)B.ForeR]) grip = grip.parent;
            if (grip != null) { gripRot = grip.localRotation; gameGrip = new Pose(grip.position, grip.rotation); }
            gameArm = bones[(int)Cutter].rotation;

            dt = Mathf.Min(dt, 0.05f);
            clock += dt;
            float scale = bones[0].lossyScale.y;
            Vector3 gameTip = melee.PoseTip.position;
            gameShoulder = bones[(int)Cutter].position;
            Track(dt);
            Drive(dt, bones[0].InverseTransformDirection(gameTip - gameShoulder).normalized);
            if (!StepHuman(dt, scale)) StepFeet(dt, scale);
            var own = (pelvis, hips, chest, armL, armR, elbowL, elbowR);
            BlendHuman(dt, scale);
            Write(dt, scale, gameTip);
            (pelvis, hips, chest, armL, armR, elbowL, elbowR) = own;
            Face(dt);
            melee.DrawEdge();
        }

        /// <summary>The arm that swings: the right, except in an off-hand cut (TwinArms).</summary>
        private B Cutter => melee.OffHandCuts ? B.ArmL : B.ArmR;

        private static float Rate(float perSecond, float dt) => 1f - Mathf.Exp(-perSecond * dt);

        private void Track(float dt)
        {
            Vector3 pos = transform.position;
            float yaw = transform.eulerAngles.y;
            if (!feetReady) { lastPos = pos; lastYaw = yaw; velocity = Vector3.zero; yawRate = 0f; }
            if (dt <= 0f) return;
            Vector3 v = (pos - lastPos) / dt;
            v.y = 0f;
            if (v.sqrMagnitude > 144f) v = Vector3.zero; // a teleport is not a sprint
            Vector3 before = velocity;
            velocity = Vector3.Lerp(velocity, v, Rate(14f, dt));
            lean = Mathf.Lerp(lean, Mathf.Clamp(Vector3.Dot(velocity - before, transform.forward) / dt, -4f, 4f), Rate(7f, dt));
            yawRate = Mathf.Lerp(yawRate, Mathf.DeltaAngle(lastYaw, yaw) / dt, Rate(8f, dt));
            lastPos = pos;
            lastYaw = yaw;
        }

        /// <summary>Turns the attack phase, speed and hits into the smoothed channels.</summary>
        private void Drive(float dt, Vector3 tipDir)
        {
            var now = melee.Phase;
            float p = melee.PhaseProgress, contact = MeleeAttacker.StrikeFraction;
            if (now != phase)
            {
                if (now == MeleeAttacker.PosePhase.Windup) drawAxis = followAxis = Vector3.zero;
                phase = now;
            }
            bool windup = now == MeleeAttacker.PosePhase.Windup, strike = now == MeleeAttacker.PosePhase.Strike;
            bool recover = now == MeleeAttacker.PosePhase.Recover, dead = now == MeleeAttacker.PosePhase.Dead;
            bool guard = now == MeleeAttacker.PosePhase.None && melee.IsPosingWeapon;
            if (windup || strike)
            {
                // The way the game swings the blade right now; coil and follow-through carry on along it.
                Vector3 axis = Vector3.Cross(tipBefore, tipDir);
                if (axis.sqrMagnitude > 1e-5f) { if (windup) drawAxis = axis.normalized; else followAxis = axis.normalized; }
            }
            tipBefore = tipDir;

            alive = Mathf.MoveTowards(alive, dead ? 0f : 1f, dt * 6f);
            moving = Mathf.Lerp(moving, Mathf.Clamp01(velocity.magnitude / 0.8f), Rate(8f, dt));
            stagger = Mathf.Lerp(stagger, now == MeleeAttacker.PosePhase.Stagger ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, p)) : 0f, Rate(9f, dt));
            pain = Mathf.MoveTowards(pain, 0f, dt * 2.5f);
            hitSpeed += (-HitSpring * HitSpring * hit - HitDamping * hitSpeed) * dt;
            hit += hitSpeed * dt;
            hitHead = Vector2.Lerp(hitHead, hit, Rate(16f, dt));

            Vector3 forward = Quaternion.Euler(0f, lastYaw, 0f) * Vector3.forward;
            float ahead = Vector3.Dot(feet[0].pos - feet[1].pos, forward) / stepLength;
            gait = Mathf.Lerp(gait, oldLegs ? -walk.LegSwing : Mathf.Clamp(ahead, -1f, 1f) * moving, Rate(14f, dt));
            gaitLate = Mathf.Lerp(gaitLate, gait, Rate(9f, dt)); // chest and arms follow the hips
            calm = Mathf.MoveTowards(calm, now == MeleeAttacker.PosePhase.None ? 1f : 0f, dt * 6f); // attacks keep their own body motion

            // One signed coil drives hips and chest: + = right shoulder back. A right-to-left backhand coils the other way.
            float side = melee.PoseDirection is StrikeDirection.Right or StrikeDirection.Draw ? -1f // an archer stands side-on behind the bow arm
                : melee.PoseDirection is StrikeDirection.Aim or StrikeDirection.Level or StrikeDirection.Kneel or StrikeDirection.Plant ? 0f : 1f;
            if (melee.OffHandCuts) side = -side;
            bool still = melee.PoseDirection is StrikeDirection.Draw or StrikeDirection.Level or StrikeDirection.Kneel; // the aim is held from the windup until the shot leaves, no lunge
            bool bow = melee.DrawsBow, shot = recover && bowHand > 0f; // shot: the arrow just left
            if (bow)
            {
                float w = windup ? p : 1f;
                stringHand = RigMotionCurves.HandToString(w); bowHand = Mathf.Max(bowHand, stringHand); draw = RigMotionCurves.BowDraw(w);
                sinceShot = 0f;
                followAxis = Vector3.zero;
            }
            else if (shot)
            {
                sinceShot += dt;
                stringHand = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.14f, 0.5f, sinceShot));
                bowHand = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.6f, sinceShot));
            }
            else { bowHand = Mathf.MoveTowards(bowHand, 0f, dt * 7f); stringHand = Mathf.MoveTowards(stringHand, 0f, dt * 7f); } // cancelled: let go
            float hipCoil = 0f, chestCoil = 0f, crouch = 0f, push = 0f, bend = 0f;
            float elbowWant = armStands ? 14f * moving * (0.5f + 0.5f * gait) : 20f + moving * Mathf.Lerp(8f, 22f * gaitLate, calm), aimWant = guard ? 1f : 0f;
            float stanceWantL = 0.1f, stanceWantR = -0.1f;
            if (windup || strike && still)
            {
                if (strike) p = 1f;
                hipCoil = RigMotionCurves.HipCoil(p); chestCoil = RigMotionCurves.ChestCoil(p);
                crouch = 0.05f * chestCoil; push = -0.07f * hipCoil; bend = -1f * chestCoil;
                elbowWant = still ? 6f : RigMotionCurves.ElbowCock(p); aimWant = 1f;
                stanceWantR = -0.2f;
                if (bow) { stanceWantL = -0.16f; stanceWantR = 0.16f; crouch = push = 0f; } // side-on: the bow's foot leads
            }
            else if (strike)
            {
                hipCoil = Mathf.LerpUnclamped(0.5f, -0.8f, RigMotionCurves.Swing(p, contact * 0.7f, 0.1f));
                chestCoil = Mathf.LerpUnclamped(1f, -0.9f, RigMotionCurves.Swing(p, contact, 0.3f));
                float land = Mathf.Clamp01(p / contact), after = Mathf.InverseLerp(contact, 1f, p);
                crouch = 0.05f + 0.04f * after; push = Mathf.Lerp(-0.04f, 0.05f, land) + 0.08f * after; bend = Mathf.LerpUnclamped(-1f, 13f, RigMotionCurves.Swing(p, contact, 0.35f));
                elbowWant = 26f * RigMotionCurves.Follow(p, contact); aimWant = p < contact ? 1f : 0f;
                stanceWantL = 0.3f; stanceWantR = -0.16f;
            }
            else if (recover)
            {
                float left = shot ? 0f : 1f - Mathf.SmoothStep(0f, 1f, p / 0.8f); // no lunge after an arrow
                hipCoil = -0.8f * left; chestCoil = -0.9f * left; crouch = 0.09f * left; push = 0.13f * left; bend = 13f * left;
                elbowWant = Mathf.Lerp(20f, 34f, left);
                if (p < 0.35f) stanceWantL = 0.3f;
            }
            else if (guard) { crouch = 0.03f * (1f - moving); elbowWant = 38f; }
            float m = bodyMotion;
            float breath = Mathf.Sin(clock * 2.1f), shift = Mathf.Sin(clock * 0.8f) * (1f - moving) * (windup || strike ? 0f : 1f);
            float sway = oldLegs ? Mathf.Clamp(2f * (gaitLate - gait), -1f, 1f) : feet[0].Stepping ? 1f : feet[1].Stepping ? -1f : 0f; // weight over the planted foot
            float speed = Vector3.Dot(velocity, forward);
            float reel = Mathf.Sin(clock * 5f) * stagger;

            Vector3 pelvisWant = new Vector3(Mathf.Lerp(0.025f, 0.055f, calm) * sway * moving + 0.03f * shift + 0.03f * reel,
                -0.025f + 0.015f * moving - crouch - 0.08f * stagger + 0.004f * breath, push - 0.07f * stagger);
            Vector3 hipsWant = new Vector3(bend * 0.4f, side * 22f * hipCoil + 9f * swagger * gait, 4f * sway * moving + 3f * shift);
            // The game's own torso twist only knows one side, so the chest target is absolute and that part is taken off.
            Vector3 chestWant = new Vector3(bend + 3f * Mathf.Clamp(speed, -1f, 2f) + 2f * lean * calm + 1.2f * breath + 13f * stagger,
                side * 34f * chestCoil - Mathf.Lerp(11f * gait, 14f * swagger * gaitLate, calm) + 6f * reel, -Mathf.Lerp(2.5f, 4f, calm) * sway * moving - 4f * shift - Mathf.Clamp(yawRate * 0.03f, -6f, 6f) + 6f * reel);
            if (bowHand > 0f) // square while the hand finds the string, then the chest opens half side-on; farther and the string arm sinks into it
            {
                // Down and back first: the short arms only meet on the string when the arrow passes over the shoulders, at the chin.
                float low = Mathf.Min(1f, draw * 1.7f);
                pelvisWant = Vector3.Lerp(pelvisWant, new Vector3(BowAside * low, -0.03f - 0.12f * low, -0.07f * low), bowHand);
                hipsWant.y = Mathf.Lerp(hipsWant.y, -24f * draw, bowHand);
                chestWant = Vector3.Lerp(chestWant, new Vector3(-3f * draw, Mathf.Lerp(6f, -16f, draw), 0f), bowHand);
            }
            if (oldLegs) pelvisWant = hipsWant = Vector3.zero;
            if (rooted)
            {
                // Each haul: the stump sinks and the trunk falls forward between the sways, then rises over the leading side.
                float haul = moving * (1f - Mathf.Abs(walk.LegSwing));
                pelvisWant = new Vector3(0f, -0.05f * haul - 0.6f * crouch - 0.07f * stagger, 0.5f * push);
                chestWant += new Vector3(6f * haul + 1.5f * breath, 0f, 7f * gait);
            }
            bool fast = strike || windup && p > 0.8f;
            pelvis = Vector3.Lerp(pelvis, pelvisWant, Rate(fast ? 26f : 11f, dt));
            hips = Vector3.Lerp(hips, hipsWant * m, Rate(fast ? 40f : 13f, dt));
            chest = Vector3.Lerp(chest, chestWant * m, Rate(fast ? 30f : 10f, dt));

            // Free arm: opposite the legs, out for balance in the coil, thrown back by the strike.
            float coil = Mathf.Max(0f, chestCoil), thrown = Mathf.Max(0f, -chestCoil);
            bool shield = melee.HasShield;
            Vector3 armLWant = shield ? Vector3.zero : new Vector3(Mathf.Lerp(20f * gait, 30f * swagger * gaitLate, calm) - 38f * coil + 26f * thrown - 24f * stagger, 35f - 15f * coil, -10f * coil - 10f * thrown - 14f * stagger - 1.5f * breath);
            armL = Vector3.Lerp(armL, armLWant * m * freeArm, Rate(9f, dt));
            elbowL = Mathf.Lerp(elbowL, (shield ? 0f : 18f + moving * Mathf.Lerp(7f - 7f * gait, -22f * gaitLate, calm) + 34f * coil + 12f * thrown + 20f * stagger) * freeArm, Rate(9f, dt));
            if (armStands)
            {
                armL = new Vector3(20f * gait * m, 0f, 0f); // the gait is smooth already
                elbowL = 14f * moving * (0.5f - 0.5f * gait);
            }
            armR = Vector3.Lerp(armR, now == MeleeAttacker.PosePhase.None && !guard ? new Vector3(armStands ? -20f * gait : -26f * swagger * gaitLate, 0f, 1.5f * breath) * m : Vector3.zero, Rate(9f, dt));
            if (armsCarried)
            {
                float bob = 1.5f * breath, nod = 4f * gaitLate;
                armL = new Vector3(bob + 5f * gait, 0f, 0f) * m;
                elbowL = (bob + nod) * m;
                if (now == MeleeAttacker.PosePhase.None) { armR.x = (bob - 5f * gait) * m; elbowWant = (bob - nod) * m; }
                else elbowWant = 0f; // the fold is in the rest already
            }
            elbowR = Mathf.Lerp(elbowR, elbowWant, Rate(windup ? 20f : 9f, dt));
            aim = strike && p < contact ? 1f : Mathf.MoveTowards(aim, aimWant, dt * 6f);
            hold = still ? Mathf.MoveTowards(hold, 0f, dt * 7f) : Mathf.Max(windup ? RigMotionCurves.BladeHold(p) : strike && p <= contact ? 1f : 0f, Mathf.MoveTowards(hold, 0f, dt * 7f));
            float down = melee.Kneel; // left foot forward, right knee on the floor
            stanceL = Mathf.Lerp(stanceWantL, 0.25f, down) * (1f - moving);
            stanceR = Mathf.Lerp(stanceWantR, -0.35f, down) * (1f - moving);
        }

        /// <summary>Feet of the human walk, driven by the ground covered. A foot that carries weight stays where it landed.</summary>
        private bool StepHuman(float dt, float scale)
        {
            Quaternion facing = Quaternion.Euler(0f, lastYaw, 0f);
            float speed = velocity.magnitude, ahead = speed > 0.05f ? Vector3.Dot(velocity / speed, facing * Vector3.forward) : 0f;
            bool on = !oldLegs && skitter <= 0f && feetReady && alive >= 1f && speed > (human ? 0.2f : 0.35f) && ahead > (human ? 0.5f : 0.65f);
            if (on != human)
            {
                human = on;
                if (on) strideAt = lastFoot == 0 ? 0.2f : 0.7f; // from standing: one foot under the body, the one that did not step last on its way
                for (int i = 0; i < 2; i++)
                {
                    if (!on) { if (feet[i].Stepping) lastFoot = i; feet[i].t = 1f; }
                    Vector3 kept = ankleLast[i]; float keptRoll = rollLast[i];
                    ankleKeep[i] = footOff[i] = Vector3.zero; rollKeep[i] = 0f;
                    Vector3 now = Ankle(i, scale, out float roll);
                    ankleKeep[i] = kept - now; rollKeep[i] = keptRoll - roll;
                }
            }
            for (int i = 0; i < 2; i++) { ankleKeep[i] *= 1f - Rate(9f, dt); rollKeep[i] *= 1f - Rate(9f, dt); }
            if (!on) return false;

            float leg = LegLength(0) * scale;
            strideShare = Mathf.Lerp(strideShare, stride * Mathf.Lerp(StrideMin, StrideMax, Mathf.InverseLerp(0.5f, 2f, speed)), Rate(6f, dt));
            strideAt = Mathf.Repeat(strideAt + speed * dt / (HumanWalk.Stride * leg * strideShare), 1f);
            Vector3 way = velocity / speed;
            for (int i = 0; i < 2; i++)
            {
                ref Foot f = ref feet[i];
                var step = HumanWalk.LegAt(i, strideAt);
                Vector3 want = transform.position + facing * new Vector3(footRest[i].x * scale * stanceWidth * 0.8f, 0f, footRest[i].z * scale) + way * (step.Ahead * leg * strideShare);
                bool down = Mathf.Repeat(strideAt + 0.5f * i, 1f) < HumanWalk.LiftOff;
                if (!down) f.pos = want + (footOff[i] *= 1f - Rate(14f, dt));
                else f.pos = want + Vector3.ClampMagnitude(f.pos - want, 0.3f); // a sharp turn drags it along, it never jumps
                footOff[i] = f.pos - want;
                f.pos.y = transform.position.y;
                f.yaw = down ? f.yaw : Mathf.LerpAngle(f.yaw, lastYaw, Rate(12f, dt));
                if (!down) lastFoot = i;
                f.t = down ? 1f : 0.5f;
            }
            return true;
        }

        /// <summary>Hips, chest and arms of the human walk, on top of the calculated ones; an attack keeps its own.</summary>
        private void BlendHuman(float dt, float scale)
        {
            humanShare = Mathf.MoveTowards(humanShare, human ? 1f : 0f, dt * 4f);
            float w = humanNow = Mathf.SmoothStep(0f, 1f, humanShare) * calm;
            if (w <= 0f) return;
            var trunk = HumanWalk.TrunkAt(strideAt);
            HumanWalk.Leg l = HumanWalk.LegAt(0, strideAt), r = HumanWalk.LegAt(1, strideAt);
            float m = bodyMotion * swagger, leg = LegLength(0) * scale;
            pelvis = Vector3.Lerp(pelvis, trunk.Pelvis * leg, w);
            hips = Vector3.Lerp(hips, trunk.Hips * m, w);
            chest = Vector3.Lerp(chest, trunk.Chest * m + new Vector3(4f + 2f * lean, 0f, 0f) * bodyMotion, w);
            if (!melee.HasShield) { armL = Vector3.Lerp(armL, new Vector3(l.Arm * m, 35f * bodyMotion, 0f) * freeArm, w); elbowL = Mathf.Lerp(elbowL, l.Elbow * freeArm, w); }
            if (!melee.IsPosingWeapon) { armR = Vector3.Lerp(armR, new Vector3(r.Arm * m, 0f, 0f), w); elbowR = Mathf.Lerp(elbowR, r.Elbow, w); }
        }

        private void StepFeet(float dt, float scale)
        {
            Vector3 root = transform.position;
            Quaternion facing = Quaternion.Euler(0f, lastYaw, 0f);
            float speed = velocity.magnitude;
            Vector3 dir = speed > 0.05f ? velocity / speed : Vector3.zero;
            float ahead = Vector3.Dot(dir, facing * Vector3.forward);
            float length = RigMotionCurves.StepLength(stepLength * stride * Mathf.Clamp(LegLength(0) * scale / 0.85f, 0.8f, 1.5f), speed, ahead);
            float stepTime = Mathf.Clamp(length / Mathf.Max(speed, 0.01f), Mathf.Lerp(0.13f, 0.18f, Mathf.Abs(ahead)), 0.46f);
            float reach = speed * stepTime; // metres travelled in one step
            float width = stanceWidth * Mathf.Lerp(1f, 0.8f, moving * Mathf.Abs(ahead)); // walkers put their feet closer to the middle
            float gap = 0.45f * scale * stanceWidth * Mathf.Abs(footRest[1].x - footRest[0].x);
            int next = -1;
            float worst = 0f;
            Vector3 Home(int i) => root + facing * new Vector3(footRest[i].x * scale * width + 0.7f * BowAside * Mathf.Min(1f, draw * 1.7f) * bowHand, 0f, footRest[i].z * scale + (i == 0 ? stanceL : stanceR));
            for (int i = 0; i < 2; i++)
            {
                Vector3 home = Home(i);
                ref Foot f = ref feet[i];
                f.pos.y = root.y;
                if (!feetReady || (home - f.pos).sqrMagnitude > FootSnap * FootSnap) { f.pos = home; f.yaw = lastYaw; f.t = 1f; }
                Vector3 outward = facing * (i == 0 ? Vector3.left : Vector3.right), other = feet[1 - i].pos;
                float late = Vector3.Dot(Home(1 - i) - other, dir); // how far the hips are past the standing foot
                if (f.Stepping)
                {
                    float left = Mathf.Max(0.05f, ShareOfReach * reach - late) / Mathf.Max(speed, 0.01f); // land before the standing leg is stretched
                    f.t = Mathf.Min(1f, f.t + dt / stepTime * Mathf.Clamp((1f - f.t) * stepTime / left, 1f, 2.5f));
                    float share = ShareOfReach + 0.75f * Mathf.Max(0f, Vector3.Dot(outward, dir)); // sideways the leading foot opens wide, the other closes up to it
                    Vector3 land = RigMotionCurves.OwnSide(home + dir * (reach * (1f - f.t) + reach * share), other, outward, gap);
                    float s = Mathf.SmoothStep(0f, 1f, Mathf.Lerp(f.t, Mathf.SmoothStep(0f, 1f, f.t), skitter));
                    f.pos = Vector3.Lerp(f.from, land, s);
                    f.yaw = Mathf.LerpAngle(f.fromYaw, lastYaw, s);
                }
                else
                {
                    Vector3 off = (feetReady ? RigMotionCurves.OwnSide(home, other, outward, gap) : home) - f.pos;
                    float behind = reach > 0.1f ? Mathf.Max(Vector3.Dot(off, dir), off.magnitude - ShareOfReach * reach) : off.magnitude;
                    float due = Mathf.Max(behind / (late > 0.02f ? 0.09f : Mathf.Max(0.09f, 0.45f * reach)), Mathf.Abs(Mathf.DeltaAngle(f.yaw, lastYaw)) / 22f);
                    if (due > 1f && i != lastFoot) due += 100f; // the feet take turns
                    if (due > 1f && due > worst) { worst = due; next = i; }
                }
            }
            feetReady = true;
            if (next < 0 || feet[1 - next].Stepping || dt <= 0f || alive < 1f) return;
            feet[next].from = feet[next].pos;
            feet[next].fromYaw = feet[next].yaw;
            feet[next].t = 0f;
            lastFoot = next;
        }

        private void Write(float dt, float scale, Vector3 gameTip)
        {
            Transform root = bones[0];

            // The hip joints sit in the pelvis and turn with it; the leg bones hang off the root, so they are carried along here.
            Vector3 middle = (hipRest[0] + hipRest[1]) * 0.5f;
            for (int i = 0; i < 2 && !oldLegs; i++) bones[(int)B.LegL + i].localPosition = middle + Quaternion.Euler(hips * alive) * (hipRest[i] - middle);

            Vector3 offset = pelvis * (alive / scale);
            if (humanNow > 0f) // lowest just after a heel lands, highest over the standing foot
            {
                float high = Mathf.Min(Ride(0.3f, scale), Ride(0.38f, scale) + 0.008f * LegLength(0) * scale), low = Mathf.Min(high - 0.028f * LegLength(0) * scale, Mathf.Min(Ride(0f, scale), Ride(0.5f, scale)));
                float ride = Mathf.Lerp(low, high, 0.5f - 0.5f * Mathf.Cos(4f * Mathf.PI * (strideAt - 0.03f))) - (root.TransformPoint(hipRest[0]).y - transform.position.y);
                offset.y = Mathf.Lerp(offset.y, Mathf.Clamp(ride, -0.14f, 0.05f) / scale, humanNow * alive);
            }

            // How far must the pelvis sink so both feet reach?
            float need = 0f;
            for (int i = 0; i < 2 && !oldLegs; i++)
            {
                if (human && feet[i].Stepping) continue; // a foot in the air never pulls the body down
                Vector3 joint = bones[(int)B.LegL + i].localPosition + offset;
                Vector3 to = root.InverseTransformPoint(LegEnd(i, scale, out _, out _)) - joint;
                float leg = LegLength(i) * 0.995f;
                if (humanNow > 0f) leg = Mathf.Lerp(leg, (bones[(int)B.ShinL + i].localPosition + LowerEnd(i).localPosition).magnitude, humanNow); // the knee does not open past its rest
                need = Mathf.Max(need, -to.y - Mathf.Sqrt(Mathf.Max(0.01f, leg * leg - to.x * to.x - to.z * to.z)));
            }
            need = Mathf.Min(need, 0.14f / scale);
            drop = need > drop ? need : Mathf.Lerp(drop, need, Rate(12f, dt));
            offset.y -= drop * alive;
            offset = Vector3.Lerp(offset, Vector3.ClampMagnitude(offset, HeldShoulder / scale), hold * alive); // the pelvis alone must not use up the arm's reach
            root.localPosition = gameRootPos + offset;
            for (int i = 0; i < 2 && !oldLegs; i++) SolveLeg(i, scale);
            if (rooted) bones[(int)B.LegL].localRotation = bones[(int)B.LegR].localRotation = Quaternion.identity; // both rest at identity

            float k = alive;
            Set(B.Hips, Quaternion.Euler(hips * k));
            Vector3 body = chest * k;
            // Take the game's one-sided twist off so the chest can lead or lag it.
            body.y -= melee.TorsoTwist * k;
            Set(B.Body, Quaternion.Euler(body.x + hit.x * k, body.y, body.z + hit.y * k));
            if (hold * k > 0f && (grip != null || armsCarried)) HoldShoulder(hold * k);
            Set(B.ArmL, (armStands ? Quaternion.Inverse(Quaternion.Euler(chest * k)) : Quaternion.identity) * Quaternion.Euler(armL * k));
            Set(B.ArmR, Quaternion.Euler(armR * k));
            bones[(int)B.ForeL].localRotation = Quaternion.AngleAxis(elbowL * k, elbowAxis[0]) * gameRot[(int)B.ForeL];
            bones[(int)B.ForeR].localRotation = Quaternion.AngleAxis(elbowR * k, elbowAxis[1]) * gameRot[(int)B.ForeR];
            if (armsCarried) { Transform arm = bones[(int)Cutter]; arm.rotation = Quaternion.Slerp(arm.rotation, gameArm, hold * k); } // the game pose is the whole cut
            else AimBlade(gameTip);
            if (bowHand * k > 0f && grip != null && offHand != null) DrawBow(gameTip, k, scale / 1.8f);

            // Head: at the player, inside human limits, late on a hit.
            Vector3 look = Vector3.zero;
            if (melee.Target != null && phase != MeleeAttacker.PosePhase.Dead)
            {
                Vector3 to = bones[(int)B.Body].InverseTransformDirection(melee.Target.transform.position + Vector3.up * 1.55f - bones[(int)B.Head].position);
                look = new Vector3(Mathf.Clamp(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, -25f, 25f),
                    Mathf.Clamp(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -60f, 60f + 18f * bowHand), 0f) * (1f - stagger);
            }
            look.x += 24f * stagger;
            head = Vector3.Lerp(head, look, Rate(13f, dt));
            Vector3 h = (head + new Vector3(hitHead.x, 0f, hitHead.y) * 1.2f) * k;
            Set(B.Neck, Quaternion.Euler(h * 0.2f)); // more pulls the collar straps off the chest
            Set(B.Head, Quaternion.Euler(h * 0.8f));
            Set(B.Jaw, Quaternion.AngleAxis(jaw, Vector3.right));
        }

        private void Set(B bone, Quaternion before) => bones[(int)bone].localRotation = before * gameRot[(int)bone];

        /// <summary>Turns the shoulder until the drawn blade tip lies where the game's is, plus the coil before the strike and the
        /// follow-through after the hit. While the blade can be parried the whole blade is held on the game's (<see cref="HoldBlade"/>).</summary>
        private void AimBlade(Vector3 gameTip)
        {
            float p = melee.PhaseProgress, contact = MeleeAttacker.StrikeFraction, weight = aim * alive;
            Transform arm = bones[(int)B.ArmR], root = bones[0];
            Vector3 want = gameTip - arm.position;
            if (phase == MeleeAttacker.PosePhase.Windup && drawAxis != Vector3.zero)
                want = Quaternion.AngleAxis(CoilDegrees * p * p, root.TransformDirection(drawAxis)) * want;
            Vector3 have = melee.PoseTip.position - arm.position;
            if (weight > 0f) arm.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(have, want), weight) * arm.rotation;
            if (hold * alive > 0f && grip != null) HoldBlade(hold * alive);

            float follow = phase == MeleeAttacker.PosePhase.Strike ? RigMotionCurves.Follow(p, contact)
                : phase == MeleeAttacker.PosePhase.Recover ? 1f - Mathf.SmoothStep(0f, 1f, p / 0.6f) : 0f;
            if (follow > 0f && followAxis != Vector3.zero)
                arm.rotation = Quaternion.AngleAxis(24f * bodyMotion * follow, root.TransformDirection(followAxis)) * arm.rotation;
        }

        /// <summary>Bow hand, string, arrow and string hand. The bow starts low across the body, where both short arms reach it, and ends
        /// with its tip on the game's muzzle along the shot, so the real arrow starts where the drawn one was.</summary>
        private void DrawBow(Vector3 muzzle, float k, float size)
        {
            Transform armL = bones[(int)B.ArmL], armR = bones[(int)B.ArmR], root = melee.PoseTip.parent;
            Quaternion facing = Quaternion.Euler(0f, lastYaw, 0f);
            Vector3 right = facing * Vector3.right, back = facing * Vector3.back;
            Vector3 at;
            Quaternion turn;
            if (melee.DrawsBow)
            {
                Vector3 low = (armL.position + armR.position) * 0.5f + facing * new Vector3(0.12f, -0.13f, 0.36f) * size;
                Vector3 dir = melee.ShotDirection;
                float over = Mathf.Max(0f, Vector3.Dot(muzzle - dir * melee.ArrowLength - transform.position, right) - NockAside);
                dir = Quaternion.AngleAxis(Mathf.Asin(Mathf.Min(0.3f, over / melee.ArrowLength)) * Mathf.Rad2Deg, Vector3.up) * dir;
                turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.up, dir), -dir);
                // The arrow lies where the real one is a frame after the shot; the bow goes out along it as far as the arm reaches.
                Vector3 hold = turn * root.InverseTransformPoint(grip.position); // from the bow's origin to the hand
                Vector3 nock = muzzle + dir * (ArrowLead - melee.ArrowLength);
                nock += dir * Mathf.Clamp(RigMotionCurves.AlongLine(nock, dir, armL.position, ArmLength(armL, bones[(int)B.ForeL], offHand) + Shrug * size), -ArrowLead, 0f);
                Vector3 start = nock - turn * melee.StringPoint(0f) + hold;
                float full = RigMotionCurves.AlongLine(start, dir, armR.position, ArmLength(armR, bones[(int)B.ForeR], grip) + Shrug * size);
                at = Vector3.Lerp(low, start - hold + dir * full, draw);
                melee.PullString(full * draw);
                Vector3 across = facing * new Vector3(0.4f, -0.25f, 0.9f);
                turn = Quaternion.Slerp(Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.up, across), -across), turn, draw);
                bowAt = new Pose(transform.InverseTransformPoint(at), Quaternion.Inverse(transform.rotation) * turn);
            }
            else
            {
                float kick = Mathf.Clamp01(sinceShot / 0.06f) * Mathf.Exp(-9f * sinceShot);
                at = transform.TransformPoint(bowAt.position) - back * (0.04f * kick);
                float lower = 40f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.35f, sinceShot)); // the top goes out to the side, never down across the face
                turn = Quaternion.AngleAxis(-lower, -back) * Quaternion.AngleAxis(6f * kick, right) * transform.rotation * bowAt.rotation; // the top tips forward
            }
            Quaternion change = turn * Quaternion.Inverse(root.rotation), held = grip.rotation;
            Reach(armR, bones[(int)B.ForeR], grip, at + change * (grip.position - root.position), right * 0.5f + Vector3.down, Shrug * size, bowHand * k);
            grip.rotation = Quaternion.Slerp(grip.rotation, change * held, bowHand * k);

            Vector3 hand;
            if (melee.DrawsBow)
            {
                hand = root.TransformPoint(melee.StringPoint(melee.BowPull));
                handAt = transform.InverseTransformPoint(hand);
            }
            else
            {
                if (phase == MeleeAttacker.PosePhase.Recover) melee.PullString(-0.05f * Mathf.Exp(-14f * sinceShot) * Mathf.Sin(70f * sinceShot)); // twang
                hand = transform.TransformPoint(handAt) + (back * 0.16f - right * 0.1f + Vector3.up * 0.03f) * (size * (1f - Mathf.Exp(-22f * sinceShot)));
            }
            Reach(armL, bones[(int)B.ForeL], offHand, hand, Vector3.Lerp(Vector3.down - right, Vector3.down * 0.3f - right, draw), Shrug * size, stringHand * k);
            if (!melee.DrawsBow) return;
            Vector3 tail = Vector3.Lerp(offHand.position, hand, stringHand);
            melee.NockArrow(tail, (melee.PoseTip.position - tail).normalized, Mathf.Clamp01(stringHand * 4f) * k);
        }

        private static float ArmLength(Transform arm, Transform fore, Transform hand) =>
            (fore.position - arm.position).magnitude + (hand.position - fore.position).magnitude;

        private static void Reach(Transform arm, Transform fore, Transform hand, Vector3 target, Vector3 pole, float shrug, float weight)
        {
            Quaternion armFree = arm.localRotation, foreFree = fore.localRotation;
            Vector3 to = target - arm.position;
            arm.position += to.normalized * (Mathf.Clamp(to.magnitude - ArmLength(arm, fore, hand), 0f, shrug) * weight);
            Vector3 elbow = RigMotionCurves.Elbow(arm.position, target, (fore.position - arm.position).magnitude, (hand.position - fore.position).magnitude, pole);
            arm.rotation = Quaternion.FromToRotation(fore.position - arm.position, elbow - arm.position) * arm.rotation;
            fore.rotation = Quaternion.FromToRotation(hand.position - fore.position, target - fore.position) * fore.rotation;
            arm.localRotation = Quaternion.Slerp(armFree, arm.localRotation, weight);
            fore.localRotation = Quaternion.Slerp(foreFree, fore.localRotation, weight);
        }

        /// <summary>Takes back just enough chest motion that the weapon shoulder stays within <see cref="HeldShoulder"/> of the game's.</summary>
        private void HoldShoulder(float weight)
        {
            Transform body = bones[(int)B.Body], arm = bones[(int)Cutter];
            Quaternion full = body.localRotation, game = gameRot[(int)B.Body];
            Vector3 far = arm.position - gameShoulder;
            body.localRotation = game;
            float share = RigMotionCurves.ShareWithin(arm.position - gameShoulder, far, HeldShoulder);
            body.localRotation = Quaternion.Slerp(game, full, Mathf.Lerp(1f, share, weight));
        }

        /// <summary>Two-bone solve: puts the hand on the game's grip and turns the weapon in it to the game's blade, blended in by
        /// <paramref name="weight"/>. The chest, hips and legs keep their own motion.</summary>
        private void HoldBlade(float weight)
        {
            Transform arm = bones[(int)B.ArmR], fore = bones[(int)B.ForeR];
            Quaternion armFree = arm.localRotation, foreFree = fore.localRotation;
            float p = melee.PhaseProgress, creep = phase == MeleeAttacker.PosePhase.Windup ? p * p
                : phase == MeleeAttacker.PosePhase.Strike ? RigMotionCurves.ElbowHold(p, MeleeAttacker.StrikeFraction) : 0f;
            Quaternion turn = drawAxis == Vector3.zero ? Quaternion.identity
                : Quaternion.AngleAxis(HeldCoilDegrees * creep, bones[0].TransformDirection(drawAxis));
            Vector3 want = turn * (gameGrip.position - arm.position);
            Vector3 upper = fore.localPosition, lower = Quaternion.Inverse(arm.rotation) * (grip.position - fore.position) / arm.lossyScale.y;
            lower = Quaternion.Inverse(fore.localRotation) * lower; // free elbow off, relaxed elbow on
            float relaxed = (upper + Quaternion.AngleAxis(HeldElbow, elbowAxis[1]) * gameRot[(int)B.ForeR] * lower).magnitude * arm.lossyScale.y;
            want = want.normalized * Mathf.Clamp(relaxed, want.magnitude - HeldSlack, want.magnitude + HeldSlack);

            arm.rotation = gameArm;
            fore.localRotation = gameRot[(int)B.ForeR];
            Quaternion asKnee = Quaternion.AngleAxis(180f, Vector3.up) * Quaternion.FromToRotation(elbowAxis[1], Vector3.left); // the solver bends about +X
            float flex = RigMotionCurves.KneeFlex(asKnee * fore.localPosition, asKnee * (arm.InverseTransformPoint(grip.position) - fore.localPosition), want.magnitude / arm.lossyScale.y);
            fore.localRotation = Quaternion.AngleAxis(flex, elbowAxis[1]) * gameRot[(int)B.ForeR];
            arm.rotation = Quaternion.FromToRotation(grip.position - arm.position, want) * arm.rotation;
            Quaternion held = Quaternion.Inverse(fore.rotation) * turn * gameGrip.rotation;

            arm.localRotation = Quaternion.Slerp(armFree, arm.localRotation, weight);
            fore.localRotation = Quaternion.Slerp(foreFree, fore.localRotation, weight);
            grip.localRotation = Quaternion.Slerp(gripRot, held, weight);
        }

        private float LegLength(int i)
        {
            Vector3 t = bones[(int)B.ShinL + i].localPosition, s = LowerEnd(i).localPosition;
            return t.magnitude + s.magnitude;
        }

        /// <summary>World ankle for a foot: lifted through a step, heel up (rolling over the toe) when it trails.</summary>
        private Vector3 Ankle(int i, float scale, out float pitch)
        {
            ref Foot f = ref feet[i];
            Quaternion yaw = Quaternion.Euler(0f, f.yaw, 0f);
            float height = footRest[i].y * scale, lift = 0f;
            float trail = Vector3.Dot(transform.position - f.pos, yaw * Vector3.forward);
            float roll = Mathf.Clamp01(Mathf.InverseLerp(0.12f, 0.42f, trail)) * 38f * moving;
            if (human)
            {
                var step = HumanWalk.LegAt(i, strideAt);
                lift = step.Lift * LegLength(i) * scale;
                roll = step.Roll;
            }
            else if (f.Stepping)
            {
                float s = Mathf.Sin(Mathf.PI * f.t);
                lift = s * Mathf.Lerp(0.05f, 0.1f + 0.05f * skitter, moving);
                roll = Mathf.Lerp(roll, -14f * moving, Mathf.SmoothStep(0f, 1f, f.t * 1.4f)) * (f.t > 0.8f ? (1f - f.t) * 5f : 1f);
            }
            pitch = roll + rollKeep[i];
            rollLast[i] = pitch;
            Vector3 ankle = RollOver(roll, height);
            return ankleLast[i] = f.pos + Vector3.up * lift + yaw * ankle + ankleKeep[i];
        }

        /// <summary>Ankle over the sole point: the foot rolls over the toe, and as a heel lands over the heel.</summary>
        private Vector3 RollOver(float roll, float height)
        {
            var ankle = new Vector3(0f, height, 0f);
            if (roll <= 0f && !human) return ankle;
            var pivot = new Vector3(0f, 0f, roll > 0f ? 1.4f * height : -0.45f * height);
            return pivot + Quaternion.AngleAxis(roll, Vector3.right) * (ankle - pivot);
        }

        /// <summary>Metres from the floor to the hip joints' middle for the knee bend of the human walk, <paramref name="t"/> into the left foot's stride.</summary>
        private float Ride(float t, float scale)
        {
            var step = HumanWalk.LegAt(0, t);
            Vector3 joint = Quaternion.Euler(HumanWalk.TrunkAt(t).Hips * (bodyMotion * swagger)) * ((hipRest[0] - hipRest[1]) * (0.5f * scale));
            Vector3 ankle = RollOver(step.Roll, footRest[0].y * scale);
            float along = footRest[0].z * scale + step.Ahead * LegLength(0) * scale * strideShare + ankle.z - joint.z;
            float across = footRest[0].x * scale * stanceWidth * 0.8f - joint.x - HumanWalk.TrunkAt(t).Pelvis.x * LegLength(0) * scale;
            float leg = (bones[(int)B.ShinL].localPosition + Quaternion.AngleAxis(step.Knee, Vector3.right) * LowerEnd(0).localPosition).magnitude * scale;
            return ankle.y - joint.y + Mathf.Sqrt(Mathf.Max(0.01f, leg * leg - along * along - across * across));
        }

        /// <summary>The bone the two-bone leg solve ends on.</summary>
        private Transform LowerEnd(int i) => hocks[i] != null ? hocks[i] : bones[(int)B.FootL + i];

        /// <summary>World point for <see cref="LowerEnd"/>: the ankle, or the hock above it with the shank tipping forward as the foot rolls and lifts.</summary>
        private Vector3 LegEnd(int i, float scale, out float pitch, out Quaternion shank)
        {
            Vector3 ankle = Ankle(i, scale, out pitch);
            float tip = 0.6f * pitch + (feet[i].Stepping ? 22f * Mathf.Sin(Mathf.PI * feet[i].t) * moving : 0f);
            shank = Quaternion.Euler(0f, feet[i].yaw, 0f) * Quaternion.AngleAxis(tip, Vector3.right);
            return hocks[i] != null ? ankle - shank * bones[(int)B.FootL + i].localPosition * scale : ankle;
        }

        private void SolveLeg(int i, float scale)
        {
            Transform root = bones[0], leg = bones[(int)B.LegL + i], shin = bones[(int)B.ShinL + i], foot = bones[(int)B.FootL + i];
            Vector3 thighVec = shin.localPosition, shinVec = LowerEnd(i).localPosition;
            Vector3 to = root.InverseTransformPoint(LegEnd(i, scale, out float pitch, out Quaternion shank)) - leg.localPosition;
            float flex = RigMotionCurves.KneeFlex(thighVec, shinVec, to.magnitude);
            Quaternion knee = Quaternion.AngleAxis(flex, Vector3.right);
            Quaternion hip = Quaternion.FromToRotation(thighVec + knee * shinVec, to);
            Quaternion sole = Quaternion.Inverse(root.rotation) * Quaternion.Euler(0f, feet[i].yaw, 0f) * Quaternion.AngleAxis(pitch, Vector3.right);
            leg.localRotation = Quaternion.Slerp(gameRot[(int)B.LegL + i], hip * gameRot[(int)B.LegL + i], alive);
            shin.localRotation = Quaternion.Slerp(gameRot[(int)B.ShinL + i], knee * gameRot[(int)B.ShinL + i], alive);
            Quaternion above = hip * knee;
            if (hocks[i] != null)
            {
                shank = Quaternion.Inverse(root.rotation) * shank;
                hocks[i].localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(above) * shank, alive);
                above = shank;
            }
            foot.localRotation = Quaternion.Slerp(gameRot[(int)B.FootL + i], Quaternion.Inverse(above) * sole * gameRot[(int)B.FootL + i], alive);
        }

        private void Face(float dt)
        {
            float p = melee.PhaseProgress;
            float down = 0f, up = 0f, snarl = 0f, squint = 0f, flexL = 15f, flexR = 25f, jawWant = 0f;
            switch (phase)
            {
                case MeleeAttacker.PosePhase.Windup:
                    down = 55f + 45f * p; snarl = 90f * p * p; squint = 25f * p; flexR = 100f * Mathf.Clamp01(p * 1.6f); flexL = 60f * p; jawWant = 2f * p; break;
                case MeleeAttacker.PosePhase.Strike:
                    down = 100f; snarl = 100f; squint = 20f; flexR = 100f; flexL = 80f; jawWant = 8f; break;
                case MeleeAttacker.PosePhase.Recover:
                    down = 100f - 45f * p; snarl = 60f * (1f - p); squint = 15f * (1f - p); flexR = 60f; jawWant = 4f * (1f - p); break;
                case MeleeAttacker.PosePhase.Dead: up = 30f; jawWant = 6f; flexR = 0f; flexL = 0f; break;
                default:
                    if (melee.IsAggro) down = 45f;
                    if (melee.IsPosingWeapon) flexR = 60f;
                    break;
            }
            down = Mathf.Lerp(down, 0f, stagger); up = Mathf.Lerp(up, 75f, stagger); jawWant = Mathf.Lerp(jawWant, 7f, stagger);
            down = Mathf.Lerp(down, 35f, pain); squint = Mathf.Lerp(squint, 75f, pain); snarl = Mathf.Lerp(snarl, 85f, pain); jawWant = Mathf.Lerp(jawWant, 6f, pain);
            jaw = Mathf.Lerp(jaw, jawWant, Rate(16f, dt));
            if (skin == null || melee.Target != null && (melee.Target.transform.position - transform.position).sqrMagnitude > FaceRange * FaceRange) return;
            shapeWant[0] = down; shapeWant[1] = up; shapeWant[2] = snarl; shapeWant[3] = squint; shapeWant[4] = flexL; shapeWant[5] = flexR;
            for (int i = 0; i < shape.Length; i++)
            {
                shape[i] = Mathf.Lerp(shape[i], shapeWant[i], Rate(16f, dt));
                if (shapeIndex[i] < 0 || Mathf.Abs(shape[i] - shapeSet[i]) < 1f) continue;
                shapeSet[i] = shape[i];
                skin.SetBlendShapeWeight(shapeIndex[i], shape[i]);
            }
        }
    }
}
