using System.Linq;
using NUnit.Framework;
using Ronin7.Audio;
using Ronin7.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>N0-13: rock and techno in the fights, a track per boss, calm when the last enemy falls.</summary>
    public class FightMusicTests
    {
        [TestCase(RoomKind.Combat, 3, false, false, false, TestName = "calm until an enemy comes")]
        [TestCase(RoomKind.Combat, 3, false, true, true, TestName = "an enemy comes: fight")]
        [TestCase(RoomKind.Combat, 2, true, false, true, TestName = "next wave still walking in: no calm gap")]
        [TestCase(RoomKind.Combat, 0, true, true, false, TestName = "last one down: calm")]
        [TestCase(RoomKind.Boss, -1, false, false, true, TestName = "boss room: at once")]
        [TestCase(RoomKind.Boss, 0, true, false, false, TestName = "boss down: calm")]
        [TestCase(RoomKind.Shop, -1, false, false, false, TestName = "shop: calm")]
        public void AFightLastsUntilTheRoomIsEmpty(RoomKind kind, int foesLeft, bool was, bool aggro, bool expected) =>
            Assert.AreEqual(expected, AudioDirector.IsFighting(kind, foesLeft, was, aggro));

        [Test]
        public void EverySecondFightSoundsDifferent_ABossKeepsItsOwn([NUnit.Framework.Range(0, 8)] int sector)
        {
            int own = AudioDirector.FightSlot(RoomKind.Combat, sector, true, false), other = AudioDirector.FightSlot(RoomKind.Combat, sector, true, true);
            Assert.AreEqual(sector * 3 + 1, own);
            Assert.AreNotEqual(own, other);
            Assert.AreEqual(1, other % 3, "another sector's fight track");
            Assert.AreEqual(sector * 3 + 2, AudioDirector.FightSlot(RoomKind.Boss, sector, true, true));
            Assert.AreEqual(sector * 3, AudioDirector.FightSlot(RoomKind.Boss, sector, false, true), "calm after the boss");
        }

        [Test]
        public void Boot_HasAllLoops_StereoAndLoadedInTheBackground()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Ronin7/Scenes/Phase6_Boot.unity");
            try
            {
                var director = scene.GetRootGameObjects().Select(r => r.GetComponentInChildren<AudioDirector>(true)).First(d => d != null);
                var so = new SerializedObject(director);
                SerializedProperty music = so.FindProperty("runMusic"), beats = so.FindProperty("runMusicBeats"), gain = so.FindProperty("runMusicGain");
                Assert.AreEqual(27, music.arraySize);
                var clips = Enumerable.Range(0, 27).Select(i => (AudioClip)music.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                Assert.AreEqual(27, clips.Distinct().Count());
                for (int i = 0; i < 27; i++)
                {
                    float bpm = beats.GetArrayElementAtIndex(i).intValue * 60f / clips[i].length;
                    Assert.That(bpm, Is.InRange(70f, 180f), clips[i].name);
                    Assert.That(gain.GetArrayElementAtIndex(i).floatValue, Is.InRange(0.2f, 2f), clips[i].name);
                    if (i % 3 == 0) continue;
                    Assert.Greater(bpm, 105f, clips[i].name + " has energy");
                    var imp = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clips[i]));
                    Assert.IsTrue(imp.loadInBackground && !imp.forceToMono, clips[i].name);
                    Assert.AreEqual(AudioClipLoadType.CompressedInMemory, imp.GetOverrideSampleSettings("Android").loadType, clips[i].name);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
