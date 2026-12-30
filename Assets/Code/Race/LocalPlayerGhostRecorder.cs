using TwinWings.Data;
using TwinWings.Domains.Ghost;
using TwinWings.Infrastructure.Ghost;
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

      public bool IsRecording => _recorder != null && _recorder.IsRecording;
      public int FrameCount => _recorder != null ? _recorder.FrameCount : 0;
      public float RaceTime => _raceTime;

      public void Begin(TrackDefinition track, int spawnSlotIndex, GhostRacerProfile profile, Transform target,
         GhostTrackFileStore store = null)
      {
         _target = target;
         _store = store ?? new GhostTrackFileStore();
         _recorder = new GhostTrackRecorder();
         _recorder.Begin(track, spawnSlotIndex, profile);
         _raceTime = 0f;
         CaptureNow();
      }

      public void Tick(float raceDeltaTime)
      {
         if (!IsRecording)
            return;

         _raceTime += Mathf.Max(0f, raceDeltaTime);
         CaptureNow();
      }

      // Прыжки/взмахи/подкаты живого игрока: ключ позы и событие анимации в одной временной точке.
      public void CaptureAnimationEvent(string animId, int actionId = 0)
      {
         if (!IsRecording || _target == null)
            return;

         _recorder.CaptureAnimationEvent(_raceTime, animId, _target.position, _target.rotation, actionId);
      }

      public string CompleteAndSave()
      {
         if (!IsRecording || _target == null)
            return null;

         GhostTrackRecord record = _recorder.Complete(_raceTime, _target.position, _target.rotation);
         if (record == null || record.frames.Count < 2 || record.duration <= 0.1f)
         {
            Debug.LogWarning("[LocalPlayerGhostRecorder] Слишком короткий забег не сохраняем как фантома.");
            return null;
         }

         string path = _store.Save(record);
         Debug.Log($"[LocalPlayerGhostRecorder] Сохранена запись: трек {record.trackId}, слот {record.recordedSpawnSlotIndex}, " +
                   $"{record.frames.Count} кадров @ {record.sampleRateHz:F0} Гц, событий {record.animEvents.Count}, " +
                   $"время {record.duration:F2} с. Файл: {path}");
         return path;
      }

      public void Discard() => _recorder?.Discard();

      private void CaptureNow()
      {
         if (_target != null)
            _recorder.Capture(_raceTime, _target.position, _target.rotation);
      }
   }
}
