using System;

namespace TwinWings.Data
{
   [Serializable]
   public sealed class GameProgress
   {
      public const int CurrentVersion = 1;

      public int Version = CurrentVersion;
      public MetaProgressData MetaProgress;
   }

   [Serializable]
   public sealed class MetaProgressData
   {
      public int Balance;
      public int RunSpeedLevel;
      public int FlySpeedLevel;
      public int RampLevel;
      public int ControlLevel;
      public int CompletedMissions;
   }
}
