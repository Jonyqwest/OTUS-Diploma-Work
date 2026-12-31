using System;
using System.Collections;
using Core.Character.Controllers;
using Services.CameraService;
using TwinWings.Data;
using UnityEngine;

namespace TwinWings.Race
{
   // Плавная постановка камеры на установочный кадр перед стартом. Стартует на Awake (для отладки и аддитивной подгрузки).
   // Работает через цель обзора контроллера (CameraSystem сам плавно ведёт за ней риг и не дерётся со скриптом).
   // Если контроллер уже ведёт Хару (игрок в управлении), скрипт НЕ перехватывает камеру — безопасно при аддитивной подгрузке.
   // Перед привязкой камеры к Харе вызвать StopAndRelease() — чтобы управление камерой перешло только одному владельцу.
   public sealed class GlobalCameraPrestartPlacer : MonoBehaviour
   {
      [Header("Данные стартового поля")]
      [SerializeField] private TrackDefinition _trackDefinition;

      [Header("Рамка кадра в локальных осях трассы (от центра решётки)")]
      public Vector3 cameraOffsetInTrackSpace = new Vector3(0f, 24f, -48f);
      public Vector3 lookAtOffsetInTrackSpace = new Vector3(0f, 3f, 2f);

      [Header("Плавность")]
      public float flyDurationSeconds = 2.2f;
      public bool playOnAwake = true;

      private Coroutine _routine;
      private TrackDefinition _activeDefinition;
      private TrackInstance _trackInstance;
      private Action _onFinished;

      public bool IsMoving { get; private set; }

      private void Awake()
      {
         if (playOnAwake)
            Play();
      }

      public void Play(TrackDefinition definitionOverride = null, Action onFinished = null)
      {
         StopAndRelease();

         _activeDefinition = definitionOverride != null
            ? definitionOverride
            : (_trackDefinition != null ? _trackDefinition : Resources.Load<TrackDefinition>("TrackDefinitions/paradise-tutorial-01"));
         _onFinished = onFinished;

         if (_activeDefinition == null)
         {
            Debug.LogWarning("[GlobalCameraPrestartPlacer] TrackDefinition не найден — установочный кадр пропущен.");
            return;
         }

         _trackInstance = TrackInstance.ResolveOrCreate(_activeDefinition, out bool _);
         if (_activeDefinition.coordinateSpace == TrackCoordinateSpace.StartLocal && _trackInstance == null)
            return;

         _routine = StartCoroutine(MoveRoutine());
      }

      public void StopAndRelease()
      {
         if (_routine != null)
         {
            StopCoroutine(_routine);
            _routine = null;
         }
         IsMoving = false;
      }

      private IEnumerator MoveRoutine()
      {
         // Даём Awake/Start контроллера и CameraFasade завершить AttachTo(rig.Arm) и инициализацию.
         yield return null;

         ControllerFacade controller = FindAnyObjectByType<ControllerFacade>();

         // Если игрок уже управляет Харой — камера занята игрой, не трогаем её.
         if (controller != null && !controller.IsObserverActive)
         {
            IsMoving = false;
            _onFinished?.Invoke();
            yield break;
         }

         var observer = controller != null
            ? controller.GetComponentInChildren<global::Core.Character.Observer.HoverObserverBody>()
            : null;
         GlobalCameraService globalCam = GlobalCameraService.Instance != null
            ? GlobalCameraService.Instance
            : FindAnyObjectByType<GlobalCameraService>();

         Vector3 localCenter = ComputeGridCenter(_activeDefinition);
         Quaternion localGridRotation = _activeDefinition.spawnSlots.Count > 0
            ? _activeDefinition.spawnSlots[0].rotation
            : Quaternion.identity;
         Vector3 center = _trackInstance != null
            ? _trackInstance.ToWorld(localCenter)
            : localCenter;
         Quaternion gridRot = _trackInstance != null
            ? _trackInstance.ToWorldRotation(localGridRotation)
            : localGridRotation;

         Vector3 targetPos = center + gridRot * cameraOffsetInTrackSpace;
         Vector3 lookAtPoint = center + gridRot * lookAtOffsetInTrackSpace;
         Vector3 dir = lookAtPoint - targetPos;
         Quaternion targetRot = dir.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(dir.normalized, Vector3.up)
            : gridRot;

         Transform observerTransform = observer != null ? observer.transform : null;
         bool useObserver = observerTransform != null;
         bool canMoveGlobalCam = !useObserver && globalCam != null && globalCam.transform.parent == null;

         if (!useObserver && !canMoveGlobalCam)
         {
            // Контроллер есть, но GlobalCameraService уже внутри рига и observer не найден — не вмешиваемся.
            Debug.LogWarning("[GlobalCameraPrestartPlacer] Не найден ни обзорный юнит, ни свободный GlobalCameraService — кадр оставлен как есть.");
            IsMoving = false;
            _onFinished?.Invoke();
            yield break;
         }

         Vector3 startPos = useObserver ? observerTransform.position : globalCam.transform.position;
         Quaternion startRot = useObserver ? observerTransform.rotation : globalCam.transform.rotation;
         float duration = Mathf.Max(0.05f, flyDurationSeconds);
         float elapsed = 0f;
         IsMoving = true;

         while (elapsed < duration)
         {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smooth = t * t * (3f - 2f * t); // smoothstep без рывка на старте и финише

            if (useObserver)
            {
               observerTransform.SetPositionAndRotation(
                  Vector3.Lerp(startPos, targetPos, smooth),
                  Quaternion.Slerp(startRot, targetRot, smooth));
            }
            else
            {
               globalCam.SetWorldTransform(
                  Vector3.Lerp(startPos, targetPos, smooth),
                  Quaternion.Slerp(startRot, targetRot, smooth));
            }
            yield return null;
         }

         IsMoving = false;
         _routine = null;
         _onFinished?.Invoke();
      }

      private static Vector3 ComputeGridCenter(TrackDefinition track)
      {
         Vector3 sum = Vector3.zero;
         int count = 0;
         int frontWidth = track.slotsPerRow > 0 ? track.slotsPerRow : 9;

         foreach (TrackSpawnSlot slot in track.spawnSlots)
         {
            if (count >= frontWidth)
               break;
            sum += slot.position;
            count++;
         }

         return count > 0 ? sum / count : Vector3.zero;
      }

      private void OnDestroy() => StopAndRelease();
   }
}
