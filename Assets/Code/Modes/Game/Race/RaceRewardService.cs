using TwinWings.Contracts;
using TwinWings.Domains.Meta;

namespace TwinWings.Modes.Game.Race
{
   // Связывает награду заезда с общим кошельком и сервисом сохранения.
   // Представление и GameObject сюда не зависят — сценарий можно проверить обычными unit-тестами.
   public sealed class RaceRewardService
   {
      private readonly IMetaProgress _wallet;
      private readonly ISaveLoadService _saveLoad;

      public RaceRewardService(IMetaProgress wallet, ISaveLoadService saveLoad)
      {
         _wallet = wallet;
         _saveLoad = saveLoad;
      }

      public bool GrantAndSave(RaceFinishResult result)
      {
         if (result == null || result.RewardRings <= 0 || _wallet == null)
            return false;

         _wallet.Add(result.RewardRings);
         _saveLoad?.Save();
         return true;
      }
   }
}
