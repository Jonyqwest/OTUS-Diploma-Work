using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TwinWings.Race
{
   // Визуальная заставка высадки: светящиеся конусы-голограммы вспыхивают в СЛУЧАЙНОМ порядке один за другим,
   // из каждого конуса ангел (или Хара) мягко десантируется с неба в луче света. Только визуал — коллайдеров нет.
   // Возвращаются только изначально включённые рендеры (скрытая отладочная капсула контроллера не включается!).
   public sealed class RaceStartSequenceView : MonoBehaviour
   {
      private sealed class Entry
      {
         public Transform Root;
         public Rigidbody Body;
         public Vector3 BodyOffsetFromRoot;
         public Vector3 SlotPosition;
         public Quaternion SlotRotation;
         public Renderer[] VisibleRenderers;
         public float ConeTime;
         public float DropTime;
         public float LandTime;
         public bool IsShown;
         public bool SoundPlayed;
      }

      private sealed class ConeVisual
      {
         public GameObject Root;
         public LineRenderer Outline;
         public LineRenderer GroundRing;
         public LineRenderer Beam;
      }

      private readonly List<Entry> _entries = new();
      private readonly List<ConeVisual> _cones = new();
      private Transform _coneRoot;
      private AudioClip _landingSound;
      private Action _onAllLanded;
      private float _dropHeight = 26f;
      private float _dropDuration = 1.05f;

      public static RaceStartSequenceView Create(Transform parent, float dropDurationSeconds, float dropHeightMeters, Action onAllLanded)
      {
         var go = new GameObject("RaceStartTeleportShow");
         if (parent != null)
            go.transform.SetParent(parent, false);

         var view = go.AddComponent<RaceStartSequenceView>();
         view._dropDuration = Mathf.Max(0.2f, dropDurationSeconds);
         view._dropHeight = Mathf.Max(4f, dropHeightMeters);
         view._onAllLanded = onAllLanded;

         GameObject ringPrefab = Resources.Load<GameObject>("Prefabs/Rings/Ring");
         if (ringPrefab != null)
         {
            AudioSource src = ringPrefab.GetComponent<AudioSource>();
            if (src != null)
               view._landingSound = src.clip;
         }
         return view;
      }

      public void Begin(IReadOnlyList<(Transform root, Vector3 pos, Quaternion rot)> targets, float staggerSeconds, float coneLeadSeconds)
      {
         _entries.Clear();
         _coneRoot = new GameObject("[TeleportCones]").transform;
         _coneRoot.SetParent(transform, false);

         var order = new List<int>();
         for (int i = 0; i < targets.Count; i++)
            order.Add(i);

         var rng = new System.Random(Environment.TickCount);
         for (int i = order.Count - 1; i > 0; i--)
         {
            int j = rng.Next(i + 1);
            (order[i], order[j]) = (order[j], order[i]);
         }

         for (int rank = 0; rank < order.Count; rank++)
         {
            (Transform root, Vector3 pos, Quaternion rot) t = targets[order[rank]];
            var renderers = new List<Renderer>();
            Rigidbody body = t.root != null ? t.root.GetComponentInChildren<Rigidbody>() : null;
            if (t.root != null)
            {
               foreach (Renderer r in t.root.GetComponentsInChildren<Renderer>(true))
                  if (r != null && r.enabled)
                     renderers.Add(r);
            }

            float coneTime = rank * Mathf.Max(0.04f, staggerSeconds);
            float dropTime = coneTime + Mathf.Max(0.1f, coneLeadSeconds);
            _entries.Add(new Entry
            {
               Root = t.root,
               Body = body,
               BodyOffsetFromRoot = body != null && t.root != null ? body.position - t.root.position : Vector3.zero,
               SlotPosition = t.pos,
               SlotRotation = t.rot,
               VisibleRenderers = renderers.ToArray(),
               ConeTime = coneTime,
               DropTime = dropTime,
               LandTime = dropTime + _dropDuration,
            });
            _cones.Add(CreateCone(_coneRoot, t.pos));
            ApplyVisibility(_entries[_entries.Count - 1], false);
         }

         StartCoroutine(RunSequenceRoutine());
      }

      private IEnumerator RunSequenceRoutine()
      {
         float maxLandTime = 0f;
         for (int i = 0; i < _entries.Count; i++)
            if (_entries[i].LandTime > maxLandTime) maxLandTime = _entries[i].LandTime;

         float t = 0f;
         while (t < maxLandTime)
         {
            EvaluateAt(t);
            t += Time.deltaTime;
            yield return null;
         }

         EvaluateAt(maxLandTime + 0.05f);
         for (int i = 0; i < _entries.Count; i++)
         {
            Entry e = _entries[i];
            if (e.Root != null)
            {
               e.Root.SetPositionAndRotation(e.SlotPosition, e.SlotRotation);
               if (e.Body != null)
               {
                  e.Body.position = e.SlotPosition + e.BodyOffsetFromRoot;
                  e.Body.rotation = e.SlotRotation;
                  e.Body.linearVelocity = Vector3.zero;
               }
            }
            ApplyVisibility(e, true);
         }

         _onAllLanded?.Invoke();

         // После высадки конусы мягко растворяются за первые секунды обратного отсчёта.
         float fade = 0f;
         while (fade < 1.3f)
         {
            fade += Time.deltaTime;
            float k = Mathf.Clamp01(1f - fade / 1.3f);
            for (int i = 0; i < _cones.Count; i++)
               SetConeVisual(_cones[i], k, 0.6f + 0.4f * k, 0f);
            yield return null;
         }

         if (_coneRoot != null)
            Destroy(_coneRoot.gameObject);
      }

      private void EvaluateAt(float t)
      {
         for (int i = 0; i < _entries.Count; i++)
         {
            Entry e = _entries[i];
            ConeVisual cone = _cones[i];

            float coneAge = t - e.ConeTime;
            if (coneAge < 0f)
            {
               if (cone.Root.activeSelf)
                  cone.Root.SetActive(false);
               continue;
            }

            if (!cone.Root.activeSelf)
               cone.Root.SetActive(true);

            float appear = Mathf.Clamp01(coneAge / 0.45f);
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 9f + i);
            float landPulse = 0f;
            if (t >= e.LandTime)
               landPulse = Mathf.Clamp01(1f - (t - e.LandTime) / 0.75f);

            SetConeVisual(cone, appear, pulse, landPulse);

            if (t >= e.DropTime)
            {
               if (!e.IsShown)
               {
                  ApplyVisibility(e, true);
                  e.IsShown = true;
               }

               if (e.Root != null)
               {
                  float p = Mathf.Clamp01((t - e.DropTime) / _dropDuration);
                  float heightOffset = _dropHeight * (1f - p) * (1f - p);
                  Vector3 rootPosition = e.SlotPosition + Vector3.up * heightOffset;
                  e.Root.position = rootPosition;
                  if (e.Body != null)
                     e.Body.position = rootPosition + e.BodyOffsetFromRoot;
               }
            }

            if (!e.SoundPlayed && t >= e.LandTime)
            {
               e.SoundPlayed = true;
               if (_landingSound != null)
                  AudioSource.PlayClipAtPoint(_landingSound, e.SlotPosition + Vector3.up, 0.18f);
            }
         }
      }

      private ConeVisual CreateCone(Transform parent, Vector3 groundPos)
      {
         var root = new GameObject("TeleportCone");
         root.transform.SetParent(parent, false);
         root.transform.position = groundPos;

         Shader shader = Shader.Find("Sprites/Default");
         if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Unlit");
         var mat = new Material(shader) { color = new Color(0.45f, 0.95f, 1f, 1f) };

         var outline = CreateLine(root.transform, "ConeOutline", mat, 0.075f, false);
         var clean = new List<Vector3>();
         const int ribs = 12;
         for (int i = 0; i < ribs; i++)
         {
            float a0 = i * Mathf.PI * 2f / ribs;
            float a1 = (i + 1) * Mathf.PI * 2f / ribs;
            clean.Add(new Vector3(Mathf.Cos(a0) * 1.5f, 0.03f, Mathf.Sin(a0) * 1.5f));
            clean.Add(new Vector3(0f, 4.2f, 0f));
            clean.Add(new Vector3(Mathf.Cos(a1) * 1.5f, 0.03f, Mathf.Sin(a1) * 1.5f));
         }
         outline.positionCount = clean.Count;
         outline.SetPositions(clean.ToArray());

         var ring = CreateLine(root.transform, "GroundHalo", mat, 0.1f, true);
         ring.positionCount = 32;
         for (int i = 0; i < 32; i++)
         {
            float a = i * Mathf.PI * 2f / 32f;
            ring.SetPosition(i, new Vector3(Mathf.Cos(a) * 1.55f, 0.05f, Mathf.Sin(a) * 1.55f));
         }

         var beam = CreateLine(root.transform, "SkyBeam", mat, 0.55f, false);
         beam.positionCount = 2;
         beam.SetPosition(0, Vector3.zero);
         beam.SetPosition(1, new Vector3(0f, _dropHeight + 8f, 0f));

         root.SetActive(false);
         return new ConeVisual { Root = root, Outline = outline, GroundRing = ring, Beam = beam };
      }

      private static LineRenderer CreateLine(Transform parent, string name, Material material, float width, bool loop)
      {
         var go = new GameObject(name);
         go.transform.SetParent(parent, false);
         var line = go.AddComponent<LineRenderer>();
         line.useWorldSpace = false;
         line.loop = loop;
         line.startWidth = width;
         line.endWidth = width * 0.4f;
         line.material = material;
         line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
         line.receiveShadows = false;
         return line;
      }

      private static void SetConeVisual(ConeVisual c, float appearK, float pulse, float landPulse)
      {
         float s = Mathf.Lerp(0.05f, 1f, 1f - (1f - appearK) * (1f - appearK));
         c.Outline.transform.localScale = new Vector3(s, s, s);
         Color coneCol = Color.Lerp(new Color(0.3f, 0.8f, 1f), new Color(1f, 0.88f, 0.35f), Mathf.Clamp01(landPulse + 0.15f));
         coneCol.a = Mathf.Clamp01(appearK * 0.9f);

         SetLineColor(c.Outline, coneCol, 0.075f * (0.8f + 0.4f * pulse));
         SetLineColor(c.GroundRing, new Color(coneCol.r, coneCol.g, coneCol.b, Mathf.Clamp01(appearK)),
            0.1f + landPulse * 0.35f);
         c.GroundRing.transform.localScale = Vector3.one * (1f + landPulse * 1.6f);

         Color beamCol = new Color(0.65f, 0.96f, 1f, Mathf.Clamp01(appearK * (0.35f + pulse * 0.4f) + landPulse * 0.4f));
         SetLineColor(c.Beam, beamCol, 0.55f * appearK);
      }

      private static void SetLineColor(LineRenderer line, Color color, float width)
      {
         line.startColor = color;
         Color end = color;
         end.a *= 0.35f;
         line.endColor = end;
         line.startWidth = width;
         line.endWidth = Mathf.Max(0.01f, width * 0.4f);
         if (line.material != null)
            line.material.color = color;
      }

      private static void ApplyVisibility(Entry entry, bool visible)
      {
         if (entry.VisibleRenderers == null)
            return;
         foreach (Renderer r in entry.VisibleRenderers)
         {
            if (r != null)
               r.enabled = visible;
         }
      }

      private void OnDestroy()
      {
         // Защита при рестарте R в середине шоу: у всех возвращаем включённые рендеры и слотовые позиции.
         for (int i = 0; i < _entries.Count; i++)
         {
            Entry e = _entries[i];
            if (e.Root != null)
            {
               e.Root.SetPositionAndRotation(e.SlotPosition, e.SlotRotation);
               if (e.Body != null)
               {
                  e.Body.position = e.SlotPosition + e.BodyOffsetFromRoot;
                  e.Body.rotation = e.SlotRotation;
                  e.Body.linearVelocity = Vector3.zero;
               }
            }
            ApplyVisibility(e, true);
         }

         if (_coneRoot != null)
            Destroy(_coneRoot.gameObject);
      }
   }
}
