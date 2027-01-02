using UnityEngine;
using UnityEngine.UI;

/// <summary>Небольшая точка-прицел строго по центру экрана для стрельбы с десктопа.</summary>
public sealed class AimReticle : MonoBehaviour
{
    private static Sprite _circleSprite;

    private CanvasGroup _group;

    public static AimReticle Create(Transform parent)
    {
        GameObject reticleObject = new GameObject("Aim Reticle");
        reticleObject.transform.SetParent(parent, false);
        AimReticle reticle = reticleObject.AddComponent<AimReticle>();
        reticle.Build();
        return reticle;
    }

    public void SetVisible(bool visible)
    {
        if (_group != null)
            _group.alpha = visible ? 1f : 0f;
    }

    private void Build()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 45;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _group = gameObject.AddComponent<CanvasGroup>();
        _group.interactable = false;
        _group.blocksRaycasts = false;

        // Тёмная обводка сохраняет точку видимой и на светлом, и на тёмном фоне.
        Image outline = CreateDot("Outline", 14f, new Color(0f, 0f, 0f, 0.65f));
        Image dot = CreateDot("Dot", 8f, new Color(1f, 1f, 1f, 0.95f));
        dot.transform.SetAsLastSibling();
    }

    private Image CreateDot(string dotName, float size, Color color)
    {
        GameObject dotObject = new GameObject(dotName, typeof(RectTransform), typeof(Image));
        dotObject.transform.SetParent(transform, false);

        Image image = dotObject.GetComponent<Image>();
        image.sprite = GetCircleSprite();
        image.color = color;
        image.raycastTarget = false;

        RectTransform rect = image.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(size, size);
        return image;
    }

    private static Sprite GetCircleSprite()
    {
        if (_circleSprite != null)
            return _circleSprite;

        const int resolution = 32;
        Texture2D texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        float center = (resolution - 1) * 0.5f;
        float radius = resolution * 0.5f;
        Color[] pixels = new Color[resolution * resolution];
        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                float alpha = Mathf.Clamp01(radius - distance);
                pixels[y * resolution + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();

        _circleSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, resolution, resolution),
            new Vector2(0.5f, 0.5f),
            100f);
        return _circleSprite;
    }
}
