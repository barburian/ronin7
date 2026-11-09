using System;
using System.IO;
using NUnit.Framework;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike.Core
{
    /// <summary>G7 for Phase 10 (P10-06a): a P10 run.json with appended ownedActives loads and resumes.
    /// Fixtures in Project/TestData/saves_phase10/.</summary>
    public class SavesPhase10FixtureTests
    {
        private string testDirectory;

        private static string Fixture(string file) =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "TestData", "saves_phase10", file));

        [SetUp]
        public void SetUp()
        {
            RunState.Reset();
            MetaProgression.ResetForTests();
            testDirectory = Path.Combine(Path.GetTempPath(), "ronin7_g7p10_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(testDirectory);
            SaveSystem.DirectoryOverride = testDirectory;
        }

        [TearDown]
        public void TearDown()
        {
            RunState.Reset();
            MetaProgression.ResetForTests();
            SaveSystem.DirectoryOverride = null;
            if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
        }

        [Test]
        public void P10Pair_LoadsAndResumesOwnedActives()
        {
            File.Copy(Fixture("meta.json"), Path.Combine(testDirectory, "meta.json"));
            File.Copy(Fixture("run.json"), Path.Combine(testDirectory, "run.json"));
            MetaProgression.Load();
            Assert.AreEqual(940, MetaProgression.Echoes);

            RunSnapshot snapshot = RunSnapshot.Read();
            Assert.IsNotNull(snapshot);
            Assert.AreEqual(2, snapshot.ownedActives.Count);
            Assert.IsTrue(RunState.Restore(snapshot));
            Assert.IsTrue(RunState.HasActive("art.charged_slash"));
            Assert.IsTrue(RunState.HasActive("art.blade_throw"));
            Assert.AreEqual(2, RunState.HitsTaken);
            Assert.AreEqual(940, MetaProgression.Echoes, "resuming banks nothing");
        }
    }
}
