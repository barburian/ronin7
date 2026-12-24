using NUnit.Framework;
using Ronin7.Audio;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>
    /// Covers <see cref="AudioDirector"/>'s pure decision seams added for the roguelike run: per-sector
    /// ambience selection (<see cref="AudioDirector.SectorAmbience"/>) and the explore/combat music
    /// decision (<see cref="AudioDirector.CombatOrExploreMusic"/>). Both are plain data-in/data-out
    /// functions with no MonoBehaviour/EventBus dependency, so they're covered directly rather than by
    /// spinning up the full singleton + scene.
    /// </summary>
    public class AudioDirectorTests
    {
        private static AudioClip NewClip(string name) => AudioClip.Create(name, 1, 1, 1000, false);

        // ---- SectorAmbience: sector -> theme mapping (0 = rust, 1 = program, 2 = garden) ----

        [Test]
        public void Windup_DodgeOnlyWins_ThenShot_ThenTheAttackersOwnVoice()
        {
            AudioClip Clip(string n) => AudioClip.Create(n, 8, 1, 8000, false);
            AudioClip heavy = Clip("h"), shot = Clip("r"), own = Clip("o");
            Assert.AreSame(heavy, AudioDirector.PickWindup(true, true, heavy, shot, own));
            Assert.AreSame(shot, AudioDirector.PickWindup(false, true, heavy, shot, own));
            Assert.AreSame(own, AudioDirector.PickWindup(false, false, heavy, shot, own));
            Assert.AreSame(own, AudioDirector.PickWindup(false, true, heavy, null, own));
        }

        [TestCase(true, 1)]
        [TestCase(false, 0)]
        public void UiClick_OnlyAButtonThatWorksIsHeard(bool works, int heard)
        {
            var go = new GameObject("button", typeof(UnityEngine.UI.Button));
            int clicks = 0;
            System.Action<Ronin7.Flow.UiClicked> on = _ => clicks++;
            Ronin7.Core.EventBus.Subscribe(on);
            try
            {
                go.GetComponent<UnityEngine.UI.Button>().interactable = works;
                Ronin7.Flow.UiClicks.OnClick(go, null);
                Assert.AreEqual(heard, clicks);
            }
            finally { Ronin7.Core.EventBus.Unsubscribe(on); Object.DestroyImmediate(go); }
        }

        [Test]
        public void PerfectParry_RingsHigherThanAPlainOne()
        {
            Assert.AreEqual(1f, AudioDirector.DeflectPitch(false));
            Assert.Greater(AudioDirector.DeflectPitch(true), 1.2f);
        }

        [Test]
        public void FightSounds_VaryALittle_AndAPerfectParryStaysClearlyHigher()
        {
            float min = float.MaxValue, max = 0f;
            for (int i = 0; i < 500; i++) { float v = AudioDirector.Vary(); min = Mathf.Min(min, v); max = Mathf.Max(max, v); }
            Assert.GreaterOrEqual(min, 1f - AudioDirector.PitchSpread);
            Assert.LessOrEqual(max, 1f + AudioDirector.PitchSpread);
            Assert.Greater(max - min, 0.05f, "repeats must not sound identical");
            Assert.Greater(AudioDirector.DeflectPitch(true) * min, AudioDirector.DeflectPitch(false) * max * 1.1f);
        }

        // An empty slot is silent without an error, so look at the shipped scene itself.
        [TestCase("postureBroken")]
        [TestCase("boltFired")]
        [TestCase("windupRanged")]
        [TestCase("uiClick")]
        public void BootScene_HasAClipInTheSlot(string field) =>
            StringAssert.IsMatch(@"\n  " + field + @": \{fileID: 8300000, guid: ", System.IO.File.ReadAllText("Assets/Ronin7/Scenes/Phase6_Boot.unity"));

        [Test]
        public void SectorAmbience_Sector0_ReturnsRust()
        {
            var rust = NewClip("rust");
            var program = NewClip("program");
            var garden = NewClip("garden");
            Assert.AreSame(rust, AudioDirector.SectorAmbience(0, rust, program, garden));
        }

        [Test]
        public void SectorAmbience_Sector1_ReturnsProgram()
        {
            var rust = NewClip("rust");
            var program = NewClip("program");
            var garden = NewClip("garden");
            Assert.AreSame(program, AudioDirector.SectorAmbience(1, rust, program, garden));
        }

        [Test]
        public void SectorAmbience_Sector2_ReturnsGarden()
        {
            var rust = NewClip("rust");
            var program = NewClip("program");
            var garden = NewClip("garden");
            Assert.AreSame(garden, AudioDirector.SectorAmbience(2, rust, program, garden));
        }

        [Test]
        public void SectorAmbience_WrapsLikeArenaRoomLibrary_ForSector()
        {
            // Nine SectorIds / library biomes (P13-12); ArenaRoomLibrary.ForSector wraps rather than throwing,
            // and this mirrors it so the two never disagree about which biome a given sector index means.
            var rust = NewClip("rust");
            var program = NewClip("program");
            var garden = NewClip("garden");
            Assert.AreSame(rust, AudioDirector.SectorAmbience(9, rust, program, garden));
            Assert.AreSame(program, AudioDirector.SectorAmbience(10, rust, program, garden));
            Assert.AreSame(rust, AudioDirector.SectorAmbience(-9, rust, program, garden));
        }

        [Test]
        public void SectorAmbience_LaterSectors_ReuseTheClosestBed()
        {
            var rust = NewClip("rust");
            var program = NewClip("program");
            var garden = NewClip("garden");
            Assert.AreSame(rust, AudioDirector.SectorAmbience(3, rust, program, garden));    // Iron Dojo: interior hum
            Assert.AreSame(garden, AudioDirector.SectorAmbience(4, rust, program, garden));  // Bone Canyon: wind
            Assert.AreSame(program, AudioDirector.SectorAmbience(5, rust, program, garden)); // Ninefold Mines: dread drone
            Assert.AreSame(garden, AudioDirector.SectorAmbience(6, rust, program, garden));  // Velorum: airy court
            Assert.AreSame(rust, AudioDirector.SectorAmbience(7, rust, program, garden));    // The Tide: hull hum
            Assert.AreSame(program, AudioDirector.SectorAmbience(8, rust, program, garden)); // Obsidian Throne: dread drone
        }

        [Test]
        public void SectorAmbience_UnassignedClips_ReturnsNull_StaysSilent()
        {
            // Every clip field on AudioDirector is optional (unassigned = silent) — the mapping must
            // not throw or substitute a different theme just because one slot is empty.
            Assert.IsNull(AudioDirector.SectorAmbience(1, null, null, null));
        }

        // ---- CombatOrExploreMusic: aggro -> music bed decision ----

        [Test]
        public void CombatOrExploreMusic_NoAggro_ReturnsExplore()
        {
            var explore = NewClip("explore");
            var combat = NewClip("combat");
            Assert.AreSame(explore, AudioDirector.CombatOrExploreMusic(false, explore, combat));
        }

        [Test]
        public void CombatOrExploreMusic_Aggro_ReturnsCombat()
        {
            var explore = NewClip("explore");
            var combat = NewClip("combat");
            Assert.AreSame(combat, AudioDirector.CombatOrExploreMusic(true, explore, combat));
        }

        // ---- Hazard hits on the player (vents, pollen, Volatile blasts): quieter hit clip, throttled ----

        [Test]
        public void HazardHit_OnlyUnattributedPlayerDamage_Throttled()
        {
            Assert.IsTrue(AudioDirector.ShouldPlayHazardHit(true, true, 10f, 10f));
            Assert.IsFalse(AudioDirector.ShouldPlayHazardHit(false, true, 10f, 0f), "enemy hits use PlayerHit's own cue");
            Assert.IsFalse(AudioDirector.ShouldPlayHazardHit(true, false, 10f, 0f), "enemies taking hazard damage stay silent");
            Assert.IsFalse(AudioDirector.ShouldPlayHazardHit(true, true, 10f, 10f + AudioDirector.HazardHitGap * 0.5f), "within the gap");
        }

        [Test]
        public void SameClip_SpawnAndDefeatCues_OnePerGap()
        {
            Assert.IsTrue(AudioDirector.ShouldPlaySameClip(0f, -1f, AudioDirector.SameClipGap), "first cue of the session plays");
            Assert.IsFalse(AudioDirector.ShouldPlaySameClip(5f, 5f, AudioDirector.SameClipGap), "same frame: one copy only");
            Assert.IsFalse(AudioDirector.ShouldPlaySameClip(5.02f, 5f, AudioDirector.SameClipGap));
            Assert.IsTrue(AudioDirector.ShouldPlaySameClip(5.1f, 5f, AudioDirector.SameClipGap));
        }
    }
}
