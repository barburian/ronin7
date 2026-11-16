using NUnit.Framework;
using Ronin7.Core;
using System;
using System.IO;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ronin7.Tests.EditMode
{
    /// <summary>Atomic write / .bak recovery / delete primitives shared by meta.json and run.json.</summary>
    public class SaveSystemTests
    {
        private string testDirectory;
        private string path;

        [SetUp]
        public void SetUp()
        {
            testDirectory = Path.Combine(Path.GetTempPath(), "ss_savetests_" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(testDirectory);
            SaveSystem.DirectoryOverride = testDirectory;
            path = Path.Combine(testDirectory, "t.json");
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                if (System.IO.Directory.Exists(testDirectory))
                    System.IO.Directory.Delete(testDirectory, recursive: true);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"Failed to delete test directory {testDirectory}: {ex.Message}");
            }
            SaveSystem.DirectoryOverride = null;
        }

        private static string Json(int echoes) => JsonUtility.ToJson(new MetaSaveData { metaEchoes = echoes });

        [Test]
        public void WriteAtomic_ThenReadJson_RoundTrips_AndLeavesNoTemp()
        {
            SaveSystem.WriteAtomic(path, Json(7));

            Assert.AreEqual(7, SaveSystem.ReadJson<MetaSaveData>(path).metaEchoes);
            Assert.IsFalse(File.Exists(path + ".tmp"));
        }

        [Test]
        public void ReadJson_CorruptFileWithGoodBackup_RecoversPreviousWrite()
        {
            SaveSystem.WriteAtomic(path, Json(1));
            SaveSystem.WriteAtomic(path, Json(2));
            Assert.IsTrue(File.Exists(path + ".bak"), "overwrite should keep a .bak");
            File.WriteAllText(path, "{ this is not valid json ][");

            LogAssert.ignoreFailingMessages = true;
            try { Assert.AreEqual(1, SaveSystem.ReadJson<MetaSaveData>(path).metaEchoes); }
            finally { LogAssert.ignoreFailingMessages = false; }
        }

        [Test]
        public void ReadJson_CorruptFileAndCorruptBackup_ReturnsNull()
        {
            File.WriteAllText(path, "{ this is not valid json ][");
            File.WriteAllText(path + ".bak", "{ also garbage ][");

            LogAssert.ignoreFailingMessages = true;
            try { Assert.IsNull(SaveSystem.ReadJson<MetaSaveData>(path)); }
            finally { LogAssert.ignoreFailingMessages = false; }
        }

        [Test]
        public void DeleteWithBackup_RemovesFileAndBackup()
        {
            SaveSystem.WriteAtomic(path, Json(1));
            SaveSystem.WriteAtomic(path, Json(2));

            SaveSystem.DeleteWithBackup(path);

            Assert.IsFalse(File.Exists(path));
            Assert.IsFalse(File.Exists(path + ".bak"));
            Assert.IsNull(SaveSystem.ReadJson<MetaSaveData>(path));
        }
    }
}
