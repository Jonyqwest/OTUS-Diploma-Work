using System.Collections.Generic;
using Services.CameraService;
using UnityEngine;
using UnityEngine.UI;

namespace TwinWings.Race
{
   public sealed class NextCheckpointCompass : MonoBehaviour
   {
      private sealed class TargetMarker
      {
         public RectTransform Root;
         public Image Diamond;
         public Text Label;
      }

      private const float StripWidth = 680f;
      private const float StripHeight = 68f;
      private const float HalfBearingRange = 90f;
      private const float EdgePadding = 24f;
      private const int TickCount = 24;

      private static readonly Color Cyan = new Color(0.25f, 0.9f, 1f, 1f);
      private static readonly Color EdgeAmber = new Color(1f, 0.72f, 0.2f, 1f);

      private CanvasGroup _canvasGroup;
      private RectTransform _strip;
      private readonly List<TargetMarker> _markers = new List<TargetMarker>();
      private readonly List<Vector3> _targetPositions = new List<Vector3>();
      private readonly RectTransform[] _ticks = new RectTransform[TickCount];
      private readonly RectTransform[] _cardinalLabels = new RectTransform[4];
      private Camera _camera;
      private string _targetText;

      public void Build()
      {
         Canvas canvas = gameObject.AddComponent<Canvas>();
         canvas.renderMode = RenderMode.ScreenSpaceOverlay;
         canvas.sortingOrder = 40;

         CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
         scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
         scaler.referenceResolution = new Vector2(1920f, 1080f);
         scaler.matchWidthOrHeight = 0.5f;

         _canvasGroup = gameObject.AddComponent<CanvasGroup>();
         _canvasGroup.interactable = false;
         _canvasGroup.blocksRaycasts = false;
         _canvasGroup.alpha = 0f;

         Image background = CreateImage("Compass Background", transform);
         _strip = background.rectTransform;
         _strip.anchorMin = new Vector2(0.5f, 1f);
         _strip.anchorMax = new Vector2(0.5f, 1f);
         _strip.pivot = new Vector2(0.5f, 1f);
         _strip.anchoredPosition = new Vector2(0f, -12f);
         _strip.sizeDelta = new Vector2(StripWidth, StripHeight);
         background.color = new Color(0.015f, 0.025f, 0.045f, 0.62f);

         BuildTicks(_strip);
         BuildCenterNotch(_strip);
      }

      public void SetTarget(Vector3 worldPosition, string label)
      {
         _targetPositions.Clear();
         _targetPositions.Add(worldPosition);
         ApplyTargets(label);
      }

      public void SetTargets(IReadOnlyList<Vector3> worldPositions, string label)
      {
         _targetPositions.Clear();
         if (worldPositions != null)
         {
            for (int i = 0; i < worldPositions.Count; i++)
               _targetPositions.Add(worldPositions[i]);
         }
         ApplyTargets(label);
      }

      public void ClearTarget()
      {
         _targetPositions.Clear();
         if (_canvasGroup != null)
            _canvasGroup.alpha = 0f;
      }

      private void ApplyTargets(string label)
      {
         _targetText = label;
         EnsureMarkerCount(_targetPositions.Count);
         for (int i = 0; i < _markers.Count; i++)
         {
            _markers[i].Root.gameObject.SetActive(i < _targetPositions.Count);
            _markers[i].Label.text = label;
         }
      }

      private void LateUpdate()
      {
         if (_canvasGroup == null)
            return;

         if (_targetPositions.Count == 0)
         {
            _canvasGroup.alpha = 0f;
            return;
         }

         Camera camera = ResolveCamera();
         if (camera == null)
         {
            _canvasGroup.alpha = 0f;
            return;
         }

         Vector3 viewForward = camera.transform.forward;
         viewForward.y = 0f;
         if (viewForward.sqrMagnitude < 0.0001f)
         {
            _canvasGroup.alpha = 0f;
            return;
         }
         viewForward.Normalize();

         int visibleMarkers = 0;
         for (int i = 0; i < _targetPositions.Count; i++)
         {
            TargetMarker marker = _markers[i];
            Vector3 targetDirection = _targetPositions[i] - camera.transform.position;
            targetDirection.y = 0f;
            if (targetDirection.sqrMagnitude < 0.0001f)
            {
               marker.Root.gameObject.SetActive(false);
               continue;
            }

            marker.Root.gameObject.SetActive(true);
            targetDirection.Normalize();
            float targetAngle = Vector3.SignedAngle(viewForward, targetDirection, Vector3.up);
            marker.Root.anchoredPosition = new Vector2(BearingToX(targetAngle, true), -7f);
            bool clamped = Mathf.Abs(targetAngle) > HalfBearingRange;
            marker.Diamond.color = clamped ? EdgeAmber : Cyan;
            marker.Label.color = clamped ? EdgeAmber : Cyan;
            marker.Label.text = _targetText;
            visibleMarkers++;
         }

         _canvasGroup.alpha = visibleMarkers > 0 ? 1f : 0f;
         if (visibleMarkers > 0)
            UpdateTicks(viewForward);
      }

      private void EnsureMarkerCount(int count)
      {
         while (_markers.Count < count)
            _markers.Add(CreateTargetMarker(_strip, _markers.Count));
      }

