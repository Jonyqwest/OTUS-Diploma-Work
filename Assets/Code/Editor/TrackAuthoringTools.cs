using System.Collections.Generic;
using TwinWings.Data;
using TwinWings.Domains.Track;
using TwinWings.Domains.Ghost;
using TwinWings.Race;
using UnityEditor;
using UnityEngine;

namespace TwinWings.Editor
{
   public static class TrackAuthoringTools
   {
      private const string AssetFolder = "Assets/Game/Resources/TrackDefinitions";

      [MenuItem("TwinWings/Track/Собрать TrackDefinition из маркеров")]
      public static void CollectFromMarkers()
      {
         TrackAuthoringRoot root = FindRoot();
         if (root == null)
         {
            Debug.LogWarning("[Track] Выдели объект с TrackAuthoringRoot (или добавь его в сцену трассы).");
            return;
         }

         CollectFromRoot(root);
      }

      // Поднимает версию и в корне сцены, и в ассете одновременно — при следующем сборе из маркеров версия не откатится.
      [MenuItem("TwinWings/Track/Поднять версию трассы (TrackVersion +1)")]
      public static void BumpTrackVersion()
      {
         TrackAuthoringRoot root = FindRoot();
         if (root == null)
         {
            Debug.LogWarning("[Track] Для смены версии открой сцену трассы с объектом TrackAuthoringRoot.");
            return;
         }

         int current = root.trackVersion;
         if (root.Definition != null)
            current = Mathf.Max(current, root.Definition.trackVersion);

         int nextVersion = current + 1;
         root.trackVersion = nextVersion;
         if (root.Definition != null)
         {
            root.Definition.trackVersion = nextVersion;
            root.Definition.landscapeVersion = root.landscapeVersion;
            EditorUtility.SetDirty(root.Definition);
         }

         EditorUtility.SetDirty(root);
         UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
         AssetDatabase.SaveAssets();
         Debug.Log($"[Track] Версия трассы {root.trackId} поднята до trackVersion={root.trackVersion}. " +
                   "Старые записи с другой версией автоматически не подберутся призраками.");
      }

      public static TrackDefinition CollectFromRoot(TrackAuthoringRoot root)
      {
         var spawns = new List<TrackSpawnSlotMarker>(root.GetComponentsInChildren<TrackSpawnSlotMarker>(true));
         spawns.Sort((a, b) => a.slotIndex.CompareTo(b.slotIndex));

         var checkpoints = new List<TrackCheckpointMarker>(root.GetComponentsInChildren<TrackCheckpointMarker>(true));
         checkpoints.Sort((a, b) => a.order.CompareTo(b.order));

         var rings = root.GetComponentsInChildren<TrackRingMarker>(true);

         TrackDefinition asset = root.Definition;
         bool isNew = asset == null;
         if (isNew)
            asset = ScriptableObject.CreateInstance<TrackDefinition>();

         asset.trackId = root.trackId;
         asset.trackVersion = root.trackVersion;
         asset.landscapeVersion = root.landscapeVersion;
         asset.sceneName = root.sceneName;
         asset.spawnSlots.Clear();
         asset.checkpoints.Clear();
         asset.ringPoints.Clear();

         // Слоты трассы формируются единым правилом решётки от центра (маркеры отвечают за чекпоинты/кольца).
         TwinWings.Domains.Ghost.StartGridRules.PopulateTrackSlots(asset);

         foreach (TrackCheckpointMarker c in checkpoints)
            asset.checkpoints.Add(new TrackCheckpoint { order = c.order, position = c.transform.position, rotation = c.transform.rotation, radius = c.radius });

         foreach (TrackRingMarker r in rings)
            asset.ringPoints.Add(r.transform.position);

         if (asset.checkpoints.Count > 0)
         {
            TrackCheckpoint last = asset.checkpoints[asset.checkpoints.Count - 1];
            asset.finishPosition = last.position + (last.rotation * Vector3.forward) * 22f;
         }

         List<string> errors = TrackRules.Validate(asset);
         if (isNew)
         {
            EnsureFolder(AssetFolder);
            string path = AssetDatabase.GenerateUniqueAssetPath($"{AssetFolder}/{asset.trackId}.asset");
            AssetDatabase.CreateAsset(asset, path);
         }
         else
         {
            EditorUtility.SetDirty(asset);
         }

         root.SetDefinition(asset);
         EditorUtility.SetDirty(root);
         AssetDatabase.SaveAssets();

         if (errors.Count > 0)
            Debug.LogWarning($"[Track] Ассет {AssetDatabase.GetAssetPath(asset)} собран, но есть замечания: {string.Join("; ", errors)}");
         else
            Debug.Log($"[Track] TrackDefinition сохранён: {AssetDatabase.GetAssetPath(asset)} (слотов: {asset.spawnSlots.Count}, чекпоинтов: {asset.checkpoints.Count}, колец: {asset.ringPoints.Count}).");
         return asset;
      }

