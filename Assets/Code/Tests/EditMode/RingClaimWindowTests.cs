using NUnit.Framework;
using TwinWings.Domains.Track;

namespace TwinWings.Tests
{
   public sealed class RingClaimWindowTests
   {
      [Test]
      public void GhostTouchesFirstPlayerSnatchesInsideWindowThirdMissesAfterItCloses()
      {
         var window = new RingClaimWindow(0.24f);

         // t=0.00: фантом коснулся кольца — вспышка и начало схлопывания.
         Assert.That(window.TryClaim(racerId: 2, nowSeconds: 0.0f), Is.True);
         // Повторное касание того же фантома очко не даёт.
         Assert.That(window.TryClaim(racerId: 2, nowSeconds: 0.05f), Is.False);

         // t=0.15: Хара успела внутри окна, пока кольцо ещё сжимается — получила своё кольцо.
         Assert.That(window.IsOpenAt(0.15f), Is.True);
         Assert.That(window.TryClaim(racerId: 0, nowSeconds: 0.15f), Is.True);

         // t=0.30: окно закрылось, кольцо скрылось — другой фантом опоздал.
         Assert.That(window.IsOpenAt(0.30f), Is.False);
         Assert.That(window.TryClaim(racerId: 3, nowSeconds: 0.30f), Is.False);

         // После рестарта трассы кольцо снова доступно.
         window.Reset();
         Assert.That(window.TryClaim(racerId: 3, nowSeconds: 1.0f), Is.True);
      }
   }
}
