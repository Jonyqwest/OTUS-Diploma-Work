using TwinWings.Core;

namespace TwinWings.Contracts
{
   public interface IExitableState
   {
      void Exit();
   }

   public interface IState : IExitableState
   {
      void Enter();
   }

   public interface IPayloadedState<in TPayload> : IExitableState
   {
      void Enter(TPayload payload);
   }

   public interface IRouteState : IExitableState
   {
      GameStateId Id { get; }
   }

   public interface ITickableState
   {
      void Tick();
   }

   public interface IGameStateMachine
   {
      GameStateId CurrentRoute { get; }

      void Enter<TState>() where TState : class, IState;
      void Enter<TState, TPayload>(TPayload payload) where TState : class, IPayloadedState<TPayload>;
      void Schedule(GameStateId id, string key);
   }
}
