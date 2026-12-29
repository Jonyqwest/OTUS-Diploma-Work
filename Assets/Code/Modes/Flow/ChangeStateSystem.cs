using TwinWings.Contracts;
using TwinWings.Core;
using TwinWings.Systems;

namespace TwinWings.Modes.Flow
{
   public sealed class ChangeStateSystem : ModeSystem
   {
      private readonly IFlowEvents _flow;
      private readonly IGameStateMachine _states;
      private readonly ICurtainService _curtain;

      public ChangeStateSystem(IFlowEvents flow, IGameStateMachine states, ICurtainService curtain)
      {
         _flow = flow;
         _states = states;
         _curtain = curtain;
      }

      public override void Run()
      {
         if (!_flow.TryConsumeRequest(out GameStateId id, out string key))
            return;

         // Переход запланирован на следующий кадр: штора успеет отрисоваться,
         // а фича текущего режима не будет уничтожена посреди собственного прохода систем.
         _curtain.Show();
         _states.Schedule(id, key);
      }
   }
}
