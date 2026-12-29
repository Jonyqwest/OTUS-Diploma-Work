using TwinWings.Contracts;

namespace TwinWings.Domains.Radiance
{
   public interface IRadiance
   {
      float Current { get; }
      float Max { get; }
      bool IsEmpty { get; }

      void ResetForMission();
      void Add(float amount);
      void Tick(float deltaTime);
   }

   public static class RadianceRules
   {
      public static float Clamp(float value, float max) => value < 0f ? 0f : (value > max ? max : value);

      public static float ApplyDecay(float current, float decayPerSecond, float deltaTime, float max)
      {
         if (deltaTime <= 0f || decayPerSecond <= 0f)
            return Clamp(current, max);

         return Clamp(current - decayPerSecond * deltaTime, max);
      }
   }

   // Домен ресурса «Сияние»: не знает слов «вознесение», «победа» или «режим».
   public sealed class RadianceAggregate : IRadiance
   {
      private readonly IConfigService _configs;

      public float Current { get; private set; }

      public float Max => _configs.Game.MaxRadiance;

      public bool IsEmpty => Current <= 0f;

      public RadianceAggregate(IConfigService configs)
      {
         _configs = configs;
         Current = Max;
      }

      public void ResetForMission() => Current = Max;

      public void Add(float amount)
      {
         if (amount <= 0f)
            return;

         Current = RadianceRules.Clamp(Current + amount, Max);
      }

      public void Tick(float deltaTime)
      {
         Current = RadianceRules.ApplyDecay(Current, _configs.Game.RadianceDecayPerSecond, deltaTime, Max);
      }
   }
}
