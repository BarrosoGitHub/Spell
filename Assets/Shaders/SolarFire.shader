Shader "Spell/Solar Fire"
{
    Properties
    {
        [Enum(Core,0,Plume,1,Spark,2)] _Layer ("Layer", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            CBUFFER_START(UnityPerMaterial)
                float _Layer;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half life : TEXCOORD1;
            };

            Varyings Vert(float4 position : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(position);
                output.uv = uv * 2.0 - 1.0;
                output.life = color.a;
                return output;
            }

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x),
                    f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv;
                float r2 = dot(p, p);
                half life = input.life;
                if (_Layer > 1.5)
                {
                    half streak = saturate(1.0 - r2);
                    return half4(half3(5, 2.7, 0.65) * streak * streak * life, 0);
                }

                float2 flow = p * 3.1 + float2(_Time.y * 1.8, -_Time.y * 3.5);
                float n = Noise(flow) * 0.62 + Noise(flow * 2.2 + 17) * 0.26
                    + Noise(flow * 4.7) * 0.12;
                float edge = saturate(1.0 - r2);
                if (_Layer < 0.5)
                {
                    float core = 1.0 - smoothstep(0.016, 0.17, r2 + (n - 0.5) * 0.14);
                    float halo = edge * exp2(-3.0 * r2);
                    return half4(half3(5, 3.8, 1.65) * core + half3(2.3, 1.23, 0.32) * halo, 0);
                }

                // The same eddies cool from luminous flame to translucent soot.
                float density = edge * smoothstep(0.19, 0.72, n - r2 * 0.17);
                float heat = smoothstep(0.69, 1.03, life + (n - 0.5) * 0.42 - r2 * 0.14);
                half soot = density * (1 - heat) * smoothstep(0, 0.55, life) * 0.30;
                half3 fire = lerp(half3(1.7, 0.23, 0.012), half3(5, 2.6, 0.42), heat * heat);
                return half4(half3(0.017, 0.014, 0.019) * soot + fire * density * heat, soot);
            }
            ENDHLSL
        }
    }
}
