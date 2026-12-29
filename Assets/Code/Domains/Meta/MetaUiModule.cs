using TwinWings.Core;
using TwinWings.Systems;

namespace TwinWings.Domains.Meta
{
   public sealed class MetaUiModule : IFeatureModule
   {
      public void Install(ModeFeature feature)
      {
         feature.AddSystem<MetaViewSystem>(FrameStage.Presentation);
      }
   }
}
