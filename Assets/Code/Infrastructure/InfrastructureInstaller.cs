using TwinWings.Contracts;
using Zenject;

namespace TwinWings.Infrastructure
{
   public sealed class InfrastructureInstaller : Installer<InfrastructureInstaller>
   {
      public override void InstallBindings()
      {
         Container.Bind<ICurtainService>().To<CurtainService>().AsSingle();
         Container.Bind<ISceneLoader>().To<SceneLoader>().AsSingle();
         Container.Bind<IConfigService>().To<ConfigService>().AsSingle();
         Container.Bind<IProgressService>().To<ProgressService>().AsSingle();
         Container.Bind<ISaveFileStorage>().To<SaveFileStorage>().AsSingle();
         Container.Bind<ISaveLoadService>().To<SaveLoadService>().AsSingle();

         Container.Bind<IStateFactory>().To<StateFactory>().AsSingle();
         Container.BindInterfacesAndSelfTo<GameStateMachine>().AsSingle();
      }
   }
}
