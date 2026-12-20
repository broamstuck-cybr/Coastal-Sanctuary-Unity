Shader "CoastalSanctuary/SanctuaryWorldGlass"
{
    Properties
    {
        _BaseColor ("Glass Tint", Color) = (0.72, 0.90, 0.98, 0.42)
        _RimColor ("Reflection Color", Color) = (0.95, 0.84, 0.68, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
        }

        Pass
        {
            Name "ForwardGlass"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _RimColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 color      : COLOR;
                half fogFactor    : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input, half facing : VFACE) : SV_Target
            {
                float3 N = normalize(input.normalWS * (facing < 0.0 ? -1.0 : 1.0));
                float3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float fresnel = pow(1.0 - max(0.0, dot(N, V)), 2.8);
                float3 tint = lerp(input.color.rgb * _BaseColor.rgb, _RimColor.rgb, fresnel * 0.65);
                float alpha = saturate(_BaseColor.a + fresnel * 0.36);
                tint = MixFog(tint, input.fogFactor);
                return half4(tint, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
