using TwinWings.Domains.Meta;
using TwinWings.Domains.Radiance;
using Zenject;

namespace TwinWings.Domains
{
   public sealed class DomainsInstaller : Installer<DomainsInstaller>
   {
      public override void InstallBindings()
      {
         Container.BindInterfacesAndSelfTo<MetaProgressAggregate>().AsSingle();
         Container.Bind<IRadiance>().To<RadianceAggregate>().AsSingle();
         Container.Bind<IMetaInput>().To<MetaInput>().AsSingle();
         Container.BindInterfacesAndSelfTo<MetaPresenter>().AsSingle();
      }
   }
}
