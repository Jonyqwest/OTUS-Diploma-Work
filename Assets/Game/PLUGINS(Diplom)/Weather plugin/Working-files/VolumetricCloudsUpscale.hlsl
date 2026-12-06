#ifndef URP_VOLUMETRIC_CLOUDS_UPSCALE_HLSL
#define URP_VOLUMETRIC_CLOUDS_UPSCALE_HLSL

#ifndef RAW_FAR_CLIP_THRESHOLD
#define RAW_FAR_CLIP_THRESHOLD 1e-6
#endif

// Bilateral kernel size: KERNEL_SIZE 2 gives a 5x5 footprint (25 samples)
// which produces clean edge-preserving upscale without stalling mobile/VR GPUs
#define KERNEL_SIZE 2

// Avoid division by zero
#define _UpsampleTolerance 1e-5

half Weight(half distance)
{
    return exp(-distance * distance);
}

half4 BilateralUpscale(float2 screenUV)
{
    // Calculate the current screenUV in a low resolution texture.
    float2 offsetUV = (floor(screenUV * _VolumetricCloudsLightingTexture_TexelSize.zw) + 0.5) * _VolumetricCloudsLightingTexture_TexelSize.xy;
    half4 centerColor = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsLightingTexture, s_linear_clamp_sampler, screenUV, 0).rgba;

    half4 resultColor = half4(0.0, 0.0, 0.0, 0.0);
    half normalization = 0.0;

    for (int i = -KERNEL_SIZE; i <= KERNEL_SIZE; i++)
    {
        for (int j = -KERNEL_SIZE; j <= KERNEL_SIZE; j++)
        {
            float2 sampleUV = offsetUV + float2(i, j) * _VolumetricCloudsLightingTexture_TexelSize.xy;
            half4 neighborColor = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsLightingTexture, s_linear_clamp_sampler, sampleUV, 0).rgba;

            half2 dist = (screenUV - sampleUV) * _ScreenParams.xy;
            half colorDiff = length(centerColor.rgba - neighborColor.rgba);

            half weight = Weight(length(dist)) * rcp(colorDiff + _UpsampleTolerance);

            resultColor += neighborColor * weight;
            normalization += weight;
        }
    }
    
    resultColor *= rcp(normalization);

    return resultColor;
}

half BilateralUpscaleTransmittance(float2 screenUV)
{
    // Calculate the current screenUV in a low resolution texture.
    float2 offsetUV = (floor(screenUV * _VolumetricCloudsLightingTexture_TexelSize.zw) + 0.5) * _VolumetricCloudsLightingTexture_TexelSize.xy;
    half centerTransmittance = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsLightingTexture, s_linear_clamp_sampler, screenUV, 0).a;

    half resultTransmittance = 0.0;
    half normalization = 0.0;

    for (int i = -KERNEL_SIZE; i <= KERNEL_SIZE; i++)
    {
        for (int j = -KERNEL_SIZE; j <= KERNEL_SIZE; j++)
        {
            float2 sampleUV = offsetUV + float2(i, j) * _VolumetricCloudsLightingTexture_TexelSize.xy;
            half neighborTransmittance = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsLightingTexture, s_linear_clamp_sampler, sampleUV, 0).a;

            half2 dist = (screenUV - sampleUV) * _ScreenParams.xy;
            half transmittanceDiff = abs(centerTransmittance - neighborTransmittance);

            half weight = Weight(length(dist)) * rcp(transmittanceDiff + _UpsampleTolerance);

            resultTransmittance += neighborTransmittance * weight;
            normalization += weight;
        }
    }

    resultTransmittance *= rcp(normalization);

    return resultTransmittance;
}

#ifndef URP_VOLUMETRIC_CLOUDS_DEFINES_HLSL
// Fallback declaration if VolumetricCloudsDefs.hlsl is not included
float4 _CloudDepthFadeParams;
float4 _CloudEdgeParams;
#endif

int _CloudsUpscaleMode;

half4 SampleCloudKawase(float2 uv)
{
    float2 offset = _VolumetricCloudsLightingTexture_TexelSize.xy * 0.75;

    half4 c0 = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsLightingTexture, s_linear_clamp_sampler, uv + float2( offset.x,  offset.y), 0).rgba;
    half4 c1 = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsLightingTexture, s_linear_clamp_sampler, uv + float2(-offset.x,  offset.y), 0).rgba;
    half4 c2 = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsLightingTexture, s_linear_clamp_sampler, uv + float2( offset.x, -offset.y), 0).rgba;
    half4 c3 = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsLightingTexture, s_linear_clamp_sampler, uv + float2(-offset.x, -offset.y), 0).rgba;

    return (c0 + c1 + c2 + c3) * 0.25;
}

