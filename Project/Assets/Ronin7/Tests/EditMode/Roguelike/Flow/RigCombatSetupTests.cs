using NUnit.Framework;
using Ronin7.Flow;
using Ronin7.Player;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P11-01a: RigCombatSetup.Wire adds the skill panel + active controllers once.</summary>
    public class RigCombatSetupTests
    {
        [Test]
        public void Wire_AddsPanelComponents_Idempotently()
        {
            var rig = new GameObject("Rig");
            try
            {
                RigCombatSetup.Wire(rig, null, null);
                RigCombatSetup.Wire(rig, null, null);
                Assert.AreEqual(1, rig.GetComponents<SkillPanelController>().Length);
                Assert.IsNotNull(rig.GetComponent<SkillPanelView>());
                Assert.IsNotNull(rig.GetComponent<GesturePopup>());
                Assert.IsNotNull(rig.GetComponent<SpiritBladeController>());
                Assert.IsNotNull(rig.GetComponent<ShieldBashWaveController>());
                Assert.IsNotNull(rig.GetComponent<RapidLashController>());
            }
            finally { Object.DestroyImmediate(rig); }
        }
    }
}
