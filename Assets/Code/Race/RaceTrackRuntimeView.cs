using System.Collections.Generic;
using TwinWings.Data;
using TwinWings.Domains.Track;
using UnityEngine;

namespace TwinWings.Race
{
   // Рантайм-строитель представления трассы ИЗ ДАННЫХ TrackDefinition.
   // Чекпоинты — префаб POINT, финиш — префаб FINISH, кольца — префаб Ring из первой версии игры.
   // Позиции и радиусы берутся из конфига, префабы сохраняют свой авторский визуальный масштаб.
   public sealed class RaceTrackRuntimeView : MonoBehaviour
   {
      private const int CircleSegments = 32;
      private const float RingPickupRadius = 3.5f;

      [SerializeField] private TrackDefinition _definition;
      [SerializeField] private GameObject _checkpointPrefab;
      [SerializeField] private GameObject _finishPrefab;
      [SerializeField] private GameObject _ringPrefab;

      private GameObject _generatedRoot;
      private readonly List<TrackRingTrigger> _rings = new();
      private readonly List<RingCollectibleView> _ringViews = new();
      private readonly List<TrackBeaconView> _beacons = new();
      private readonly Dictionary<int, List<GameObject>> _checkpointVisualObjects = new Dictionary<int, List<GameObject>>();
      private readonly List<Vector3> _compassTargetPositions = new List<Vector3>();
      private NextCheckpointCompass _compass;
      private Rigidbody _trackedBody;

      public TrackDefinition Definition
      {
         get => _definition;
         set => _definition = value;
      }

      public TrackInstance TrackInstance { get; set; }

      public void Build(IRaceTrackInput input, Rigidbody trackedBody)
      {
         ClearGenerated();
         if (_definition == null || input == null)
         {
            Debug.LogError("[RaceTrackRuntimeView] Не назначен TrackDefinition или канал ввода.");
            return;
         }

         _trackedBody = trackedBody;
         EnsureCompass();

         _generatedRoot = new GameObject("[TrackGenerated]");
         _generatedRoot.transform.SetParent(transform, false);

         Material checkpointMat = CreateLineMaterial(new Color(0.25f, 0.85f, 1f, 1f));
         Material ringMat = CreateLineMaterial(new Color(1f, 0.84f, 0.15f, 1f));

         GameObject checkpointPrefab = _checkpointPrefab != null ? _checkpointPrefab : Resources.Load<GameObject>("Prefabs/Track/POINT");
         foreach (TrackCheckpoint cp in _definition.checkpoints)
         {
            Vector3 checkpointWorldPosition = ToWorld(cp.position) + Vector3.up * cp.baseHeightOffset;
            GameObject visualObject;
            if (checkpointPrefab != null)
            {
               GameObject go = Object.Instantiate(checkpointPrefab, checkpointWorldPosition, ToWorldRotation(cp.rotation), _generatedRoot.transform);
               go.name = $"POINT_{cp.order}";
               var beacon = go.GetComponentInChildren<TrackBeaconView>();
               visualObject = beacon != null ? beacon.gameObject : go;
               if (beacon != null)
               {
                  beacon.Configure(cp.order, cp.radius, false, input, trackedBody);
                  _beacons.Add(beacon);
               }
            }
            else
            {
               // Резервный вариант, если ассет POINT не загрузился.
               GameObject go = CreateChild($"Checkpoint_{cp.order}", checkpointWorldPosition, ToWorldRotation(cp.rotation));
               visualObject = go;
               var collider = go.AddComponent<SphereCollider>();
               collider.isTrigger = true;
               collider.radius = cp.radius;
               DrawCircle(go, cp.radius, checkpointMat, 0.7f);
               var trigger = go.AddComponent<TrackCheckpointTrigger>();
               trigger.Configure(cp.order, input, trackedBody);
            }
            if (!_checkpointVisualObjects.TryGetValue(cp.order, out List<GameObject> alternatives))
            {
               alternatives = new List<GameObject>();
               _checkpointVisualObjects.Add(cp.order, alternatives);
            }
            alternatives.Add(visualObject);
         }

         GameObject finishPrefab = _finishPrefab != null ? _finishPrefab : Resources.Load<GameObject>("Prefabs/Track/FINISH");
         bool hasFinish = finishPrefab != null && (_definition.finishPosition.sqrMagnitude > 0.01f);
         if (hasFinish)
         {
            GameObject go = Object.Instantiate(finishPrefab, ToWorld(_definition.finishPosition), ToWorldRotation(_definition.finishRotation), _generatedRoot.transform);
            go.name = "FINISH";
            var finishBeacon = go.GetComponentInChildren<TrackBeaconView>();
            if (finishBeacon != null)
            {
               finishBeacon.ConfigureFinishBox(_definition.finishBoxSize, input, trackedBody);
               _beacons.Add(finishBeacon);
            }
         }

         GameObject ringPrefab = _ringPrefab != null ? _ringPrefab : Resources.Load<GameObject>("Prefabs/Rings/Ring");
         for (int i = 0; i < _definition.ringPoints.Count; i++)
         {
            Vector3 pos = ToWorld(_definition.ringPoints[i]);
            if (ringPrefab != null)
            {
               GameObject go = Object.Instantiate(ringPrefab, pos, ringPrefab.transform.rotation, _generatedRoot.transform);
               go.name = $"Ring_{i + 1}";
               var ringView = go.GetComponent<RingCollectibleView>();
               if (ringView != null)
               {
                  ringView.Configure(i + 1, input, trackedBody);
                  _ringViews.Add(ringView);
               }
            }
            else
            {
               GameObject go = CreateChild($"Ring_{i + 1}", pos, Quaternion.identity);
               var collider = go.AddComponent<SphereCollider>();
               collider.isTrigger = true;
               collider.radius = RingPickupRadius;
               DrawCircle(go, 2.6f, ringMat, 0.45f);
               var trigger = go.AddComponent<TrackRingTrigger>();
               trigger.Configure(i + 1, input, trackedBody);
               _rings.Add(trigger);
            }
         }
      }

