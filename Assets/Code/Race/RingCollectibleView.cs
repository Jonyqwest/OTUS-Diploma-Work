using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TwinWings.Race
{
   // Визуал и триггер настоящего префаба кольца из первой версии игры.
   // Имена сериализованных полей speed/ringPref/flash/particle совпадают с оригинальным Ring.prefab,
   // поэтому связи внутри префаба подхватываются автоматически.
   public sealed class RingCollectibleView : MonoBehaviour
   {
      public float speed = -100f;

      [SerializeField, HideInInspector] private GameObject ringPref;
      [SerializeField] private GameObject flash;
      [SerializeField] private ParticleSystem particle;

      private const int LocalPlayerDefaultRacerId = 0;
      private readonly HashSet<int> _collectedByRacers = new();

      private SphereCollider _collider;
      private AudioSource _audio;
      private IRaceTrackInput _input;
      private Rigidbody _fallbackPlayerBody;
      private Vector3 _initialScale = Vector3.one;
      private bool _playerCollected;
      private Coroutine _scaleRoutine;
      private Coroutine _flashRoutine;

      private void Awake()
      {
         _initialScale = transform.localScale;
         _collider = GetComponent<SphereCollider>();
         _audio = GetComponent<AudioSource>();
         if (flash != null)
            flash.SetActive(false);
      }

      private void Update()
      {
         // Точно формула из старого ringScript: направление вращения зависит от знака speed в префабе.
         transform.Rotate(0f, -speed * Time.deltaTime, 0f);
      }

      public void Configure(int ringId, IRaceTrackInput input, Rigidbody trackedBody)
      {
         if (_input == null)
            _initialScale = transform.localScale;

         _ringId = ringId;
         _input = input;
         _fallbackPlayerBody = trackedBody;
      }

      private int _ringId = -1;

      public void ResetRing()
      {
         if (_scaleRoutine != null) StopCoroutine(_scaleRoutine);
         if (_flashRoutine != null) StopCoroutine(_flashRoutine);
         _scaleRoutine = null;
         _flashRoutine = null;

         _collectedByRacers.Clear();
         _playerCollected = false;
         gameObject.SetActive(true);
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
         if (_playerCollected)
            return;

         int racerId;
         bool isLocalPlayer;

         Rigidbody body = other.attachedRigidbody;
         RingCollectorBody marker = body != null ? body.GetComponent<RingCollectorBody>() : null;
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
            // Обычные стены, деревья и прочие объекты кольцо не реагируют.
            return;
         }

         // Каждый соперник собирает данное кольцо не более одного раза за проход гонки.
         if (!_collectedByRacers.Add(racerId))
            return;

         _input?.PushRingPickup(new RingPickupSignal(_ringId, racerId, isLocalPlayer));
         ReactFlash();

         if (isLocalPlayer)
            ReactPlayerCollect();
         else
            ReactGhostCollect();
      }

      private void ReactFlash()
      {
         if (flash != null)
            flash.SetActive(true);
         if (particle != null)
            particle.Play();

         if (_flashRoutine != null)
            StopCoroutine(_flashRoutine);
         _flashRoutine = StartCoroutine(FlashOffRoutine());
      }

      private IEnumerator FlashOffRoutine()
      {
         yield return new WaitForSeconds(0.18f);
         if (flash != null)
            flash.SetActive(false);
         _flashRoutine = null;
      }

      // Игрок собрал кольцо: звук, схлопывание как в оригинале и скрытие модели до рестарта гонки.
      private void ReactPlayerCollect()
      {
         _playerCollected = true;
         if (_collider != null)
            _collider.enabled = false;
         if (_audio != null)
            _audio.Play();

         if (_scaleRoutine != null)
            StopCoroutine(_scaleRoutine);
         _scaleRoutine = StartCoroutine(ShrinkAndHideRoutine());
      }

      private IEnumerator ShrinkAndHideRoutine()
      {
         Vector3 start = _initialScale;
         float time = 0f;
         while (time < 0.14f)
         {
            time += Time.deltaTime;
            transform.localScale = Vector3.Lerp(start, start * 0.05f, Mathf.Clamp01(time / 0.14f));
            yield return null;
         }

         transform.localScale = _initialScale;
         if (ringPref != null)
            ringPref.SetActive(false);
         else
            gameObject.SetActive(false);
         _scaleRoutine = null;
      }

      // Фантом собрал кольцо: кольцо «поддаётся» (пульс сжатия + эффекты), но остаётся для игрока.
      private void ReactGhostCollect()
      {
         if (_scaleRoutine != null)
            return;

         _scaleRoutine = StartCoroutine(GhostYieldPulseRoutine());
      }

      private IEnumerator GhostYieldPulseRoutine()
      {
         Vector3 start = _initialScale;
         Vector3 squeezed = start * 0.7f;
         float half = 0.11f;
         float time = 0f;

         while (time < half)
         {
            time += Time.deltaTime;
            transform.localScale = Vector3.Lerp(start, squeezed, Mathf.Clamp01(time / half));
            yield return null;
         }

         time = 0f;
         while (time < half)
         {
            time += Time.deltaTime;
            transform.localScale = Vector3.Lerp(squeezed, start, Mathf.Clamp01(time / half));
            yield return null;
         }

         transform.localScale = start;
         _scaleRoutine = null;
      }
   }
}
