Shader "Spell/Ice Spike"
{
    Properties { _Phase ("Wave phase", Float) = 0.4 }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float _Phase;
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float4 data : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 view : TEXCOORD2;
                float growth : TEXCOORD3;
            };

            Varyings Vert(float4 vertex : POSITION, float3 normal : NORMAL, float4 data : TEXCOORD0, float4 anchor : TEXCOORD1)
            {
                Varyings o;
                float age = _Phase - anchor.z;
                float growth = 1 - pow(1 - saturate(age / 0.17), 3);
                growth *= 1 - smoothstep(0.52, 0.77, age);
                float3 root = float3(anchor.x, 0, anchor.y);
                vertex.xyz = lerp(root, vertex.xyz, growth);
                o.pos = UnityObjectToClipPos(vertex);
                o.data = data;
                o.normal = UnityObjectToWorldNormal(normal);
                o.view = WorldSpaceViewDir(vertex);
                o.growth = growth;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 v = normalize(i.view);
                float rim = pow(1 - saturate(dot(n, v)), 2);
                float light = saturate(dot(n, normalize(float3(-0.45, 0.67, -0.58))) * 0.55 + 0.45);
                float h = saturate(i.data.z);
                float3 bary = float3(i.data.xy, 1 - i.data.x - i.data.y);
                float3 edge = smoothstep(0, fwidth(bary) * 0.85, bary);
                float seams = 1 - min(edge.x, min(edge.y, edge.z));
                float glow = smoothstep(0.48, 1, h) + 0.52 * pow(1-h, 6);
                half3 ice = lerp(half3(0.012,0.075,0.46), half3(0.17,0.62,1.12), light * 0.72 + i.data.w * 0.38);
                ice += half3(0.29,0.66,1.06) * (rim + 0.23 * seams + 0.38 * (1-i.growth));
                return half4(lerp(ice, half3(0.92,1.21,1.68), glow), 1);
            }
            ENDHLSL
        }
    }
}
