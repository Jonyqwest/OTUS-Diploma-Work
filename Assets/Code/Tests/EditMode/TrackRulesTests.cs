using NUnit.Framework;
using TwinWings.Data;
using TwinWings.Domains.Track;
using UnityEngine;

namespace TwinWings.Tests
{
   public sealed class TrackRulesTests
   {
      private static TrackDefinition CreateValid()
      {
         var track = ScriptableObject.CreateInstance<TrackDefinition>();
         track.trackId = "test-track";
         track.trackVersion = 1;
         track.spawnSlots.Add(new TrackSpawnSlot { slotIndex = 0, position = Vector3.zero, rotation = Quaternion.identity });
         track.spawnSlots.Add(new TrackSpawnSlot { slotIndex = 1, position = Vector3.right * 6f, rotation = Quaternion.identity });
         track.checkpoints.Add(new TrackCheckpoint { order = 1, radius = 10f });
         track.checkpoints.Add(new TrackCheckpoint { order = 2, radius = 10f });
         track.finishRadius = 10f;
         return track;
      }

      [Test]
      public void ValidTrackPassesValidationAndUnorderedFails()
      {
         TrackDefinition track = CreateValid();
         Assert.That(TrackRules.Validate(track), Is.Empty);

         track.checkpoints.Add(new TrackCheckpoint { order = 1, radius = 10f });
         Assert.That(TrackRules.Validate(track).Count, Is.GreaterThan(0));
         Object.DestroyImmediate(track);
      }

      [Test]
      public void AlternativeCheckpointsShareOrderAndCompleteOnlyOnce()
      {
         TrackDefinition track = CreateValid();
         track.checkpoints.Insert(1, new TrackCheckpoint { order = 1, radius = 10f });
         var run = new TrackRunAggregate();

         try
         {
            Assert.That(TrackRules.Validate(track), Is.Empty);
            run.ResetForTrack(track);
            Assert.That(run.TotalCount, Is.EqualTo(2));
            Assert.That(run.PassCheckpoint(1), Is.True);
            Assert.That(run.PassedCount, Is.EqualTo(1));
            Assert.That(run.PassCheckpoint(1), Is.False, "Вторая альтернатива того же этапа не даёт повторный зачёт");
            Assert.That(run.IsCheckpointOpen(1), Is.False);
            Assert.That(run.IsCheckpointOpen(2), Is.True);
            Assert.That(run.AllCheckpointsPassed, Is.False);
            Assert.That(run.PassCheckpoint(2), Is.True);
            Assert.That(run.AllCheckpointsPassed, Is.True);
         }
         finally
         {
            Object.DestroyImmediate(track);
         }
      }

      [Test]
      public void RunProgressAcceptsStrictOrderAndUniqueRings()
      {
         TrackDefinition track = CreateValid();
         var run = new TrackRunAggregate();
         run.ResetForTrack(track);

         Assert.That(run.IsCheckpointOpen(1), Is.True);
         Assert.That(run.IsCheckpointOpen(2), Is.False);
         Assert.That(run.PassCheckpoint(2), Is.False, "Чекпоинт 2 нельзя пройти раньше чекпоинта 1");
         Assert.That(run.PassCheckpoint(1), Is.True);
         Assert.That(run.IsCheckpointOpen(1), Is.False);
         Assert.That(run.IsCheckpointOpen(2), Is.True);
         Assert.That(run.PassCheckpoint(2), Is.True);
         Assert.That(run.AllCheckpointsPassed, Is.True);

         Assert.That(run.CollectRing(1), Is.True);
         Assert.That(run.CollectRing(1), Is.False, "Повторный сбор того же кольца не засчитывается");
         Assert.That(run.CollectedRings, Is.EqualTo(1));
         Object.DestroyImmediate(track);
      }

      [Test]
      public void FreeOrderModeAcceptsAnyOrderAndCompletesOnlyAfterFullSet()
      {
         TrackDefinition track = CreateValid();
         track.raceType = TrackRaceType.FreeOrderCheckpoints;
         track.checkpoints.Add(new TrackCheckpoint { order = 3, radius = 10f });
         var run = new TrackRunAggregate();
         run.ResetForTrack(track);

         try
         {
            Assert.That(run.IsCheckpointOpen(1), Is.True);
            Assert.That(run.IsCheckpointOpen(2), Is.True);
            Assert.That(run.IsCheckpointOpen(3), Is.True);
            Assert.That(run.AllCheckpointsPassed, Is.False);

            Assert.That(run.PassCheckpoint(3), Is.True);
            Assert.That(run.PassCheckpoint(3), Is.False, "Пройденный чекпоинт нельзя собрать повторно");
            Assert.That(run.IsCheckpointOpen(3), Is.False);
            Assert.That(run.AllCheckpointsPassed, Is.False);

            Assert.That(run.PassCheckpoint(1), Is.True);
            Assert.That(run.AllCheckpointsPassed, Is.False);
            Assert.That(run.PassCheckpoint(2), Is.True);
            Assert.That(run.AllCheckpointsPassed, Is.True);
         }
         finally
         {
            Object.DestroyImmediate(track);
         }
      }
   }
}
