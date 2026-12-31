using System.Collections.Generic;
using TwinWings.Data;
using UnityEngine;

namespace TwinWings.Modes.Game.Race
{
   public static class RaceRules
   {
      // Место считается по доле пройденного маршрута: сколько соперников строго впереди (+1).
      public static int ComputePlace(float playerProgress, IReadOnlyList<float> opponentProgresses)
      {
         int place = 1;
         if (opponentProgresses == null)
            return place;

         for (int i = 0; i < opponentProgresses.Count; i++)
         {
            if (opponentProgresses[i] > playerProgress + 0.0005f)
               place++;
         }
         return place;
      }

      public static int ComputeRewardRings(int place, int finishBaseReward, int winBonus, int podiumBonus)
      {
         if (place <= 1)
            return finishBaseReward + winBonus;
         if (place <= 3)
            return finishBaseReward + podiumBonus;
         return finishBaseReward;
      }
   }

   // Проекция позиции гонщика на ломаную маршрута: средний старт → чекпоинты → финиш, доля 0..1.
   public static class TrackRouteProgress
   {
      public static float EvaluateWorld(TrackDefinition track, Vector3 worldPosition,
         Vector3 startWorldPosition, Quaternion startWorldRotation)
      {
         Vector3 trackPosition = TrackCoordinateMath.ToLocal(track, worldPosition, startWorldPosition, startWorldRotation);
         return Evaluate(track, trackPosition);
      }

      public static float Evaluate(TrackDefinition track, Vector3 position)
      {
         if (track == null || track.checkpoints == null || track.checkpoints.Count == 0)
            return 0f;

         var points = new List<Vector3>(track.checkpoints.Count + 2);
         Vector3 start = Vector3.zero;
         int slotCount = 0;
         if (track.spawnSlots != null)
         {
            foreach (TrackSpawnSlot slot in track.spawnSlots)
            {
               start += slot.position;
               slotCount++;
            }
         }
         points.Add(slotCount > 0 ? start / slotCount : track.checkpoints[0].position);

         foreach (TrackCheckpoint cp in track.checkpoints)
            points.Add(cp.position);

         Vector3 finish = track.finishPosition;
         if (finish.sqrMagnitude < 0.01f)
         {
            TrackCheckpoint last = track.checkpoints[track.checkpoints.Count - 1];
            Vector3 prev = track.checkpoints.Count > 1 ? track.checkpoints[track.checkpoints.Count - 2].position : points[0];
            Vector3 dir = (last.position - prev).sqrMagnitude > 0.0001f ? (last.position - prev).normalized : Vector3.forward;
            finish = last.position + dir * 30f;
         }
         points.Add(finish);

         float totalLength = 0f;
         var cumulative = new float[points.Count];
         for (int i = 1; i < points.Count; i++)
         {
            totalLength += Vector3.Distance(points[i - 1], points[i]);
            cumulative[i] = totalLength;
         }
         if (totalLength < 0.01f)
            return 0f;

         float bestSqrDistance = float.MaxValue;
         float bestAlong = 0f;
         for (int i = 1; i < points.Count; i++)
         {
            Vector3 a = points[i - 1];
            Vector3 ab = points[i] - a;
            float lenSqr = ab.sqrMagnitude;
            if (lenSqr < 0.00001f)
               continue;

            float t = Mathf.Clamp01(Vector3.Dot(position - a, ab) / lenSqr);
            Vector3 projected = a + ab * t;
            float sqr = (position - projected).sqrMagnitude;
            if (sqr < bestSqrDistance - 0.001f)
            {
               bestSqrDistance = sqr;
               bestAlong = cumulative[i - 1] + Vector3.Distance(a, points[i]) * t;
            }
         }

         return Mathf.Clamp01(bestAlong / totalLength);
      }
   }
}
