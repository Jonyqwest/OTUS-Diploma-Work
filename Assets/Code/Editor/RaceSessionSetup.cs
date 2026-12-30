using TwinWings.App.Race;
using TwinWings.Race;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TwinWings.Editor
{
   public static class RaceSessionSetup
   {
      [MenuItem("TwinWings/Track/Добавить петлю гонки (сессия) в открытую сцену")]
      public static void AddSessionToOpenScene()
      {
         RaceSessionRunner existing = Object.FindAnyObjectByType<RaceSessionRunner>();
         if (existing != null)
         {
            Debug.Log("[RaceSession] На этой сцене уже есть RaceSessionRunner — дубль не добавлен.");
            Selection.activeGameObject = existing.gameObject;
            return;
         }

         RaceTrackRuntimeView view = Object.FindAnyObjectByType<RaceTrackRuntimeView>();
         var go = new GameObject("RaceSessionRunner (петля гонки)");
         if (view != null)
         {
            go.transform.SetParent(view.transform, false);
            view = go.AddComponent<RaceTrackRuntimeView>();
         }

         var session = go.AddComponent<RaceSessionRunner>();
         EditorUtility.SetDirty(go);
         EditorSceneManager.MarkSceneDirty(go.scene);

         Debug.Log($"[RaceSession] Петля гонки добавлена на сцену {go.scene.name}. " +
                   "Нажми Play: обратный отсчёт → гонка с ангелами → пересечение FINISH даст награду и сохранит твой трек. " +
                   "R — ещё раз без перезагрузки сцены, H — обзор/выгрузка.");
      }
   }
}
