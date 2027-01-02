using System;
using System.Collections.Generic;
using TwinWings.Data;

namespace TwinWings.Domains.Ghost
{
   public struct GhostSlotAssignment
   {
      public GhostTrackRecord Record;
      public int SlotIndex;
      public int RacerId;
   }

   // Выбирает призраков строго по правилу «слот-в-слот»: запись из слота s ставится ТОЛЬКО в слот s.
   // Слот без подходящих записей остаётся пустым. Мультиплеерные и игровой слоты не занимаются призраками.
   public static class GhostRosterBuilder
   {
      public static List<GhostSlotAssignment> Build(TrackDefinition track, IReadOnlyList<GhostTrackRecord> records,
         int playerSlotIndex, int desiredGhostCount, IReadOnlyCollection<int> occupiedMultiplayerSlots = null,
         float targetDurationSeconds = 0f, int randomSeed = 12345)
      {
         var result = new List<GhostSlotAssignment>();
         if (track == null || track.spawnSlots == null || records == null || desiredGhostCount <= 0)
            return result;

         var blockedSlots = new HashSet<int> { playerSlotIndex };
         if (occupiedMultiplayerSlots != null)
         {
            foreach (int s in occupiedMultiplayerSlots)
               blockedSlots.Add(s);
         }

         var candidateSlots = new List<int>();
         var usedSlotSet = new HashSet<int>();
         foreach (TrackSpawnSlot slot in track.spawnSlots)
         {
            int s = slot.slotIndex;
            if (blockedSlots.Contains(s) || usedSlotSet.Contains(s))
               continue;

            if (PoolForSlot(records, track, s).Count > 0)
            {
               candidateSlots.Add(s);
               usedSlotSet.Add(s);
            }
         }

         // Перемешиваем КАНДИДАТНЫЕ СЛОТЫ — это выбирает, какие свободные слоты получат призрака,
         // но НЕ переносит ни одну запись из её исходного слота.
         var rng = new Random(randomSeed);
         for (int i = candidateSlots.Count - 1; i > 0; i--)
         {
            int j = rng.Next(i + 1);
            (candidateSlots[i], candidateSlots[j]) = (candidateSlots[j], candidateSlots[i]);
         }

         candidateSlots.Sort();
         int count = Math.Min(desiredGhostCount, candidateSlots.Count);
         var usedRecordIds = new HashSet<string>();

         for (int i = 0; i < count; i++)
         {
            int slot = candidateSlots[i];
            List<GhostTrackRecord> pool = PoolForSlot(records, track, slot);

            // Отбираем до 3 самых близких по времени финиша к выбранной сложности и берём одну без повтора recordId.
            pool.RemoveAll(r => usedRecordIds.Contains(r.recordId));
            if (pool.Count == 0)
               continue;

            pool.Sort((a, b) => Mathf_Abs(GetFinishDuration(a) - targetDurationSeconds).CompareTo(Mathf_Abs(GetFinishDuration(b) - targetDurationSeconds)));
            int topCount = Math.Min(3, pool.Count);
            GhostTrackRecord chosen = pool[rng.Next(topCount)];
            usedRecordIds.Add(chosen.recordId);

            result.Add(new GhostSlotAssignment
            {
               Record = chosen,
               SlotIndex = slot,
               RacerId = i + 1, // 0 зарезервирован за локальной Харой
            });
         }

         return result;
      }

      private static float GetFinishDuration(GhostTrackRecord r) => r.finishTime > 0f ? r.finishTime : r.duration;

      private static float Mathf_Abs(float v) => v < 0f ? -v : v;

      private static List<GhostTrackRecord> PoolForSlot(IReadOnlyList<GhostTrackRecord> records, TrackDefinition track, int slotIndex)
      {
         var pool = new List<GhostTrackRecord>();
         for (int i = 0; i < records.Count; i++)
         {
            GhostTrackRecord r = records[i];
            if (r == null || r.recordedSpawnSlotIndex != slotIndex)
               continue;
            if (r.trackId != track.trackId || r.trackVersion != track.trackVersion ||
                r.landscapeVersion != track.landscapeVersion || r.raceType != track.raceType)
               continue;
            if (r.duration <= 0f || r.frames == null || r.frames.Count < 2)
               continue;

            pool.Add(r);
         }

         return pool;
      }
   }
}
