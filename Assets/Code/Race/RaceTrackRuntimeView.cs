using System.Collections.Generic;
using TwinWings.Data;
using UnityEngine;

namespace TwinWings.Race
{
   // Рантайм-строитель представления трассы ИЗ ДАННЫХ TrackDefinition.
   // Позиции и радиусы в игре не читаются из разбросанных маркеров сцены — они берутся из конфига.
   public sealed class RaceTrackRuntimeView : MonoBehaviour
   {
      private const int CircleSegments = 32;
      private const float RingPickupRadius = 3.5f;

      [SerializeField] private TrackDefinition _definition;
      [SerializeField] private GameObject _ringPrefab;

      private GameObject _generatedRoot;
      private readonly List<TrackRingTrigger> _rings = new();
      private readonly List<RingCollectibleView> _legacyRings = new();

      public TrackDefinition Definition
      {
         get => _definition;
         set => _definition = value;
      }

      public void Build(IRaceTrackInput input, Rigidbody trackedBody)
      {
         ClearGenerated();
         if (_definition == null || input == null)
         {
            Debug.LogError("[RaceTrackRuntimeView] Не назначен TrackDefinition или канал ввода.");
            return;
         }

         _generatedRoot = new GameObject("[TrackGenerated]");
         _generatedRoot.transform.SetParent(transform, false);
         _rings.Clear();
         _legacyRings.Clear();

         Material checkpointMat = CreateLineMaterial(new Color(0.25f, 0.85f, 1f, 1f));
         Material ringMat = CreateLineMaterial(new Color(1f, 0.84f, 0.15f, 1f));

         foreach (TrackCheckpoint cp in _definition.checkpoints)
         {
            GameObject go = CreateChild($"Checkpoint_{cp.order}", cp.position, cp.rotation);
            var collider = go.AddComponent<SphereCollider>();
            collider.isTrigger = true;
            collider.radius = cp.radius;

            DrawCircle(go, cp.radius, checkpointMat, 0.7f);
            var trigger = go.AddComponent<TrackCheckpointTrigger>();
            trigger.Configure(cp.order, input, trackedBody);
         }

         GameObject prefab = _ringPrefab != null ? _ringPrefab : Resources.Load<GameObject>("Prefabs/Rings/Ring");
         for (int i = 0; i < _definition.ringPoints.Count; i++)
         {
            Vector3 pos = _definition.ringPoints[i];
            if (prefab != null)
            {
               GameObject go = Object.Instantiate(prefab, pos, prefab.transform.rotation, _generatedRoot.transform);
               go.name = $"Ring_{i + 1}";
               var ringView = go.GetComponent<RingCollectibleView>();
               if (ringView != null)
               {
                  ringView.Configure(i + 1, input, trackedBody);
                  _legacyRings.Add(ringView);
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

      public void ResetRings()
      {
         foreach (TrackRingTrigger ring in _rings)
         {
            if (ring != null)
               ring.ResetRing();
         }
         foreach (RingCollectibleView ring in _legacyRings)
         {
            if (ring != null)
               ring.ResetRing();
         }
      }

      public void ClearGenerated()
      {
         _rings.Clear();
         _legacyRings.Clear();
         if (_generatedRoot != null)
         {
            Destroy(_generatedRoot);
            _generatedRoot = null;
         }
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