// 9-точечный Super-Soft Kawase: Центр Bilinear (25%) + Внутренний круг 0.75 (50%) + Внешний круг 1.5 (25%)
// Идеальный двумерный колокол Гаусса для полного устранения блочности на низких разрешениях (0.05..0.1)
half4 SampleCloudSuperSoftKawase(float2 uv)
{
    float2 off1 = _VolumetricCloudsLightingTexture_TexelSize.xy * 0.75;
    float2 off2 = _VolumetricCloudsLightingTexture_TexelSize.xy * 1.5;

    // Центр (чистый билинейный)
    half4 center = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsLightingTexture, s_linear_clamp_sampler, uv, 0).rgba;

    // Внутреннее кольцо
    half4 c0 = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsLightingTexture, s_linear_clamp_sampler, uv + float2( off1.x,  off1.y), 0).rgba;
    half4 c1 = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsLightingTexture, s_linear_clamp_sampler, uv + float2(-off1.x,  off1.y), 0).rgba;
    half4 c2 = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsLightingTexture, s_linear_clamp_sampler, uv + float2( off1.x, -off1.y), 0).rgba;
    half4 c3 = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsLightingTexture, s_linear_clamp_sampler, uv + float2(-off1.x, -off1.y), 0).rgba;

    // Внешнее кольцо
    half4 o0 = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsLightingTexture, s_linear_clamp_sampler, uv + float2( off2.x,  off2.y), 0).rgba;
    half4 o1 = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsLightingTexture, s_linear_clamp_sampler, uv + float2(-off2.x,  off2.y), 0).rgba;
    half4 o2 = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsLightingTexture, s_linear_clamp_sampler, uv + float2( off2.x, -off2.y), 0).rgba;
    half4 o3 = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsLightingTexture, s_linear_clamp_sampler, uv + float2(-off2.x, -off2.y), 0).rgba;

    return center * 0.25 + (c0 + c1 + c2 + c3) * 0.125 + (o0 + o1 + o2 + o3) * 0.0625;
}

half4 SampleCloudRaw(float2 uv)
{
    if (_CloudsUpscaleMode == 3)
    {
        return SampleCloudSuperSoftKawase(uv);
    }
    if (_CloudsUpscaleMode == 2)
    {
        return SampleCloudKawase(uv);
    }
#ifdef _LOW_RESOLUTION_CLOUDS
    return BilateralUpscale(uv);
#else
    return SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsLightingTexture, s_linear_clamp_sampler, uv, 0).rgba;
#endif
}

struct CloudSample
{
    half4 color;
    bool isOccluded;
};

float SampleSmoothedCloudDepth(float2 uv)
{
    // Шаг фильтра пропорционален размеру лоу-рез текселя (расширяем до 1.25 для Super-Soft)
    float mult = _CloudsUpscaleMode == 3 ? 1.25 : 0.75;
    float2 offset = _VolumetricCloudsLightingTexture_TexelSize.xy * mult;

    // Сэмплируем центр и 4 диагональных соседа
    float dCenter = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsDepthTexture, s_point_clamp_sampler, uv, 0).r;
    float d0 = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsDepthTexture, s_point_clamp_sampler, uv + float2( offset.x,  offset.y), 0).r;
    float d1 = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsDepthTexture, s_point_clamp_sampler, uv + float2(-offset.x,  offset.y), 0).r;
    float d2 = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsDepthTexture, s_point_clamp_sampler, uv + float2( offset.x, -offset.y), 0).r;
    float d3 = SAMPLE_TEXTURE2D_X_LOD(_VolumetricCloudsDepthTexture, s_point_clamp_sampler, uv + float2(-offset.x, -offset.y), 0).r;

    // Умное накопление: игнорируем небо (>90000м), усредняем только реальные облака
    float sumDepth = 0.0;
    float sumWeight = 0.0;

    if (dCenter < 90000.0) { sumDepth += dCenter; sumWeight += 1.0; }
    if (d0 < 90000.0) { sumDepth += d0; sumWeight += 1.0; }
    if (d1 < 90000.0) { sumDepth += d1; sumWeight += 1.0; }
    if (d2 < 90000.0) { sumDepth += d2; sumWeight += 1.0; }
    if (d3 < 90000.0) { sumDepth += d3; sumWeight += 1.0; }

    // Если хотя бы у одного соседа есть облако — берем сглаженное среднее, иначе небо (100000м)
    return sumWeight > 0.0 ? (sumDepth / sumWeight) : 100000.0;
}

