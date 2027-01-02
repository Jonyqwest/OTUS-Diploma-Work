using System.Collections.Generic;
using NUnit.Framework;
using TwinWings.Data;
using TwinWings.Domains.Ghost;
using UnityEngine;

namespace TwinWings.Tests
{
   public sealed class GhostRosterTests
   {
      [Test]
      public void SyntheticTrackStartsExactlyAtOwnSlotAndKeepsMetadata()
      {
         var track = ScriptableObject.CreateInstance<TrackDefinition>();
         track.trackId = "t1";
         track.trackVersion = 2;
         track.landscapeVersion = 3;
         track.spawnSlots.Add(new TrackSpawnSlot { slotIndex = 2, position = new Vector3(18f, 300f, -5f), rotation = Quaternion.Euler(0, 15f, 0) });
         track.checkpoints.Add(new TrackCheckpoint { order = 1, position = new Vector3(0f, 300f, 80f), radius = 10f });
         track.finishPosition = new Vector3(0f, 300f, 110f);

         GhostTrackRecord rec = SyntheticGhostTrackFactory.Create(track, 2, 20f, "Aurelius", 1200);

         Assert.That(rec, Is.Not.Null);
         Assert.That(rec.recordedSpawnSlotIndex, Is.EqualTo(2));
         Assert.That(rec.trackVersion, Is.EqualTo(2));
         Assert.That(rec.landscapeVersion, Is.EqualTo(3));
         Assert.That(rec.raceType, Is.EqualTo(track.raceType));
         Assert.That(rec.coordinateSpace, Is.EqualTo(GhostCoordinateSpace.SpawnLocal));
         Assert.That(Vector3.Distance(rec.frames[0].position, Vector3.zero), Is.LessThan(0.001f));
         Assert.That(rec.finishTime, Is.EqualTo(20f).Within(0.001f));
         Assert.That(rec.duration, Is.EqualTo(24f).Within(0.001f));
         Assert.That(rec.profile.bestTimeOnTrack, Is.EqualTo(20f).Within(0.001f));
         // Кадр в момент пересечения финиша стоит на финишной точке, выраженной в осях своего слота.
         Quaternion slotRotation = Quaternion.Euler(0f, 15f, 0f);
         Vector3 expectedFinish = Quaternion.Inverse(slotRotation) *
            (track.finishPosition - new Vector3(18f, 300f, -5f));
         int crossFrame = Mathf.RoundToInt(20f / rec.sampleInterval);
         Assert.That(Vector3.Distance(rec.frames[crossFrame].position, expectedFinish), Is.LessThan(0.5f));
         Assert.That(Vector3.Distance(rec.frames[rec.frames.Count - 1].position, expectedFinish), Is.GreaterThan(5f));
         Object.DestroyImmediate(track);
      }

      [Test]
      public void RosterNeverMovesRecordToOtherSlotAndLeavesUnrecordedSlotEmpty()
      {
         var track = ScriptableObject.CreateInstance<TrackDefinition>();
         track.trackId = "t1";
         track.trackVersion = 1;
         for (int s = 0; s < 4; s++)
            track.spawnSlots.Add(new TrackSpawnSlot { slotIndex = s, position = new Vector3(s * 8f, 0f, 0f) });
         track.checkpoints.Add(new TrackCheckpoint { order = 1, position = Vector3.forward * 100f, radius = 10f });

         // Записи есть только для слотов 0 и 2 (слоты 1 и 3 никто не проходил).
         var records = new List<GhostTrackRecord>
         {
            SyntheticGhostTrackFactory.Create(track, 0, 10f, "A", 1000),
            SyntheticGhostTrackFactory.Create(track, 0, 12f, "A2", 1000),
            SyntheticGhostTrackFactory.Create(track, 2, 11f, "C", 1000),
         };

         // Игрок в слоте 3; мультиплеер занял слот 0. Свободны 1 и 2. Записи есть только у слота 2.
         List<GhostSlotAssignment> roster = GhostRosterBuilder.Build(track, records, playerSlotIndex: 3, desiredGhostCount: 5,
            occupiedMultiplayerSlots: new[] { 0 }, targetDurationSeconds: 11f, randomSeed: 7);

         Assert.That(roster.Count, Is.EqualTo(1), "Призрак ставится только на слот с записями этого слота");
         Assert.That(roster[0].SlotIndex, Is.EqualTo(2));
         Assert.That(roster[0].Record.recordedSpawnSlotIndex, Is.EqualTo(2));
         Assert.That(roster[0].RacerId, Is.Not.EqualTo(0));

         // Если игрок в слоте 2 — слот 0 не блокирован и тоже может дать фантома, но слот 1 без записей останется пустым.
         List<GhostSlotAssignment> roster2 = GhostRosterBuilder.Build(track, records, playerSlotIndex: 2, desiredGhostCount: 5,
            targetDurationSeconds: 10f, randomSeed: 1);
         Assert.That(roster2.Count, Is.EqualTo(1));
         Assert.That(roster2[0].SlotIndex, Is.EqualTo(0));
         Assert.That(roster2[0].Record.recordedSpawnSlotIndex, Is.EqualTo(0));

         Object.DestroyImmediate(track);
      }

