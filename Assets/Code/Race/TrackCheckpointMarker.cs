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
         Matrix4x4 previousMatrix = Gizmos.matrix;
         Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
         Vector3 ringCenter = new Vector3(0f, baseHeightOffset, 0f);
         float ringRadius = Mathf.Max(0.5f, radius);

         // Маленькая метка основания и линия к реальному центру поднятого превью POINT.
         Gizmos.color = new Color(0.2f, 0.95f, 1f, 0.65f);
         DrawHorizontalCircle(2.2f, 0.05f);
         Gizmos.DrawLine(new Vector3(-3.2f, 0.05f, 0f), new Vector3(3.2f, 0.05f, 0f));
         Gizmos.DrawLine(new Vector3(0f, 0.05f, -3.2f), new Vector3(0f, 0.05f, 3.2f));
         Gizmos.DrawLine(Vector3.zero, ringCenter);
         Gizmos.DrawWireSphere(Vector3.zero, 0.3f);

         DrawRingGizmo(ringCenter, ringRadius, new Color(0.2f, 0.95f, 1f, 0.95f));
         Gizmos.matrix = previousMatrix;

#if UNITY_EDITOR
         if (_labelStyle == null)
         {
            _labelStyle = new GUIStyle(EditorStyles.boldLabel);
            _labelStyle.normal.textColor = new Color(0.2f, 0.95f, 1f, 1f);
         }
         Vector3 worldLabelPosition = transform.TransformPoint(
            ringCenter + new Vector3(0f, ringRadius + 1.5f, 0f));
         Handles.Label(worldLabelPosition, $"POINT {order}", _labelStyle);
#endif
      }

      private void OnDrawGizmosSelected()
      {
         Matrix4x4 previousMatrix = Gizmos.matrix;
         Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
         Vector3 ringCenter = new Vector3(0f, baseHeightOffset, 0f);
         float ringRadius = Mathf.Max(0.5f, radius);

         // Дополнительный контур с толщиной вдоль оси прохождения — хорошо виден сбоку.
         DrawRingGizmo(ringCenter + Vector3.forward * 0.18f, ringRadius * 1.03f,
            new Color(1f, 0.85f, 0.25f, 0.9f));
         DrawRingGizmo(ringCenter - Vector3.forward * 0.18f, ringRadius * 1.03f,
            new Color(1f, 0.85f, 0.25f, 0.9f));

         // Двунаправленная ось локального Z помогает понять, какой стороной кольцо развёрнуто.
         Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.95f);
         float axisLength = ringRadius * 1.35f;
         Gizmos.DrawLine(ringCenter - Vector3.forward * axisLength, ringCenter + Vector3.forward * axisLength);
         Gizmos.matrix = previousMatrix;
      }

      private void DrawRingGizmo(Vector3 center, float radius, Color color)
      {
         Gizmos.color = color;
         DrawVerticalCircle(center, radius);
         DrawVerticalCircle(center, radius * 0.92f);

         // Зелёный штрих наверху показывает локальный +Y кольца (не мировой вверх).
         Gizmos.color = new Color(0.35f, 1f, 0.4f, 1f);
         Vector3 top = center + Vector3.up * (radius * 0.96f);
         Gizmos.DrawLine(top - Vector3.right * (radius * 0.12f), top + Vector3.right * (radius * 0.12f));
         Gizmos.DrawLine(center, center + Vector3.up * (radius * 0.45f));
      }

      private void DrawVerticalCircle(Vector3 center, float radius)
      {
         // Префаб POINT строит Circle-эффект в локальной XY: плоскость XY, нормаль — локальный Z.
         for (int i = 0; i < CircleSegments; i++)
         {
            float a0 = i * Mathf.PI * 2f / CircleSegments;
            float a1 = (i + 1) * Mathf.PI * 2f / CircleSegments;
            Vector3 p0 = center + new Vector3(Mathf.Cos(a0) * radius, Mathf.Sin(a0) * radius, 0f);
            Vector3 p1 = center + new Vector3(Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius, 0f);
            Gizmos.DrawLine(p0, p1);
         }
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
