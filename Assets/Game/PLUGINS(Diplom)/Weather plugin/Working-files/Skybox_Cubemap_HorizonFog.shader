Shader "Weather/Skybox_Cubemap_HorizonFog"
{
    Properties
    {
        _Tint ("Tint Color", Color) = (.5, .5, .5, 1)
        [Gamma] _Exposure ("Exposure", Range(0, 8)) = 1.0
        _Rotation ("Rotation", Range(0, 360)) = 0
        [NoScaleOffset] _Tex ("Cubemap (HDR)", Cube) = "grey" {}

        [Header(Horizon Fog Blending)]
        [Toggle(_USE_SCENE_FOG)] _UseSceneFog ("Use Scene Fog Color", Float) = 1.0
        _CustomFogColor ("Custom Fog Color", Color) = (0.7, 0.75, 0.8, 1)
        _HorizonOffset ("Horizon Height Offset", Range(-0.3, 0.3)) = 0.0
        _HorizonBlur ("Horizon Softness (Transition Width)", Range(0.001, 0.4)) = 0.08
        _FogIntensity ("Fog Blend Intensity", Range(0, 1)) = 1.0
        _BelowHorizonDensity ("Below Horizon Fill", Range(0, 1)) = 1.0
        _DitherStrength ("Horizon Dithering (Anti-Banding)", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_instancing
            #pragma shader_feature_local _USE_SCENE_FOG

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/EntityLighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 texcoord   : TEXCOORD0;
                float3 viewDirWS  : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURECUBE(_Tex);
            SAMPLER(sampler_Tex);

            half4 _Tex_HDR;
            half4 _Tint;
            half _Exposure;
            float _Rotation;

            half4 _CustomFogColor;
            float _HorizonOffset;
            float _HorizonBlur;
            half _FogIntensity;
            half _BelowHorizonDensity;
            half _DitherStrength;

            float3 RotateAroundYInDegrees(float3 vertex, float degrees)
            {
                float alpha = degrees * (PI / 180.0);
                float sina, cosa;
                sincos(alpha, sina, cosa);
                float2x2 m = float2x2(cosa, -sina, sina, cosa);
                return float3(mul(m, vertex.xz), vertex.y).xzy;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.viewDirWS = input.positionOS.xyz;
                output.texcoord = RotateAroundYInDegrees(input.positionOS.xyz, _Rotation);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Sample cubemap with HDR decoding
                half4 tex = SAMPLE_TEXTURECUBE(_Tex, sampler_Tex, input.texcoord);
                half3 skyColor = DecodeHDREnvironment(tex, _Tex_HDR);
                skyColor = skyColor * _Tint.rgb * _Exposure;

                // Fog target color (scene RenderSettings.fogColor or custom)
            #if defined(_USE_SCENE_FOG)
                half3 fogColor = unity_FogColor.rgb;
            #else
                half3 fogColor = _CustomFogColor.rgb;
            #endif

                // Horizon elevation based on normalized direction (half precision for mobile GPU)
                half3 viewDir = normalize((half3)input.viewDirWS);
                half h = viewDir.y - (half)_HorizonOffset;

                // Smoothstep transition: 0 = horizon/below, 1 = clear sky
                half horizonBlur = max((half)_HorizonBlur, (half)0.0001);
                half horizonFactor = smoothstep((half)0.0, horizonBlur, h);

                // If below horizon, apply solid fill
                if (h <= (half)0.0)
                {
                    horizonFactor = (half)1.0 - (half)_BelowHorizonDensity;
                }

                // Blend factor (1 = full fog, 0 = sky)
                half fogBlend = saturate(((half)1.0 - horizonFactor) * (half)_FogIntensity);

                half3 finalColor = skyColor;
                if (fogBlend > (half)0.001)
                {
                    if (fogBlend < (half)0.999 && _DitherStrength > (half)0.0)
                    {
                        half2 screenPos = (half2)input.positionCS.xy;
                        half dither = (frac((half)52.9829 * frac(dot(screenPos, (half2)float2(0.06711056, 0.00583715)))) - (half)0.5) * ((half)1.0 / (half)255.0) * (half)_DitherStrength;
                        fogBlend = saturate(fogBlend + dither);
                    }
                    finalColor = lerp(skyColor, fogColor, fogBlend);
                }

                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