      public void ApplyCheckpointProgress(TrackRunAggregate trackRun)
      {
         if (trackRun == null || _definition == null)
            return;

         foreach (KeyValuePair<int, List<GameObject>> pair in _checkpointVisualObjects)
         {
            bool shouldBeActive = trackRun.IsCheckpointOpen(pair.Key);
            List<GameObject> alternatives = pair.Value;
            for (int i = 0; i < alternatives.Count; i++)
            {
               GameObject visualObject = alternatives[i];
               if (visualObject != null && visualObject.activeSelf != shouldBeActive)
                  visualObject.SetActive(shouldBeActive);
            }
         }

         UpdateCompassTarget(trackRun);
      }

      public void ResetRunObjects()
      {
         foreach (TrackRingTrigger ring in _rings)
         {
            if (ring != null)
               ring.ResetRing();
         }

         foreach (RingCollectibleView ring in _ringViews)
         {
            if (ring != null)
               ring.ResetRing();
         }

         foreach (TrackBeaconView beacon in _beacons)
         {
            if (beacon != null)
               beacon.ResetBeacon();
         }
      }

      public void ClearGenerated()
      {
         if (_compass != null)
         {
            _compass.ClearTarget();
            Destroy(_compass.gameObject);
            _compass = null;
         }
         _trackedBody = null;
         _rings.Clear();
         _ringViews.Clear();
         _beacons.Clear();
         _checkpointVisualObjects.Clear();
         if (_generatedRoot != null)
         {
            Destroy(_generatedRoot);
            _generatedRoot = null;
         }
      }

      private void EnsureCompass()
      {
         if (_compass != null)
            return;

         var compassObject = new GameObject("Checkpoint Compass");
         compassObject.transform.SetParent(transform, false);
         _compass = compassObject.AddComponent<NextCheckpointCompass>();
         _compass.Build();
      }

      private void UpdateCompassTarget(TrackRunAggregate trackRun)
      {
         if (_compass == null)
            return;

         _compassTargetPositions.Clear();
         int nextOrder = 0;
         bool hasNext = trackRun.TryGetNextCheckpointOrder(out nextOrder);

         if (hasNext && _definition.raceType == TrackRaceType.FreeOrderCheckpoints)
         {
            Vector3 origin = _trackedBody != null ? _trackedBody.position : transform.position;
            float bestDistance = float.PositiveInfinity;
            foreach (TrackCheckpoint cp in _definition.checkpoints)
            {
               if (!trackRun.IsCheckpointOpen(cp.order))
                  continue;
               float distance = (ToWorld(cp.position) - origin).sqrMagnitude;
               if (distance < bestDistance)
               {
                  bestDistance = distance;
                  nextOrder = cp.order;
               }
            }
         }

         if (hasNext)
         {
            foreach (TrackCheckpoint cp in _definition.checkpoints)
            {
               if (cp.order == nextOrder)
                  _compassTargetPositions.Add(ToWorld(cp.position) + Vector3.up * cp.baseHeightOffset);
            }

            _compass.SetTargets(_compassTargetPositions, nextOrder.ToString());
            return;
         }

         if (trackRun.AllCheckpointsPassed && _definition.finishPosition.sqrMagnitude > 0.01f)
         {
            _compass.SetTarget(ToWorld(_definition.finishPosition), "F");
            return;
         }

         _compass.ClearTarget();
      }

      private void OnDestroy()
      {
         ClearGenerated();
      }

      private Vector3 ToWorld(Vector3 position)
      {
         if (TrackInstance != null)
            return TrackInstance.ToWorld(position);
         return TrackCoordinateMath.ToWorld(_definition, position, Vector3.zero, Quaternion.identity);
      }

      private Quaternion ToWorldRotation(Quaternion rotation)
      {
         if (TrackInstance != null)
            return TrackInstance.ToWorldRotation(rotation);
         return TrackCoordinateMath.ToWorldRotation(_definition, rotation, Quaternion.identity);
      }

      private GameObject CreateChild(string name, Vector3 pos, Quaternion rot)
      {
         var go = new GameObject(name);
         go.transform.SetParent(_generatedRoot.transform, false);
         go.transform.SetPositionAndRotation(pos, rot);
         return go;
      }

      private static void DrawCircle(GameObject go, float radius, Material mat, float width)
      {
         var line = go.AddComponent<LineRenderer>();
         line.sharedMaterial = mat;
         line.loop = true;
         line.startWidth = width;
         line.endWidth = width;
         line.positionCount = CircleSegments;
         for (int i = 0; i < CircleSegments; i++)
         {
            float angle = i * Mathf.PI * 2f / CircleSegments;
            line.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f));
         }
         line.useWorldSpace = false;
      }

      private static Material CreateLineMaterial(Color color)
      {
         Shader shader = Shader.Find("Sprites/Default");
         if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Unlit");
         var mat = new Material(shader);
         mat.color = color;
         return mat;
      }
   }
}
