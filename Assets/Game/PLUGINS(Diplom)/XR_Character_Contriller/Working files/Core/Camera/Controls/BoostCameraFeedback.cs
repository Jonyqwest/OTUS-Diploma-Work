using Core.Character.Controllers;
using UnityEngine;
using UnityCamera = UnityEngine.Camera;

namespace Core.Character.Boost
{
   public sealed class BoostCameraFeedback
   {
      private UnityCamera _camera;
      private float _baseFieldOfView;
      private float _fieldOfViewVelocity;

      public float GetDistanceMultiplier(
         BallCharacterController controller,
         bool effectAllowed)
      {
         if (!effectAllowed || controller == null || controller.Boost == null)
            return 1f;

         BallCharacterConfig config = controller.Runtime.characterConfig;
         return Mathf.Lerp(
            1f,
            Mathf.Clamp(config.boostCameraDistanceMultiplier, 0.1f, 1f),
            controller.Boost.Blend);
      }

      public void Tick(
         BallCharacterController controller,
         UnityCamera camera,
         bool effectAllowed,
         float dt)
      {
         if (camera == null)
         {
            if (_camera != null)
               _camera.fieldOfView = _baseFieldOfView;
            _camera = null;
            _fieldOfViewVelocity = 0f;
            return;
         }

         if (!ReferenceEquals(_camera, camera))
         {
            if (_camera != null)
               _camera.fieldOfView = _baseFieldOfView;
            _camera = camera;
            _baseFieldOfView = camera.fieldOfView;
            _fieldOfViewVelocity = 0f;
         }

         float targetFieldOfView = _baseFieldOfView;
         float smoothTime = 0.2f;

         if (effectAllowed && controller != null && controller.Boost != null)
         {
            BallCharacterConfig config = controller.Runtime.characterConfig;
            float fovMultiplier = Mathf.Max(1f, config.boostFovMultiplier);
            targetFieldOfView = _baseFieldOfView * Mathf.Lerp(
               1f,
               fovMultiplier,
               controller.Boost.Blend);
            smoothTime = Mathf.Max(0.01f, config.boostCameraSmoothTime);
         }

         camera.fieldOfView = Mathf.SmoothDamp(
            camera.fieldOfView,
            targetFieldOfView,
            ref _fieldOfViewVelocity,
            smoothTime,
            Mathf.Infinity,
            dt);
      }

      public void Reset()
      {
         if (_camera != null)
            _camera.fieldOfView = _baseFieldOfView;

         _camera = null;
         _fieldOfViewVelocity = 0f;
      }
   }
}
