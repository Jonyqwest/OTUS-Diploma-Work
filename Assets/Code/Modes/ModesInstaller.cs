using TwinWings.Modes.Boot;
using TwinWings.Modes.Game;
using TwinWings.Modes.Menu;
using Zenject;

namespace TwinWings.Modes
{
   public sealed class ModesInstaller : Installer<ModesInstaller>
   {
      public override void InstallBindings()
      {
         BindStates();

         Container.Bind<IMenuInput>().To<MenuInput>().AsSingle();
         Container.BindInterfacesAndSelfTo<MenuPresenter>().AsSingle();

         Container.Bind<IGameHudInput>().To<GameHudInput>().AsSingle();
         Container.BindInterfacesAndSelfTo<GameHudPresenter>().AsSingle();
      }

      private void BindStates()
      {
         Container.BindInterfacesAndSelfTo<BootstrapState>().AsSingle();
         Container.BindInterfacesAndSelfTo<MenuLoadState>().AsSingle();
         Container.BindInterfacesAndSelfTo<MenuLoopState>().AsSingle();
         Container.BindInterfacesAndSelfTo<GameLoadState>().AsSingle();
         Container.BindInterfacesAndSelfTo<GameLoopState>().AsSingle();
      }
   }
}
