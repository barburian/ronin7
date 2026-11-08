using NUnit.Framework;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P10-02a: the Y skill panel state machine, its slow-mo channel and the A16.6 hand prompts.</summary>
    public class SkillPanelLogicTests
    {
        private static readonly PanelSkill[] Two = { new PanelSkill(SkillTable.ChargedSlash, 0f), new PanelSkill(SkillTable.BladeThrow, 4f) };
        private SkillPanelLogic p;

        [SetUp] public void SetUp() { p = new SkillPanelLogic(); }

        [TearDown]
        public void TearDown()
        {
            TimeScaleArbiter.ResetForTests();
            Time.timeScale = 1f;
        }

        [Test]
        public void Open_SlowsTo015_AndSuspendsLocomotion()
        {
            Assert.IsNull(p.CurrentTimeScaleRequest);
            p.Toggle(Two);
            Assert.IsTrue(p.IsOpen);
            Assert.AreEqual(0.15f, p.CurrentTimeScaleRequest.Value, 1e-5f);
            Assert.IsTrue(p.LocomotionSuspended);
        }

        [Test]
        public void Open_WithNoActives_StillSlows_AndCannotPick()
        {
            p.Toggle(new PanelSkill[0]);
            Assert.AreEqual(0.15f, p.CurrentTimeScaleRequest.Value, 1e-5f);
            p.MoveHighlight(1);
            Assert.IsFalse(p.Pick());
        }

        [Test]
        public void YAgain_Closes_RampsToOneOver02s()
        {
            p.Toggle(Two);
            p.Toggle(Two);
            Assert.IsNull(p.PickedSkill);
            Assert.IsFalse(p.LocomotionSuspended);
            Assert.AreEqual(0.15f, p.CurrentTimeScaleRequest.Value, 1e-5f);
            p.Tick(0.1f);
            Assert.AreEqual(0.575f, p.CurrentTimeScaleRequest.Value, 1e-4f);
            p.Tick(0.1f);
            Assert.IsFalse(p.IsOpen);
            Assert.IsNull(p.CurrentTimeScaleRequest);
        }

        [Test]
        public void BrowseTimeout_At5sRealTime_ClosesWithNoPick()
        {
            p.Toggle(Two);
            p.Tick(4.9f);
            Assert.AreEqual(SkillPanelLogic.PanelState.Browsing, p.State);
            p.Tick(0.2f);
            Assert.AreEqual(SkillPanelLogic.PanelState.RampingOut, p.State);
            Assert.IsNull(p.PickedSkill);
            p.Tick(0.2f);
            Assert.IsFalse(p.IsOpen);
        }

        [Test]
        public void Highlight_WrapsWithTwo_StaysWithOne()
        {
            p.Toggle(Two);
            p.MoveHighlight(1); Assert.AreEqual(1, p.HighlightIndex);
            p.MoveHighlight(1); Assert.AreEqual(0, p.HighlightIndex);
            p.MoveHighlight(-1); Assert.AreEqual(1, p.HighlightIndex);

            var q = new SkillPanelLogic();
            q.Toggle(new[] { Two[0] });
            q.MoveHighlight(1); Assert.AreEqual(0, q.HighlightIndex);
            q.MoveHighlight(-1); Assert.AreEqual(0, q.HighlightIndex);
        }

        [Test]
        public void CannotPick_CoolingDownSkill()
        {
            p.Toggle(Two);
            p.MoveHighlight(1);
            Assert.IsFalse(p.Pick());
            Assert.AreEqual(SkillPanelLogic.PanelState.Browsing, p.State);
            Assert.IsNull(p.PickedSkill);
        }

        [Test]
        public void Pick_HoldsSlowUntilGestureDone_ThenRamps_LocomotionStaysOn()
        {
            p.Toggle(Two);
            Assert.IsTrue(p.Pick());
            Assert.AreEqual(SkillTable.ChargedSlash, p.PickedSkill);
            Assert.IsFalse(p.LocomotionSuspended);
            p.Tick(2.5f);
            Assert.AreEqual(0.15f, p.CurrentTimeScaleRequest.Value, 1e-5f);
            p.NotifyGestureDone();
            p.Tick(0.1f);
            Assert.AreEqual(0.575f, p.CurrentTimeScaleRequest.Value, 1e-4f);
            p.Tick(0.1f);
            Assert.IsFalse(p.IsOpen);
        }

        [Test]
        public void Pick_GestureCapAt3s_FizzlesThenRamps()
        {
            string fizzled = null;
            p.Fizzled += id => fizzled = id;
            p.Toggle(Two);
            p.Pick();
            p.Tick(2.9f);
            Assert.IsNull(fizzled);
            p.Tick(0.2f);
            Assert.AreEqual(SkillTable.ChargedSlash, fizzled);
            Assert.AreEqual(SkillPanelLogic.PanelState.RampingOut, p.State);
            p.Tick(0.2f);
            Assert.IsNull(p.CurrentTimeScaleRequest);
        }

        [Test]
        public void YDuringPick_IsIgnored()
        {
            p.Toggle(Two);
            p.Pick();
            p.Toggle(Two);
            Assert.AreEqual(SkillPanelLogic.PanelState.AwaitingGesture, p.State);
        }

        [Test]
        public void HandNeeds_MapFromSkillIds()
        {
            Assert.AreEqual(HandNeed.WeaponOnly, SkillPanelLogic.HandNeedOf(SkillTable.ChargedSlash));
            Assert.AreEqual(HandNeed.WeaponOnly, SkillPanelLogic.HandNeedOf(SkillTable.RapidLash));
            Assert.AreEqual(HandNeed.EmptyOffHand, SkillPanelLogic.HandNeedOf(SkillTable.KiaiPalm));
            Assert.AreEqual(HandNeed.EmptyOffHand, SkillPanelLogic.HandNeedOf(SkillTable.ChainHook));
            Assert.AreEqual(HandNeed.SecondKatanaHolstered, SkillPanelLogic.HandNeedOf(SkillTable.SpiritBlade));
            Assert.AreEqual(HandNeed.ShieldHeld, SkillPanelLogic.HandNeedOf(SkillTable.ShieldBashWave));
        }

        [Test]
        public void HandPrompts()
        {
            Assert.AreEqual("HOLSTER YOUR BLADE", SkillPanelLogic.HandPrompt(HandNeed.EmptyOffHand, true, false));
            Assert.IsNull(SkillPanelLogic.HandPrompt(HandNeed.EmptyOffHand, false, false));
            Assert.AreEqual("HOLSTER YOUR BLADE", SkillPanelLogic.HandPrompt(HandNeed.SecondKatanaHolstered, true, false));
            Assert.IsNull(SkillPanelLogic.HandPrompt(HandNeed.SecondKatanaHolstered, false, false));
            Assert.AreEqual("DRAW YOUR SHIELD", SkillPanelLogic.HandPrompt(HandNeed.ShieldHeld, false, false));
            Assert.IsNull(SkillPanelLogic.HandPrompt(HandNeed.ShieldHeld, false, true));
            Assert.IsNull(SkillPanelLogic.HandPrompt(HandNeed.WeaponOnly, true, false));
        }

        [Test]
        public void SkillPanelChannel_WinsOverZanshin_PauseWinsOverPanel()
        {
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Zanshin, 0.4f);
            TimeScaleArbiter.SetRequest(TimeScaleChannel.SkillPanel, SkillPanelLogic.PanelTimeScale);
            Assert.AreEqual(0.15f, TimeScaleArbiter.EffectiveScale, 1e-5f);
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Pause, 0f);
            Assert.AreEqual(0f, TimeScaleArbiter.EffectiveScale);
            TimeScaleArbiter.ClearRequest(TimeScaleChannel.Pause);
            TimeScaleArbiter.ClearRequest(TimeScaleChannel.SkillPanel);
            Assert.AreEqual(0.4f, TimeScaleArbiter.EffectiveScale, 1e-5f);
        }
            [Test]
        public void SlowScale_FlooredValue_UsedOpenAndRampStartsThere()
        {
            p.SlowScale = ComfortOptions.SlowMoScale(SkillPanelLogic.PanelTimeScale, 0.4f);
            Assert.AreEqual(0.4f, p.SlowScale, 1e-5f);
            p.Toggle(Two);
            Assert.AreEqual(0.4f, p.CurrentTimeScaleRequest.Value, 1e-5f);
            p.Toggle(Two); // close -> ramp
            Assert.AreEqual(0.4f, p.CurrentTimeScaleRequest.Value, 1e-5f);
            p.Tick(SkillPanelLogic.RampSeconds * 0.5f);
            Assert.AreEqual(0.7f, p.CurrentTimeScaleRequest.Value, 1e-4f);
        }

        [Test]
        public void ChainHook_ShieldHeld_PromptsStow_BladeStillHolster()
        {
            Assert.AreEqual(SkillPanelLogic.StowShieldPrompt, SkillPanelLogic.HandPrompt(HandNeed.EmptyOffHand, false, true));
            Assert.AreEqual(SkillPanelLogic.HolsterPrompt, SkillPanelLogic.HandPrompt(HandNeed.EmptyOffHand, true, true));
            Assert.IsNull(SkillPanelLogic.HandPrompt(HandNeed.EmptyOffHand, false, false));
        }

        [Test]
        public void StickFlick_FiresOnEdge_RearmsUnderRelease()
        {
            var f = new StickFlick();
            Assert.AreEqual(0, f.Update(0.5f));
            Assert.AreEqual(1, f.Update(0.8f));
            Assert.AreEqual(0, f.Update(0.9f));   // held
            Assert.AreEqual(0, f.Update(0.5f));   // not re-armed yet
            Assert.AreEqual(0, f.Update(0.1f));   // re-arms
            Assert.AreEqual(-1, f.Update(-0.8f));
        }

        [Test]
        public void GestureTips_DefaultsOn_AndRoundtrips()
        {
            Assert.IsTrue(GameSettings.Default.GestureTips);
            var s = GameSettings.Default; s.GestureTips = false;
            Ronin7.Audio.SettingsService.Persist(s);
            Assert.IsFalse(Ronin7.Audio.SettingsService.Load().GestureTips);
            PlayerPrefs.DeleteKey(Ronin7.Audio.SettingsService.KeyGestureTips);
            Assert.IsTrue(Ronin7.Audio.SettingsService.Load().GestureTips);
        }
    }
}
