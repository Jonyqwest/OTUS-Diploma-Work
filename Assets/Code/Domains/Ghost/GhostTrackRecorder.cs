using System;
using TwinWings.Data;
using UnityEngine;

namespace TwinWings.Domains.Ghost
{
   // Пишет таймлайн забега живого игрока: позы по фиксированной сетке 20 Гц (независимо от FPS)
   // плюс дополнительный точный ключ позы на каждое событие анимации.
   // Запись считается пригодной для базы фантомов только после Complete (настоящий финиш).
   public sealed class GhostTrackRecorder
   {
      public const float DefaultSampleInterval = 0.05f;

      private readonly float _sampleInterval;
      private GhostTrackRecord _record;
      private float _nextSampleTime;
      private float _lastFrameTime = -1f;

      public bool IsRecording { get; private set; }
      public int FrameCount => _record != null ? _record.frames.Count : 0;
      public int EventCount => _record != null ? _record.animEvents.Count : 0;
      public GhostTrackRecord Recording => _record;

      public GhostTrackRecorder(float sampleInterval = DefaultSampleInterval)
      {
         _sampleInterval = Mathf.Max(0.01f, sampleInterval);
      }

      public void Begin(TrackDefinition track, int spawnSlotIndex, GhostRacerProfile profile)
      {
         if (track == null)
            throw new ArgumentNullException(nameof(track));

         _record = new GhostTrackRecord
         {
            schemaVersion = 2,
            recordId = Guid.NewGuid().ToString("N"),
            trackId = track.trackId,
            trackVersion = track.trackVersion,
            landscapeVersion = track.landscapeVersion,
            recordedSpawnSlotIndex = spawnSlotIndex,
            sampleInterval = _sampleInterval,
            sampleRateHz = 1f / _sampleInterval,
            profile = profile ?? new GhostRacerProfile(),
         };
         _nextSampleTime = 0f;
         _lastFrameTime = -1f;
         IsRecording = true;
      }

      // Вызывается каждый кадр с накопленным временем гонки. Ключи ставятся по сетке sampleInterval,
      // поэтому плотность записи одинакова на 30, 60 и 144 FPS.
      public void Capture(float raceTime, Vector3 position, Quaternion rotation)
      {
         if (!IsRecording || _record == null || raceTime < 0f)
            return;

         if (_lastFrameTime < 0f)
         {
            WriteFrame(raceTime, position, rotation);
            _nextSampleTime = raceTime + _sampleInterval;
            return;
         }

         if (raceTime < _nextSampleTime)
            return;

         WriteFrame(raceTime, position, rotation);
         while (_nextSampleTime <= raceTime)
            _nextSampleTime += _sampleInterval;
      }

      // Событие анимации добавляет ключ ПОЗЫ ровно в момент события (в дополнение к сетке),
      // а сама сетка не сдвигается. События сохраняют хронологию таймлайна.
      public void CaptureAnimationEvent(float raceTime, string animId, Vector3 position, Quaternion rotation, int actionId = 0)
      {
         if (!IsRecording || _record == null || raceTime < 0f || string.IsNullOrEmpty(animId))
            return;

         _record.animEvents.Add(new GhostAnimEvent { time = raceTime, animId = animId, actionId = actionId });

         if (raceTime > _lastFrameTime + 0.0001f)
            WriteFrame(raceTime, position, rotation);
      }

      // Завершает запись настоящим финишем: финальный кадр строго в момент пересечения финиша.
      public GhostTrackRecord Complete(float finishRaceTime, Vector3 position, Quaternion rotation)
      {
         if (!IsRecording || _record == null)
            return null;

         if (finishRaceTime > _lastFrameTime + 0.0001f)
            WriteFrame(finishRaceTime, position, rotation);

         _record.duration = Mathf.Max(0f, finishRaceTime);
         if (_record.profile != null)
            _record.profile.bestTimeOnTrack = _record.duration;

         IsRecording = false;
         return _record;
      }

      // Незавершённый забег отбрасывается и не должен попадать в базу/на сервер.
      public void Discard()
      {
         IsRecording = false;
         _record = null;
         _lastFrameTime = -1f;
         _nextSampleTime = 0f;
      }

      private void WriteFrame(float time, Vector3 position, Quaternion rotation)
      {
         if (_lastFrameTime >= 0f && time < _lastFrameTime)
            time = _lastFrameTime;

         _record.frames.Add(new TrackPoseKey { time = time, position = position, rotation = rotation });
         _lastFrameTime = time;
      }
   }
}
