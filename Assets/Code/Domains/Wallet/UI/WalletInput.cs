using TwinWings.Core;

namespace TwinWings.Domains.Wallet
{
   public interface IWalletInput
   {
      void PushAdd();
      void PushSpend();
      bool TryConsumeAdd();
      bool TryConsumeSpend();
      void Clear();
   }

   public sealed class WalletInput : IWalletInput
   {
      private readonly InputChannel<Signal> _add = new();
      private readonly InputChannel<Signal> _spend = new();

      public void PushAdd() => _add.Publish(default);
      public void PushSpend() => _spend.Publish(default);
      public bool TryConsumeAdd() => _add.TryConsume(out _);
      public bool TryConsumeSpend() => _spend.TryConsume(out _);

      public void Clear()
      {
         _add.Clear();
         _spend.Clear();
      }
   }
}
