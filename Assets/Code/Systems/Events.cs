namespace TwinWings.Systems
{
   public readonly struct MetaChangedFact
   {
      public readonly int Balance;
      public readonly int Delta;

      public MetaChangedFact(int balance, int delta)
      {
         Balance = balance;
         Delta = delta;
      }
   }
}
