using System;
using System.Collections.Generic;
using UnityEngine;

namespace TwinWings.Data
{
   // Снимок профиля реального владельца записи на момент забега (для асинхронного мультиплеера).
   [Serializable]
   public sealed class GhostRacerProfile
   {
      public string racerKey;
      public string displayName;
      public int skillRating = 1000;
      public string avatarModelId;
      public int winCount;
      public float bestTimeOnTrack;
      public List<string> achievementBadges = new List<string>();
   }

   [Serializable]
   public struct TrackPoseKey
   {
      public float time;
      public Vector3 position;
      public Quaternion rotation;
   }

   public static class GhostAnimIds
   {
      public const string SlideStart = "SlideStart";
      public const string SlideEnd = "SlideEnd";
   }

   // Отдельный список событий анимации (JsonUtility не сериализует полиморфный общий список ключей).
   [Serializable]
   public struct GhostAnimEvent
   {
      public float time;
      public string animId;
      public int actionId;
   }

   public enum GhostCoordinateSpace
   {
      // Старые JSON: координаты уже мировые, преобразование не требуется.
      World = 0,
      // Новые JSON: точка отсчёта — позиция стартового слота, оси совпадают с осями слота.
      SpawnLocal = 1,
   }

   // Неизменяемая запись завершённого забега. Траектория привязана к recordedSpawnSlotIndex и не переносится.
   [Serializable]
   public sealed class GhostTrackRecord
   {
      public int schemaVersion = 4;
      public GhostCoordinateSpace coordinateSpace = GhostCoordinateSpace.World;
      // true: позиции записаны относительно мирового якоря слота (а не текущего центра аватара).
      public bool positionRelativeToSlot;
      // true: position кадра — мировая позиция Transform компонента Animator модели, а не внешнего AvatarFacade.
      public bool positionUsesAnimationRoot;
      public string recordId;
      public string trackId;
      public int trackVersion = 1;
      public int landscapeVersion = 1;
      // В старых JSON отсутствующее значение равно OrderedCheckpoints: такие записи совместимы только с классикой.
      public TrackRaceType raceType = TrackRaceType.OrderedCheckpoints;
      public int recordedSpawnSlotIndex;
      public float duration;
      // Официальное время пересечения финиша. duration — конец всей записи (включая выбегание). 0 — совпадает с duration (старые записи).
      public float finishTime;
      public float sampleInterval = 0.05f;
      public float sampleRateHz = 20f;
      public GhostRacerProfile profile = new GhostRacerProfile();
      public List<TrackPoseKey> frames = new List<TrackPoseKey>();
      public List<GhostAnimEvent> animEvents = new List<GhostAnimEvent>();
   }
}
