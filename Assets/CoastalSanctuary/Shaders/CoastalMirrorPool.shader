Shader "CoastalSanctuary/MirrorPool"
{
    Properties
    {
        _ReflectionTex ("Planar Reflection Tex", 2D) = "black" {}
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
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "CoastalHDRP.hlsl"

            TEXTURE2D(_ReflectionTex);
            SAMPLER(sampler_ReflectionTex);

            TEXTURE2D(_CoastNormal);
            SAMPLER(sampler_CoastNormal);
            float _SanctuaryWind;
            float _SanctuaryWetness;
            float _SanctuaryReflectionAvailable;
            float4 _SanctuaryBossLeftFoot;
            float4 _SanctuaryBossRightFoot;

            CBUFFER_START(UnityPerMaterial)
                float4 _ReflectionTex_ST;
                float4 _ReflectionTex_TexelSize;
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

            float FoamNoise(float2 p)
            {
                float value = FilteredNoise(p) * 0.5714286;

                p = float2(
                    p.x * 1.60 - p.y * 1.20,
                    p.x * 1.20 + p.y * 1.60
                ) + float2(17.13, 9.71);

                value += FilteredNoise(p) * 0.2857143;

                p = float2(
                    p.x * 1.60 - p.y * 1.20,
                    p.x * 1.20 + p.y * 1.60
                ) + float2(5.37, 23.19);

                value += FilteredNoise(p) * 0.1428571;

                return value;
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

            float2 PoolRipples(float2 worldXZ, float time)
            {
                float2 baseUV = worldXZ * _CoastNormal_ST.xy;

                float2 uvA = baseUV * 0.185
                           + _CoastNormal_ST.zw
                           + float2(0.031, 0.019) * time;

                float2 rotatedUV = float2(
                    baseUV.x * 0.80 - baseUV.y * 0.60,
                    baseUV.x * 0.60 + baseUV.y * 0.80
                );

                float2 uvB = rotatedUV * 0.347
                           + _CoastNormal_ST.zw
                           + float2(0.371, 0.683)
                           + float2(-0.024, 0.037) * time;

                float2 rippleA = SampleRipple(uvA);
                float2 rippleB = SampleRipple(uvB);

                rippleB = float2(
                    rippleB.x * 0.80 + rippleB.y * 0.60,
                   -rippleB.x * 0.60 + rippleB.y * 0.80
                );

                // WHY: The coast normal also drives cliff rock. Keep only its fine grain.
                float2 ripple = rippleA * 0.082 + rippleB * 0.043;

                float2 waveDirectionA = float2(0.8944272, 0.4472136);
                float2 waveDirectionB = float2(-0.3511234, 0.9363292);

                float drift = FilteredNoise(worldXZ * 0.67 + time * float2(0.098, -0.063));
                float phaseA = dot(worldXZ, waveDirectionA) * 5.15
                             + time * 1.73 + drift * 4.2;

                float phaseB = dot(worldXZ, waveDirectionB) * 8.42
                             - time * 2.31 - drift * 2.7;

                ripple += waveDirectionA * (sin(phaseA) * 0.087);
                ripple += waveDirectionB * (sin(phaseB) * 0.054);

                float wind = 0.78 + 0.62 * saturate(_SanctuaryWind * 0.57);
                float filter = 1.0 - smoothstep(0.35, 2.6, fwidth(phaseB));
                ripple = ripple * wind * filter;

                // Animated concentric raindrop splash ripples when raining
                float rainAmt = smoothstep(0.45, 0.92, _SanctuaryWetness);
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
                    ripple += rGrad * rainAmt * distFade;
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

            float PoolEdgeDistance(float2 uv)
            {
                return max(0.0, 0.5 - length(uv - 0.5));
            }

            float3 SamplePlanarReflection(
                float2 screenUV,
                float2 ripple,
                float edgeMask,
                float NoV
            )
            {
                float2 borderDistance = min(screenUV, 1.0 - screenUV);

                float borderMask = smoothstep(
                    0.0,
                    0.045,
                    min(borderDistance.x, borderDistance.y)
                );

                float3 rippleWS = float3(ripple.x, 0.0, ripple.y);

                float2 rippleVS = mul(
                    (float3x3)GetWorldToViewMatrix(),
                    rippleWS
                ).xy;

                rippleVS.x *= _ScreenSize.y / _ScreenSize.x;
                #if UNITY_UV_STARTS_AT_TOP
                    rippleVS.y = -rippleVS.y;
                #endif

                float2 distortion = rippleVS
                                  * _Distortion
                                  * lerp(0.42, 1.0, NoV)
                                  * borderMask
                                  * edgeMask;

                float2 reflectionUV = (screenUV + distortion)
                                    * _ReflectionTex_ST.xy
                                    + _ReflectionTex_ST.zw;

                float2 inset = min(
                    abs(_ReflectionTex_TexelSize.xy) * 0.5,
                    float2(0.499, 0.499)
                );

                reflectionUV = clamp(reflectionUV, inset, 1.0 - inset);

                return SAMPLE_TEXTURE2D_LOD(
                    _ReflectionTex,
                    sampler_ReflectionTex,
                    reflectionUV,
                    0.12 + 0.24 * (1.0 - edgeMask)
                ).rgb;
            }

            float3 WaterSpecular(
                float3 normalWS,
                float3 viewDirectionWS,
                float fresnel,
                float edgeMask
            )
            {
                CoastalLight mainLight = CoastalSun();

                float3 lightDirectionWS = mainLight.direction;
                float3 halfDirection = SafeNormalize(
                    lightDirectionWS + viewDirectionWS
                );

                float NoL = saturate(dot(normalWS, lightDirectionWS));
                float NoH = saturate(dot(normalWS, halfDirection));

                float3 normalDx = ddx(normalWS);
                float3 normalDy = ddy(normalWS);

                float variance = dot(normalDx, normalDx)
                               + dot(normalDy, normalDy);

                float exponent = 768.0 / (1.0 + 512.0 * variance);

                float sparkle = pow(NoH, max(32.0, exponent))
                              * (exponent / 768.0);

                float softGlint = pow(NoH, 72.0);

                float lightVisibility = mainLight.distanceAttenuation
                                      * mainLight.shadowAttenuation;

                float intensity = sparkle * 1.18 + softGlint * 0.095;

                return mainLight.color
                     * intensity
                     * NoL
                     * lightVisibility
                     * lerp(0.38, 1.0, fresnel)
                     * edgeMask;
            }

            float4 ShadeMirrorPool(Varyings input)
            {
                float time = _Time.y * _WaveSpeed;

                float3 viewDirectionWS = CoastalViewDir(
                    input.positionWS
                );

                float edgeDistance = PoolEdgeDistance(input.uv);
                float edgeWidth = max(fwidth(edgeDistance), 0.0001);

                float edgeMask = smoothstep(
                    0.0,
                    0.042 + edgeWidth,
                    edgeDistance
                );

                float basinDepth = smoothstep(
                    0.0,
                    0.36,
                    edgeDistance
                );

                float2 ripple = PoolRipples(input.positionWS.xz, time);
                float3 wake = 0;
                UNITY_BRANCH
                if (_SanctuaryBossLeftFoot.w > 0.0)
                {
                    wake = FootWake(input.positionWS, _SanctuaryBossLeftFoot, 0.0)
                         + FootWake(input.positionWS, _SanctuaryBossRightFoot, 1.7);
                    ripple += wake.xy * 0.31;
                }

                float3 baseNormalWS = SafeNormalize(input.normalWS);

                if (dot(baseNormalWS, viewDirectionWS) < 0.0)
                {
                    baseNormalWS = -baseNormalWS;
                }

                float3 rippleWS = float3(ripple.x, 0.0, ripple.y);

                rippleWS -= baseNormalWS * dot(baseNormalWS, rippleWS);

                float3 normalWS = SafeNormalize(
                    baseNormalWS
                    + rippleWS * lerp(0.022, 0.087, edgeMask)
                );

                float NoV = saturate(dot(normalWS, viewDirectionWS));

                float fresnel = 0.022 + 0.978 * pow(1.0 - NoV, 5.0);

                float3 reflection = SamplePlanarReflection(
                    GetNormalizedScreenSpaceUV(input.positionHCS),
                    ripple,
                    edgeMask,
                    NoV
                );

                float3 waterBody = lerp(
                    _ShallowColor.rgb,
                    _DeepColor.rgb,
                    basinDepth * 0.68
                );

                CoastalLight mainLight = CoastalSun();

                float diffuse = saturate(
                    dot(normalWS, mainLight.direction)
                );

                waterBody *= 0.72
                           + 0.28 * diffuse
                           * mainLight.color
                           * mainLight.distanceAttenuation;

                float horizon = pow(1.0 - NoV, 5.0);

                float3 horizonScattering = _PoolHorizonTint.rgb
                                         * horizon
                                         * 0.085;

                float reflectionWeight = lerp(0.42, 0.90, sqrt(fresnel)) * _SanctuaryReflectionAvailable;

                float3 color = lerp(
                    CoastalFog(waterBody, input.positionHCS, input.positionWS),
                    reflection,
                    reflectionWeight
                );

                color += horizonScattering;
                color += float3(0.056, 0.126, 0.153) * saturate(wake.z) * edgeMask;

                color += WaterSpecular(
                    normalWS,
                    viewDirectionWS,
                    fresnel,
                    edgeMask
                );

                float edgeDarkening = lerp(0.72, 1.0, edgeMask);

                color *= edgeDarkening;

                float alpha = lerp(0.965, 0.995, fresnel);
                alpha *= lerp(0.96, 1.0, edgeMask);

                return float4(max(color, 0.0), saturate(alpha));
            }

            float4 ShadeWaterfall(Varyings input)
            {
                float2 uv = input.uv;
                float time = _Time.y * _WaveSpeed;

                float height = saturate(uv.y);
                float fallDistance = 1.0 - height;

                float2 normalUVA = float2(
                    uv.x * 2.35,
                    uv.y * 0.72 + time * 0.67
                );

                float2 normalUVB = float2(
                    uv.x * 4.75 + 0.37,
                    uv.y * 1.31 + time * 1.03
                );

                normalUVA = normalUVA * _CoastNormal_ST.xy
                          + _CoastNormal_ST.zw;

                normalUVB = normalUVB * _CoastNormal_ST.xy
                          + _CoastNormal_ST.zw;

                float2 ripple = SampleRipple(normalUVA) * 0.62
                              + SampleRipple(normalUVB) * 0.38;

                float turbulence = FoamNoise(
                    float2(
                        uv.x * 5.8 + time * 0.13,
                        uv.y * 2.7 + time * 0.91
                    )
                );

                float lateralFlow = (turbulence - 0.5)
                                  * lerp(0.013, 0.057, fallDistance);

                lateralFlow += ripple.x
                             * _Distortion
                             * lerp(0.35, 1.15, fallDistance);

                float flowX = uv.x + lateralFlow;

                float flowY = 1.0 - sqrt(
                    max(0.001, fallDistance + 0.035)
                );

                float broadStreaks = FilteredNoise(
                    float2(
                        flowX * 17.0,
                        flowY * 3.8 + time * 2.35
                    )
                );

                float fineStreaks = FilteredNoise(
                    float2(
                        flowX * 53.0 + broadStreaks * 0.85,
                        flowY * 8.4 + time * 4.85
                    )
                );

                float microStreaks = FilteredNoise(
                    float2(
                        flowX * 113.0 + turbulence * 1.35,
                        flowY * 15.0 + time * 7.15
                    )
                );

                float streakField = broadStreaks * 0.48
                                  + fineStreaks * 0.35
                                  + microStreaks * 0.17;

                float streakWidth = max(fwidth(streakField), 0.012);

                float streakFoam = smoothstep(
                    0.54 - streakWidth,
                    0.77 + streakWidth,
                    streakField + ripple.y * 0.055
                );

                float edgeNoise = FilteredNoise(
                    float2(
                        uv.x * 8.0 + 13.7,
                        uv.y * 11.0 + time * 2.8
                    )
                );

                float sideDistance = min(uv.x, 1.0 - uv.x);

                float sideWidth = 0.065
                                + 0.032 * turbulence
                                + 0.025 * fallDistance;

                float sideMask = smoothstep(
                    0.0,
                    sideWidth + fwidth(uv.x),
                    sideDistance
                );

                float brokenEdge = smoothstep(
                    0.0,
                    0.045,
                    sideDistance
                    - (edgeNoise - 0.5) * 0.043
                );

                sideMask *= brokenEdge;

                float core = 1.0 - smoothstep(
                    0.08,
                    0.52,
                    abs(flowX - 0.5)
                );

                float crestNoise = FoamNoise(
                    float2(
                        uv.x * 18.0 + time * 0.34,
                        uv.y * 29.0 + time * 2.1
                    )
                );

                float crestDepth = 0.085 + crestNoise * 0.115;

                float crest = 1.0 - smoothstep(
                    0.0,
                    crestDepth,
                    fallDistance
                );

                float crestFoam = crest
                                * lerp(0.72, 1.0, crestNoise);

                float splashNoise = FoamNoise(
                    float2(
                        uv.x * 15.0 + ripple.x * 1.4,
                        uv.y * 23.0 + time * 3.6
                    )
                );

                float sprayNoise = FoamNoise(
                    float2(
                        uv.x * 31.0 - time * 0.72,
                        uv.y * 37.0 - time * 1.65
                    )
                );

                float splashHeight = 0.105
                                   + splashNoise * 0.175
                                   + turbulence * 0.045;

                float splash = 1.0 - smoothstep(
                    0.0,
                    splashHeight,
                    height
                );

                float splashFoam = splash
                                 * lerp(0.62, 1.0, sprayNoise);

                float mist = (1.0 - smoothstep(
                    0.015,
                    0.34,
                    height
                )) * smoothstep(0.28, 0.78, sprayNoise);

                float aeration = saturate(
                    streakFoam * 0.72
                    + crestFoam
                    + splashFoam
                    + mist * 0.32
                );

                float3 sapphire = lerp(
                    _DeepColor.rgb,
                    float3(0.018, 0.145, 0.315),
                    0.66
                );

                float3 cyan = lerp(
                    _ShallowColor.rgb,
                    float3(0.055, 0.665, 0.795),
                    0.76
                );

                float3 waterColor = lerp(
                    sapphire,
                    cyan,
                    saturate(
                        core * 0.58
                        + broadStreaks * 0.28
                        + turbulence * 0.18
                    )
                );

                float3 foamColor = float3(0.855, 0.975, 1.0);

                float3 color = lerp(
                    waterColor,
                    foamColor,
                    aeration
                );

                float coreGlow = core
                               * (0.25 + 0.75 * streakField)
                               * (1.0 - aeration * 0.58);

                color += float3(0.035, 0.345, 0.485) * coreGlow;

                color += float3(0.18, 0.35, 0.42)
                       * streakFoam
                       * 0.55;

                color += float3(0.27, 0.42, 0.48)
                       * crestFoam;

                color += float3(0.38, 0.57, 0.64)
                       * splashFoam;

                color += float3(0.12, 0.23, 0.27)
                       * mist;

                float3 viewDirectionWS = CoastalViewDir(
                    input.positionWS
                );

                float3 normalWS = SafeNormalize(input.normalWS);

                float grazing = 1.0 - saturate(
                    abs(dot(normalWS, viewDirectionWS))
                );

                color += float3(0.035, 0.105, 0.135)
                       * grazing
                       * grazing;

                float alpha = 0.47
                            + core * 0.19
                            + streakField * 0.18
                            + aeration * 0.26
                            + mist * 0.12;

                float verticalAA = max(fwidth(uv.y), 0.0001);

                float topFade = smoothstep(
                    0.0,
                    0.012 + verticalAA,
                    fallDistance
                );

                float bottomFade = smoothstep(
                    0.0,
                    0.035 + verticalAA,
                    height
                );

                alpha = saturate(alpha)
                      * sideMask
                      * topFade
                      * bottomFade;

                return float4(max(color, 0.0), saturate(alpha));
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
