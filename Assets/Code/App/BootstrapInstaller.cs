using TwinWings.Commands;
using TwinWings.Contracts;
using TwinWings.Domains;
using TwinWings.Systems;
using TwinWings.Infrastructure;
using TwinWings.Modes;
using TwinWings.Race;
using TwinWings.Modes.Boot;
using Zenject;

namespace TwinWings.App
{
   public sealed class BootstrapInstaller : MonoInstaller, IInitializable
   {
      public override void InstallBindings()
      {
         InfrastructureInstaller.Install(Container);
         SystemsInstaller.Install(Container);
         DomainsInstaller.Install(Container);
         CommandsInstaller.Install(Container);
         RaceInstaller.Install(Container);
         ModesInstaller.Install(Container);

         Container.BindInterfacesTo<BootstrapInstaller>().FromInstance(this).AsSingle();
      }

      public void Initialize()
      {
         Container.Resolve<IGameStateMachine>().Enter<BootstrapState>();
      }
   }
}
