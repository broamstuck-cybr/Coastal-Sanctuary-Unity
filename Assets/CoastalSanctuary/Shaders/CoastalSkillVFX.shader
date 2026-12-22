Shader "CoastalSanctuary/SkillVFX"
{
    Properties
    {
        [MainTexture] _MainTex ("VFX Texture", 2D) = "black" {}
        [HDR] _BaseColor ("Primary HDR Tint", Color) = (0.3, 0.9, 2.2, 1.0)
        [HDR] _RimColor ("Accent/Rim HDR Tint", Color) = (2.2, 1.7, 0.65, 1.0)
        _ScrollSpeed ("UV Scroll (xy primary, zw secondary)", Vector) = (0, 0, 0, 0)
        _FresnelPower ("Fresnel Power", Range(0.5, 8.0)) = 2.6
        _FresnelStrength ("Fresnel Strength", Range(0, 4.0)) = 1.4
        _EmissionBoost ("Emission Boost", Range(0, 6.0)) = 1.6
        _SoftMask ("Edge Softness Mode (0=none, 1=ribbon, 2=radial, 3=shield)", Float) = 0
        _Opacity ("Opacity", Range(0, 2)) = 1.0
        _Dissolve ("Dissolve / Fade (0=full, 1=gone)", Range(0, 1)) = 0.0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 1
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

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST, _BaseColor, _RimColor, _ScrollSpeed;
                float _FresnelPower, _FresnelStrength, _EmissionBoost, _SoftMask;
                float _Opacity, _Dissolve;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalVS : TEXCOORD1;
                float3 positionVS : TEXCOORD2;
                float4 color : COLOR;
            };

            Varyings vert(float3 p : POSITION, float3 n : NORMAL, float2 uv : TEXCOORD0, float4 color : COLOR)
            {
                Varyings o;
                float3 positionRWS = TransformObjectToWorld(p);
                o.positionVS = TransformWorldToView(positionRWS);
                o.positionCS = TransformWorldToHClip(positionRWS);
                o.normalVS = TransformWorldToViewDir(TransformObjectToWorldNormal(n));
                o.color = color * _BaseColor;
                o.uv = uv;
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv * _MainTex_ST.xy + _MainTex_ST.zw;
                float mask = 1.0;
                float rim = 0.0;
                float grazing = 0.0;
                if (_SoftMask > 2.5)
                {
                    float3 N = normalize(i.normalVS);
                    float3 V = normalize(-i.positionVS);
                    float facing = dot(N, V);
                    grazing = saturate(1.0 - abs(facing));
                    rim = pow(grazing, _FresnelPower) * _FresnelStrength;
                    // WHY: Project the visible hemisphere onto the circular artwork without a longitude seam.
                    float2 disk = (N - V * facing).xy;
                    uv = float2(0.506, 0.498) + disk * float2(0.481, 0.450);
                    mask = step(0.0, facing);
                }
                else if (_SoftMask > 1.5)
                    mask = 1.0 - smoothstep(0.87, 1.0, length(i.uv * 2.0 - 1.0));
                else if (_SoftMask > 0.5)
                {
                    float2 edge = min(i.uv, 1.0 - i.uv);
                    float ends = smoothstep(0.0, 0.105, edge.x);
                    mask = smoothstep(0.0, 0.12, edge.y) * lerp(ends, 1.0, step(2.0, _MainTex_ST.x));
                }

                float4 flow = _ScrollSpeed * _TimeParameters.x;
                float4 texel = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + flow.xy);
                if (any(_ScrollSpeed.zw != 0.0))
                {
                    float4 veil = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + flow.zw + float2(0.47, 0.39));
                    texel = lerp(texel, veil, veil.a * 0.38);
                }

                float3 rgb = texel.rgb * i.color.rgb;
                float alpha = texel.a;
                if (_SoftMask > 0.5)
                {
                    float gold = smoothstep(0.0, 0.25, texel.r - texel.b);
                    float energy = Max3(texel.r, texel.g, texel.b);
                    float3 ink = lerp(i.color.rgb, _RimColor.rgb, gold * _RimColor.a);
                    rgb = ink * energy * lerp(1.0.xxx, texel.rgb, 0.28);
                    if (_SoftMask > 2.5)
                    {
                        float lattice = texel.a * smoothstep(0.08, 0.78, energy);
                        alpha = 0.015 + lattice * (0.035 + 0.62 * smoothstep(0.06, 0.58, grazing)) + rim * 0.52;
                        rgb += rim * lerp(i.color.rgb, _RimColor.rgb, smoothstep(0.80, 1.0, grazing));
                    }
                }
                rgb *= _EmissionBoost;
                // WHY: Compress bright peaks in proportion across RGB to retain hue under additive overlap.
                rgb /= 1.0 + 0.34 * Max3(rgb.r, rgb.g, rgb.b);
                return float4(rgb, saturate(alpha * mask * i.color.a * _Opacity * (1.0 - _Dissolve)));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
