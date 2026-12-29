using TwinWings.Contracts;
using TwinWings.Core;
using UnityEngine;
using Zenject;

namespace TwinWings.Infrastructure
{
   public sealed class GameStateMachine : IGameStateMachine, ITickable
   {
      private readonly IStateFactory _states;
      private readonly ICurtainService _curtain;
      private IExitableState _active;
      private bool _hasScheduled;
      private GameStateId _scheduledId;
      private string _scheduledKey;

      public GameStateId CurrentRoute { get; private set; } = GameStateId.None;

      public GameStateMachine(IStateFactory states, ICurtainService curtain)
      {
         _states = states;
         _curtain = curtain;
      }

      public void Enter<TState>() where TState : class, IState
      {
         TState state = Switch(_states.Get<TState>());
         state.Enter();
      }

      public void Enter<TState, TPayload>(TPayload payload) where TState : class, IPayloadedState<TPayload>
      {
         TState state = Switch(_states.Get<TState>());
         state.Enter(payload);
      }

      public void Schedule(GameStateId id, string key)
      {
         _hasScheduled = true;
         _scheduledId = id;
         _scheduledKey = key;
      }

      public void Tick()
      {
         if (_hasScheduled)
         {
            _hasScheduled = false;
            EnterRoute(_scheduledId, _scheduledKey);
            return;
         }

         if (_active is ITickableState tickable)
            tickable.Tick();
      }

      private void EnterRoute(GameStateId id, string key)
      {
         IRouteState route = _states.Route(id);
         if (route == null)
         {
            Debug.LogError($"[States] No route state for {id}. Bind an IRouteState with this id in the modes installer.");
            _curtain.Hide();
            return;
         }

         Switch(route);
         switch (route)
         {
            case IPayloadedState<string> payloaded:
               payloaded.Enter(key);
               break;
            case IState state:
               state.Enter();
               break;
            default:
               Debug.LogError($"[States] Route {id} ({route.GetType().Name}) is neither IState nor IPayloadedState<string>.");
               break;
         }
      }

      private TState Switch<TState>(TState next) where TState : class, IExitableState
      {
         _active?.Exit();
         _active = next;
         if (next is IRouteState route)
            CurrentRoute = route.Id;

         return next;
      }
   }
}
