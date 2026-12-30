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
         _order = order;
         _isFinish = isFinish;
         _input = input;
         _fallbackPlayerBody = trackedBody;
         isChecked = false;

         if (_triggerCollider == null)
            _triggerCollider = GetComponent<Collider>();
         if (_triggerCollider == null)
            return;

         _triggerCollider.isTrigger = true;
         Vector3 scale = transform.lossyScale;
         if (_triggerCollider is SphereCollider sphere)
         {
            float sx = Mathf.Max(0.01f, Mathf.Abs(scale.x));
            sphere.radius = worldRadius / sx;
         }
         else if (_triggerCollider is BoxCollider box)
         {
            Vector3 s = new Vector3(Mathf.Max(0.01f, Mathf.Abs(scale.x)), Mathf.Max(0.01f, Mathf.Abs(scale.y)), Mathf.Max(0.01f, Mathf.Abs(scale.z)));
            float width = Mathf.Max(4f, worldRadius * 2f);
            float height = Mathf.Max(4f, worldRadius * 1.2f);
            // Глубокий триггер по Z, чтобы на скорости полёта не проскочить ворота между физическими тиками.
            box.size = new Vector3(width / s.x, height / s.y, Mathf.Max(10f, worldRadius) / s.z);
         }
      }

      public void ResetBeacon()
      {
         isChecked = false;
      }

      private void OnTriggerEnter(Collider other)
      {
         if (_input == null)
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
