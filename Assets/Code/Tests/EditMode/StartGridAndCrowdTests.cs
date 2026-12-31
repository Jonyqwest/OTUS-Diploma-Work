using System.Collections.Generic;
using NUnit.Framework;
using TwinWings.Data;
using TwinWings.Domains.Ghost;
using TwinWings.Modes.Game.Race;
using UnityEngine;

namespace TwinWings.Tests.EditMode
{
   public sealed class StartGridAndCrowdTests
   {
      [Test]
      public void GridBuildsFromCenterAlternatingLeftRightAndCheckerRows()
      {
         List<TrackSpawnSlot> slots = StartGridRules.GenerateSlots(Vector3.zero, Quaternion.identity, 21, 9, 2f, 6f);
         Assert.That(slots.Count, Is.EqualTo(21));
         Assert.That(slots[0].position.x, Is.EqualTo(0f).Within(0.001f));
         Assert.That(slots[1].position.x, Is.EqualTo(-2f).Within(0.001f));
         Assert.That(slots[2].position.x, Is.EqualTo(2f).Within(0.001f));
         Assert.That(slots[3].position.x, Is.EqualTo(-4f).Within(0.001f));
         Assert.That(slots[4].position.x, Is.EqualTo(4f).Within(0.001f));
         Assert.That(slots[0].position.z, Is.EqualTo(0f).Within(0.001f));

         Assert.That(slots[7].position.x, Is.EqualTo(-8f).Within(0.001f));
         Assert.That(slots[8].position.x, Is.EqualTo(8f).Within(0.001f));
         // Первый слот второго ряда (index 9 при ширине ряда 9): ряд назад на 6 м и шахматный сдвиг на полшага (+1 м).
         Assert.That(slots[9].position.z, Is.EqualTo(-6f).Within(0.001f));
         Assert.That(slots[9].position.x, Is.EqualTo(1f).Within(0.001f));
         // Третий ряд (index 18) снова без сдвига — настоящий шахматный порядок.
         Assert.That(slots[18].position.z, Is.EqualTo(-12f).Within(0.001f));
         Assert.That(slots[18].position.x, Is.EqualTo(0f).Within(0.001f));
      }

      [Test]
      public void ExplicitStartAnchorBuildsGridWithoutPreexistingSlots()
      {
         var track = ScriptableObject.CreateInstance<TrackDefinition>();
         track.maxGridSlots = 3;
         track.slotsPerRow = 3;
         track.columnSpacing = 2f;
         track.rowSpacing = 6f;
         Quaternion yaw = Quaternion.Euler(0f, 90f, 0f);
         Vector3 anchor = new Vector3(450f, 80f, -275f);
         track.spawnSlots.Clear();

         StartGridRules.PopulateTrackSlots(track, anchor, yaw);

         Assert.That(track.spawnSlots[0].position, Is.EqualTo(anchor));
         Assert.That(Vector3.Dot(track.spawnSlots[1].position - anchor, yaw * -Vector3.right), Is.EqualTo(2f).Within(0.001f));
         Object.DestroyImmediate(track);
      }

      [Test]
      public void NarrowTrackOfThreeSlotsKeepsCenteredPositions()
      {
         List<TrackSpawnSlot> slots = StartGridRules.GenerateSlots(new Vector3(10f, 0f, 5f), Quaternion.identity, 3, 10, 2f, 6f);
         Assert.That(slots.Count, Is.EqualTo(3));
         Assert.That(slots[0].position, Is.EqualTo(new Vector3(10f, 0f, 5f)));
         Assert.That(slots[1].position, Is.EqualTo(new Vector3(8f, 0f, 5f)));
         Assert.That(slots[2].position, Is.EqualTo(new Vector3(12f, 0f, 5f)));
      }

      [Test]
      public void PlayerSelectorStaysInFrontRowAndCrowdSeparatesRealFrontFromBotBackRows()
      {
         var track = ScriptableObject.CreateInstance<TrackDefinition>();
         track.trackId = "grid-test";
         track.trackVersion = 3;
         track.landscapeVersion = 1;
         track.slotsPerRow = 3;
         track.maxGridSlots = 6;
         StartGridRules.PopulateTrackSlots(track);

         List<int> front = StartGridRules.FrontRowSlots(track, 3);
         Assert.That(front, Is.EqualTo(new[] { 0, 1, 2 }));

         var sel = new PlayerStartSlotSelector(PlayerStartSlotMode.RoundRobin);
         Assert.That(sel.SelectNextSlot(front, 0), Is.EqualTo(0));
         Assert.That(sel.SelectNextSlot(front, 0), Is.EqualTo(1));
         Assert.That(sel.SelectNextSlot(front, 0), Is.EqualTo(2));
         Assert.That(sel.SelectNextSlot(front, 0), Is.EqualTo(0));

         // Одна реальная запись для слота 1 и одна для несуществующего тут слота 5 (не должна попасть во фронт без своего слота).
         var records = new List<GhostTrackRecord>
         {
            SyntheticGhostTrackFactory.Create(track, 1, 20f, "RealFront", 1100),
         };
         records[0].finishTime = 20f;
         records[0].profile.racerKey = "local-player";

         var roster = CrowdRosterBuilder.Build(track, records, playerSlotIndex: 0, slotsPerRow: 3,
            desiredBackRowBots: 3, targetDurationSeconds: 20f, randomSeed: 4);

         Assert.That(roster.Exists(a => a.Record != null && a.Record.profile.racerKey == "local-player"), Is.True);
         foreach (GhostSlotAssignment a in roster)
         {
            Assert.That(a.SlotIndex, Is.Not.EqualTo(0), "Слот игрока не занят соперниками");
            if (a.Record.profile.racerKey == "local-player")
               Assert.That(a.SlotIndex, Is.EqualTo(1), "Реальная запись стоит строго в своём слоте 1");
            else
            {
               Assert.That(a.SlotIndex, Is.GreaterThanOrEqualTo(3), "Боты массовки идут только за пределами первого ряда");
               Assert.That(a.Record.recordedSpawnSlotIndex, Is.EqualTo(a.SlotIndex), "У бота его родной recordedSpawnSlotIndex");
            }
         }

         Object.DestroyImmediate(track);
      }
   }
}
