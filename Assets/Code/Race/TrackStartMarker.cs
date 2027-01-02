using System.Collections.Generic;
using TwinWings.Data;
using TwinWings.Domains.Ghost;
using UnityEngine;

namespace TwinWings.Race
{
   // Явный центр и направление стартовой решётки. Слот 0 находится точно в этой позиции,
   // остальные строятся от его forward/right по правилам StartGridRules.
   public sealed class TrackStartMarker : MonoBehaviour
   {
      private const float CapsuleHeight = 2f;
      private const float CapsuleRadius = 0.65f;
      private const int CircleSegments = 16;

      [ContextMenu("Приземлить к поверхности")]
      private void ContextSnapToGround()
      {
         if (!TrackSurfacePlacement.SnapToSurface(transform))
            Debug.LogWarning("[Track] Для стартового маркера поверхность под ним не найдена.");
      }

      private void OnDrawGizmos()
      {
         TrackAuthoringRoot authoringRoot = GetComponentInParent<TrackAuthoringRoot>();
         TrackDefinition definition = authoringRoot != null ? authoringRoot.Definition : null;
         int totalSlots = definition != null && definition.maxGridSlots > 0
            ? definition.maxGridSlots
            : StartGridRules.DefaultMaxGridSlots;
         int slotsPerRow = definition != null ? definition.slotsPerRow : StartGridRules.DefaultSlotsPerRow;
         float columnStep = definition != null ? definition.columnSpacing : StartGridRules.DefaultColumnStep;
         float rowStep = definition != null ? definition.rowSpacing : StartGridRules.DefaultRowSpacing;

         List<TrackSpawnSlot> slots = StartGridRules.GenerateSlots(Vector3.zero, Quaternion.identity,
            totalSlots, slotsPerRow, columnStep, rowStep);
         for (int i = 0; i < slots.Count; i++)
         {
            Vector3 position = transform.position + transform.rotation * slots[i].position;
            Gizmos.color = i == 0
               ? new Color(0.25f, 1f, 0.45f, 1f)
               : new Color(0.3f, 0.8f, 0.45f, 0.75f);
            DrawWireCapsule(position, transform.rotation);
         }

         // Направление маршрута обозначено только у нулевого, центрального слота.
         Gizmos.color = new Color(0.25f, 1f, 0.45f, 1f);
         Vector3 tip = transform.position + transform.forward * 10f;
         Gizmos.DrawRay(transform.position, transform.forward * 10f);
         Gizmos.DrawLine(tip, transform.position + transform.forward * 7f + transform.right * 1.5f);
         Gizmos.DrawLine(tip, transform.position + transform.forward * 7f - transform.right * 1.5f);
      }

      private static void DrawWireCapsule(Vector3 basePosition, Quaternion rotation)
      {
         Matrix4x4 previousMatrix = Gizmos.matrix;
         // basePosition — опора и ступни персонажа. Центр капсулы находится на половине её высоты выше.
         Vector3 capsuleCenter = basePosition + rotation * Vector3.up * (CapsuleHeight * 0.5f);
         Gizmos.matrix = Matrix4x4.TRS(capsuleCenter, rotation, Vector3.one);

         float bottomY = -CapsuleHeight * 0.5f;
         float bottomCrossY = bottomY + 0.03f;
         Gizmos.DrawLine(new Vector3(-0.85f, bottomCrossY, 0f), new Vector3(0.85f, bottomCrossY, 0f));
         Gizmos.DrawLine(new Vector3(0f, bottomCrossY, -0.85f), new Vector3(0f, bottomCrossY, 0.85f));

         float halfCylinder = CapsuleHeight * 0.5f - CapsuleRadius;
         DrawCircle(new Vector3(0f, halfCylinder, 0f));
         DrawCircle(new Vector3(0f, -halfCylinder, 0f));

         Vector3[] directions = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
         for (int i = 0; i < directions.Length; i++)
         {
            Vector3 direction = directions[i];
            Vector3 bottom = direction * CapsuleRadius + Vector3.up * -halfCylinder;
            Vector3 top = direction * CapsuleRadius + Vector3.up * halfCylinder;
            Gizmos.DrawLine(bottom, top);
         }

         DrawCapArc(Vector3.right, halfCylinder, false);
         DrawCapArc(Vector3.forward, halfCylinder, false);
         DrawCapArc(Vector3.right, -halfCylinder, true);
         DrawCapArc(Vector3.forward, -halfCylinder, true);

         Gizmos.matrix = previousMatrix;
      }

      private static void DrawCircle(Vector3 center)
      {
         for (int i = 0; i < CircleSegments; i++)
         {
            float a0 = i * Mathf.PI * 2f / CircleSegments;
            float a1 = (i + 1) * Mathf.PI * 2f / CircleSegments;
            Vector3 p0 = center + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * CapsuleRadius;
            Vector3 p1 = center + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * CapsuleRadius;
            Gizmos.DrawLine(p0, p1);
         }
      }

      private static void DrawCapArc(Vector3 axis, float centerY, bool bottom)
      {
         for (int i = 0; i < CircleSegments / 2; i++)
         {
            float t0 = i / (float)(CircleSegments / 2);
            float t1 = (i + 1) / (float)(CircleSegments / 2);
            float a0 = bottom ? Mathf.PI + t0 * Mathf.PI : t0 * Mathf.PI;
            float a1 = bottom ? Mathf.PI + t1 * Mathf.PI : t1 * Mathf.PI;
            Vector3 p0 = axis * (Mathf.Cos(a0) * CapsuleRadius) + Vector3.up * (centerY + Mathf.Sin(a0) * CapsuleRadius);
            Vector3 p1 = axis * (Mathf.Cos(a1) * CapsuleRadius) + Vector3.up * (centerY + Mathf.Sin(a1) * CapsuleRadius);
            Gizmos.DrawLine(p0, p1);
         }
      }
   }
}
