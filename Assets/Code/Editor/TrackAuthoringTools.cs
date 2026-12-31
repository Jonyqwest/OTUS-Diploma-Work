using System.Collections.Generic;
using TwinWings.Data;
using TwinWings.Domains.Ghost;
using TwinWings.Domains.Track;
using TwinWings.Race;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TwinWings.Editor
{
   public static class TrackAuthoringTools
   {
      private const string AssetFolder = "Assets/Game/Resources/TrackDefinitions";
      private const string PrefabFolder = "Assets/Game/Resources/Prefabs/Track";

      [MenuItem("TwinWings/Track/2. Собрать TrackDefinition", false, 1)]
      public static void CollectFromMarkers()
      {
         TrackAuthoringRoot root = FindRoot();
         if (root == null)
         {
            Debug.LogWarning("[Track] Выдели корень нужного варианта TrackAuthoringRoot (или любой его маркер), затем повтори сбор.");
            return;
         }

         CollectFromRoot(root);
      }

      [MenuItem("TwinWings/Track/4. Поднять версию трассы", false, 3)]
      public static void BumpTrackVersion()
      {
         TrackAuthoringRoot root = FindRoot();
         if (root == null)
         {
            Debug.LogWarning("[Track] Для смены версии выдели TrackAuthoringRoot нужного варианта трассы.");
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
         EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
         AssetDatabase.SaveAssets();
         Debug.Log($"[Track] Версия трассы {root.trackId} поднята до trackVersion={root.trackVersion}. " +
                   "Старые записи с другой версией автоматически не подберутся призраками.");
      }

      // Создаёт только редактируемый каркас в сцене. Ассет появится после проверки trackId и нажатия «Собрать».
      [MenuItem("TwinWings/Track/1. Создать разметку трассы", false, 0)]
      public static void CreateEmptyVariant()
      {
         Vector3 position = Selection.activeTransform != null ? Selection.activeTransform.position : Vector3.zero;
         var rootGo = new GameObject("TrackAuthoring_NewVariant");
         rootGo.transform.position = position;
         var root = rootGo.AddComponent<TrackAuthoringRoot>();
         root.trackId = "paradise-custom-01";
         root.sceneName = rootGo.scene.name;
         var environmentGo = new GameObject("ParadiseEnvironment_NewVariant");
         environmentGo.transform.position = Vector3.zero;
         root.SetEnvironment(Undo.AddComponent<TrackInstance>(environmentGo));
         Undo.RegisterCreatedObjectUndo(environmentGo, "Create static track environment");

         CreateChildMarker(rootGo.transform, "START", Vector3.zero, Quaternion.identity).AddComponent<TrackStartMarker>();
         Transform checkpointsGroup = CreateGroup(rootGo.transform, "Checkpoints");
         Transform ringsGroup = CreateGroup(rootGo.transform, "Rings");

         Vector3[] localPoints =
         {
            new Vector3(0f, 0f, 40f),
            new Vector3(15f, 4f, 85f),
            new Vector3(-10f, 8f, 130f),
         };
         for (int i = 0; i < localPoints.Length; i++)
         {
            GameObject cp = CreateChildMarker(checkpointsGroup, $"Checkpoint_{i + 1}", localPoints[i], Quaternion.identity);
            TrackCheckpointMarker marker = cp.AddComponent<TrackCheckpointMarker>();
            marker.order = i + 1;
            marker.radius = 12f;
         }

         for (int i = 0; i < 8; i++)
         {
            float t = (i + 1f) / 9f;
            Vector3 p = Vector3.Lerp(new Vector3(0f, 0f, 12f), localPoints[localPoints.Length - 1], t);
            p.x += Mathf.Sin(t * Mathf.PI * 2f) * 5f;
            CreateChildMarker(ringsGroup, $"Ring_{i + 1}", p, Quaternion.identity).AddComponent<TrackRingMarker>();
         }

         GameObject finishGo = CreateChildMarker(rootGo.transform, "FINISH", new Vector3(0f, 0f, 175f), Quaternion.identity);
         TrackFinishMarker finish = finishGo.AddComponent<TrackFinishMarker>();
         finish.boxSize = new Vector3(28f, 20f, 6f);

         Selection.activeGameObject = rootGo;
         Undo.RegisterCreatedObjectUndo(rootGo, "Create track authoring variant");
         EditorSceneManager.MarkSceneDirty(rootGo.scene);
         Debug.Log($"[Track] Создан новый каркас разметки в позиции {position}. Первым делом задай уникальный Track Id " +
                   $"(сейчас {root.trackId}), расставь START/FINISH/чекпоинты и вызови «2. Собрать TrackDefinition». " +
                   "Поле Environment сейчас содержит пустой технический якорь: перед сохранением префаба (шаг 3) " +
                   "замени его на TrackInstance реального корня статической геометрии.");
      }

      public static TrackDefinition CollectFromRoot(TrackAuthoringRoot root)
      {
         if (root == null)
            return null;
         if (root.Environment == null)
         {
            Debug.LogError("[Track] У TrackAuthoringRoot не назначено Environment. " +
                           "Укажи корень отдельного префаба статического окружения — маркеры в него не входят.");
            return null;
         }
         if (root.Environment.transform.childCount == 0)
         {
            Debug.LogWarning("[Track] Environment сейчас пустой: он работает только как технический якорь для теста. " +
                             "Перед сохранением префаба привяжи TrackInstance реального корня ParadisePolygon.");
         }

         TrackDefinition asset = root.Definition;
         bool isNew = asset == null;
         if (isNew)
            asset = ScriptableObject.CreateInstance<TrackDefinition>();
         TrackCoordinateSpace previousSpace = asset.coordinateSpace;

         List<string> notes = new List<string>();
         TrackStartMarker start = root.GetComponentInChildren<TrackStartMarker>(true);
         Vector3 startPosition;
         Quaternion startRotation;
         if (start != null)
         {
            startPosition = start.transform.position;
            startRotation = FlatYaw(start.transform.rotation);
         }
         else
         {
            // Совместимость со старыми сценами, но без сброса старта в (0,0,0).
            TrackSpawnSlotMarker legacy = FindFirstLegacySpawn(root);
            if (legacy != null)
            {
               startPosition = legacy.transform.position;
               startRotation = FlatYaw(legacy.transform.rotation);
            }
            else if (previousSpace == TrackCoordinateSpace.World && asset.spawnSlots != null && asset.spawnSlots.Count > 0)
            {
               startPosition = asset.spawnSlots[0].position;
               startRotation = asset.spawnSlots[0].rotation;
            }
            else
            {
               startPosition = root.transform.position;
               startRotation = FlatYaw(root.transform.rotation);
            }
            notes.Add($"не найден явный START — использован якорь {startPosition}");
         }

         List<TrackCheckpointMarker> checkpoints = new List<TrackCheckpointMarker>(
            root.GetComponentsInChildren<TrackCheckpointMarker>(true));
         checkpoints.Sort((a, b) => a.order.CompareTo(b.order));
         TrackRingMarker[] rings = root.GetComponentsInChildren<TrackRingMarker>(true);

         asset.trackId = root.trackId;
         asset.raceType = root.raceType;
         asset.trackVersion = Mathf.Max(1, root.trackVersion);
         asset.landscapeVersion = Mathf.Max(1, root.landscapeVersion);
         asset.sceneName = string.IsNullOrEmpty(root.sceneName) ? root.gameObject.scene.name : root.sceneName;
         asset.coordinateSpace = TrackCoordinateSpace.StartLocal;
         Vector3 environmentPosition = root.Environment.transform.position;
         Quaternion environmentRotation = FlatYaw(root.Environment.transform.rotation);
         asset.startPositionInEnvironment = ToLocalPosition(startPosition, environmentPosition, environmentRotation);
         asset.startRotationInEnvironment = ToLocalRotation(startRotation, environmentRotation);

         // START всегда становится нулём трассы. Перенос корня префаба на Main эти данные не меняет.
         asset.startGridPosition = Vector3.zero;
         asset.startGridRotation = Quaternion.identity;
         StartGridRules.PopulateTrackSlots(asset, Vector3.zero, Quaternion.identity);

         asset.checkpoints.Clear();
         foreach (TrackCheckpointMarker c in checkpoints)
         {
            asset.checkpoints.Add(new TrackCheckpoint
            {
               order = c.order,
               position = ToLocalPosition(c.transform.position, startPosition, startRotation),
               rotation = ToLocalRotation(c.transform.rotation, startRotation),
               radius = c.radius,
               baseHeightOffset = c.baseHeightOffset,
            });
         }

         asset.ringPoints.Clear();
         foreach (TrackRingMarker r in rings)
            asset.ringPoints.Add(ToLocalPosition(r.transform.position, startPosition, startRotation));

         TrackFinishMarker finish = root.GetComponentInChildren<TrackFinishMarker>(true);
         if (finish != null)
         {
            asset.finishPosition = ToLocalPosition(finish.transform.position, startPosition, startRotation);
            asset.finishRotation = ToLocalRotation(finish.transform.rotation, startRotation);
            asset.finishBoxSize = new Vector3(Mathf.Max(0.5f, finish.boxSize.x), Mathf.Max(0.5f, finish.boxSize.y), Mathf.Max(0.5f, finish.boxSize.z));
            asset.finishRadius = asset.finishBoxSize.x * 0.5f;
         }
         else if (asset.finishPosition.sqrMagnitude <= 0.01f && asset.checkpoints.Count > 0)
         {
            TrackCheckpoint last = asset.checkpoints[asset.checkpoints.Count - 1];
            asset.finishPosition = last.position + (last.rotation * Vector3.forward) * 22f;
            asset.finishRotation = last.rotation;
            notes.Add("не найден явный FINISH — позиция вычислена от последнего чекпоинта");
         }
         else if (!isNew && previousSpace == TrackCoordinateSpace.World)
         {
            asset.finishPosition = ToLocalPosition(asset.finishPosition, startPosition, startRotation);
            asset.finishRotation = ToLocalRotation(asset.finishRotation, startRotation);
            notes.Add("прежний мировой FINISH пересчитан относительно START");
         }
         else
         {
            notes.Add("не найден явный FINISH — сохранена прежняя локальная позиция финиша");
         }

         List<string> errors = TrackRules.Validate(asset);
         if (Quaternion.Angle(root.Environment.transform.rotation, Quaternion.identity) > 0.1f)
            errors.Add("корень префаба окружения нельзя вращать");
         if ((root.Environment.transform.lossyScale - Vector3.one).sqrMagnitude > 0.0001f)
            errors.Add("корень окружения и его родители должны иметь Scale (1,1,1)");
         if (HasDuplicateTrackId(asset))
            errors.Add($"trackId '{asset.trackId}' уже используется другим TrackDefinition — фантомы разных трасс смешаются");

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
         root.trackVersion = asset.trackVersion;
         root.Environment.Configure(asset);
         EditorUtility.SetDirty(root.Environment);
         EditorUtility.SetDirty(root);
         EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
         AssetDatabase.SaveAssets();

         if (errors.Count > 0)
            Debug.LogWarning($"[Track] Ассет {AssetDatabase.GetAssetPath(asset)} собран, но есть замечания: {string.Join("; ", errors)}");
         else
         {
            string extra = notes.Count > 0 ? $" Примечания: {string.Join("; ", notes)}." : "";
            Debug.Log($"[Track] TrackDefinition сохранён: {AssetDatabase.GetAssetPath(asset)} (слотов: {asset.spawnSlots.Count}, " +
                      $"старт: {startPosition}, чекпоинтов: {asset.checkpoints.Count}, колец: {asset.ringPoints.Count}, " +
                      $"финиш: {asset.finishPosition}).{extra}");
         }
         return asset;
      }

      [MenuItem("TwinWings/Track/3. Сохранить префаб окружения и связать ассет", false, 2)]
      public static void SaveTrackPrefab()
      {
         TrackAuthoringRoot root = FindRoot();
         if (root == null)
         {
            Debug.LogWarning("[Track] Выдели корень TrackAuthoringRoot, который нужно сохранить как префаб.");
            return;
         }
         if (root.Definition == null)
         {
            Debug.LogWarning("[Track] Сначала вызови «2. Собрать TrackDefinition».");
            return;
         }
         if (root.Environment == null)
         {
            Debug.LogWarning("[Track] Укажи у TrackAuthoringRoot отдельное Environment — статический мир без маркеров.");
            return;
         }
         if (root.Environment.transform.childCount == 0)
         {
            Debug.LogError("[Track] Environment пустой — сохранять пустой префаб трассы запрещено. " +
                           "Назначь в Environment компонент TrackInstance реального корня ParadisePolygon, " +
                           "повтори шаг 2 и затем снова вызови шаг 3.");
            return;
         }

         TrackInstance environment = root.Environment;
         if (environment.transform.position.sqrMagnitude > 0.0001f ||
             Quaternion.Angle(environment.transform.rotation, Quaternion.identity) > 0.1f ||
             (environment.transform.lossyScale - Vector3.one).sqrMagnitude > 0.0001f)
         {
            Debug.LogError("[Track] Для сохранения исходного префаба корень в сцене Рая должен иметь " +
                           "Position (0,0,0), Rotation (0,0,0), Scale (1,1,1). На Main уже размещённый экземпляр можно двигать.");
            return;
         }

         EnsureFolder(PrefabFolder);
         string path = $"{PrefabFolder}/{root.Definition.trackId}.prefab";
         GameObject prefab = PrefabUtility.SaveAsPrefabAsset(environment.gameObject, path, out bool success);
         if (!success || prefab == null)
         {
            Debug.LogError("[Track] Не удалось сохранить префаб: " + path);
            return;
         }

         root.Definition.trackPrefab = prefab;
         root.Definition.coordinateSpace = TrackCoordinateSpace.StartLocal;
         EditorUtility.SetDirty(root.Definition);
         AssetDatabase.SaveAssets();
         Debug.Log($"[Track] Статическое окружение без маркеров сохранено и связано с ассетом: {path}. " +
                   "На Main перетащи ровно один его экземпляр и поставь в нужное место. " +
                   "Все последующие изменения геометрии применяй через Apply to Prefab.");
      }

      [MenuItem("TwinWings/Track/Debug/Создать демонстрационную разметку трассы (маркеры)", false, 100)]
      public static void CreateDemoMarkers()
      {
         var rootGo = new GameObject("TrackAuthoring_ParadiseTutorial");
         var root = rootGo.AddComponent<TrackAuthoringRoot>();
         rootGo.transform.position = Vector3.zero;
         var environmentGo = new GameObject("ParadiseEnvironment_Demo");
         environmentGo.transform.position = Vector3.zero;
         root.SetEnvironment(environmentGo.AddComponent<TrackInstance>());

         CreateChildMarker(rootGo.transform, "START", Vector3.zero, Quaternion.identity).AddComponent<TrackStartMarker>();
         Transform checkpointsGroup = CreateGroup(rootGo.transform, "Checkpoints");
         Transform ringsGroup = CreateGroup(rootGo.transform, "Rings");

         Vector3[] points =
         {
            new Vector3(0f, 0f, 60f),
            new Vector3(25f, 8f, 130f),
            new Vector3(-20f, -5f, 200f),
            new Vector3(0f, 5f, 275f),
         };
         for (int i = 0; i < points.Length; i++)
         {
            GameObject cp = CreateChildMarker(checkpointsGroup, $"Checkpoint_{i + 1}", points[i], Quaternion.identity);
            TrackCheckpointMarker marker = cp.AddComponent<TrackCheckpointMarker>();
            marker.order = i + 1;
            marker.radius = 12f;
         }

         for (int i = 0; i < 12; i++)
         {
            float t = i / 11f;
            Vector3 pos = Vector3.Lerp(points[0], points[points.Length - 1], t);
            pos.y += Mathf.Sin(t * Mathf.PI * 2f) * 3f;
            CreateChildMarker(ringsGroup, $"Ring_{i + 1}", pos, Quaternion.identity).AddComponent<TrackRingMarker>();
         }

         GameObject finish = CreateChildMarker(rootGo.transform, "FINISH", points[points.Length - 1] + Vector3.forward * 48f, Quaternion.identity);
         finish.AddComponent<TrackFinishMarker>().boxSize = new Vector3(28f, 20f, 6f);

         Selection.activeGameObject = rootGo;
         Undo.RegisterCreatedObjectUndo(rootGo, "Create track authoring markers");
         Debug.Log("[Track] Демонстрационные маркеры созданы. Подвигай их и вызови «2. Собрать TrackDefinition».");
      }

      private static TrackSpawnSlotMarker FindFirstLegacySpawn(TrackAuthoringRoot root)
      {
         TrackSpawnSlotMarker[] markers = root.GetComponentsInChildren<TrackSpawnSlotMarker>(true);
         if (markers.Length == 0)
            return null;
         TrackSpawnSlotMarker best = markers[0];
         foreach (TrackSpawnSlotMarker marker in markers)
         {
            if (marker.slotIndex < best.slotIndex)
               best = marker;
         }
         return best;
      }

      private static bool HasDuplicateTrackId(TrackDefinition target)
      {
         foreach (string guid in AssetDatabase.FindAssets("t:TrackDefinition"))
         {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TrackDefinition other = AssetDatabase.LoadAssetAtPath<TrackDefinition>(path);
            if (other != null && other != target && other.trackId == target.trackId)
               return true;
         }
         return false;
      }

      private static Quaternion FlatYaw(Quaternion rotation) => Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);

      private static Vector3 ToLocalPosition(Vector3 worldPosition, Vector3 startWorldPosition, Quaternion startWorldRotation) =>
         Quaternion.Inverse(startWorldRotation) * (worldPosition - startWorldPosition);

      private static Quaternion ToLocalRotation(Quaternion worldRotation, Quaternion startWorldRotation) =>
         Quaternion.Inverse(startWorldRotation) * worldRotation;

      private static Transform CreateGroup(Transform parent, string name)
      {
         var group = new GameObject(name);
         group.transform.SetParent(parent, false);
         group.transform.localPosition = Vector3.zero;
         group.transform.localRotation = Quaternion.identity;
         return group.transform;
      }

      private static GameObject CreateChildMarker(Transform parent, string name, Vector3 localPosition, Quaternion localRotation)
      {
         GameObject marker = new GameObject(name);
         marker.transform.SetParent(parent, false);
         marker.transform.localPosition = localPosition;
         marker.transform.localRotation = localRotation;
         return marker;
      }

      private static TrackAuthoringRoot FindRoot()
      {
         if (Selection.activeGameObject != null)
         {
            TrackAuthoringRoot selected = Selection.activeGameObject.GetComponentInParent<TrackAuthoringRoot>();
            if (selected != null)
               return selected;
         }

         TrackAuthoringRoot found = null;
         foreach (TrackAuthoringRoot candidate in Resources.FindObjectsOfTypeAll<TrackAuthoringRoot>())
         {
            if (candidate == null || !candidate.gameObject.scene.IsValid())
               continue;
            if (found != null && found != candidate)
            {
               Debug.LogWarning("[Track] В открытых сценах несколько TrackAuthoringRoot. Выдели конкретный корень варианта — автоматически его не выбираю.");
               return null;
            }
            found = candidate;
         }
         return found;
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
