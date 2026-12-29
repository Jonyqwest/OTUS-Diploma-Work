using TwinWings.Contracts;
using TwinWings.Core;
using TwinWings.Systems;
using Cysharp.Threading.Tasks;

namespace TwinWings.Modes.Menu
{
   public sealed class MenuLoadState : IState, IRouteState
   {
      private readonly IGameStateMachine _states;
      private readonly ISceneLoader _scenes;
      private readonly ICurtainService _curtain;

      public GameStateId Id => GameStateId.Menu;

      public MenuLoadState(IGameStateMachine states, ISceneLoader scenes, ICurtainService curtain)
      {
         _states = states;
         _scenes = scenes;
         _curtain = curtain;
      }

      public void Enter()
      {
         _curtain.Show();
         LoadAsync().Forget();
      }

      public void Exit()
      {
      }

      private async UniTaskVoid LoadAsync()
      {
         await UniTask.NextFrame();
         await _scenes.LoadAsync(SceneName.Menu);
         _states.Enter<MenuLoopState>();
      }
   }

   public sealed class MenuLoopState : IState, ITickableState
   {
      private readonly IFeatureFactory _features;
      private readonly ICurtainService _curtain;
      private readonly IMenuInput _input;
      private MenuFeature _feature;

      public MenuLoopState(IFeatureFactory features, ICurtainService curtain, IMenuInput input)
      {
         _features = features;
         _curtain = curtain;
         _input = input;
      }

      public void Enter()
      {
         _feature = _features.Create<MenuFeature>();
         _feature.Init();
         _curtain.Hide();
      }

      public void Tick() => _feature.Tick();

      public void Exit()
      {
         _feature.Destroy();
         _feature = null;
         _input.Clear();
      }
   }
}
