using System.Linq;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P13-13: the 13C regulars' rules (A18.6).</summary>
    public class Sector13CRegularTests
    {
        private GameObject go;

        [SetUp] public void SetUp() => RunState.Begin(1u);

        [TearDown]
        public void TearDown()
        {
            if (go != null) Object.DestroyImmediate(go);
            RunState.End();
        }

        private CollectorEnemy NewCollector()
        {
            go = new GameObject("Collector");
            go.AddComponent<Health>();
            return go.AddComponent<CollectorEnemy>();
        }

        [Test]
        public void ArmsOutFlag_MatchesTheBodyMesh_SoDodgeEyesSitOnTheFace()
        {
            int armsOut = 0;
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Ronin7/Prefabs/Roguelike/Enemies" }))
            {
                var p = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                if (!p.TryGetComponent(out Enemy e) || !(e.BodyRenderer is SkinnedMeshRenderer s)) continue;
                bool expected = UnityEditor.AssetDatabase.GetAssetPath(EditorTools.EnemyFistBuilder.Original(s.sharedMesh)).Contains("/ArmsOut/");
                Assert.AreEqual(expected, e.ArmsOutBody, p.name);
                if (expected) armsOut++;
            }
            Assert.GreaterOrEqual(armsOut, 9);
        }

        [Test]
        public void ArmsOutBodies_HangTheirArms_WithTheWeaponStillPointingForward()
        {
            int seen = 0;
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Ronin7/Prefabs/Roguelike/Enemies" }))
            {
                var p = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                if (!p.TryGetComponent(out Enemy e) || !e.ArmsOutBody || p.name == EditorTools.EnemyPrefabBaker.JellyBody) continue; // no arms
                seen++;
                float down = new UnityEditor.SerializedObject(p.GetComponent<World.NpcWalkAnimator>()).FindProperty("armsDownDegrees").floatValue;
                Assert.Greater(down, 0f, p.name);
                bool mantis = p.name == EditorTools.EnemyPrefabBaker.MantisBody; // an insect: folded arms, blades in front, see MantisCarriesHisBlades_InFrontOfHisBody
                foreach (bool right in new[] { false, true })
                {
                    string bone = right ? World.NpcWalkAnimator.ArmRBoneName : World.NpcWalkAnimator.ArmLBoneName;
                    var smr = (SkinnedMeshRenderer)e.BodyRenderer;
                    Assert.IsTrue(EditorTools.EnemyPrefabBaker.MeasureArm(smr, bone, out Vector3 dir, out _), p.name + " " + bone);
                    if (!mantis) Assert.That(World.NpcWalkAnimator.ArmElevation(dir, right) - down, Is.InRange(-85f, -72f), p.name + " " + bone + " rest elevation");
                    // The socket undoes the roll, so a held weapon is body-aligned at rest, lowered by the closed fist's 25 degree wrist tilt.
                    var socket = EditorTools.SettingsPanelBuilder.FindChildByName(System.Array.Find(smr.bones, b => b.name == bone), right ? EnemyWeaponDefinition.MainSocket : EnemyWeaponDefinition.OffSocket);
                    Quaternion atRest = Quaternion.AngleAxis(right ? -down : down, Vector3.forward) * socket.localRotation;
                    Assert.Less(Quaternion.Angle(atRest, Quaternion.identity), 27f, p.name + " " + socket.name);
                }
            }
            Assert.GreaterOrEqual(seen, 9);
        }

        /// <summary>B6-10: elbows in front, forearms folded up, blades forward and down, clear of everything that is not an arm.</summary>
        [Test]
        public void MantisCarriesHisBlades_InFrontOfHisBody()
        {
            GameObject go = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ronin7/Prefabs/Roguelike/Enemies/" + EditorTools.EnemyPrefabBaker.MantisBody + ".prefab"), Vector3.zero, Quaternion.identity);
            try
            {
                var smr = (SkinnedMeshRenderer)go.GetComponent<Enemy>().BodyRenderer;
                float down = new UnityEditor.SerializedObject(go.GetComponent<World.NpcWalkAnimator>()).FindProperty("armsDownDegrees").floatValue;
                Transform Bone(string n) => System.Array.Find(smr.bones, b => b.name == n);
                foreach (bool right in new[] { false, true })
                {
                    Transform arm = Bone(right ? World.NpcWalkAnimator.ArmRBoneName : World.NpcWalkAnimator.ArmLBoneName);
                    arm.localRotation = Quaternion.AngleAxis(right ? -down : down, Vector3.forward) * arm.localRotation; // as NpcWalkAnimator's rest
                }
                Vector3[] at = ArmTearingTests.Skin(smr);
                BoneWeight[] w = smr.sharedMesh.boneWeights;
                string Owner(int v) => smr.bones[w[v].boneIndex0].name;
                float front = Enumerable.Range(0, at.Length).Where(v => !Owner(v).StartsWith("Rig_Arm") && !Owner(v).StartsWith("Rig_Forearm") && !Owner(v).StartsWith("Rig_Blade")).Max(v => at[v].z);
                foreach (string side in new[] { "L", "R" })
                {
                    Vector3 shoulder = Bone("Rig_Arm" + side).position, elbow = Bone("Rig_Forearm" + side).position, wrist = Bone("Rig_Blade" + side).position;
                    Vector3[] blade = Enumerable.Range(0, at.Length).Where(v => Owner(v) == "Rig_Blade" + side).Select(v => at[v]).ToArray();
                    Vector3 tip = blade.OrderByDescending(p => (p - wrist).sqrMagnitude).First();
                    Assert.Greater(elbow.z, shoulder.z + 0.1f, side + " elbow in front");
                    Assert.Greater(wrist.y, elbow.y + 0.2f, side + " forearm up");
                    Assert.Greater(tip.z, wrist.z + 0.2f, side + " blade forward");
                    Assert.Less(tip.y, wrist.y - 0.2f, side + " blade down");
                    Assert.Greater(blade.Min(p => p.z), front, side + " blade clear of the body");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>B6-10: right blade, then left; both can be parried, and no other weapon cuts with the off hand.</summary>
        [Test]
        public void MantisBlades_CutRightThenLeft()
        {
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:EnemyWeaponDefinition"))
            {
                var kit = UnityEditor.AssetDatabase.LoadAssetAtPath<EnemyWeaponDefinition>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                bool mantis = kit.name == "EW_MantisBlades";
                Assert.AreEqual(mantis, kit.patterns.Any(p => p.strikes.Any(s => s.offHand)), kit.name);
                if (!mantis) continue;
                Assert.AreEqual(1, kit.patterns.Count);
                CollectionAssert.AreEqual(new[] { false, true }, kit.patterns[0].strikes.Select(s => s.offHand).ToArray());
                Assert.IsTrue(kit.patterns[0].strikes.All(s => s.Parryable));
            }
        }

        /// <summary>B6-10: the cutting blade reaches out while the other waits raised or folded, no blade passes his own head, both end folded, and
        /// the kit's tip and base (glow, parry capsule) lie on the blade that is seen.</summary>
        [Test]
        public void MantisCut_ReachesOut_OneBladeAtATime_ClearOfHisHead()
        {
            GameObject go = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ronin7/Prefabs/Roguelike/Enemies/" + EditorTools.EnemyPrefabBaker.MantisBody + ".prefab"), Vector3.zero, Quaternion.identity);
            try
            {
                var kit = UnityEditor.AssetDatabase.LoadAssetAtPath<EnemyWeaponDefinition>("Assets/Ronin7/Data/Roguelike/Weapons/EW_MantisBlades.asset");
                go.GetComponent<Enemy>().Equip(kit, kit);
                var smr = (SkinnedMeshRenderer)go.GetComponent<Enemy>().BodyRenderer;
                var twin = go.GetComponent<TwinArms>();
                float down = new UnityEditor.SerializedObject(go.GetComponent<World.NpcWalkAnimator>()).FindProperty("armsDownDegrees").floatValue;
                Quaternion armRest = Quaternion.AngleAxis(-down, Vector3.forward) * twin.right[0].localRotation;
                Transform[] tips = { Kit(twin.right[2], EnemyWeaponDefinition.TipName), Kit(twin.left[2], EnemyWeaponDefinition.TipName) };
                Transform head = System.Array.Find(smr.bones, b => b.name == "Rig_Head");
                Vector3[] mesh = ArmTearingTests.Skin(smr);
                BoneWeight[] w = smr.sharedMesh.boneWeights;
                for (int i = 0; i < 2; i++)
                {
                    Transform blade = (i == 0 ? twin.right : twin.left)[2], edge = Kit(blade, EnemyWeaponDefinition.EdgeBaseName);
                    Vector3[] own = Enumerable.Range(0, mesh.Length).Where(v => smr.bones[w[v].boneIndex0] == blade).Select(v => mesh[v]).ToArray();
                    Assert.Less(own.Min(p => (p - tips[i].position).magnitude), 0.04f, "tip on the blade " + i);
                    Assert.Less(own.Min(p => (p - edge.position).magnitude), 0.1f, "base on the blade " + i);
                }
                void Run(MeleeAttacker.PosePhase phase, bool off, System.Action<float> check)
                {
                    for (int n = 0; n <= 20; n++)
                    {
                        twin.Pose(phase, n / 20f, off, !off, armRest, 0.02f);
                        for (int i = 0; i < 2; i++)
                        {
                            Vector3 a = (i == 0 ? twin.right : twin.left)[2].position, ab = tips[i].position - a, at = head.position + Vector3.up * 0.1f;
                            Vector3 near = a + ab * Mathf.Clamp01(Vector3.Dot(at - a, ab) / ab.sqrMagnitude);
                            Assert.Greater((near - at).magnitude, 0.15f, phase + " off " + off + " p " + n / 20f + " blade " + i + " at his head");
                        }
                        check?.Invoke(n / 20f);
                    }
                }
                Run(MeleeAttacker.PosePhase.None, false, null);
                Vector3[] folded = { tips[0].position, tips[1].position };
                foreach (bool off in new[] { false, true })
                {
                    int cut = off ? 1 : 0;
                    float reach = 0f, other = 0f;
                    Run(MeleeAttacker.PosePhase.Windup, off, null);
                    Assert.Greater(tips[cut].position.y, 1.9f, "raised before cut " + cut);
                    Run(MeleeAttacker.PosePhase.Strike, off, p => { reach = Mathf.Max(reach, tips[cut].position.z); other = Mathf.Max(other, tips[1 - cut].position.z); });
                    Assert.Greater(reach, 1.05f, "reach of cut " + cut);
                    Assert.Less(other, 0.8f, "the other blade stays home in cut " + cut);
                    Assert.Less(tips[cut].position.y, 1f, "follow-through of cut " + cut);
                    Run(MeleeAttacker.PosePhase.Recover, off, null);
                }
                for (int i = 0; i < 2; i++) Assert.Less((tips[i].position - folded[i]).magnitude, 0.01f, "folded again " + i);
            }
            finally { Object.DestroyImmediate(go); }
            static Transform Kit(Transform blade, string name) => blade.GetComponentsInChildren<Transform>(true).First(t => t.name == name);
        }

        [Test]
        public void TeachHints_FitTheHudLine()
        {
            go = new GameObject("Hints");
            go.AddComponent<Health>();
            Assert.LessOrEqual(go.AddComponent<DiverEnemy>().TeachHint.Length, 18);
            Object.DestroyImmediate(go);
            go = new GameObject("Hints");
            go.AddComponent<Health>();
            Assert.LessOrEqual(go.AddComponent<GlassKnightEnemy>().TeachHint.Length, 18);
        }

        [TestCase(100, 0, 5)]
        [TestCase(3, 0, 3)]    // never below 0
        [TestCase(0, 0, 0)]
        [TestCase(100, 13, 2)] // tops up to the cap
        [TestCase(100, 15, 0)]
        public void Collector_StealAmount(int shards, int held, int expected) =>
            Assert.AreEqual(expected, CollectorEnemy.StealAmount(shards, held));

        [Test]
        public void Collector_ReturnsEverythingOnce()
        {
            var c = NewCollector();
            RunState.AddShards(12);
            c.Steal(); c.Steal(); c.Steal(); c.Steal();
            Assert.AreEqual(0, RunState.Shards);
            Assert.AreEqual(12, c.Held);
            c.ReturnShards(); c.ReturnShards();
            Assert.AreEqual(12, RunState.Shards);
            Assert.AreEqual(0, c.Held);
        }

        [Test]
        public void Collector_RunEndsWhileItHoldsShards_NothingLeaksIntoTheNextRun()
        {
            var c = NewCollector();
            RunState.AddShards(12);
            c.Steal();
            RunState.End();
            Object.DestroyImmediate(go); // the arena unloads with it alive
            RunState.Begin(2u);
            Assert.AreEqual(0, RunState.Shards);
        }

        [Test]
        public void Collector_OutlivesTheBoss_ItsShardsComeBackBeforeTheRoomClears()
        {
            NewEnemy<Enemy>(out Health bossHp);
            var bossGo = go;
            var c = NewEnemy<CollectorEnemy>(out Health collectorHp);
            var arena = new GameObject("arena").AddComponent<RunArenaController>();
            bossGo.transform.SetParent(arena.transform); go.transform.SetParent(arena.transform);
            go = arena.gameObject;
            Field("boss").SetValue(arena, bossHp);
            Activate(arena, bossHp); Activate(arena, collectorHp);
            RunState.AddShards(12);
            c.Steal();
            int clears = 0, shardsAtClear = -1;
            System.Action<RoomCleared> onClear = _ => { clears++; shardsAtClear = RunState.Shards; };
            EventBus.Subscribe(onClear);
            try
            {
                bossHp.ApplyDamage(new DamageInfo(1e6f, Vector3.zero, Vector3.forward, null));
                Assert.IsFalse(bossHp.IsAlive);
                Assert.AreEqual(0, clears, "the Collector still holds the room");
                Assert.AreEqual(7, RunState.Shards);
                collectorHp.ApplyDamage(new DamageInfo(1e6f, Vector3.zero, Vector3.forward, null));
            }
            finally { EventBus.Unsubscribe(onClear); }
            Assert.AreEqual(1, clears);
            Assert.AreEqual(12, shardsAtClear, "returned before the clear");
        }

        private const System.Reflection.BindingFlags Bf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        private static System.Reflection.FieldInfo Field(string name) => typeof(RunArenaController).GetField(name, Bf);

        /// <summary>The arena's real activation path, so its death handler sits behind the enemy's own, as in a run.</summary>
        private static void Activate(RunArenaController arena, Health hp)
        {
            var queued = typeof(RunArenaController).GetNestedType("QueuedEnemy", System.Reflection.BindingFlags.NonPublic);
            typeof(RunArenaController).GetMethod("Activate", Bf).Invoke(arena, new[] { System.Activator.CreateInstance(queued, hp, null, false, null) });
        }

        [Test]
        public void Broker_PhaseSwap_DrawsTheStowedBaton_AndInstantiatesNothing()
        {
            var table = UnityEditor.AssetDatabase.LoadAssetAtPath<EnemySpawnTable>("Assets/Ronin7/Data/Roguelike/EnemySpawnTable.asset");
            var entry = System.Array.Find(table.bosses, b => b.definition.name == "RL_Broker");
            go = Object.Instantiate(entry.prefab);
            var broker = go.GetComponent<BrokerEnemy>();
            var first = Object.Instantiate(entry.definition);
            broker.Configure(first, 8f);
            broker.ConfigurePhases(entry.phases);
            broker.Equip(entry.mainHand);
            Call(go.GetComponent<Health>(), "Awake"); Call(broker, "Awake");
            Transform gun = Held("EW_Blaster"), baton = Held("EW_Baton");
            Assert.IsTrue(gun.gameObject.activeSelf); Assert.IsFalse(baton.gameObject.activeSelf);
            Assert.AreSame(gun.parent, baton.parent, "same hand");
            Assert.IsTrue(broker.NextStrike().Ranged);
            int before = go.GetComponentsInChildren<Transform>(true).Length;

            Assert.IsTrue(broker.AdvancePhase());

            Assert.IsFalse(gun.gameObject.activeSelf); Assert.IsTrue(baton.gameObject.activeSelf);
            Assert.AreEqual("EW_Baton", broker.WeaponKit.name);
            Assert.IsFalse(broker.NextStrike().Ranged); Assert.IsTrue(broker.NextStrike().Parryable);
            Assert.AreEqual(baton.Find(EnemyWeaponDefinition.EdgeBaseName).position, broker.ParryCapsuleStart, "parry follows the baton");
            Assert.AreEqual(before, go.GetComponentsInChildren<Transform>(true).Length);
            Assert.IsFalse(broker.AdvancePhase(), "two phases");
            Object.DestroyImmediate(first);
        }

        private Transform Held(string kit)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith(kit)) return t;
            Assert.Fail("no " + kit); return null;
        }

        private T NewEnemy<T>(out Health hp) where T : Enemy
        {
            go = new GameObject(typeof(T).Name);
            hp = go.AddComponent<Health>();
            go.AddComponent<CapsuleCollider>();
            new GameObject("Rig_Root").transform.SetParent(go.transform, false);
            var d = go.AddComponent<T>();
            var def = ScriptableObject.CreateInstance<EnemyDefinition>();
            def.maxHealth = 60f; def.weakness = WeaknessKind.Blink; def.exploitMultiplier = 2f;
            d.Configure(def, 8f);
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("bladeTip not wired"));
            Call(hp, "Awake"); Call(d, "Awake");
            return d;
        }

        private static void Call(object o, string method)
        {
            for (var t = o.GetType(); t != null; t = t.BaseType)
            {
                var m = t.GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly);
                if (m != null) { m.Invoke(o, null); return; }
            }
        }

        [TestCase(0f, 0f, 5f, 0f)]
        [TestCase(0f, 0f, 0f, 0f)]     // right on top of the player
        [TestCase(7.4f, 0f, 7.5f, 0f)] // between the player and the wall
        [TestCase(7.4f, 7.4f, 7.5f, 7.5f)]
        [TestCase(-7.4f, 3f, -7.5f, 3f)]
        public void Diver_NeverSurfacesInsideTheComfortRadius(float px, float pz, float dx, float dz)
        {
            var player = new Vector3(px, 0f, pz);
            Vector3 p = DiverEnemy.SurfacePoint(new Vector3(dx, 0f, dz), player, 1.8f, 8f);
            Assert.GreaterOrEqual(Vector3.Distance(p, player), DiverEnemy.ComfortRadius);
            Assert.AreEqual(p, Enemy.ClampToArena(p, 8f));
        }

        private static Cover Piece(Vector3 at)
        {
            var c = new GameObject("cover").AddComponent<Cover>();
            c.transform.position = at; c.Radius = 0.85f;
            if (!Cover.Active.Contains(c)) Cover.Active.Add(c); // OnEnable does not run in EditMode
            return c;
        }

        private static void Remove(Cover c) { Cover.Active.Remove(c); Object.DestroyImmediate(c.gameObject); }

        [Test]
        public void Diver_SurfacesClearOfCover([Values(1f, 1.3f, 1.8f, 2.4f)] float gap)
        {
            Vector3 player = Vector3.zero, from = new Vector3(0f, 0f, 5f);
            Assert.AreEqual(DiverEnemy.SurfacePoint(from, player, 1.8f, 8f), DiverEnemy.ClearSurfacePoint(from, player, 1.8f, 8f), "no cover: as before");
            var c = Piece(new Vector3(0f, 0f, gap));
            try
            {
                Vector3 p = DiverEnemy.ClearSurfacePoint(from, player, 1.8f, 8f);
                Assert.IsFalse(Cover.Between(p, player));
                Assert.GreaterOrEqual(Vector3.Distance(p, c.transform.position), 0.85f + 0.4f - 1e-3f);
                Assert.AreEqual(1.8f, Vector3.Distance(p, player), 1e-3f);
            }
            finally { Remove(c); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Diver_RisingBehindAPiece_ComesUpWithoutTheStrike(bool blocked)
        {
            var d = NewEnemy<DiverEnemy>(out _);
            AimAtPlayer(d, out GameObject player);
            var c = blocked ? Piece(new Vector3(0f, 0f, 2f)) : null;
            try
            {
                d.SetPhase(DiverEnemy.Phase.Lock, 0f);
                Call(d, "OnChaseTick");
                Assert.AreEqual(DiverEnemy.Phase.Rise, d.Dive);
                Assert.AreEqual(blocked ? Enemy.PosePhase.None : Enemy.PosePhase.Windup, ((Enemy)d).Phase);
            }
            finally { if (c != null) Remove(c); Object.DestroyImmediate(player); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ChainFollowUp_BehindAPiece_IsDropped_WithTheNormalCooldown(bool blocked)
        {
            var e = NewEnemy<Enemy>(out _);
            AimAtPlayer(e, out GameObject player);
            var c = blocked ? Piece(new Vector3(0f, 0f, 2f)) : null;
            try
            {
                typeof(Enemy).GetField("chainDeadline", Bf).SetValue(e, Time.time + 10f);
                Call(e, "OnChaseTick");
                Assert.AreEqual(blocked ? Enemy.PosePhase.None : Enemy.PosePhase.Windup, e.Phase);
                Assert.AreEqual(float.NegativeInfinity, typeof(Enemy).GetField("chainDeadline", Bf).GetValue(e));
                if (blocked) Assert.AreEqual(Time.time + e.NextCooldown(), (float)typeof(Enemy).GetField("nextAttackTime", Bf).GetValue(e), 1e-3f);
            }
            finally { if (c != null) Remove(c); Object.DestroyImmediate(player); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ChargerOpeningDash_WaitsBehindAPiece(bool blocked)
        {
            var e = NewEnemy<ChargerEnemy>(out _);
            AimAtPlayer(e, out GameObject player);
            var c = blocked ? Piece(new Vector3(0f, 0f, 2f)) : null;
            try
            {
                typeof(ChargerEnemy).GetField("activeSince", Bf).SetValue(e, Time.time - 10f);
                Call(e, "OnChaseTick");
                Assert.AreEqual(blocked ? Enemy.PosePhase.None : Enemy.PosePhase.Windup, ((Enemy)e).Phase);
            }
            finally { if (c != null) Remove(c); Object.DestroyImmediate(player); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DuelistRiposte_BehindAPiece_IsLost(bool blocked)
        {
            var e = NewEnemy<DuelistEnemy>(out _);
            AimAtPlayer(e, out GameObject player);
            var c = blocked ? Piece(new Vector3(0f, 0f, 2f)) : null;
            try
            {
                typeof(DuelistEnemy).GetProperty("RipostePending", Bf).SetValue(e, true);
                e.RiposteAt = float.NegativeInfinity;
                Call(e, "OnChaseTick");
                Assert.AreEqual(blocked ? Enemy.PosePhase.None : Enemy.PosePhase.Windup, ((Enemy)e).Phase);
                Assert.IsFalse(e.RipostePending);
            }
            finally { if (c != null) Remove(c); Object.DestroyImmediate(player); }
        }

        private static void AimAtPlayer(Enemy e, out GameObject player)
        {
            player = new GameObject("player");
            player.transform.position = new Vector3(0f, 0f, 4f);
            typeof(MeleeAttacker).GetField("target", Bf).SetValue(e, player.AddComponent<Health>());
        }

        [Test]
        public void Diver_Under_IsUntouchableExceptByStatusTicks()
        {
            var d = NewEnemy<DiverEnemy>(out Health hp);
            d.SetPhase(DiverEnemy.Phase.Track, 1f);
            Assert.IsTrue(d.Submerged);
            Assert.IsTrue(d.IsEliteOrBoss); // the lasso skips it
            Assert.IsFalse(go.GetComponent<Collider>().enabled);
            hp.ApplyDamage(new DamageInfo(20f, Vector3.zero, Vector3.forward, null, DamageType.Melee));
            Assert.AreEqual(60f, hp.Current);
            hp.ApplyDamage(new DamageInfo(20f, Vector3.zero, Vector3.forward, null, DamageType.Status));
            Assert.AreEqual(40f, hp.Current);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Diver_KilledUnder_DiesOnTheFloor(bool failsafe)
        {
            var d = NewEnemy<DiverEnemy>(out Health hp);
            hp.Died += () => Assert.IsFalse(d.Submerged); // subscribed after the enemy, like the arena
            Transform rig = go.transform.Find("Rig_Root");
            d.SetPhase(DiverEnemy.Phase.Lock, 1f);
            rig.localPosition = Vector3.down;
            if (failsafe) hp.KillSilently();
            else hp.ApplyDamage(new DamageInfo(100f, Vector3.zero, Vector3.forward, null, DamageType.Status));
            Assert.IsFalse(hp.IsAlive);
            Assert.AreEqual(DiverEnemy.Phase.None, d.Dive);
            Assert.AreEqual(Vector3.zero, rig.localPosition);
            Assert.AreEqual(0f, go.transform.position.y);
            Assert.IsTrue(go.GetComponent<Collider>().enabled);
        }

        [Test]
        public void GlassKnight_ArmourShattersAfterThreeHits_ThenItIsExposed_AndARaisedOneIsWholeAgain()
        {
            var k = NewEnemy<GlassKnightEnemy>(out Health hp);
            int broken = 0;
            System.Action<PostureBroken> onBroken = _ => broken++;
            EventBus.Subscribe(onBroken);
            try
            {
                void Hit(DamageType type) => hp.ApplyDamage(new DamageInfo(10f, Vector3.zero, Vector3.forward, null, type));
                Hit(DamageType.Status); // full damage, no crack
                Assert.AreEqual(50f, hp.Current, 1e-3f);
                Hit(DamageType.Melee); Hit(DamageType.Melee);
                Assert.IsTrue(k.Armoured);
                Hit(DamageType.Projectile);
                Assert.IsFalse(k.Armoured);
                Assert.IsTrue(k.IsStaggered);
                Assert.AreEqual(47f, hp.Current, 1e-3f);
                Hit(DamageType.Melee);
                Assert.AreEqual(32f, hp.Current, 1e-3f);
                Assert.AreEqual(1, broken);
                k.Respawn(Vector3.zero);
                Assert.IsTrue(k.Armoured);
            }
            finally { EventBus.Unsubscribe(onBroken); }
        }
    }
}
