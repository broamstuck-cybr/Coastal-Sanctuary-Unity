Shader "CoastalSanctuary/GodRay"
{
    Properties
    {
        _Color ("Shaft Color", Color) = (1.0, 0.80, 0.48, 0.16)
        _Softness ("Edge Softness", Range(0.5, 4.0)) = 2.0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off Blend SrcAlpha One

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Softness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 worldPos : TEXCOORD1; float3 worldNormal : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.worldPos = TransformObjectToWorld(v.positionOS.xyz);
                o.worldNormal = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(o.worldPos);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                float facing = pow(abs(dot(normalize(i.worldNormal), V)), 1.35);
                float horiz = sin(i.uv.x * 3.14159265);
                horiz = pow(saturate(horiz), _Softness);
                float vertFade = smoothstep(0.0, 0.25, i.uv.y) * smoothstep(1.0, 0.15, i.uv.y);
                float dust = 0.88 + 0.12 * sin(i.uv.x * 19.0 + _Time.y * 0.45);
                float a = _Color.a * facing * horiz * vertFade * dust;
                return half4(_Color.rgb, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
