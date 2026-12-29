using TwinWings.Contracts;
using TwinWings.Core;
using TwinWings.Systems;

namespace TwinWings.Commands
{
   public sealed class ChangeStateCommand : IChangeStateCommand
   {
      private readonly IFlowEvents _flow;

      public ChangeStateCommand(IFlowEvents flow)
      {
         _flow = flow;
      }

      public void Menu() => _flow.RequestState(GameStateId.Menu, null);

      public void Game() => _flow.RequestState(GameStateId.Game, null);
   }
}
