using UnityEngine;

namespace TwinWings.Data
{
   [CreateAssetMenu(fileName = "GameConfig", menuName = "TwinWings/Game Config")]
   public sealed class GameConfig : ScriptableObject
   {
      public const string ResourcePath = "GameConfig";

      [Min(0)] public int StartBalance = 100;
      [Min(1)] public int RewardStep = 10;
      [Min(1)] public int SpendStep = 25;
   }
}
