using UnityEngine;

namespace TwinWings.Race
{
   public sealed class TrackRingMarker : MonoBehaviour
   {
      private void OnDrawGizmos()
      {
         Gizmos.color = Color.yellow;
         Gizmos.DrawWireSphere(transform.position, 2f);
      }
   }
}
