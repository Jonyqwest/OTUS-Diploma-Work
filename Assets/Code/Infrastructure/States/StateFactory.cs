using System.Collections.Generic;
using TwinWings.Contracts;
using TwinWings.Core;
using UnityEngine;
using Zenject;

namespace TwinWings.Infrastructure
{
   public interface IStateFactory
   {
      TState Get<TState>() where TState : class, IExitableState;
      IRouteState Route(GameStateId id);
   }

   public sealed class StateFactory : IStateFactory
   {
      private readonly DiContainer _container;
      private Dictionary<GameStateId, IRouteState> _routes;

      public StateFactory(DiContainer container)
      {
         _container = container;
      }

      public TState Get<TState>() where TState : class, IExitableState =>
         _container.Resolve<TState>();

      public IRouteState Route(GameStateId id)
      {
         _routes ??= CollectRoutes();
         return _routes.TryGetValue(id, out IRouteState route) ? route : null;
      }

      private Dictionary<GameStateId, IRouteState> CollectRoutes()
      {
         var routes = new Dictionary<GameStateId, IRouteState>();
         foreach (IRouteState route in _container.ResolveAll<IRouteState>())
         {
            if (route.Id == GameStateId.None)
            {
               Debug.LogError($"[States] {route.GetType().Name} has route id None.");
               continue;
            }

            if (!routes.TryAdd(route.Id, route))
               Debug.LogError($"[States] Route {route.Id} is bound twice: {routes[route.Id].GetType().Name} and {route.GetType().Name}.");
         }

         return routes;
      }
   }
}
