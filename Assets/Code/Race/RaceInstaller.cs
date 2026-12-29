using Zenject;

namespace TwinWings.Race
{
   public sealed class RaceInstaller : Installer<RaceInstaller>
   {
      public override void InstallBindings()
      {
         Container.Bind<IRaceTrackInput>().To<RaceTrackInput>().AsSingle();
      }
   }
}
