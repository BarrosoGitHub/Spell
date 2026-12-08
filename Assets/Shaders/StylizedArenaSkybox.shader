Shader "Spell/Stylized Arena Skybox"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.13, 0.31, 0.58, 1)
        _MidSkyColor ("Mid Sky Color", Color) = (0.34, 0.56, 0.76, 1)
        _HorizonColor ("Horizon Mist Color", Color) = (0.58, 0.73, 0.79, 1)
        _GroundColor ("Ground Bounce Color", Color) = (0.11, 0.17, 0.14, 1)
        [HDR] _SunColor ("Sun Color", Color) = (1.0, 0.91, 0.74, 1)
        _SunSize ("Sun Disc Size", Range(0.002, 0.15)) = 0.032
        _SunHaloIntensity ("Sun Halo Intensity", Range(0, 3)) = 0.5
        _SunHaloExponent ("Sun Halo Tightness", Range(1, 64)) = 14
        _HorizonSharpness ("Horizon Blend", Range(0.5, 16)) = 4.5
        _CloudTint ("Cloud Highlight Color", Color) = (0.96, 0.97, 0.99, 1)
        _CloudOpacity ("Cloud Opacity", Range(0, 1)) = 0.35
        _Exposure ("Exposure", Range(0.2, 3)) = 1.15
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            Name "StylizedArenaSkybox"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                half4 _CloudTint;
                float _SunSize;
                float _SunHaloIntensity;
                float _SunHaloExponent;
                float _HorizonSharpness;
                half _CloudOpacity;
                half _Exposure;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 viewDir : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float SoftCloudFbm(float2 uv)
            {
                float n = ValueNoise2D(uv) * 0.6;
                n += ValueNoise2D(uv * 2.13 + 7.4) * 0.28;
                n += ValueNoise2D(uv * 4.41 + 19.1) * 0.12;
                return n;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.viewDir = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 dir = normalize(input.viewDir);
                float y = dir.y;

                // Blend zenith, mid-sky, and misty horizon seamlessly into ground bounce.
                float upperT = saturate(y);
                half3 upperSky = lerp(_MidSkyColor.rgb, _ZenithColor.rgb, pow(upperT, 0.65));
                float horizonFactor = exp(-abs(y) * _HorizonSharpness);
                half3 baseSky = y >= 0.0
                    ? lerp(upperSky, _HorizonColor.rgb, horizonFactor)
                    : lerp(_GroundColor.rgb, _HorizonColor.rgb, exp(y * (_HorizonSharpness * 1.35)));

                // Subtle painted clouds above the horizon.
                if (y > 0.03)
                {
                    float2 cloudUV = dir.xz / (y + 0.18) * 1.45;
                    float clouds = SoftCloudFbm(cloudUV + float2(_Time.y * 0.004, 0.0));
                    float cloudMask = smoothstep(0.54, 0.74, clouds) * smoothstep(0.03, 0.22, y) * _CloudOpacity;
                    baseSky = lerp(baseSky, _CloudTint.rgb, cloudMask);
                }

                // Sun disc and atmospheric Mie scatter driven by URP's Main Light direction.
                float3 sunDir = dot(_MainLightPosition.xyz, _MainLightPosition.xyz) > 0.0001
                    ? normalize(_MainLightPosition.xyz)
                    : normalize(float3(0.45, 0.68, -0.58));
                float sunDot = saturate(dot(dir, sunDir));
                float halo = pow(sunDot, _SunHaloExponent) * _SunHaloIntensity;
                float disc = smoothstep(1.0 - _SunSize * 0.15, 1.0 - _SunSize * 0.03, sunDot) * 2.2;
                float aboveGroundFade = smoothstep(-0.08, 0.06, y);

                half3 color = baseSky + _SunColor.rgb * (halo + disc) * aboveGroundFade;
                return half4(color * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
