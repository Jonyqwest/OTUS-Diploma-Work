using System.Collections.Generic;
using TwinWings.Data;
using TwinWings.Race;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TwinWings.Editor
{
   public static class RaceTrackSceneSetup
   {
      public const string RaceScenePath = "Assets/Game/!Scenes/Race_ParadiseTutorial.unity";

      [MenuItem("TwinWings/Track/Debug/Создать сцену обучающей гонки (Race_ParadiseTutorial)", false, 100)]
      public static void CreateRaceScene()
      {
         if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

         string previousScenePath = SceneManager.GetActiveScene().path;

         // Чистая сцена без камеры, Directional Light и EventSystem — не пересекается с вечной камерой и светом хаба.
         Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

         var authoringGo = new GameObject("TrackAuthoring (выключи/включи для редактирования точек)");
         authoringGo.transform.position = Vector3.zero;
         var root = authoringGo.AddComponent<TrackAuthoringRoot>();
         root.trackId = "paradise-tutorial-01";
         root.trackVersion = 1;
         root.landscapeVersion = 1;
         root.sceneName = "Race_ParadiseTutorial";

         // START — ноль локальной системы трассы. Решётка генерируется от него по общим правилам.
         NewChild(authoringGo.transform, "START", Vector3.zero).AddComponent<TrackStartMarker>();
         Transform checkpointsGroup = CreateGroup(authoringGo.transform, "Checkpoints");
         Transform ringsGroup = CreateGroup(authoringGo.transform, "Rings");

         Vector3[] cps =
         {
            new Vector3(0f, 0f, 75f),
            new Vector3(32f, 10f, 155f),
            new Vector3(-22f, 22f, 240f),
            new Vector3(18f, 10f, 330f),
            new Vector3(0f, 0f, 415f),
         };
         for (int i = 0; i < cps.Length; i++)
         {
            GameObject cp = NewChild(checkpointsGroup, $"Checkpoint_{i + 1}", cps[i]);
            var marker = cp.AddComponent<TrackCheckpointMarker>();
            marker.order = i + 1;
            marker.radius = 14f;
         }

         // Линия колечек — плавная «нитка» от старта через контрольные точки (20 нимбов).
         Vector3[] route = new Vector3[6];
         route[0] = Vector3.zero;
         for (int i = 0; i < cps.Length; i++)
            route[i + 1] = cps[i];

         for (int i = 0; i < 20; i++)
         {
            float t = (i + 1f) / 21f;
            Vector3 p = SampleRoute(route, t * cps.Length);
            GameObject ring = NewChild(ringsGroup, $"Ring_{i + 1}", p);
            ring.AddComponent<TrackRingMarker>();
         }

         GameObject finish = NewChild(authoringGo.transform, "FINISH", cps[cps.Length - 1] + Vector3.forward * 48f);
         finish.AddComponent<TrackFinishMarker>().boxSize = new Vector3(32f, 20f, 6f);

         var environmentGo = new GameObject("ParadiseEnvironment (только статический мир)");
         environmentGo.transform.position = Vector3.zero;
         root.SetEnvironment(environmentGo.AddComponent<TrackInstance>());

         // Сборка единых данных трассы в Resources; все точки сохраняются относительно START.
         TrackDefinition asset = TrackAuthoringTools.CollectFromRoot(root);

         var runtimeGo = new GameObject("RaceTrackRuntime (строится из TrackDefinition)");
         var view = runtimeGo.AddComponent<RaceTrackRuntimeView>();
         view.Definition = asset;
         EditorUtility.SetDirty(view);

         var ghostGo = new GameObject("GhostFlowBench (тестовый поток призраков)");
         var bench = ghostGo.AddComponent<GhostFlowBench>();
         bench.TrackView = view;
         bench.Definition = asset;
         EditorUtility.SetDirty(bench);

         bool saved = EditorSceneManager.SaveScene(scene, RaceScenePath);
         if (!saved)
         {
            Debug.LogError("[RaceSceneSetup] Не удалось сохранить сцену: " + RaceScenePath);
            return;
         }

         AddToBuildSettings(RaceScenePath);
         AssetDatabase.SaveAssets();

         // Возвращаем пользователя в его исходную сцену (например Main), чтобы не сбить работу.
         if (!string.IsNullOrEmpty(previousScenePath) && previousScenePath != RaceScenePath)
            EditorSceneManager.OpenScene(previousScenePath);

         Debug.Log($"[RaceSceneSetup] Сцена создана: {RaceScenePath}\n" +
                   "Добавлена в Build Settings без удаления прежних сцен. Без камер, EventSystem и света.\n" +
                   "Данные трассы: " + AssetDatabase.GetAssetPath(asset) + " (5 чекпоинтов POINT, арка FINISH, 20 колец Ring).");
      }

      private static Vector3 SampleRoute(Vector3[] points, float scaledT)
      {
         float maxIndex = points.Length - 1f;
         float clamped = Mathf.Clamp(scaledT, 0f, maxIndex);
         int i = Mathf.Min(Mathf.FloorToInt(clamped), points.Length - 2);
         float f = clamped - i;
         // Простая кривая Чебышёва/плавной дуги через sin-смещение высоты между точками.
         return Vector3.Lerp(points[i], points[i + 1], f) + Vector3.up * (Mathf.Sin(f * Mathf.PI) * 2.5f);
      }

      private static Transform CreateGroup(Transform parent, string name)
      {
         var group = new GameObject(name);
         group.transform.SetParent(parent, false);
         group.transform.localPosition = Vector3.zero;
         group.transform.localRotation = Quaternion.identity;
         return group.transform;
      }

      private static GameObject NewChild(Transform parent, string name, Vector3 localPos)
      {
         var go = new GameObject(name);
         go.transform.SetParent(parent, false);
         go.transform.localPosition = localPos;
         return go;
      }

      private static void AddToBuildSettings(string scenePath)
      {
         var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
         foreach (EditorBuildSettingsScene s in list)
         {
            if (s.path == scenePath)
            {
               s.enabled = true;
               EditorBuildSettings.scenes = list.ToArray();
               return;
            }
         }

         list.Add(new EditorBuildSettingsScene(scenePath, true));
         EditorBuildSettings.scenes = list.ToArray();
      }
   }
}
