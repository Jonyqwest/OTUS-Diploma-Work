using UnityEngine;

namespace TwinWings.Race
{
   // Компонент на префабах POINT / FINISH из первой версии игры.
   // Сохранены имена сериализованных полей (fallowTheTarget, targetHeight, isChecked) оригинального CheckPoint.cs.
   // Звук и зачёт срабатывают ТОЛЬКО для локального игрока (Хара) и один раз до сброса трассы.
   public sealed class TrackBeaconView : MonoBehaviour
   {
      public Transform fallowTheTarget;
      public float targetHeight;
      public bool isChecked;

      private int _order;
      private bool _isFinish;
      private IRaceTrackInput _input;
      private Rigidbody _fallbackPlayerBody;
      private AudioSource _audio;
      private Collider _triggerCollider;
      private bool _enableColliderCallbacks = true;

      private void Awake()
      {
         _audio = GetComponent<AudioSource>();
         _triggerCollider = GetComponent<Collider>();
         if (_triggerCollider != null)
            _triggerCollider.isTrigger = true;
      }

      private void Update()
      {
         if (fallowTheTarget != null)
            transform.position = new Vector3(fallowTheTarget.position.x, fallowTheTarget.position.y + targetHeight, fallowTheTarget.position.z);
      }

      public void Configure(int order, float worldRadius, bool isFinish, IRaceTrackInput input, Rigidbody trackedBody)
      {
         ConfigureInternal(order, worldRadius, Vector3.zero, false, isFinish, input, trackedBody, true);
      }

      // У финишного бокса зачёт делает FinishLineCrossingMath, а коллайдер остаётся только визуальным габаритом.
      public void ConfigureFinishBox(Vector3 boxSize, IRaceTrackInput input, Rigidbody trackedBody)
      {
         ConfigureInternal(0, 1f, boxSize, true, true, input, trackedBody, false);
      }

      private void ConfigureInternal(int order, float worldRadius, Vector3 requestedBoxSize, bool hasBox,
         bool isFinish, IRaceTrackInput input, Rigidbody trackedBody, bool enableColliderCallbacks)
      {
         _order = order;
         _isFinish = isFinish;
         _input = input;
         _fallbackPlayerBody = trackedBody;
         _enableColliderCallbacks = enableColliderCallbacks;
         isChecked = false;

         if (_triggerCollider == null)
            _triggerCollider = GetComponent<Collider>();
         if (hasBox && _triggerCollider != null && !(_triggerCollider is BoxCollider))
         {
            Destroy(_triggerCollider);
            _triggerCollider = null;
         }
         if (hasBox && _triggerCollider == null)
            _triggerCollider = gameObject.AddComponent<BoxCollider>();
         if (_triggerCollider == null)
            return;

         _triggerCollider.isTrigger = true;
         Vector3 scale = transform.lossyScale;
         Vector3 safeScale = new Vector3(Mathf.Max(0.01f, Mathf.Abs(scale.x)),
            Mathf.Max(0.01f, Mathf.Abs(scale.y)), Mathf.Max(0.01f, Mathf.Abs(scale.z)));
         if (hasBox && _triggerCollider is BoxCollider sizedBox)
         {
            sizedBox.center = Vector3.zero;
            sizedBox.size = new Vector3(requestedBoxSize.x / safeScale.x, requestedBoxSize.y / safeScale.y, requestedBoxSize.z / safeScale.z);
         }
         else if (_triggerCollider is SphereCollider sphere)
         {
            sphere.radius = worldRadius / safeScale.x;
         }
         else if (_triggerCollider is BoxCollider box)
         {
            float width = Mathf.Max(4f, worldRadius * 2f);
            float height = Mathf.Max(4f, worldRadius * 1.2f);
            box.size = new Vector3(width / safeScale.x, height / safeScale.y, Mathf.Max(10f, worldRadius) / safeScale.z);
         }
      }

      public void ResetBeacon()
      {
         isChecked = false;
      }

      private void OnTriggerEnter(Collider other)
      {
         if (!_enableColliderCallbacks || _input == null)
            return;

         Rigidbody body = other.attachedRigidbody;
         if (body == null)
            return;

         RingCollectorBody marker = body.GetComponent<RingCollectorBody>();

         // Фантомы засчитываются ТОЛЬКО реальным физическим входом в триггер финиша.
         // Ветка идёт до проверки isChecked, чтобы касание маяка игроком не глушило призраков (и наоборот).
         if (_isFinish && marker != null && !marker.isLocalPlayer && marker.racerId > 0)
         {
            _input.PushFinishCrossing(marker.racerId);
            return;
         }

         if (isChecked)
            return;

         bool isPlayer = false;
         if (marker != null)
            isPlayer = marker.isLocalPlayer || marker.racerId == 0;
         else if (_fallbackPlayerBody != null)
            isPlayer = body == _fallbackPlayerBody;

         if (!isPlayer)
            return;

         isChecked = true;
         if (_audio != null)
            _audio.Play();

         if (!_isFinish && _order > 0)
            _input.PushCheckpoint(_order);
         else if (_isFinish)
            _input.PushFinish();
      }
   }
}
