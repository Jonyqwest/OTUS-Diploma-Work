using UnityEngine;

namespace TwinWings.Race
{
   // Явный центр и направление стартовой решётки. Слот 0 находится точно в этой позиции,
   // остальные строятся от его forward/right по правилам StartGridRules.
   public sealed class TrackStartMarker : MonoBehaviour
   {
      private void OnDrawGizmos()
      {
         Gizmos.color = new Color(0.25f, 1f, 0.45f, 1f);
         Gizmos.DrawWireSphere(transform.position, 2f);
         Gizmos.DrawRay(transform.position, transform.forward * 10f);
         Gizmos.DrawLine(transform.position + transform.forward * 10f,
            transform.position + transform.forward * 7f + transform.right * 1.5f);
         Gizmos.DrawLine(transform.position + transform.forward * 10f,
            transform.position + transform.forward * 7f - transform.right * 1.5f);
      }
   }
}