      [MenuItem("TwinWings/Track/Создать демонстрационную разметку трассы (маркеры)")]
      public static void CreateDemoMarkers()
      {
         var rootGo = new GameObject("TrackAuthoring_ParadiseTutorial");
         var root = rootGo.AddComponent<TrackAuthoringRoot>();
         rootGo.transform.position = new Vector3(0f, 300f, 0f);

         // Слот старта + стартовые слоты для соперников-фантомов (по 6 м в сторону).
         for (int i = 0; i < 6; i++)
         {
            GameObject slot = CreateChildMarker(rootGo.transform, $"SpawnSlot_{i}", new Vector3(i * 6f - 15f, 0f, 0f));
            slot.AddComponent<TrackSpawnSlotMarker>().slotIndex = i;
         }

         Vector3[] points =
         {
            new Vector3(0f, 0f, 60f),
            new Vector3(25f, 8f, 130f),
            new Vector3(-20f, -5f, 200f),
            new Vector3(0f, 5f, 275f),
         };
         for (int i = 0; i < points.Length; i++)
         {
            GameObject cp = CreateChildMarker(rootGo.transform, $"Checkpoint_{i + 1}", points[i]);
            var marker = cp.AddComponent<TrackCheckpointMarker>();
            marker.order = i + 1;
            marker.radius = 12f;
         }

         for (int i = 0; i < 12; i++)
         {
            float t = i / 11f;
            Vector3 pos = Vector3.Lerp(points[0], points[points.Length - 1], t) + Vector3.up * (Mathf.Sin(t * Mathf.PI * 2f) * 3f);
            CreateChildMarker(rootGo.transform, $"Ring_{i + 1}", pos).AddComponent<TrackRingMarker>();
         }

         Selection.activeGameObject = rootGo;
         Undo.RegisterCreatedObjectUndo(rootGo, "Create track authoring markers");
         Debug.Log("[Track] Демо-маркеры созданы в позиции (0, 300, 0). Подвигай их в Scene и вызови «Собрать TrackDefinition из маркеров».");
      }

      private static GameObject CreateChildMarker(Transform parent, string name, Vector3 localPos)
      {
         var go = new GameObject(name);
         go.transform.SetParent(parent, false);
         go.transform.localPosition = localPos;
         return go;
      }

      private static TrackAuthoringRoot FindRoot()
      {
         if (Selection.activeGameObject != null)
         {
            TrackAuthoringRoot selected = Selection.activeGameObject.GetComponent<TrackAuthoringRoot>();
            if (selected != null)
               return selected;
         }

         return Object.FindAnyObjectByType<TrackAuthoringRoot>();
      }

      private static void EnsureFolder(string path)
      {
         if (AssetDatabase.IsValidFolder(path))
            return;

         string[] parts = path.Split('/');
         string current = parts[0];
         for (int i = 1; i < parts.Length; i++)
         {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
               AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
         }
      }
   }
}
