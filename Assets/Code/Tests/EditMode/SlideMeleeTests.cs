using System.Collections.Generic;
using NUnit.Framework;
using TwinWings.Data;
using TwinWings.Domains.Ghost;
using UnityEngine;

namespace TwinWings.Tests
{
   public sealed class SlideMeleeTests
   {
      [TestCase(true, false, true, TestName = "SlideHitsStandingTarget")]
      [TestCase(true, true, false, TestName = "TwoSlidesCancelEachOther")]
      [TestCase(false, false, false, TestName = "StandingAttackerCannotHit")]
      [TestCase(false, true, false, TestName = "SlidingVictimIsNotHitByStandingAttacker")]
      public void HitRule(bool attackerSliding, bool victimSliding, bool expected)
      {
         Assert.That(SlideMeleeRules.CanHit(attackerSliding, victimSliding), Is.EqualTo(expected));
      }

      [Test]
      public void PlaybackOpensAndClosesRecordedSlideWindow()
      {
         var player = new TrackPlaybackPlayer(MakeRecord(withSlideEvents: true));
         player.Tick(0.2f);
         Assert.That(player.IsSliding, Is.False);

         player.Tick(0.1f);
         Assert.That(player.IsSliding, Is.True);

         player.Tick(0.45f);
         Assert.That(player.IsSliding, Is.False);
      }

      [Test]
      public void PauseFreezesCursorAndDoesNotAdvanceSlideWindow()
      {
         var player = new TrackPlaybackPlayer(MakeRecord(withSlideEvents: true)) { UnfreezeRampDuration = 0f };
         player.Tick(0.3f);
         player.AddPauseEffect("stun", 1f);
         player.Tick(1f);

         Assert.That(player.CursorTime, Is.EqualTo(0.3f).Within(0.0001f));
         Assert.That(player.IsSliding, Is.True);

         player.Tick(0.6f);
         Assert.That(player.IsSliding, Is.False);
      }

      [Test]
      public void OldRecordWithoutSlideEventsNeverEntersSlide()
      {
         var player = new TrackPlaybackPlayer(MakeRecord(withSlideEvents: false));
         player.Tick(1f);
         Assert.That(player.IsSliding, Is.False);
      }

      [Test]
      public void UnclosedSlideCannotLeakBeyondFinishedRecord()
      {
         GhostTrackRecord record = MakeRecord(withSlideEvents: false);
         record.duration = 0.5f;
         record.finishTime = 0.5f;
         record.animEvents.Add(new GhostAnimEvent { time = 0.2f, animId = GhostAnimIds.SlideStart });
         var player = new TrackPlaybackPlayer(record);

         player.Tick(0.6f);

         Assert.That(player.IsFinished, Is.True);
         Assert.That(player.IsSliding, Is.False);
      }

      private static GhostTrackRecord MakeRecord(bool withSlideEvents)
      {
         var record = new GhostTrackRecord
         {
            duration = 2f,
            finishTime = 2f,
            frames = new List<TrackPoseKey>
            {
               new TrackPoseKey { time = 0f, position = Vector3.zero, rotation = Quaternion.identity },
               new TrackPoseKey { time = 2f, position = Vector3.forward * 10f, rotation = Quaternion.identity },
            },
         };

         if (withSlideEvents)
         {
            record.animEvents.Add(new GhostAnimEvent { time = 0.25f, animId = GhostAnimIds.SlideStart });
            record.animEvents.Add(new GhostAnimEvent { time = 0.75f, animId = GhostAnimIds.SlideEnd });
         }

         return record;
      }
   }
}
