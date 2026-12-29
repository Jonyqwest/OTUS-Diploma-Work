using System;
using System.Collections.Generic;

namespace TwinWings.Domains.Track
{
   public interface IRingCompetition
   {
      void Reset();
      bool RecordPickup(int racerId, int ringId);
      int GetCount(int racerId);
      IReadOnlyList<RacerRingScore> GetStandings();
   }

   public readonly struct RacerRingScore
   {
      public readonly int RacerId;
      public readonly int Count;

      public RacerRingScore(int racerId, int count)
      {
         RacerId = racerId;
         Count = count;
      }
   }

   // Таблица колец участников гонки: один и тот же спортсмен не может набрать одно кольцо дважды,
   // но разные соперники (Хара и фантомы) собирают кольца НЕЗАВИСИМО друг от друга.
   public sealed class RingCompetition : IRingCompetition
   {
      private readonly Dictionary<int, HashSet<int>> _ringsByRacer = new();

      public void Reset() => _ringsByRacer.Clear();

      public bool RecordPickup(int racerId, int ringId)
      {
         if (!_ringsByRacer.TryGetValue(racerId, out HashSet<int> set))
         {
            set = new HashSet<int>();
            _ringsByRacer[racerId] = set;
         }

         return set.Add(ringId);
      }

      public int GetCount(int racerId) =>
         _ringsByRacer.TryGetValue(racerId, out HashSet<int> set) ? set.Count : 0;

      public IReadOnlyList<RacerRingScore> GetStandings()
      {
         var list = new List<RacerRingScore>(_ringsByRacer.Count);
         foreach (KeyValuePair<int, HashSet<int>> pair in _ringsByRacer)
            list.Add(new RacerRingScore(pair.Key, pair.Value.Count));

         list.Sort((a, b) =>
         {
            int byCount = b.Count.CompareTo(a.Count);
            return byCount != 0 ? byCount : a.RacerId.CompareTo(b.RacerId);
         });
         return list;
      }
   }
}
