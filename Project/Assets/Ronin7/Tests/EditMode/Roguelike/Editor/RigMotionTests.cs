using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Editor.Art;
using Ronin7.EditorTools;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P13-16: the motion layer moves the picture only. Timing, limits, planted feet, and no effect on 6-bone bodies.</summary>
    public class RigMotionTests
    {
        private const string Folder = "Assets/Ronin7/Prefabs/Roguelike/Enemies/";
        private const float Contact = MeleeAttacker.StrikeFraction;
        private GameObject go;

        [TearDown] public void TearDown() { if (go != null) Object.DestroyImmediate(go); }

        private RigMotion Make(string body, bool add = false)
        {
            go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + body + ".prefab"));
            go.GetComponent<Enemy>().Configure(AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/Ronin7/Data/Roguelike/Enemies/RL_StanceMonk.asset"));
            typeof(NpcWalkAnimator).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(go.GetComponent<NpcWalkAnimator>(), null);
            var motion = add ? go.AddComponent<RigMotion>() : go.GetComponent<RigMotion>();
            motion.Bind();
            return motion;
        }

        [Test]
        public void ArmIsAtTheGameReach_WhenTheHitLands_AndFollowThroughStartsAfterIt()
        {
            Assert.AreEqual(1f, RigMotionCurves.ElbowHold(0f, Contact));
            Assert.AreEqual(0f, RigMotionCurves.ElbowHold(Contact, Contact));
            for (float p = 0f; p <= Contact; p += 0.01f) Assert.AreEqual(0f, RigMotionCurves.Follow(p, Contact));
            Assert.AreEqual(1f, RigMotionCurves.Follow(1f, Contact), 1e-5f);
        }

        [Test]
        public void Windup_NeverFreezes_AndHipsLeadTheChest()
        {
            for (float p = 0.05f; p < 0.99f; p += 0.01f)
                Assert.Greater(RigMotionCurves.ChestCoil(p + 0.01f), RigMotionCurves.ChestCoil(p), "chest stands still at " + p);
            Assert.Greater(RigMotionCurves.HipCoil(0.3f), RigMotionCurves.ChestCoil(0.3f));
            Assert.Less(RigMotionCurves.HipCoil(1f), RigMotionCurves.HipCoil(0.86f), "hips unwind before the strike");
            Assert.LessOrEqual(RigMotionCurves.ElbowCock(1f), RigMotionCurves.ElbowCockDegrees + 1e-3f);
        }

        [Test]
        public void ShareWithin_StopsAtTheLimit()
        {
            Assert.AreEqual(1f, RigMotionCurves.ShareWithin(Vector3.zero, Vector3.right * 0.1f, 0.2f));
            Assert.AreEqual(0.5f, RigMotionCurves.ShareWithin(Vector3.zero, Vector3.right * 0.4f, 0.2f), 1e-5f);
            Assert.AreEqual(0.6f, RigMotionCurves.ShareWithin(Vector3.left * 0.3f, Vector3.right * 0.2f, 0f), 1e-3f, "never inside: the closest point");
        }

        [TestCase(0.55f)] [TestCase(0.8f)] [TestCase(0.97f)]
        public void KneeFlex_PutsTheAnkleAtTheDistance(float share)
        {
            Vector3 thigh = new Vector3(0.01f, -0.15f, 0.001f), shin = new Vector3(0.03f, -0.2f, -0.014f);
            float distance = (thigh + shin).magnitude * share;
            float flex = RigMotionCurves.KneeFlex(thigh, shin, distance);
            Assert.Greater(flex, 0f);
            Assert.AreEqual(distance, (thigh + Quaternion.AngleAxis(flex, Vector3.right) * shin).magnitude, 1e-4f);
        }

        [Test]
        public void Walk_StepsWithPlantedFeet_AndRestoreGivesBackTheGamePose()
        {
            RigMotion motion = Make("Stance_Monk");
            var bones = go.GetComponentInChildren<SkinnedMeshRenderer>(true).bones;
            var pose = bones.Select(b => (b.localPosition, b.localRotation)).ToArray();
            int steps = 0;
            var last = new Vector3[2];
            var planted = new bool[2];
            for (int i = 0; i < 144; i++)
            {
                go.transform.position += go.transform.forward * (1.6f / 72f);
                motion.Tick(1f / 72f);
                for (int f = 0; f < 2; f++)
                {
                    bool now = motion.FootPlanted(f);
                    if (now && planted[f]) Assert.AreEqual(0f, (motion.FootPosition(f) - last[f]).magnitude, 1e-4f, "planted foot slid");
                    if (!now && planted[f]) steps++;
                    planted[f] = now;
                    last[f] = motion.FootPosition(f);
                }
            }
            Assert.That(steps, Is.InRange(4, 10));
            Assert.Greater(Quaternion.Angle(motion.Bone("Rig_ShinL").localRotation, Quaternion.identity), 1f);
            motion.Restore();
            for (int i = 0; i < bones.Length; i++)
            {
                Assert.AreEqual(pose[i].localPosition, bones[i].localPosition, bones[i].name);
                Assert.AreEqual(pose[i].localRotation, bones[i].localRotation, bones[i].name);
            }
        }

        [TestCase("Broker", 1f, 0f, 0.9f)] [TestCase("Broker", -1f, 0f, 0.9f)] [TestCase("Dominion_Trooper", 1f, 0f, 1.4f)] [TestCase("Samurai-4", -1f, 0f, 2.3f)]
        [TestCase("Program_Operative_Grunt", 0f, -1f, 1.5f)] [TestCase("Program_Operative_Grunt", 0f, -1f, 3f)] [TestCase("Sapper", 0.7f, -0.7f, 1.5f)] [TestCase("Stance_Monk", 0f, 1f, 1.6f)]
        [TestCase("Scrap_Mantis", 0f, 1f, 1.6f)] [TestCase("Scrap_Mantis", 1f, 0f, 0.9f)] // hocked legs
        public void Steps_FitTheDirection_NeverCross_AndTheStandingSoleStays(string body, float x, float z, float speed)
        {
            for (int seed = 0; seed < 4; seed++) // every body draws its own stride
            {
                TearDown();
                Random.InitState(seed);
                CheckSteps(Make(body), new Vector3(x, 0f, z), speed);
            }
        }

        private void CheckSteps(RigMotion motion, Vector3 dir, float speed)
        {
            Vector3 right = go.transform.right, forward = go.transform.forward;
            var toe = new Vector3[2];
            var from = new Vector3[2];
            var sole = new Vector3[2];
            var planted = new[] { true, true };
            var steps = new int[2];
            for (int f = 0; f < 2; f++)
            {
                Transform foot = motion.Bone(f == 0 ? "Rig_FootL" : "Rig_FootR");
                float h = foot.position.y;
                toe[f] = foot.InverseTransformPoint(foot.position + forward * h * 1.4f + Vector3.down * h);
            }
            for (int i = 0; i < 216; i++)
            {
                go.transform.position += dir * (speed * Mathf.Min(1f, i / 20f) / 72f);
                motion.Tick(1f / 72f);
                Assert.Greater(Vector3.Dot(motion.FootPosition(1) - motion.FootPosition(0), right), 0.04f, "feet cross at frame " + i);
                for (int f = 0; f < 2; f++)
                {
                    Vector3 at = motion.Bone(f == 0 ? "Rig_FootL" : "Rig_FootR").TransformPoint(toe[f]);
                    bool now = motion.FootPlanted(f);
                    if (now != planted[f])
                    {
                        if (!now) from[f] = motion.FootPosition(f);
                        else { steps[f]++; if (steps[f] > 1) Assert.Greater(Vector3.Dot(motion.FootPosition(f) - from[f], dir), 0.05f, "a step against the movement"); }
                        sole[f] = at;
                    }
                    else if (now && i > 40) Assert.Less(Vector3.ProjectOnPlane(at - sole[f], Vector3.up).magnitude, 0.03f, $"standing foot {f} slid by frame {i}");
                    if (i <= 40) sole[f] = at;
                    planted[f] = now;
                }
            }
            Assert.That(steps[0], Is.InRange(3, 12));
            Assert.That(Mathf.Abs(steps[0] - steps[1]), Is.LessThanOrEqualTo(1), "the feet take turns");
        }

        [Test]
        public void StepLength_IsShorterBackwards_AndShortestSideways()
        {
            float ahead = RigMotionCurves.StepLength(0.55f, 1.5f, 1f), back = RigMotionCurves.StepLength(0.55f, 1.5f, -1f), side = RigMotionCurves.StepLength(0.55f, 1.5f, 0f);
            Assert.Greater(ahead, back);
            Assert.Greater(back, side);
            Assert.Greater(RigMotionCurves.StepLength(0.55f, 2.5f, 1f), ahead);
        }

        [TestCase("Stance_Monk", "Sword", StrikeDirection.Overhead)] [TestCase("Stance_Monk", "Sword", StrikeDirection.Left)] [TestCase("Stance_Monk", "Sword", StrikeDirection.Right)]
        [TestCase("Collector", "Baton", StrikeDirection.Overhead)] [TestCase("Collector", "Baton", StrikeDirection.Left)] [TestCase("Collector", "Baton", StrikeDirection.Right)]
        [TestCase("Rust_Jackal", "TwinBlade", StrikeDirection.Left)] [TestCase("Rust_Jackal", "TwinBlade", StrikeDirection.Right)]
        [TestCase("Slag_Hauler", "Hammer", StrikeDirection.Overhead)] [TestCase("Slag_Hauler", "Hammer", StrikeDirection.Left)] [TestCase("Slag_Hauler", "Hammer", StrikeDirection.Right)]
        [TestCase("Chain_Marshal", "Glaive", StrikeDirection.Left)] [TestCase("Chain_Marshal", "Glaive", StrikeDirection.Right)] [TestCase("Chain_Marshal", "Glaive", StrikeDirection.Thrust)] [TestCase("Chain_Marshal", "Glaive", StrikeDirection.Low)]
        [TestCase("Ash-World_Scavenger", "Spear", StrikeDirection.Thrust)] [TestCase("Ash-World_Scavenger", "Spear", StrikeDirection.Low)]
        [TestCase("Bone_Caller", "Staff", StrikeDirection.Thrust)] [TestCase("Iron_Dojo_Warden-Cadre", "Staff", StrikeDirection.Thrust)]
        [TestCase("Spectral_Grave-Guardian", "Claws", StrikeDirection.Left)] [TestCase("Spectral_Grave-Guardian", "Claws", StrikeDirection.Right)]
        [TestCase("Voll_variant_01", "Banner", StrikeDirection.Thrust)] [TestCase("Obsidian-Synod_variant_03", "Claws", StrikeDirection.Left)] [TestCase("Obsidian-Synod_variant_03", "Claws", StrikeDirection.Right)]
        [TestCase("Kaelen", "Sword", StrikeDirection.Overhead)] [TestCase("Kaelen", "Sword", StrikeDirection.Left)] [TestCase("Kaelen", "Sword", StrikeDirection.Right)]
        [TestCase("Aldric", "Sword", StrikeDirection.Overhead)] [TestCase("Aldric", "Sword", StrikeDirection.Left)] [TestCase("Aldric", "Sword", StrikeDirection.Right)]
        [TestCase("Sever", "Sword", StrikeDirection.Overhead)] [TestCase("Sever", "Sword", StrikeDirection.Left)] [TestCase("Sever", "Sword", StrikeDirection.Right)]
        [TestCase("Broker", "Baton", StrikeDirection.Overhead)]
        [TestCase("The-Warden", "Claws", StrikeDirection.Left)] [TestCase("The-Warden", "Claws", StrikeDirection.Right)]
        [TestCase("Maelgorn_Boss", "Sword", StrikeDirection.Overhead)] [TestCase("Maelgorn_Boss", "Sword", StrikeDirection.Left)] [TestCase("Maelgorn_Boss", "Sword", StrikeDirection.Right)]
        [TestCase("Vane", "Sword", StrikeDirection.Overhead)] [TestCase("Vane", "Sword", StrikeDirection.Left)] [TestCase("Vane", "Sword", StrikeDirection.Right)]
        public void WhileAParryIsPossible_TheDrawnBladeIsWithin10CmOfTheGameBlade(string bodyName, string weapon, StrikeDirection direction)
        {
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
            RigMotion motion = Make(bodyName);
            var enemy = go.GetComponent<Enemy>();
            enemy.Equip(AssetDatabase.LoadAssetAtPath<EnemyWeaponDefinition>("Assets/Ronin7/Data/Roguelike/Weapons/EW_" + weapon + ".asset"));
            enemy.HoldPose(direction, false); // sets the direction
            var type = typeof(MeleeAttacker);
            var state = type.GetField("state", F);
            var pose = type.GetMethod("PoseWeapon", F);
            var body = type.GetMethod("PoseBody", F);
            type.GetField("torso", F).SetValue(enemy, motion.Bone("Rig_Body")); // Awake does not run here
            Vector3 Euler(string name) => (Vector3)type.GetProperty(name, F).GetValue(enemy);
            Vector3 rest = (Vector3)type.GetField("restEuler", F).GetValue(enemy);
            Transform tip = enemy.PoseTip, edge = tip.parent.Find(EnemyWeaponDefinition.EdgeBaseName);
            const float dt = 1f / 72f;
            float telegraph = 0.75f, active = (float)type.GetProperty("StrikeActive", F).GetValue(enemy), worst = 0f;
            type.GetField("telegraph", F).SetValue(enemy, telegraph);
            string at = "";
            for (float clock = 0f; clock < 10f; clock += 0.5f) // idle sway starts at a random time
            {
                motion.Restore();
                typeof(RigMotion).GetMethod("ResetMotion", F).Invoke(motion, null);
                typeof(RigMotion).GetField("clock", F).SetValue(motion, clock);
                for (float t = 0f; t <= telegraph + active * Contact; t += dt)
                {
                    motion.Restore();
                    bool windup = t < telegraph;
                    state.SetValue(enemy, System.Enum.Parse(state.FieldType, windup ? "Windup" : "Active"));
                    type.GetField("timer", F).SetValue(enemy, windup ? t : t - telegraph);
                    float share = windup ? MeleeAttacker.WindupPoseProgress(t, telegraph) : MeleeAttacker.StrikePoseProgress(t - telegraph, active);
                    pose.Invoke(enemy, new object[] { windup ? rest : Euler("WindEuler"), windup ? Euler("WindEuler") : Euler("StrikeEuler"), share });
                    body.Invoke(enemy, new object[] { windup ? 0f : 1f, windup ? 1f : -0.6f, share });
                    Vector3 gameTip = tip.position, gameMid = (tip.position + edge.position) * 0.5f;
                    motion.Tick(dt);
                    if (t < telegraph * 0.75f) continue; // Enemy.IsInParryWindow
                    float off = Mathf.Max((tip.position - gameTip).magnitude, ((tip.position + edge.position) * 0.5f - gameMid).magnitude);
                    if (off > worst) { worst = off; at = $"clock {clock} phase {enemy.Phase} {enemy.PhaseProgress:F2}"; }
                }
            }
            Debug.Log($"[RigMotionTests] {bodyName} {weapon} {direction}: drawn blade at most {worst:F3} m off, {at}");
            Assert.Less(worst, 0.1f, at);
        }

        [TestCase(0f, true)] [TestCase(0.4f, false)]
        public void LeftArmScaleZero_HoldsTheFreeArmStill(float scale, bool still)
        {
            RigMotion motion = Make("Stance_Monk");
            var walk = new SerializedObject(go.GetComponent<NpcWalkAnimator>());
            walk.FindProperty("leftArmAttackScale").floatValue = scale;
            walk.ApplyModifiedPropertiesWithoutUndo();
            motion.Bind();
            Quaternion game = motion.Bone("Rig_ArmL").localRotation;
            for (int i = 0; i < 40; i++) motion.Tick(1f / 72f);
            Assert.AreEqual(still, Quaternion.Angle(game, motion.Bone("Rig_ArmL").localRotation) < 0.1f);
        }

        [Test]
        public void UpperBodySplit_LeavesTheLegsToTheWalkAnimator()
        {
            RigMotion motion = Make("Voll_variant_01");
            var walk = go.GetComponent<NpcWalkAnimator>();
            Transform leg = motion.Bone("Rig_LegL"), root = motion.Bone("Rig_Root");
            float widest = 0f;
            for (int i = 0; i < 144; i++)
            {
                go.transform.position += go.transform.forward * (1.2f / 72f);
                motion.Restore();
                walk.Tick(1f / 72f);
                Quaternion game = leg.localRotation;
                Vector3 at = root.localPosition;
                motion.Tick(1f / 72f);
                Assert.AreEqual(game, leg.localRotation);
                Assert.AreEqual(at, root.localPosition);
                Assert.AreEqual(Quaternion.identity, motion.Bone("Rig_ShinL").localRotation);
                widest = Mathf.Max(widest, Quaternion.Angle(game, Quaternion.identity));
            }
            Assert.That(widest, Is.InRange(25f, 32.1f));
        }

        [Test]
        public void RootedBody_HeavesOverAStillStump()
        {
            RigMotion motion = Make("Spectral_Grave-Guardian");
            var walk = go.GetComponent<NpcWalkAnimator>();
            Transform leg = motion.Bone("Rig_LegL"), root = motion.Bone("Rig_Root");
            float game = 0f, sunk = 0f, rest = root.localPosition.y;
            for (int i = 0; i < 144; i++)
            {
                go.transform.position += go.transform.forward * (1.3f / 72f);
                motion.Restore();
                walk.Tick(1f / 72f);
                game = Mathf.Max(game, Quaternion.Angle(leg.localRotation, Quaternion.identity));
                Assert.AreEqual(rest, root.localPosition.y);
                motion.Tick(1f / 72f);
                Assert.AreEqual(Quaternion.identity, leg.localRotation);
                sunk = Mathf.Max(sunk, (rest - root.localPosition.y) * root.lossyScale.y);
            }
            Assert.Greater(game, 25f); // the game pose still swings; only the picture stands still
            Assert.That(sunk, Is.InRange(0.02f, 0.08f));
        }

        [Test]
        public void SixBoneBody_IsLeftAlone()
        {
            RigMotion motion = Make("Vane_Wraith-6", add: true);
            Assert.IsFalse(motion.enabled);
            Assert.IsFalse(go.GetComponent<NpcWalkAnimator>().GaitOwned);
            Assert.IsNull(go.GetComponent<MeleeAttacker>().RestoreGamePose);
            Assert.IsNull(DodgeEyes.HeadBone(go.GetComponentInChildren<SkinnedMeshRenderer>(true)));
        }

        [Test]
        public void DodgeEyes_SitOnTheHeadOfASplitBody()
        {
            RigMotion motion = Make("Stance_Monk");
            Assert.AreSame(motion.Bone("Rig_Head"), DodgeEyes.HeadBone(go.GetComponentInChildren<SkinnedMeshRenderer>(true)));
        }

        /// <summary>B6-8: the free hand holds the string for the whole pull, the body stays inside its hit capsule, and a shot or a cancel leaves no arrow behind.</summary>
        [TestCase("Ash-World_Scavenger", true)] [TestCase("Dominion_Trooper", true)]
        [TestCase("Ash-World_Scavenger", false)] [TestCase("Dominion_Trooper", false)]
        public void Bow_IsDrawnByHand_AndLeavesNoArrowBehind(string bodyName, bool shoots)
        {
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
            RigMotion motion = Make(bodyName);
            var enemy = go.GetComponent<Enemy>();
            var type = typeof(MeleeAttacker);
            var player = new GameObject("Player");
            try
            {
                player.transform.position = go.transform.position + go.transform.forward * 6f;
                if (Camera.main != null) go.transform.position = Camera.main.transform.position - new Vector3(0f, 1.6f, 6f); // the archer aims at the open scene's camera
                type.GetField("target", F).SetValue(enemy, player.AddComponent<Health>());
                enemy.Equip(EnemyWeaponBuilder.Load("Bow"));
                type.GetField("strike", F).SetValue(enemy, enemy.WeaponKit.patterns[0].strikes[0]);
                enemy.HoldPose(StrikeDirection.Draw, false);
                type.GetField("torso", F).SetValue(enemy, motion.Bone("Rig_Body")); // Awake does not run here
                var state = type.GetField("state", F);
                Vector3 Euler(string name) => (Vector3)type.GetProperty(name, F).GetValue(enemy);
                Vector3 rest = (Vector3)type.GetField("restEuler", F).GetValue(enemy), armRest = motion.Bone("Rig_ArmL").localPosition;
                Transform bow = enemy.PoseTip.parent, hand = NpcWalkAnimator.FindDeep(go.transform, EnemyWeaponDefinition.OffSocket);
                var arrow = bow.Find("NockedArrow").GetComponent<Renderer>();
                const float dt = 1f / 72f, telegraph = 0.75f;
                type.GetField("telegraph", F).SetValue(enemy, telegraph);
                float worst = 0f, aside = 0f;
                for (float t = 0f; t < telegraph + 0.3f; t += dt)
                {
                    motion.Restore();
                    bool windup = t < telegraph;
                    state.SetValue(enemy, System.Enum.Parse(state.FieldType, windup ? "Windup" : "Active"));
                    type.GetField("timer", F).SetValue(enemy, windup ? t : t - telegraph);
                    float share = windup ? MeleeAttacker.WindupPoseProgress(t, telegraph) : 1f;
                    type.GetMethod("PoseWeapon", F).Invoke(enemy, new object[] { rest, Euler("WindEuler"), share });
                    motion.Tick(dt);
                    if (enemy.PhaseProgress <= RigMotionCurves.BowGrab && windup) continue;
                    worst = Mathf.Max(worst, (hand.position - bow.TransformPoint(enemy.StringPoint(enemy.BowPull))).magnitude);
                    foreach (string bone in new[] { "Rig_Body", "Rig_Head" })
                        aside = Mathf.Max(aside, Mathf.Abs(go.transform.InverseTransformPoint(motion.Bone(bone).position).x * go.transform.lossyScale.x));
                }
                Assert.Less(worst, 0.03f, $"the hand is on the string, {worst:F3} m off");
                Assert.Less(aside, 0.13f, "chest and head stay inside the hit capsule");
                Assert.Greater(enemy.BowPull, 0.2f, "a full draw");
                Assert.IsTrue(arrow.enabled);

                type.GetMethod("Enter", F).Invoke(enemy, new[] { System.Enum.Parse(state.FieldType, shoots ? "Recover" : "Stagger") });
                Assert.AreEqual(shoots, arrow.enabled, "the drawn arrow covers the frame of the shot; a cancel drops it at once");
                Assert.AreEqual(0f, enemy.BowPull);
                if (shoots) type.GetField("loosedAt", F).SetValue(enemy, Time.frameCount - 1);
                type.GetMethod("Update", F).Invoke(enemy, null);
                Assert.IsFalse(arrow.enabled);
                Assert.Less((motion.Bone("Rig_ArmL").localPosition - armRest).magnitude, 1e-5f, "the shoulder goes back");
            }
            finally { Object.DestroyImmediate(player); }
        }

        [Test]
        public void AlongLine_EndsAtTheReach_OrAtTheNearestPoint()
        {
            Assert.AreEqual(4f, RigMotionCurves.AlongLine(Vector3.up * 3f, Vector3.right, Vector3.zero, 5f), 1e-4f);
            Assert.AreEqual(2f, RigMotionCurves.AlongLine(Vector3.up * 3f, Vector3.right, Vector3.right * 2f, 1f), 1e-4f);
        }

        [Test]
        public void OnlySplitBodies_CarryTheComponent()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { Folder.TrimEnd('/') }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.AreEqual(EnemyRigSplitter.Bodies.ContainsKey(prefab.name), prefab.GetComponent<RigMotion>() != null, prefab.name);
            }
        }
    }
}
