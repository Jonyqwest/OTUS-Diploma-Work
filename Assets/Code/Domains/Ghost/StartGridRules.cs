using System.Collections.Generic;
using TwinWings.Data;
using UnityEngine;

namespace TwinWings.Domains.Ghost
{
   // Детерминированная стартовая решётка, строящаяся ВСЕГДА от центра (слот 0) и дальше вбок/назад.
   // Благодаря одной формуле позиция слота s одинакова у записи, призрака и игрока в любой сессии —
   // это железобетонная основа правила «слот-в-слот». На узкой трассе достаточно поставить maxGridSlots = 3
   // и физически получится только центр + ±шаг.
   public static class StartGridRules
   {
      public const int DefaultSlotsPerRow = 9;
      public const float DefaultColumnStep = 2f;
      public const float DefaultRowSpacing = 6f;
      public const int DefaultMaxGridSlots = 21;

      public static List<TrackSpawnSlot> GenerateSlots(Vector3 centerPosition, Quaternion forwardRotation,
         int totalSlots, int slotsPerRow = DefaultSlotsPerRow, float columnStep = DefaultColumnStep,
         float rowSpacing = DefaultRowSpacing)
      {
         var result = new List<TrackSpawnSlot>();
         int count = Mathf.Max(1, totalSlots);
         int rowWidth = Mathf.Max(1, slotsPerRow);
         Vector3 forward = forwardRotation * Vector3.forward;
         Vector3 right = forwardRotation * Vector3.right;

         for (int s = 0; s < count; s++)
         {
            int row = s / rowWidth;
            int indexInRow = s % rowWidth;

            // Ряд 0: 0 в центре, затем -1, +1, -2, +2...
            int sideIndex = 0;
            if (indexInRow > 0)
               sideIndex = indexInRow % 2 == 1 ? -((indexInRow + 1) / 2) : (indexInRow / 2);

            // Шахматный порядок: нечётные ряды сдвинуты на половину шага относительно чётных.
            float checkerShift = (row % 2 == 1) ? (columnStep * 0.5f) : 0f;
            float lateral = sideIndex * columnStep + checkerShift;
            float back = -row * rowSpacing;

            Vector3 position = centerPosition + right * lateral + forward * back;

            result.Add(new TrackSpawnSlot { slotIndex = s, position = position, rotation = forwardRotation });
         }

         return result;
      }

      public static void PopulateTrackSlots(TrackDefinition track, int? overrideTotalSlots = null)
      {
         if (track == null)
            return;

         Vector3 anchor = track.spawnSlots != null && track.spawnSlots.Count > 0 ? track.spawnSlots[0].position : Vector3.zero;
         Quaternion rotation = track.spawnSlots != null && track.spawnSlots.Count > 0
            ? track.spawnSlots[0].rotation
            : Quaternion.identity;
         PopulateTrackSlots(track, anchor, rotation, overrideTotalSlots);
      }

      // Явный якорь из маркера START: не зависит от того, были ли уже заполнены spawnSlots в ассете.
      public static void PopulateTrackSlots(TrackDefinition track, Vector3 anchor, Quaternion rotation,
         int? overrideTotalSlots = null)
      {
         if (track == null)
            return;

         int total = overrideTotalSlots ?? (track.maxGridSlots > 0 ? track.maxGridSlots : DefaultMaxGridSlots);
         int perRow = track.slotsPerRow > 0 ? track.slotsPerRow : DefaultSlotsPerRow;
         float colStep = track.columnSpacing > 0f ? track.columnSpacing : DefaultColumnStep;
         float rowStep = track.rowSpacing > 0f ? track.rowSpacing : DefaultRowSpacing;

         track.spawnSlots = GenerateSlots(anchor, rotation, total, perRow, colStep, rowStep);
      }

      public static List<int> FrontRowSlots(TrackDefinition track, int slotsPerRow)
      {
         var result = new List<int>();
         if (track == null || track.spawnSlots == null)
            return result;

         int width = Mathf.Max(1, slotsPerRow);
         int count = Mathf.Min(width, track.spawnSlots.Count);
         for (int i = 0; i < count; i++)
            result.Add(track.spawnSlots[i].slotIndex);
         return result;
      }
   }
}
