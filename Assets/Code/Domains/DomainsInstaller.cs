using TwinWings.Domains.Wallet;
using Zenject;

namespace TwinWings.Domains
{
   public sealed class DomainsInstaller : Installer<DomainsInstaller>
   {
      public override void InstallBindings()
      {
         Container.BindInterfacesAndSelfTo<WalletAggregate>().AsSingle();
         Container.Bind<IWalletInput>().To<WalletInput>().AsSingle();
         Container.BindInterfacesAndSelfTo<WalletPresenter>().AsSingle();
      }
   }
}
