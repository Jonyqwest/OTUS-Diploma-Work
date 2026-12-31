using TwinWings.Data;
using UnityEngine;

namespace TwinWings.Race
{
   // Экземпляр статического окружения на сцене. Внутри нет игровой разметки:
   // START, кольца и чекпоинты остаются данными TrackDefinition и редакторскими маркерами сцены гонки.
   [DisallowMultipleComponent]
   public sealed class TrackInstance : MonoBehaviour
   {
      [SerializeField] private TrackDefinition _definition;

      public TrackDefinition Definition => _definition;
      public Quaternion EnvironmentWorldRotation => Quaternion.Euler(0f, transform.rotation.eulerAngles.y, 0f);

      // При сборке ассета запоминается, где относительно статического корня стоял START.
      // На Main это позволяет двигать только префаб окружения, не перенося сами маркеры.
      public Vector3 StartWorldPosition => _definition == null
         ? transform.position
         : TrackCoordinateMath.ToWorld(_definition, _definition.startPositionInEnvironment,
            transform.position, EnvironmentWorldRotation);

      public Quaternion StartWorldRotation => _definition == null
         ? EnvironmentWorldRotation
         : TrackCoordinateMath.ToWorldRotation(_definition, _definition.startRotationInEnvironment, EnvironmentWorldRotation);

      public void Configure(TrackDefinition definition) => _definition = definition;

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
               Debug.LogError($"[TrackInstance] На сцене несколько экземпляров окружения '{definition.trackId}'. " +
                              "Оставь один, иначе старт и фантомы нельзя однозначно привязать к префабу.");
               return null;
            }
            result = candidate;
         }
         return result;
      }

      // Сначала использует уже расставленное на Main окружение. Только если его нет —
      // создаёт экземпляр статического префаба из ассета. Сцена гонки не загружается.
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
            Debug.LogError($"[TrackInstance] Для '{definition.trackId}' не найдено окружение на сцене " +
                           "и не назначен Track Prefab в TrackDefinition.");
            return null;
         }

         GameObject go = Instantiate(definition.trackPrefab);
         go.name = definition.trackPrefab.name;
         TrackInstance instance = go.GetComponent<TrackInstance>();
         if (instance == null)
            instance = go.AddComponent<TrackInstance>();
         instance.Configure(definition);
         created = true;
         Debug.Log($"[TrackInstance] Окружение '{definition.trackId}' создано из префаба без загрузки сцены: {go.name}.");
         return instance;
      }
   }
}
