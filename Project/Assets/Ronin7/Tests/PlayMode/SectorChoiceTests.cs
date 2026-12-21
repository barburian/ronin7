using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Flow;
using Ronin7.Player;
using Ronin7.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ronin7.Tests.PlayMode
{
    /// <summary>P13-02: a run resumed at the CHECKPOINT of a beaten boss gets an empty boss room with one arch per sector on
    /// offer, no second reward, and walking through an arch enters THAT sector. Real arena + director, no real scene load.</summary>
    public class SectorChoiceTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private string saveDir;
        private GameObject directorGo, rigGo, arenaGo, camGo;
        private ArenaRoomLibrary library;
        private EnemySpawnTable table;
        private Material surface;

        [SetUp]
        public void SetUp()
        {
            saveDir = Path.Combine(Path.GetTempPath(), "ronin7_sector_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(saveDir);
            SaveSystem.DirectoryOverride = saveDir;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in new[] { directorGo, rigGo, arenaGo, camGo }) if (go != null) Object.Destroy(go);
            foreach (var o in new Object[] { library, table, surface }) if (o != null) Object.DestroyImmediate(o);
            RunState.Reset();
            EventBus.Clear();
            SaveSystem.DirectoryOverride = null;
            if (Directory.Exists(saveDir)) Directory.Delete(saveDir, true);
        }

        [UnityTest]
        public IEnumerator ResumedCheckpoint_WalkThroughSecondArch_EntersThatSector([Values(0, 1)] int gate)
        {
            RunState.Begin(1);
            while (RunState.CurrentNode.Kind != RoomKind.Boss) Assert.IsTrue(RunState.Advance(RunState.NextChoices[0]));
            RunState.MarkCheckpoint();
            RunSnapshot saved = RunState.ToSnapshot();
            RunState.Reset();
            Assert.IsTrue(RunState.Restore(saved));
            SectorId[] offers = RunState.SectorOffers;
            Assert.AreEqual(2, offers.Length);

            camGo = new GameObject("Camera") { tag = "MainCamera" };
            camGo.AddComponent<Camera>();
            rigGo = new GameObject("Rig");
            rigGo.AddComponent<VRRig>();
            rigGo.AddComponent<Health>().Configure(100f);
            directorGo = new GameObject("RunDirector");
            directorGo.AddComponent<RunDirector>();

            int[] choices = null;
            System.Action<PathChoiceOffered> onOffer = o => choices = o.Choices;
            EventBus.Subscribe(onOffer);

            library = ScriptableObject.CreateInstance<ArenaRoomLibrary>();
            library.biomes = new ArenaRoomLibrary.Biome[0];
            library.surfaceMaterial = surface = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            table = ScriptableObject.CreateInstance<EnemySpawnTable>();
            arenaGo = new GameObject("RunArena");
            arenaGo.SetActive(false);
            var arena = arenaGo.AddComponent<RunArenaController>();
            typeof(RunArenaController).GetField("roomLibrary", Private).SetValue(arena, library);
            typeof(RunArenaController).GetField("spawnTable", Private).SetValue(arena, table);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Sector panel could not be built")); // no EventSystem here
            arenaGo.SetActive(true);
            yield return null;
            yield return null;

            Assert.IsTrue(arena.IsCleared, "the beaten boss does not come back");
            Assert.AreEqual(0, RunState.Shards, "the boss reward is not paid twice");
            Assert.IsNotNull(choices, "arches are up");
            Assert.AreEqual(2, choices.Length);
            foreach (SectorId id in offers)
                Assert.IsTrue(System.Array.Exists(arenaGo.GetComponentsInChildren<TMPro.TextMeshPro>(), t => t.text.Contains(SectorText.Name(id))), id + " is written on an arch");

            float half = RunScaling.ArenaHalfExtent(RoomKind.Boss);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("No GameFlowManager")); // the next load is requested
            camGo.transform.position = new Vector3(ArenaGeometryBuilder.GateX(gate, 2, half), 1.6f, half - 0.8f);
            yield return null;
            yield return null;

            Assert.AreEqual(1, RunState.CurrentNode.Sector, "second position in the run");
            Assert.AreEqual(offers[gate], RunState.CurrentSector);
            Assert.IsFalse(RunState.AtCheckpoint);
            CollectionAssert.AreEqual(RunState.ToSnapshot().sectorOrder, RunSnapshot.Read().sectorOrder, "the pick is saved");
        }
    }
}
