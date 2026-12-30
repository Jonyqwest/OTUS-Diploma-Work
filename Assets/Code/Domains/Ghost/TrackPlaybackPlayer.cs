using System.Collections.Generic;
using TwinWings.Data;
using UnityEngine;

namespace TwinWings.Domains.Ghost
{
   public enum PlaybackEffectType
   {
      Pause = 0,
      TimeScale = 1,
   }

   public interface ITrackPlaybackPlayer
   {
      float CursorTime { get; }
      float Duration { get; }
      bool IsFinished { get; }
      float FinishedRaceTime { get; }
      float ElapsedRaceTime { get; }
      float EffectivePlaybackRate { get; }

      void Tick(float raceDeltaTime);
      bool SamplePose(out Vector3 position, out Quaternion rotation);

      void AddPauseEffect(string effectId, float durationRaceSeconds);
      void AddTimeScaleEffect(string effectId, float rateMultiplier, float durationRaceSeconds);
      void RemoveEffect(string effectId);
      void ClearEffects();
   }

   // Настоящий плеер записи: двигает курсор по локальному времени записи, не меняя сам файл.
   // Пауза и замедление/ускорение влияют на то, как быстро проигрывается запись, а итоговое время
   // финиша считается по реальному гоночному времени, потраченному на проигрывание до конца.
   public sealed class TrackPlaybackPlayer : ITrackPlaybackPlayer
   {
      private struct ActiveEffect
      {
         public string Id;
         public PlaybackEffectType Type;
         public float Multiplier;
         public float RemainingRaceTime;
      }

      private readonly GhostTrackRecord _record;
      private readonly List<ActiveEffect> _effects = new();
      private float _cursor;
      private float _elapsedRaceTime;
      private bool _finished;
      private float _finishedRaceTime;

      public float CursorTime => _cursor;
      public float Duration => _record != null ? _record.duration : 0f;
      public bool IsFinished => _finished;
      public float FinishedRaceTime => _finishedRaceTime;
      public float ElapsedRaceTime => _elapsedRaceTime;

      public float EffectivePlaybackRate
      {
         get
         {
            float slow = 1f;
            float speedMultiplier = 1f;
            bool paused = false;

            foreach (ActiveEffect e in _effects)
            {
               if (e.Type == PlaybackEffectType.Pause)
                  paused = true;
               else if (e.Multiplier < 1f && e.Multiplier < slow)
                  slow = e.Multiplier;
               else if (e.Multiplier >= 1f)
                  speedMultiplier *= e.Multiplier;
            }

            if (paused)
               return 0f;

            return slow * speedMultiplier;
         }
      }

      public TrackPlaybackPlayer(GhostTrackRecord record)
      {
         _record = record;
      }

      public void Tick(float raceDeltaTime)
      {
         if (raceDeltaTime <= 0f || _record == null)
            return;

         if (!_finished)
         {
            float prevElapsed = _elapsedRaceTime;
            float prevCursor = _cursor;
            float nextCursor = _cursor + raceDeltaTime * EffectivePlaybackRate;
            float targetDuration = Duration;

            if (targetDuration > 0f && nextCursor >= targetDuration)
            {
               // Точная доля кадра, в которую курсор достиг конца записи (при перелёте за длительность).
               float advanced = nextCursor - prevCursor;
               float fraction = advanced > 0.000001f ? Mathf.Clamp01((targetDuration - prevCursor) / advanced) : 1f;
               _cursor = targetDuration;
               _finished = true;
               _finishedRaceTime = prevElapsed + raceDeltaTime * fraction;
               _elapsedRaceTime = _finishedRaceTime;
            }
            else
            {
               _cursor = nextCursor;
               _elapsedRaceTime += raceDeltaTime;
            }
         }

         // Таймеры эффектов живут в реальном гоночном времени и стареют независимо от паузы плеера.
         for (int i = _effects.Count - 1; i >= 0; i--)
         {
            ActiveEffect e = _effects[i];
            e.RemainingRaceTime -= raceDeltaTime;
            if (e.RemainingRaceTime <= 0f)
               _effects.RemoveAt(i);
            else
               _effects[i] = e;
         }
      }

      public bool SamplePose(out Vector3 position, out Quaternion rotation)
      {
         position = Vector3.zero;
         rotation = Quaternion.identity;

         if (_record == null || _record.frames == null || _record.frames.Count == 0)
            return false;

         List<TrackPoseKey> frames = _record.frames;
         if (frames.Count == 1)
         {
            position = frames[0].position;
            rotation = frames[0].rotation;
            return true;
         }

         float sampleTime = Mathf.Clamp(_cursor, frames[0].time, frames[frames.Count - 1].time);
         int segment = FindSegment(frames, sampleTime);
         TrackPoseKey a = frames[segment];
         TrackPoseKey b = frames[segment + 1];
         float span = Mathf.Max(0.00001f, b.time - a.time);
         float u = Mathf.Clamp01((sampleTime - a.time) / span);

         position = Vector3.Lerp(a.position, b.position, u);
         rotation = Quaternion.Slerp(a.rotation, b.rotation, u);
         return true;
      }

      private static int FindSegment(List<TrackPoseKey> frames, float t)
      {
         if (t <= frames[0].time)
            return 0;
         if (t >= frames[frames.Count - 1].time)
            return frames.Count - 2;

         int low = 0;
         int high = frames.Count - 1;
         while (high - low > 1)
         {
            int mid = (low + high) / 2;
            if (frames[mid].time <= t)
               low = mid;
            else
               high = mid;
         }

         return Mathf.Clamp(low, 0, frames.Count - 2);
      }

      public void AddPauseEffect(string effectId, float durationRaceSeconds) =>
         UpsertEffect(effectId, PlaybackEffectType.Pause, 0f, durationRaceSeconds);

      public void AddTimeScaleEffect(string effectId, float rateMultiplier, float durationRaceSeconds)
      {
         if (rateMultiplier <= 0f)
            return;

         UpsertEffect(effectId, PlaybackEffectType.TimeScale, rateMultiplier, durationRaceSeconds);
      }

      public void RemoveEffect(string effectId)
      {
         for (int i = _effects.Count - 1; i >= 0; i--)
         {
            if (_effects[i].Id == effectId)
               _effects.RemoveAt(i);
         }
      }

      public void ClearEffects() => _effects.Clear();

      private void UpsertEffect(string effectId, PlaybackEffectType type, float multiplier, float durationRaceSeconds)
      {
         if (durationRaceSeconds <= 0f)
            return;

         // Повторное попадание тем же эффектом (повторный стан) обновляет длительность, а не дублирует запись.
         for (int i = 0; i < _effects.Count; i++)
         {
            if (_effects[i].Id == effectId)
            {
               _effects[i] = new ActiveEffect { Id = effectId, Type = type, Multiplier = multiplier, RemainingRaceTime = durationRaceSeconds };
               return;
            }
         }

         _effects.Add(new ActiveEffect { Id = effectId, Type = type, Multiplier = multiplier, RemainingRaceTime = durationRaceSeconds });
      }
   }
}
