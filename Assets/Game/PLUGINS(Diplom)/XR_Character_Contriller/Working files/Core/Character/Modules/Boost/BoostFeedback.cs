using Core.Character.Controllers;
using UnityEngine;

namespace Core.Character.Boost
{
   public sealed class BoostFeedback : MonoBehaviour
   {
      private BallCharacterController _controller;
      private AudioSource _startSound;
      private AudioSource _stopSound;
      private bool _soundSessionActive;

      public void Init(BallCharacterController controller)
      {
         _controller = controller;
         float volume = Mathf.Clamp01(controller.Runtime.characterConfig.boostSoundVolume);
         _startSound = CreateSound("Boost/fast_1", volume);
         _stopSound = CreateSound("Boost/stopFast", volume * 0.845f);

         GameObject indicatorObject = new GameObject("Boost Energy", typeof(RectTransform));
         indicatorObject.transform.SetParent(transform, false);
         BoostIndicator indicator = indicatorObject.AddComponent<BoostIndicator>();
         indicator.Init(controller);
      }

      private AudioSource CreateSound(string resourcePath, float volume)
      {
         AudioSource source = gameObject.AddComponent<AudioSource>();
         source.clip = Resources.Load<AudioClip>(resourcePath);
         source.playOnAwake = false;
         source.loop = false;
         source.spatialBlend = 0f;
         source.volume = volume;
         return source;
      }

      private void Update()
      {
         if (_controller == null || _controller.Boost == null)
            return;

         if (!_soundSessionActive)
         {
            // Сессия начинается только с настоящего земного старта Boost.
            if (!_controller.IsBoosting)
               return;

            _soundSessionActive = true;
            if (_startSound != null && _startSound.clip != null)
               _startSound.Play();
            return;
         }

         // Подскок на кочке отключает только физический земной Boost: кнопка всё ещё
         // зажата, поэтому звуковую сессию не закрываем и на повторной земле старт
         // не повторяем. Завершение — отпускание, полёт или полный расход энергии.
         bool shouldEnd = !_controller.Boost.IsButtonHeld ||
                          _controller.IsFlying ||
                          _controller.Boost.IsExhausted;
         if (!shouldEnd)
            return;

         _soundSessionActive = false;
         if (_stopSound != null && _stopSound.clip != null)
            _stopSound.Play();
      }
   }
}
