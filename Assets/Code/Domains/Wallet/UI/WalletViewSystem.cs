using TwinWings.Systems;

namespace TwinWings.Domains.Wallet
{
   public sealed class WalletViewSystem : ModeSystem
   {
      private readonly IWalletEvents _events;
      private readonly IWalletPresenter _presenter;
      private readonly IWallet _wallet;

      public WalletViewSystem(IWalletEvents events, IWalletPresenter presenter, IWallet wallet)
      {
         _events = events;
         _presenter = presenter;
         _wallet = wallet;
      }

      public override void Init()
      {
         // Показ при входе в режим берёт текущее состояние, а не ждёт первый факт.
         _presenter.ShowBalance(_wallet.Balance);
      }

      public override void Run()
      {
         foreach (WalletChangedFact fact in _events.Facts)
            _presenter.ShowBalance(fact.Balance);
      }
   }
}
