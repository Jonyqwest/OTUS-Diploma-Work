using System.Collections.Generic;
using TwinWings.Race;
using UnityEditor;
using UnityEngine;

namespace TwinWings.Editor
{
   // Показывает в Scene view те же префабы, которые потом создаёт RaceTrackRuntimeView.
   // Экземпляры имеют HideAndDontSave, не сериализуются и удаляются перед входом в Play.
   [InitializeOnLoad]
   public static class TrackAuthoringPreview
   {
      private sealed class PreviewRecord
      {
         public GameObject Instance;
         public GameObject SourcePrefab;
      }

      private static readonly Dictionary<GameObject, PreviewRecord> Previews = new Dictionary<GameObject, PreviewRecord>();
      private static double _nextRefreshTime;

      static TrackAuthoringPreview()
      {
         EditorApplication.update += OnUpdate;
         EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
      }

      private static void OnUpdate()
      {
         if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
         {
            ClearAll();
            return;
         }

         RedirectPreviewSelection();
         if (EditorApplication.timeSinceStartup < _nextRefreshTime)
            return;

         _nextRefreshTime = EditorApplication.timeSinceStartup + 0.2d;
         SynchronizeAll();
      }

      private static void OnPlayModeStateChanged(PlayModeStateChange state)
      {
         if (state == PlayModeStateChange.ExitingEditMode)
            UpdateDefinitionsFromMarkers();

         ClearAll();
         _nextRefreshTime = 0d;
      }

      private static void UpdateDefinitionsFromMarkers()
      {
         TrackAuthoringRoot[] roots = Object.FindObjectsByType<TrackAuthoringRoot>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
         foreach (TrackAuthoringRoot root in roots)
         {
            if (root == null || root.Definition == null || !root.gameObject.scene.IsValid() ||
                PrefabUtility.IsPartOfPrefabAsset(root.gameObject))
               continue;
            TrackAuthoringTools.CollectFromRoot(root);
         }
      }

      private static void SynchronizeAll()
      {
         GameObject pointPrefab = Resources.Load<GameObject>("Prefabs/Track/POINT");
         GameObject finishPrefab = Resources.Load<GameObject>("Prefabs/Track/FINISH");
         GameObject ringPrefab = Resources.Load<GameObject>("Prefabs/Rings/Ring");
         var activeMarkers = new HashSet<GameObject>();

         TrackAuthoringRoot[] roots = Object.FindObjectsByType<TrackAuthoringRoot>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
         foreach (TrackAuthoringRoot root in roots)
         {
            if (root == null || !root.gameObject.scene.IsValid() ||
                PrefabUtility.IsPartOfPrefabAsset(root.gameObject) || !root.showRuntimePrefabsInEditor)
               continue;

            foreach (TrackCheckpointMarker marker in root.GetComponentsInChildren<TrackCheckpointMarker>(true))
               SyncMarker(marker.gameObject, pointPrefab, false, "[Preview] POINT", activeMarkers,
                  Vector3.up * marker.baseHeightOffset);
            foreach (TrackFinishMarker marker in root.GetComponentsInChildren<TrackFinishMarker>(true))
               SyncMarker(marker.gameObject, finishPrefab, false, "[Preview] FINISH", activeMarkers);
            foreach (TrackRingMarker marker in root.GetComponentsInChildren<TrackRingMarker>(true))
               SyncMarker(marker.gameObject, ringPrefab, true, "[Preview] Ring", activeMarkers);
         }

         var stale = new List<GameObject>();
         foreach (KeyValuePair<GameObject, PreviewRecord> pair in Previews)
         {
            if (pair.Key == null || pair.Value.Instance == null || !activeMarkers.Contains(pair.Key))
               stale.Add(pair.Key);
         }
         foreach (GameObject marker in stale)
         {
            if (Previews.TryGetValue(marker, out PreviewRecord record) && record.Instance != null)
               Object.DestroyImmediate(record.Instance);
            Previews.Remove(marker);
         }
      }

      private static void SyncMarker(GameObject marker, GameObject prefab, bool usePrefabRotation,
         string previewName, HashSet<GameObject> activeMarkers, Vector3 positionOffset = default)
      {
         if (marker == null || prefab == null)
            return;

         activeMarkers.Add(marker);
         Previews.TryGetValue(marker, out PreviewRecord record);
         if (record == null || record.Instance == null || record.SourcePrefab != prefab)
         {
            if (record != null && record.Instance != null)
               Object.DestroyImmediate(record.Instance);

            GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (instance == null)
               instance = Object.Instantiate(prefab);
            record = new PreviewRecord { Instance = instance, SourcePrefab = prefab };
            Previews[marker] = record;

            foreach (Transform child in instance.GetComponentsInChildren<Transform>(true))
               child.gameObject.hideFlags = HideFlags.HideAndDontSave;
         }

         GameObject go = record.Instance;
         go.name = previewName;
         go.transform.SetParent(marker.transform, true);
         Quaternion rotation = usePrefabRotation ? prefab.transform.rotation : marker.transform.rotation;
         go.transform.SetPositionAndRotation(marker.transform.position + positionOffset, rotation);
         go.transform.localScale = prefab.transform.localScale;
         if (go.activeSelf != marker.activeInHierarchy)
            go.SetActive(marker.activeInHierarchy);
      }

      private static void RedirectPreviewSelection()
      {
         GameObject selected = Selection.activeGameObject;
         if (selected == null)
            return;

         foreach (KeyValuePair<GameObject, PreviewRecord> pair in Previews)
         {
            GameObject instance = pair.Value.Instance;
            if (instance == null || pair.Key == null)
               continue;
            if (selected == instance || selected.transform.IsChildOf(instance.transform))
            {
               Selection.activeGameObject = pair.Key;
               break;
            }
         }
      }

      [MenuItem("TwinWings/Track/Инструменты расстановки/Приземлить выбранные маркеры %&g", false, 10)]
      public static void GroundSelectedMarkers()
      {
         var targets = new List<Transform>();
         var seen = new HashSet<Transform>();
         foreach (GameObject selected in Selection.gameObjects)
         {
            if (selected == null)
               continue;
            bool isMarker = selected.GetComponent<TrackStartMarker>() != null ||
                            selected.GetComponent<TrackCheckpointMarker>() != null ||
                            selected.GetComponent<TrackRingMarker>() != null ||
                            selected.GetComponent<TrackFinishMarker>() != null;
            if (isMarker && seen.Add(selected.transform))
               targets.Add(selected.transform);
         }

         if (targets.Count == 0)
         {
            Debug.LogWarning("[Track] Выдели один или несколько маркеров старта, чекпоинта, кольца или финиша для приземления.");
            return;
         }

         int grounded = 0;
         foreach (Transform target in targets)
         {
            if (TrackSurfacePlacement.SnapToSurface(target))
               grounded++;
         }
         Debug.Log($"[Track] Приземление выполнено: {grounded} из {targets.Count}. " +
                   "Это разовое действие — постоянного следования за рельефом нет. Отмена: Ctrl/Cmd+Z.");
      }

      private static void ClearAll()
      {
         if (Previews.Count == 0)
            return;
         foreach (PreviewRecord record in Previews.Values)
         {
            if (record.Instance != null)
               Object.DestroyImmediate(record.Instance);
         }
         Previews.Clear();
      }
   }
}
