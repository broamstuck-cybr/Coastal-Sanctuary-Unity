Shader "CoastalSanctuary/SanctuaryWorldGlass"
{
    Properties
    {
        _BaseColor ("Glass Tint", Color) = (0.76, 0.90, 0.97, 0.11)
        _RimColor ("Reflection Color", Color) = (0.98, 0.88, 0.72, 1.0)
        _SkyTint ("Sky Reflection", Color) = (0.58, 0.76, 0.96, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "HDRenderPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
        }

        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode" = "ForwardOnly" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 4.5
            #pragma require cubearray
            #pragma vertex vert
            #pragma fragment frag

            #include "CoastalHDRP.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _RimColor;
                float4 _SkyTint;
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
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                o.positionWS = CoastalObjectToWorld(input.positionOS.xyz);
                o.positionCS = CoastalWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                return o;
            }

            half4 frag(Varyings input, bool facing : SV_IsFrontFace) : SV_Target
            {
                float3 N = normalize(input.normalWS * (facing ? 1.0 : -1.0));
                float3 V = CoastalViewDir(input.positionWS);
                float3 R = reflect(-V, N);
                CoastalLight sun = CoastalSun(input.positionCS.xy, input.positionWS, N);

                // Physically-inspired Schlick Fresnel for clear architectural conservatory glass
                float NoV = saturate(dot(N, V));
                float fresnel = 0.04 + 0.96 * pow(1.0 - NoV, 4.0);

                float skyBand = smoothstep(-0.15, 0.72, R.y);
                float3 sky = SampleSkyTexture(R, 1.5, 0).rgb * GetCurrentExposureMultiplier();
                float3 envReflect = lerp(_RimColor.rgb * 0.65, _SkyTint.rgb, skyBand) * min(sky, 1.5);

                float3 H = SafeNormalize(sun.direction + V);
                float spec = pow(saturate(dot(N, H)), 128.0) * 1.45;
                float glint = pow(saturate(dot(R, sun.direction)), 48.0) * 0.45;

                // Very light subtle edge/frame tint so interior stays crystal clear
                float3 tint = lerp(input.color.rgb * _BaseColor.rgb * 0.85, envReflect, saturate(fresnel * 0.92));
                float highlight = (spec + glint) * sun.shadowAttenuation * saturate(sun.color.r * 0.12);
                tint += highlight * sun.color / max(sun.color.r, 0.001);

                float alpha = saturate(_BaseColor.a + fresnel * 0.48 + highlight * 0.42);
                tint = CoastalFog(tint, input.positionCS, input.positionWS);
                return half4(tint, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
