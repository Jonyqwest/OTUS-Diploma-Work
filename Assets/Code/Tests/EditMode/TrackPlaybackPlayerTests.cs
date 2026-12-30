using TwinWings.Data;
using TwinWings.Domains.Ghost;
using NUnit.Framework;
using UnityEngine;

namespace TwinWings.Tests
{
   public sealed class TrackPlaybackPlayerTests
   {
      private static GhostTrackRecord MakeTrack(float duration = 2f)
      {
         return new GhostTrackRecord
         {
            recordId = "r1",
            duration = duration,
            frames =
            {
               new TrackPoseKey { time = 0f, position = new Vector3(0f, 0f, 0f), rotation = Quaternion.identity },
               new TrackPoseKey { time = duration * 0.5f, position = new Vector3(10f, 0f, 0f), rotation = Quaternion.identity },
               new TrackPoseKey { time = duration, position = new Vector3(20f, 0f, 0f), rotation = Quaternion.identity },
            }
         };
      }

      [Test]
      public void NormalPlaybackInterpolatesPositionByCursor()
      {
         var p = new TrackPlaybackPlayer(MakeTrack(2f));
         p.Tick(0.5f);
         Assert.That(p.SamplePose(out Vector3 pos, out _), Is.True);
         Assert.That(pos.x, Is.EqualTo(5f).Within(0.001f));
      }

      [Test]
      public void PauseFreezesCursorWhileRaceTimeGoesAndResumeContinuesFromSameFrame()
      {
         var p = new TrackPlaybackPlayer(MakeTrack(2f));
         p.AddPauseEffect("stun1", 10f);
         p.Tick(1f);

         Assert.That(p.CursorTime, Is.EqualTo(0f));
         Assert.That(p.ElapsedRaceTime, Is.EqualTo(1f).Within(0.001f));
         Assert.That(p.EffectivePlaybackRate, Is.EqualTo(0f));

         p.RemoveEffect("stun1");
         p.Tick(0.25f);
         Assert.That(p.CursorTime, Is.EqualTo(0.25f).Within(0.001f));
      }

      [Test]
      public void PauseAutoExpiresInRealRaceTimeAndDoesNotEraseActiveSlowEffect()
      {
         var p = new TrackPlaybackPlayer(MakeTrack(10f));
         p.AddTimeScaleEffect("slow1", 0.5f, 5f);
         p.AddPauseEffect("stun1", 0.5f);

         p.Tick(0.5f); // стан длится на этот тик — курсор стоял; после тика стан истёк
         Assert.That(p.CursorTime, Is.EqualTo(0f).Within(0.001f));

         // Стан истёк, но замедление slow1 ещё живо — скорость должна остаться 0.5, а не стать 1.0!
         Assert.That(p.EffectivePlaybackRate, Is.EqualTo(0.5f).Within(0.001f));
         p.Tick(1f);
         Assert.That(p.CursorTime, Is.EqualTo(0.5f).Within(0.001f));
      }

      [Test]
      public void StunPenalizesRealFinishTimeAndFinishedCursorStops()
      {
         var p = new TrackPlaybackPlayer(MakeTrack(1f));
         p.Tick(0.4f); // проиграно 0.4 с трека

         p.AddPauseEffect("stun", 0.6f);
         p.Tick(0.6f); // стан 0.6 с реального времени, курсор стоял
         Assert.That(p.IsFinished, Is.False);

         // после снятия стана осталось доиграть 0.6 с записи → финиш должен наступить при 0.4 + 0.6 + 0.6 = 1.6 с
         p.Tick(0.6f);
         Assert.That(p.IsFinished, Is.True);
         Assert.That(p.FinishedRaceTime, Is.EqualTo(1.6f).Within(0.001f));

         p.Tick(5f); // повторные тики после финиша время финиша не меняют
         Assert.That(p.FinishedRaceTime, Is.EqualTo(1.6f).Within(0.001f));
         Assert.That(p.CursorTime, Is.EqualTo(1f).Within(0.001f));
      }

      [Test]
      public void TimeScaleSpeedUpReachesFinishEarlierInRealTime()
      {
         var p = new TrackPlaybackPlayer(MakeTrack(2f));
         p.AddTimeScaleEffect("speedup", 2f, 10f);
         p.Tick(1f);
         Assert.That(p.IsFinished, Is.True);
         Assert.That(p.FinishedRaceTime, Is.EqualTo(1f).Within(0.001f));
      }
   }
}
