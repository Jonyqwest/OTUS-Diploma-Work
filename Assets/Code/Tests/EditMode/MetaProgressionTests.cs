using TwinWings.Core;
using TwinWings.Data;
using TwinWings.Domains.Meta;
using NUnit.Framework;
using UnityEngine;

namespace TwinWings.Tests
{
   public sealed class MetaProgressionTests
   {
      private GameConfig _config;

      [SetUp]
      public void SetUp()
      {
         _config = ScriptableObject.CreateInstance<GameConfig>();
         _config.UpgradeBasePrice = 10;
         _config.UpgradeMaxLevel = 2;
      }

      [TearDown]
      public void TearDown() => Object.DestroyImmediate(_config);

      [Test]
      public void FlySpeedUpgradeGrowsMaxSpeedAndRampReducesTime()
      {
         var rulesBase = new WingTuningData { MaxFlySpeed = 40f, MaxRunSpeed = 15f, FlightTimeToMaxSpeed = 40f, SteeringSpeed = 35f };
         var levels = new UpgradeLevels { FlySpeed = 2, Ramp = 1 };

         WingTuningData result = MetaRules.BuildTuning(rulesBase, levels, _config);

         Assert.That(result.MaxFlySpeed, Is.GreaterThan(rulesBase.MaxFlySpeed));
         Assert.That(result.FlightTimeToMaxSpeed, Is.LessThan(rulesBase.FlightTimeToMaxSpeed));
      }

      [Test]
      public void LevelCapStopsFurtherPurchaseWithoutSpending()
      {
         Assert.That(MetaRules.CanBuy(balance: 100, currentLevel: 2, maxLevel: 2, price: 30), Is.False);
         Assert.That(MetaRules.CanBuy(balance: 5, currentLevel: 0, maxLevel: 2, price: 10), Is.False);
         Assert.That(MetaRules.CanBuy(balance: 10, currentLevel: 0, maxLevel: 2, price: 10), Is.True);
      }

      [Test]
      public void UpgradeIdsAreStable()
      {
         Assert.That((int)WingUpgradeId.None, Is.EqualTo(0));
         Assert.That((int)WingUpgradeId.RunSpeed, Is.EqualTo(1));
         Assert.That((int)WingUpgradeId.FlySpeed, Is.EqualTo(2));
         Assert.That((int)WingUpgradeId.BoostRamp, Is.EqualTo(3));
         Assert.That((int)WingUpgradeId.Control, Is.EqualTo(4));
      }
   }
}
