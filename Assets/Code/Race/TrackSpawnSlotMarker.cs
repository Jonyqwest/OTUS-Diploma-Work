using UnityEngine;

namespace TwinWings.Race
{
   public sealed class TrackSpawnSlotMarker : MonoBehaviour
   {
      public int slotIndex;

      private void OnDrawGizmos()
      {
         Gizmos.color = Color.green;
         Gizmos.DrawWireSphere(transform.position, 1.5f);
         Gizmos.DrawRay(transform.position, transform.forward * 5f);
      }
   }
}
