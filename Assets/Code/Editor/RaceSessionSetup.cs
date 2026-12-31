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
