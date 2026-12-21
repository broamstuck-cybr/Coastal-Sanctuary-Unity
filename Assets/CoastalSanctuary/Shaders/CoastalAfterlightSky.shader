Shader "CoastalSanctuary/AfterlightSky"
{
    Properties
    {
        _SunDir ("Sun Direction", Vector) = (0.729, 0.470, 1, 0)
        _MoonDir ("Moon Direction", Vector) = (-0.52, 0.34, 0.78, 0)
        _Day ("Day Factor", Range(0,1)) = 0.944
        _Night ("Night Factor", Range(0,1)) = 0
        _Dusk ("Dusk Factor", Range(0,1)) = 0.305
        _CloudCover ("Cloud Cover", Range(0,1.4)) = 0.48
        _Exposure ("Exposure", Range(0.2,2.5)) = 1.0
    }
    HLSLINCLUDE
        #pragma target 4.5
        #pragma require cubearray
        #pragma vertex vert
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
        #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
        #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Sky/SkyUtils.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _SunDir;
            float4 _MoonDir;
            float _Day;
            float _Night;
            float _Dusk;
            float _CloudCover;
            float _Exposure;
        CBUFFER_END

        float4 vert(uint id : SV_VertexID) : SV_POSITION
        {
            return GetFullScreenTriangleVertexPosition(id, UNITY_RAW_FAR_CLIP_VALUE);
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

        float4 skyRadiance(float4 pixel : SV_POSITION) : SV_Target
        {
            float3 d = -GetSkyViewDirWS(pixel.xy);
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
            float dawn = 1.0 - smoothstep(-0.33, 0.33, sun.x);
            float3 afterglow = lerp(float3(1.24, 0.52, 0.19), float3(1.02, 0.47, 0.46), dawn);

            float glow = pow(saturate(dot(SafeNormalize(float3(sun.xz, 0)).xy, d.xz)), 6.0);
            float forward = pow(max(dot(d, sun), 0.0), 11.0);
            float air = exp(-(5.6 + 4.5 * blue) * h);

            float3 horizon = lerp(float3(0.96, 0.40, 0.235), float3(1.17, 1.08, 0.91), day);
            horizon = lerp(horizon, afterglow, dusk * (0.21 + 0.52 * glow));
            horizon = lerp(horizon, float3(0.069, 0.108, 0.209), night);

            float3 zenith = lerp(float3(0.008, 0.032, 0.155), float3(0.047, 0.149, 0.292), day);
            zenith = lerp(zenith, float3(0.004, 0.009, 0.041), night);

            float3 col = lerp(zenith, horizon, air);
            col += (1.0 - night) * afterglow * glow * exp(-7.0 * h) * (0.4 + 0.48 * dusk);
            col += blue * float3(0.22, 0.065, 0.165) * exp(-Sq((h - 0.16) * 9.0));
            col += (1.0 - night) * float3(0.68, 0.416, 0.24) * forward * (0.059 + 0.65 * day);

            float envelope = smoothstep(0.025, 0.106, h) * (1.0 - smoothstep(0.55, 1.02, h));
            float rim = 0.0;
            if (envelope > 0.001)
            {
                // WHY: The cloud field was authored in the source world's negative-Z sky.
                float2 lightDir = SafeNormalize(float3(lerp(sun.xz, moon.xz, night), 0)).xy * float2(1, -1);
                float2 st = d.xz / (h + 0.056) * float2(1.04, -1.31) + float2(0.003, -0.002) * _Time.y;
                float humidity = (_CloudCover - 0.48) * 0.50;
                float2 curl = float2(SkyClouds(st * 1.32 + 0.75), SkyClouds(st * 1.6 + 2.67));
                st += 0.235 * curl;
                float n = SkyClouds(st) + 0.122 * SkyNoise(st * 2.3) + humidity + 0.042 * SkyClouds(st * 16.0);
                float sheet = smoothstep(0.57, 0.746, n);
                float veil = SkyClouds(st * float2(0.53, 1.26) + float2(0.23, -0.34) + _Time.y * 0.001);
                float cirrus = smoothstep(0.54, 0.76, veil + humidity);

                float nearLight = SkyClouds(st + lightDir * 0.077) + humidity;
                float farLight = SkyClouds(st + lightDir * 0.277) + humidity;
                float slope = clamp(5.6 * (n - nearLight - 0.073), -1.0, 1.0);
                float access = clamp(0.84 - 0.42 * sheet - 0.26 * smoothstep(0.43, 0.75, farLight), 0.19, 0.82);
                float scatter = smoothstep(0.20, 0.77, (1.0 + slope) * access);
                float opacity = sheet * envelope;
                float lining = exp(-abs(n - 0.639) * 22.0) * max(0.0, slope) * exp(-max(0.0, farLight - 0.5) * 9.0);

                float3 low = lerp(float3(0.027, 0.034, 0.108), float3(0.165, 0.255, 0.438), day);
                float3 high = lerp(float3(0.264, 0.132, 0.204), float3(0.97, 0.84, 0.792), day);
                high = lerp(high, float3(1.18, 0.94, 0.768), day * glow);
                high = lerp(high, afterglow * 0.76, dusk * glow);
                low = lerp(low, float3(0.009, 0.016, 0.052), night);
                high = lerp(high, float3(0.064, 0.109, 0.235), night);

                float3 puff = lerp(low, high, 0.085 + 0.57 * scatter + 0.26 * (1.0 - sheet));
                puff += lerp(float3(1.0, 0.534, 0.265), float3(0.324, 0.58, 1.0), night) * lining
                      * (0.07 + 0.56 * day + 1.72 * forward * (1.0 - night) + 0.39 * night * exp(-3.0 * moonAngle));

                col = lerp(col, high, 0.225 * cirrus * envelope);
                rim = opacity * 0.936;
                col = lerp(col, puff, rim);
                col += float3(0.55, 0.338, 0.16) * forward * (1.0 - sheet) * (0.16 + 0.27 * day) * (1.0 - night);
            }

            float starlight = (night + 0.28 * blue) * (1.0 - overcast);
            if (starlight > 0.001)
            {
                // WHY: Project the hemisphere continuously across the azimuth seam and zenith.
                float2 starUV = d.xz * (135.0 / (1.0 + h));
                float2 cell = floor(starUV);
                float seed = SkyHash(cell + 3.71);
                float2 offset = float2(SkyHash(cell), SkyHash(cell + 8.15)) - 0.5;
                float2 local = frac(starUV) - 0.5 - offset * 0.49;
                float twinkle = 1.0 + 0.16 * sin(_Time.y * (1.2 + offset.x) + seed * 370.0);
                float stars = smoothstep(0.967, 1.0, seed) * exp(-dot(local, local) * 91.0) * twinkle;
                float moonDisc = 1.0 - smoothstep(0.016, 0.019, moonAngle);
                float moonGlow = 3.4 * moonDisc + 0.44 * exp(-moonAngle * 14.0);
                float3 skyLights = float3(0.78, 0.88, 1.0) * (stars * 1.8 + moonGlow);
                col += skyLights * starlight * smoothstep(0.06, 0.25, h) * (1.0 - rim);
            }

            float midday = smoothstep(0.38, 0.74, sun.y);
            float3 discCol = lerp(float3(1.34, 0.584, 0.211), float3(1.21, 1.045, 0.962), midday);
            float discEnergy = 0.32 * exp(-sunAngle * 5.0)
                             + 1.26 * exp(-sunAngle * 19.0)
                             + 6.5 * (1.0 - smoothstep(0.018, 0.021, sunAngle));
            float sunVeil = exp(-sunAngle * 5.2) * (0.31 + day * 1.12);
            col += smoothstep(-0.045, 0.06, sun.y) * (1.0 - 0.82 * rim)
                * (discCol * discEnergy * 2.25 + float3(1.07, 0.84, 0.52) * sunVeil);
            col += float3(0.54, 0.44, 0.28) * air * day * (1.0 - 0.8 * rim);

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
                col += (headGlow * float3(0.95, 0.98, 1.0) + tail * tailTint * 1.35) * (1.0 - rim * 0.6) * (1.0 - day);
            }

            if (overcast > 0.0)
            {
                col = lerp(col, float3(0.32, 0.40, 0.54) * (0.28 + 0.55 * day), overcast * 0.65);
            }

            // Ground bounce reflection below horizon so water & reflections never see black
            float groundBlend = 1.0 - smoothstep(-0.08, 0.02, d.y);
            col = lerp(col, horizon * 0.48, groundBlend);

            // WHY: Keep the cubemap scene-linear. The screen pass applies HDRP exposure once.
            return float4(max(col * _Exposure, 0.0) * 1100.0, 1.0);
        }

        float4 skyScreen(float4 pixel : SV_POSITION) : SV_Target
        {
            return float4(skyRadiance(pixel).rgb * GetCurrentExposureMultiplier(), 1.0);
        }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Background" }
        Cull Off ZWrite Off
        Pass
        {
            Name "SkyCubemap"
            ZTest Always
            HLSLPROGRAM
            #pragma fragment skyRadiance
            ENDHLSL
        }
        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode"="ForwardOnly" }
            ZTest LEqual
            HLSLPROGRAM
            #pragma fragment skyScreen
            ENDHLSL
        }
    }
    FallBack Off
}
