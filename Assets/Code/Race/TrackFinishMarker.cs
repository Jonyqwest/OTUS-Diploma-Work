using UnityEngine;

namespace TwinWings.Race
{
   // Точная позиция, поворот и радиус настоящего триггера финиша.
   public sealed class TrackFinishMarker : MonoBehaviour
   {
      public float radius = 10f;

      private void OnDrawGizmos()
      {
         Gizmos.color = new Color(1f, 0.55f, 0.15f, 1f);
         Gizmos.DrawWireSphere(transform.position, Mathf.Max(0.1f, radius));
         Gizmos.DrawRay(transform.position, transform.forward * Mathf.Max(2f, radius));
      }
   }
}
