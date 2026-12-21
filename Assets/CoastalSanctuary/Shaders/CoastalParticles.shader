Shader "CoastalSanctuary/Particles"
{
    Properties
    {
        [MainTexture] _BaseMap ("Particle", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        _SoftStreak ("Tapered Rain Streak", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination", Float) = 10
    }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode"="ForwardOnly" }
            Cull Off ZWrite Off
            Blend [_SrcBlend] [_DstBlend], Zero One
            HLSLPROGRAM
            #pragma target 4.5
            #pragma require cubearray
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _SoftStreak;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                float viewDist : TEXCOORD1;
            };

            Varyings vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0, float4 color : COLOR)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(posWS);
                o.uv = uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
                o.color = color * _BaseColor;
                o.viewDist = length(GetCameraRelativePositionWS(posWS));
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float4 col = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * i.color;
                if (_SoftStreak > 0.5)
                {
                    // Tapered fine rain streak: razor-thin across width, gentle teardrop along fall length
                    float across = abs(i.uv.x * 2.0 - 1.0);
                    float core = pow(saturate(1.0 - across), 3.2);
                    float along = saturate(i.uv.y);
                    float lengthFade = smoothstep(0.0, 0.24, along) * smoothstep(1.0, 0.32, along);
                    // Prevent giant opaque streaks right in front of the lens
                    float nearFade = smoothstep(1.1, 3.6, i.viewDist);
                    col.a *= core * lengthFade * lerp(0.18, 1.0, nearFade);
                }
                return col;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
