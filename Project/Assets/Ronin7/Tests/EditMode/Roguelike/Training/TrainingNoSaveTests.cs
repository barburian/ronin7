using System;
using System.IO;
using NUnit.Framework;
using Ronin7.Core;
using UnityEngine.TestTools;

namespace Ronin7.Tests.EditMode.Roguelike.Training
{
    /// <summary>P11-04 (A17.8): while TrainingMode is active nothing persistent changes.</summary>
    public class TrainingNoSaveTests
    {
        private string dir;
        private string MetaFile => Path.Combine(dir, "meta.json");

        [SetUp]
        public void SetUp()
        {
            MetaProgression.ResetForTests();
            CampaignState.Reset();
            dir = Path.Combine(Path.GetTempPath(), "ss_training_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveSystem.DirectoryOverride = dir;
            MetaProgression.Load();
            MetaProgression.AddEchoes(7);
            MetaProgression.Save(); // a real meta.json to compare against
        }

        [TearDown]
        public void TearDown()
        {
            TrainingMode.Active = false;
            RunState.Reset();
            MetaProgression.Reset();
            CampaignState.Reset();
            SaveSystem.DirectoryOverride = null;
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        [Test]
        public void Saves_AreBlocked_FilesUnchanged()
        {
            byte[] before = File.ReadAllBytes(MetaFile);
            TrainingMode.Active = true;
            MetaProgression.AddEchoes(100);
            LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex(@"\[Training\] blocked save meta\.json"));
            MetaProgression.Save();
            LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex(@"\[Training\] blocked save run\.json"));
            RunSnapshot.Write(new RunSnapshot());
            LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex(@"\[Training\] blocked save slot1\.json"));
            SaveSystem.Save(1, CampaignState.ToSaveData());

            CollectionAssert.AreEqual(before, File.ReadAllBytes(MetaFile));
            Assert.IsFalse(File.Exists(Path.Combine(dir, "run.json")));
            Assert.IsFalse(File.Exists(Path.Combine(dir, "slot1.json")));
        }

        [Test]
        public void CampaignStats_AndTutorial_AreSkipped()
        {
            int kills = CampaignStats.EnemiesDefeated, parries = CampaignStats.PerfectParries, combo = CampaignStats.BestCombo;
            TrainingMode.Active = true;
            CampaignStats.RecordEnemyDefeated();
            CampaignStats.RecordPerfectParry();
            CampaignStats.RecordCombo(combo + 50);
            MetaProgression.CompleteTutorial();
            Assert.AreEqual(kills, CampaignStats.EnemiesDefeated);
            Assert.AreEqual(parries, CampaignStats.PerfectParries);
            Assert.AreEqual(combo, CampaignStats.BestCombo);
            TrainingMode.Active = false;
            Assert.IsFalse(File.ReadAllText(MetaFile).Contains("\"tutorialDone\": true"));
            CampaignStats.RecordEnemyDefeated();
            Assert.AreEqual(kills + 1, CampaignStats.EnemiesDefeated, "guard lifts when Training ends");
        }

        [Test]
        public void TrainingLoadout_LeavesMetaAndRunStateClean()
        {
            byte[] before = File.ReadAllBytes(MetaFile);
            string selected = MetaProgression.SelectedLoadout;
            TrainingMode.Active = true;
            RunState.SetTrainingLoadout(WeaponId.Whip);
            RunState.SetTrainingLoadout(WeaponId.Katana);
            Assert.IsFalse(RunState.InRun);
            RunState.Reset();
            TrainingMode.Active = false;

            Assert.AreEqual(selected, MetaProgression.SelectedLoadout);
            CollectionAssert.AreEqual(before, File.ReadAllBytes(MetaFile));
            Assert.AreEqual(0, RunState.OwnedActives.Count);
            RunState.Begin(1u);
            Assert.AreEqual(0, RunState.OwnedActives.Count, "a run after Training starts with no training actives");
        }
    }
}
