using System;
using System.Collections.Generic;
using TwinWings.Data;
using UnityEngine;

namespace TwinWings.Domains.Ghost
{
   // Генерирует эталонную запись забега, ИЗНАЧАЛЬНО рождённую для конкретного слота слота track.spawnSlots.
   // Стартует ровно из координат слота slotIndex, идёт через чекпоинты трассы к финишу и НЕ переносится в другой слот.
   public static class SyntheticGhostTrackFactory
   {
      private const float SampleStepSeconds = 0.05f;
      private const float LaunchAccelerationFraction = 0.15f;
      private const float PostFinishCoastSeconds = 4f;

      public static GhostTrackRecord Create(TrackDefinition track, int slotIndex, float targetDurationSeconds,
         string displayName, int skillRating, string avatarModelId = "angel_default")
      {
         if (track == null || track.spawnSlots == null || track.spawnSlots.Count == 0)
            return null;

         TrackSpawnSlot slot = default;
         bool found = false;
         foreach (TrackSpawnSlot s in track.spawnSlots)
         {
            if (s.slotIndex == slotIndex)
            {
               slot = s;
               found = true;
               break;
            }
         }

         if (!found)
            return null;

         var waypoints = new List<Vector3> { slot.position };
         foreach (TrackCheckpoint cp in track.checkpoints)
            waypoints.Add(cp.position);

         if (track.finishPosition.sqrMagnitude > 0.01f)
            waypoints.Add(track.finishPosition);
         else if (track.checkpoints.Count > 0)
         {
            Vector3 last = track.checkpoints[track.checkpoints.Count - 1].position;
            Vector3 before = track.checkpoints.Count > 1 ? track.checkpoints[track.checkpoints.Count - 2].position : slot.position;
            Vector3 forward = (last - before).sqrMagnitude > 0.01f ? (last - before).normalized : Vector3.forward;
            waypoints.Add(last + forward * 25f);
         }

         float finishTime = Mathf.Max(3f, targetDurationSeconds);
         Vector3 finishPoint = waypoints[waypoints.Count - 1];
         Vector3 prevPoint = waypoints.Count > 1 ? waypoints[waypoints.Count - 2] : slot.position;
         Vector3 tailDir = (finishPoint - prevPoint).sqrMagnitude > 0.0001f
            ? (finishPoint - prevPoint).normalized
            : (slot.rotation * Vector3.forward);

         float finishDistance = 0f;
         for (int i = 1; i < waypoints.Count; i++)
            finishDistance += Vector3.Distance(waypoints[i - 1], waypoints[i]);

         // Пиковая скорость подобрана так, чтобы интеграл разгона до finishTime давал ровно finishDistance:
         // бот пересекает физическую точку финиша строго в момент finishTime на полном ходу.
         float a = LaunchAccelerationFraction;
         float rampTime = a * finishTime;
         float vPeak = finishDistance / Mathf.Max(0.1f, finishTime - 0.5f * rampTime);

         // Хвост после финиша: равномерное торможение с vPeak до 0 за PostFinishCoastSeconds секунд.
         float coastDistance = 0.5f * vPeak * PostFinishCoastSeconds;
         waypoints.Add(finishPoint + tailDir * Mathf.Max(5f, coastDistance));

         var lengths = new float[waypoints.Count];
         lengths[0] = 0f;
         for (int i = 1; i < waypoints.Count; i++)
            lengths[i] = lengths[i - 1] + Vector3.Distance(waypoints[i - 1], waypoints[i]);

         float totalDuration = finishTime + PostFinishCoastSeconds;
         int frameCount = Mathf.Max(2, Mathf.CeilToInt(totalDuration / SampleStepSeconds)) + 1;

         var record = new GhostTrackRecord
         {
            schemaVersion = 4,
            coordinateSpace = GhostCoordinateSpace.SpawnLocal,
            positionRelativeToSlot = true,
            recordId = Guid.NewGuid().ToString("N"),
            trackId = track.trackId,
            trackVersion = track.trackVersion,
            landscapeVersion = track.landscapeVersion,
            raceType = track.raceType,
            recordedSpawnSlotIndex = slotIndex,
            duration = totalDuration,
            finishTime = finishTime,
            sampleInterval = SampleStepSeconds,
            sampleRateHz = 1f / SampleStepSeconds,
            profile = new GhostRacerProfile
            {
               racerKey = "synthetic-" + slotIndex,
               displayName = displayName,
               skillRating = skillRating,
               avatarModelId = avatarModelId,
               bestTimeOnTrack = finishTime,
            }
         };

         for (int i = 0; i < frameCount; i++)
         {
            float t = totalDuration * i / (frameCount - 1);
            float distance;
            if (t <= finishTime)
            {
               distance = t < rampTime
                  ? (0.5f * vPeak / rampTime) * t * t
                  : vPeak * (t - 0.5f * rampTime);
               distance = Mathf.Min(finishDistance, distance);
            }
            else
            {
               float tau = Mathf.Min(PostFinishCoastSeconds, t - finishTime);
               distance = finishDistance + vPeak * (tau - 0.5f * tau * tau / PostFinishCoastSeconds);
            }

            Vector3 trackPosition = SamplePolyline(waypoints, lengths, Mathf.Clamp(distance, 0f, lengths[lengths.Length - 1]));
            GhostTrackPoseMath.ToLocal(GhostCoordinateSpace.SpawnLocal,
               trackPosition, slot.rotation, slot.position, slot.rotation,
               out Vector3 localPosition, out Quaternion localRotation);
            record.frames.Add(new TrackPoseKey { time = t, position = localPosition, rotation = localRotation });
         }

         for (int i = 0; i < frameCount; i++)
         {
            Vector3 dir;
            if (i == 0)
               dir = Vector3.forward;
            else if (i == frameCount - 1)
               dir = record.frames[i].position - record.frames[i - 1].position;
            else
               dir = record.frames[i + 1].position - record.frames[i - 1].position;

            Quaternion fallback = i > 0 ? record.frames[i - 1].rotation : Quaternion.identity;
            Quaternion targetRot = dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir, Vector3.up) : fallback;
            Quaternion rot = i == 0 ? Quaternion.identity : Quaternion.Slerp(record.frames[i - 1].rotation, targetRot, 0.35f);
            TrackPoseKey key = record.frames[i];
            key.rotation = rot;
            record.frames[i] = key;
         }

         return record;
      }

      private static Vector3 SamplePolyline(List<Vector3> points, float[] lengths, float distance)
      {
         if (distance <= 0f)
            return points[0];

         for (int i = 1; i < points.Count; i++)
         {
            if (distance <= lengths[i] || i == points.Count - 1)
            {
               float span = Mathf.Max(0.0001f, lengths[i] - lengths[i - 1]);
               float u = Mathf.Clamp01((distance - lengths[i - 1]) / span);
               return Vector3.Lerp(points[i - 1], points[i], u);
            }
         }

         return points[points.Count - 1];
      }
   }
}
