using UnityEngine;

namespace Core.Character.Surface
{
   public sealed class SurfaceContactTracker : MonoBehaviour
   {
      private const float ContactRetention = 0.15f;
      private const float MaxGroundAngle = 65f;

      private Collider _groundCollider;
      private float _bestNormalY;
      private float _lastGroundContactTime = float.NegativeInfinity;

      public Collider GroundCollider
      {
         get
         {
            if (Time.time - _lastGroundContactTime > ContactRetention)
               return null;
            return _groundCollider;
         }
      }

      private void OnCollisionStay(Collision collision)
      {
         float bestY = -1f;
         for (int i = 0; i < collision.contactCount; i++)
            bestY = Mathf.Max(bestY, collision.GetContact(i).normal.y);

         if (bestY < Mathf.Cos(MaxGroundAngle * Mathf.Deg2Rad))
            return;

         if (Time.time - _lastGroundContactTime > ContactRetention)
         {
            _groundCollider = null;
            _bestNormalY = 0f;
         }

         _lastGroundContactTime = Time.time;
         if (_groundCollider == null || bestY >= _bestNormalY)
         {
            _groundCollider = collision.collider;
            _bestNormalY = bestY;
         }
      }

      private void OnCollisionExit(Collision collision)
      {
         if (_groundCollider == collision.collider)
            _groundCollider = null;
      }

      private void OnDisable()
      {
         _groundCollider = null;
         _lastGroundContactTime = float.NegativeInfinity;
      }
   }
}
