using System.Reflection;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.EditorTools;
using Ronin7.Enemies;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike.Editor
{
    /// <summary>P13-18 tempo: faster walk and a shorter hold after the hit; telegraph, hit time and Recover stay.</summary>
    public class TempoTests
    {
        private const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        // name, moveSpeed, telegraph, telegraphMax, active, recover, cooldown. All but moveSpeed are the values before P13-18.
        private static readonly object[][] Shipped =
        {
            new object[] { "Aldric", 1.5f, 1.1f, 0f, 0.8f, 0.6f, 1.5f },
            new object[] { "Aldric_P2", 1.5f, 1.1f, 0f, 0.8f, 0.6f, 0.8f },
            new object[] { "AshScavenger", 2.7f, 0.6f, 0f, 0.35f, 0.6f, 0.6f },
            new object[] { "BannerCommander", 1.6f, 1f, 0f, 0.7f, 1f, 1.6f },
            new object[] { "BoneCaller", 1.6f, 1f, 0f, 0.7f, 1f, 1.5f },
            new object[] { "Broker", 1.5f, 1.25f, 0f, 0.8f, 0.6f, 1.5f },
            new object[] { "Broker_P2", 1.9f, 1f, 0f, 0.8f, 0.6f, 1f },
            new object[] { "ChainMarshal", 2.15f, 0.9f, 0f, 0.6f, 1f, 1.1f },
            new object[] { "CoilGanger", 1.5f, 1f, 0f, 0.8f, 0.6f, 0.9f },
            new object[] { "Collector", 2.7f, 0.8f, 0f, 0.6f, 0.8f, 1f },
            new object[] { "Diver", 2.45f, 0.9f, 0f, 0.6f, 1f, 1.2f },
            new object[] { "DominionTrooper", 2f, 0.8f, 0f, 0.8f, 0.6f, 0.9f },
            new object[] { "DreamGhost", 1.9f, 0.8f, 0f, 0.8f, 0.6f, 1f },
            new object[] { "Duelist", 2.55f, 0.65f, 0f, 0.6f, 0.7f, 0.9f },
            new object[] { "Edition", 2f, 0.65f, 0f, 0.8f, 0.6f, 0.8f },
            new object[] { "Edition_P2", 2f, 0.55f, 0f, 0.8f, 0.6f, 0.8f },
            new object[] { "GlassKnight", 2.15f, 0.9f, 0f, 0.6f, 1f, 1.2f },
            new object[] { "GraveGuardian", 1.75f, 0.8f, 0f, 0.8f, 0.6f, 0.85f },
            new object[] { "HumanoidAutomaton", 1f, 1.2f, 0f, 0.8f, 0.6f, 1.1f },
            new object[] { "HunterDrone", 1.3f, 0.8f, 0f, 0.8f, 0.6f, 1f },
            new object[] { "IronWarden", 2.15f, 0.8f, 0f, 0.8f, 0.6f, 0.7f },
            new object[] { "Juggernaut", 0.8f, 1.2f, 0f, 0.8f, 0.9f, 1.3f },
            new object[] { "Kaelen", 2f, 0.8f, 0f, 0.8f, 0.6f, 0.9f },
            new object[] { "Kaelen_P2", 2f, 0.65f, 0f, 0.8f, 0.6f, 0.9f },
            new object[] { "Kerrax", 1.35f, 1f, 0f, 0.8f, 0.6f, 1f },
            new object[] { "Kerrax_P2", 1.75f, 0.75f, 0f, 0.8f, 0.6f, 0.7f },
            new object[] { "Leaper", 2.8f, 0.55f, 0f, 0.6f, 0.9f, 1f },
            new object[] { "Maelgorn", 1.8f, 0.8f, 0f, 0.8f, 0.6f, 0.85f },
            new object[] { "Maelgorn_P2", 1.8f, 0.8f, 0f, 0.8f, 0.6f, 0.8f },
            new object[] { "Maelgorn_P3", 1.85f, 0.8f, 0f, 0.8f, 0.6f, 0.75f },
            new object[] { "ProgramGrunt", 1.9f, 0.8f, 0f, 0.8f, 0.6f, 0.8f },
            new object[] { "RedactionConstruct", 1.75f, 0.8f, 0f, 0.8f, 0.6f, 1f },
            new object[] { "RustJackal", 2.8f, 0.9f, 0f, 0.6f, 0.9f, 0.9f },
            new object[] { "Sapper", 1.9f, 1f, 0f, 0.5f, 1f, 1.8f },
            new object[] { "ScanDrone", 1.4f, 0.8f, 0f, 0.8f, 0.6f, 0.9f },
            new object[] { "Sever", 2.3f, 0.6f, 1f, 0.8f, 0.6f, 0.75f },
            new object[] { "Sever_P2", 2.3f, 0.8f, 0f, 0.8f, 0.6f, 0.75f },
            new object[] { "SlagHauler", 1.75f, 1f, 0f, 0.7f, 1.1f, 1.3f },
            new object[] { "StanceMonk", 2.15f, 0.8f, 0f, 0.6f, 0.8f, 1f },
            new object[] { "VaneWraith", 2f, 0.6f, 1f, 0.8f, 0.6f, 0.85f },
            new object[] { "VaneWraith_P2", 2f, 0.8f, 0f, 0.8f, 0.6f, 0.85f },
            new object[] { "Warden", 1.2f, 1f, 0f, 0.8f, 0.6f, 1.1f },
            new object[] { "Warden_P2", 1.2f, 1f, 0f, 0.8f, 0.6f, 1.1f },
        };

        [TestCaseSource(nameof(Shipped))]
        public void Asset_HasTheTempoValues_AndTheBuilderAgrees(string rl, float speed, float telegraph, float telegraphMax, float active, float recover, float cooldown)
        {
            var d = AssetDatabase.LoadAssetAtPath<EnemyDefinition>($"Assets/Ronin7/Data/Roguelike/Enemies/RL_{rl}.asset");
            Assert.AreEqual(speed, d.moveSpeed, 1e-3f);
            Assert.AreEqual(telegraph, d.telegraphTime, 1e-3f, "telegraph never changes");
            Assert.AreEqual(telegraphMax, d.telegraphMaxTime, 1e-3f, "telegraph never changes");
            Assert.AreEqual(active, d.activeTime, 1e-3f, "sets the hit time and the parry window");
            Assert.AreEqual(recover, d.recoverTime, 1e-3f, "the Recovery weakness window (tolerance 0)");
            Assert.AreEqual(cooldown, d.attackCooldown, 1e-3f);

            var built = ScriptableObject.CreateInstance<EnemyDefinition>();
            built.moveSpeed = -1f;
            RoguelikeDataBuilder.Overrides(rl)(built);
            if (built.moveSpeed >= 0f) Assert.AreEqual(speed, built.moveSpeed, 1e-3f, "builder");
            else // baker roster, or an untouched speed that comes from the source definition
            {
                var m = System.Text.RegularExpressions.Regex.Match(System.IO.File.ReadAllText("Assets/Ronin7/Scripts/Editor/Roguelike/EnemyPrefabBaker.cs"),
                    $"RlDef\\(\"{rl}\"[\\s\\S]*?moveSpeed = ([\\d.]+)f");
                if (m.Success) Assert.AreEqual(speed, float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), 1e-3f, "baker");
                else CollectionAssert.Contains(new[] { "CoilGanger", "HunterDrone", "ScanDrone", "HumanoidAutomaton" }, rl, "no speed in the builder");
            }
            Object.DestroyImmediate(built);
        }

        [Test]
        public void StrikeEnd_IsAfterTheHit_AndNeverLaterThanBefore()
        {
            foreach (float a in new[] { 0.2f, 0.35f, 0.6f, 0.8f, 1.2f })
            {
                float end = MeleeAttacker.StrikeEndAt(a);
                Assert.Greater(end, a * MeleeAttacker.StrikeFraction);
                Assert.LessOrEqual(end, a);
            }
            Assert.AreEqual(0.48f, MeleeAttacker.StrikeEndAt(0.8f), 1e-4f);
        }

        [Test]
        public void ShotKeepsAllOfActive_CounterHitWindowKeepsItsLength_ComboPaysTheCutBack()
        {
            var go = new GameObject("Enemy");
            var def = ScriptableObject.CreateInstance<EnemyDefinition>();
            try
            {
                go.AddComponent<Health>();
                var e = go.AddComponent<Enemy>();
                def.activeTime = 0.8f; def.recoverTime = 0.6f; def.attackCooldown = 1f; def.chainHits = 2;
                e.Configure(def);
                Assert.AreEqual(0.32f, (float)Get(e, "StrikeCut"), 1e-4f);

                var state = typeof(MeleeAttacker).GetField("state", F);
                var timer = typeof(MeleeAttacker).GetField("timer", F);
                state.SetValue(e, System.Enum.Parse(state.FieldType, "Recover"));
                timer.SetValue(e, 0.31f); Assert.IsTrue((bool)Get(e, "AttackOpen"));
                timer.SetValue(e, 0.33f); Assert.IsFalse((bool)Get(e, "AttackOpen"));

                var next = typeof(Enemy).GetField("nextAttackTime", F);
                var end = typeof(Enemy).GetMethod("OnActiveEnd", F);
                end.Invoke(e, null);
                end.Invoke(e, null); // last hit of the chain
                Assert.AreEqual(Time.time + e.NextCooldown() + 0.32f, (float)next.GetValue(e), 1e-3f);

                typeof(MeleeAttacker).GetField("strike", F).SetValue(e, new Strike { active = 1f, recovery = 1f, windup = 1f, boltSpeed = 10f });
                Assert.AreEqual(0f, (float)Get(e, "StrikeCut"), 1e-5f);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(def); }
        }

        private static object Get(Enemy e, string property) => typeof(MeleeAttacker).GetProperty(property, F).GetValue(e);
    }
}
