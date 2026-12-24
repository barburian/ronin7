using System.Collections;
using System.IO;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Flow;
using Ronin7.Player;
using Ronin7.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Ronin7.Tests.PlayMode
{
    /// <summary>P11-04 (A17.8): a Training kill heals the player and leaves meta.json / run.json untouched.</summary>
    public class TrainingNoSaveTests
    {
        private string dir;

        [SetUp]
        public void SetUp()
        {
            MetaProgression.Reset();
            dir = Path.Combine(Path.GetTempPath(), "ss_trainpm_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveSystem.DirectoryOverride = dir;
            MetaProgression.Load();
            MetaProgression.AddEchoes(3);
            MetaProgression.Save();
        }

        [TearDown]
        public void TearDown()
        {
            SaveSystem.DirectoryOverride = null;
            TrainingMode.Active = false;
            RunState.Reset();
            MetaProgression.Reset();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        [UnityTest]
        public IEnumerator TrainingKill_HealsPlayer_AndWritesNothing()
        {
            string meta = Path.Combine(dir, "meta.json");
            byte[] before = File.ReadAllBytes(meta);
            System.DateTime stamp = File.GetLastWriteTimeUtc(meta);
            int kills = CampaignStats.EnemiesDefeated;

            yield return SceneManager.LoadSceneAsync(TrainingController.SceneName, LoadSceneMode.Single);
            yield return null; yield return null;
            Assert.IsTrue(TrainingMode.Active);
            Assert.IsFalse(RunState.InRun);

            // B6-11: the lectern is away while the weapon panel is up, and back once it closes.
            var panel = Object.FindAnyObjectByType<WeaponSelectPanel>();
            Assert.IsNotNull(panel);
            Assert.IsNull(Object.FindAnyObjectByType<TrainingLectern>());
            Object.Destroy(panel.gameObject);
            yield return null;
            Assert.IsNotNull(Object.FindAnyObjectByType<TrainingLectern>());

            var spawner = Object.FindAnyObjectByType<TrainingSpawner>();
            Assert.IsNotNull(spawner);
            var player = VRRig.Instance.GetComponent<Health>();
            player.SetCurrent(player.Max * 0.5f);

            Assert.IsTrue(spawner.TrySpawn());
            yield return new WaitForSeconds(1.5f); // spawn telegraph (1.2 s)
            var enemy = spawner.GetComponentInChildren<Health>();
            Assert.IsNotNull(enemy);
            enemy.ApplyDamage(new DamageInfo(100000f, enemy.transform.position, Vector3.down, null, DamageType.Status)); // Status: a rolled Duelist guards other hits to 0
            yield return null;

            Assert.IsFalse(spawner.IsAlive);
            Assert.AreEqual(player.Max, player.Current, 0.01f);
            Assert.AreEqual(kills, CampaignStats.EnemiesDefeated);
            CollectionAssert.AreEqual(before, File.ReadAllBytes(meta));
            Assert.AreEqual(stamp, File.GetLastWriteTimeUtc(meta));
            Assert.IsFalse(File.Exists(Path.Combine(dir, "run.json")));
        }
    }
}