      private void BuildTicks(RectTransform strip)
      {
         for (int i = 0; i < TickCount; i++)
         {
            bool cardinal = i % 6 == 0;
            bool major = i % 3 == 0;
            Image tick = CreateImage($"Bearing {i * 15}", strip);
            RectTransform rect = tick.rectTransform;
            SetCentered(rect, new Vector2(0f, cardinal ? 26f : 23f));
            rect.sizeDelta = new Vector2(cardinal ? 2f : 1f, major ? 10f : 6f);
            tick.color = new Color(1f, 1f, 1f, major ? 0.75f : 0.4f);
            _ticks[i] = rect;
         }

         string[] names = { "N", "E", "S", "W" };
         for (int i = 0; i < names.Length; i++)
         {
            Text label = CreateText($"Cardinal {names[i]}", strip, names[i], 12);
            RectTransform rect = label.rectTransform;
            SetCentered(rect, new Vector2(0f, 9f));
            rect.sizeDelta = new Vector2(24f, 16f);
            label.color = new Color(1f, 1f, 1f, 0.85f);
            _cardinalLabels[i] = rect;
         }
      }

      private void BuildCenterNotch(RectTransform strip)
      {
         Image notch = CreateImage("View Center", strip);
         RectTransform rect = notch.rectTransform;
         SetCentered(rect, new Vector2(0f, 29f));
         rect.sizeDelta = new Vector2(8f, 8f);
         rect.localRotation = Quaternion.Euler(0f, 0f, 45f);
         notch.color = Color.white;
      }

      private static TargetMarker CreateTargetMarker(RectTransform strip, int index)
      {
         GameObject markerObject = new GameObject($"Next Checkpoint {index + 1}", typeof(RectTransform));
         markerObject.transform.SetParent(strip, false);
         RectTransform root = markerObject.GetComponent<RectTransform>();
         SetCentered(root, new Vector2(0f, -7f));
         root.sizeDelta = new Vector2(36f, 42f);

         Image diamond = CreateImage("Target Diamond", root);
         RectTransform diamondRect = diamond.rectTransform;
         SetCentered(diamondRect, new Vector2(0f, 8f));
         diamondRect.sizeDelta = new Vector2(15f, 15f);
         diamondRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
         diamond.color = Cyan;

         Text label = CreateText("Target Order", root, string.Empty, 14);
         RectTransform labelRect = label.rectTransform;
         SetCentered(labelRect, new Vector2(0f, -11f));
         labelRect.sizeDelta = new Vector2(36f, 20f);
         label.color = Cyan;
         label.fontStyle = FontStyle.Bold;

         return new TargetMarker { Root = root, Diamond = diamond, Label = label };
      }

      private void UpdateTicks(Vector3 viewForward)
      {
         for (int i = 0; i < TickCount; i++)
         {
            Vector3 bearing = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward;
            float angle = Vector3.SignedAngle(viewForward, bearing, Vector3.up);
            bool visible = Mathf.Abs(angle) <= HalfBearingRange;
            _ticks[i].gameObject.SetActive(visible);
            if (visible)
               _ticks[i].anchoredPosition = new Vector2(BearingToX(angle, false), _ticks[i].anchoredPosition.y);
         }

         for (int i = 0; i < _cardinalLabels.Length; i++)
         {
            Vector3 bearing = Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward;
            float angle = Vector3.SignedAngle(viewForward, bearing, Vector3.up);
            bool visible = Mathf.Abs(angle) <= HalfBearingRange;
            _cardinalLabels[i].gameObject.SetActive(visible);
            if (visible)
               _cardinalLabels[i].anchoredPosition = new Vector2(BearingToX(angle, false), _cardinalLabels[i].anchoredPosition.y);
         }
      }

      private static float BearingToX(float signedAngle, bool clampToEdge)
      {
         float angle = clampToEdge
            ? Mathf.Clamp(signedAngle, -HalfBearingRange, HalfBearingRange)
            : signedAngle;
         return angle / HalfBearingRange * (StripWidth * 0.5f - EdgePadding);
      }

      private Camera ResolveCamera()
      {
         if (_camera != null && _camera.isActiveAndEnabled)
            return _camera;

         GlobalCameraService service = GlobalCameraService.Instance;
         if (service != null && service.ActiveCamera != null && service.ActiveCamera.isActiveAndEnabled)
         {
            _camera = service.ActiveCamera;
            return _camera;
         }

         _camera = Camera.main;
         if (_camera == null)
            _camera = FindAnyObjectByType<Camera>();
         return _camera;
      }

      private static Image CreateImage(string name, Transform parent)
      {
         GameObject imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
         imageObject.transform.SetParent(parent, false);
         Image image = imageObject.GetComponent<Image>();
         image.raycastTarget = false;
         return image;
      }

      private static Text CreateText(string name, Transform parent, string value, int fontSize)
      {
         GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(Text));
         textObject.transform.SetParent(parent, false);
         Text text = textObject.GetComponent<Text>();
         text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
         text.text = value;
         text.fontSize = fontSize;
         text.alignment = TextAnchor.MiddleCenter;
         text.horizontalOverflow = HorizontalWrapMode.Overflow;
         text.verticalOverflow = VerticalWrapMode.Overflow;
         text.raycastTarget = false;
         return text;
      }

      private static void SetCentered(RectTransform rect, Vector2 position)
      {
         rect.anchorMin = new Vector2(0.5f, 0.5f);
         rect.anchorMax = new Vector2(0.5f, 0.5f);
         rect.pivot = new Vector2(0.5f, 0.5f);
         rect.anchoredPosition = position;
      }
   }
}
