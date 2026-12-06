using System;
using UnityEngine;

[CreateAssetMenu(fileName = "CloudsProfile", menuName = "Weather/Clouds Profile")]
public class CloudsProfile : ScriptableObject
{
    [Header("Platform Target Profiles")]
    [Tooltip("Quality profile for PC / Desktop.")]
    public VolumetricCloudsQualityProfile PC;

    [Tooltip("Quality profile for Mobile (Android / iOS).")]
    public VolumetricCloudsQualityProfile mobile;

    [Tooltip("Quality profile for WebGL.")]
    public VolumetricCloudsQualityProfile web;

    [Tooltip("Quality profile for VR Headsets (stereo rendering).")]
    public VolumetricCloudsQualityProfile VR;

    [Header("Horizon Fog & Tinting (Атмосфера и Горизонт)")]
    [Tooltip("Включить окрашивание и растворение дальних облаков в туман горизонта.")]
    public bool fogFade = true;

    [Tooltip("Автоматически синхронизировать цвет горизонта с материалом Skybox (из RenderSettings.skybox).")]
    public bool syncWithSkybox = true;

    [Tooltip("Использовать собственный цвет тумана вместо тумана сцены (если syncWithSkybox выключен).")]
    public bool useCustomFogColor = false;

    [Tooltip("Собственный цвет тумана для горизонта и облаков.")]
    public Color customFogColor = new Color(0.7f, 0.75f, 0.8f, 1.0f);

    [Range(0.1f, 30.0f), Tooltip("Множитель дистанции тумана относительно дистанции тумана сцены (по умолчанию 10x).")]
    public float fogDistanceScale = 10.0f;

    [Range(0.0f, 1.0f), Tooltip("Интенсивность смешивания с цветом тумана (0 = без тумана, 1 = полный переход).")]
    public float fogIntensity = 1.0f;

    [Range(0.0f, 1.0f), Tooltip("Заполнение просветов между облаками на горизонте (0 = видны дыры, 1 = сплошной ровный горизонт).")]
    public float fogInfill = 0.9f;

    // Property aliases for casing convenience
    public VolumetricCloudsQualityProfile pc { get => PC; set => PC = value; }
    public VolumetricCloudsQualityProfile vr { get => VR; set => VR = value; }

    /// <summary>
    /// Resolves the active profile based on VR mode and platform.
    /// </summary>
    public VolumetricCloudsQualityProfile GetProfile(bool isVR)
    {
        if (isVR)
            return VR != null ? VR : PC;

        #if UNITY_WEBGL
        if (web != null) return web;
        #endif

        if (Application.isMobilePlatform)
            return mobile != null ? mobile : PC;

        return PC != null ? PC : VR;
    }
}
