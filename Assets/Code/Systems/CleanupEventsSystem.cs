namespace TwinWings.Systems
{
   public sealed class CleanupEventsSystem : ModeSystem
   {
      private readonly ISystemsWorldService _world;

      public CleanupEventsSystem(ISystemsWorldService world)
      {
         _world = world;
      }

      public override void Run() => _world.ClearFrame();
   }
}
