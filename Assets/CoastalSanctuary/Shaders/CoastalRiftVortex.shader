Shader "CoastalSanctuary/RiftVortex"
{
    Properties
    {
        _PortalTex ("2K Flow Portal Texture", 2D) = "black" {}
        _Intensity ("Intensity", Range(0.2, 3.0)) = 1.38
        _Speed ("Swirl Speed", Range(0.05, 1.5)) = 0.22
        _RimTint ("Rim Tint", Color) = (0.98, 0.80, 0.46, 1.0)
        _CoreTint ("Core Tint", Color) = (0.18, 0.78, 1.0, 1.0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="HDRenderPipeline" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode"="ForwardOnly" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma require cubearray
            #pragma vertex vert
            #pragma fragment frag
            #include "CoastalHDRP.hlsl"

            TEXTURE2D(_PortalTex);
            SAMPLER(sampler_PortalTex);

            CBUFFER_START(UnityPerMaterial)
                float _Intensity;
                float _Speed;
                float4 _RimTint;
                float4 _CoreTint;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float2 p = v.uv * 2.0 - 1.0;
                float r = saturate(length(p));
                float hollow = 1.0 - smoothstep(0.0, 1.0, r);
                float3 pos = v.positionOS.xyz;
                pos.z -= hollow * (1.05 + 0.04 * sin(9.0 * r - _Time.y * 1.1));
                o.positionWS = CoastalObjectToWorld(pos);
                o.positionCS = CoastalWorldToHClip(o.positionWS);
                o.uv = v.uv;
                return o;
            }

            float2 RotateUV(float2 p, float angle)
            {
                float c = cos(angle), s = sin(angle);
                return float2(p.x * c - p.y * s, p.x * s + p.y * c);
            }

            float Hash21(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                if (r > 1.01) discard;

                float tm = _Time.y * _Speed;

                // Subtle radial swirl warp for deep celestial parallax
                float swirlOuter = tm * 0.35 + (1.0 - saturate(r)) * 0.38;
                float swirlInner = -tm * 0.52 + (1.0 - saturate(r)) * 0.85;

                float2 pOuter = RotateUV(p * 0.96, swirlOuter);
                float2 pInner = RotateUV(p * 1.12, swirlInner);

                float ripple = 0.012 * sin(14.0 * r - tm * 4.5);
                float2 uvOuter = pOuter * (0.5 + ripple) + 0.5;
                float2 uvInner = pInner * (0.5 - ripple * 0.7) + 0.5;

                float3 texOuter = SAMPLE_TEXTURE2D(_PortalTex, sampler_PortalTex, uvOuter).rgb;
                float3 texInner = SAMPLE_TEXTURE2D(_PortalTex, sampler_PortalTex, uvInner).rgb;

                // Deep cosmic velvet base so the center always feels infinite
                float3 abyss = lerp(float3(0.015, 0.025, 0.085), float3(0.04, 0.14, 0.28), saturate(r * 0.9));

                // Blend counter-rotating 2K Google Flow portal layers cleanly (zero blocky pixel noise!)
                float3 c = abyss + texOuter * 1.25 + texInner * 0.58 * (1.0 - smoothstep(0.55, 0.98, r));

                // Subtle smooth radial starlight glint streaks
                float glint = pow(saturate(0.5 + 0.5 * sin(atan2(pInner.y, pInner.x) * 12.0 + tm * 2.1)), 18.0)
                            * exp(-abs(r - 0.62) * 14.0);
                c += lerp(_CoreTint.rgb, _RimTint.rgb, 0.5) * glint * 0.42;

                // Subtle breathing luminous sapphire-gold Fresnel ring right inside the stone bezel
                float pulse = 0.92 + 0.08 * sin(tm * 3.8);
                float rimGold = exp(-abs(r - 0.955) * 62.0);
                float rimAqua = exp(-abs(r - 0.905) * 26.0);
                float coreBloom = exp(-r * 7.2);

                c += _RimTint.rgb * rimGold * 1.15 * pulse;
                c += _CoreTint.rgb * rimAqua * 0.58 * pulse;
                c += float3(0.45, 0.88, 1.35) * coreBloom * 0.42;

                float alpha = 1.0 - smoothstep(0.95, 1.0, r);
                return half4(CoastalFog(c * _Intensity, i.positionCS, i.positionWS), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
