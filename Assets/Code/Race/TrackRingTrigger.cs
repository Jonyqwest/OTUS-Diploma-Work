using UnityEngine;

namespace TwinWings.Race
{
   public sealed class TrackRingTrigger : MonoBehaviour
   {
      private int _ringId;
      private IRaceTrackInput _input;
      private Rigidbody _trackedBody;
      private bool _collected;

      public void Configure(int ringId, IRaceTrackInput input, Rigidbody trackedBody)
      {
         _ringId = ringId;
         _input = input;
         _trackedBody = trackedBody;
         _collected = false;
      }

      public void ResetRing()
      {
         _collected = false;
         gameObject.SetActive(true);
      }

      private void OnTriggerEnter(Collider other)
      {
         if (_collected || _input == null || _trackedBody == null)
            return;

         if (other.attachedRigidbody != _trackedBody)
            return;

         _collected = true;
         _input.PushRing(_ringId);
         gameObject.SetActive(false);
      }
   }
}
