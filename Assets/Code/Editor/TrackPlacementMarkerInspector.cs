using TwinWings.Race;
using UnityEditor;
using UnityEngine;

namespace TwinWings.Editor
{
   public abstract class TrackSurfaceMarkerInspector : UnityEditor.Editor
   {
      public override void OnInspectorGUI()
      {
         DrawDefaultInspector();
         EditorGUILayout.Space(8f);

         if (GUILayout.Button("Приземлить к поверхности", GUILayout.Height(28f)))
         {
            int grounded = 0;
            foreach (Object item in targets)
            {
               if (item is Component component && TrackSurfacePlacement.SnapToSurface(component.transform))
                  grounded++;
            }
            Debug.Log($"[Track] Приземление из Inspector: выполнено для {grounded} из {targets.Length} маркеров. " +
                      "Действие разовое, отмена — Ctrl/Cmd+Z.");
            GUIUtility.ExitGUI();
         }
      }
   }

   [CustomEditor(typeof(TrackCheckpointMarker))]
   [CanEditMultipleObjects]
   public sealed class TrackCheckpointMarkerInspector : TrackSurfaceMarkerInspector
   {
   }

   [CustomEditor(typeof(TrackRingMarker))]
   [CanEditMultipleObjects]
   public sealed class TrackRingMarkerInspector : TrackSurfaceMarkerInspector
   {
   }

   [CustomEditor(typeof(TrackStartMarker))]
   [CanEditMultipleObjects]
   public sealed class TrackStartMarkerInspector : TrackSurfaceMarkerInspector
   {
   }

   [CustomEditor(typeof(TrackFinishMarker))]
   [CanEditMultipleObjects]
   public sealed class TrackFinishMarkerInspector : TrackSurfaceMarkerInspector
   {
   }
}
