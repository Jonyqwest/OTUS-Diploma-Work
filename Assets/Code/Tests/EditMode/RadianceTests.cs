using NUnit.Framework;
using TwinWings.Domains.Radiance;

namespace TwinWings.Tests
{
   public sealed class RadianceTests
   {
      [Test]
      public void DecayStopsAtZeroAndNeverGoesNegative()
      {
         float value = RadianceRules.ApplyDecay(current: 5f, decayPerSecond: 2f, deltaTime: 10f, max: 100f);
         Assert.That(value, Is.EqualTo(0f));
      }

      [Test]
      public void AddIsClampedToMaxAndNegativeAddIgnored()
      {
         Assert.That(RadianceRules.Clamp(95f + 20f, 100f), Is.EqualTo(100f));
         Assert.That(RadianceRules.Clamp(50f - 60f, 100f), Is.EqualTo(0f));
      }
   }
}
