using TwinWings.Systems;

namespace TwinWings.Domains.Meta
{
   public sealed class MetaViewSystem : ModeSystem
   {
      private readonly IMetaEvents _events;
      private readonly IMetaPresenter _presenter;
      private readonly IMetaProgress _wallet;

      public MetaViewSystem(IMetaEvents events, IMetaPresenter presenter, IMetaProgress wallet)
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
         foreach (MetaChangedFact fact in _events.Facts)
            _presenter.ShowBalance(fact.Balance);
      }
   }
}
