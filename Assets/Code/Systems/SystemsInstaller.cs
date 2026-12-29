using Zenject;

namespace TwinWings.Systems
{
   public sealed class SystemsInstaller : Installer<SystemsInstaller>
   {
      public override void InstallBindings()
      {
         Container.BindInterfacesAndSelfTo<SystemsWorldService>().AsSingle();
         Container.Bind<IFeatureFactory>().To<FeatureFactory>().AsSingle();
         Container.Bind<IFlowEvents>().To<FlowEvents>().AsSingle();
         Container.Bind<IWalletEvents>().To<WalletEvents>().AsSingle();
      }
   }
}
