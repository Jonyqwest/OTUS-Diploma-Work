using System;
using UnityEngine;

[CreateAssetMenu(fileName = "CloudsQualityProfile", menuName = "Weather/Clouds Quality Profile")]
public class VolumetricCloudsQualityProfile : ScriptableObject
{
    [Header("Resolution & Upscaling")]
    [Range(0.05f, 1.0f), Tooltip("Resolution scale for cloud raymarching buffer (e.g. 0.5 for PC, 0.33 for VR, 0.1-0.25 for mobile).")]
    public float resolutionScale = 0.5f;

    [Tooltip("Upscale filtering mode for clouds.")]
    public VolumetricCloudsURP.CloudsUpscaleMode upscaleMode = VolumetricCloudsURP.CloudsUpscaleMode.Bilinear;

    [Header("Raymarching Steps")]
    [Tooltip("If true, overrides the step counts from the scene VolumeProfile for this platform profile.")]
    public bool overrideSteps = true;

    [Range(8, 128), Tooltip("Number of primary raymarching steps through the cloud layer.")]
    public int numPrimarySteps = 64;

    [Range(1, 4), Tooltip("Number of secondary light steps towards the sun for cloud self-shadowing.")]
    public int numLightSteps = 2;

    [Header("Draw Distance & Horizon Fade (Дальность облаков)")]
    [Range(5000f, 150000f), Tooltip("Максимальная дальность прорисовки облаков (в метрах). Ограничение дальности убирает лесенку на горизонте и существенно повышает FPS.")]
    public float maxCloudDistance = 32000f;

    [Range(1000f, 30000f), Tooltip("Дистанция плавного растворения облаков в дымку горизонта (в метрах). Предотвращает резкий срез на краю видимости.")]
    public float horizonFadeRange = 8000f;

    [Header("Depth Blending & Mountain Fade")]
    [Range(0f, 500f), Tooltip("Базовая дистанция мягкого пересечения с горами (в метрах, по умолчанию 50м). Чем больше, тем плавнее переход облаков в геометрию.")]
    public float depthFadeRange = 50f;

    [Range(0.05f, 2.0f), Tooltip("Смещение средней точки (Photoshop Midpoint/Gamma). Значения < 1.0 (напр. 0.35) удерживают облако плотным почти до самой горы, убирая просвет и отступание.")]
    public float depthFadeMidpoint = 0.35f;

    [Tooltip("Адаптивная дальность для гор на горизонте: предотвращает резкий срез облаков на далеких дистанциях.")]
    public bool distanceAdaptiveFade = true;

    [Range(0.005f, 0.2f), Tooltip("Фактор адаптации (0.05 = 5% от дистанции до гор).")]
    public float distanceAdaptiveFactor = 0.05f;

    [Header("Cloud Softening & Blur (Смягчение облаков)")]
    [InspectorName("Enable Cloud Softening (Смягчение)")]
    [Tooltip("Включение мягкого сглаживания/блюра облаков: устраняет пикселизацию и лесенку на низких разрешениях.")]
    public bool edgeBlur = true;

    [Range(0.5f, 12.0f), Tooltip("Радиус смягчения/блюра облаков в экранных пикселях (по умолчанию 2.0-4.0).")]
    public float blurRadius = 2.0f;

    [HideInInspector]
    public float edgeOverlap = 0.0f;

    [HideInInspector]
    public float edgeFalloff = 0.0f;

    public bool edgeProcessing
    {
        get => edgeBlur;
        set => edgeBlur = value;
    }

    public bool edgeAntiAliasing
    {
        get => edgeBlur;
        set => edgeBlur = value;
    }

    [Header("Geometry Occlusion (Отсечение геометрии)")]
    [Tooltip("Включено (код автора): луч облаков в Pass 0 обрезается картой глубин сцены. Экономит шаги за объектами, но на масштабах 0.1..0.33 вырезает вокруг капсулы/рук грубую лесенку. Выключено (рекомендуется): луч марширует сквозь ближние объекты, а отсечение 1:1 делает экранный шейдер Pass 1.")]
    public bool cullGeometryInPass0 = false;
}
