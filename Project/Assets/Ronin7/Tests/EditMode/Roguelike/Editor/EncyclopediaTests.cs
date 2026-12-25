using System.Linq;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.EditorTools;
using Ronin7.Enemies;
using Ronin7.Flow;
using Ronin7.World;
using TMPro;
using UnityEditor;
using UnityEngine;
using Entry = Ronin7.Flow.EncyclopediaData.Entry;

namespace Ronin7.Tests.EditMode
{
    /// <summary>N8: the encyclopedia matches the game's data, hides what was not met, and what was met is kept.</summary>
    public class EncyclopediaTests
    {
        private EncyclopediaData data;
        private MetaSaveData before;
        private GameObject cam, foe;
        private EnemyDefinition clone;
        private EncyclopediaBoard board;

        [SetUp]
        public void SetUp()
        {
            data = Resources.Load<EncyclopediaData>(EncyclopediaData.ResourcePath);
            before = new MetaSaveData();
            Achievements.WriteTo(before);
            Achievements.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            AchievementTracker.CountInEditor = false;
            TutorialController.Room = null;
            EventBus.Clear();
            RunState.Reset();
            Achievements.ApplyFrom(before);
            foreach (Object o in new Object[] { board != null ? board.gameObject : null, cam, foe, clone }) if (o != null) Object.DestroyImmediate(o);
        }

        private Entry[] Everything => data.enemies.Concat(data.bosses).Concat(data.sectors).Concat(data.weapons).Concat(data.enemyWeapons).ToArray();

        [Test]
        public void BakedData_IsWhatTheSpawnTableSays()
        {
            var now = ScriptableObject.CreateInstance<EncyclopediaData>();
            bool soon = WeaponId.WhipComingSoon;
            WeaponId.WhipComingSoon = true; // as in the game; the test setup switches it off
            EncyclopediaBuilder.Fill(now, AssetDatabase.LoadAssetAtPath<EnemySpawnTable>("Assets/Ronin7/Data/Roguelike/EnemySpawnTable.asset"));
            WeaponId.WhipComingSoon = soon;
            string Json(EncyclopediaData d) => JsonUtility.ToJson(d);
            string want = Json(now), have = Json(data);
            Object.DestroyImmediate(now);
            Assert.AreEqual(want, have, "run Tools/Space Samurai/Roguelike/Build Encyclopedia");
            CollectionAssert.DoesNotContain(data.enemies.Select(e => e.id), "RL_RedactionConstruct");
        }

        [Test]
        public void EveryEntry_HasAPictureANameAndAText_AndNoTextIsLeftOver()
        {
            foreach (var e in Everything)
            {
                Assert.IsNotNull(e.picture, e.id);
                Assert.IsNotEmpty(EncyclopediaText.All[e.id].Name, e.id);
                Assert.IsNotEmpty(EncyclopediaText.All[e.id].Body ?? InfoText.Weapon(e.id), e.id);
            }
            CollectionAssert.AreEquivalent(EncyclopediaText.All.Keys, Everything.Select(e => e.id));
            foreach (var s in data.sectors) Assert.AreEqual(SectorText.Name(EncyclopediaText.Sector(s.id)), EncyclopediaText.All[s.id].Name);
            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>("Assets/Ronin7/Data/Roguelike/EnemySpawnTable.asset");
            foreach (var s in table.sectors) Assert.AreEqual(s.id, EncyclopediaText.BossSector(s.boss.name));
        }

