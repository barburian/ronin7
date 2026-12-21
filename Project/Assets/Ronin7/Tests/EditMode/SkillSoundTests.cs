using NUnit.Framework;
using Ronin7.Audio;
using Ronin7.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ronin7.Tests.EditMode
{
    /// <summary>Skill cast cue selection, and that the shipped Boot AudioDirector actually has the combat/skill slots filled.</summary>
    public class SkillSoundTests
    {
        private static readonly string[] Ids =
        {
            SkillTable.ChargedSlash, SkillTable.BladeThrow, SkillTable.KiaiPalm,
            SkillTable.SpiritBlade, SkillTable.ChainHook, SkillTable.ShieldBashWave,
        };

        private static AudioClip Clip(string n) => AudioClip.Create(n, 1, 1, 1000, false);

        [Test]
        public void SkillClip_EachSkillGetsItsOwnClip()
        {
            var fb = Clip("fb");
            var clips = new AudioClip[6];
            for (int i = 0; i < 6; i++) clips[i] = Clip("c" + i);
            for (int i = 0; i < 6; i++)
                Assert.AreSame(clips[i], AudioDirector.SkillClip(Ids[i], fb, clips[0], clips[1], clips[2], clips[3], clips[4], clips[5]), Ids[i]);
        }

        [TestCase("art.rapid_lash")]
        [TestCase("whatever")]
        [TestCase(null)]
        public void SkillClip_UnknownIdFallsBack(string id)
        {
            var fb = Clip("fb"); var c = Clip("c");
            Assert.AreSame(fb, AudioDirector.SkillClip(id, fb, c, c, c, c, c, c));
        }

        [Test]
        public void SkillClip_EmptySlotFallsBack()
        {
            var fb = Clip("fb");
            Assert.AreSame(fb, AudioDirector.SkillClip(SkillTable.KiaiPalm, fb, null, null, null, null, null, null));
        }

        [Test]
        public void SkillBuffers_AllPeakAtPointNine()
        {
            var d = Ronin7.Editor.Art.ProceduralAudioClipBuilder.GenerateSkillBuffers();
            Assert.AreEqual(7, d.Count);
            foreach (var kv in d)
            {
                float peak = 0f;
                foreach (float s in kv.Value) peak = Mathf.Max(peak, Mathf.Abs(s));
                Assert.AreEqual(0.9f, peak, 0.01f, kv.Key);
            }
        }

        [Test]
        public void BootScene_AudioDirector_HasAllCombatAndSkillSlots()
        {
            const string path = "Assets/Ronin7/Scenes/Phase6_Boot.unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                AudioDirector director = null;
                foreach (var root in scene.GetRootGameObjects())
                    if ((director = root.GetComponentInChildren<AudioDirector>(true)) != null) break;
                Assert.IsNotNull(director, "no AudioDirector in Phase6_Boot");
                var so = new SerializedObject(director);
                foreach (var f in new[] { "swordDeflect", "swordImpact", "playerHit", "abilityActivate", "skillChargedSlash",
                    "skillBladeThrow", "skillKiaiPalm", "skillSpiritBlade", "skillChainHook", "skillShieldBash" })
                    Assert.IsNotNull(so.FindProperty(f)?.objectReferenceValue, f + " is empty");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
