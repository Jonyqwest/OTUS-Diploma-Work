namespace TwinWings.Core
{
   public readonly struct Signal
   {
   }

   public sealed class InputChannel<TPayload> where TPayload : struct
   {
      private bool _has;
      private TPayload _payload;

      public bool Any => _has;

      public void Publish(in TPayload payload)
      {
         _has = true;
         _payload = payload;
      }

      public bool TryGet(out TPayload payload)
      {
         payload = _has ? _payload : default;
         return _has;
      }

      public bool TryConsume(out TPayload payload)
      {
         if (!TryGet(out payload))
            return false;

         _has = false;
         return true;
      }

      public void Clear() => _has = false;
   }
}
