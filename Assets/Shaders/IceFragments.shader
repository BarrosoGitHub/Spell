Shader "Spell/Ice Fragments"
{
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half2 tint : TEXCOORD1;
                float3 normal : TEXCOORD2;
            };

            Varyings Vert(float4 vertex : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(vertex);
                o.uv = uv * 2 - 1;
                o.tint = color.ra;
                o.normal = UnityObjectToWorldNormal(normal);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half fade = i.tint.y;
                if (i.tint.x < 0.5)
                {
                    float r2 = dot(i.uv,i.uv);
                    float halo = pow(saturate(1-r2),3);
                    float star = exp2(-abs(i.uv.x*i.uv.y)*180) * saturate(1-r2);
                    return half4((half3(0.14,0.4,0.96)*halo + half3(1.65,2.65,4)*star)*fade,0);
                }

                float face = abs(dot(normalize(i.normal),normalize(float3(-0.3,0.75,-0.6))));
                half3 ice = lerp(half3(0.035,0.27,0.86),half3(1.3,2,2.4),face*face);
                return half4(ice*fade,fade*0.92);
            }
            ENDHLSL
        }
    }
}
