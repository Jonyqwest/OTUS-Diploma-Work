using System.Collections.Generic;
using TwinWings.Data;
using UnityEngine;

namespace TwinWings.Race
{
   // Корень «сцены-сборочного стенда» трассы: маркеры-дети собираются в TrackDefinition.
   public sealed class TrackAuthoringRoot : MonoBehaviour
   {
      public string trackId = "paradise-tutorial-01";
      [Header("Тип гонки")]
      [Tooltip("Копируется в TrackDefinition при сборке. Ordered — строго по порядку; FreeOrder — все открыты.")]
      public TrackRaceType raceType = TrackRaceType.OrderedCheckpoints;
      public int trackVersion = 1;
      public int landscapeVersion = 1;
      public string sceneName = "Race_ParadiseTutorial";

      [Header("Линия маршрута в Scene view (только для редактирования)")]
      public bool drawRoutePreview = true;
      public Color routePreviewColor = new Color(0.75f, 0.95f, 1f, 0.45f);
      [Header("Предпросмотр (только в редакторе)")]
      public bool showRuntimePrefabsInEditor = true;

      [SerializeField] private TrackDefinition _definition;
      [SerializeField] private TrackInstance _environment;
      public TrackDefinition Definition => _definition;
      public TrackInstance Environment => _environment;

      public void SetDefinition(TrackDefinition definition) => _definition = definition;
      public void SetEnvironment(TrackInstance environment) => _environment = environment;

      private void OnDrawGizmos()
      {
         if (!drawRoutePreview)
            return;

         List<Vector3> points = new List<Vector3>();
         TrackStartMarker start = GetComponentInChildren<TrackStartMarker>(true);
         if (start != null)
            points.Add(start.transform.position);

         List<TrackCheckpointMarker> checkpoints = new List<TrackCheckpointMarker>(
            GetComponentsInChildren<TrackCheckpointMarker>(true));
         checkpoints.Sort((a, b) => a.order.CompareTo(b.order));
         foreach (TrackCheckpointMarker checkpoint in checkpoints)
         {
            if (checkpoint != null)
               points.Add(checkpoint.transform.position);
         }

         TrackFinishMarker finish = GetComponentInChildren<TrackFinishMarker>(true);
         if (finish != null)
            points.Add(finish.transform.position);

         Color previous = Gizmos.color;
         Gizmos.color = routePreviewColor;
         for (int i = 0; i < points.Count - 1; i++)
            DrawDashedLine(points[i], points[i + 1], 4f, 3f);
         Gizmos.color = previous;
      }

      private static void DrawDashedLine(Vector3 from, Vector3 to, float dashLength, float gapLength)
      {
         Vector3 delta = to - from;
         float distance = delta.magnitude;
         if (distance < 0.001f)
            return;

         Vector3 direction = delta / distance;
         for (float offset = 0f; offset < distance; offset += dashLength + gapLength)
         {
            Vector3 segmentStart = from + direction * offset;
            Vector3 segmentEnd = from + direction * Mathf.Min(offset + dashLength, distance);
            Gizmos.DrawLine(segmentStart, segmentEnd);
         }
      }
   }
}
