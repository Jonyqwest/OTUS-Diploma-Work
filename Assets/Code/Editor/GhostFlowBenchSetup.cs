using TwinWings.Race;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TwinWings.Editor
{
   public static class GhostFlowBenchSetup
   {
      [MenuItem("TwinWings/Track/Debug/Добавить тестовых призраков в открытую сцену", false, 100)]
      public static void AddBenchToOpenScene()
      {
         RaceTrackRuntimeView view = Object.FindAnyObjectByType<RaceTrackRuntimeView>();
         if (view == null)
         {
            Debug.LogWarning("[GhostBench] В открытой сцене нет RaceTrackRuntimeView. Сначала открой сцену трассы Race_ParadiseTutorial (Assets/Game/!Scenes).");
            return;
         }

         var existing = Object.FindObjectsByType<GhostFlowBench>(FindObjectsSortMode.None);
         if (existing.Length > 0)
         {
            Debug.Log("[GhostBench] Тестовый полигон призраков уже есть на этой сцене — дубль не добавлен.");
            return;
         }

         var go = new GameObject("GhostFlowBench (тестовый поток призраков)");
         var bench = go.AddComponent<GhostFlowBench>();
         bench.TrackView = view;
         bench.Definition = view.Definition;
         EditorUtility.SetDirty(bench);

         EditorSceneManager.MarkSceneDirty(go.scene);
         EditorSceneManager.SaveScene(go.scene);

         Debug.Log("[GhostBench] Добавлен и сохранён в сцене: " + go.scene.name + ". Теперь нажми Play — призраки полетят через чекпоинты и кольца. Отключается галочкой autoStart в инспекторе.");
      }
   }
}
