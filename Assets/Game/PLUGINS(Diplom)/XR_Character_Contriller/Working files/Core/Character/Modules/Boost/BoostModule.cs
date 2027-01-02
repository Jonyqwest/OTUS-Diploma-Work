using UnityEngine;

namespace Core.Character.Boost
{
   public sealed class BoostModule
   {
      private BallCharacterConfig _config;
      private float _energy;
      private float _regenDelayRemaining;
      private float _blend;

      public bool IsActive { get; private set; }
      public bool IsButtonHeld { get; private set; }
      public bool IsExhausted { get; private set; }
      public float CurrentEnergy => _energy;
      public float Blend => _blend;
      public float NormalizedEnergy => MaxEnergy > 0.0001f ? Mathf.Clamp01(_energy / MaxEnergy) : 0f;
      public float SpeedMultiplier => Mathf.Lerp(1f, Mathf.Max(1f, _config.boostMultiplier), _blend);
      public float AccelerationMultiplier => Mathf.Lerp(
         1f,
         Mathf.Max(1f, _config.boostAccelerationMultiplier),
         _blend);

      private float MaxEnergy => Mathf.Max(0.0001f, _config.boostMaxEnergy);

      public BoostModule(BallCharacterConfig config)
      {
         _config = config;
         // На старте (в том числе на стартовой решётке) энергии нет:
         // ускорение доступно только после накопления.
         _energy = 0f;
      }

      public void SetConfig(BallCharacterConfig config)
      {
         _config = config;
         _energy = Mathf.Clamp(_energy, 0f, MaxEnergy);
      }

      public void Tick(bool buttonHeld, bool allowed, float dt)
      {
         IsButtonHeld = buttonHeld;
         if (dt <= 0f)
            return;

         if (!buttonHeld)
            IsExhausted = false;

         if (_energy <= 0f)
         {
            _energy = 0f;
            IsExhausted = true;
         }

         float minimumStartEnergy = Mathf.Clamp(_config.boostMinActivationEnergy, 0f, MaxEnergy);
         bool hasEnergy = IsActive
            ? _energy > 0f
            : _energy >= minimumStartEnergy && !IsExhausted;

         IsActive = buttonHeld && allowed && hasEnergy;

         if (IsActive)
         {
            _energy = Mathf.Max(0f, _energy - Mathf.Max(0f, _config.boostEnergyPerSecond) * dt);
            _regenDelayRemaining = Mathf.Max(0f, _config.boostRegenDelay);

            if (_energy <= 0f)
            {
               IsActive = false;
               IsExhausted = true;
            }
         }
         else
         {
            _regenDelayRemaining = Mathf.Max(0f, _regenDelayRemaining - dt);
            if (_regenDelayRemaining <= 0f)
            {
               _energy = Mathf.Min(
                  MaxEnergy,
                  _energy + Mathf.Max(0f, _config.boostEnergyRegenPerSecond) * dt);
            }
         }

         float transitionDuration = Mathf.Max(0.01f, _config.boostTransitionDuration);
         _blend = Mathf.MoveTowards(_blend, IsActive ? 1f : 0f, dt / transitionDuration);
      }

      public void ResetTransient()
      {
         IsActive = false;
         IsButtonHeld = false;
         IsExhausted = false;
         _regenDelayRemaining = 0f;
         _blend = 0f;
         _energy = 0f;
      }
   }
}
