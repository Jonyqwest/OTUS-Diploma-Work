using System;
using System.Collections.Generic;
using System.Threading;
using Core.Character.Capsule;
using Core.Character.Controllers;
using Cysharp.Threading.Tasks;
using Services.CameraService;
using TwinWings.Contracts;
using UnityEngine;

namespace TwinWings.Bridges
{
   // Реализация ICameraDirector поверх GlobalCameraService, CameraFasade и ControllerFacade.
   // Свободные шоты выполняются на отцепленной от rig.Arm глобальной камере — CameraSystem её не перезаписывает.
   // Обратная привязка к юниту идёт штатно через ControllerFacade.BindUnit + CameraFasade.SwitchUnitTarget.
   public sealed class CameraDirector : ICameraDirector
   {
      private CancellationTokenSource _motionCts;
      private CancellationTokenSource _linkedCts;
      private ControllerFacade _controller;
      private CameraFasade _cameraFasade;

      private bool _childLocalSaved;
      private Vector3 _childLocalPos;
      private Quaternion _childLocalRot = Quaternion.identity;

      public CameraDirectorMode Mode { get; private set; } = CameraDirectorMode.RigAttached;
      public bool IsMoving { get; private set; }

      private GlobalCameraService Service =>
         GlobalCameraService.Instance != null ? GlobalCameraService.Instance : UnityEngine.Object.FindAnyObjectByType<GlobalCameraService>();

      public UniTask DetachToFreeAsync(CancellationToken cancellationToken = default)
      {
         StopAllMotions();
         DetachInternal();
         return UniTask.CompletedTask;
      }

      public UniTask AttachToRigAsync(CancellationToken cancellationToken = default)
      {
         StopAllMotions();
         AttachToRigInternal();
         return UniTask.CompletedTask;
      }

      public async UniTask FollowUnitAsync(Component unit, float flightDurationSeconds = 0.8f, CancellationToken cancellationToken = default)
      {
         if (unit == null)
            return;

         StopAllMotions();
         _controller = ResolveController();
         IControllable controllable = unit as IControllable ?? unit.GetComponent<IControllable>();
         if (_controller == null || controllable == null)
         {
            Debug.LogWarning($"[CameraDirector] Не удалось привязать камеру к {(unit != null ? unit.name : "null")} — нет ControllerFacade или IControllable.");
            return;
         }

         AttachToRigInternal();
         // Назначаем юнит штатно (роутер ввода + пометка under control), а перелёт запускаем с нужной длительностью.
         _controller.BindUnit(controllable);
         if (_cameraFasade != null)
            _cameraFasade.SwitchUnitTarget(controllable, Mathf.Max(0.05f, flightDurationSeconds));

         Mode = CameraDirectorMode.UnitFollow;
         _motionCts = new CancellationTokenSource();
         _linkedCts = CancellationTokenSource.CreateLinkedTokenSource(_motionCts.Token, cancellationToken);
         CancellationToken token = _linkedCts.Token;

         IsMoving = true;
         try
         {
            await RunTimedLoop(Mathf.Max(0.05f, flightDurationSeconds), Vector3.zero, Quaternion.identity, token);
         }
         catch (OperationCanceledException)
         {
            // Нормальная отмена при смене плана/рестарте.
         }
         finally
         {
            IsMoving = false;
         }
      }

      public async UniTask MoveToAsync(Vector3 worldPosition, Quaternion worldRotation, float durationSeconds, CancellationToken cancellationToken = default)
      {
         GlobalCameraService service = Service;
         if (service == null)
            return;

         StopAllMotions();
         DetachInternal();

         _motionCts = new CancellationTokenSource();
         _linkedCts = CancellationTokenSource.CreateLinkedTokenSource(_motionCts.Token, cancellationToken);
         CancellationToken token = _linkedCts.Token;

         Vector3 startPos = service.transform.position;
         Quaternion startRot = service.transform.rotation;
         IsMoving = true;
         try
         {
            await RunTimedLoop(durationSeconds, startPos, startRot, token, () => (worldPosition, worldRotation));
         }
         catch (OperationCanceledException)
         {
         }
         finally
         {
            IsMoving = false;
         }
      }

