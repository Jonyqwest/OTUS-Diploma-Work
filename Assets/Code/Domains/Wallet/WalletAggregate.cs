using TwinWings.Contracts;
using TwinWings.Data;
using TwinWings.Systems;

namespace TwinWings.Domains.Wallet
{
   public interface IWallet
   {
      int Balance { get; }

      void Add(int amount);
      bool TrySpend(int amount);
   }

   public static class WalletRules
   {
      public static bool CanAdd(int amount) => amount > 0;

      public static bool CanSpend(int balance, int amount) => amount > 0 && amount <= balance;
   }

   public sealed class WalletAggregate : IWallet, ISaveParticipant
   {
      private readonly IWalletEvents _events;
      private readonly IConfigService _configs;

      public int Balance { get; private set; }

      public WalletAggregate(IWalletEvents events, IConfigService configs)
      {
         _events = events;
         _configs = configs;
      }

      public void Add(int amount)
      {
         if (!WalletRules.CanAdd(amount))
            return;

         Balance += amount;
         _events.Changed(Balance, amount);
      }

      public bool TrySpend(int amount)
      {
         if (!WalletRules.CanSpend(Balance, amount))
            return false;

         Balance -= amount;
         _events.Changed(Balance, -amount);
         return true;
      }

      public void LoadProgress(GameProgress progress)
      {
         progress.Wallet ??= new WalletData { Balance = _configs.Game.StartBalance };
         Balance = progress.Wallet.Balance;
      }

      public void UpdateProgress(GameProgress progress)
      {
         progress.Wallet ??= new WalletData();
         progress.Wallet.Balance = Balance;
      }
   }
}
