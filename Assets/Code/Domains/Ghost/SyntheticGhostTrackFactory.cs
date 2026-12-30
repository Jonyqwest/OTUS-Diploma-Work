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

         var lengths = new float[waypoints.Count];
         lengths[0] = 0f;
         for (int i = 1; i < waypoints.Count; i++)
            lengths[i] = lengths[i - 1] + Vector3.Distance(waypoints[i - 1], waypoints[i]);

         float totalLength = lengths[lengths.Length - 1];
         float duration = Mathf.Max(3f, targetDurationSeconds);
         int frameCount = Mathf.Max(2, Mathf.CeilToInt(duration / SampleStepSeconds)) + 1;

         var record = new GhostTrackRecord
         {
            schemaVersion = 2,
            recordId = Guid.NewGuid().ToString("N"),
            trackId = track.trackId,
            trackVersion = track.trackVersion,
            landscapeVersion = track.landscapeVersion,
            recordedSpawnSlotIndex = slotIndex,
            duration = duration,
            sampleInterval = SampleStepSeconds,
            sampleRateHz = 1f / SampleStepSeconds,
            profile = new GhostRacerProfile
            {
               racerKey = "synthetic-" + slotIndex,
               displayName = displayName,
               skillRating = skillRating,
               avatarModelId = avatarModelId,
               bestTimeOnTrack = duration,
            }
         };

         float a = LaunchAccelerationFraction;
         float normalizer = 1f - a * 0.5f;

         for (int i = 0; i < frameCount; i++)
         {
            float t = duration * i / (frameCount - 1);
            float u = t / duration;
            // Профиль скорости: плавный разгон первые 15% заезда, затем равномерный полёт.
            float distanceFraction = u < a ? (u * u / (2f * a)) / normalizer : ((u - a * 0.5f) / normalizer);
            Vector3 pos = SamplePolyline(waypoints, lengths, totalLength * Mathf.Clamp01(distanceFraction));
            record.frames.Add(new TrackPoseKey { time = t, position = pos, rotation = Quaternion.identity });
         }

         for (int i = 0; i < frameCount; i++)
         {
            Vector3 dir;
            if (i == 0)
               dir = slot.rotation * Vector3.forward;
            else if (i == frameCount - 1)
               dir = record.frames[i].position - record.frames[i - 1].position;
            else
               dir = record.frames[i + 1].position - record.frames[i - 1].position;

            Quaternion targetRot = dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir, Vector3.up) : slot.rotation;
            Quaternion rot = i == 0 ? slot.rotation : Quaternion.Slerp(record.frames[i - 1].rotation, targetRot, 0.35f);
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
