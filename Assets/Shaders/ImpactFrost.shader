Shader "Spell/Impact Frost"
{
    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Offset -1, -1
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float4 _FrostHits[3];

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vert(float4 vertex : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.normal = UnityObjectToWorldNormal(normal);
                o.world = mul(unity_ObjectToWorld, vertex).xyz + o.normal * 0.0015;
                o.pos = UnityWorldToClipPos(o.world);
                o.uv = uv;
                return o;
            }

            float2 Hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q,q.yzx + 33.33);
                return frac((q.xx + q.yz) * q.zy);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float front = -1;
                float flash = 0;
                [unroll] for (int j = 0; j < 3; j++)
                {
                    float age = _FrostHits[j].w;
                    float d = distance(i.world, _FrostHits[j].xyz);
                    float radius = lerp(0.115, 0.39, smoothstep(0,0.19,age));
                    radius *= 1 - smoothstep(0.48,1,age);
                    front = max(front, radius - d - step(1,age));
                    flash = max(flash, (1-smoothstep(0,0.075,age)) * pow(saturate(1-d/0.32),2));
                }
                clip(max(front+0.07,flash-0.001));

                // Anchor crystalline veins in the character UVs so they move with the skin.
                float2 uv = i.uv;
                float2 drift = sin(uv.yx*52 + sin(uv*83));
                float veins = sin(uv.x*93 + drift.x*2) * sin(uv.y*81 - drift.y*1.6);
                float2 p = uv * 46 + drift*0.38;
                float2 f = frac(p);
                float2 nearest = 4;
                [unroll] for (int y=-1; y<=1; y++)
                [unroll] for (int x=-1; x<=1; x++)
                {
                    float2 g = float2(x,y);
                    float2 delta = g + Hash(floor(p)+g) - f;
                    float d = dot(delta,delta);
                    nearest = float2(min(nearest.x,d),min(nearest.y,max(nearest.x,d)));
                }
                float vein = 1 - smoothstep(0,0.08,nearest.y-nearest.x);
                float edge = front + (nearest.x-0.22)*0.15 + vein*0.04 + veins*0.108;
                float coverage = smoothstep(0,0.095,edge) * smoothstep(-0.06,0.15,front);
                float3 n = normalize(i.normal);
                float rim = pow(1-saturate(dot(n,normalize(_WorldSpaceCameraPos-i.world))),2);
                float light = 0.46 + 0.36*n.y + 0.18*n.x;
                half3 ice = lerp(half3(0.022,0.16,0.46),half3(0.44,0.76,1.08),light);
                ice += half3(0.52,0.85,1.1) * (rim + vein*0.44 + nearest.x*0.52 + veins*0.17);
                float opacity = coverage * 0.84;
                return half4(ice*opacity + half3(1.45,2.4,3.6)*flash, opacity);
            }
            ENDHLSL
        }
    }
}
