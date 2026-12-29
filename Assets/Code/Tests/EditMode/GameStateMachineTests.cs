using System.Text.RegularExpressions;
using TwinWings.Contracts;
using TwinWings.Core;
using TwinWings.Infrastructure;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zenject;

namespace TwinWings.Tests
{
   public sealed class GameStateMachineTests
   {
      private sealed class FakeCurtain : ICurtainService
      {
         public bool IsShown { get; private set; }

         public void Show() => IsShown = true;
         public void Hide() => IsShown = false;
      }

      private sealed class MenuRoute : IState, IRouteState
      {
         public bool Entered;
         public bool Exited;

         public GameStateId Id => GameStateId.Menu;

         public void Enter() => Entered = true;
         public void Exit() => Exited = true;
      }

      private sealed class GameRoute : IPayloadedState<string>, IRouteState
      {
         public string Key;

         public GameStateId Id => GameStateId.Game;

         public void Enter(string payload) => Key = payload;
         public void Exit()
         {
         }
      }

      private DiContainer _container;
      private FakeCurtain _curtain;
      private GameStateMachine _machine;

      [SetUp]
      public void SetUp()
      {
         _container = new DiContainer();
         _container.BindInterfacesAndSelfTo<MenuRoute>().AsSingle();
         _container.BindInterfacesAndSelfTo<GameRoute>().AsSingle();
         _curtain = new FakeCurtain();
         _machine = new GameStateMachine(new StateFactory(_container), _curtain);
      }

      [Test]
      public void ScheduledRouteIsEnteredOnNextTick()
      {
         _machine.Schedule(GameStateId.Menu, null);
         Assert.That(_container.Resolve<MenuRoute>().Entered, Is.False);

         _machine.Tick();

         Assert.That(_container.Resolve<MenuRoute>().Entered, Is.True);
         Assert.That(_machine.CurrentRoute, Is.EqualTo(GameStateId.Menu));
      }

      [Test]
      public void PayloadReachesPayloadedRouteAndPreviousStateExits()
      {
         _machine.Schedule(GameStateId.Menu, null);
         _machine.Tick();

         _machine.Schedule(GameStateId.Game, "level-1");
         _machine.Tick();

         Assert.That(_container.Resolve<MenuRoute>().Exited, Is.True);
         Assert.That(_container.Resolve<GameRoute>().Key, Is.EqualTo("level-1"));
      }

      [Test]
      public void MissingRouteLogsErrorAndHidesCurtain()
      {
         _curtain.Show();
         _machine.Schedule(GameStateId.Boot, null);

         LogAssert.Expect(LogType.Error, new Regex("No route state for Boot"));
         _machine.Tick();

         Assert.That(_curtain.IsShown, Is.False);
      }
   }
}
