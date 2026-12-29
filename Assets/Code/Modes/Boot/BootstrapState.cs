using TwinWings.Contracts;
using TwinWings.Modes.Menu;
using Cysharp.Threading.Tasks;

namespace TwinWings.Modes.Boot
{
   public sealed class BootstrapState : IState
   {
      private readonly IGameStateMachine _states;
      private readonly ICurtainService _curtain;
      private readonly IConfigService _configs;
      private readonly ISaveLoadService _saveLoad;

      public BootstrapState(IGameStateMachine states, ICurtainService curtain, IConfigService configs, ISaveLoadService saveLoad)
      {
         _states = states;
         _curtain = curtain;
         _configs = configs;
         _saveLoad = saveLoad;
      }

      public void Enter()
      {
         _curtain.Show();
         BootAsync().Forget();
      }

      public void Exit()
      {
      }

      private async UniTaskVoid BootAsync()
      {
         await UniTask.NextFrame();

         _configs.Load();
         _saveLoad.Load();

         _states.Enter<MenuLoadState>();
      }
   }
}
