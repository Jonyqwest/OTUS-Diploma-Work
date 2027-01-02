namespace Core.Character.Surface
{
   public readonly struct SurfaceSample
   {
      public readonly SurfaceType Type;
      public readonly float SpeedMultiplier;
      public readonly float AccelerationMultiplier;
      public readonly float BrakingMultiplier;
      public readonly float SteeringMultiplier;

      public SurfaceSample(
         SurfaceType type,
         float speedMultiplier,
         float accelerationMultiplier,
         float brakingMultiplier,
         float steeringMultiplier)
      {
         Type = type;
         SpeedMultiplier = speedMultiplier;
         AccelerationMultiplier = accelerationMultiplier;
         BrakingMultiplier = brakingMultiplier;
         SteeringMultiplier = steeringMultiplier;
      }

      public static SurfaceSample Default => new SurfaceSample(SurfaceType.Unknown, 1f, 1f, 1f, 1f);
   }
}
