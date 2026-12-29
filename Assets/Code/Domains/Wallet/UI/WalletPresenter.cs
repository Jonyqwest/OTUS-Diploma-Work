using System;
using TwinWings.Contracts;

namespace TwinWings.Domains.Wallet
{
   public interface IWalletPresenter : IUIPresenter
   {
      event Action<int> BalanceChanged;

      void Register();
      void OnAddClicked();
      void OnSpendClicked();
      void ShowBalance(int balance);
   }

   public sealed class WalletPresenter : IWalletPresenter
   {
      private readonly IWalletInput _input;
      private bool _hasBalance;
      private int _balance;

      public event Action<int> BalanceChanged;

      public WalletPresenter(IWalletInput input)
      {
         _input = input;
      }

      public void Register()
      {
         if (_hasBalance)
            BalanceChanged?.Invoke(_balance);
      }

      public void OnAddClicked() => _input.PushAdd();

      public void OnSpendClicked() => _input.PushSpend();

      public void ShowBalance(int balance)
      {
         _hasBalance = true;
         _balance = balance;
         BalanceChanged?.Invoke(balance);
      }
   }
}
