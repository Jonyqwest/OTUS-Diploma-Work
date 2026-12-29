using TwinWings.Core;

namespace TwinWings.Race
{
   // Каналы сырых сигналов триггеров трассы (паттерн канала намерений/сигналов из канона).
   public interface IRaceTrackInput
   {
      void PushCheckpoint(int order);
      void PushRing(int ringId);
      bool TryConsumeCheckpoint(out int order);
      bool TryConsumeRing(out int ringId);
      void Clear();
   }

   public sealed class RaceTrackInput : IRaceTrackInput
   {
      private readonly InputChannel<int> _checkpoints = new();
      private readonly InputChannel<int> _rings = new();

      public void PushCheckpoint(int order) => _checkpoints.Publish(order);
      public void PushRing(int ringId) => _rings.Publish(ringId);
      public bool TryConsumeCheckpoint(out int order) => _checkpoints.TryConsume(out order);
      public bool TryConsumeRing(out int ringId) => _rings.TryConsume(out ringId);

      public void Clear()
      {
         _checkpoints.Clear();
         _rings.Clear();
      }
   }
}
