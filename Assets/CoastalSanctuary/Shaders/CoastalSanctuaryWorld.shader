Shader "CoastalSanctuary/SanctuaryWorldLit"
{
    Properties
    {
        _MatKind ("Material Kind", Float) = 0
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _DirectAtlas ("Direct GI Atlas", 2D) = "gray" {}
        _IndirectAtlas ("Indirect GI Atlas", 2D) = "black" {}
        _CoastAlbedo ("Coast Cliff Albedo 2K", 2D) = "gray" {}
        _CoastNormal ("Coast Cliff Normal 2K", 2D) = "bump" {}
        [NoScaleOffset] _ScanAlbedo ("Surface Albedo", 2D) = "gray" {}
        [NoScaleOffset] _ScanNormal ("Surface Normal", 2D) = "bump" {}
        [NoScaleOffset] _ScanMask ("Surface Mask", 2D) = "white" {}
        [NoScaleOffset] _BarkAlbedo ("Bark Albedo", 2D) = "gray" {}
        [NoScaleOffset] _BarkNormal ("Bark Normal", 2D) = "bump" {}
        [NoScaleOffset] _BarkMask ("Bark Mask", 2D) = "white" {}
        [NoScaleOffset] _MossAlbedo ("Moss Albedo", 2D) = "gray" {}
        [NoScaleOffset] _MossNormal ("Moss Normal", 2D) = "bump" {}
        [NoScaleOffset] _MossMask ("Moss Mask", 2D) = "white" {}
        _DetailStone ("Stone Detail Map", 2D) = "gray" {}
        _DetailWood ("Wood Detail Map", 2D) = "gray" {}
        _DetailAlloy ("Alloy Detail Map", 2D) = "gray" {}
        _DetailSalt ("Salt Crust Map", 2D) = "gray" {}
        _LeafAtlas ("Leaf Spray Atlas", 2D) = "white" {}
        _HasGI ("Has Baked GI Atlas", Float) = 1
        _HasPBR ("Has Real PBR Maps", Float) = 1
        _ZFlip ("GLB Z Flip Sign", Float) = -1
        _Wetness ("Wetness", Range(0,1)) = 0.65
        _LampPower ("Lamp Power", Range(0,4)) = 1.65
        _BounceGain ("Bounce Gain", Range(0,4)) = 1.55
        _WindStrength ("Wind Strength", Range(0,2)) = 0.45
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "HDRenderPipeline"
            "Queue" = "Geometry"
        }

        LOD 400

        HLSLINCLUDE

        #include "CoastalHDRP.hlsl"

        TEXTURE2D(_ScanAlbedo);
        TEXTURE2D(_ScanNormal);
        TEXTURE2D(_ScanMask);
        TEXTURE2D(_BarkAlbedo);
        TEXTURE2D(_BarkNormal);
        TEXTURE2D(_BarkMask);
        TEXTURE2D(_MossAlbedo);
        TEXTURE2D(_MossNormal);
        TEXTURE2D(_MossMask);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _DirectAtlas_TexelSize;
            float _MatKind;
            float _HasGI;
            float _HasPBR;
            float _ZFlip;
            float _Wetness;
            float _LampPower;
            float _BounceGain;
            float _WindStrength;
            float _Cull;
        CBUFFER_END

        TEXTURE2D(_SanctuaryReflectionTex);
        SAMPLER(sampler_SanctuaryReflectionTex);
        float _SanctuaryReflectionAvailable;
        float _SanctuaryWetness;
        float _SanctuaryNight;
        float _SanctuaryRain;
        float _SanctuaryLampPower;
        float _SanctuarySolarBounce;
        float4x4 _SanctuaryReflectionVP;

        TEXTURE2D(_DirectAtlas);

        TEXTURE2D(_IndirectAtlas);

        TEXTURE2D(_CoastAlbedo);
        SAMPLER(sampler_CoastAlbedo);

        TEXTURE2D(_CoastNormal);
        SAMPLER(sampler_CoastNormal);

        TEXTURE2D(_DetailStone);
        SAMPLER(sampler_DetailStone);

        TEXTURE2D(_DetailWood);
        SAMPLER(sampler_DetailWood);

        TEXTURE2D(_DetailAlloy);
        SAMPLER(sampler_DetailAlloy);

        TEXTURE2D(_DetailSalt);
        SAMPLER(sampler_DetailSalt);

        TEXTURE2D(_LeafAtlas);
        SAMPLER(sampler_LeafAtlas);

        static const float3 CS_INDIGO = float3(0.01096, 0.02217, 0.05951);
        static const float3 CS_AMBER = float3(1.0, 0.39, 0.105);
        static const float2x2 CS_MINERAL_ROTATION = float2x2(
             0.951, 0.309,
            -0.309, 0.951
        );

        static const float2x2 CS_DETAIL_ROTATION = float2x2(
             0.798636, 0.601815,
            -0.601815, 0.798636
        );

        float CS_Pow5(float x)
        {
            float x2 = x * x;
            return x2 * x2 * x;
        }

        float CS_Hash21(float2 p)
        {
            float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
            p3 += dot(p3, p3.yzx + 33.33);
            return frac((p3.x + p3.y) * p3.z);
        }

        float CS_Hash31(float3 p)
        {
            p = frac(p * float3(0.1031, 0.1030, 0.0973));
            p += dot(p, p.yzx + 33.33);
            return frac((p.x + p.y) * p.z);
        }

        float CS_Noise(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            float2 u = f * f * (3.0 - 2.0 * f);

            float a = CS_Hash21(i);
            float b = CS_Hash21(i + float2(1.0, 0.0));
            float c = CS_Hash21(i + float2(0.0, 1.0));
            float d = CS_Hash21(i + float2(1.0, 1.0));

            return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
        }

        float CS_FBM(float2 p)
        {
            float value = 0.571429 * CS_Noise(p);
            p = mul(CS_DETAIL_ROTATION, p) * 2.031 + float2(17.7, 9.2);
            value += 0.285714 * CS_Noise(p);
            p = mul(CS_DETAIL_ROTATION, p) * 2.017 + float2(5.1, 23.4);
            value += 0.142857 * CS_Noise(p);
            return value;
        }

        // WHY: transport.ts expands the lamp and bounce channels before bilinear filtering.
        void CS_ReadField(float2 uv, out float4 incident, out float4 energy)
        {
            float2 size = _DirectAtlas_TexelSize.zw;
            float2 pixel = clamp(uv * size - 0.5, 0.0, size - 1.0);
            float2 f = frac(pixel);
            incident = energy = 0.0;
            [unroll]
            for (int k = 0; k < 4; k++)
            {
                int2 corner = int2(k & 1, k >> 1);
                int2 at = min(int2(pixel) + corner, int2(size) - 1);
                float2 w = lerp(1.0 - f, f, float2(corner));
                float4 d = LOAD_TEXTURE2D(_DirectAtlas, at);
                float4 b = LOAD_TEXTURE2D(_IndirectAtlas, at);
                d.g = d.g * d.g / max(1.0 - d.g * d.g, 0.001);
                incident += d * (w.x * w.y);
                energy += (b * b / max(1.0 - b * b, 0.001)) * (w.x * w.y);
            }
        }

        float2 CS_CafeLocal(float3 wp)
        {
            float2 p = float2(wp.x, wp.z * _ZFlip) - float2(21.9, 0.7);
            return mul(float2x2(0.29628, 0.95510, -0.95510, 0.29628), p);
        }

        float CS_CafeCover(float3 wp)
        {
            float2 m = float2(5.87, 3.85) - abs(CS_CafeLocal(wp) + float2(1.92, 0));
            return smoothstep(-0.42, 0.65, min(m.x, m.y)) * (1.0 - smoothstep(6.35, 7.1, wp.y))
                 * smoothstep(-0.38, 0.03, wp.y);
        }

        float3 CS_ProjectionSign()
        {
            return float3(1.0, 1.0, _ZFlip < 0.0 ? -1.0 : 1.0);
        }

        float3 CS_AnimatePosition(float3 positionOS)
        {
            float3 positionWS = CoastalObjectToWorld(positionOS);

            UNITY_BRANCH
            if (abs(_MatKind - 5.0) < 0.5)
            {
                float3 pivotWS = CoastalObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 relativeWS = positionWS - pivotWS;

                float anchor = smoothstep(
                    0.015,
                    0.85,
                    max(relativeWS.y, 0.0) + length(relativeWS.xz) * 0.32
                );

                float time = _Time.y;
                float phase = dot(positionWS.xz, float2(0.73, 0.47));
                float gust = sin(time * 1.13 + phase);
                float flutter = sin(time * 2.87 + phase * 2.31 + positionWS.y * 1.9);

                float amplitude = anchor * _WindStrength;
                float sway = (gust * 0.073 + flutter * 0.019) * amplitude;

                positionWS.xz += float2(0.894427, 0.447214) * sway;
                positionWS.y += sin(time * 2.03 + phase * 1.43) * 0.009 * amplitude;
            }

            return positionWS;
        }

        void CS_ApplyCull(bool frontFace)
        {
            UNITY_BRANCH
            if (abs(_MatKind - 5.0) >= 0.5)
            {
                float face = frontFace ? 1.0 : -1.0;
                float mode = _Cull > 1.5 ? 1.0 : (_Cull > 0.5 ? -1.0 : 0.0);
                clip(face * mode + 0.001);
            }
        }

        struct CS_Projection
        {
            float2 uv;
            float2 dx;
            float2 dy;
            float3 tangent;
            float3 bitangent;
        };

        CS_Projection CS_DominantProjection(
            float3 wp,
            float3 normalWS,
            float3 dpdx,
            float3 dpdy
        )
        {
            CS_Projection result;

            float3 flip = CS_ProjectionSign();
            float3 p = wp * flip;
            float3 n = normalWS * flip;
            float3 an = abs(n);
            float3 px = dpdx * flip;
            float3 py = dpdy * flip;

            UNITY_BRANCH
            if (an.x >= an.y && an.x >= an.z)
            {
                float s = n.x < 0.0 ? 1.0 : -1.0;
                result.uv = p.zy * float2(s, 1.0);
                result.dx = px.zy * float2(s, 1.0);
                result.dy = py.zy * float2(s, 1.0);
                result.tangent = float3(0.0, 0.0, s) * flip;
                result.bitangent = float3(0.0, 1.0, 0.0);
            }
            else if (an.y >= an.z)
            {
                float s = n.y < 0.0 ? 1.0 : -1.0;
                result.uv = p.xz * float2(s, 1.0);
                result.dx = px.xz * float2(s, 1.0);
                result.dy = py.xz * float2(s, 1.0);
                result.tangent = float3(s, 0.0, 0.0);
                result.bitangent = float3(0.0, 0.0, 1.0) * flip;
            }
            else
            {
                float s = n.z < 0.0 ? -1.0 : 1.0;
                result.uv = p.xy * float2(s, 1.0);
                result.dx = px.xy * float2(s, 1.0);
                result.dy = py.xy * float2(s, 1.0);
                result.tangent = float3(s, 0.0, 0.0);
                result.bitangent = float3(0.0, 1.0, 0.0);
            }

            return result;
        }

        float3 CS_PerturbNormal(
            float3 n,
            float3 tangent,
            float3 bitangent,
            float2 slope
        )
        {
            float3 gradient = tangent * slope.x + bitangent * slope.y;
            gradient -= n * dot(n, gradient);
            return SafeNormalize(n + gradient);
        }

        float3 CS_Tangent(float3 n, float3 preferred)
        {
            float3 t = preferred - n * dot(n, preferred);

            float3 fallback = abs(n.y) < 0.95
                ? cross(float3(0.0, 1.0, 0.0), n)
                : cross(float3(1.0, 0.0, 0.0), n);

            return SafeNormalize(dot(t, t) > 0.0001 ? t : fallback);
        }

        struct CS_Surface
        {
            float3 albedo;
            float3 normalWS;
            float3 tangentWS;
            float3 f0;
            float3 emission;
            float3 transmission;
            float roughness;
            float metallic;
            float occlusion;
            float anisotropy;
            float coat;
            float coatRoughness;
            float puddle;
            float filmCoverage;
            float mortar;
            float foliage;
            float glass;
        };

        CS_Surface CS_DefaultSurface(float3 normalWS)
        {
            CS_Surface surface = (CS_Surface)0;

            surface.albedo = max(_BaseColor.rgb, 0.0);
            surface.normalWS = normalWS;
            surface.tangentWS = CS_Tangent(normalWS, float3(1.0, 0.0, 0.0));
            surface.f0 = float3(0.04, 0.04, 0.04);
            surface.roughness = 0.68;
            surface.occlusion = 1.0;
            surface.coatRoughness = 0.24;

            return surface;
        }


        void CS_ApplyScan(inout CS_Surface surface, CS_Projection projection, int kind)
        {
            float scale = kind == 2 ? 0.65 : (kind == 6 ? 0.50 : 0.42);
            float2 uv = projection.uv * scale;
            float2 dx = projection.dx * scale;
            float2 dy = projection.dy * scale;
            float3 grain = SAMPLE_TEXTURE2D_GRAD(_ScanAlbedo, s_trilinear_repeat_sampler, uv, dx, dy).rgb;
            float3 normalTS = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(_ScanNormal, s_trilinear_repeat_sampler, uv, dx, dy));
            float4 mask = SAMPLE_TEXTURE2D_GRAD(_ScanMask, s_trilinear_repeat_sampler, uv, dx, dy);

            float exposure = kind == 6 ? 4.8 : (kind == 2 ? 3.4 : 4.2);
            if (kind == 6 || kind == 0)
            {
                // Preserve real Poly Haven stone relief without letting terracotta-brown albedo muddy cool slate paving
                float gLum = dot(grain, float3(0.299, 0.587, 0.114));
                grain = lerp(gLum.xxx, grain, 0.18) * float3(0.95, 0.99, 1.07);
            }
            UNITY_BRANCH
            if (kind == 2)
            {
                float bark = (1.0 - smoothstep(0.1, 0.6, abs(surface.normalWS.y))) * 0.65;
                grain = lerp(grain, 2.1 * SAMPLE_TEXTURE2D_GRAD(_BarkAlbedo, s_trilinear_repeat_sampler, uv, dx, dy).rgb, bark);
                normalTS = lerp(normalTS, UnpackNormal(SAMPLE_TEXTURE2D_GRAD(_BarkNormal, s_trilinear_repeat_sampler, uv, dx, dy)), bark);
                mask = lerp(mask, SAMPLE_TEXTURE2D_GRAD(_BarkMask, s_trilinear_repeat_sampler, uv, dx, dy), bark);
                surface.coat *= 1.0 - bark;
            }

            float rock = 1.0 - max(surface.puddle, 0.88 * surface.filmCoverage);
            float grainWeight = rock * (1.0 - surface.mortar * 0.75);
            float3 tint = clamp(grain * exposure, 0.22, 1.85);
            surface.albedo *= lerp(float3(1,1,1), tint, grainWeight * 0.79);
            surface.normalWS = CS_PerturbNormal(surface.normalWS, projection.tangent, projection.bitangent,
                normalTS.xy * grainWeight * (kind == 6 ? 1.05 : 0.68));
            surface.occlusion *= lerp(1.0, mask.g, 0.58 * grainWeight);
            float scanWeight = grainWeight * (kind == 2 ? 0.22 : 0.36);
            surface.roughness = lerp(surface.roughness, 1.0 - mask.a, scanWeight);
        }

        struct CS_CliffSample
        {
            float3 albedo;
            float2 slope;
            float2 aoRoughness;
        };

        CS_CliffSample CS_SampleCliffPlane(
            float2 uv,
            float2 dx,
            float2 dy
        )
        {
            CS_CliffSample result;

            float2 mineralUV = mul(CS_MINERAL_ROTATION, uv) * 0.365;
            float2 mineralDX = mul(CS_MINERAL_ROTATION, dx) * 0.365;
            float2 mineralDY = mul(CS_MINERAL_ROTATION, dy) * 0.365;

            float2 microUV = mul(CS_DETAIL_ROTATION, mineralUV) * 3.73
                + float2(0.371, 0.619);

            float2 microDX = mul(CS_DETAIL_ROTATION, mineralDX) * 3.73;
            float2 microDY = mul(CS_DETAIL_ROTATION, mineralDY) * 3.73;

            float3 rock = SAMPLE_TEXTURE2D_GRAD(
                _ScanAlbedo, s_trilinear_repeat_sampler,
                mineralUV, mineralDX, mineralDY
            ).rgb;

            float3 microRock = SAMPLE_TEXTURE2D_GRAD(
                _CoastAlbedo, sampler_CoastAlbedo,
                microUV, microDX, microDY
            ).rgb;

            float3 rockNormal = UnpackNormalScale(
                SAMPLE_TEXTURE2D_GRAD(
                    _ScanNormal, s_trilinear_repeat_sampler,
                    mineralUV, mineralDX, mineralDY
                ),
                1.0
            );

            float3 microNormal = UnpackNormalScale(
                SAMPLE_TEXTURE2D_GRAD(
                    _CoastNormal, sampler_CoastNormal,
                    microUV, microDX, microDY
                ),
                1.0
            );

            float2 baseSlope = rockNormal.xy / max(rockNormal.z, 0.35);
            float2 microSlope = microNormal.xy / max(microNormal.z, 0.35);

            microSlope = mul(transpose(CS_DETAIL_ROTATION), microSlope);

            result.slope = mul(
                transpose(CS_MINERAL_ROTATION),
                baseSlope * 0.82 + microSlope * 0.24
            );


            float4 mask = SAMPLE_TEXTURE2D_GRAD(_ScanMask, s_trilinear_repeat_sampler,
                mineralUV, mineralDX, mineralDY);
            result.aoRoughness = float2(mask.g, 1.0 - mask.a);
            result.albedo = rock * lerp(
                float3(0.81, 0.81, 0.81),
                float3(1.24, 1.24, 1.24),
                saturate(microRock * 1.55)
            );

            return result;
        }

        void CS_ApplyCliff(
            inout CS_Surface surface,
            float3 wp,
            float3 dpdx,
            float3 dpdy,
            float detailFade,
            float viewDistance
        )
        {
            float3 flip = CS_ProjectionSign();
            float3 p = wp * flip;
            float3 n = surface.normalWS * flip;
            float3 px = dpdx * flip;
            float3 py = dpdy * flip;

            float3 w = pow(abs(n), 4.0);
            w /= max(w.x + w.y + w.z, 0.0001);

            float sx = n.x < 0.0 ? 1.0 : -1.0;
            float sy = n.y < 0.0 ? 1.0 : -1.0;
            float sz = n.z < 0.0 ? -1.0 : 1.0;

            float3 rockColor = float3(0.36, 0.325, 0.275);
            float3 gradient = 0.0;


            float2 aoRoughness = float2(1, 0.84);
            UNITY_BRANCH
            if (_HasPBR > 0.5)
            {
                CS_CliffSample planeX = CS_SampleCliffPlane(
                    p.zy * float2(sx, 1.0),
                    px.zy * float2(sx, 1.0),
                    py.zy * float2(sx, 1.0)
                );

                CS_CliffSample planeY = CS_SampleCliffPlane(
                    p.xz * float2(sy, 1.0),
                    px.xz * float2(sy, 1.0),
                    py.xz * float2(sy, 1.0)
                );

                CS_CliffSample planeZ = CS_SampleCliffPlane(
                    p.xy * float2(sz, 1.0),
                    px.xy * float2(sz, 1.0),
                    py.xy * float2(sz, 1.0)
                );


                aoRoughness = planeX.aoRoughness * w.x + planeY.aoRoughness * w.y + planeZ.aoRoughness * w.z;
                rockColor =
                    planeX.albedo * w.x +
                    planeY.albedo * w.y +
                    planeZ.albedo * w.z;

                float3 gx = float3(0.0, planeX.slope.y, planeX.slope.x * sx);
                float3 gy = float3(planeY.slope.x * sy, 0.0, planeY.slope.y);
                float3 gz = float3(planeZ.slope.x * sz, planeZ.slope.y, 0.0);

                gradient = gx * w.x + gy * w.y + gz * w.z;
                gradient -= n * dot(n, gradient);
            }

            float2 macroUV = p.xz * 0.19 + p.y * float2(0.061, -0.083);
            float mineral = CS_FBM(macroUV);
            float strata = CS_Noise(
                float2(p.x * 0.31 + p.z * 0.23, p.y * 2.17 + mineral * 1.9)
            );

            float upward = smoothstep(0.34, 0.87, n.y);
            float mossNoise = CS_FBM(p.xz * 0.71 + mineral * 2.7);
            float moss = upward * smoothstep(0.34, 0.72, mossNoise);
            moss *= smoothstep(0.35, 2.35, wp.y);

            float tideHeight = -1.10 + (mineral - 0.5) * 0.31;
            float tide = 1.0 - smoothstep(
                tideHeight - 1.12,
                tideHeight,
                wp.y
            );

            float waterline = 1.0 - smoothstep(
                0.025,
                0.22,
                abs(wp.y - tideHeight + 0.44)
            );

            float damp = saturate(tide * (0.57 + 0.43 * _Wetness));
            float3 mineralTint = lerp(
                float3(0.76, 0.79, 0.83),
                float3(1.17, 1.075, 0.91),
                mineral
            );

            rockColor *= mineralTint * lerp(0.87, 1.11, strata);


            float2 mossUV = p.xz * 0.6;
            float2 mossDX = px.xz * 0.6;
            float2 mossDY = py.xz * 0.6;
            float3 mossColor = SAMPLE_TEXTURE2D_GRAD(_MossAlbedo, s_trilinear_repeat_sampler, mossUV, mossDX, mossDY).rgb;
            float3 mossNormal = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(_MossNormal, s_trilinear_repeat_sampler, mossUV, mossDX, mossDY));
            float4 mossMask = SAMPLE_TEXTURE2D_GRAD(_MossMask, s_trilinear_repeat_sampler, mossUV, mossDX, mossDY);
            gradient = lerp(gradient, float3(mossNormal.x, 0, mossNormal.y), moss);
            aoRoughness = lerp(aoRoughness, float2(mossMask.g, 1.0 - mossMask.a), moss);
            rockColor = lerp(rockColor, mossColor, moss * 0.81);
            rockColor *= lerp(
                float3(1.0, 1.0, 1.0),
                float3(0.455, 0.535, 0.565),
                damp
            );

            rockColor += float3(0.105, 0.099, 0.079)
                * waterline * smoothstep(0.46, 0.79, strata);

            float atmospheric = smoothstep(38.0, 145.0, viewDistance);
            float luminance = dot(rockColor, float3(0.2126, 0.7152, 0.0722));

            rockColor = lerp(
                rockColor,
                luminance * float3(0.68, 0.81, 1.12),
                atmospheric * 0.43
            );

            // WHY: The exported sea stacks already carry dark stone colours, not a white texture multiplier.
            float3 mineralBase = lerp(float3(0.24, 0.26, 0.31), surface.albedo * 1.45, 0.48);
            surface.albedo = lerp(mineralBase, rockColor * 1.38, 0.68)
                * (0.90 + 0.24 * strata + 0.14 * mineral);
            // Soft twilight cool ambient bounce across mountain slopes for crisp aerial depth separation
            float ridgeLift = smoothstep(0.15, 0.85, n.y) * atmospheric * 0.16;
            surface.albedo += float3(0.18, 0.23, 0.34) * ridgeLift;
            surface.normalWS = SafeNormalize(
                n + gradient * lerp(0.17, 1.0, detailFade)
            ) * flip;


            surface.roughness = lerp(aoRoughness.y, 0.58, damp);
            surface.occlusion = lerp(0.77, 1.0, mineral) * aoRoughness.x;
            surface.coat = damp * 0.22;
            surface.coatRoughness = 0.19;
            surface.f0 = float3(0.036, 0.037, 0.039);
        }

        struct CS_Detail
        {
            float4 primary;
            float4 micro;
            float2 slope;
            float salt;
            float runoff;
            float cavity;
            float variation;
        };

        CS_Detail CS_SampleDetail(
            CS_Projection projection,
            float3 wp,
            int kind,
            float detailFade
        )
        {
            CS_Detail result = (CS_Detail)0;

            float2 scale = float2(1.12, 1.12);

            if (kind == 1)
                scale = float2(1.65, 0.83);
            else if (kind == 2)
                scale = float2(1.44, 0.39);
            else if (kind == 6)
                scale = float2(1.31, 1.31);

            float2 uv = projection.uv * scale;
            float2 dx = projection.dx * scale;
            float2 dy = projection.dy * scale;

            float2 microUV = mul(CS_DETAIL_ROTATION, uv) * 4.17
                + float2(0.317, 0.683);

            float2 microDX = mul(CS_DETAIL_ROTATION, dx) * 4.17;
            float2 microDY = mul(CS_DETAIL_ROTATION, dy) * 4.17;

            result.primary = float4(0.5, 0.5, 0.5, 0.5);
            result.micro = float4(0.5, 0.5, 0.5, 0.5);

            UNITY_BRANCH
            if (_HasPBR > 0.5)
            {
                UNITY_BRANCH
                if (kind == 1)
                {
                    result.primary = SAMPLE_TEXTURE2D_GRAD(
                        _DetailAlloy, sampler_DetailAlloy,
                        uv, dx, dy
                    );

                    result.micro = SAMPLE_TEXTURE2D_GRAD(
                        _DetailAlloy, sampler_DetailAlloy,
                        microUV, microDX, microDY
                    );
                }
                else if (kind == 2)
                {
                    result.primary = SAMPLE_TEXTURE2D_GRAD(
                        _DetailWood, sampler_DetailWood,
                        uv, dx, dy
                    );

                    result.micro = SAMPLE_TEXTURE2D_GRAD(
                        _DetailWood, sampler_DetailWood,
                        microUV, microDX, microDY
                    );
                }
                else
                {
                    result.primary = SAMPLE_TEXTURE2D_GRAD(
                        _DetailStone, sampler_DetailStone,
                        uv, dx, dy
                    );

                    result.micro = SAMPLE_TEXTURE2D_GRAD(
                        _DetailStone, sampler_DetailStone,
                        microUV, microDX, microDY
                    );
                }

                float2 saltUV = projection.uv * float2(0.91, 0.76);
                float2 streakUV = projection.uv * float2(3.17, 0.28)
                    + float2(0.173, 0.491);

                float4 saltTex = SAMPLE_TEXTURE2D_GRAD(
                    _DetailSalt, sampler_DetailSalt,
                    saltUV,
                    projection.dx * float2(0.91, 0.76),
                    projection.dy * float2(0.91, 0.76)
                );

                float4 streakTex = SAMPLE_TEXTURE2D_GRAD(
                    _DetailSalt, sampler_DetailSalt,
                    streakUV,
                    projection.dx * float2(3.17, 0.28),
                    projection.dy * float2(3.17, 0.28)
                );

                result.salt = dot(saltTex.rgb, float3(0.34, 0.42, 0.24));
                result.runoff = dot(streakTex.rgb, float3(0.43, 0.37, 0.20));
            }
            else
            {
                result.salt = CS_Noise(projection.uv * 2.7);
                result.runoff = CS_Noise(projection.uv * float2(8.7, 0.61));
            }

            float2 baseNormal = result.primary.xy - 0.5;
            float2 microNormal = result.micro.xy - 0.5;
            microNormal = mul(transpose(CS_DETAIL_ROTATION), microNormal);

            float2 detailNormal = baseNormal * 2.0 + microNormal * 0.56;

            result.slope = detailNormal * detailFade;

            float shore = 1.0 - smoothstep(0.08, 1.0, abs(wp.y));
            float saltMask = smoothstep(
                0.39,
                0.76,
                result.salt * 0.69 + result.runoff * 0.31
            );

            result.salt = saltMask * shore;
            result.runoff = smoothstep(0.42, 0.76, result.runoff)
                * shore * detailFade;

            result.variation = saturate(
                result.primary.z * 0.64 + result.micro.z * 0.36
            );

            result.cavity = saturate(
                (0.58 - result.primary.z) * 1.43
                + dot(abs(detailNormal), float2(0.12, 0.12))
            ) * detailFade;

            return result;
        }

        void CS_ApplyStone(
            inout CS_Surface surface,
            CS_Projection projection,
            CS_Detail detail,
            float3 wp,
            float detailFade,
            float edgeWear
        )
        {
            float macro = CS_FBM(projection.uv * 0.49 + wp.y * 0.043);
            float pitting = smoothstep(0.53, 0.91, 1.0 - detail.variation);
            pitting *= detailFade;

            float warm = saturate(macro * 0.76 + detail.variation * 0.24);

            float3 limestone = lerp(
                float3(0.64, 0.66, 0.69),
                float3(0.95, 0.91, 0.85),
                warm
            );

            // Ashlar carved stone block courses on vertical faces (ported from tidelights finishes.ts)
            float2 wallUV = float2(projection.uv.x, wp.y);
            float2 ashlarCell = wallUV / float2(1.18, 0.42);
            ashlarCell.x += 0.5 * frac(floor(ashlarCell.y) * 0.5);
            float2 ashlarOff = frac(ashlarCell) - 0.5;
            float2 ashlarEdge = (0.5 - abs(ashlarOff)) * float2(1.18, 0.42);
            float verticalFace = (1.0 - smoothstep(0.15, 0.45, abs(surface.normalWS.y))) * smoothstep(0.45, 1.15, wp.y);
            float blockMortar = 1.0 - smoothstep(0.004, 0.022, min(ashlarEdge.x, ashlarEdge.y));
            float blockSeed = CS_Hash21(floor(ashlarCell)) - 0.5;
            float weatherStreak = CS_Noise(float2(wallUV.x * 3.2, wp.y * 0.28));

            float damp = (1.0 - smoothstep(0.0, 1.48, abs(wp.y)))
                * _Wetness;

            surface.albedo *= limestone;
            surface.albedo *= 1.0 + verticalFace * (0.28 * blockSeed - 0.56 * blockMortar - 0.22 * smoothstep(0.46, 0.90, weatherStreak));
            surface.albedo *= lerp(0.87, 1.13, detail.variation);
            surface.albedo *= 1.0 - detail.cavity * 0.29 - pitting * 0.13;
            surface.albedo *= 1.0 - damp * 0.21 - detail.runoff * 0.095;

            float efflorescence = saturate(
                detail.salt * 0.57 + detail.runoff * 0.12
            );

            surface.albedo = lerp(
                surface.albedo,
                float3(0.735, 0.701, 0.617),
                efflorescence
            );

            surface.albedo *= 1.0 + edgeWear * 0.16;

            surface.normalWS = CS_PerturbNormal(
                surface.normalWS,
                projection.tangent,
                projection.bitangent,
                detail.slope * (0.50 + pitting * 0.22)
            );

            surface.roughness = 0.70 + (0.5 - detail.variation) * 0.21;
            surface.roughness += pitting * 0.10 + efflorescence * 0.09;
            surface.roughness -= damp * 0.26 + edgeWear * 0.10;
            surface.occlusion = saturate(
                1.0 - detail.cavity * 0.44 - pitting * 0.24
            );

            surface.f0 = float3(0.035, 0.034, 0.032);

            surface.coat = damp * 0.42;
            surface.coatRoughness = 0.22;
        }

        void CS_ApplyBronze(
            inout CS_Surface surface,
            CS_Projection projection,
            CS_Detail detail,
            float3 wp,
            float detailFade,
            float edgeWear
        )
        {
            float3 pigment = surface.albedo;
            float2 uv = projection.uv;

            float brushNoise = CS_Noise(uv * float2(97.0, 2.7));
            float brushWidth = max(
                abs(projection.dx.x),
                abs(projection.dy.x)
            ) * 97.0;

            float brushFade = 1.0 - smoothstep(0.28, 1.08, brushWidth);
            float brushing = (brushNoise - 0.5) * brushFade * detailFade;

            float patinaNoise = CS_FBM(
                uv * 1.37 + float2(wp.y * 0.075, 0.0)
            );

            float recess = saturate(
                detail.cavity * 0.85
                + (1.0 - detail.variation) * 0.19
                + detail.runoff * 0.38
            );

            float oxidation = smoothstep(
                0.48,
                0.89,
                patinaNoise * 0.61 + recess * 0.68 + detail.salt * 0.43
            );

            oxidation *= 1.0 - edgeWear * 0.82;

            float tarnish = saturate(
                (1.0 - patinaNoise) * 0.29
                + recess * 0.38
                + detail.salt * 0.23
            );

            float3 copper = lerp(
                float3(0.742, 0.318, 0.111),
                float3(0.969, 0.672, 0.287),
                saturate(detail.variation * 0.71 + patinaNoise * 0.29)
            );

            copper *= lerp(
                float3(0.69, 0.72, 0.74),
                float3(1.12, 1.07, 1.0),
                saturate(surface.albedo)
            );

            copper *= 1.0 + brushing * 0.21;
            copper *= 1.0 - tarnish * 0.32;
            copper = lerp(copper, float3(0.984, 0.703, 0.327), edgeWear * 0.43);

            float3 verdigris = lerp(
                float3(0.026, 0.078, 0.063),
                float3(0.105, 0.262, 0.202),
                patinaNoise
            );

            surface.albedo = lerp(copper, verdigris, oxidation);
            surface.metallic = lerp(0.985, 0.075, oxidation);
            surface.f0 = lerp(copper, float3(0.042, 0.049, 0.045), oxidation);

            float2 slope = detail.slope * float2(0.22, 0.093);
            slope.x += brushing * 0.13;

            surface.normalWS = CS_PerturbNormal(
                surface.normalWS,
                projection.tangent,
                projection.bitangent,
                slope
            );

            surface.tangentWS = CS_Tangent(
                surface.normalWS,
                projection.bitangent
            );

            surface.roughness = 0.205 + tarnish * 0.23;
            surface.roughness += (detail.variation - 0.5) * 0.095;
            surface.roughness += brushing * 0.071;
            surface.roughness = lerp(surface.roughness, 0.73, oxidation);
            surface.roughness -= edgeWear * 0.073;

            // WHY: The bronze batch also contains dark cables, painted signs and tinted bottles.
            float brass = smoothstep(0.12, 0.52, pigment.r) * smoothstep(0.05, 0.22, pigment.r - pigment.b);
            surface.albedo = lerp(pigment, surface.albedo, brass);
            surface.f0 = lerp(float3(0.035, 0.036, 0.04), surface.f0, brass);
            surface.metallic *= brass;
            surface.roughness = lerp(0.51 - 0.18 * pigment.g, surface.roughness, brass);
            surface.anisotropy = 0.71 * brass * (1.0 - oxidation) * detailFade;
            surface.occlusion = saturate(1.0 - recess * 0.29);
        }

        void CS_ApplyWood(
            inout CS_Surface surface,
            CS_Projection projection,
            CS_Detail detail,
            float3 wp,
            float detailFade
        )
        {
            float2 uv = projection.uv;

            float grainWarp = CS_Noise(uv * float2(1.63, 0.51));
            grainWarp += 0.34 * CS_Noise(uv * float2(4.81, 1.23));

            float grainCoordinate = uv.x * 47.0 + grainWarp * 5.4;
            float grainFootprint = max(
                abs(projection.dx.x),
                abs(projection.dy.x)
            ) * 47.0;

            float grainFade = (1.0 - smoothstep(0.63, 2.21, grainFootprint))
                * detailFade;

            float rings = 0.5 + 0.5 * sin(grainCoordinate);
            rings = lerp(0.5, rings * rings, grainFade);

            float streaks = CS_Noise(
                float2(uv.x * 18.7 + grainWarp * 0.95, uv.y * 0.73)
            );

            float grain = saturate(
                rings * 0.29 + streaks * 0.34 + detail.variation * 0.37
            );

            float3 cedar = lerp(
                float3(0.58, 0.365, 0.218),
                float3(1.21, 0.944, 0.674),
                grain
            );

            float damp = (1.0 - smoothstep(0.02, 1.23, abs(wp.y)))
                * (0.39 + 0.61 * _Wetness);

            surface.albedo *= cedar;
            surface.albedo *= 1.0 - detail.cavity * 0.24;
            surface.albedo *= lerp(
                float3(1.0, 1.0, 1.0),
                float3(0.48, 0.52, 0.55),
                damp
            );

            surface.albedo = lerp(
                surface.albedo,
                float3(0.49, 0.415, 0.317),
                detail.salt * 0.17
            );

            float2 slope = detail.slope * float2(0.31, 0.16);
            slope.x += cos(grainCoordinate) * 0.046 * grainFade;

            surface.normalWS = CS_PerturbNormal(
                surface.normalWS,
                projection.tangent,
                projection.bitangent,
                slope
            );

            surface.tangentWS = CS_Tangent(
                surface.normalWS,
                projection.bitangent
            );

            surface.f0 = float3(0.045, 0.036, 0.028);
            surface.roughness = lerp(0.53, 0.35, grain) - damp * 0.13;
            surface.roughness += detail.cavity * 0.12;
            surface.anisotropy = 0.24 * detailFade;
            surface.coat = saturate(0.26 + grain * 0.19 + damp * 0.39);
            surface.coatRoughness = lerp(0.235, 0.125, damp);
            surface.occlusion = saturate(1.0 - detail.cavity * 0.31);
        }

        void CS_ApplyTiles(
            inout CS_Surface surface,
            CS_Projection projection,
            CS_Detail detail,
            float3 wp,
            float detailFade
        )
        {
            float3 geometricNormal = surface.normalWS;
            float2 slabSize = float2(1.32, 0.83);
            float2 deck = float2(wp.x, wp.z * _ZFlip);
            float2 grid = deck / slabSize;
            grid.x += frac(floor(grid.y) * 0.5);
            float2 cell = floor(grid);
            float2 local = frac(grid);
            float slabSeed = CS_Hash21(cell);
            float2 boundary = min(local, 1.0 - local) * slabSize;
            float2 footprint = abs(projection.dx) + abs(projection.dy);
            // WHY: Filter each joint across its width so grazing views keep the lengthwise seams crisp.
            float2 aa = clamp(0.5 * footprint, 0.0015, 0.15);
            float jointHalfWidth = 0.007 + 0.005 * CS_Noise(deck * 14.0);
            float2 coverage = saturate((jointHalfWidth + aa - boundary) / (2.0 * aa));
            float2 inside = 1.0 - min(coverage, jointHalfWidth / aa);
            float slab = inside.x * inside.y;
            float mortar = 1.0 - slab;

            float2 bevel = 1.0 - smoothstep(
                jointHalfWidth + aa,
                0.033 + aa,
                boundary
            );

            bevel *= inside;

            float2 bevelDirection = float2(
                local.x < 0.5 ? -1.0 : 1.0,
                local.y < 0.5 ? -1.0 : 1.0
            );

            float2 bevelSlope = bevel * bevelDirection * float2(-0.37, 0.37) * slab;
            float bevelAmount = max(bevel.x, bevel.y);

            float slabTone = CS_Hash21(cell + float2(31.7, 19.1));
            float stoneNoise = CS_FBM(projection.uv * 0.73);

            float3 slabTint = lerp(
                float3(0.54, 0.60, 0.68),
                float3(0.82, 0.84, 0.86),
                slabTone
            );

            float3 paving = surface.albedo * slabTint;
            paving *= lerp(0.88, 1.12, slabSeed);
            paving *= lerp(0.87, 1.13, detail.variation);
            paving *= lerp(0.91, 1.085, stoneNoise);
            paving *= 1.0 - detail.cavity * 0.21;
            paving *= 1.0 + bevelAmount * 0.095;


            float2 fieldUV = deck * 0.71;
            float poolField = 0.50 * CS_Noise(fieldUV) + 0.26 * CS_Noise(fieldUV * 2.34)
                + 0.14 * CS_Noise(fieldUV * 5.24) + 0.065 * CS_Noise(fieldUV * 11.1)
                + 0.035 * CS_Noise(fieldUV * 21.0);
            float radius = length(deck);
            float splash = 1.0 - smoothstep(0.02, 0.89, abs(radius - 8.34));
            float exposed = (1.0 - CS_CafeCover(wp)) * (1.0 - smoothstep(22.0, 23.9, radius));
            float rain = smoothstep(0.12, 0.72, _SanctuaryRain);
            float wet = saturate(_Wetness * _SanctuaryWetness) * exposed;
            float pools = smoothstep(0.346, 0.576, poolField);
            surface.filmCoverage = max(splash, wet * lerp(pools, 1.0, rain));
            float damp = surface.filmCoverage * slab;
            float polish = smoothstep(0.49, 0.63, poolField);
            float poolMask = damp * (1.0 - bevelAmount) * lerp(0.42, 1.0, pools);

            paving *= lerp(
                float3(1.0, 1.0, 1.0),
                float3(0.47, 0.535, 0.586),
                damp
            );

            float3 mortarColor = surface.albedo
                * float3(0.18, 0.19, 0.21)
                * lerp(0.80, 1.06, stoneNoise);

            mortarColor *= 1.0 - wet * 0.22;

            surface.albedo = lerp(mortarColor, paving, slab);
            surface.albedo = lerp(
                surface.albedo,
                float3(0.60, 0.575, 0.514),
                detail.salt * 0.19 * slab * (1.0 - poolMask)
            );

            float2 stoneSlope = detail.slope * lerp(0.225, 0.031, poolMask);
            stoneSlope *= lerp(0.56, 1.0, slab);

            float2 ripple = float2(
                sin(wp.x * 19.7 + wp.z * 11.3 + _Time.y * 1.25),
                sin(wp.z * 23.1 - wp.x * 8.7 - _Time.y * 0.83)
            ) * 0.0024 * poolMask * detailFade;

            // Procedural concentric raindrop splash ripples on wet puddles (anti-aliased via detailFade)
            float rainAmt = saturate(_SanctuaryRain) * poolMask * detailFade;
            if (rainAmt > 0.01)
            {
                float2 rGrad = 0.0;
                [unroll]
                for (int ri = 0; ri < 2; ri++)
                {
                    float scale = ri == 0 ? 1.85 : 2.65;
                    float2 rUV = wp.xz * scale + float2(ri * 3.71, ri * 1.93);
                    float2 rCell = floor(rUV);
                    float2 rLocal = frac(rUV) - 0.5;
                    float seed = CS_Hash21(rCell + ri * 17.3);
                    float2 center = (float2(seed, frac(seed * 37.13)) - 0.5) * 0.42;
                    float2 d = rLocal - center;
                    float dist = length(d);
                    float life = frac(_Time.y * (1.28 + seed * 0.35) + seed * 7.13);
                    float ring = sin((dist - life * 0.46) * 62.0);
                    float env = exp(-abs(dist - life * 0.46) * 20.0) * (1.0 - life) * smoothstep(0.01, 0.06, dist);
                    rGrad += (d / max(dist, 0.01)) * (ring * env * 0.095);
                }
                ripple += rGrad * rainAmt;
            }

            surface.normalWS = CS_PerturbNormal(
                geometricNormal,
                projection.tangent,
                projection.bitangent,
                stoneSlope + bevelSlope + ripple
            );

            surface.normalWS = SafeNormalize(
                lerp(surface.normalWS, geometricNormal, poolMask * 0.69)
            );


            float dryRoughness = 0.80 + (0.5 - detail.variation) * 0.16;
            float film = lerp(0.19, 0.08, polish) + 0.03 * slabSeed;
            surface.roughness = lerp(dryRoughness, film, surface.filmCoverage) + 0.045 * bevelAmount;
            surface.f0 = lerp(
                float3(0.020, 0.020, 0.020),
                lerp(
                    float3(0.044, 0.044, 0.044),
                    float3(0.022, 0.022, 0.022),
                    poolMask
                ),
                slab
            );

            surface.occlusion = lerp(
                0.38,
                saturate(1.0 - detail.cavity * 0.30 - bevelAmount * 0.13),
                slab
            );

            surface.puddle = poolMask;
            surface.mortar = mortar;

            surface.coat = poolMask;
            surface.coatRoughness = lerp(0.68, film, poolMask);
        }

        // WHY: Apply grout after scan texture and normal filtering, including in the HDRP reflection prepass.
        float CS_PavingRoughness(CS_Surface surface)
        {
            float stone = lerp(surface.roughness, clamp(surface.roughness, 0.08, 0.22), surface.filmCoverage);
            float grout = lerp(0.85, 0.70, surface.filmCoverage);
            return lerp(stone, grout, surface.mortar);
        }

        void CS_ApplyEmissive(
            inout CS_Surface surface,
            CS_Projection projection,
            float3 wp,
            float detailFade
        )
        {
            float3 albedo = surface.albedo;
            // Authoring stores warm amber lanterns with r >= b and Rift crystals with b > r.
            float warm = smoothstep(0.02, 0.26, 1.0 - albedo.b / max(albedo.r, 0.001));

            float2 weaveUV = projection.uv * float2(139.0, 117.0);
            float2 weaveFootprint = (
                abs(projection.dx) + abs(projection.dy)
            ) * float2(139.0, 117.0);

            float2 weaveFade = 1.0 - smoothstep(
                float2(0.28, 0.28),
                float2(0.96, 0.96),
                weaveFootprint
            );

            float2 weave = sin(weaveUV * 6.28318530718) * weaveFade;
            float paper = CS_Noise(projection.uv * 12.3);
            float fibers = (weave.x + weave.y) * 0.024 * detailFade;

            float lanternTexture = 0.91 + paper * 0.15 + fibers;
            float crystalNoise = CS_FBM(
                projection.uv * 3.9 + wp.y * float2(0.17, 0.41)
            );

            float crystalTexture = 0.68 + crystalNoise * 0.54;
            // WHY: Keep the mesh diffuser gradients and transoms authored in quarters.ts.
            float spire = smoothstep(7.0, 8.1, wp.y) * warm;
            float shade = 0.54 + 0.46 * smoothstep(0.27, 0.71, CS_Noise(wp.xy * 0.66 + wp.z * 0.11));
            float3 source = lerp(float3(1.51, 1.82, 2.36), float3(2.83, 1.69, 1.14)
                * _LampPower * _SanctuaryLampPower, warm);
            float3 glow = albedo * source * lerp(crystalTexture, lanternTexture * shade, warm);
            float core = warm * smoothstep(0.74, 1.0, albedo.r * shade);
            glow *= 1.0 + 0.75 * core * (1.0 - saturate(_SanctuaryLampPower));
            glow /= 1.0 + 0.32 * max(0.0, Max3(glow.r, glow.g, glow.b) - 1.25);
            surface.emission = glow * lerp(float3(1,1,1), float3(0.91,0.68,0.52), spire);
            surface.albedo = albedo * lerp(0.43, 0.11, warm);

            surface.normalWS = CS_PerturbNormal(
                surface.normalWS,
                projection.tangent,
                projection.bitangent,
                weave * 0.016 * warm * detailFade
            );

            surface.roughness = lerp(0.145, 0.39, warm);
            surface.f0 = lerp(
                float3(0.065, 0.071, 0.075),
                float3(0.035, 0.034, 0.031),
                warm
            );

            surface.coat = lerp(0.64, 0.17, warm);
            surface.coatRoughness = lerp(0.095, 0.21, warm);
        }

        void CS_ApplyGlass(
            inout CS_Surface surface,
            float3 wp,
            float3 viewDirectionWS
        )
        {
            float facing = saturate(dot(surface.normalWS, viewDirectionWS));
            float fresnel = CS_Pow5(1.0 - facing);
            float variation = CS_Noise(wp.xz * 0.73 + wp.y * 0.37);

            float3 tint = lerp(
                float3(0.038, 0.081, 0.104),
                max(surface.albedo, 0.01),
                0.31
            );

            surface.albedo = tint * lerp(0.62, 0.23, fresnel);
            surface.albedo *= lerp(0.94, 1.04, variation);
            surface.f0 = float3(0.042, 0.045, 0.049);
            surface.roughness = 0.105 + variation * 0.041;
            surface.coat = 0.72;
            surface.coatRoughness = 0.085;
            surface.glass = 1.0;
        }

        void CS_ApplyFoliage(
            inout CS_Surface surface,
            CS_Projection projection,
            float3 wp,
            float2 meshUV,
            float detailFade
        )
        {
            float3 pivotWS = CoastalObjectToWorld(float3(0.0, 0.0, 0.0));

            float plantSeed = CS_Hash31(floor(pivotWS * 11.0));
            float macro = CS_Noise(wp.xz * 1.37 + wp.y * 0.41);
            float micro = CS_Noise(
                projection.uv * 18.9 + float2(plantSeed, wp.y * 0.73)
            );

            float variation = saturate(
                plantSeed * 0.22 + macro * 0.46 + micro * 0.32
            );

            float green = smoothstep(
                -0.025,
                0.13,
                surface.albedo.g - surface.albedo.r
            );

            float3 leafTint = lerp(
                float3(0.65, 0.79, 0.59),
                float3(1.23, 1.119, 0.726),
                variation
            );

            float3 petalTint = lerp(
                float3(0.855, 0.761, 0.847),
                float3(1.17, 1.062, 0.942),
                variation
            );

            float vein = 1.0 - smoothstep(
                0.003,
                0.029,
                abs(frac(meshUV.x) - 0.5)
            );

            float veinFade = 1.0 - smoothstep(
                0.008,
                0.045,
                abs(ddx(meshUV.x)) + abs(ddy(meshUV.x))
            );

            vein *= veinFade * detailFade;

            surface.albedo *= lerp(petalTint, leafTint, green);
            surface.albedo *= 1.0 + vein * 0.13;
            surface.albedo *= lerp(0.89, 1.105, macro);

            float2 slope = float2(
                (micro - 0.5) * 0.13,
                (variation - 0.5) * 0.085
            ) * detailFade;

            surface.normalWS = CS_PerturbNormal(
                surface.normalWS,
                projection.tangent,
                projection.bitangent,
                slope
            );

            surface.transmission = lerp(
                surface.albedo * float3(1.17, 0.69, 0.56),
                surface.albedo * float3(1.43, 1.11, 0.47),
                green
            );

            float copper = smoothstep(0.12, 0.34, surface.albedo.r - surface.albedo.g)
                         * smoothstep(0.012, 0.085, surface.albedo.g - surface.albedo.b);
            surface.transmission = lerp(surface.transmission, surface.albedo * float3(1.18, 1.26, 0.61), copper);
            surface.transmission *= lerp(0.30, 0.48, variation);
            surface.foliage = 1.0;
            surface.f0 = float3(0.034, 0.038, 0.029);
            surface.roughness = lerp(0.58, 0.39, variation);
            surface.occlusion = lerp(0.73, 1.0, macro);
            surface.coat = 0.105 * _Wetness;
            surface.coatRoughness = 0.23;
        }

        float3 CS_FresnelSchlick(float3 f0, float cosine)
        {
            return f0 + (1.0 - f0) * CS_Pow5(1.0 - saturate(cosine));
        }

        float CS_D_GGX(float NoH, float alpha)
        {
            float alpha2 = alpha * alpha;
            float d = NoH * NoH * (alpha2 - 1.0) + 1.0;
            return alpha2 / max(PI * d * d, 1.0e-8);
        }

        float CS_SmithVisibility(float NoV, float NoL, float alpha)
        {
            float a2 = alpha * alpha;

            float lambdaV = NoL * sqrt(
                max(NoV * NoV * (1.0 - a2) + a2, 0.0)
            );

            float lambdaL = NoV * sqrt(
                max(NoL * NoL * (1.0 - a2) + a2, 0.0)
            );

            return 0.5 / max(lambdaV + lambdaL, 0.00001);
        }

        float CS_D_GGXAnisotropic(
            float ToH,
            float BoH,
            float NoH,
            float alphaT,
            float alphaB
        )
        {
            float3 scaledH = float3(
                ToH / alphaT,
                BoH / alphaB,
                NoH
            );

            float denominator = dot(scaledH, scaledH);

            return 1.0 / max(
                PI * alphaT * alphaB * denominator * denominator,
                1.0e-8
            );
        }

        float CS_SmithAnisotropic(
            float NoV,
            float NoL,
            float ToV,
            float BoV,
            float ToL,
            float BoL,
            float alphaT,
            float alphaB
        )
        {
            float lambdaV = NoL * length(
                float3(alphaT * ToV, alphaB * BoV, NoV)
            );

            float lambdaL = NoV * length(
                float3(alphaT * ToL, alphaB * BoL, NoL)
            );

            return 0.5 / max(lambdaV + lambdaL, 0.00001);
        }

        float3 CS_DirectBRDF(
            CS_Surface surface,
            float3 viewDirectionWS,
            float3 lightDirectionWS,
            float3 radiance
        )
        {
            float3 n = surface.normalWS;
            float3 v = viewDirectionWS;
            float3 l = lightDirectionWS;

            float NoV = max(saturate(dot(n, v)), 0.001);
            float signedNoL = dot(n, l);
            float NoL = saturate(signedNoL);

            float3 result = 0.0;

            UNITY_BRANCH
            if (NoL > 0.00001)
            {
                float3 h = SafeNormalize(v + l);
                float NoH = saturate(dot(n, h));
                float VoH = saturate(dot(v, h));

                float alpha = max(
                    surface.roughness * surface.roughness,
                    0.0064
                );

                float distribution;
                float visibility;

                UNITY_BRANCH
                if (surface.anisotropy > 0.001)
                {
                    float3 t = CS_Tangent(n, surface.tangentWS);
                    float3 b = cross(n, t);

                    float aspect = sqrt(
                        max(1.0 - 0.88 * surface.anisotropy, 0.12)
                    );

                    float alphaT = max(alpha * aspect, 0.0064);
                    float alphaB = max(alpha / aspect, 0.0064);

                    distribution = CS_D_GGXAnisotropic(
                        dot(t, h),
                        dot(b, h),
                        NoH,
                        alphaT,
                        alphaB
                    );

                    visibility = CS_SmithAnisotropic(
                        NoV,
                        NoL,
                        dot(t, v),
                        dot(b, v),
                        dot(t, l),
                        dot(b, l),
                        alphaT,
                        alphaB
                    );
                }
                else
                {
                    distribution = CS_D_GGX(NoH, alpha);
                    visibility = CS_SmithVisibility(NoV, NoL, alpha);
                }

                float3 fresnel = CS_FresnelSchlick(surface.f0, VoH);
                float3 specular = fresnel * distribution * visibility;

                float diffuseScatter = 0.5
                    + 2.0 * surface.roughness * VoH * VoH;

                float lightScatter = 1.0
                    + (diffuseScatter - 1.0) * CS_Pow5(1.0 - NoL);

                float viewScatter = 1.0
                    + (diffuseScatter - 1.0) * CS_Pow5(1.0 - NoV);

                float3 diffuse = surface.albedo
                    * (1.0 - surface.metallic)
                    * (1.0 - fresnel)
                    * (lightScatter * viewScatter * INV_PI);

                float3 brdf = diffuse + specular * (1.0 - surface.mortar);

                UNITY_BRANCH
                if (surface.coat > 0.001)
                {
                    float coatAlpha = max(
                        surface.coatRoughness * surface.coatRoughness,
                        0.0064
                    );

                    float coatD = CS_D_GGX(NoH, coatAlpha);
                    float coatV = CS_SmithVisibility(NoV, NoL, coatAlpha);

                    float coatF0 = lerp(0.04, 0.0204, surface.puddle);
                    float coatF = coatF0
                        + (1.0 - coatF0) * CS_Pow5(1.0 - VoH);

                    float coatWeight = surface.coat * (1.0 - surface.mortar);

                    brdf *= 1.0 - coatF * coatWeight;
                    brdf += coatD * coatV * coatF * coatWeight;
                }

                result += brdf * NoL;
            }

            UNITY_BRANCH
            if (surface.foliage > 0.5)
            {
                float backLight = saturate(-signedNoL);
                float forwardScatter = pow(
                    saturate(dot(-l, v)),
                    4.0
                );

                float wrap = saturate((signedNoL + 0.36) / 1.36);

                float3 transmitted = surface.transmission
                    * (backLight * (0.32 + 0.91 * forwardScatter)
                    + wrap * 0.064);

                result += transmitted * float3(1.0, 0.815, 0.535);
            }

            return result * radiance;
        }

        float3 CS_DuskSky(float3 reflectionWS, float roughness)
        {
            float horizon = pow(
                1.0 - saturate(abs(reflectionWS.y)),
                3.0
            );

            float elevation = saturate(reflectionWS.y * 0.88 + 0.12);

            float3 zenith = float3(0.035, 0.071, 0.164);
            float3 lowSky = float3(0.181, 0.239, 0.369);

            float3 sky = lerp(lowSky, zenith, sqrt(elevation));
            sky += horizon * float3(0.189, 0.087, 0.047);

            float3 ground = float3(0.026, 0.029, 0.039);

            sky = lerp(
                ground,
                sky,
                smoothstep(-0.18, 0.12, reflectionWS.y)
            );

            return sky * lerp(1.0, 0.73, roughness);
        }

        float3 CS_Environment(
            CS_Surface surface,
            float3 wp,
            float3 viewDirectionWS,
            float2 screenUV,
            float3 indirectAtlas,
            float3 directAtlas,
            CoastalLight mainLight,
            float openSky
        )
        {
            float3 n = surface.normalWS;
            float NoV = max(saturate(dot(n, viewDirectionWS)), 0.001);

            float3 reflectionWS = reflect(-viewDirectionWS, n);
            float roughness = surface.roughness;


            float3 probe = SampleSkyTexture(reflectionWS, roughness * 6.0, 0).rgb * GetCurrentExposureMultiplier();
            float3 dusk = CS_DuskSky(reflectionWS, roughness);
            float3 environment = max(probe, dusk * 0.82) * lerp(0.31 + 0.69 * openSky, 1.0, CS_Pow5(1.0 - NoV));


            if (surface.puddle > 0.001)
            {
                float4 ssr = LOAD_TEXTURE2D_X(_SsrLightingTexture, uint2(screenUV * _ScreenSize.xy));
                environment += surface.puddle * (ssr.rgb - environment * ssr.a);
            }
            float sunAlignment = saturate(
                dot(reflectionWS, mainLight.direction)
            );

            float sunExponent = lerp(
                11.0,
                156.0,
                (1.0 - roughness) * (1.0 - roughness)
            );

            float sunset = pow(sunAlignment, sunExponent);

            float glint = sunset * (0.018 + 0.05 * surface.puddle)
                + pow(sunAlignment, 72.0) * 0.30 * surface.puddle;
            environment += mainLight.color * (glint * mainLight.shadowAttenuation);
            environment += (indirectAtlas * _BounceGain + directAtlas)
                         * (0.16 + 0.46 * (1.0 - abs(reflectionWS.y))) * (1.0 - 0.62 * roughness);

            float3 grazingFresnel = max(
                float3(1.0 - roughness, 1.0 - roughness, 1.0 - roughness),
                surface.f0
            );

            float3 fresnel = surface.f0
                + (grazingFresnel - surface.f0) * CS_Pow5(1.0 - NoV);

            float alpha = roughness * roughness;
            float surfaceReduction = 1.0 / (1.0 + alpha * alpha);

            float specularOcclusion = saturate(
                pow(
                    saturate(NoV + surface.occlusion),
                    exp2(-16.0 * roughness - 1.0)
                ) - 1.0 + surface.occlusion
            );

            float3 specular = environment
                * fresnel * surfaceReduction * specularOcclusion;

            UNITY_BRANCH
            if (surface.coat > 0.001)
            {
                float waterF0 = lerp(0.04, 0.0204, surface.puddle);

                float coatFresnel = waterF0
                    + (1.0 - waterF0) * CS_Pow5(1.0 - NoV);

                float coatWeight = surface.coat * coatFresnel;

                float3 coatEnvironment = lerp(
                    environment,
                    max(environment, dusk * 1.19),
                    surface.puddle
                );

                specular = specular * (1.0 - coatWeight)
                    + coatEnvironment * coatWeight
                    * (1.0 - surface.coatRoughness * 0.31);
            }

            // WHY: The basin and plaza share a plane. Raised stairs and walls must stay on the probe.
            UNITY_BRANCH
            if (_SanctuaryReflectionAvailable > 0.5 && surface.puddle > 0.01
                && abs(wp.y) < 0.09 && n.y > 0.90)
            {
                float pool = surface.puddle;
                float4 clipPos = mul(_SanctuaryReflectionVP, float4(wp, 1.0));
                float2 uv = clipPos.xy * (0.5 / max(clipPos.w, 0.001)) + 0.5;
                float2 ripple = TransformWorldToViewDir(n - float3(0,1,0)).xy;
                uv += ripple * lerp(0.048, 0.019, pool);
                float blur = (1.0 - pool) * (0.004 + 0.009 * (1.0 - NoV));
                float lod = clamp(roughness * 5.0, 0.35, 2.5);
                float3 mirror = SAMPLE_TEXTURE2D_LOD(_SanctuaryReflectionTex,
                    sampler_SanctuaryReflectionTex, saturate(uv), lod).rgb;
                if (pool < 0.93)
                {
                    float2 dy = float2(0, blur);
                    mirror = mirror * 0.50 + 0.25 * (
                        SAMPLE_TEXTURE2D_LOD(_SanctuaryReflectionTex, sampler_SanctuaryReflectionTex, saturate(uv - dy), lod).rgb
                      + SAMPLE_TEXTURE2D_LOD(_SanctuaryReflectionTex, sampler_SanctuaryReflectionTex, saturate(uv + dy), lod).rgb);
                }
                float edge = smoothstep(0.0, 0.045, min(min(uv.x, uv.y), min(1.0 - uv.x, 1.0 - uv.y)));
                float amber = saturate(mirror.r - mirror.b);
                float grazing = CS_Pow5(1.0 - NoV);
                float weight = step(0.001, clipPos.w) * edge * surface.puddle * (1.0 - surface.mortar);
                float reflectivity = 0.025 + 0.065 * pool + 0.46 * grazing + 0.12 * amber;
                specular = lerp(specular, min(mirror, 4.0) * reflectivity, weight * 0.87);
            }
            return specular * (1.0 - surface.mortar);
        }

        float3 CS_IndirectLighting(
            CS_Surface surface,
            float3 indirectAtlas,
            float3 directAtlas,
            float openSky,
            float cafe
        )
        {
            float3 n = surface.normalWS;
            float3 sh = max(EvaluateAmbientProbe(n) * GetCurrentExposureMultiplier(), 0.0);
            float3 gain = lerp(float3(1,1,1), float3(0.34,0.44,0.68), _SanctuaryNight);
            float3 ambient = max(sh * float3(0.36,0.44,0.51), float3(0.055,0.081,0.114) * gain);
            float crevice = 1.0 - smoothstep(0.05, 0.74, openSky);
            float3 skyReturn = float3(0.076,0.108,0.193) * gain * openSky * (1.0 - 0.31 * crevice);
            skyReturn += CS_INDIGO * gain * crevice;
            float3 bounce = indirectAtlas * _BounceGain * gain;
            float sunset = saturate(_SanctuarySolarBounce * 2.2) * (1.0 - _SanctuaryNight);
            bounce *= lerp(float3(1,1,1), float3(1.20,0.94,0.71), sunset * (1.0 - 0.48 * crevice));
            float timber = cafe * (0.81 - 0.19 * n.y) * (0.14 + 0.09 * _SanctuaryLampPower);
            bounce += float3(1.0,0.63,0.38) * timber * crevice / (1.0 + 2.8 * dot(bounce, float3(0.3,0.55,0.15)));
            float3 irradiance = ambient * (0.14 + 0.86 * openSky) + skyReturn + bounce + directAtlas;

            float3 dielectricEnergy = (1.0 - surface.f0)
                * (1.0 - surface.metallic);

            float3 diffuse = surface.albedo
                * dielectricEnergy
                * irradiance
                * surface.occlusion;

            diffuse *= 1.0 - surface.coat * 0.035;

            return diffuse;
        }

        struct CS_Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 color : COLOR;
            float2 uv : TEXCOORD0;
            float2 uv1 : TEXCOORD1;

            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct CS_Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float2 sampleUV : TEXCOORD2;
            float2 uv1 : TEXCOORD5;
            float4 color : COLOR;

            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        CS_Varyings CS_ForwardVertex(CS_Attributes input)
        {
            CS_Varyings output = (CS_Varyings)0;

            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

            output.positionWS = CS_AnimatePosition(input.positionOS.xyz);
            output.positionCS = CoastalWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.sampleUV = input.uv;
            output.uv1 = input.uv1;
            output.color = input.color;
            return output;
        }


        bool CS_Paving(int kind, float3 wp, float3 n)
        {
            return kind == 6 && abs(wp.y) < 0.07 && n.y > 0.97;
        }

        void CS_ShadowFragment(CS_Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            CS_ApplyCull(IS_FRONT_VFACE(face, true, false));
            if (abs(_MatKind - 5.0) < 0.5)
                clip(SAMPLE_TEXTURE2D(_LeafAtlas, sampler_LeafAtlas, input.sampleUV).a - 0.34);
        }

        float4 CS_DepthFragment(CS_Varyings input,
            FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            bool front = IS_FRONT_VFACE(face, true, false);
            CS_ApplyCull(front);
            int kind = (int)round(_MatKind);
            if (kind == 5)
                clip(SAMPLE_TEXTURE2D(_LeafAtlas, sampler_LeafAtlas, input.sampleUV).a - 0.34);

            float3 n = SafeNormalize(input.normalWS) * (front ? 1.0 : -1.0);
            float3 wp = input.positionWS;
            float3 dx = ddx(wp);
            float3 dy = ddy(wp);
            if (CS_Paving(kind, wp, n))
            {
                CS_Surface slab = CS_DefaultSurface(n);
                CS_Projection axes = CS_DominantProjection(wp, n, dx, dy);
                CS_Detail detail = (CS_Detail)0;
                detail.variation = 0.5;
                CS_ApplyTiles(slab, axes, detail, wp, 1.0);
                return CoastalNormalBuffer(slab.normalWS, CS_PavingRoughness(slab));
            }
            return CoastalNormalBuffer(n, kind == 1 ? 0.31 : 0.77);
        }

        half4 CS_ForwardFragment(
            CS_Varyings input,
            FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC
        ) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

            bool frontFace = IS_FRONT_VFACE(face, true, false);

            float3 wp = input.positionWS;
            float3 dpdx = ddx(wp);
            float3 dpdy = ddy(wp);

            float3 geometricNormal = SafeNormalize(input.normalWS);
            geometricNormal *= frontFace ? 1.0 : -1.0;

            float3 normalDX = ddx(geometricNormal);
            float3 normalDY = ddy(geometricNormal);

            float curvature = length(normalDX) + length(normalDY);
            float worldFootprint = max(
                length(dpdx) + length(dpdy),
                0.0001
            );

            float edgeWear = smoothstep(
                0.61,
                4.23,
                curvature / worldFootprint
            );

            float3 viewDirectionWS = CoastalViewDir(wp);
            float viewDistance = distance(_WorldSpaceCameraPos.xyz, wp);

            float detailFade = 1.0 - smoothstep(16.0, 60.0, viewDistance);
            edgeWear *= detailFade;

            CS_ApplyCull(frontFace);

            int kind = (int)clamp(floor(_MatKind + 0.5), 0.0, 7.0);

            CS_Surface surface = CS_DefaultSurface(geometricNormal);
            surface.albedo = max(input.color.rgb * _BaseColor.rgb, 0.005);

            CS_Projection projection = CS_DominantProjection(
                wp,
                geometricNormal,
                dpdx,
                dpdy
            );

            UNITY_BRANCH
            if (kind == 7)
            {
                CS_ApplyCliff(
                    surface,
                    wp,
                    dpdx,
                    dpdy,
                    detailFade,
                    viewDistance
                );
            }
            else if (kind == 3)
            {
                CS_ApplyEmissive(surface, projection, wp, detailFade);
            }
            else if (kind == 4)
            {
                CS_ApplyGlass(surface, wp, viewDirectionWS);
            }
            else if (kind == 5)
            {
                half4 leafTex = SAMPLE_TEXTURE2D(_LeafAtlas, sampler_LeafAtlas, input.sampleUV);
                clip(leafTex.a - 0.34);
                surface.albedo *= lerp(float3(0.72, 0.68, 0.70), float3(1.34, 1.24, 1.12), leafTex.r);
                CS_ApplyFoliage(
                    surface,
                    projection,
                    wp,
                    input.sampleUV,
                    detailFade
                );
            }
            else
            {
                CS_Detail detail = CS_SampleDetail(
                    projection,
                    wp,
                    kind,
                    detailFade
                );

                UNITY_BRANCH
                if (kind == 1)
                {
                    CS_ApplyBronze(
                        surface,
                        projection,
                        detail,
                        wp,
                        detailFade,
                        edgeWear
                    );
                }
                else if (kind == 2)
                {
                    CS_ApplyWood(
                        surface,
                        projection,
                        detail,
                        wp,
                        detailFade
                    );
                }
                else if (CS_Paving(kind, wp, geometricNormal))
                {
                    CS_ApplyTiles(
                        surface,
                        projection,
                        detail,
                        wp,
                        detailFade
                    );
                }
                else
                {
                    CS_ApplyStone(
                        surface,
                        projection,
                        detail,
                        wp,
                        detailFade,
                        edgeWear
                    );
                }
            }

            if (kind == 0 || kind == 2 || kind == 6)
                CS_ApplyScan(surface, projection, kind);

            // WHY: The three canvas parasols share Mat_Stone_0 with the marble counter.
            if (kind == 0 && wp.y >= 5.66 && wp.y <= 6.21)
            {
                float2 local = CS_CafeLocal(wp) - float2(-5.10, 1.56);
                local.x -= clamp(round(local.x / 3.14), 0.0, 2.0) * 3.14;
                if (dot(local, local) < 2.14)
                {
                    float stripe = smoothstep(-0.16, 0.16, cos(8.0 * atan2(local.y, local.x + 0.0001)));
                    surface.albedo = input.color.rgb * lerp(0.76, 1.0, stripe);
                    surface.normalWS = geometricNormal;
                    surface.roughness = 0.84;
                    surface.occlusion = 1.0;
                }
            }

            surface.normalWS = SafeNormalize(surface.normalWS);
            float3 nx = ddx(surface.normalWS);
            float3 ny = ddy(surface.normalWS);
            float variance = min(0.09, 0.26 * (dot(nx, nx) + dot(ny, ny)));
            surface.roughness = clamp(sqrt(surface.roughness * surface.roughness + variance), 0.08, 1.0);
            surface.metallic = saturate(surface.metallic);
            surface.occlusion = saturate(surface.occlusion);
            surface.f0 = saturate(surface.f0);
            surface.albedo = max(surface.albedo, 0.0);

            CoastalLight mainLight = CoastalSun(input.positionCS.xy, wp, geometricNormal);
            float2 uv1 = input.uv1;
            bool hasChart = all(uv1 > 0.0) && all(uv1 <= 1.0);
            bool isDeck = CS_Paving(kind, wp, geometricNormal);
            if (isDeck)
                surface.roughness = CS_PavingRoughness(surface);
            bool useAtlas = _HasGI > 0.5 && (hasChart || isDeck);

            float3 directAtlas = 0.0;
            float3 indirectAtlas = 0.0;
            float cafe = CS_CafeCover(wp);
            float openSky = saturate(0.56 + 0.4 * geometricNormal.y) * (1.0 - 0.77 * cafe);
            UNITY_BRANCH
            if (useAtlas)
            {
                // WHY: UniGLTF already reverses chart V. Only the world-space deck needs a flip.
                float2 atlasUV = isDeck
                    ? float2((wp.x + 32.0) / 64.0, 0.5 - (wp.z * _ZFlip + 38.0) / 128.0)
                    : float2(uv1.x, 0.5 + 0.5 * uv1.y);
                float4 incident, energy;
                CS_ReadField(atlasUV, incident, energy);
                float3 g = geometricNormal * CS_ProjectionSign();
                float3 u = SafeNormalize(cross(abs(g.y) > 0.85 ? float3(1,0,0) : float3(0,1,0), g));
                float3 moment = u * (incident.b - 0.502) + cross(g, u) * (incident.a - 0.502);
                float3 delta = (surface.normalWS - geometricNormal) * CS_ProjectionSign();
                openSky = saturate(incident.r + 2.2 * dot(delta, moment));
                directAtlas = CS_AMBER * min(incident.g, 1.7) * _LampPower * _SanctuaryLampPower;
                indirectAtlas = energy.rgb + energy.a * _SanctuarySolarBounce * mainLight.color;
            }

            float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
            surface.occlusion *= CoastalAO(input.positionCS.xy);
            float3 color = CS_IndirectLighting(surface, indirectAtlas, directAtlas, openSky, cafe);


            float3 sun = mainLight.color * mainLight.shadowAttenuation;
            color += CS_DirectBRDF(surface, viewDirectionWS, mainLight.direction, sun);

            uint start, count;
            GetCountAndStart(CoastalPosition(input.positionCS, wp), LIGHTCATEGORY_PUNCTUAL, start, count);
            UNITY_LOOP
            for (uint i = 0; i < count; i++)
            {
                CoastalLight lamp = CoastalPunctual(start, i, wp);
                float3 radiance = lamp.color * lamp.distanceAttenuation;
                color += CS_DirectBRDF(surface, viewDirectionWS, lamp.direction, radiance);
            }

            color += CS_Environment(
                surface,
                wp,
                viewDirectionWS,
                screenUV,
                indirectAtlas,
                directAtlas,
                mainLight,
                openSky
            );

            color += surface.emission;

            if (kind == 5)
            {
                float backLit = pow(saturate(dot(viewDirectionWS, -mainLight.direction) * 0.5 + 0.5), 2.5);
                float topLit = saturate(surface.normalWS.y * 0.5 + 0.5);
                color += surface.albedo * mainLight.color * (0.045 * backLit + 0.025 * topLit);
            }

            if (kind == 7)
            {
                float skyWrap = saturate(surface.normalWS.y * 0.5 + 0.5);
                color += surface.albedo * float3(0.095, 0.13, 0.22) * (0.5 + skyWrap);
            }

            return half4(min(max(color, 0.0), 65504.0), 1.0h);
        }


        ENDHLSL

        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode" = "ForwardOnly" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma require cubearray
            #pragma multi_compile_instancing
            #pragma vertex CS_ForwardVertex
            #pragma fragment CS_ForwardFragment
            #pragma multi_compile_fragment USE_FPTL_LIGHTLIST USE_CLUSTERED_LIGHTLIST
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthForwardOnly" }
            Cull Off
            ZWrite On
            ZTest LEqual
            Stencil { Ref 8 WriteMask 8 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma require cubearray
            #pragma multi_compile_instancing
            #pragma vertex CS_ForwardVertex
            #pragma fragment CS_DepthFragment
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull Off
            ZWrite On
            ZTest LEqual
            ColorMask 0
            ZClip [_ZClip]

            HLSLPROGRAM
            #pragma target 4.5
            #pragma require cubearray
            #pragma multi_compile_instancing
            #pragma vertex CS_ForwardVertex
            #pragma fragment CS_ShadowFragment
            ENDHLSL
        }
    }

    FallBack Off
}
