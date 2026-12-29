using System;

namespace TwinWings.Data
{
   [Serializable]
   public sealed class GameProgress
   {
      public const int CurrentVersion = 1;

      public int Version = CurrentVersion;
      public WalletData Wallet;
   }

   [Serializable]
   public sealed class WalletData
   {
      public int Balance;
   }
}