        [Test]
        public void OnlyWhatWasMet_IsNamed_AndTheRestGivesNothingAway()
        {
            Achievements.Mark(Achievements.MetEnemyMark("RL_RustJackal"));
            Achievements.Mark(Achievements.BossMark(SectorId.Rust)); // beaten before the encyclopedia existed
            Achievements.Mark(Achievements.SectorMark(SectorId.Tide));
            Achievements.Mark(Achievements.MetWeaponMark(WeaponId.Katana));
            Achievements.Mark(Achievements.MetKitMark("EW_Bow"));
            cam = new GameObject("cam");
            board = EncyclopediaBoard.Build(cam.AddComponent<Camera>(), false);
            var texts = board.GetComponentsInChildren<TMP_Text>(true).Select(t => t.text).ToArray();
            foreach (string known in new[] { "RUST JACKAL", "KERRAX", "THE TIDE", "KATANA", "BOW" }) CollectionAssert.Contains(texts, known);
            Assert.AreEqual(Everything.Length - 5, texts.Count(t => t == EncyclopediaBoard.Unknown));
            Assert.AreEqual(5, board.GetComponentsInChildren<InfoHover>(true).Count(h => h.title != EncyclopediaBoard.Unknown));
            foreach (var h in board.GetComponentsInChildren<InfoHover>(true).Where(h => h.title == EncyclopediaBoard.Unknown)) StringAssert.EndsWith("to learn more.", h.body);
        }

        [Test]
        public void Arrows_WalkTheSheets_AndEachTabKeepsItsPlace()
        {
            cam = new GameObject("cam");
            board = EncyclopediaBoard.Build(cam.AddComponent<Camera>(), false);
            Assert.IsFalse(board.previous.interactable);
            for (int i = 0; i < 9; i++) board.Turn(1);
            Assert.IsFalse(board.next.interactable);
            Assert.AreSame(board.sheets[0].Last(), board.sheets[0].Single(s => s.activeSelf));
            board.SelectTab(3);
            Assert.IsFalse(board.next.gameObject.activeSelf, "one sheet, no arrows");
            board.SelectTab(0);
            Assert.IsTrue(board.sheets[0].Last().activeSelf);
        }

        [Test]
        public void FacingAnEnemy_InARunOrTheTutorial_IsRemembered_FreeTrainingIsNot()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ronin7/Prefabs/Roguelike/Enemies/Dominion_Trooper.prefab");
            foe = Object.Instantiate(prefab);
            clone = Object.Instantiate(AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/Ronin7/Data/Roguelike/Enemies/RL_DominionTrooper.asset"));
            var enemy = foe.GetComponent<Enemy>();
            enemy.Configure(clone);
            enemy.Equip(AssetDatabase.LoadAssetAtPath<EnemyWeaponDefinition>("Assets/Ronin7/Data/Roguelike/Weapons/EW_Baton.asset"),
                AssetDatabase.LoadAssetAtPath<EnemyWeaponDefinition>("Assets/Ronin7/Data/Roguelike/Weapons/EW_Shield.asset"));
            EventBus.Clear();
            AchievementTracker.Init();
            AchievementTracker.CountInEditor = true;

            EventBus.Publish(new AttackWindupStarted(Vector3.zero, foe));
            Assert.IsEmpty(Achievements.MarksWith(Achievements.MetPrefix), "no run, no tutorial");
            TutorialController.Room = TutorialRoom.Fight;
            EventBus.Publish(new AttackWindupStarted(Vector3.zero, foe));
            EventBus.Publish(new ObjectGrabbed(foe.transform));
            CollectionAssert.AreEquivalent(new[] { "met.enemy.RL_DominionTrooper", "met.kit.EW_Baton", "met.kit.EW_Shield", "met.weapon.katana" }, Achievements.MarksWith(Achievements.MetPrefix));

            var saved = new MetaSaveData();
            Achievements.WriteTo(saved);
            int unlocked = Achievements.UnlockedCount;
            Achievements.ApplyFrom(JsonUtility.FromJson<MetaSaveData>(JsonUtility.ToJson(saved)));
            Assert.AreEqual(4, Achievements.MarksWith(Achievements.MetPrefix).Count);
            Assert.AreEqual(unlocked, Achievements.UnlockedCount);
        }

        [Test]
        public void ABossInALaterPhase_IsStillTheSameBoss()
        {
            foe = new GameObject("foe");
            foe.SetActive(false);
            var enemy = foe.AddComponent<Enemy>();
            enemy.Configure(clone = Object.Instantiate(AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/Ronin7/Data/Roguelike/Enemies/RL_Kerrax_P2.asset")));
            Assert.AreEqual("RL_Kerrax", enemy.DefinitionName);
        }
    }
}
