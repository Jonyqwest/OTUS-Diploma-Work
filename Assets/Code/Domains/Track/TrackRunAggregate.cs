using System.Collections.Generic;
using TwinWings.Data;

namespace TwinWings.Domains.Track
{
   public static class TrackRules
   {
      // Валидация данных трассы: список ошибок пуст, если конфиг корректен.
      public static List<string> Validate(TrackDefinition track)
      {
         var errors = new List<string>();
         if (track == null)
         {
            errors.Add("TrackDefinition is null");
            return errors;
         }

         if (string.IsNullOrWhiteSpace(track.trackId))
            errors.Add("trackId is empty");
         if (track.trackVersion < 1)
            errors.Add("trackVersion must be >= 1");
         if (track.spawnSlots == null || track.spawnSlots.Count == 0)
            errors.Add("Track has no spawn slots");
         else
         {
            var slots = new HashSet<int>();
            foreach (TrackSpawnSlot slot in track.spawnSlots)
            {
               if (!slots.Add(slot.slotIndex))
                  errors.Add($"Duplicate spawn slot index {slot.slotIndex}");
            }
         }

         if (track.checkpoints == null || track.checkpoints.Count == 0)
            errors.Add("Track has no checkpoints");
         else
         {
            for (int i = 0; i < track.checkpoints.Count; i++)
            {
               if (track.checkpoints[i].radius <= 0f)
                  errors.Add($"Checkpoint {track.checkpoints[i].order} radius must be > 0");
               if (i > 0 && track.checkpoints[i].order < track.checkpoints[i - 1].order)
                  errors.Add($"Checkpoints order must not decrease ({track.checkpoints[i - 1].order} -> {track.checkpoints[i].order})");
            }
         }

         if (track.finishRadius <= 0f)
            errors.Add("Finish radius must be > 0");
         if (track.finishBoxSize.x <= 0f || track.finishBoxSize.y <= 0f || track.finishBoxSize.z <= 0f)
            errors.Add("Finish box size components must be > 0");

         return errors;
      }
   }

   public interface ITrackRun
   {
      int PassedCount { get; }
      int TotalCount { get; }
      int CollectedRings { get; }
      float ElapsedTime { get; }
      bool AllCheckpointsPassed { get; }
      string TrackId { get; }
      int TrackVersion { get; }

      void ResetForTrack(TrackDefinition track);
      bool PassCheckpoint(int order);
      bool CollectRing(int ringId);
      void Tick(float deltaTime);
   }

   // Прогресс заезда: счётчики чекпоинтов/колец и время.
   // Условие победы (когда и чем закончить заезд) решает сценарий режима, а не эта модель.
   public sealed class TrackRunAggregate : ITrackRun
   {
      private TrackDefinition _track;
      private readonly HashSet<int> _collectedRingIds = new();
      private readonly HashSet<int> _passedCheckpointOrders = new HashSet<int>();

      public int PassedCount { get; private set; }
      public int TotalCount { get; private set; }
      public int CollectedRings { get; private set; }
      public float ElapsedTime { get; private set; }
      public bool AllCheckpointsPassed => TotalCount > 0 && PassedCount >= TotalCount;
      public string TrackId => _track != null ? _track.trackId : string.Empty;
      public int TrackVersion => _track != null ? _track.trackVersion : 0;

      public void ResetForTrack(TrackDefinition track)
      {
         _track = track;
         var uniqueOrders = new HashSet<int>();
         if (track != null && track.checkpoints != null)
         {
            foreach (TrackCheckpoint cp in track.checkpoints)
               uniqueOrders.Add(cp.order);
         }
         TotalCount = uniqueOrders.Count;
         PassedCount = 0;
         CollectedRings = 0;
         ElapsedTime = 0f;
         _collectedRingIds.Clear();
         _passedCheckpointOrders.Clear();
      }

      public bool IsCheckpointPassed(int order) => _passedCheckpointOrders.Contains(order);

      public bool IsCheckpointOpen(int order)
      {
         if (_track == null || _track.checkpoints == null || IsCheckpointPassed(order) || AllCheckpointsPassed)
            return false;
         if (_track.raceType == TrackRaceType.OrderedCheckpoints)
         {
            foreach (TrackCheckpoint cp in _track.checkpoints)
            {
               if (!IsCheckpointPassed(cp.order))
                  return cp.order == order;
            }
            return false;
         }

         for (int i = 0; i < _track.checkpoints.Count; i++)
         {
            if (_track.checkpoints[i].order == order)
               return true;
         }
         return false;
      }

      public bool TryGetNextCheckpointOrder(out int order)
      {
         if (_track != null && _track.checkpoints != null)
         {
            foreach (TrackCheckpoint cp in _track.checkpoints)
            {
               if (!IsCheckpointPassed(cp.order))
               {
                  order = cp.order;
                  return true;
               }
            }
         }

         order = 0;
         return false;
      }

      public bool PassCheckpoint(int order)
      {
         if (!IsCheckpointOpen(order) || !_passedCheckpointOrders.Add(order))
            return false;

         PassedCount++;
         return true;
      }

      public bool CollectRing(int ringId)
      {
         if (!_collectedRingIds.Add(ringId))
            return false;

         CollectedRings++;
         return true;
      }

      public void Tick(float deltaTime)
      {
         if (deltaTime > 0f)
            ElapsedTime += deltaTime;
      }
   }
}
