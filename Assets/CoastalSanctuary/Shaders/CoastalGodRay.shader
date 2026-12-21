Shader "CoastalSanctuary/GodRay"
{
    Properties
    {
        [HDR] _Color ("Shaft Color", Color) = (1.35, 0.96, 0.56, 0.20)
        _Softness ("Edge Softness", Range(0.5, 4.0)) = 1.9
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "RenderPipeline"="HDRenderPipeline" }
        Cull Front ZWrite Off ZTest Always Blend SrcAlpha One, Zero One

        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode"="ForwardOnly" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma require cubearray
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Softness;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 positionRWS : TEXCOORD1;
            };

            Varyings vert(float3 positionOS : POSITION)
            {
                Varyings o;
                o.positionOS = positionOS;
                o.positionRWS = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(o.positionRWS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // WHY: Integrate backwards from the cube exit, clipping the visible interval to opaque depth.
                float3 ray = -GetWorldSpaceNormalizeViewDir(i.positionRWS);
                float3 stepOS = TransformWorldToObjectDir(ray, false);
                float3 span = (0.5 + i.positionOS * sign(stepOS)) / max(abs(stepOS), 1e-6);
                float eye = -TransformWorldToView(i.positionRWS).z;
                float scene = LinearEyeDepth(LoadCameraDepth(uint2(i.positionCS.xy)), _ZBufferParams);
                float projection = max(0.001, dot(ray, GetViewForwardDir()));
                float back = max(0.0, (eye - scene) / projection);
                float front = min(eye / projection, min(span.x, min(span.y, span.z)));
                if (front <= back) return 0.0;

                const int samples = 8;
                float stride = (front - back) / samples;
                float density = 0.0;
                float drift = 0.018 * sin(_Time.y * 0.37);
                [unroll]
                for (int k = 0; k < samples; k++)
                {
                    float3 p = i.positionOS - stepOS * (back + (k + 0.5) * stride);
                    float2 crossSection = p.xz * (1.0 + 0.42 * p.y);
                    float2 fine = crossSection - float2(0.227 + drift, -0.084);
                    float broad = exp2(-dot(crossSection, crossSection) * (27.0 * _Softness));
                    float narrow = exp2(-dot(fine, fine) * (102.0 * _Softness));
                    density += (broad + 0.62 * narrow) * (1.0 - smoothstep(0.25, 0.5, abs(p.y)));
                }

                float towardSun = saturate(dot(ray, TransformObjectToWorldDir(float3(0,1,0))));
                float phase = 0.28 + 0.72 * pow(towardSun, 6.0);
                float scatter = 1.0 - exp2(-0.19 * density * stride);
                return half4(_Color.rgb, _Color.a * phase * scatter);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
