using System.Collections;
using TwinWings.Domains.Track;
using UnityEngine;

namespace TwinWings.Race
{
   // Визуал и триггер префаба Ring из первой версии игры — с окном «догорания».
   // Любое касание (Хары или фантома) запускает вспышку и схлопывание; пока кольцо не скрылось,
   // другие гонщики успевают перехватить его и получить своё очко. Звук — только для игрока.
   // Имена сериализованных полей совпадают с оригинальным Ring.prefab.
   public sealed class RingCollectibleView : MonoBehaviour
   {
      public float speed = -100f;

      [Tooltip("Длительность окна, секунд: от первого касания (вспышка и начало сжатия) до скрытия кольца.")]
      [Range(0.1f, 1f)] public float collapseDuration = 0.24f;

      [SerializeField, HideInInspector] private GameObject ringPref;
      [SerializeField] private GameObject flash;
      [SerializeField] private ParticleSystem particle;

      private const int LocalPlayerDefaultRacerId = 0;

      private RingClaimWindow _window;
      private SphereCollider _collider;
      private AudioSource _audio;
      private IRaceTrackInput _input;
      private Rigidbody _fallbackPlayerBody;
      private Vector3 _initialScale = Vector3.one;
      private bool _playerSoundPlayed;
      private int _ringId = -1;
      private Coroutine _collapseRoutine;

      private void Awake()
      {
         _initialScale = transform.localScale;
         _collider = GetComponent<SphereCollider>();
         _audio = GetComponent<AudioSource>();
         EnsureWindow();
         if (flash != null)
            flash.SetActive(false);
      }

      private void Update()
      {
         // Точная формула вращения из старого ringScript.
         transform.Rotate(0f, -speed * Time.deltaTime, 0f);
      }

      private void EnsureWindow()
      {
         if (_window == null)
            _window = new RingClaimWindow(collapseDuration);
      }

      public void Configure(int ringId, IRaceTrackInput input, Rigidbody trackedBody)
      {
         if (_window == null)
            _initialScale = transform.localScale;

         _ringId = ringId;
         _input = input;
         _fallbackPlayerBody = trackedBody;
         EnsureWindow();
      }

      public void ResetRing()
      {
         // Вызывается извне — в том числе когда GameObject уже скрыт.
         gameObject.SetActive(true);
         if (_collapseRoutine != null)
         {
            StopCoroutine(_collapseRoutine);
            _collapseRoutine = null;
         }

         EnsureWindow();
         _window.Reset();
         _playerSoundPlayed = false;
         transform.localScale = _initialScale;

         if (ringPref != null)
            ringPref.SetActive(true);
         if (_collider != null)
            _collider.enabled = true;
         if (flash != null)
            flash.SetActive(false);
         if (particle != null)
            particle.Stop();
      }

      private void OnTriggerEnter(Collider other)
      {
         EnsureWindow();
         if (!_window.IsOpenAt(Time.time) && _collapseRoutine == null && !gameObject.activeSelf)
            return;

         Rigidbody body = other.attachedRigidbody;
         if (body == null)
            return;

         int racerId;
         bool isLocalPlayer;
         RingCollectorBody marker = body.GetComponent<RingCollectorBody>();
         if (marker != null)
         {
            racerId = marker.racerId;
            isLocalPlayer = marker.isLocalPlayer || racerId == LocalPlayerDefaultRacerId;
         }
         else if (_fallbackPlayerBody != null && body == _fallbackPlayerBody)
         {
            racerId = LocalPlayerDefaultRacerId;
            isLocalPlayer = true;
         }
         else
         {
            return;
         }

         if (!_window.TryClaim(racerId, Time.time))
            return;

         _input?.PushRingPickup(new RingPickupSignal(_ringId, racerId, isLocalPlayer));

         // Визуал срабатывает на любого соперника; звук — только для Хары.
         if (flash != null)
            flash.SetActive(true);
         if (particle != null)
            particle.Play();

         if (isLocalPlayer && !_playerSoundPlayed)
         {
            _playerSoundPlayed = true;
            if (_audio != null)
               _audio.Play();
         }

         // Окно запускается строго от первого касания и не продлевается следующими.
         if (_collapseRoutine == null)
            _collapseRoutine = StartCoroutine(CollapseRoutine());
      }

      private IEnumerator CollapseRoutine()
      {
         float endTime = Time.time + Mathf.Max(0.05f, collapseDuration);
         while (Time.time < endTime)
         {
            float remaining = (endTime - Time.time) / collapseDuration;
            float factor = Mathf.Pow(Mathf.Clamp01(remaining), 1.6f);
            transform.localScale = _initialScale * Mathf.Max(0.03f, factor);
            yield return null;
         }

         _collapseRoutine = null;
         _window.MarkHidden();
         transform.localScale = _initialScale;
         if (particle != null)
            particle.Stop();
         if (flash != null)
            flash.SetActive(false);

         // Как в оригинале: кольцо полностью скрывается до рестарта трассы.
         if (_collider != null)
            _collider.enabled = false;
         if (ringPref != null)
            ringPref.SetActive(false);
         else
            gameObject.SetActive(false);
      }
   }
}
