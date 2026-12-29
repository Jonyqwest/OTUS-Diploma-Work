using TwinWings.Core;
using TwinWings.Systems;

namespace TwinWings.Modes.Flow
{
   public sealed class FlowModule : IFeatureModule
   {
      public void Install(ModeFeature feature)
      {
         feature.AddSystem<ChangeStateSystem>(FrameStage.EndOfFrame);
         feature.AddSystem<CleanupEventsSystem>(FrameStage.Cleanup);
      }
   }
}
