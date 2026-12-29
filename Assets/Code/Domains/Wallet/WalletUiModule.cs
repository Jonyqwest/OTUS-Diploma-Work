using TwinWings.Core;
using TwinWings.Systems;

namespace TwinWings.Domains.Wallet
{
   public sealed class WalletUiModule : IFeatureModule
   {
      public void Install(ModeFeature feature)
      {
         feature.AddSystem<WalletViewSystem>(FrameStage.Presentation);
      }
   }
}
