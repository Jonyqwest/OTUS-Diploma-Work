using TwinWings.Core;
using TwinWings.Domains.Track;
using TwinWings.Systems;
using UnityEngine;

namespace TwinWings.Race
{
   // Система доменов: переводит сигналы триггеров из канала в методы модели прогресса заезда.
   public sealed class RaceTrackRuntimeSystem : ModeSystem
   {
      private readonly IRaceTrackInput _input;
      private readonly ITrackRun _trackRun;

      public RaceTrackRuntimeSystem(IRaceTrackInput input, ITrackRun trackRun)
      {
         _input = input;
         _trackRun = trackRun;
      }

      public override void Run()
      {
         _trackRun.Tick(Time.deltaTime);

         while (_input.TryConsumeCheckpoint(out int order))
            _trackRun.PassCheckpoint(order);

         while (_input.TryConsumeRing(out int ringId))
            _trackRun.CollectRing(ringId);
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
