using UnityEngine;

namespace TwinWings.Race
{
   // Метка на физическом теле участника гонки (Хара или фантом), умеющего собирать кольца.
   public sealed class RingCollectorBody : MonoBehaviour
   {
      [Tooltip("0 — локальный игрок (Хара), 1..N — фантомы/соперники.")]
      public int racerId;

      public bool isLocalPlayer;

      public static void Setup(GameObject bodyObject, int racerId, bool isLocalPlayer)
      {
         if (bodyObject == null)
            return;

         RingCollectorBody marker = bodyObject.GetComponent<RingCollectorBody>();
         if (marker == null)
            marker = bodyObject.AddComponent<RingCollectorBody>();

         marker.racerId = racerId;
         marker.isLocalPlayer = isLocalPlayer;
      }
   }
}
