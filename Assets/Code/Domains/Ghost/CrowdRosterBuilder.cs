using System.Collections.Generic;
using TwinWings.Data;

namespace TwinWings.Domains.Ghost
{
   // Ростер «живой фронт + массовка позади»:
   // - игрок стартует строго в первом ряду и его слот никто не занимает;
   // - первый ряд фантомов наполняется ТОЛЬКО реальными записями из своих слотов (нет записи — слот пуст);
   // - задние ряды заполняются генерированными ботами массовки, каждый из которых сгенерирован под свой слот.
   public static class CrowdRosterBuilder
   {
      public static List<GhostSlotAssignment> Build(TrackDefinition track, List<GhostTrackRecord> localRecords,
         int playerSlotIndex, int slotsPerRow, int desiredBackRowBots, float targetDurationSeconds, int randomSeed,
         float botSpeedFactor = 1f)
      {
         var result = new List<GhostSlotAssignment>();
         if (track == null || track.spawnSlots == null || track.spawnSlots.Count == 0)
            return result;

         int width = slotsPerRow > 0 ? slotsPerRow : StartGridRules.DefaultSlotsPerRow;
         int frontCount = MathfMinInt(width, track.spawnSlots.Count);
         var rng = new System.Random(randomSeed);
         int nextRacerId = 1;
         var usedRecordIds = new HashSet<string>();

         // 1. Первый ряд: только реальные совместимые записи этого слота.
         for (int i = 0; i < frontCount; i++)
         {
            int slotIndex = track.spawnSlots[i].slotIndex;
            if (slotIndex == playerSlotIndex)
               continue;

            var pool = new List<GhostTrackRecord>();
            if (localRecords != null)
            {
               foreach (GhostTrackRecord r in localRecords)
               {
                  if (r == null || r.finishTime <= 0f || usedRecordIds.Contains(r.recordId))
                     continue;
                  if (r.recordedSpawnSlotIndex != slotIndex || r.trackId != track.trackId)
                     continue;
                  if (r.trackVersion != track.trackVersion || r.landscapeVersion != track.landscapeVersion ||
                      r.raceType != track.raceType)
                     continue;
                  if (r.duration <= 0f || r.frames == null || r.frames.Count < 2)
                     continue;
                  pool.Add(r);
               }
            }

            if (pool.Count == 0)
               continue;

            pool.Sort((a, b) => Abs(a.finishTime - targetDurationSeconds).CompareTo(Abs(b.finishTime - targetDurationSeconds)));
            GhostTrackRecord chosen = pool[rng.Next(MathfMinInt(3, pool.Count))];
            usedRecordIds.Add(chosen.recordId);
            result.Add(new GhostSlotAssignment { Record = chosen, SlotIndex = slotIndex, RacerId = nextRacerId++ });
         }

         // 2. Задние ряды: боты массовки, плотно за фронтом (слоты за пределами первой строки, рядом с центром).
         int botsLeft = desiredBackRowBots < 0 ? 0 : desiredBackRowBots;
         for (int i = frontCount; i < track.spawnSlots.Count && botsLeft > 0; i++)
         {
            TrackSpawnSlot slot = track.spawnSlots[i];
            if (slot.slotIndex == playerSlotIndex)
               continue;

            // botSpeedFactor < 1 — боты медленнее: длительность трека обратно пропорциональна скорости.
            float safeFactor = botSpeedFactor > 0.15f ? botSpeedFactor : 0.15f;
            float tempo = (0.95f + (i % 5) * 0.06f) / safeFactor;
            GhostTrackRecord botRecord = SyntheticGhostTrackFactory.Create(track, slot.slotIndex,
               targetDurationSeconds * tempo, $"Crowd {i + 1}", 950 + (i % 7) * 15);
            if (botRecord == null)
               continue;

            result.Add(new GhostSlotAssignment { Record = botRecord, SlotIndex = slot.slotIndex, RacerId = nextRacerId++ });
            botsLeft--;
         }

         return result;
      }

      private static int MathfMinInt(int a, int b) => a < b ? a : b;
      private static float Abs(float v) => v < 0f ? -v : v;
   }
}
