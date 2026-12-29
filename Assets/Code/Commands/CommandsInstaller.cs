using TwinWings.Contracts;
using Zenject;

namespace TwinWings.Commands
{
   public sealed class CommandsInstaller : Installer<CommandsInstaller>
   {
      public override void InstallBindings()
      {
         Container.Bind<IChangeStateCommand>().To<ChangeStateCommand>().AsSingle();
      }
   }
}
