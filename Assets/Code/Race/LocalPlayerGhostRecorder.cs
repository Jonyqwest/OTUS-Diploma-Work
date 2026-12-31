using Core.Character.Animation;
using Core.Character.Controllers;
using TwinWings.Data;
using TwinWings.Domains.Ghost;
using UnityEngine;

namespace TwinWings.Race
{
   // Живой рекордер Хары: копит таймлайн по времени гонки и сохраняет JSON только при настоящем финишe.
   // Гоночный режим вызывает CompleteAndSave на финишной линии; в полигоне это делается клавишей F9.
   public sealed class LocalPlayerGhostRecorder : MonoBehaviour
   {
      private GhostTrackRecorder _recorder;
      private GhostTrackFileStore _store;
      private Transform _target;
      private float _raceTime;
      private AvatarAnimationBridge _animBridge;
      private BallCharacterController _slideSource;
      private bool _slideActive;
      private Vector3 _recordingOriginPosition;
      private Quaternion _recordingOriginRotation = Quaternion.identity;

      public bool IsRecording => _recorder != null && _recorder.IsRecording;
      public int FrameCount => _recorder != null ? _recorder.FrameCount : 0;
      public float RaceTime => _raceTime;
      public GhostTrackRecord LastCompletedRecord { get; private set; }
      public bool HasMarkedFinish => _recorder != null && _recorder.HasFinishCrossing;

      public void Begin(TrackDefinition track, int spawnSlotIndex, GhostRacerProfile profile, Transform target,
         GhostTrackFileStore store = null, BallCharacterController slideSource = null,
         Vector3? spawnOriginPosition = null, Quaternion? spawnOriginRotation = null)
      {
         _target = ResolveAnimationRoot(target);
         _slideSource = slideSource;
         _slideActive = false;
         _recordingOriginPosition = spawnOriginPosition ?? (target != null ? target.position : Vector3.zero);
         _recordingOriginRotation = spawnOriginRotation.HasValue
            ? FlatRotation(spawnOriginRotation.Value)
            : (target != null ? FlatRotation(target.rotation) : Quaternion.identity);
         _store = store ?? new GhostTrackFileStore();
         LastCompletedRecord = null;
         _recorder = new GhostTrackRecorder();
         _recorder.Begin(track, spawnSlotIndex, profile, GhostCoordinateSpace.SpawnLocal, positionRelativeToSlot: true);
         _recorder.Recording.positionUsesAnimationRoot = true;
         _raceTime = 0f;
         SubscribeBridge(target != null ? target.GetComponentInParent<AvatarAnimationBridge>() : null);
         CaptureNow();
         CaptureSlideTransition();
      }

      public void Tick(float raceDeltaTime)
      {
         if (!IsRecording)
            return;

         _raceTime += Mathf.Max(0f, raceDeltaTime);
         CaptureSlideTransition();
         CaptureNow();
      }

      // Прыжки/взмахи/подкаты живого игрока: ключ позы и событие анимации в одной временной точке.
      public void MarkFinishCrossing()
      {
         if (IsRecording)
            _recorder.MarkFinishCrossing(_raceTime);
      }

      public void CaptureAnimationEvent(string animId, int actionId = 0)
      {
         if (!IsRecording || _target == null)
            return;

         ToRecordPose(out Vector3 position, out Quaternion rotation);
         _recorder.CaptureAnimationEvent(_raceTime, animId, position, rotation, actionId);
      }

      public string CompleteAndSave(bool allowWithoutFinish = false)
      {
         if (!IsRecording || _target == null)
            return null;

         if (!allowWithoutFinish && !HasMarkedFinish)
         {
            Debug.Log("[LocalPlayerGhostRecorder] Запись отброшена: пересечения финиша не было. " +
                      "Прерванный забег в базу фантомов не сохраняется.");
            Discard();
            return null;
         }

         CaptureSlideTransition();
         // Запись никогда не остаётся с незакрытым боевым окном, даже если финиш совпал с подкатом.
         if (_slideActive)
         {
            CaptureAnimationEvent(GhostAnimIds.SlideEnd);
            _slideActive = false;
         }

         ToRecordPose(out Vector3 position, out Quaternion rotation);
         GhostTrackRecord record = _recorder.Complete(_raceTime, position, rotation);
         if (record == null || record.frames.Count < 2 || record.duration <= 0.1f)
         {
            Debug.LogWarning("[LocalPlayerGhostRecorder] Слишком короткий забег не сохраняем как фантома.");
            return null;
         }

         LastCompletedRecord = record;
         UnsubscribeBridge();
         string path = _store.Save(record);
         Debug.Log($"[LocalPlayerGhostRecorder] Сохранена запись: трек {record.trackId}, слот {record.recordedSpawnSlotIndex}, " +
                   $"{record.frames.Count} кадров @ {record.sampleRateHz:F0} Гц, событий {record.animEvents.Count}, " +
                   $"время {record.duration:F2} с. Файл: {path}");
         return path;
      }

      public void Discard()
      {
         UnsubscribeBridge();
         LastCompletedRecord = null;
         _slideActive = false;
         _slideSource = null;
         _recorder?.Discard();
      }

      private void OnDestroy() => UnsubscribeBridge();

      private void SubscribeBridge(AvatarAnimationBridge bridge)
      {
         UnsubscribeBridge();
         _animBridge = bridge;
         if (_animBridge != null)
            _animBridge.EventRaised += OnAnimationEvent;
      }

      private void UnsubscribeBridge()
      {
         if (_animBridge != null)
            _animBridge.EventRaised -= OnAnimationEvent;
         _animBridge = null;
      }

      private void OnAnimationEvent(AnimationEventType type)
      {
         if (IsRecording)
            CaptureAnimationEvent(type.ToString());
      }

      private void CaptureSlideTransition()
      {
         if (!IsRecording || _slideSource == null)
            return;

         bool slidingNow = _slideSource.IsSliding;
         if (slidingNow == _slideActive)
            return;

         _slideActive = slidingNow;
         CaptureAnimationEvent(slidingNow ? GhostAnimIds.SlideStart : GhostAnimIds.SlideEnd);
      }

      private static Quaternion FlatRotation(Quaternion rotation) =>
         Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);

      private static Transform ResolveAnimationRoot(Transform fallback)
      {
         if (fallback == null)
            return null;
         Animator animator = fallback.GetComponentInChildren<Animator>();
         return animator != null ? animator.transform : fallback;
      }

      private void CaptureNow()
      {
         if (_target == null)
            return;

         ToRecordPose(out Vector3 position, out Quaternion rotation);
         _recorder.Capture(_raceTime, position, rotation);
      }

      private void ToRecordPose(out Vector3 position, out Quaternion rotation)
      {
         GhostTrackPoseMath.ToLocal(GhostCoordinateSpace.SpawnLocal,
            _target.position, FlatRotation(_target.rotation),
            _recordingOriginPosition, _recordingOriginRotation,
            out position, out rotation);
      }
   }
}