CloudSample SampleAndFadeCloud(float2 uv)
{
    CloudSample result;
    float depth = SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, s_point_clamp_sampler, uv, 0).r;
    result.isOccluded = abs(depth - UNITY_RAW_FAR_CLIP_VALUE) > RAW_FAR_CLIP_THRESHOLD;

    half4 cloudsColor = SampleCloudRaw(uv);

#if defined(_OUTPUT_CLOUDS_DEPTH)
    if (result.isOccluded)
    {
        float cloudDepthEye = SampleSmoothedCloudDepth(uv);
        bool hasCloud = cloudDepthEye < 90000.0;

        float sceneDepthEye = LinearEyeDepth(depth, _ZBufferParams);

        // Distance between the geometry and the cloud front in real meters
        float depthDiff = sceneDepthEye - cloudDepthEye;

        // Base fade range and distance adaptive scaling
        float baseFade = _CloudDepthFadeParams.x >= 0.0 ? _CloudDepthFadeParams.x : 50.0;
        float fadeRange = max(baseFade, sceneDepthEye * _CloudDepthFadeParams.y);
        fadeRange = max(fadeRange, 0.001);

        if (!hasCloud)
        {
            // На геометрии (горах, объектах), если в буфере глубины облака нет —
            // полностью обнуляем цвет облака, чтобы размытый хвост (Kawase) не просвечивал поверх гор!
            cloudsColor = half4(0.0, 0.0, 0.0, 1.0);
        }
        else
        {
            // ДВУСТОРОННЕЕ МЯГКОЕ РАСТВОРЕНИЕ (Soft Depth Dissolve):
            // Зона плавного перехода вокруг точки контакта горы и облака (±fadeRange).
            // depthDiff > +fadeRange -> 1.0 (облако явно перед горой)
            // depthDiff = 0.0        -> 0.5 (облако на хребте, мягкая полупрозрачность)
            // depthDiff < -fadeRange -> 0.0 (облако глубоко за горой, скрыто)
            float t = saturate((depthDiff + fadeRange) / (2.0 * fadeRange));
            float fade = smoothstep(0.0, 1.0, t);

            cloudsColor.rgb *= fade;
            cloudsColor.a = lerp(1.0, cloudsColor.a, fade);
        }
    }
#else
    if (result.isOccluded)
    {
        cloudsColor = half4(0.0, 0.0, 0.0, 1.0);
    }
#endif

    result.color = cloudsColor;
    return result;
}

float GetEyeDepthOrSky(float rawDepth)
{
    if (abs(rawDepth - UNITY_RAW_FAR_CLIP_VALUE) <= RAW_FAR_CLIP_THRESHOLD)
        return 100000.0;
    return LinearEyeDepth(rawDepth, _ZBufferParams);
}

half4 SampleCloudWithAntiAliasing(float2 screenUV)
{
    // _CloudEdgeParams:
    // x = edge processing toggle (1.0 = on, 0.0 = off)
    // y = blur radius in pixels (e.g. 1.5 - 2.5)
    // z = edge overlap strength (0.0 .. 1.0)
    // w = edge falloff rate (0.05 .. 1.0, default 0.5)

    // =========================================================================
    // =========================================================================
    CloudSample centerSample = SampleAndFadeCloud(screenUV);

    // При выключенном смягчении возвращаем исходный сэмпл
    if (_CloudEdgeParams.x <= 0.5)
    {
        return centerSample.color;
    }

    // Чистый экранный пост-блюр облаков с радиусом blurRadius (в экранных пикселях)
    float blurRadius = max(_CloudEdgeParams.y, 0.5);
    float2 offset = _ScreenSize.zw * blurRadius;

    // 4 диагональных сэмпла со смещением blurRadius
    half4 c0 = SampleAndFadeCloud(screenUV + float2( offset.x,  offset.y)).color;
    half4 c1 = SampleAndFadeCloud(screenUV + float2(-offset.x,  offset.y)).color;
    half4 c2 = SampleAndFadeCloud(screenUV + float2( offset.x, -offset.y)).color;
    half4 c3 = SampleAndFadeCloud(screenUV + float2(-offset.x, -offset.y)).color;

    // Смешиваем: 50% центр + по 12.5% на каждый диагональный сэмпл (мягкий колокол Гаусса)
    return centerSample.color * 0.5 + (c0 + c1 + c2 + c3) * 0.125;
}

#endif