      public async UniTask PlayShotAsync(CameraShot shot, Transform anchor = null, CancellationToken cancellationToken = default)
      {
         if (shot == null)
            return;

         GlobalCameraService service = Service;
         if (service == null)
            return;

         StopAllMotions();
         DetachInternal();

         _motionCts = new CancellationTokenSource();
         _linkedCts = CancellationTokenSource.CreateLinkedTokenSource(_motionCts.Token, cancellationToken);
         CancellationToken token = _linkedCts.Token;

         IsMoving = true;
         try
         {
            Vector3 anchorPos = anchor != null ? anchor.position : Vector3.zero;
            Quaternion anchorRot = anchor != null ? anchor.rotation : Quaternion.identity;

            Vector3 endPos = anchorPos + anchorRot * shot.positionOffset;
            Vector3 lookAt = anchorPos + anchorRot * shot.lookAtOffset;
            Quaternion endRot = CameraDirectorMath.SafeLookRotation(endPos, lookAt, service.transform.rotation);

            Vector3 startPos = service.transform.position;
            Quaternion startRot = service.transform.rotation;

            await RunTimedLoop(shot.moveDuration, startPos, startRot, token, () => (endPos, endRot));

            // Фаза удержания кадра (может следовать за движущимся якорем).
            float hold = Mathf.Max(0f, shot.holdDuration);
            if (hold > 0f)
            {
               Vector3 lastAnchorPos = anchor != null ? anchor.position : anchorPos;
               float elapsed = 0f;
               while (elapsed < hold)
               {
                  token.ThrowIfCancellationRequested();
                  Vector3 pos = service.transform.position;
                  if (shot.followAnchorDuringHold && anchor != null)
                  {
                     Vector3 delta = anchor.position - lastAnchorPos;
                     pos += delta;
                     service.SetWorldTransform(pos, service.transform.rotation);
                  }
                  lastAnchorPos = anchor != null ? anchor.position : anchorPos;

                  elapsed += Time.deltaTime;
                  await UniTask.Yield(PlayerLoopTiming.Update, token);
               }
            }
         }
         catch (OperationCanceledException)
         {
         }
         finally
         {
            IsMoving = false;
         }
      }

      public async UniTask PlayShotsAsync(IReadOnlyList<CameraShot> shots, Transform anchor = null, CancellationToken cancellationToken = default)
      {
         if (shots == null)
            return;

         for (int i = 0; i < shots.Count; i++)
         {
            cancellationToken.ThrowIfCancellationRequested();
            await PlayShotAsync(shots[i], anchor, cancellationToken);
         }
      }

      public void StopAllMotions()
      {
         IsMoving = false;
         try { _linkedCts?.Cancel(); } catch (ObjectDisposedException) { }
         try { _motionCts?.Cancel(); } catch (ObjectDisposedException) { }
         _linkedCts?.Dispose();
         _motionCts?.Dispose();
         _linkedCts = null;
         _motionCts = null;
      }

      private void DetachInternal()
      {
         GlobalCameraService service = Service;
         if (service == null)
            return;

         Camera cam = service.ActiveCamera;
         if (cam != null && !_childLocalSaved)
         {
            _childLocalPos = cam.transform.localPosition;
            _childLocalRot = cam.transform.localRotation;
            _childLocalSaved = true;
         }

         if (service.transform.parent != null)
            service.Detach();

         // Чтобы SetWorldTransform(root) совпадал ровно с положением объектива, обнуляем локальный офсет камеры на время свободного полёта.
         if (cam != null)
         {
            cam.gameObject.SetActive(true);
            cam.transform.localPosition = Vector3.zero;
            cam.transform.localRotation = Quaternion.identity;
         }

         Mode = CameraDirectorMode.Free;
      }

      private void AttachToRigInternal()
      {
         GlobalCameraService service = Service;
         if (service == null)
            return;

         _controller = ResolveController();
         _cameraFasade = _controller != null ? _controller.cameraFasade : null;
         if (_cameraFasade == null)
            _cameraFasade = UnityEngine.Object.FindAnyObjectByType<CameraFasade>();

         if (_cameraFasade != null)
         {
            _cameraFasade.EnsureInitialized();
            if (_cameraFasade.rig != null && _cameraFasade.rig.Arm != null)
               _cameraFasade.rig.Arm.gameObject.SetActive(true);

            if (_cameraFasade.rig != null && _cameraFasade.rig.Arm != null)
            {
               service.AttachTo(_cameraFasade.rig.Arm, resetLocalTransform: true);
               if (service.ActiveCamera != null)
               {
                  Camera cam = service.ActiveCamera;
                  cam.transform.localPosition = _childLocalSaved ? _childLocalPos : Vector3.zero;
                  cam.transform.localRotation = _childLocalSaved ? _childLocalRot : Quaternion.identity;
                  cam.gameObject.SetActive(true);
               }
               Mode = CameraDirectorMode.RigAttached;
               return;
            }
         }

         Debug.LogWarning("[CameraDirector] Не найден rig.Arm контроллера — камера остаётся в свободном режиме.");
      }

      private ControllerFacade ResolveController()
      {
         if (_controller == null)
            _controller = UnityEngine.Object.FindAnyObjectByType<ControllerFacade>();
         return _controller;
      }

      private async UniTask RunTimedLoop(float durationSeconds, Vector3 startPos, Quaternion startRot,
         CancellationToken token, Func<(Vector3 pos, Quaternion rot)> targetFactory = null)
      {
         GlobalCameraService service = Service;
         if (service == null)
            return;

         float duration = Mathf.Max(0.02f, durationSeconds);
         float elapsed = 0f;
         while (elapsed < duration)
         {
            token.ThrowIfCancellationRequested();
            elapsed += Time.deltaTime;
            float smooth = CameraDirectorMath.Smooth01(elapsed / duration);

            if (targetFactory != null)
            {
               (Vector3 pos, Quaternion rot) target = targetFactory();
               Vector3 p = Vector3.Lerp(startPos, target.pos, smooth);
               Quaternion r = Quaternion.Slerp(startRot, target.rot, smooth);
               service.SetWorldTransform(p, r);
            }

            await UniTask.Yield(PlayerLoopTiming.Update, token);
         }
      }
   }
}
