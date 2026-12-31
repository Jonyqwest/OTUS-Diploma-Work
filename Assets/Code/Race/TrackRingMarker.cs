using UnityEngine;

namespace TwinWings.Race
{
   public sealed class TrackRingMarker : MonoBehaviour
   {
      [ContextMenu("Приземлить к поверхности")]
      private void ContextSnapToGround()
      {
         TrackSurfacePlacement.SnapToSurface(transform);
      }

      private void OnDrawGizmos()
      {
         Gizmos.color = Color.yellow;
         Gizmos.DrawWireSphere(transform.position, 2f);
      }
   }
}
