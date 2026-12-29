using Core.Character.Controllers;
using UnityEngine;

namespace Core.Character.Boost
{
   public sealed class BoostFeedback : MonoBehaviour
   {
      private BallCharacterController _controller;
      private AudioSource _startSound;
      private AudioSource _stopSound;
      private bool _wasBoosting;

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
         if (_controller == null)
            return;

         bool boosting = _controller.IsBoosting;
         if (boosting && !_wasBoosting && _startSound != null && _startSound.clip != null)
            _startSound.Play();
         else if (!boosting && _wasBoosting && _stopSound != null && _stopSound.clip != null)
            _stopSound.Play();

         _wasBoosting = boosting;
      }
   }
}
