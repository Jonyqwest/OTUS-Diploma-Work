using System;

namespace TwinWings.Data
{
   [Serializable]
   public sealed class WingTuningData
   {
      public float MaxRunSpeed = 15f;
      public float MaxFlySpeed = 40f;
      public float FlightTimeToMaxSpeed = 40f;
      public float SteeringSpeed = 35f;
   }

   [Serializable]
   public struct UpgradeLevels
   {
      public int RunSpeed;
      public int FlySpeed;
      public int Ramp;
      public int Control;
   }
}
