using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace TwinWings.Contracts
{
   // Режим владения вечной камерой. В каждый момент камерой управляет только один владелец.
   public enum CameraDirectorMode
   {
      Free = 0,        // Отцеплена от рига контроллера — летает по миру и играет шоты сама.
      RigAttached = 1, // Смонтирована на rig.Arm контроллера (режим обзора/полёта камеры рига).
      UnitFollow = 2,  // Смонтирована на риге и ведёт конкретный юнит (Хару в игре).
   }

   // Описание одного кинематографичного шота (перелёт + удержание кадра).
   [Serializable]
   public sealed class CameraShot
   {
      public string shotName = "Shot";
      public float moveDuration = 1.6f;
      public float holdDuration = 0.3f;
      public Vector3 positionOffset = new Vector3(0f, 18f, -32f);
      public Vector3 lookAtOffset = new Vector3(0f, 3f, 6f);
      public bool followAnchorDuringHold = true;
   }

   public static class CameraDirectorMath
   {
      public static float Smooth01(float t)
      {
         t = Mathf.Clamp01(t);
         return t * t * (3f - 2f * t);
      }

      public static Vector3 EvaluatePosition(Vector3 from, Vector3 to, float elapsed, float duration)
      {
         if (duration <= 0f)
            return to;
         return Vector3.Lerp(from, to, Smooth01(elapsed / duration));
      }

      public static Quaternion SafeLookRotation(Vector3 fromPosition, Vector3 lookAtPoint, Quaternion fallback)
      {
         Vector3 dir = lookAtPoint - fromPosition;
         return dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : fallback;
      }
   }

   // Инструмент управления вечной камерой: привязать к контроллеру/юниту, отвязать, поставить в позицию, запустить шоты.
   public interface ICameraDirector
   {
      CameraDirectorMode Mode { get; }
      bool IsMoving { get; }

      UniTask DetachToFreeAsync(CancellationToken cancellationToken = default);
      UniTask AttachToRigAsync(CancellationToken cancellationToken = default);

      // Передаёт юнит (компонент AvatarFacade / IControllable) в управление ControllerFacade и ЖДЁТ завершения перелёта камеры.
      UniTask FollowUnitAsync(Component unit, float flightDurationSeconds = 0.8f, CancellationToken cancellationToken = default);

      // Плавно ставит свободную камеру в заданную позицию/поворот (для шотов автоматически отцепляет её от рига).
      UniTask MoveToAsync(Vector3 worldPosition, Quaternion worldRotation, float durationSeconds, CancellationToken cancellationToken = default);

      UniTask PlayShotAsync(CameraShot shot, Transform anchor = null, CancellationToken cancellationToken = default);
      UniTask PlayShotsAsync(IReadOnlyList<CameraShot> shots, Transform anchor = null, CancellationToken cancellationToken = default);
      void StopAllMotions();
   }
}
