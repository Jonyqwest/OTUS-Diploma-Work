using TwinWings.Contracts;
using TwinWings.Core;
using TwinWings.Data;
using TwinWings.Systems;

namespace TwinWings.Domains.Meta
{
   public interface IMetaProgress
   {
      int Balance { get; }
      int CompletedMissions { get; }

      void Add(int amount);
      bool TrySpend(int amount);
      int GetLevel(WingUpgradeId id);
      int GetPrice(WingUpgradeId id);
      bool TryBuyUpgrade(WingUpgradeId id);
      void RegisterMissionCompleted();
      WingTuningData BuildTuning(WingTuningData baseTuning);
   }

   public static class MetaRules
   {
      public static bool CanAdd(int amount) => amount > 0;

      public static bool CanSpend(int balance, int amount) => amount > 0 && amount <= balance;

      public static int GetPrice(int basePrice, int currentLevel) => basePrice * (currentLevel + 1);

      public static bool CanBuy(int balance, int currentLevel, int maxLevel, int price) =>
         currentLevel < maxLevel && CanSpend(balance, price);

      public static WingTuningData BuildTuning(WingTuningData baseTuning, UpgradeLevels levels, GameConfig config)
      {
         return new WingTuningData
         {
            MaxRunSpeed = baseTuning.MaxRunSpeed * (1f + config.RunSpeedBonusPerLevel * levels.RunSpeed),
            MaxFlySpeed = baseTuning.MaxFlySpeed * (1f + config.FlySpeedBonusPerLevel * levels.FlySpeed),
            // Время разгона должно снижаться с уровнем: делим на множитель.
            FlightTimeToMaxSpeed = baseTuning.FlightTimeToMaxSpeed / (1f + config.RampBonusPerLevel * levels.Ramp),
            SteeringSpeed = baseTuning.SteeringSpeed * (1f + config.ControlBonusPerLevel * levels.Control),
         };
      }
   }

   public sealed class MetaProgressAggregate : IMetaProgress, ISaveParticipant
   {
      private readonly IMetaEvents _events;
      private readonly IConfigService _configs;
      private int _runSpeedLevel;
      private int _flySpeedLevel;
      private int _rampLevel;
      private int _controlLevel;
      private int _completedMissions;

      public int Balance { get; private set; }

      public int CompletedMissions => _completedMissions;

      public MetaProgressAggregate(IMetaEvents events, IConfigService configs)
      {
         _events = events;
         _configs = configs;
      }

      public void Add(int amount)
      {
         if (!MetaRules.CanAdd(amount))
            return;

         Balance += amount;
         _events.Changed(Balance, amount);
      }

      public bool TrySpend(int amount)
      {
         if (!MetaRules.CanSpend(Balance, amount))
            return false;

         Balance -= amount;
         _events.Changed(Balance, -amount);
         return true;
      }

      public int GetLevel(WingUpgradeId id)
      {
         switch (id)
         {
            case WingUpgradeId.RunSpeed: return _runSpeedLevel;
            case WingUpgradeId.FlySpeed: return _flySpeedLevel;
            case WingUpgradeId.BoostRamp: return _rampLevel;
            case WingUpgradeId.Control: return _controlLevel;
            default: return 0;
         }
      }

      public int GetPrice(WingUpgradeId id) => MetaRules.GetPrice(_configs.Game.UpgradeBasePrice, GetLevel(id));

      public bool TryBuyUpgrade(WingUpgradeId id)
      {
         if (id == WingUpgradeId.None)
            return false;

         int level = GetLevel(id);
         int price = GetPrice(id);
         if (!MetaRules.CanBuy(Balance, level, _configs.Game.UpgradeMaxLevel, price))
            return false;

         Balance -= price;
         switch (id)
         {
            case WingUpgradeId.RunSpeed: _runSpeedLevel++; break;
            case WingUpgradeId.FlySpeed: _flySpeedLevel++; break;
            case WingUpgradeId.BoostRamp: _rampLevel++; break;
            case WingUpgradeId.Control: _controlLevel++; break;
         }

         _events.Changed(Balance, -price);
         return true;
      }

      public void RegisterMissionCompleted() => _completedMissions++;

      public WingTuningData BuildTuning(WingTuningData baseTuning)
      {
         var levels = new UpgradeLevels
         {
            RunSpeed = _runSpeedLevel,
            FlySpeed = _flySpeedLevel,
            Ramp = _rampLevel,
            Control = _controlLevel,
         };
         return MetaRules.BuildTuning(baseTuning, levels, _configs.Game);
      }

      public void LoadProgress(GameProgress progress)
      {
         progress.MetaProgress ??= new MetaProgressData { Balance = _configs.Game.StartBalance };
         MetaProgressData data = progress.MetaProgress;
         Balance = data.Balance;
         _runSpeedLevel = data.RunSpeedLevel;
         _flySpeedLevel = data.FlySpeedLevel;
         _rampLevel = data.RampLevel;
         _controlLevel = data.ControlLevel;
         _completedMissions = data.CompletedMissions;
      }

      public void UpdateProgress(GameProgress progress)
      {
         progress.MetaProgress ??= new MetaProgressData();
         progress.MetaProgress.Balance = Balance;
         progress.MetaProgress.RunSpeedLevel = _runSpeedLevel;
         progress.MetaProgress.FlySpeedLevel = _flySpeedLevel;
         progress.MetaProgress.RampLevel = _rampLevel;
         progress.MetaProgress.ControlLevel = _controlLevel;
         progress.MetaProgress.CompletedMissions = _completedMissions;
      }
   }
}
