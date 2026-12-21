Shader "CoastalSanctuary/MirrorPool"
{
    Properties
    {
        [NoScaleOffset] _DirectAtlas ("Direct GI Atlas", 2D) = "white" {}
        _CoastNormal ("Ripple Normal", 2D) = "bump" {}
        _ShallowColor ("Shallow Turquoise", Color) = (0.09, 0.44, 0.52, 1)
        _DeepColor ("Deep Sapphire", Color) = (0.025, 0.15, 0.26, 1)
        _PoolHorizonTint ("Dusk Horizon", Color) = (0.76, 0.50, 0.44, 1)
        _WaveSpeed ("Wave Speed", Range(0,2)) = 0.55
        _Distortion ("Reflection Distortion", Range(0,0.08)) = 0.018
        _Mode ("0=MirrorPool 1=Waterfall", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "HDRenderPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "CoastalWater"

            Tags
            {
                "LightMode" = "ForwardOnly"
            }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1

            HLSLPROGRAM

            #pragma target 4.5
            #pragma require cubearray
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "CoastalHDRP.hlsl"

            TEXTURE2D(_SanctuaryReflectionTex);
            SAMPLER(sampler_SanctuaryReflectionTex);
            float4x4 _SanctuaryReflectionVP;
            TEXTURE2D(_DirectAtlas);
            SAMPLER(sampler_DirectAtlas);

            TEXTURE2D(_CoastNormal);
            SAMPLER(sampler_CoastNormal);
            float _SanctuaryWind;
            float _SanctuaryRain;
            float _SanctuaryNight;
            float _SanctuaryReflectionAvailable;
            float4 _SanctuaryBossLeftFoot;
            float4 _SanctuaryBossRightFoot;

            CBUFFER_START(UnityPerMaterial)
                float4 _CoastNormal_ST;
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _PoolHorizonTint;
                float _WaveSpeed;
                float _Distortion;
                float _Mode;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float2 uv          : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float ValueNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 local = frac(p);
                float2 blend = local * local * (3.0 - 2.0 * local);

                float a = Hash21(cell);
                float b = Hash21(cell + float2(1.0, 0.0));
                float c = Hash21(cell + float2(0.0, 1.0));
                float d = Hash21(cell + float2(1.0, 1.0));

                return lerp(
                    lerp(a, b, blend.x),
                    lerp(c, d, blend.x),
                    blend.y
                );
            }

            float FilteredNoise(float2 p)
            {
                float2 footprint = fwidth(p);
                float attenuation = 1.0 - smoothstep(
                    0.35,
                    1.25,
                    max(footprint.x, footprint.y)
                );

                return lerp(0.5, ValueNoise(p), attenuation);
            }

            float2 SampleRipple(float2 uv)
            {
                float4 packedNormal = SAMPLE_TEXTURE2D(
                    _CoastNormal,
                    sampler_CoastNormal,
                    uv
                );

                return UnpackNormal(packedNormal).xy;
            }

            float2 PoolRipples(float2 worldXZ, float time, out float swell)
            {
                float2 drift = float2(0.076, -0.05) * time;
                swell = FilteredNoise(worldXZ * 1.08 + drift);
                float wave = dot(worldXZ, float2(2.3, 5.8)) + 0.9 * time + 5.0 * swell;
                float crossWave = dot(worldXZ, float2(-8.1, 2.5)) - 0.72 * time + 3.0 * swell;
                float2 ripple = float2(cos(wave) + 0.37 * cos(crossWave),
                                       sin(crossWave) + 0.48 * sin(wave));
                ripple += 0.45 * (float2(FilteredNoise(worldXZ * 21.0 - drift),
                                         FilteredNoise(worldXZ.yx * 27.0 + drift)) - 0.5);
                ripple *= 1.0 - smoothstep(0.35, 2.6, max(fwidth(wave), fwidth(crossWave)));

                float rainAmt = saturate(_SanctuaryRain);
                if (rainAmt > 0.01)
                {
                    float2 rGrad = 0.0;
                    [unroll]
                    for (int ri = 0; ri < 2; ri++)
                    {
                        float scale = ri == 0 ? 1.55 : 2.35;
                        float2 rUV = worldXZ * scale + float2(ri * 4.19, ri * 2.71);
                        float2 rCell = floor(rUV);
                        float2 rLocal = frac(rUV) - 0.5;
                        float seed = Hash21(rCell + ri * 19.7);
                        float2 center = (float2(seed, frac(seed * 41.7)) - 0.5) * 0.44;
                        float2 d = rLocal - center;
                        float dist = length(d);
                        float life = frac(time * (1.25 + seed * 0.4) + seed * 5.3);
                        float ring = sin((dist - life * 0.46) * 56.0);
                        float env = exp(-abs(dist - life * 0.46) * 18.0) * (1.0 - life) * smoothstep(0.01, 0.06, dist);
                        rGrad += (d / max(dist, 0.01)) * (ring * env * 0.24);
                    }
                    float distFade = 1.0 - smoothstep(0.4, 2.0, fwidth(worldXZ.x * 2.5));
                    ripple += rGrad * (6.0 * rainAmt * distFade);
                }
                return ripple;
            }

            float3 FootWake(float3 waterWS, float4 foot, float offset)
            {
                float2 delta = waterWS.xz - foot.xz;
                float radius = length(delta);
                float contact = foot.w * (1.0 - smoothstep(0.11, 0.36, abs(waterWS.y - foot.y)));
                float envelope = smoothstep(0.18, 0.34, radius)
                               * (1.0 - smoothstep(0.44, 1.72, radius)) * contact;
                float phase = radius * 13.4 - _Time.y * 5.1 + offset;
                float aa = 1.0 - smoothstep(1.3, 3.1, fwidth(phase));
                float slope, height;
                sincos(phase, slope, height);
                float crest = smoothstep(0.46, 0.96, height);
                return float3(delta * slope / max(radius, 0.01), crest) * (aa * envelope);
            }

            float FocusWater(float2 st, float time)
            {
                float3 phase = float3(dot(st, float2(13,23)), dot(st, float2(-27,8)), dot(st, float2(9,-17)))
                             + float3(1.41,-1.84,1.26) * time + 4.1 * FilteredNoise(st * 2.7 + time * 0.061);
                float3 c = cos(phase) * float3(0.46,0.51,0.31);
                float xx = dot(c, float3(0.26,0.92,0.22));
                float zz = dot(c, float3(0.74,0.08,0.78));
                float xz = dot(c, float3(0.44,-0.27,-0.41));
                float jacobian = (1.0 - 1.38 * xx) * (1.0 - 1.38 * zz) - 1.91 * xz * xz;
                float filaments = clamp(0.31 / (0.09 + abs(jacobian)), 0.16, 2.7);
                float3 width = fwidth(phase);
                return lerp(filaments, 0.42, smoothstep(0.65, 2.6, Max3(width.x, width.y, width.z)));
            }

            float3 MosaicBed(float2 p, float3 viewDir, float3 normalWS, float time, float swell,
                             float2 sunXZ, float power)
            {
                // WHY: Web tessera and the deck chart use X and negative Unity Z.
                float3 ray = refract(-viewDir, normalWS, 1.0 / 1.333);
                float path = 0.024 / max(0.01, -ray.y);
                float2 st = p + float2(ray.x, -ray.z) * path;
                float2 tile = float2(st.x - st.y, st.x + st.y) * (0.707107 * 4.4);
                float2 seam = abs(frac(tile) - 0.5);
                float2 width = fwidth(tile);
                float footprint = max(width.x, width.y);
                float aa = min(0.14, footprint * 0.5);
                float grout = smoothstep(0.451 - aa, 0.490 + aa, max(seam.x, seam.y));
                float grit = Hash21(floor(tile));
                float radius = length(st);
                float disk = abs(radius - 5.44);
                float petal = abs(disk - 0.79 * pow(abs(cos(12.0 * atan2(st.y, st.x + 1e-6))), 0.74));
                float band = min(abs(disk - 0.99), min(abs(radius - 7.48), abs(radius - 3.59)));
                float trim = 1.0 - smoothstep(0.014, 0.034 + aa * 0.19, min(petal, band));
                float detail = 1.0 - smoothstep(0.38, 1.0, footprint);
                float3 deep = lerp(float3(0.015,0.081,0.103), _DeepColor.rgb, 0.16);
                float3 aqua = lerp(float3(0.031,0.155,0.149), _ShallowColor.rgb, 0.16);
                float3 pigment = lerp(deep, aqua, 0.46 * lerp(0.5, grit, detail) + 0.54 * swell);
                pigment = lerp(pigment, float3(0.43,0.246,0.075), trim * (0.32 + 0.31 * grit) * detail);
                pigment *= (0.79 + 0.32 * FilteredNoise(st * 6.0 + swell)) * (1.0 - 0.49 * grout * detail);

                float2 atlasUV = (st + float2(32,38)) / float2(64,128);
                atlasUV.y = 0.5 - atlasUV.y;
                float skyAccess = SAMPLE_TEXTURE2D(_DirectAtlas, sampler_DirectAtlas, atlasUV).r;
                float shafts = FocusWater(st + sunXZ * path, time) * power * skyAccess;
                float3 ambient = lerp(float3(0.59,0.93,0.95), float3(0.09,0.11,0.17), saturate(_SanctuaryNight));
                float3 bed = pigment * (ambient + shafts * float3(0.68,1.08,1.12));
                float3 transmission = exp(-float3(8.9,3.6,2.47) * path);
                return lerp(float3(0.013,0.075,0.114), bed, transmission);
            }

            float2 StoneRipple(float2 p, float time)
            {
                // WHY: The four diagonal paths in tide.ts share five staggered stone footprints.
                float2 axis = float2(p.x + p.y, p.x - p.y) * 0.707107;
                float2 local = abs(axis.x) > abs(axis.y) ? axis : float2(axis.y, -axis.x);
                local *= sign(local.x);
                float index = clamp(round((local.x - 3.74) / 0.984), 0.0, 4.0);
                local -= float2(3.74 + 0.984 * index, 0.23 * fmod(index, 2.0));
                float distanceToEdge = length(max(abs(local) - float2(0.409, 0.625), 0.0));
                float phase = distanceToEdge * 31.0 - time * 4.2;
                float envelope = (1.0 - smoothstep(0.04, 0.48, distanceToEdge))
                               * (1.0 - smoothstep(1.2, 3.1, fwidth(phase)));
                return 0.48 * envelope * float2(cos(phase), sin(phase));
            }

            float4 ShadeMirrorPool(Varyings input)
            {
                float time = _Time.y * _WaveSpeed * (1.0 + _SanctuaryWind);
                float3 viewDir = CoastalViewDir(input.positionWS);
                float2 p = float2(input.positionWS.x, -input.positionWS.z);
                float swell;
                float2 slope = PoolRipples(p, time, swell) + StoneRipple(p, time);
                float3 wake = 0.0;
                UNITY_BRANCH
                if (_SanctuaryBossLeftFoot.w > 0.0 || _SanctuaryBossRightFoot.w > 0.0)
                {
                    wake = FootWake(input.positionWS, _SanctuaryBossLeftFoot, 0.0)
                         + FootWake(input.positionWS, _SanctuaryBossRightFoot, 1.7);
                    slope += float2(wake.x, -wake.y) * 3.1;
                }
                float3 normalWS = normalize(float3(slope.x * 0.010, 1.0, -slope.y * 0.010));
                float fresnel = 0.022 + 0.978 * pow(1.0 - saturate(dot(normalWS, viewDir)), 5.0);
                CoastalLight sun = CoastalSun(input.positionHCS.xy, input.positionWS, float3(0,1,0));
                float power = saturate(sun.color.r / 9.4) * sun.shadowAttenuation;
                float3 lake = MosaicBed(p, viewDir, normalWS, time, swell, float2(sun.direction.x, -sun.direction.z), power);
                lake *= 1.0 + 0.42 * smoothstep(8.01, 8.26, length(p));

                float4 clipPos = mul(_SanctuaryReflectionVP, float4(input.positionWS, 1.0));
                float2 uv = clipPos.xy * (0.5 / max(clipPos.w, 0.001)) + 0.5;
                float2 edge = min(uv, 1.0 - uv);
                float valid = smoothstep(0.0, 0.016, min(edge.x, edge.y)) * step(0.001, clipPos.w)
                            * _SanctuaryReflectionAvailable;
                float fade = 1.0 - smoothstep(8.0, 26.0, distance(_WorldSpaceCameraPos, input.positionWS));
                uv += float2(slope.x, slope.y * 1.73) * (_Distortion * (0.072 + 0.071 * fade));
                float3 reflection = SAMPLE_TEXTURE2D_LOD(_SanctuaryReflectionTex, sampler_SanctuaryReflectionTex,
                                                         clamp(uv, 0.002, 0.998), 0.11 + 0.33 * swell).rgb;
                float3 fallback = lerp(lake, _PoolHorizonTint.rgb, fresnel * 0.25);
                reflection = lerp(fallback, reflection, valid);
                float3 color = lerp(CoastalFog(lake, input.positionHCS, input.positionWS),
                                    reflection, lerp(0.12, 0.985, fresnel));
                float spec = pow(saturate(dot(reflect(-viewDir, normalWS), sun.direction)), 620.0);
                color += sun.color * (0.21 * spec * sun.shadowAttenuation);
                color += float3(0.056,0.126,0.153) * saturate(wake.z);
                return float4(max(color, 0.0), 1.0);
            }

            float4 ShadeWaterfall(Varyings input)
            {
                float height = saturate(input.uv.y);
                float drop = 1.0 - height;
                // WHY: A 4.77 m fall accelerates under gravity, stretching the same streaks toward impact.
                float age = (sqrt(1.69 + 93.59 * drop) - 1.3) / 9.81 - _Time.y * _WaveSpeed;
                float u = input.positionWS.x;
                float2 ripple = SampleRipple(float2(u * 0.62, age) * _CoastNormal_ST.xy + _CoastNormal_ST.zw);
                u += 0.017 * sin(21.0 * u + 13.0 * age) + _Distortion * ripple.x;
                float ribbon = FilteredNoise(float2(u * 5.4, age * 3.2));
                float film = FilteredNoise(float2(u * 23.0, age * 9.0 + ribbon));
                float strand = FilteredNoise(float2(97.0 * u + film * 1.3, age * 21.0));
                float spray = 0.86 * pow(drop, 6.0) + 0.50 * pow(height, 10.0)
                            + 0.44 * ribbon + 0.29 * film + 0.18 * strand;
                float foam = smoothstep(0.515, 0.902, spray);
                float night = saturate(_SanctuaryNight);
                float3 deep = lerp(float3(0.008,0.083,0.123), _DeepColor.rgb, 0.15);
                float3 aqua = lerp(float3(0.14,0.43,0.51), _ShallowColor.rgb, 0.15);
                float3 water = lerp(deep, aqua, 0.28 * film + 0.52 * ribbon + 0.2 * strand);
                float3 viewDir = CoastalViewDir(input.positionWS);
                float3 normalWS = SafeNormalize(input.normalWS);
                float sheen = pow(1.0 - saturate(abs(dot(normalWS, viewDir))), 3.0);
                float3 jet = SafeNormalize(normalWS + (float3(strand, film, ribbon) - 0.5) * float3(0.45,0.51,0.22));
                CoastalLight sun = CoastalSun();
                float lit = smoothstep(-0.45, 0.62, dot(jet, sun.direction) + film - 0.5);
                float fleck = pow(saturate(dot(jet, SafeNormalize(sun.direction + viewDir))), 92.0);
                water *= lerp(float3(0.49,0.62,0.85), float3(1.0,1.09,1.05), lit);
                float3 mist = lerp(float3(0.51,1.06,1.34), float3(0.22,0.54,0.78), night);
                float3 color = lerp(water, mist, foam) + 0.41 * sheen * float3(0.57,0.83,0.98);
                color += float3(0.18,0.32,0.36) * pow(film, 9.0);
                color += float3(0.74,0.79,0.85) * (0.44 * fleck + 0.22 * lit * strand * strand) * (0.42 + 0.58 * film);
                color *= lerp(1.18, 0.44, night);
                float side = min(input.uv.x, 1.0 - input.uv.x);
                float alpha = smoothstep(0.0, 0.036 + fwidth(input.uv.x), side + 0.015 * (ribbon - 0.5));
                return float4(max(color, 0.0), alpha);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionWS = CoastalObjectToWorld(input.positionOS.xyz);
                output.positionHCS = CoastalWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(
                    input.normalOS
                );

                output.uv = input.uv;

                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float4 surface;

                UNITY_BRANCH
                if (_Mode < 0.5)
                {
                    surface = ShadeMirrorPool(input);
                }
                else
                {
                    surface = ShadeWaterfall(input);
                    surface.rgb = CoastalFog(surface.rgb, input.positionHCS, input.positionWS);
                }

                return half4(surface.rgb, surface.a);
            }

            ENDHLSL
        }
    }

    FallBack Off
}
