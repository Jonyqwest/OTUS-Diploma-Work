using NUnit.Framework;
using TwinWings.Data;
using TwinWings.Domains.Ghost;
using UnityEngine;

namespace TwinWings.Tests.EditMode
{
   public sealed class PostFinishPlaybackTests
   {
      private static GhostTrackRecord MakeRecordWithTail()
      {
         var r = new GhostTrackRecord { duration = 6f, finishTime = 4f };
         for (int i = 0; i <= 60; i++)
         {
            float t = i * 0.1f;
            r.frames.Add(new TrackPoseKey { time = t, position = new Vector3(0f, 0f, t * 10f), rotation = Quaternion.identity });
         }
         return r;
      }

      [Test]
      public void PlayerRecordsCrossingTimeAtFinishButKeepsPlayingTail()
      {
         var p = new TrackPlaybackPlayer(MakeRecordWithTail());
         for (int i = 0; i < 240; i++)
            p.Tick(1f / 60f); // 4 секунды реального времени

         Assert.That(p.HasCrossedFinish, Is.True);
         Assert.That(p.IsFinished, Is.False, "Конец всего файла (выбегание) ещё не достигнут");
         Assert.That(p.FinishedRaceTime, Is.EqualTo(4f).Within(0.001f));

         float zAtCross = p.SamplePose(out Vector3 posAtCross, out _) ? posAtCross.z : 0f;
         for (int i = 0; i < 120; i++)
            p.Tick(1f / 60f); // ещё 2 секунды хвоста

         Assert.That(p.IsFinished, Is.True);
         Assert.That(p.FinishedRaceTime, Is.EqualTo(4f).Within(0.001f), "Время финиша не перезаписывается концом хвоста");
         Assert.That(p.SamplePose(out Vector3 endPos, out _), Is.True);
         Assert.That(endPos.z, Is.GreaterThan(zAtCross + 15f), "Фантом продолжил движение после пересечения финиша");
      }

      [Test]
      public void StunShiftsCrossingTimeButCursorStillPlaysTailAfterwards()
      {
         var p = new TrackPlaybackPlayer(MakeRecordWithTail()) { UnfreezeRampDuration = 0f };
         p.Tick(1f);
         p.AddPauseEffect("stun", 1f);
         p.Tick(1f); // стун: курсор стоит на 1 с
         Assert.That(p.HasCrossedFinish, Is.False);

         for (int i = 0; i < 180; i++)
            p.Tick(1f / 60f); // ещё 3 с движения → курсор на 4 с финиша при реальном времени ~5 с

         Assert.That(p.HasCrossedFinish, Is.True);
         Assert.That(p.FinishedRaceTime, Is.EqualTo(5f).Within(0.01f));

         for (int i = 0; i < 120; i++)
            p.Tick(1f / 60f); // хвост доигрывается

         Assert.That(p.IsFinished, Is.True);
         Assert.That(p.FinishedRaceTime, Is.EqualTo(5f).Within(0.01f));
      }

      [Test]
      public void RecorderStoresCrossingTimeSeparatelyFromFullRecordDuration()
      {
         var track = ScriptableObject.CreateInstance<TrackDefinition>();
         track.trackId = "tail-test";
         var recorder = new GhostTrackRecorder();
         recorder.Begin(track, 0, new GhostRacerProfile());
         recorder.Capture(0f, Vector3.zero, Quaternion.identity);
         recorder.Capture(1.95f, Vector3.forward * 20f, Quaternion.identity);
         recorder.MarkFinishCrossing(2.0f);
         recorder.Capture(4.5f, Vector3.forward * 50f, Quaternion.identity);
         GhostTrackRecord rec = recorder.Complete(6.0f, Vector3.forward * 60f, Quaternion.identity);

         Assert.That(rec.finishTime, Is.EqualTo(2.0f).Within(0.001f));
         Assert.That(rec.duration, Is.EqualTo(6.0f).Within(0.001f));
         Assert.That(rec.profile.bestTimeOnTrack, Is.EqualTo(2.0f).Within(0.001f));
         Assert.That(rec.frames[rec.frames.Count - 1].time, Is.EqualTo(6.0f).Within(0.001f));

         Object.DestroyImmediate(track);
      }
   }
}
