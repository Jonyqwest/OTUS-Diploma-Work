using System.Collections.Generic;

namespace TwinWings.Domains.Track
{
   // Окно «догорания» кольца: отсчёт идёт от ПЕРВОГО касания (любого соперника).
   // Пока окно открыто, кольцо ещё не скрыто — каждый спортсмен может перехватить его ровно один раз.
   // Когда окно закрылось — кольцо исчезло для всех до рестарта заезда.
   public sealed class RingClaimWindow
   {
      private readonly HashSet<int> _claimedByRacer = new();
      private float _duration;
      private float _openTime;
      private bool _opened;
      private bool _hidden;

      public RingClaimWindow(float durationSeconds)
      {
         _duration = durationSeconds > 0f ? durationSeconds : 0.2f;
      }

      public bool IsOpenAt(float nowSeconds) => _opened && !_hidden && (nowSeconds - _openTime) < _duration;

      public bool TryClaim(int racerId, float nowSeconds)
      {
         if (!_opened)
         {
            _opened = true;
            _openTime = nowSeconds;
         }

         if (!IsOpenAt(nowSeconds))
         {
            _hidden = true;
            return false;
         }

         return _claimedByRacer.Add(racerId);
      }

      public void MarkHidden() => _hidden = true;

      public void Reset()
      {
         _claimedByRacer.Clear();
         _opened = false;
         _hidden = false;
         _openTime = 0f;
      }
   }
}
