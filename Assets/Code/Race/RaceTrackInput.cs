using TwinWings.Core;

namespace TwinWings.Race
{
   // Каналы сырых сигналов триггеров трассы (паттерн канала намерений/сигналов из канона).
   public interface IRaceTrackInput
   {
      void PushCheckpoint(int order);
      void PushRing(int ringId);
      void PushRingPickup(RingPickupSignal signal);
      bool TryConsumeCheckpoint(out int order);
      bool TryConsumeRing(out int ringId);
      bool TryConsumeRingPickup(out RingPickupSignal signal);
      void PushFinish();
      bool TryConsumeFinish();
      void PushFinishCrossing(int racerId);
      bool TryConsumeFinishCrossing(out int racerId);
      void Clear();
   }

   public sealed class RaceTrackInput : IRaceTrackInput
   {
      private readonly InputChannel<int> _checkpoints = new();
      private readonly InputChannel<int> _rings = new();
      private readonly InputChannel<RingPickupSignal> _ringPickups = new();
      private readonly InputChannel<bool> _finish = new();
      private readonly InputChannel<int> _finishCrossings = new();

      public void PushCheckpoint(int order) => _checkpoints.Publish(order);
      public void PushRing(int ringId) => _rings.Publish(ringId);
      public void PushRingPickup(RingPickupSignal signal) => _ringPickups.Publish(signal);
      public bool TryConsumeCheckpoint(out int order) => _checkpoints.TryConsume(out order);
      public bool TryConsumeRing(out int ringId) => _rings.TryConsume(out ringId);
      public bool TryConsumeRingPickup(out RingPickupSignal signal) => _ringPickups.TryConsume(out signal);
      public void PushFinish() => _finish.Publish(true);
      public void PushFinishCrossing(int racerId) => _finishCrossings.Publish(racerId);
      public bool TryConsumeFinishCrossing(out int racerId) => _finishCrossings.TryConsume(out racerId);
      public bool TryConsumeFinish()
      {
         bool any = false;
         while (_finish.TryConsume(out _))
            any = true;
         return any;
      }

      public void Clear()
      {
         _checkpoints.Clear();
         _rings.Clear();
         _ringPickups.Clear();
         _finish.Clear();
         _finishCrossings.Clear();
      }
   }
}
