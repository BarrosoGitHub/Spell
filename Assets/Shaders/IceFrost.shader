Shader "Spell/Ice Frost"
{
    Properties { _Phase ("Wave phase", Float) = 0.4 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            float _Phase;
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float4 data : TEXCOORD0;
                float age : TEXCOORD1;
            };

            Varyings Vert(float4 vertex : POSITION, float4 data : TEXCOORD0, float4 anchor : TEXCOORD1)
            {
                Varyings o;
                float age = _Phase - anchor.z;
                o.age = age;
                o.data = data;
                if (data.z < 0.5)
                {
                    o.pos = UnityObjectToClipPos(vertex);
                }
                else
                {
                    float seed = data.w;
                    float t = saturate(age / 0.62);
                    float dust = step(1.5, data.z);
                    float3 motion = float3(sin(seed*74)*0.62, 0.48 + seed*0.68, cos(seed*51)*0.52 + 0.24);
                    float3 local = float3(anchor.x, 0, anchor.y) + motion * t * (0.65 + dust);
                    local.y -= t*t*dust*0.64;
                    float3 view = UnityObjectToViewPos(local);
                    float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1,0,0)));
                    view.xy += data.xy * anchor.w * scale * lerp(0.48+t, 1, dust);
                    o.pos = mul(UNITY_MATRIX_P, float4(view,1));
                }
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.data.xy;
                float r = length(p);
                float s = i.data.w;
                float age = i.age;
                float fade = 1 - smoothstep(0.75, 1, _Phase);
                if (i.data.z < 0.5)
                {
                    float a = atan2(p.y,p.x+0.00001) + 19*s;
                    float border = 0.61 + 0.065*sin(7*a) + 0.045*sin(13*a);
                    float rays = pow(saturate(cos(8*a + 1.8*sin(3*a))), 26);
                    float extent = (border + rays * 0.32) * smoothstep(-0.72, 0.08, age);
                    float fill = 1 - smoothstep(extent-0.09, extent, r);
                    float edge = 1 - smoothstep(0,0.047,abs(r-extent));
                    float halo = pow(saturate(1-r), 2);
                    float wave = smoothstep(-0.8, 0, age);
                    float pulse = 1 + 0.65 * saturate(1-abs(age)*5);
                    return half4((half3(0.052,0.235,0.65)*fill + half3(0.49,1.05,1.65)*edge
                        + half3(0.27,0.56,1)*halo) * wave * fade * pulse, 0);
                }

                float alpha = smoothstep(0,0.075,age) * (1 - smoothstep(0.17,0.63,age)) * fade;
                if (i.data.z > 1.5)
                {
                    float sparkle = saturate(1 - abs(p.x*p.y)*30) * saturate(1-r);
                    return half4(half3(2.4,3.8,4.5) * sparkle * alpha, 0);
                }

                float noise = sin(p.x*11+s*17+age*7) * cos(p.y*14+sin(p.x*9)+s*33);
                float mist = pow(saturate(1-r + noise*0.14), 2);
                return half4(half3(0.21,0.32,0.5)*mist*alpha, 0);
            }
            ENDHLSL
        }
    }
}
