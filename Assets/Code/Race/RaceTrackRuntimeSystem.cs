using TwinWings.Core;
using TwinWings.Domains.Track;
using TwinWings.Systems;
using UnityEngine;

namespace TwinWings.Race
{
   // Система доменов: переводит сигналы триггеров из каналов в методы моделей заезда и таблицы колец.
   public sealed class RaceTrackRuntimeSystem : ModeSystem
   {
      private readonly IRaceTrackInput _input;
      private readonly ITrackRun _trackRun;
      private readonly IRingCompetition _ringCompetition;

      public RaceTrackRuntimeSystem(IRaceTrackInput input, ITrackRun trackRun, IRingCompetition ringCompetition)
      {
         _input = input;
         _trackRun = trackRun;
         _ringCompetition = ringCompetition;
      }

      public override void Run()
      {
         _trackRun.Tick(Time.deltaTime);

         while (_input.TryConsumeCheckpoint(out int order))
            _trackRun.PassCheckpoint(order);

         while (_input.TryConsumeRing(out int ringId))
         {
            _trackRun.CollectRing(ringId);
            _ringCompetition.RecordPickup(0, ringId);
         }

         while (_input.TryConsumeRingPickup(out RingPickupSignal signal))
         {
            _ringCompetition.RecordPickup(signal.RacerId, signal.RingId);
            if (signal.IsLocalPlayer)
               _trackRun.CollectRing(signal.RingId);
         }
      }
   }

   public sealed class RaceTrackModule : IFeatureModule
   {
      public void Install(ModeFeature feature)
      {
         feature.AddSystem<RaceTrackRuntimeSystem>(FrameStage.Domains);
      }
   }
}
