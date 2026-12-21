Shader "CoastalSanctuary/AfterlightWater"
{
    Properties
    {
        [Header(Twilight Water)]
        _ShallowColor ("Shallow Turquoise", Color) = (0.16,0.72,0.78,1)
        _DeepColor ("Deep Sapphire", Color) = (0.025,0.13,0.32,1)
        _SkyReflectColor ("Sky Reflection", Color) = (0.26,0.43,0.72,1)

        [HDR] _HorizonColor ("Twilight Horizon", Color) = (1,0.58,0.42,1)
        [HDR] _SunSpecColor ("Sun Shimmer", Color) = (2.5,1.62,0.82,1)
        [HDR] _FoamColor ("Shore Foam", Color) = (0.82,0.98,1,1)

        [Header(Organic Waves)]
        _WaveSpeed ("Wave Speed", Range(0,3)) = 0.55
        _WaveScale ("Wave Scale", Range(0.05,8)) = 1.15
        _WaveHeight ("Wave Height", Range(0,0.5)) = 0.075

        [Header(Optics)]
        _FresnelPower ("Fresnel Power", Range(0.5,10)) = 4.2
        _Transparency ("Transparency", Range(0,1)) = 0.28
        _Wetness ("Wet Reflection", Range(0,1)) = 0.82
        _SunDir ("Direction To Sun WS", Vector) = (0.42,0.24,0.87,0)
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

        LOD 300

        Pass
        {
            Name "AfterlightWater"
            Tags { "LightMode" = "ForwardOnly" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM

            #pragma target 4.5
            #pragma require cubearray
            #pragma vertex WaterVertex
            #pragma fragment WaterFragment
            #pragma multi_compile_instancing

            #include "CoastalHDRP.hlsl"

            float _SanctuaryWind;
            float _SanctuaryRain;
            float _SanctuaryNight;

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _SkyReflectColor;
                float4 _HorizonColor;
                float4 _SunSpecColor;
                float4 _FoamColor;
                float4 _SunDir;

                float _WaveSpeed;
                float _WaveScale;
                float _WaveHeight;
                float _FresnelPower;
                float _Transparency;
                float _Wetness;
            CBUFFER_END

            struct WaterAttributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct WaterVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;

                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float WaterHash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float2 DropSlope(float2 uv, float rain, float pixelWidth)
            {
                float2 cell = floor(uv);
                float seed = WaterHash(cell);
                float cycle = _Time.y * (1.3 + 0.7 * rain) + seed * 11.0;
                float age = frac(cycle);
                float2 jitter = float2(WaterHash(cell + floor(cycle)), WaterHash(cell.yx - floor(cycle)));
                float2 delta = frac(uv) - 0.5 - (jitter - 0.5) * 0.29;
                float r = length(delta);
                float d = r - age * 0.31;
                float width = 0.021 + pixelWidth * 0.5;
                float crest = exp2(-d * d / (width * width));
                float trough = exp2(-pow(abs(d + 0.045) / width, 2.0));
                float fade = smoothstep(0.0, 0.11, age) * (1.0 - smoothstep(0.48, 1.0, age));
                return delta / max(r, 0.001) * (crest - 0.62 * trough) * fade * step(seed, rain);
            }

            float WaterNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);

                f = f * f * (3.0 - 2.0 * f);

                float a = WaterHash(cell);
                float b = WaterHash(cell + float2(1.0, 0.0));
                float c = WaterHash(cell + float2(0.0, 1.0));
                float d = WaterHash(cell + float2(1.0, 1.0));

                return lerp(
                    lerp(a, b, f.x),
                    lerp(c, d, f.x),
                    f.y
                );
            }

            float2 RotateWater(float2 p)
            {
                return float2(
                    p.x * 0.79864 - p.y * 0.60182,
                    p.x * 0.60182 + p.y * 0.79864
                );
            }

            float2 WaterWarp(float2 p, float time)
            {
                float2 a = float2(
                    sin(dot(p, float2(0.61, 0.37)) + time * 0.46),
                    cos(dot(p, float2(-0.42, 0.73)) - time * 0.39)
                );

                float2 b = float2(
                    cos(dot(p, float2(1.17, -0.54)) + time * 0.27),
                    sin(dot(p, float2(0.35, 1.09)) - time * 0.52)
                );

                return a * 0.38 + b * 0.16;
            }

            float3 WaveLayer(float2 p, float time)
            {
                const float2 d0 = float2(0.94174, 0.33634);
                const float2 d1 = float2(-0.37139, 0.92848);
                const float2 d2 = float2(0.63960, 0.76871);
                const float2 d3 = float2(-0.85862, 0.51262);

                float4 phases = float4(
                    dot(p, d0) * 1.43 + time * 1.07,
                    dot(p, d1) * 2.17 - time * 0.83,
                    dot(p, d2) * 3.61 + time * 1.29,
                    dot(p, d3) * 5.13 - time * 1.52
                );

                float4 sineWaves;
                float4 cosineWaves;

                sincos(phases, sineWaves, cosineWaves);

                float height = dot(
                    sineWaves,
                    float4(0.48, 0.28, 0.16, 0.08)
                );

                float2 gradient =
                    d0 * cosineWaves.x * 0.6864
                    + d1 * cosineWaves.y * 0.6076
                    + d2 * cosineWaves.z * 0.5776
                    + d3 * cosineWaves.w * 0.4104;

                return float3(gradient, height);
            }

            float3 WaterWaves(float2 worldXZ, float time)
            {
                float2 p = worldXZ * _WaveScale;

                float2 warp = WaterWarp(p * 0.72, time);

                float2 primaryUV =
                    p + warp
                    + float2(0.23, 0.11) * time;

                float2 secondaryUV =
                    RotateWater(p * 1.87 - warp * 0.63)
                    + float2(-0.16, 0.27) * time;

                float3 primary =
                    WaveLayer(primaryUV, time);

                float3 secondary =
                    WaveLayer(secondaryUV, time * 1.21);

                float2 secondaryGradient = float2(
                    secondary.x * 0.79864 + secondary.y * 0.60182,
                    -secondary.x * 0.60182 + secondary.y * 0.79864
                );

                float2 slope =
                    primary.xy * 0.68
                    + secondaryGradient * 0.32;

                float height =
                    primary.z * 0.74 + secondary.z * 0.26;

                return float3(slope, height);
            }

            float WaterEyeDepth(float rawDepth)
            {
                if (unity_OrthoParams.w > 0.5)
                {
                    #if UNITY_REVERSED_Z
                        rawDepth = 1.0 - rawDepth;
                    #endif

                    return lerp(
                        _ProjectionParams.y,
                        _ProjectionParams.z,
                        rawDepth
                    );
                }

                return LinearEyeDepth(rawDepth, _ZBufferParams);
            }

            float WaterThickness(float2 screenUV, float surfaceEyeDepth)
            {
                float rawDepth = SampleSceneDepth(screenUV);

                #if UNITY_REVERSED_Z
                    if (rawDepth <= 0.00001)
                        return 12.0;
                #else
                    if (rawDepth >= 0.99999)
                        return 12.0;
                #endif

                float sceneEyeDepth =
                    WaterEyeDepth(rawDepth);

                if (sceneEyeDepth < surfaceEyeDepth - 0.05)
                    return 12.0;

                return clamp(
                    sceneEyeDepth - surfaceEyeDepth,
                    0.0,
                    30.0
                );
            }

            WaterVaryings WaterVertex(WaterAttributes input)
            {
                WaterVaryings output = (WaterVaryings)0;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS =
                    CoastalObjectToWorld(input.positionOS.xyz);

                float time = _Time.y * _WaveSpeed;

                float3 waves =
                    WaterWaves(positionWS.xz, time);

                positionWS.y += waves.z * _WaveHeight;

                output.positionWS = positionWS;
                output.positionCS = CoastalWorldToHClip(positionWS);

                return output;
            }

            half4 WaterFragment(WaterVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float time = _Time.y * _WaveSpeed;

                float3 positionWS = input.positionWS;

                float3 V =
                    CoastalViewDir(positionWS);

                float2 screenUV =
                    GetNormalizedScreenSpaceUV(input.positionCS);

                float surfaceEyeDepth =
                    -CoastalWorldToView(positionWS).z;

                float thickness =
                    WaterThickness(screenUV, surfaceEyeDepth);

                // WHY: Depth texture distances are along the camera axis, not the surface ray.
                float rayCos = max(0.1, abs(TransformWorldToViewDir(V).z));
                thickness /= rayCos;
                float viewVertical = max(abs(V.y), 0.12);

                float approximateDepth =
                    thickness * viewVertical;

                float2 p =
                    positionWS.xz * _WaveScale;

                float3 waves =
                    WaterWaves(positionWS.xz, time);

                float2 derivativeX = ddx(p);
                float2 derivativeY = ddy(p);

                float footprint = max(
                    length(derivativeX),
                    length(derivativeY)
                );

                float detailFade =
                    1.0 - smoothstep(0.12, 0.85, footprint);

                float2 microUV =
                    RotateWater(p * 4.15)
                    + float2(0.37, -0.28) * time;

                float2 microSlope =
                    WaveLayer(
                        microUV + WaterWarp(p, time) * 0.75,
                        time * 1.65
                    ).xy;

                float wind = saturate(_SanctuaryWind * 0.57);
                float2 windSlope = float2(
                    dot(microSlope, float2(0.79864, 0.60182)),
                    dot(microSlope, float2(-0.60182, 0.79864))
                );
                float2 slope =
                    waves.xy * (1.04 + 0.49 * wind)
                    + windSlope * (0.18 + 0.25 * wind) * detailFade;

                slope *= _WaveHeight * _WaveScale
                      * (1.0 - 0.76 * smoothstep(0.28, 1.55, footprint));

                float rain = saturate(_SanctuaryRain);
                float2 dropUV = positionWS.xz * 1.55;
                float pixelWidth = max(length(ddx(dropUV)), length(ddy(dropUV)));
                if (rain > 0.001 && pixelWidth < 0.13)
                    slope += DropSlope(dropUV, rain, pixelWidth) * (0.105 + 0.085 * rain)
                           * (1.0 - smoothstep(0.025, 0.13, pixelWidth));

                float3 N =
                    normalize(float3(-slope.x, 1.0, -slope.y));

                if (V.y < 0.0)
                    N = -N;

                float NoV = saturate(dot(N, V));

                float fresnel =
                    0.024 + 0.976
                    * pow(1.0 - NoV, max(_FresnelPower + 0.8, 0.1));

                float3 R = reflect(-V, N);

                CoastalLight mainLight = CoastalSun(input.positionCS.xy, positionWS, N);
                float3 sunDirection = _DirectionalLightCount > 0 ? mainLight.direction : SafeNormalize(_SunDir.xyz);
                float night = saturate(_SanctuaryNight);
                float sunPower = _DirectionalLightCount > 0 ? saturate(Max3(mainLight.color.r,
                    mainLight.color.g, mainLight.color.b) / 9.4) : 1.0;

                float shadow =
                    lerp(0.38, 1.0, mainLight.shadowAttenuation);

                float depthFactor =
                    1.0 - exp2(-approximateDepth * 0.76);

                float broadVariation =
                    WaterNoise(
                        p * 0.19
                        + float2(time * 0.025, -time * 0.018)
                    );

                float waterBlend =
                    saturate(
                        depthFactor
                        + (broadVariation - 0.5) * 0.065
                        + waves.z * 0.025
                    );

                float3 waterColor =
                    lerp(
                        lerp(float3(0.0338, 0.162, 0.191), _ShallowColor.rgb, 0.20),
                        lerp(float3(0.0218, 0.131, 0.1645), _DeepColor.rgb, 0.20),
                        waterBlend
                    );

                float sunlight =
                    saturate(dot(N, sunDirection));

                float shelf = exp2(-approximateDepth * 1.15);
                waterColor += float3(0.009, 0.212, 0.171) * shelf * broadVariation * (1.0 - 0.77 * night);
                waterColor *= (0.79 + 0.21 * sunlight * shadow)
                            * lerp(float3(1.0, 1.0, 1.0), float3(0.37, 0.53, 0.75), night);

                float horizon =
                    pow(1.0 - saturate(abs(R.y)), 3.4);

                float sunFacing =
                    saturate(
                        dot(
                            normalize(float3(R.x, 0.001, R.z)),
                            normalize(float3(
                                sunDirection.x,
                                0.001,
                                sunDirection.z
                            ))
                        )
                    );

                float sunset =
                    pow(sunFacing, 4.0);

                float3 sky =
                    lerp(
                        _SkyReflectColor.rgb * 0.72,
                        _SkyReflectColor.rgb * 1.12,
                        saturate(R.y * 0.8 + 0.2)
                    );

                float3 horizonColor =
                    lerp(
                        _SkyReflectColor.rgb * 1.15,
                        _HorizonColor.rgb,
                        0.29 + 0.71 * sunset
                    );

                float3 reflection = lerp(sky, horizonColor, horizon);
                float dusk = 1.0 - smoothstep(0.05, 0.52, abs(sunDirection.y));
                reflection += _HorizonColor.rgb * dusk * sunset * horizon * 0.42;

                // WHY: Clear weather sets ground wetness to zero, but the sea still reflects.
                float sheen = lerp(0.92, 1.0, saturate(_Wetness));
                float reflectionWeight = saturate((0.045 + fresnel * 0.95) * sheen);

                float3 color =
                    lerp(waterColor, reflection, reflectionWeight);

                float reflectedSun =
                    saturate(dot(R, sunDirection));

                float sharpExponent = lerp(135.0, 930.0, detailFade);
                float sharpSun = pow(reflectedSun, sharpExponent);
                float broadSun = pow(reflectedSun, 92.0) + 0.31 * pow(reflectedSun, 14.0);

                float glitter =
                    WaterNoise(
                        RotateWater(p * 7.4)
                        + float2(time * 0.85, time * 0.31)
                    );

                float shimmer =
                    lerp(0.45, smoothstep(0.28, 0.84, glitter), detailFade);

                float sunPath =
                    pow(sunFacing, 18.0)
                    * pow(1.0 - saturate(abs(R.y - sunDirection.y)), 7.0);

                float grazing =
                    pow(1.0 - NoV, 1.65);

                float specular =
                    sharpSun * (0.22 + shimmer * 0.60)
                    + broadSun * 0.22
                    + sunPath * grazing * shimmer * 0.16;

                float3 glintTint = lerp(_SunSpecColor.rgb, float3(0.68, 1.03, 1.80), night);
                color += glintTint
                    * specular
                    * sheen
                    * shadow
                    * sunPower
                    * smoothstep(-0.12, 0.16, sunDirection.y);

                float2 foamWarp =
                    WaterWarp(p * 1.1, time * 0.79);

                float foamNoiseA =
                    WaterNoise(
                        p * 2.35
                        + foamWarp
                        + float2(time * 0.18, -time * 0.11)
                    );

                float foamNoiseB =
                    WaterNoise(
                        RotateWater(p * 5.7)
                        - foamWarp
                        + float2(-time * 0.24, time * 0.19)
                    );

                float foamNoise = lerp(0.5, foamNoiseA * 0.68 + foamNoiseB * 0.32,
                                       1.0 - smoothstep(0.18, 0.78, footprint));
                float surge = 0.082 * sin(time * 1.8 + broadVariation * 8.0)
                            + waves.z * 0.11;
                float edgeAA = clamp(fwidth(approximateDepth) * 0.52, 0.012, 0.12);
                float wash = max(0.0, approximateDepth + (foamNoise - 0.5) * 0.13 - surge * 0.3);
                float shore = 1.0 - smoothstep(0.025, 0.48 + surge, wash);
                float contact = 1.0 - smoothstep(0.018, 0.082 + edgeAA, wash);
                float crest = 1.0 - smoothstep(0.014, 0.048 + edgeAA, abs(wash - 0.245 - surge));
                float lace = smoothstep(0.37, 0.67, foamNoise + waves.z * 0.11);
                float foam = saturate(contact * 0.89 + (shore * 0.61 + crest * 0.78) * lace);

                float foamSparkle =
                    smoothstep(0.75, 0.93, foamNoiseB)
                    * shore * detailFade;

                float3 foamColor =
                    _FoamColor.rgb
                    * (0.76 + 0.24 * shadow)
                    * (1.0 - 0.76 * saturate(_SanctuaryNight));

                color = lerp(color, foamColor, foam);

                color += foamColor
                    * foamSparkle
                    * (0.24 + 0.46 * shimmer);

                float absorption =
                    1.0 - exp2(-thickness * 1.3);

                float alpha =
                    (1.0 - _Transparency)
                    * lerp(0.34, 1.0, absorption);

                alpha = lerp(
                    alpha,
                    1.0 - _Transparency * 0.25,
                    fresnel * sheen
                );

                alpha = lerp(
                    alpha,
                    0.95,
                    foam
                );

                float intersectionFade =
                    smoothstep(0.0, 0.016, thickness);

                alpha *= intersectionFade;

                color = CoastalFog(color, input.positionCS, positionWS);

                return half4(
                    max(color, 0.0),
                    saturate(alpha)
                );
            }

            ENDHLSL
        }
    }

    FallBack Off
}
