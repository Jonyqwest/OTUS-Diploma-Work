using TwinWings.Race;
using UnityEditor;
using UnityEngine;

namespace TwinWings.Editor
{
   [CustomEditor(typeof(TrackAuthoringRoot))]
   public sealed class TrackAuthoringRootInspector : UnityEditor.Editor
   {
      public override void OnInspectorGUI()
      {
         DrawDefaultInspector();

         var root = (TrackAuthoringRoot)target;
         var store = new GhostTrackFileStore();
         int filesCount = store.CountFilesForTrack(root.trackId);

         EditorGUILayout.Space(10f);
         EditorGUILayout.LabelField("Записи фантомов", EditorStyles.boldLabel);
         EditorGUILayout.HelpBox(
            $"Трасса: {root.trackId}. Найдено файлов: {filesCount}.\n" +
            "Удаляются все сохранённые версии этой трассы (любой trackVersion) только по этому Track Id. " +
            "Записи других трасс не затрагиваются.", MessageType.None);

         bool enabled = !string.IsNullOrWhiteSpace(root.trackId) && filesCount > 0;
         using (new EditorGUI.DisabledScope(!enabled))
         {
            string buttonText = filesCount > 0
               ? $"Удалить фантомов на этой трассе ({filesCount})"
               : "Удалить фантомов на этой трассе";
            if (GUILayout.Button(buttonText, GUILayout.Height(30f)))
            {
               int deleted = store.DeleteAllForTrack(root.trackId);
               Debug.Log($"[Track] Для трассы '{root.trackId}' удалено записей фантомов: {deleted}. " +
                         "Другие трассы не затронуты. Если сейчас идёт Play, уже загруженные фантомы исчезнут при новом запуске гонки.");
               GUIUtility.ExitGUI();
            }
         }
      }
   }
}
