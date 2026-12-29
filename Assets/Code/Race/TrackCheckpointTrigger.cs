using UnityEngine;

namespace TwinWings.Race
{
   public sealed class TrackCheckpointTrigger : MonoBehaviour
   {
      private int _order;
      private IRaceTrackInput _input;
      private Rigidbody _trackedBody;

      public void Configure(int order, IRaceTrackInput input, Rigidbody trackedBody)
      {
         _order = order;
         _input = input;
         _trackedBody = trackedBody;
      }

      private void OnTriggerEnter(Collider other)
      {
         if (_input == null || _trackedBody == null)
            return;

         if (other.attachedRigidbody != _trackedBody)
            return;

         _input.PushCheckpoint(_order);
      }
   }
}
