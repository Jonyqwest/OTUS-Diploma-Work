using Zenject;

namespace TwinWings.Systems
{
   public interface IFeatureFactory
   {
      TFeature Create<TFeature>() where TFeature : ModeFeature;
   }

   public sealed class FeatureFactory : IFeatureFactory
   {
      private readonly IInstantiator _instantiator;

      public FeatureFactory(IInstantiator instantiator)
      {
         _instantiator = instantiator;
      }

      public TFeature Create<TFeature>() where TFeature : ModeFeature =>
         _instantiator.Instantiate<TFeature>();
   }
}
