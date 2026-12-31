using TwinWings.Data;
using UnityEngine;

namespace TwinWings.Race
{
   // Экземпляр префаба трассы на сцене. Не меняет TrackDefinition:
   // один и тот же ассет можно запускать из любого положения этого корня на Main.
   [DisallowMultipleComponent]
   public sealed class TrackInstance : MonoBehaviour
   {
      [SerializeField] private TrackDefinition _definition;
      [SerializeField] private Transform _startAnchor;

      public TrackDefinition Definition => _definition;

      public Transform StartAnchor
      {
         get
         {
            if (_startAnchor != null)
               return _startAnchor;
            TrackStartMarker marker = GetComponentInChildren<TrackStartMarker>(true);
            return marker != null ? marker.transform : transform;
         }
      }

      public Vector3 StartWorldPosition => StartAnchor.position;
      public Quaternion StartWorldRotation => Quaternion.Euler(0f, StartAnchor.rotation.eulerAngles.y, 0f);

      public void Configure(TrackDefinition definition, Transform startAnchor = null)
      {
         _definition = definition;
         _startAnchor = startAnchor;
      }

      public Vector3 ToWorld(Vector3 trackPosition) =>
         TrackCoordinateMath.ToWorld(_definition, trackPosition, StartWorldPosition, StartWorldRotation);

      public Quaternion ToWorldRotation(Quaternion trackRotation) =>
         TrackCoordinateMath.ToWorldRotation(_definition, trackRotation, StartWorldRotation);

      public Vector3 ToLocal(Vector3 worldPosition) =>
         TrackCoordinateMath.ToLocal(_definition, worldPosition, StartWorldPosition, StartWorldRotation);

      public TrackSpawnSlot ToWorldSlot(TrackSpawnSlot slot)
      {
         slot.position = ToWorld(slot.position);
         slot.rotation = ToWorldRotation(slot.rotation);
         return slot;
      }

      public static TrackInstance Find(TrackDefinition definition) => Find(definition, out bool _);

      private static TrackInstance Find(TrackDefinition definition, out bool hasDuplicates)
      {
         hasDuplicates = false;
         if (definition == null || definition.coordinateSpace == TrackCoordinateSpace.World)
            return null;

         TrackInstance result = null;
         foreach (TrackInstance candidate in FindObjectsByType<TrackInstance>(FindObjectsSortMode.None))
         {
            if (candidate == null || candidate.Definition == null)
               continue;
            if (candidate.Definition != definition && candidate.Definition.trackId != definition.trackId)
               continue;
            if (result != null)
            {
               hasDuplicates = true;
               Debug.LogError($"[TrackInstance] На сцене несколько экземпляров трассы '{definition.trackId}'. " +
                              "Оставь один, иначе старт и фантомы нельзя однозначно привязать к префабу.");
               return null;
            }
            result = candidate;
         }
         return result;
      }

      // Сначала использует уже расставленный на Main префаб. Только если его нет —
      // создаёт экземпляр из ассета. Сцены и Addressables для этого не нужны.
      public static TrackInstance ResolveOrCreate(TrackDefinition definition, out bool created)
      {
         created = false;
         if (definition == null || definition.coordinateSpace == TrackCoordinateSpace.World)
            return null;

         TrackInstance existing = Find(definition, out bool hasDuplicates);
         if (existing != null || hasDuplicates)
            return existing;

         if (definition.trackPrefab == null)
         {
            Debug.LogError($"[TrackInstance] Для '{definition.trackId}' не найден экземпляр на сцене " +
                           "и не назначен Track Prefab в TrackDefinition.");
            return null;
         }

         GameObject go = Instantiate(definition.trackPrefab);
         go.name = definition.trackPrefab.name;
         TrackInstance instance = go.GetComponent<TrackInstance>();
         if (instance == null)
            instance = go.AddComponent<TrackInstance>();
         instance.Configure(definition, instance._startAnchor);
         created = true;
         Debug.Log($"[TrackInstance] Трасса '{definition.trackId}' создана из префаба без загрузки сцены: {go.name}.");
         return instance;
      }
   }
}
