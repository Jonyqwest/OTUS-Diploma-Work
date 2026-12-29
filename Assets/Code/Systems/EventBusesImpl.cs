using System.Collections.Generic;
using TwinWings.Core;

namespace TwinWings.Systems
{
   // Запрос смены состояния живёт, пока его не обработает ChangeStateSystem (этап EndOfFrame).
   public sealed class FlowEvents : IFlowEvents, IFrameClearable
   {
      private bool _hasRequest;
      private GameStateId _id;
      private string _key;

      public FlowEvents(ISystemsWorldService world)
      {
         world.Register(this);
      }

      public void RequestState(GameStateId id, string key)
      {
         _hasRequest = true;
         _id = id;
         _key = key;
      }

      public bool TryConsumeRequest(out GameStateId id, out string key)
      {
         id = _id;
         key = _key;
         if (!_hasRequest)
            return false;

         _hasRequest = false;
         return true;
      }

      public void ClearFrame()
      {
      }

      public void ClearAll()
      {
         _hasRequest = false;
         _id = GameStateId.None;
         _key = null;
      }
   }

   // Факты домена читаются на более поздних этапах кадра и стираются на Cleanup.
   public sealed class WalletEvents : IWalletEvents, IFrameClearable
   {
      private readonly List<WalletChangedFact> _facts = new();

      public IReadOnlyList<WalletChangedFact> Facts => _facts;

      public WalletEvents(ISystemsWorldService world)
      {
         world.Register(this);
      }

      public void Changed(int balance, int delta)
      {
         _facts.Add(new WalletChangedFact(balance, delta));
      }

      public void ClearFrame() => _facts.Clear();

      public void ClearAll() => _facts.Clear();
   }
}
