using Core.Character.Controllers;
using UnityEngine;
using UnityEngine.UI;

public sealed class BoostIndicator : MonoBehaviour
{
   public Image fillImage;

   private static Sprite _pixelSprite;
   private BallCharacterController _controller;
   private CanvasGroup _canvasGroup;

   public void Init(BallCharacterController controller)
   {
      _controller = controller;
      if (fillImage == null)
         BuildRuntimeView();
   }

   private void Update()
   {
      if (_controller == null || _controller.Boost == null || fillImage == null)
         return;

      float energy = _controller.Boost.NormalizedEnergy;
      fillImage.fillAmount = energy;
      fillImage.color = _controller.Boost.IsExhausted
         ? new Color(1f, 0.28f, 0.2f, 1f)
         : _controller.IsBoosting
            ? new Color(0.25f, 0.95f, 1f, 1f)
            : Color.Lerp(new Color(1f, 0.55f, 0.15f, 1f), new Color(0.25f, 0.8f, 1f, 1f), energy);

      if (_canvasGroup != null)
         _canvasGroup.alpha = energy >= 0.999f && !_controller.IsBoosting ? 0.55f : 1f;
   }

   private void BuildRuntimeView()
   {
      Canvas canvas = gameObject.AddComponent<Canvas>();
      canvas.renderMode = RenderMode.ScreenSpaceOverlay;
      canvas.sortingOrder = 30;

      CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
      scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
      scaler.referenceResolution = new Vector2(1920f, 1080f);
      scaler.matchWidthOrHeight = 0.5f;
      _canvasGroup = gameObject.AddComponent<CanvasGroup>();
      _canvasGroup.interactable = false;
      _canvasGroup.blocksRaycasts = false;

      Image background = CreateImage("Background", transform);
      RectTransform backgroundRect = background.rectTransform;
      backgroundRect.anchorMin = new Vector2(0.5f, 0f);
      backgroundRect.anchorMax = new Vector2(0.5f, 0f);
      backgroundRect.pivot = new Vector2(0.5f, 0f);
      backgroundRect.anchoredPosition = new Vector2(0f, 32f);
      backgroundRect.sizeDelta = new Vector2(260f, 14f);
      background.color = new Color(0.02f, 0.03f, 0.05f, 0.65f);

      fillImage = CreateImage("Fill", background.transform);
      RectTransform fillRect = fillImage.rectTransform;
      fillRect.anchorMin = Vector2.zero;
      fillRect.anchorMax = Vector2.one;
      fillRect.offsetMin = new Vector2(2f, 2f);
      fillRect.offsetMax = new Vector2(-2f, -2f);
      fillImage.type = Image.Type.Filled;
      fillImage.fillMethod = Image.FillMethod.Horizontal;
      fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
      fillImage.fillAmount = 1f;
   }

   private static Image CreateImage(string name, Transform parent)
   {
      GameObject imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
      imageObject.transform.SetParent(parent, false);
      Image image = imageObject.GetComponent<Image>();
      image.sprite = GetPixelSprite();
      image.raycastTarget = false;
      return image;
   }

   private static Sprite GetPixelSprite()
   {
      if (_pixelSprite == null)
      {
         _pixelSprite = Sprite.Create(
            Texture2D.whiteTexture,
            new Rect(0f, 0f, 1f, 1f),
            new Vector2(0.5f, 0.5f),
            100f);
      }

      return _pixelSprite;
   }
}
