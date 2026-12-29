namespace TwinWings.Race
{
   public readonly struct RingPickupSignal
   {
      public readonly int RingId;
      public readonly int RacerId;
      public readonly bool IsLocalPlayer;

      public RingPickupSignal(int ringId, int racerId, bool isLocalPlayer)
      {
         RingId = ringId;
         RacerId = racerId;
         IsLocalPlayer = isLocalPlayer;
      }
   }
}
