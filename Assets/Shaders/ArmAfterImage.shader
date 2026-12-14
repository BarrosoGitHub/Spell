Shader "Spell/Arm After Image"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination Blend", Float) = 10

        [HDR] _CoreColor ("Core Color", Color) = (0.22, 0.65, 1.35, 1)
        [HDR] _RimColor ("Rim Color", Color) = (0.8, 1.45, 2.3, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.2
        _RimStrength ("Rim Strength", Range(0, 4)) = 1.25
        _Opacity ("Opacity", Range(0, 1)) = 0.55
        _Alpha ("Instance Fade", Range(0, 1)) = 1
        _NormalExpansion ("Normal Expansion (Metres)", Range(0, 0.02)) = 0.002

        _ArmRadius ("Arm Capsule Radius (Metres)", Float) = 0.13
        _MaskFeather ("Mask Feather (Metres)", Float) = 0.045
        _TorsoExclusion ("Torso Exclusion", Range(0, 1.5)) = 0.9

        _SegCount ("Active Arm Segments", Float) = 0
        _Seg0A ("Segment 0 Start", Vector) = (0, 0, 0, 0)
        _Seg0B ("Segment 0 End", Vector) = (0, 0, 0, 0)
        _Seg1A ("Segment 1 Start", Vector) = (0, 0, 0, 0)
        _Seg1B ("Segment 1 End", Vector) = (0, 0, 0, 0)
        _Seg2A ("Segment 2 Start", Vector) = (0, 0, 0, 0)
        _Seg2B ("Segment 2 End", Vector) = (0, 0, 0, 0)
        _Seg3A ("Segment 3 Start", Vector) = (0, 0, 0, 0)
        _Seg3B ("Segment 3 End", Vector) = (0, 0, 0, 0)
        _Seg4A ("Segment 4 Start", Vector) = (0, 0, 0, 0)
        _Seg4B ("Segment 4 End", Vector) = (0, 0, 0, 0)
        _Seg5A ("Segment 5 Start", Vector) = (0, 0, 0, 0)
        _Seg5B ("Segment 5 End", Vector) = (0, 0, 0, 0)
        _TorsoA ("Torso Start", Vector) = (0, 0, 0, 0)
        _TorsoB ("Torso End", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+5" "RenderType" = "Transparent" }

        Pass
        {
            Name "ArmAfterImage"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _SrcBlend;
                float _DstBlend;
                half4 _CoreColor;
                half4 _RimColor;
                half _RimPower;
                half _RimStrength;
                half _Opacity;
                half _Alpha;
                float _NormalExpansion;
                float _ArmRadius;
                float _MaskFeather;
                float _TorsoExclusion;
                float _SegCount;
                float4 _Seg0A;
                float4 _Seg0B;
                float4 _Seg1A;
                float4 _Seg1B;
                float4 _Seg2A;
                float4 _Seg2B;
                float4 _Seg3A;
                float4 _Seg3B;
                float4 _Seg4A;
                float4 _Seg4B;
                float4 _Seg5A;
                float4 _Seg5B;
                float4 _TorsoA;
                float4 _TorsoB;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float DistanceToSegment(float3 p, float3 a, float3 b)
            {
                float3 ab = b - a;
                float lenSq = dot(ab, ab);
                if (lenSq <= 0.000001)
                    return distance(p, a);

                float t = saturate(dot(p - a, ab) / lenSq);
                return distance(p, a + ab * t);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 expandedWS = positionWS + normalWS * max(_NormalExpansion, 0.0);

                output.positionCS = TransformWorldToHClip(expandedWS);
                output.positionWS = positionWS;
                output.normalWS = normalWS;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half baseAlpha = saturate(_Alpha) * saturate(_Opacity);
                clip(baseAlpha - 0.0001h);

                float armMask = 1.0;
                if (_SegCount > 0.5)
                {
                    float minArmDist = 1000.0;
                    if (_SegCount > 0.5) minArmDist = min(minArmDist, DistanceToSegment(input.positionWS, _Seg0A.xyz, _Seg0B.xyz));
                    if (_SegCount > 1.5) minArmDist = min(minArmDist, DistanceToSegment(input.positionWS, _Seg1A.xyz, _Seg1B.xyz));
                    if (_SegCount > 2.5) minArmDist = min(minArmDist, DistanceToSegment(input.positionWS, _Seg2A.xyz, _Seg2B.xyz));
                    if (_SegCount > 3.5) minArmDist = min(minArmDist, DistanceToSegment(input.positionWS, _Seg3A.xyz, _Seg3B.xyz));
                    if (_SegCount > 4.5) minArmDist = min(minArmDist, DistanceToSegment(input.positionWS, _Seg4A.xyz, _Seg4B.xyz));
                    if (_SegCount > 5.5) minArmDist = min(minArmDist, DistanceToSegment(input.positionWS, _Seg5A.xyz, _Seg5B.xyz));

                    float radius = max(_ArmRadius, 0.001);
                    float feather = clamp(_MaskFeather, 0.0005, radius);
                    armMask = 1.0 - smoothstep(radius - feather, radius, minArmDist);

                    float3 torsoSpan = _TorsoB.xyz - _TorsoA.xyz;
                    if (_TorsoExclusion > 0.001 && dot(torsoSpan, torsoSpan) > 0.000001)
                    {
                        float torsoDist = DistanceToSegment(input.positionWS, _TorsoA.xyz, _TorsoB.xyz);
                        float torsoMargin = torsoDist * _TorsoExclusion - minArmDist;
                        armMask *= smoothstep(-feather, feather, torsoMargin);
                    }
                }

                clip(armMask - 0.0001);

                half3 normalWS = normalize(input.normalWS);
                half3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half ndotv = saturate(dot(normalWS, viewDir));
                half rim = pow(1.0h - ndotv, max(_RimPower, 0.5h));

                half3 color = _CoreColor.rgb + _RimColor.rgb * rim * max(_RimStrength, 0.0h);
                half alpha = saturate((half)armMask * baseAlpha * lerp(0.55h, 1.0h, rim));
                clip(alpha - 0.0001h);

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