      [Test]
      public void BothRostersRejectRecordsFromAnotherRaceMode()
      {
         var track = ScriptableObject.CreateInstance<TrackDefinition>();
         track.trackId = "mode-test";
         track.trackVersion = 1;
         track.landscapeVersion = 1;
         track.raceType = TrackRaceType.FreeOrderCheckpoints;
         track.slotsPerRow = 3;
         track.maxGridSlots = 6;
         track.spawnSlots.Add(new TrackSpawnSlot { slotIndex = 0 });
         track.spawnSlots.Add(new TrackSpawnSlot { slotIndex = 1, position = Vector3.right * 2f });
         track.checkpoints.Add(new TrackCheckpoint { order = 1, position = Vector3.forward * 50f, radius = 5f });
         track.finishPosition = Vector3.forward * 100f;

         try
         {
            GhostTrackRecord wrongMode = SyntheticGhostTrackFactory.Create(track, 1, 20f, "Ordered", 1000);
            wrongMode.raceType = TrackRaceType.OrderedCheckpoints;
            GhostTrackRecord matchingMode = SyntheticGhostTrackFactory.Create(track, 1, 21f, "Free", 1000);
            var records = new List<GhostTrackRecord> { wrongMode, matchingMode };

            List<GhostSlotAssignment> roster = GhostRosterBuilder.Build(
               track, records, playerSlotIndex: 0, desiredGhostCount: 5, targetDurationSeconds: 20f, randomSeed: 1);
            List<GhostSlotAssignment> crowd = CrowdRosterBuilder.Build(
               track, records, playerSlotIndex: 0, slotsPerRow: 3, desiredBackRowBots: 0,
               targetDurationSeconds: 20f, randomSeed: 1);

            Assert.That(roster.Count, Is.EqualTo(1));
            Assert.That(roster[0].Record, Is.EqualTo(matchingMode));
            Assert.That(crowd.Count, Is.EqualTo(1));
            Assert.That(crowd[0].Record, Is.EqualTo(matchingMode));

            track.raceType = TrackRaceType.OrderedCheckpoints;
            roster = GhostRosterBuilder.Build(
               track, records, playerSlotIndex: 0, desiredGhostCount: 5, targetDurationSeconds: 20f, randomSeed: 1);
            crowd = CrowdRosterBuilder.Build(
               track, records, playerSlotIndex: 0, slotsPerRow: 3, desiredBackRowBots: 0,
               targetDurationSeconds: 20f, randomSeed: 1);

            Assert.That(roster.Count, Is.EqualTo(1));
            Assert.That(roster[0].Record, Is.EqualTo(wrongMode));
            Assert.That(crowd.Count, Is.EqualTo(1));
            Assert.That(crowd[0].Record, Is.EqualTo(wrongMode));
         }
         finally
         {
            Object.DestroyImmediate(track);
         }
      }
   }
}
