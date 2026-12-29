using UnityEngine;

namespace TwinWings.Race
{
   public sealed class TrackCheckpointMarker : MonoBehaviour
   {
      public int order = 1;
      public float radius = 12f;

      private void OnDrawGizmos()
      {
         Gizmos.color = new Color(0.2f, 0.85f, 1f, 1f);
         Gizmos.DrawWireSphere(transform.position, radius);
      }
   }
}
