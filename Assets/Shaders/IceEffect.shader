Shader "Spell/Ice Effect"
{
    Properties
    {
        _IceAmount ("Ice Coverage", Range(0, 1)) = 1
        [HDR] _IceColor ("Ice Color", Color) = (0.16, 0.58, 0.85, 1)
        _FrostColor ("Frost Color", Color) = (0.78, 0.94, 1, 1)
        _FrostStrength ("Frost Strength", Range(0, 1)) = 0.65
        _Opacity ("Opacity", Range(0, 1)) = 0.85
        _Thickness ("Shell Thickness (Metres)", Range(0, 0.05)) = 0.003
        _Smoothness ("Smoothness", Range(0, 1)) = 0.8
        _LightInfluence ("Main Light Influence", Range(0, 1)) = 0.5

        _CrackStrength ("Crack Strength", Range(0, 1)) = 0.8
        _CrackScale ("Cracks Per Metre", Float) = 8
        _CrackWidth ("Crack Width", Range(0.001, 0.2)) = 0.025
        [HDR] _CrackColor ("Crack Glow Color", Color) = (0.2, 1.1, 1.8, 1)
        _CrackGlow ("Crack Glow", Range(0, 10)) = 1.5

        _NoiseScale ("Frost Noise Per Metre", Float) = 20
        _NoiseStrength ("Coverage Noise Strength", Range(0, 1)) = 0.75
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
        _RimStrength ("Rim Strength", Range(0, 3)) = 0.4
        _FacetStrength ("Crystal Facet Contrast", Range(0, 1)) = 0.35
        _StylizeStrength ("Stylized Shading", Range(0, 1)) = 0.5

        [Toggle] _UseSphereMask ("Use Sphere Mask", Float) = 0
        _MaskCenter ("Sphere Center (World Space)", Vector) = (0, 0, 0, 0)
        _MaskRadius ("Sphere Radius (Metres)", Float) = 0.25
        _MaskFeather ("Sphere Feather (Metres)", Float) = 0.08
        [Toggle] _UseTextureMask ("Use Texture Mask", Float) = 0
        _MaskTex ("Area Mask (R)", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }

        Pass
        {
            Name "IceOverlay"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MaskTex);
            SAMPLER(sampler_MaskTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MaskTex_ST;
                float4 _MaskCenter;
                half4 _IceColor;
                half4 _FrostColor;
                half4 _CrackColor;
                float _Thickness;
                float _CrackScale;
                float _NoiseScale;
                float _MaskRadius;
                float _MaskFeather;
                half _IceAmount;
                half _FrostStrength;
                half _Opacity;
                half _Smoothness;
                half _LightInfluence;
                half _CrackStrength;
                half _CrackWidth;
                half _CrackGlow;
                half _NoiseStrength;
                half _RimPower;
                half _RimStrength;
                half _FacetStrength;
                half _StylizeStrength;
                half _UseSphereMask;
                half _UseTextureMask;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 patternPosition : TEXCOORD2;
                float2 uv : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float SphereMask(float3 positionWS)
            {
                float radius = max(_MaskRadius, 0.0001);
                float feather = max(_MaskFeather, 0.0001);
                float distanceFromCenter = distance(positionWS, _MaskCenter.xyz);
                return 1.0 - smoothstep(max(0.0, radius - feather), radius, distanceFromCenter);
            }

            float3 Hash(float3 value)
            {
                value = frac(value * float3(0.1031, 0.1030, 0.0973));
                value += dot(value, value.yxz + 33.33);
                return frac((value.xxy + value.yxx) * value.zyx);
            }

            float FrostNoise(float3 position)
            {
                float3 cell = floor(position);
                float3 blend = frac(position);
                blend = blend * blend * (3.0 - 2.0 * blend);
                float lower = lerp(
                    lerp(Hash(cell).x, Hash(cell + float3(1, 0, 0)).x, blend.x),
                    lerp(Hash(cell + float3(0, 1, 0)).x, Hash(cell + float3(1, 1, 0)).x, blend.x),
                    blend.y
                );
                float upper = lerp(
                    lerp(Hash(cell + float3(0, 0, 1)).x, Hash(cell + float3(1, 0, 1)).x, blend.x),
                    lerp(Hash(cell + float3(0, 1, 1)).x, Hash(cell + float3(1, 1, 1)).x, blend.x),
                    blend.y
                );
                return lerp(lower, upper, blend.z);
            }

            float CrackMask(float3 position, out half cellTone)
            {
                float3 cell = floor(position);
                float3 localPosition = frac(position);
                float closest = 8.0;
                float secondClosest = 8.0;
                float3 bestCell = cell;

                // Nearest-cell distance differences form UV-independent fracture boundaries.
                [unroll]
                for (int z = -1; z <= 1; z++)
                {
                    [unroll]
                    for (int y = -1; y <= 1; y++)
                    {
                        [unroll]
                        for (int x = -1; x <= 1; x++)
                        {
                            float3 neighbour = float3(x, y, z);
                            float3 cellCoord = cell + neighbour;
                            float3 offset = neighbour + Hash(cellCoord) - localPosition;
                            float squaredDistance = dot(offset, offset);
                            if (squaredDistance < closest)
                            {
                                secondClosest = closest;
                                closest = squaredDistance;
                                bestCell = cellCoord;
                            }
                            else if (squaredDistance < secondClosest)
                            {
                                secondClosest = squaredDistance;
                            }
                        }
                    }
                }

                cellTone = Hash(bestCell).x;
                float edgeDistance = sqrt(secondClosest) - sqrt(closest);
                float width = max(_CrackWidth, 0.001);
                float antialiasing = max(fwidth(edgeDistance), 0.001);
                return 1.0 - smoothstep(width, width + antialiasing, edgeDistance);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float2 uv = TRANSFORM_TEX(input.uv, _MaskTex);
                float mask = _UseSphereMask > 0.5 ? SphereMask(positionWS) : 1.0;
                if (_UseTextureMask > 0.5)
                    mask *= SAMPLE_TEXTURE2D_LOD(_MaskTex, sampler_MaskTex, uv, 0).r;

                // Keep extrusion in world metres even when the source model is scaled.
                float3 shellPositionWS = positionWS + normalWS * max(_Thickness, 0.0) * saturate(_IceAmount) * mask;
                float4x4 objectToWorld = GetObjectToWorldMatrix();
                float3 objectScale = float3(
                    length(objectToWorld._m00_m10_m20),
                    length(objectToWorld._m01_m11_m21),
                    length(objectToWorld._m02_m12_m22)
                );

                output.positionCS = TransformWorldToHClip(shellPositionWS);
                output.positionWS = positionWS;
                output.normalWS = normalWS;
                output.patternPosition = input.positionOS.xyz * objectScale;
                output.uv = uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float mask = _UseSphereMask > 0.5 ? SphereMask(input.positionWS) : 1.0;
                if (_UseTextureMask > 0.5)
                    mask *= SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, input.uv).r;
                clip(mask * saturate(_IceAmount) * _Opacity * _IceColor.a - 0.0001);

                float noise = FrostNoise(input.patternPosition * max(_NoiseScale, 0.001));
                if (_UseSphereMask > 0.5)
                {
                    // Break up the feathered perimeter with crystal noise while staying inside _MaskRadius.
                    float edgeBreakup = (noise - 0.5) * saturate(_NoiseStrength) * 0.65;
                    mask = saturate(mask + edgeBreakup * (1.0 - abs(mask * 2.0 - 1.0)));
                }
                float noiseFeather = max(fwidth(noise) * 1.5, 0.015);
                float threshold = lerp(-noiseFeather, 1.0 + noiseFeather, saturate(_IceAmount));
                float growingCoverage = 1.0 - smoothstep(threshold - noiseFeather, threshold + noiseFeather, noise);
                float coverage = lerp(saturate(_IceAmount), growingCoverage, saturate(_NoiseStrength));
                half alpha = saturate(mask * coverage * _Opacity * _IceColor.a);
                clip(alpha - 0.0001);

                half3 normalWS = normalize(input.normalWS);
                half3 viewDirection = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half frost = saturate(_FrostStrength) * lerp(0.35h, 1.0h, noise);
                half3 color = lerp(_IceColor.rgb, _FrostColor.rgb, frost);

                half cracks = 0.0h;
                half cellTone = 0.5h;
                if (_CrackStrength > 0.0h || _FacetStrength > 0.0h)
                    cracks = CrackMask(input.patternPosition * max(_CrackScale, 0.001), cellTone);

                half facetShade = lerp(1.0h, lerp(0.76h, 1.24h, cellTone), saturate(_FacetStrength));
                color *= facetShade;

                Light mainLight = GetMainLight();
                half diffuse = saturate(dot(normalWS, mainLight.direction));
                half stylizedDiffuse = lerp(diffuse, smoothstep(0.15h, 0.45h, diffuse), saturate(_StylizeStrength));
                half3 lighting = 0.3h + mainLight.color * mainLight.distanceAttenuation * (0.2h + stylizedDiffuse * 0.8h);
                color *= lerp(half3(1, 1, 1), lighting, saturate(_LightInfluence));

                half3 halfDirection = SafeNormalize(mainLight.direction + viewDirection);
                half smoothness = saturate(_Smoothness) * (1.0h - frost * 0.6h);
                half specular = pow(saturate(dot(normalWS, halfDirection)), lerp(8.0h, 128.0h, smoothness));
                half stylizedSpecular = lerp(specular, smoothstep(0.25h, 0.45h, specular), saturate(_StylizeStrength) * 0.65h);
                color += mainLight.color * stylizedSpecular * (0.2h + smoothness * 0.8h);

                half rim = pow(1.0h - saturate(dot(normalWS, viewDirection)), max(_RimPower, 0.5h));
                half stylizedRim = lerp(rim, smoothstep(0.3h, 0.65h, rim), saturate(_StylizeStrength) * 0.75h);
                color += _FrostColor.rgb * stylizedRim * max(_RimStrength, 0.0h);

                if (_CrackStrength > 0.0h)
                {
                    half activeCracks = cracks * saturate(_CrackStrength);
                    color *= 1.0h - activeCracks * 0.6h;
                    color += _CrackColor.rgb * activeCracks * max(_CrackGlow, 0.0h);
                }

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
