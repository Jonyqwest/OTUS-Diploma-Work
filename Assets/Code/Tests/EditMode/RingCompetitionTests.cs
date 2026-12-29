using NUnit.Framework;
using TwinWings.Domains.Track;

namespace TwinWings.Tests
{
   public sealed class RingCompetitionTests
   {
      [Test]
      public void PlayerAndGhostCollectSameRingIndependentlyAndDeduplicateOwnRings()
      {
         var competition = new RingCompetition();
         competition.Reset();

         Assert.That(competition.RecordPickup(racerId: 0, ringId: 5), Is.True, "Игрок собирает кольцо");
         Assert.That(competition.RecordPickup(racerId: 1, ringId: 5), Is.True, "Фантом 1 тоже собирает это же кольцо");
         Assert.That(competition.RecordPickup(racerId: 1, ringId: 5), Is.False, "Но не может собрать его повторно");
         Assert.That(competition.GetCount(0), Is.EqualTo(1));
         Assert.That(competition.GetCount(1), Is.EqualTo(1));
      }

      [Test]
      public void StandingsSortedByRingCountDescending()
      {
         var competition = new RingCompetition();
         competition.RecordPickup(2, 1);
         competition.RecordPickup(2, 2);
         competition.RecordPickup(2, 3);
         competition.RecordPickup(0, 1);
         competition.RecordPickup(1, 7);

         var standings = competition.GetStandings();
         Assert.That(standings[0].RacerId, Is.EqualTo(2));
         Assert.That(standings[0].Count, Is.EqualTo(3));
         Assert.That(standings[1].Count, Is.EqualTo(1));

         competition.Reset();
         Assert.That(competition.GetStandings().Count, Is.EqualTo(0));
      }
   }
}
