using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace TwinWings.Race
{
   public sealed class TrackCheckpointMarker : MonoBehaviour
   {
      public int order = 1;
      public float radius = 12f;
      [Tooltip("Подъём префаба POINT над точкой основания. Pivot POINT — центр эффекта, а не земля.")]
      public float baseHeightOffset = 4.5f;

      private const int CircleSegments = 32;

#if UNITY_EDITOR
      private static GUIStyle _labelStyle;
#endif

      [ContextMenu("Приземлить основание к поверхности")]
      private void ContextSnapToGround()
      {
         if (!TrackSurfacePlacement.SnapToSurface(transform))
            Debug.LogWarning($"[Track] Для POINT {order} поверхность под маркером не найдена.");
      }

      private void OnDrawGizmos()
      {
         // Постоянная метка точки опоры префаба: она видна даже тогда, когда частицы POINT ещё не играют.
         Matrix4x4 previousMatrix = Gizmos.matrix;
         Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
         Gizmos.color = new Color(0.2f, 0.95f, 1f, 1f);

         DrawHorizontalCircle(2.2f, 0.05f);
         Gizmos.DrawLine(new Vector3(-3.2f, 0.05f, 0f), new Vector3(3.2f, 0.05f, 0f));
         Gizmos.DrawLine(new Vector3(0f, 0.05f, -3.2f), new Vector3(0f, 0.05f, 3.2f));
         Gizmos.DrawLine(Vector3.zero, Vector3.up * 5f);
         Gizmos.DrawWireSphere(Vector3.zero, 0.35f);
         Gizmos.matrix = previousMatrix;

#if UNITY_EDITOR
         if (_labelStyle == null)
         {
            _labelStyle = new GUIStyle(EditorStyles.boldLabel);
            _labelStyle.normal.textColor = new Color(0.2f, 0.95f, 1f, 1f);
         }
         Vector3 labelPosition = transform.position + Vector3.up * 5.5f;
         Handles.Label(labelPosition + Vector3.down * 0.12f, $"POINT {order}", EditorStyles.boldLabel);
         Handles.Label(labelPosition, $"POINT {order}", _labelStyle);
#endif
      }

      private void OnDrawGizmosSelected()
      {
         // Большой радиус триггера нужен при проверке только выбранного чекпоинта, а не при всей расстановке.
         Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.8f);
         Gizmos.DrawWireSphere(transform.position, radius);
      }

      private void DrawHorizontalCircle(float radius, float height)
      {
         for (int i = 0; i < CircleSegments; i++)
         {
            float a0 = i * Mathf.PI * 2f / CircleSegments;
            float a1 = (i + 1) * Mathf.PI * 2f / CircleSegments;
            Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, height, Mathf.Sin(a0) * radius);
            Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, height, Mathf.Sin(a1) * radius);
            Gizmos.DrawLine(p0, p1);
         }
      }
   }
}
