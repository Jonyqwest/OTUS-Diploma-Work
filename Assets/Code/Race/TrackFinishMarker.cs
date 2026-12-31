using UnityEngine;

namespace TwinWings.Race
{
   // Плоская линия финиша внутри финишного бокса. Local Z маркера — направление пересечения,
   // local X — ширина линии, local Y — допустимая высота прохождения.
   public sealed class TrackFinishMarker : MonoBehaviour
   {
      public Vector3 boxSize = new Vector3(24f, 20f, 6f);

      [HideInInspector] public float radius = 10f;

      private void OnDrawGizmos()
      {
         Vector3 safeSize = new Vector3(Mathf.Max(0.1f, boxSize.x), Mathf.Max(0.1f, boxSize.y), Mathf.Max(0.1f, boxSize.z));
         Matrix4x4 previousMatrix = Gizmos.matrix;
         Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
         Gizmos.color = new Color(1f, 0.55f, 0.15f, 0.85f);
         Gizmos.DrawWireCube(Vector3.zero, safeSize);
         Gizmos.color = new Color(1f, 0.35f, 0.2f, 1f);
         Gizmos.DrawLine(new Vector3(-safeSize.x * 0.5f, 0f, 0f), new Vector3(safeSize.x * 0.5f, 0f, 0f));
         Gizmos.DrawLine(Vector3.zero, Vector3.forward * safeSize.z);
         Gizmos.matrix = previousMatrix;
      }
   }
}
