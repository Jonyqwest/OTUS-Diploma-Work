using System.Collections.Generic;
using TwinWings.Core;

namespace TwinWings.Systems
{
   public interface IFlowEvents
   {
      void RequestState(GameStateId id, string key);
      bool TryConsumeRequest(out GameStateId id, out string key);
   }

   public interface IWalletEvents
   {
      void Changed(int balance, int delta);
      IReadOnlyList<WalletChangedFact> Facts { get; }
   }
}
