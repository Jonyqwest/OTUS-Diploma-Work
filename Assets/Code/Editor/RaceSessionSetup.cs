using TwinWings.App.Race;
using TwinWings.Data;
using TwinWings.Race;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TwinWings.Editor
{
   public static class RaceSessionSetup
   {
      [MenuItem("TwinWings/Track/Debug/Подготовить сцену для петли гонки (отключить полигон, 15 участников)", false, 100)]
      public static void PrepareFullRaceDemo()
      {
         foreach (GhostFlowBench bench in Object.FindObjectsByType<GhostFlowBench>(FindObjectsSortMode.None))
         {
            bench.autoStart = false;
            bench.enabled = false;
            EditorUtility.SetDirty(bench);
         }

         RaceSessionRunner session = EnsureSessionObject();

         TrackDefinition def = session.Definition != null ? session.Definition
            : Resources.Load<TrackDefinition>("TrackDefinitions/paradise-tutorial-01");
         session.Definition = def;
         session.playSpawnSequence = true;
         session.spawnBackRowBots = true;
         session.backRowBotCount = 14;
         session.frameObserverCameraForShow = true;

         if (def != null)
         {
            def.maxGridSlots = 24;
            def.slotsPerRow = 9;
            EditorUtility.SetDirty(def);
            foreach (TrackAuthoringRoot root in Object.FindObjectsByType<TrackAuthoringRoot>(FindObjectsSortMode.None))
            {
               root.trackVersion = def.trackVersion;
               EditorUtility.SetDirty(root);
            }
         }

         AssetDatabase.SaveAssets();
         EditorSceneManager.MarkSceneDirty(session.gameObject.scene);
         Selection.activeGameObject = session.gameObject;

         Debug.Log($"[RaceSession] Сцена подготовлена: старый полигон ОТКЛЮЧЁН, RaceSessionRunner активен (конусы включены, " +
                   $"ботов массовки {session.backRowBotCount}, MaxGridSlots=24, версия {(def != null ? def.trackVersion : 0)}). " +
                   "Просто нажми Play и смотри в окно Game.");
      }

      [MenuItem("TwinWings/Track/Debug/Добавить петлю гонки (сессия) в открытую сцену", false, 100)]
      public static void AddSessionToOpenScene()
      {
         EnsureSessionObject();
      }

      [MenuItem("TwinWings/Track/Инструменты расстановки/Вынести RaceSessionRunner на отдельный объект", false, 20)]
      public static void MoveSessionToOwnGameObject()
      {
         RaceSessionRunner existing = Object.FindAnyObjectByType<RaceSessionRunner>();
         if (existing == null)
         {
            Debug.LogWarning("[RaceSession] На открытой сцене не найден RaceSessionRunner — переносить нечего.");
            return;
         }

         string sourceName = existing.gameObject.name;
         var go = new GameObject("RaceSession (петля гонки)");
         go.transform.SetParent(null, false);
         go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
         Undo.RegisterCreatedObjectUndo(go, "Create dedicated RaceSession root");

         var session = go.AddComponent<RaceSessionRunner>();
         EditorUtility.CopySerialized(existing, session);

         // У отдельной сессии свой рантайм-строитель трассы, чтобы не ссылаться на компонент CameraDirector.
         var view = go.GetComponent<RaceTrackRuntimeView>();
         if (view == null)
            view = go.AddComponent<RaceTrackRuntimeView>();
         view.Definition = session.Definition;
         session.TrackView = view;

         Undo.DestroyObjectImmediate(existing);
         EditorUtility.SetDirty(view);
         EditorUtility.SetDirty(session);
         EditorUtility.SetDirty(go);
         EditorSceneManager.MarkSceneDirty(go.scene);
         Selection.activeGameObject = go;

         Debug.Log($"[RaceSession] Компонент перенесён с объекта '{sourceName}' на отдельный узел '{go.name}'. " +
                   "Все настройки сохранены, CameraDirector и его камерные компоненты не тронуты. Сохрани сцену (Ctrl/Cmd+S).");
      }

      private static RaceSessionRunner EnsureSessionObject()
      {
         RaceSessionRunner existing = Object.FindAnyObjectByType<RaceSessionRunner>();
         if (existing != null)
         {
            existing.enabled = true;
            Selection.activeGameObject = existing.gameObject;
            return existing;
         }

         RaceTrackRuntimeView view = Object.FindAnyObjectByType<RaceTrackRuntimeView>();
         var go = new GameObject("RaceSessionRunner (петля гонки)");
         if (view != null)
         {
            var ownView = go.AddComponent<RaceTrackRuntimeView>();
            ownView.Definition = view.Definition;
         }

         var session = go.AddComponent<RaceSessionRunner>();
         session.Definition = view != null && view.Definition != null
            ? view.Definition
            : Resources.Load<TrackDefinition>("TrackDefinitions/paradise-tutorial-01");

         EditorUtility.SetDirty(go);
         EditorSceneManager.MarkSceneDirty(go.scene);
         Selection.activeGameObject = go;

         Debug.Log($"[RaceSession] Петля гонки добавлена на сцену {go.scene.name}.");
         return session;
      }
   }
}
