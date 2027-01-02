using NUnit.Framework;
using TwinWings.Data;
using TwinWings.Domains.Ghost;
using UnityEngine;

namespace TwinWings.Tests.EditMode
{
   public sealed class GhostTrackRecorderTests
   {
      private TrackDefinition _track;

      [SetUp]
      public void SetUp()
      {
         _track = ScriptableObject.CreateInstance<TrackDefinition>();
         _track.trackId = "test-track";
         _track.trackVersion = 3;
         _track.landscapeVersion = 2;
      }

      [Test]
      public void SampleRateAndTrackIdentityAreStoredInsideRecord()
      {
         var recorder = new GhostTrackRecorder();
         recorder.Begin(_track, 4, new GhostRacerProfile { displayName = "Hara" });
         recorder.Capture(0f, Vector3.zero, Quaternion.identity);
         GhostTrackRecord record = recorder.Complete(1f, Vector3.forward, Quaternion.identity);

         Assert.That(record.schemaVersion, Is.EqualTo(4));
         Assert.That(record.coordinateSpace, Is.EqualTo(GhostCoordinateSpace.World));
         Assert.That(record.sampleInterval, Is.EqualTo(0.05f).Within(0.0001f));
         Assert.That(record.sampleRateHz, Is.EqualTo(20f).Within(0.001f));
         Assert.That(record.recordedSpawnSlotIndex, Is.EqualTo(4));
         Assert.That(record.trackVersion, Is.EqualTo(3));
         Assert.That(record.landscapeVersion, Is.EqualTo(2));
         Assert.That(record.raceType, Is.EqualTo(_track.raceType));
         Assert.That(record.recordId, Is.Not.Null.And.Not.Empty);
      }

      [Test]
      public void ExplicitSlotReferenceFlagIsStoredInSpawnLocalRecord()
      {
         var recorder = new GhostTrackRecorder();
         recorder.Begin(_track, 2, new GhostRacerProfile(), GhostCoordinateSpace.SpawnLocal, positionRelativeToSlot: true);
         GhostTrackRecord record = recorder.Complete(0.2f, new Vector3(0f, 1.1f, 0f), Quaternion.identity);

         Assert.That(record.coordinateSpace, Is.EqualTo(GhostCoordinateSpace.SpawnLocal));
         Assert.That(record.positionRelativeToSlot, Is.True);
      }

      [Test]
      public void FixedSampleGridIsIndependentOfRenderedFrameRate()
      {
         GhostTrackRecord highFps = RecordOneSecond(1f / 120f);
         GhostTrackRecord lowFps = RecordOneSecond(1f / 30f);

         Assert.That(highFps.frames.Count, Is.EqualTo(21).Within(1));
         Assert.That(lowFps.frames.Count, Is.EqualTo(21).Within(1));
         Assert.That(Mathf.Abs(highFps.frames.Count - lowFps.frames.Count), Is.LessThanOrEqualTo(1));
         Assert.That(highFps.duration, Is.EqualTo(1f).Within(0.001f));
         Assert.That(lowFps.duration, Is.EqualTo(1f).Within(0.001f));
      }

      [Test]
      public void AnimationEventAddsExactExtraPoseKeyWithoutShiftingFixedGrid()
      {
         var recorder = new GhostTrackRecorder();
         recorder.Begin(_track, 0, null);
         recorder.Capture(0f, Vector3.zero, Quaternion.identity);
         recorder.Capture(0.02f, Vector3.zero, Quaternion.identity);
         recorder.CaptureAnimationEvent(0.025f, "Jump", new Vector3(1f, 2f, 3f), Quaternion.identity, 7);
         recorder.Capture(0.05f, Vector3.forward, Quaternion.identity);

         Assert.That(recorder.FrameCount, Is.EqualTo(3));
         Assert.That(recorder.EventCount, Is.EqualTo(1));
         Assert.That(recorder.Recording.frames[1].time, Is.EqualTo(0.025f).Within(0.0001f));
         Assert.That(recorder.Recording.frames[1].position, Is.EqualTo(new Vector3(1f, 2f, 3f)));
         Assert.That(recorder.Recording.frames[2].time, Is.EqualTo(0.05f).Within(0.0001f));
         Assert.That(recorder.Recording.animEvents[0].animId, Is.EqualTo("Jump"));
         Assert.That(recorder.Recording.animEvents[0].actionId, Is.EqualTo(7));
      }

      [Test]
      public void CompleteWritesFinalFrameAtRealFinishTimeAndCannotBeCalledTwice()
      {
         var recorder = new GhostTrackRecorder();
         recorder.Begin(_track, 0, null);
         recorder.Capture(0f, Vector3.zero, Quaternion.identity);
         recorder.Capture(0.5f, Vector3.forward, Quaternion.identity);
         GhostTrackRecord record = recorder.Complete(1.234f, Vector3.forward * 2f, Quaternion.identity);

         Assert.That(record.duration, Is.EqualTo(1.234f).Within(0.0001f));
         Assert.That(record.frames[record.frames.Count - 1].time, Is.EqualTo(1.234f).Within(0.0001f));
         Assert.That(record.profile.bestTimeOnTrack, Is.EqualTo(1.234f).Within(0.0001f));
         Assert.That(recorder.IsRecording, Is.False);
         Assert.That(recorder.Complete(2f, Vector3.zero, Quaternion.identity), Is.Null);
      }

      [Test]
      public void RecorderStoresSelectedRaceMode()
      {
         _track.raceType = TrackRaceType.FreeOrderCheckpoints;
         var recorder = new GhostTrackRecorder();
         recorder.Begin(_track, 0, null);

         GhostTrackRecord record = recorder.Complete(1f, Vector3.forward, Quaternion.identity);

         Assert.That(record.raceType, Is.EqualTo(TrackRaceType.FreeOrderCheckpoints));
      }

      [Test]
      public void DiscardDropsUnfinishedRun()
      {
         var recorder = new GhostTrackRecorder();
         recorder.Begin(_track, 0, null);
         recorder.Capture(0f, Vector3.zero, Quaternion.identity);
         recorder.Discard();

         Assert.That(recorder.IsRecording, Is.False);
         Assert.That(recorder.FrameCount, Is.EqualTo(0));
         Assert.That(recorder.Complete(1f, Vector3.zero, Quaternion.identity), Is.Null);
      }

      private GhostTrackRecord RecordOneSecond(float frameDelta)
      {
         var recorder = new GhostTrackRecorder();
         recorder.Begin(_track, 0, null);
         recorder.Capture(0f, Vector3.zero, Quaternion.identity);
         for (float t = frameDelta; t < 1f; t += frameDelta)
            recorder.Capture(t, new Vector3(0f, 0f, t), Quaternion.identity);
         return recorder.Complete(1f, Vector3.forward, Quaternion.identity);
      }
   }
}
