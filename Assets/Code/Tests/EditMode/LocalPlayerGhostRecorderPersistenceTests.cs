using System.IO;
using NUnit.Framework;
using TwinWings.Data;
using TwinWings.Race;
using UnityEngine;

namespace TwinWings.Tests.EditMode
{
   public sealed class LocalPlayerGhostRecorderPersistenceTests
   {
      [Test]
      public void RunWithoutFinishIsDiscardedButFinishedRunIsSaved()
      {
         string root = Path.Combine(Path.GetTempPath(), "GhostPersistenceTests-" + System.Guid.NewGuid().ToString("N"));
         var targetGo = new GameObject("RecorderTarget");
         var recorderGo = new GameObject("Recorder");
         var track = ScriptableObject.CreateInstance<TrackDefinition>();
         track.trackId = "persistence-test";
         try
         {
            var store = new GhostTrackFileStore(root);
            var recorder = recorderGo.AddComponent<LocalPlayerGhostRecorder>();
            var profile = new GhostRacerProfile { displayName = "Test" };

            recorder.Begin(track, 0, profile, targetGo.transform, store);
            recorder.Tick(0.25f);
            string abortedPath = recorder.CompleteAndSave();

            Assert.That(abortedPath, Is.Null);
            Assert.That(recorder.IsRecording, Is.False);
            Assert.That(store.CountFilesForTrack(track.trackId), Is.EqualTo(0));

            recorder.Begin(track, 0, profile, targetGo.transform, store);
            recorder.Tick(0.25f);
            recorder.MarkFinishCrossing();
            recorder.Tick(0.25f);
            string finishedPath = recorder.CompleteAndSave();

            Assert.That(finishedPath, Is.Not.Null.And.Not.Empty);
            Assert.That(store.CountFilesForTrack(track.trackId), Is.EqualTo(1));
         }
         finally
         {
            if (recorderGo != null) Object.DestroyImmediate(recorderGo);
            if (targetGo != null) Object.DestroyImmediate(targetGo);
            if (track != null) Object.DestroyImmediate(track);
            if (Directory.Exists(root)) Directory.Delete(root, true);
         }
      }
   }
}
