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
      bool HasCrossedFinish { get; }
      float FinishCursorTime { get; }
      bool IsPaused { get; }
      bool IsUnfreezeRamping { get; }
      bool IsSliding { get; }
      float FinishedRaceTime { get; }
      float ElapsedRaceTime { get; }
      float EffectivePlaybackRate { get; }
      float UnfreezeRampDuration { get; set; }

      void Tick(float raceDeltaTime);
      bool SamplePose(out Vector3 position, out Quaternion rotation);

      void AddPauseEffect(string effectId, float durationRaceSeconds);
      void AddTimeScaleEffect(string effectId, float rateMultiplier, float durationRaceSeconds);
      void RemoveEffect(string effectId);
      void ClearEffects();
   }

   // Настоящий плеер записи: двигает курсор по локальному времени записи, не меняя сам файл.
   // Во время стана (Pause) курсор стоит. После снятия стана — плавный разгон скорости от 0 до 1
   // за UnfreezeRampDuration секунд (интегрирование трапециями по средней скорости на интервале).
   // Итоговое время финиша считается по реальному гоночному времени до достижения конца записи.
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
      private bool _crossedFinish;
      private float _finishedRaceTime;
      private bool _wasPaused;
      private float _unfreezeDuration = 1f;
      private float _unfreezeElapsed;
      private int _slideEventIndex;
      private bool _slideActive;

      public float CursorTime => _cursor;
      public float Duration => _record != null ? _record.duration : 0f;
      public bool IsFinished => _finished;
      public bool HasCrossedFinish => _crossedFinish;
      public float FinishCursorTime => _record != null ? (_record.finishTime > 0f ? _record.finishTime : _record.duration) : 0f;
      public bool IsPaused => !_finished && HasActivePause();
      public bool IsSliding => !_finished && _slideActive;

      public bool IsUnfreezeRamping =>
         !_finished && !HasActivePause() && _unfreezeDuration > 0f && _unfreezeElapsed < _unfreezeDuration;

      public float FinishedRaceTime => _finishedRaceTime;
      public float ElapsedRaceTime => _elapsedRaceTime;

      public float UnfreezeRampDuration
      {
         get => _unfreezeDuration;
         set => _unfreezeDuration = Mathf.Max(0f, value);
      }

      public float EffectivePlaybackRate => ComputeRateAtCurrentRamp();

      public TrackPlaybackPlayer(GhostTrackRecord record)
      {
         _record = record;
         // Свежий плеер играет сразу (без разгона); разгон включается только после пережитой паузы.
         _unfreezeElapsed = _unfreezeDuration;
         AdvanceSlideEvents();
      }

      public void Tick(float raceDeltaTime)
      {
         if (raceDeltaTime <= 0f || _record == null)
            return;

         float maxPauseRemaining = 0f;
         foreach (ActiveEffect e in _effects)
         {
            if (e.Type == PlaybackEffectType.Pause && e.RemainingRaceTime > maxPauseRemaining)
               maxPauseRemaining = e.RemainingRaceTime;
         }

         // Таймеры эффектов стареют в реальном гоночном времени — станы заканчиваются даже во время паузы курсора.
         for (int i = _effects.Count - 1; i >= 0; i--)
         {
            ActiveEffect e = _effects[i];
            e.RemainingRaceTime -= raceDeltaTime;
            if (e.RemainingRaceTime <= 0f)
               _effects.RemoveAt(i);
            else
               _effects[i] = e;
         }

         // Замороженная часть кадра курсор стоит; остаток кадра после конца стана двигается уже с разгоном.
         float pausedPart = Mathf.Min(raceDeltaTime, maxPauseRemaining);
         float unpausedDt = raceDeltaTime - pausedPart;

         if (pausedPart > 0f || HasActivePause())
         {
            _wasPaused = true;
            _unfreezeElapsed = 0f;
         }

         if (unpausedDt <= 0f)
         {
            if (!_finished)
               _elapsedRaceTime += raceDeltaTime;
            return;
         }

         if (_wasPaused)
         {
            _wasPaused = false;
            _unfreezeElapsed = 0f;
         }

         if (_finished)
            return;

         float rateStart = ComputeRateAtCurrentRamp();
         _unfreezeElapsed = Mathf.Min(_unfreezeDuration, _unfreezeElapsed + unpausedDt);
         float rateEnd = ComputeRateAtCurrentRamp();
         // Средняя скорость линейного разгона на отрезке — точная площадь трапеции.
         float averageRate = 0.5f * (rateStart + rateEnd);

         float prevElapsed = _elapsedRaceTime;
         float prevCursor = _cursor;
         float deltaCursor = unpausedDt * averageRate;
         float nextCursor = prevCursor + deltaCursor;
         float targetDuration = Duration;
         float finishTarget = FinishCursorTime;

         // Официальный финиш фиксируется ровно на пересечении finishTime, но плеер продолжает
         // играть хвост записи до duration — фантом выбегает за финиш и тормозит естественно.
         // Epsilon защищает точное пересечение от накопления погрешности float за сотни малых шагов.
         const float timeEpsilon = 0.0001f;
         if (!_crossedFinish && finishTarget > 0f && nextCursor >= finishTarget - timeEpsilon)
         {
            float crossFraction = deltaCursor > 0.000001f ? Mathf.Clamp01((finishTarget - prevCursor) / deltaCursor) : 1f;
            _crossedFinish = true;
            _finishedRaceTime = prevElapsed + pausedPart + unpausedDt * crossFraction;
         }

         if (targetDuration > 0f && nextCursor >= targetDuration - timeEpsilon)
         {
            float fraction = deltaCursor > 0.000001f ? Mathf.Clamp01((targetDuration - prevCursor) / deltaCursor) : 1f;
            _cursor = targetDuration;
            _finished = true;
            _elapsedRaceTime = prevElapsed + raceDeltaTime;
            if (!_crossedFinish)
            {
               _crossedFinish = true;
               _finishedRaceTime = prevElapsed + pausedPart + unpausedDt * fraction;
            }
         }
         else
         {
            _cursor = nextCursor;
            _elapsedRaceTime += raceDeltaTime;
         }

         AdvanceSlideEvents();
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

      private void AdvanceSlideEvents()
      {
         if (_record == null || _record.animEvents == null)
            return;

         List<GhostAnimEvent> events = _record.animEvents;
         while (_slideEventIndex < events.Count && events[_slideEventIndex].time <= _cursor + 0.000001f)
         {
            string animId = events[_slideEventIndex].animId;
            if (animId == GhostAnimIds.SlideStart)
               _slideActive = true;
            else if (animId == GhostAnimIds.SlideEnd)
               _slideActive = false;
            _slideEventIndex++;
         }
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

      private float ComputeRateAtCurrentRamp()
      {
         float slow = 1f;
         float speedMultiplier = 1f;

         foreach (ActiveEffect e in _effects)
         {
            if (e.Type == PlaybackEffectType.Pause)
               return 0f;
            if (e.Multiplier < 1f && e.Multiplier < slow)
               slow = e.Multiplier;
            else if (e.Multiplier >= 1f)
               speedMultiplier *= e.Multiplier;
         }

         float rampFactor = _unfreezeDuration > 0f
            ? Mathf.Clamp01(_unfreezeElapsed / _unfreezeDuration)
            : 1f;

         return slow * speedMultiplier * rampFactor;
      }

      private bool HasActivePause()
      {
         foreach (ActiveEffect e in _effects)
         {
            if (e.Type == PlaybackEffectType.Pause)
               return true;
         }

         return false;
      }

      private void UpsertEffect(string effectId, PlaybackEffectType type, float multiplier, float durationRaceSeconds)
      {
         if (durationRaceSeconds <= 0f)
            return;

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
