using System;
using TwinWings.Data;

namespace TwinWings.Modes.Game.Race
{
   public enum RacePhase
   {
      Idle = 0,
      Countdown = 1,
      Running = 2,
      Finished = 3,
   }

   public sealed class RaceFinishResult
   {
      public int Place { get; }
      public int TotalRacers { get; }
      public float RaceTime { get; }
      public int TrackRings { get; }
      public int RewardRings { get; }
      public GhostTrackRecord PlayerRecord { get; set; }

      public RaceFinishResult(int place, int totalRacers, float raceTime, int trackRings, int rewardRings, GhostTrackRecord playerRecord)
      {
         Place = place;
         TotalRacers = totalRacers;
         RaceTime = raceTime;
         TrackRings = trackRings;
         RewardRings = rewardRings;
         PlayerRecord = playerRecord;
      }
   }

   // Сценарий гоночного режима: обратный отсчёт → гонка → настоящий финиш и награда.
   // Решение о завершении принимает только этот класс, а не агрегаты доменов.
   public sealed class RaceScenario
   {
      private readonly float _countdownSeconds;
      private readonly int _finishBaseReward;
      private readonly int _winBonus;
      private readonly int _podiumBonus;

      public RacePhase Phase { get; private set; } = RacePhase.Idle;
      public float CountdownRemaining { get; private set; }
      public float RaceTime { get; private set; }
      public RaceFinishResult LastResult { get; private set; }

      public event Action<int> CountdownNumberChanged;
      public event Action RaceStarted;
      public event Action<RaceFinishResult> RaceFinished;

      public RaceScenario(float countdownSeconds = 3f, int finishBaseReward = 10, int winBonus = 15, int podiumBonus = 5)
      {
         _countdownSeconds = Math.Max(0f, countdownSeconds);
         _finishBaseReward = Math.Max(0, finishBaseReward);
         _winBonus = Math.Max(0, winBonus);
         _podiumBonus = Math.Max(0, podiumBonus);
      }

      public void BeginCountdown()
      {
         LastResult = null;
         RaceTime = 0f;

         if (_countdownSeconds <= 0f)
         {
            EnterRunning();
            return;
         }

         Phase = RacePhase.Countdown;
         CountdownRemaining = _countdownSeconds;
         CountdownNumberChanged?.Invoke((int)Math.Ceiling(CountdownRemaining - 0.0001f));
      }

      public void Tick(float deltaTime)
      {
         if (deltaTime <= 0f)
            return;

         if (Phase == RacePhase.Countdown)
         {
            int before = (int)Math.Ceiling(CountdownRemaining - 0.0001f);
            CountdownRemaining -= deltaTime;
            if (CountdownRemaining <= 0f)
            {
               EnterRunning();
               return;
            }

            int after = (int)Math.Ceiling(CountdownRemaining - 0.0001f);
            if (after != before)
               CountdownNumberChanged?.Invoke(after);
         }
         else if (Phase == RacePhase.Running)
         {
            RaceTime += deltaTime;
         }
      }

      public bool TryFinishPlayer(int place, int totalRacers, int trackRings, GhostTrackRecord playerRecord)
      {
         // Финиш принимается только в активной гонке и строго один раз.
         if (Phase != RacePhase.Running)
            return false;

         int safePlace = place < 1 ? 1 : place;
         int safeTotal = totalRacers < safePlace ? safePlace : totalRacers;
         int reward = RaceRules.ComputeRewardRings(safePlace, _finishBaseReward, _winBonus, _podiumBonus);

         Phase = RacePhase.Finished;
         LastResult = new RaceFinishResult(safePlace, safeTotal, RaceTime, Math.Max(0, trackRings), reward, playerRecord);
         RaceFinished?.Invoke(LastResult);
         return true;
      }

      public void ResetToIdle()
      {
         Phase = RacePhase.Idle;
         CountdownRemaining = 0f;
         RaceTime = 0f;
         LastResult = null;
      }

      private void EnterRunning()
      {
         Phase = RacePhase.Running;
         CountdownRemaining = 0f;
         RaceTime = 0f;
         RaceStarted?.Invoke();
      }
   }
}
