namespace TwinWings.Systems
{
   public readonly struct WalletChangedFact
   {
      public readonly int Balance;
      public readonly int Delta;

      public WalletChangedFact(int balance, int delta)
      {
         Balance = balance;
         Delta = delta;
      }
   }
}
