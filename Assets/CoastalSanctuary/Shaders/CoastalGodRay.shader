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
        Cull Off ZWrite Off Blend SrcAlpha One

        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode"="ForwardOnly" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "CoastalHDRP.hlsl"


            float _SanctuaryNight;
            float _SanctuaryCloud;
            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Softness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 worldPos : TEXCOORD1; float3 worldNormal : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.worldPos = CoastalObjectToWorld(v.positionOS.xyz);
                o.worldNormal = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = CoastalWorldToHClip(o.worldPos);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 V = CoastalViewDir(i.worldPos);
                float facing = smoothstep(0.04, 0.64, abs(dot(normalize(i.worldNormal), V)));
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float sceneZ = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float rayZ = -CoastalWorldToView(i.worldPos).z;
                float soft = smoothstep(0.0, 1.35, sceneZ - rayZ) * smoothstep(0.5, 2.5, rayZ);
                float y = i.uv.y;
                float x = (i.uv.x - 0.5) * lerp(1.8, 3.7, y);
                float feather = exp2(-x * x * _Softness * 2.8);
                float border = smoothstep(0.0, 0.21, min(i.uv.x, 1.0 - i.uv.x))
                             * smoothstep(0.0, 0.33, y) * (1.0 - smoothstep(0.62, 1.0, y));
                CoastalLight sun = CoastalSun();
                float cosine = clamp(dot(-V, sun.direction), -1.0, 1.0);
                float phase = pow(0.2025 / (1.3025 - 1.1 * cosine), 1.5);
                float weather = (1.0 - saturate(_SanctuaryNight)) * (1.0 - smoothstep(0.42, 1.0, _SanctuaryCloud));
                float shaft = (0.08 + 0.92 * phase) * weather * saturate(sun.color.r * 0.12);
                float a = _Color.a * facing * feather * border * soft * shaft / (1.0 + 2.2 * shaft);
                return half4(_Color.rgb * lerp(float3(1,1,1), sun.color / max(sun.color.r, 0.001), 0.32), a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
