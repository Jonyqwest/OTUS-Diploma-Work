using UnityEngine;

namespace TwinWings.Domains.Ghost
{
   public enum SlideMeleeResult
   {
      None = 0,
      AttackerWins = 1,
      VictimWins = 2,
   }

   // Единое правило месево: обычный бегун подкатом сбивается всегда; при двух подкатах сравниваем
   // горизонтальную скорость. Ничью разрешает вызывающий: Хара побеждает против призрака, удалённые
   // игроки (и пары фантомов) получают случайный результат.
   public static class SlideMeleeRules
   {
      public const float SpeedTieTolerance = 0.05f;

      public static SlideMeleeResult Resolve(bool attackerSliding, float attackerSpeed,
         bool victimSliding, float victimSpeed, bool attackerWinsTie)
      {
         if (!attackerSliding)
            return SlideMeleeResult.None;
         if (!victimSliding)
            return SlideMeleeResult.AttackerWins;
         if (attackerSpeed > victimSpeed + SpeedTieTolerance)
            return SlideMeleeResult.AttackerWins;
         if (victimSpeed > attackerSpeed + SpeedTieTolerance)
            return SlideMeleeResult.VictimWins;

         return attackerWinsTie ? SlideMeleeResult.AttackerWins : SlideMeleeResult.VictimWins;
      }

      public static float PlanarSpeed(Vector3 velocity) => new Vector3(velocity.x, 0f, velocity.z).magnitude;
   }
}
