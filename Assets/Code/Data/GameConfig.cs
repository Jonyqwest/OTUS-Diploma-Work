using UnityEngine;

namespace TwinWings.Data
{
   [CreateAssetMenu(fileName = "GameConfig", menuName = "TwinWings/Game Config")]
   public sealed class GameConfig : ScriptableObject
   {
      public const string ResourcePath = "GameConfig";

      [Header("Кошелёк колечек (нимбиков)")]
      [Min(0)] public int StartBalance = 100;
      [Min(1)] public int RewardStep = 10;
      [Min(1)] public int SpendStep = 25;

      [Header("Эволюция моторики крыльев")]
      [Min(1)] public int UpgradeMaxLevel = 5;
      [Min(1)] public int UpgradeBasePrice = 10;
      [Range(0f, 1f)] public float RunSpeedBonusPerLevel = 0.08f;
      [Range(0f, 1f)] public float FlySpeedBonusPerLevel = 0.08f;
      [Range(0f, 1f)] public float RampBonusPerLevel = 0.12f;
      [Range(0f, 1f)] public float ControlBonusPerLevel = 0.08f;

      [Header("Упругость фантомов при толкании (отступ от линии плеера)")]
      [Min(0.1f)] public float GhostRailStiffness = 10f;
      [Min(0f)] public float GhostRailDamping = 5.2f;
      [Min(1f)] public float GhostRailMaxOffset = 10f;
      [Min(1f)] public float GhostRailMaxPushVelocity = 80f;

      [Header("Сияние крыльев (время пребывания на Земле)")]
      [Min(1f)] public float MaxRadiance = 100f;
      [Min(0f)] public float RadianceDecayPerSecond = 2f;
      [Min(0f)] public float RadiancePerCheckpoint = 8f;
      [Min(1)] public int RingsForMissionFinish = 15;
   }
}
