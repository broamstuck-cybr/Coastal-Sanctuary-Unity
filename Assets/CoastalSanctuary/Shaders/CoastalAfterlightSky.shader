Shader "CoastalSanctuary/AfterlightSky"
{
    Properties
    {
        _SunDir ("Sun Direction", Vector) = (0.38, 0.21, 0.90, 0)
        _MoonDir ("Moon Direction", Vector) = (-0.52, 0.34, 0.78, 0)
        _Day ("Day Factor", Range(0,1)) = 0.78
        _Night ("Night Factor", Range(0,1)) = 0.08
        _Dusk ("Dusk Factor", Range(0,1)) = 0.65
        _CloudCover ("Cloud Cover", Range(0,1.4)) = 0.56
        _Exposure ("Exposure", Range(0.2,2.5)) = 1.0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _SunDir;
                float4 _MoonDir;
                float _Day;
                float _Night;
                float _Dusk;
                float _CloudCover;
                float _Exposure;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float SkyHash(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float SkyNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(SkyHash(i), SkyHash(i + float2(1, 0)), f.x),
                    lerp(SkyHash(i + float2(0, 1)), SkyHash(i + 1.0), f.x),
                    f.y);
            }

            float SkyClouds(float2 p)
            {
                return SkyNoise(p) * 0.50
                     + SkyNoise(p * 2.34) * 0.26
                     + SkyNoise(p * 5.24) * 0.14
                     + SkyNoise(p * 11.1) * 0.065
                     + SkyNoise(p * 21.0) * 0.035;
            }

            // Ported from tidelights/Project/src/hub/optics/skylight.glsl
            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 sun = normalize(_SunDir.xyz);
                float3 moon = normalize(_MoonDir.xyz);
                float h = max(0.001, d.y + 0.017);
                float sunAngle = length(d - sun);
                float moonAngle = length(d - moon);
                float day = saturate(_Day);
                float night = saturate(_Night);
                float dusk = saturate(_Dusk);
                float overcast = smoothstep(0.53, 1.26, _CloudCover);
                float blue = (1.0 - day) * (1.0 - night);

                float2 sunXZ = length(sun.xz) > 0.001 ? normalize(sun.xz) : float2(0.0, 1.0);
                float2 dXZ = length(d.xz) > 0.001 ? normalize(d.xz) : float2(0.0, 1.0);
                float glow = pow(max(0.0, dot(sunXZ, dXZ)), 6.0);
                float forward = pow(max(dot(d, sun), 0.0), 11.0);
                float air = exp(-(5.6 + 4.5 * blue) * h);

                float3 horizon = lerp(float3(0.96, 0.44, 0.27), float3(1.12, 1.02, 0.88), day);
                horizon = lerp(horizon, float3(0.94, 0.62, 0.48), dusk * 0.42 * (1.0 - night));
                horizon = lerp(horizon, float3(0.069, 0.108, 0.209), night);

                float3 zenith = lerp(float3(0.012, 0.042, 0.165), float3(0.085, 0.205, 0.365), day);
                zenith = lerp(zenith, float3(0.006, 0.012, 0.048), night);

                float3 col = lerp(zenith, horizon, air);
                col += (1.0 - night) * float3(0.88, 0.45, 0.18) * glow * exp(-6.2 * h);
                col += blue * float3(0.28, 0.075, 0.10) * exp(-pow(abs(h - 0.11) * 11.0, 2.0));
                col += (1.0 - night) * float3(0.72, 0.48, 0.28) * forward * (0.14 + 0.68 * day);

                // Volumetric layered twilight clouds with warm backlit silver-lining
                float envelope = smoothstep(0.015, 0.095, h) * (1.0 - smoothstep(0.58, 1.02, h));
                float rim = 0.0;
                if (envelope > 0.001)
                {
                    float2 lightDir = normalize(lerp(sunXZ, normalize(moon.xz + 0.0001), night));
                    float2 st = d.xz / (h + 0.056) * float2(1.04, 1.31) + float2(0.003, -0.002) * _Time.y;
                    float humidity = (_CloudCover - 0.48) * 0.48;
                    float2 curl = float2(SkyClouds(st * 1.32 + 0.75), SkyClouds(st * 1.6 + 2.67));
                    st += 0.235 * curl;
                    float n = SkyClouds(st) + 0.122 * SkyNoise(st * 2.3) + humidity + 0.042 * SkyClouds(st * 16.0);
                    float sheet = smoothstep(0.52, 0.74, n);
                    float veil = SkyClouds(st * float2(0.53, 1.26) + float2(0.23, -0.34) + _Time.y * 0.001);
                    float cirrus = smoothstep(0.49, 0.74, veil + humidity);

                    float nearLight = SkyClouds(st + lightDir * 0.077) + humidity;
                    float farLight = SkyClouds(st + lightDir * 0.277) + humidity;
                    float slope = clamp(5.6 * (n - nearLight - 0.073), -1.0, 1.0);
                    float access = clamp(0.84 - 0.42 * sheet - 0.26 * smoothstep(0.43, 0.75, farLight), 0.19, 0.82);
                    float scatter = saturate(0.5 + 0.36 * slope) * access;
                    float opacity = sheet * envelope;
                    float lining = exp(-abs(n - 0.63) * 20.0) * max(0.0, slope) * exp(-max(0.0, farLight - 0.5) * 9.0);

                    float3 low = lerp(float3(0.045, 0.058, 0.135), float3(0.22, 0.29, 0.44), day);
                    float3 high = lerp(float3(0.32, 0.17, 0.24), float3(1.02, 0.90, 0.82), day);
                    high = lerp(high, float3(1.18, 0.95, 0.76), day * glow);
                    high = lerp(high, float3(0.86, 0.42, 0.25), dusk * glow);
                    low = lerp(low, float3(0.012, 0.020, 0.058), night);
                    high = lerp(high, float3(0.072, 0.118, 0.245), night);

                    float3 puff = lerp(low, high, 0.16 + 0.58 * scatter + 0.26 * (1.0 - sheet));
                    puff += lerp(float3(1.0, 0.58, 0.30), float3(0.34, 0.58, 1.0), night) * lining
                          * (0.12 + 0.62 * day + 1.55 * forward * (1.0 - night));

                    col = lerp(col, high, 0.26 * cirrus * envelope);
                    rim = opacity * 0.91;
                    col = lerp(col, puff, rim);
                    col += float3(0.58, 0.38, 0.19) * forward * (1.0 - sheet) * (0.18 + 0.30 * day) * (1.0 - night);
                }

                // Delicate twilight stars
                float2 skyUV = float2(atan2(d.z, d.x), asin(clamp(d.y, -1.0, 1.0)));
                float2 stCell = floor(skyUV * 92.0);
                float seed = SkyHash(stCell + 3.71);
                float2 local = frac(skyUV * 92.0) - 0.5;
                float starL = smoothstep(0.968, 1.0, seed) * exp(-dot(local, local) * 85.0) * 1.4;
                col += float3(0.78, 0.88, 1.0) * starL * (1.0 - day * 0.78) * smoothstep(0.14, 0.38, h) * (1.0 - rim);

                // Blazing golden sun disc & soft atmospheric sun veil (matches final_hub.png / s1_02)
                float3 discCol = lerp(float3(1.34, 0.64, 0.26), float3(1.18, 1.02, 0.90), day);
                float discEnergy = 0.28 * exp(-sunAngle * 5.0)
                                 + 1.05 * exp(-sunAngle * 18.0)
                                 + 4.2 * (1.0 - smoothstep(0.017, 0.022, sunAngle));
                float g = 0.72;
                float phase = (1.0 - g * g) * pow(max(1.0 + g * g - 2.0 * g * dot(d, sun), 0.04), -1.5);
                float sunVeil = exp(-sunAngle * 3.1) * (0.22 + day * 0.64)
                    + phase * (0.032 + 0.065 * dusk) * exp(-1.6 * h) * (1.0 - 0.8 * overcast);
                col += (1.0 - night) * (1.0 - 0.76 * rim) * (discCol * discEnergy * 1.65 + float3(1.06, 0.84, 0.56) * sunVeil);

                // Delicate twilight comet arcing above the Rift Gate (matches s1_02_rift_gate.png)
                float3 cometHead = normalize(float3(-0.18, 0.44, 0.88));
                float2 cDelta = (d.xy - cometHead.xy);
                if (d.z > 0.35)
                {
                    float2 tailDir = normalize(float2(0.86, 0.51));
                    float proj = dot(cDelta, tailDir);
                    float perp = abs(dot(cDelta, float2(-tailDir.y, tailDir.x)));
                    float headGlow = exp(-length(cDelta) * 185.0) * 2.6;
                    float tail = smoothstep(0.0, 0.02, proj) * exp(-proj * 4.5) * exp(-perp * (220.0 + proj * 90.0));
                    float3 tailTint = lerp(float3(0.45, 0.88, 1.0), float3(0.82, 0.62, 1.0), saturate(proj * 3.0));
                    col += (headGlow * float3(0.95, 0.98, 1.0) + tail * tailTint * 1.35) * (1.0 - rim * 0.6);
                }

                if (overcast > 0.0)
                {
                    col = lerp(col, float3(0.32, 0.40, 0.54) * (0.28 + 0.55 * day), overcast * 0.65);
                }

                // Ground bounce reflection below horizon so water & reflections never see black
                float groundBlend = 1.0 - smoothstep(-0.08, 0.02, d.y);
                col = lerp(col, horizon * 0.48, groundBlend);

                return half4(max(col * _Exposure, 0.0), 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
