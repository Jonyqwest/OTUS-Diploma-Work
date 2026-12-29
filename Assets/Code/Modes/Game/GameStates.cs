using TwinWings.Contracts;
using TwinWings.Core;
using TwinWings.Domains.Wallet;
using TwinWings.Systems;
using Cysharp.Threading.Tasks;

namespace TwinWings.Modes.Game
{
   public sealed class GameLoadState : IState, IRouteState
   {
      private readonly IGameStateMachine _states;
      private readonly ISceneLoader _scenes;
      private readonly ICurtainService _curtain;

      public GameStateId Id => GameStateId.Game;

      public GameLoadState(IGameStateMachine states, ISceneLoader scenes, ICurtainService curtain)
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
         await _scenes.LoadAsync(SceneName.Game);
         _states.Enter<GameLoopState>();
      }
   }

   public sealed class GameLoopState : IState, ITickableState
   {
      private readonly IFeatureFactory _features;
      private readonly ICurtainService _curtain;
      private readonly ISaveLoadService _saveLoad;
      private readonly IWalletInput _walletInput;
      private readonly IGameHudInput _hudInput;
      private GameFeature _feature;

      public GameLoopState(IFeatureFactory features, ICurtainService curtain, ISaveLoadService saveLoad,
         IWalletInput walletInput, IGameHudInput hudInput)
      {
         _features = features;
         _curtain = curtain;
         _saveLoad = saveLoad;
         _walletInput = walletInput;
         _hudInput = hudInput;
      }

      public void Enter()
      {
         _feature = _features.Create<GameFeature>();
         _feature.Init();
         _curtain.Hide();
      }

      public void Tick() => _feature.Tick();

      public void Exit()
      {
         _saveLoad.Save();
         _feature.Destroy();
         _feature = null;
         _walletInput.Clear();
         _hudInput.Clear();
      }
   }
}
