using TwinWings.Domains.Meta;
using TwinWings.Domains.Radiance;
using TwinWings.Domains.Track;
using Zenject;

namespace TwinWings.Domains
{
   public sealed class DomainsInstaller : Installer<DomainsInstaller>
   {
      public override void InstallBindings()
      {
         Container.BindInterfacesAndSelfTo<MetaProgressAggregate>().AsSingle();
         Container.Bind<IRadiance>().To<RadianceAggregate>().AsSingle();
         Container.Bind<ITrackRun>().To<TrackRunAggregate>().AsSingle();
         Container.Bind<IRingCompetition>().To<RingCompetition>().AsSingle();
         Container.Bind<IMetaInput>().To<MetaInput>().AsSingle();
         Container.BindInterfacesAndSelfTo<MetaPresenter>().AsSingle();
      }
   }
}
