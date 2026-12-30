namespace TwinWings.Domains.Ghost
{
   // Единое правило месево для живого игрока и фантомов: атакует только активный подкат,
   // а встречный подкат полностью гасит сбивание — оба участника остаются на ногах.
   public static class SlideMeleeRules
   {
      public static bool CanHit(bool attackerSliding, bool victimSliding) => attackerSliding && !victimSliding;
   }
}
