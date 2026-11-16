using NUnit.Framework;
using Ronin7.Core;

namespace Ronin7.Tests.EditMode
{
    public class CampaignStatsTests
    {
        [SetUp]
        public void SetUp() => CampaignStats.Reset();

        [TearDown]
        public void TearDown() => CampaignStats.Reset();

        [Test]
        public void RecordEnemyDefeated_IncrementsCount()
        {
            CampaignStats.RecordEnemyDefeated();
            CampaignStats.RecordEnemyDefeated();

            Assert.AreEqual(2, CampaignStats.EnemiesDefeated);
        }

        [Test]
        public void Reset_ZeroesAllCounters()
        {
            CampaignStats.RecordEnemyDefeated();

            CampaignStats.Reset();

            Assert.AreEqual(0, CampaignStats.EnemiesDefeated);
        }
    }
}
