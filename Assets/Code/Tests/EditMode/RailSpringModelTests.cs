using NUnit.Framework;
using TwinWings.Domains.Ghost;
using UnityEngine;

namespace TwinWings.Tests
{
   public sealed class RailSpringModelTests
   {
      [Test]
      public void WithoutPushOffsetStaysZero()
      {
         var spring = new RailSpringModel(10f, 5.2f, 10f);
         for (int i = 0; i < 50; i++)
            spring.Tick(0.02f);

         Assert.That(spring.Offset.magnitude, Is.EqualTo(0f).Within(0.0001f));
      }

      [Test]
      public void StrongerPushGivesLargerDeviationAndBothReturnToRail()
      {
         var soft = new RailSpringModel(10f, 5.2f, 10f);
         var hard = new RailSpringModel(10f, 5.2f, 10f);
         soft.ApplyPush(new Vector3(8f, 0f, 0f));
         hard.ApplyPush(new Vector3(20f, 0f, 0f));

         float peakSoft = 0f;
         float peakHard = 0f;
         for (int i = 0; i < 200; i++)
         {
            soft.Tick(0.02f);
            hard.Tick(0.02f);
            peakSoft = Mathf.Max(peakSoft, soft.Offset.magnitude);
            peakHard = Mathf.Max(peakHard, hard.Offset.magnitude);
         }

         Assert.That(peakHard, Is.GreaterThan(peakSoft), "Чем сильнее толчок, тем больше максимальное отклонение");
         Assert.That(soft.Offset.magnitude, Is.LessThan(0.2f), "Фантом вернулся на рельс");
         Assert.That(hard.Offset.magnitude, Is.LessThan(0.2f), "Сильно сдвинутый фантом тоже вернулся на рельс");
      }

      [Test]
      public void ExtremePushIsBoundedByMaxOffsetLeash()
      {
         var spring = new RailSpringModel(10f, 5.2f, 10f);
         spring.ApplyPush(new Vector3(1000f, 0f, 0f));

         float maxSeen = 0f;
         for (int i = 0; i < 300; i++)
         {
            spring.Tick(0.02f);
            maxSeen = Mathf.Max(maxSeen, spring.Offset.magnitude);
         }

         Assert.That(maxSeen, Is.LessThanOrEqualTo(10.001f), "Поводок не даёт отбросить фантом дальше maxOffset");
         Assert.That(spring.Offset.magnitude, Is.LessThan(0.2f));
      }
   }
}
