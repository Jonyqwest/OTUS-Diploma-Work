using System.Collections.Generic;
using NUnit.Framework;
using TwinWings.Data;
using TwinWings.Modes.Game.Race;
using TwinWings.Race;
using UnityEngine;

namespace TwinWings.Tests.EditMode
{
   public sealed class RaceLoopTests
   {
      [Test]
      public void CountdownCountsThreeTwoOneThenStartsAndAccumulatesRaceTime()
      {
         var numbers = new List<int>();
         int starts = 0;
         var s = new RaceScenario(3f);
         // Подписываемся на события напрямую без изменения свойств.
         s.CountdownNumberChanged += numbers.Add;
         s.RaceStarted += () => starts++;

         s.BeginCountdown();
         Assert.That(s.Phase, Is.EqualTo(RacePhase.Countdown));
         Assert.That(numbers, Is.EqualTo(new[] { 3 }));

         s.Tick(1.05f);
         s.Tick(1.0f);
         Assert.That(numbers, Is.EqualTo(new[] { 3, 2, 1 }));
         Assert.That(starts, Is.EqualTo(0));

         s.Tick(1.0f);
         Assert.That(s.Phase, Is.EqualTo(RacePhase.Running));
         Assert.That(starts, Is.EqualTo(1));
         s.Tick(0.5f);
         Assert.That(s.RaceTime, Is.EqualTo(0.5f).Within(0.0001f));
      }

      [Test]
      public void FinishIsAcceptedOnlyDuringRunningAndOnlyOnce()
      {
         var s = new RaceScenario(0f, 10, 15, 5);
         Assert.That(s.TryFinishPlayer(1, 5, 3, null), Is.False);

         s.BeginCountdown();
         Assert.That(s.Phase, Is.EqualTo(RacePhase.Running));
         Assert.That(s.TryFinishPlayer(1, 5, 3, null), Is.True);
         Assert.That(s.LastResult.RewardRings, Is.EqualTo(25));
         Assert.That(s.LastResult.TrackRings, Is.EqualTo(3));
         Assert.That(s.TryFinishPlayer(2, 5, 10, null), Is.False);
         Assert.That(s.LastResult.Place, Is.EqualTo(1));
      }

      [Test]
      public void PodiumAndOutsiderRewardsFollowRules()
      {
         Assert.That(RaceRules.ComputeRewardRings(2, 10, 15, 5), Is.EqualTo(15));
         Assert.That(RaceRules.ComputeRewardRings(3, 10, 15, 5), Is.EqualTo(15));
         Assert.That(RaceRules.ComputeRewardRings(4, 10, 15, 5), Is.EqualTo(10));
      }

      [Test]
      public void PlaceCountsOpponentsAhead()
      {
         int place = RaceRules.ComputePlace(0.5f, new List<float> { 0.7f, 0.6f, 0.1f, 0.5f });
         Assert.That(place, Is.EqualTo(3));
      }

      [Test]
      public void SlotSelectorFixedRoundRobinAndRandomBehavePerMode()
      {
         var track = ScriptableObject.CreateInstance<TrackDefinition>();
         for (int i = 0; i < 6; i++)
            track.spawnSlots.Add(new TrackSpawnSlot { slotIndex = i });

         var fixedSel = new PlayerStartSlotSelector(PlayerStartSlotMode.Fixed);
         Assert.That(fixedSel.SelectNextSlot(track, 2), Is.EqualTo(2));
         Assert.That(fixedSel.SelectNextSlot(track, 2), Is.EqualTo(2));

         var rr = new PlayerStartSlotSelector(PlayerStartSlotMode.RoundRobin);
         Assert.That(rr.SelectNextSlot(track, 0), Is.EqualTo(0));
         Assert.That(rr.SelectNextSlot(track, 0), Is.EqualTo(1));
         Assert.That(rr.SelectNextSlot(track, 1), Is.EqualTo(2));

         var rnd = new PlayerStartSlotSelector(PlayerStartSlotMode.Random, 7);
         int prev = rnd.SelectNextSlot(track, 3);
         for (int i = 0; i < 20; i++)
         {
            int next = rnd.SelectNextSlot(track, prev);
            Assert.That(next, Is.InRange(0, 5));
            Assert.That(next, Is.Not.EqualTo(prev));
            prev = next;
         }

         Object.DestroyImmediate(track);
      }

      [Test]
      public void RouteProgressEvaluatesFromStartTowardsFinish()
      {
         var track = ScriptableObject.CreateInstance<TrackDefinition>();
         track.spawnSlots.Add(new TrackSpawnSlot { slotIndex = 0, position = Vector3.zero });
         track.checkpoints.Add(new TrackCheckpoint { position = new Vector3(0f, 0f, 100f) });
         track.finishPosition = new Vector3(0f, 0f, 200f);

         float pStart = TrackRouteProgress.Evaluate(track, Vector3.zero);
         float pMid = TrackRouteProgress.Evaluate(track, new Vector3(0f, 0f, 100f));
         float pEnd = TrackRouteProgress.Evaluate(track, new Vector3(0f, 0f, 200f));

         Assert.That(pStart, Is.LessThan(0.05f));
         Assert.That(pMid, Is.EqualTo(0.5f).Within(0.05f));
         Assert.That(pEnd, Is.GreaterThan(0.99f));

         Object.DestroyImmediate(track);
      }

      [Test]
      public void FinishChannelSignalsAndClearsCleanly()
      {
         var input = new RaceTrackInput();
         Assert.That(input.TryConsumeFinish(), Is.False);
         input.PushFinish();
         Assert.That(input.TryConsumeFinish(), Is.True);
         Assert.That(input.TryConsumeFinish(), Is.False);
         input.PushFinish();
         input.Clear();
         Assert.That(input.TryConsumeFinish(), Is.False);
         input.PushFinishCrossing(3);
         Assert.That(input.TryConsumeFinishCrossing(out int id), Is.True);
         Assert.That(id, Is.EqualTo(3));
         input.PushFinishCrossing(4);
         input.Clear();
         Assert.That(input.TryConsumeFinishCrossing(out _), Is.False);
      }
   }
}
