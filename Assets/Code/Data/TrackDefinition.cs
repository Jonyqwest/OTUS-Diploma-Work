using System;
using System.Collections.Generic;
using UnityEngine;

namespace TwinWings.Data
{
   [Serializable]
   public struct TrackSpawnSlot
   {
      public int slotIndex;
      public Vector3 position;
      public Quaternion rotation;
   }

   [Serializable]
   public struct TrackCheckpoint
   {
      public int order;
      public Vector3 position;
      public Quaternion rotation;
      public float radius;
      // Высота центра префаба над опорой маркера: у POINT pivot находится в центре эффекта.
      public float baseHeightOffset;
   }

   public enum TrackCoordinateSpace
   {
      // Совместимость с уже собранными ассетами.
      World = 0,
      // Все точки ниже заданы относительно позиции и yaw маркера START внутри префаба.
      StartLocal = 1,
   }

   public enum TrackRaceType
   {
      // Классика: открыт только следующий по order чекпоинт, пройденный исчезает.
      OrderedCheckpoints = 0,
      // Все чекпоинты открыты сразу, порядок произвольный, собранный исчезает.
      FreeOrderCheckpoints = 1,
   }

   // Единственный источник правды о трассе. Геометрия живёт в trackPrefab,
   // а разметка и фантомы используют переносимые координаты относительно START.
   [CreateAssetMenu(fileName = "TrackDefinition", menuName = "TwinWings/Track Definition")]
   public sealed class TrackDefinition : ScriptableObject
   {
      public string trackId = "paradise-tutorial-01";
      public int trackVersion = 1;
      public int landscapeVersion = 1;
      [Tooltip("Только для совместимости со старым сценарным запуском. Новый запуск использует trackPrefab без загрузки сцены.")]
      public string sceneName = "Race_ParadiseTutorial";
      public TrackCoordinateSpace coordinateSpace = TrackCoordinateSpace.World;
      [Header("Тип гонки и условия открытия финиша")]
      [Tooltip("OrderedCheckpoints — строго по порядку. FreeOrderCheckpoints — все открыты, последовательность не важна. Финиш всегда после полного набора.")]
      public TrackRaceType raceType = TrackRaceType.OrderedCheckpoints;

      [Tooltip("Только статическая геометрия мира: меши, дороги, фонтаны и коллайдеры. Без START, колец и чекпоинтов.")]
      public GameObject trackPrefab;
      [Header("Положение START относительно корня префаба окружения на сцене разметки")]
      public Vector3 startPositionInEnvironment;
      public Quaternion startRotationInEnvironment = Quaternion.identity;

      [Header("Стартовая решётка от центра")]
      public Vector3 startGridPosition;
      public Quaternion startGridRotation = Quaternion.identity;
      public int slotsPerRow = 9;
      public float columnSpacing = 2f;
      public float rowSpacing = 6f;
      public int maxGridSlots = 21;

      public List<TrackSpawnSlot> spawnSlots = new();
      public List<TrackCheckpoint> checkpoints = new();
      public List<Vector3> ringPoints = new();
      public Vector3 finishPosition;
      public Quaternion finishRotation = Quaternion.identity;
      [Tooltip("Полный размер финишного бокса: X — ширина линии, Y — высота, Z — глубина коридора. Зачёт идёт по плоскости Z=0.")]
      public Vector3 finishBoxSize = new Vector3(24f, 20f, 6f);
      public float finishRadius = 10f;
      public int targetTimeEasySeconds = 90;
      public int targetTimeNormalSeconds = 60;
   }
}
