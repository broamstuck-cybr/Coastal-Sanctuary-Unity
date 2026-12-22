Shader "CoastalSanctuary/GenshinCharacter"
{
    Properties
    {
        [Header(Albedo)]
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1,1,1,1)

        [Enum(SkinFace,0,HairAniso,1,EyesStarlight,2,SilkCloth,3,GoldMetal,4)]
        _SurfaceMode ("Surface Mode", Float) = 3

        [Header(Anime Shadows)]
        _ShadowColor ("Shadow Tint", Color) = (0.78,0.67,0.82,1)
        _ShadowThreshold ("Shadow Threshold", Range(0,1)) = 0.48
        _ShadowSmooth ("Shadow Feather", Range(0.005,0.5)) = 0.085

        [Header(Rim Lighting)]
        [HDR] _RimColor ("Rim Color", Color) = (0.76,0.89,1,1)
        _RimPower ("Rim Power", Range(0.5,10)) = 3.5
        _RimStrength ("Rim Strength", Range(0,3)) = 0.35

        [Header(Hair and Metal)]
        [HDR] _HairSpecColor ("Hair Highlight", Color) = (1,0.88,0.76,1)
        _HairSpecShift ("Hair Highlight Shift", Range(-1,1)) = 0.12
        _MetalRoughness ("Metal Roughness", Range(0.04,1)) = 0.28

        [Header(Outline)]
        _OutlineColor ("Outline Tint", Color) = (0.42,0.31,0.43,1)
        _OutlineWidth ("Outline Width Pixels", Range(0,5)) = 1.35

        [Header(Head Orientation)]
        _FaceForward ("Face Forward WS", Vector) = (0,0,1,0)
        _FaceUp ("Face Up WS", Vector) = (0,1,0,0)

        [Header(Emission)]
        [NoScaleOffset] _EmissionMap ("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission Color", Color) = (0,0,0,1)

        [Header(Rendering)]
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.01
        [Enum(UnityEngine.Rendering.CullMode)]
        _Cull ("Cull Mode", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "HDRenderPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        LOD 350

        HLSLINCLUDE

        #include "CoastalHDRP.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        TEXTURE2D(_EmissionMap);
        SAMPLER(sampler_EmissionMap);
        float _SanctuaryNight;
        float _SanctuaryCloud;

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float4 _ShadowColor;
            float4 _RimColor;
            float4 _HairSpecColor;
            float4 _OutlineColor;
            float4 _FaceForward;
            float4 _FaceUp;
            float4 _EmissionColor;

            float _SurfaceMode;
            float _ShadowThreshold;
            float _ShadowSmooth;
            float _RimPower;
            float _RimStrength;
            float _HairSpecShift;
            float _MetalRoughness;
            float _OutlineWidth;
            float _Cutoff;
            float _Cull;
        CBUFFER_END

        struct CharacterAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float4 tangentOS  : TANGENT;
            float2 uv         : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float3 SafeDirection(float3 value, float3 fallback)
        {
            float lengthSq = dot(value, value);
            return lengthSq > 1e-7
                ? value * rsqrt(max(lengthSq, 1e-7))
                : fallback;
        }

        half4 SampleCharacterBase(float2 uv)
        {
            half4 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
            // WHY: Reclassifying a converted VRM as opaque resets its cutout. Reject low-alpha fringe in all passes.
            clip(texel.a - (_Cutoff > 0.0 ? max(_Cutoff, 0.12) : 0.0));
            return texel;
        }

        float AnimeStep(float value, float threshold, float feather)
        {
            float width = max(feather, 0.001);
            return smoothstep(threshold - width, threshold + width, value);
        }

        float CharacterHash(float2 p)
        {
            float3 p3 = frac(float3(p.xyx) * 0.1031);
            p3 += dot(p3, p3.yzx + 33.33);
            return frac((p3.x + p3.y) * p3.z);
        }

        struct CharacterVaryings
        {
            float4 positionCS     : SV_POSITION;
            float3 positionWS     : TEXCOORD0;
            half3 normalWS        : TEXCOORD1;
            half4 tangentWS       : TEXCOORD2;
            float2 uv             : TEXCOORD3;

            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        CharacterVaryings CharacterVertex(CharacterAttributes input)
        {
            CharacterVaryings output = (CharacterVaryings)0;

            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);


            output.positionWS = CoastalObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.tangentWS = half4(
                TransformObjectToWorldDir(input.tangentOS.xyz, false),
                input.tangentOS.w * GetOddNegativeScale()
            );
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            return output;
        }

        float4 CharacterDepth(CharacterVaryings input,
            FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            SampleCharacterBase(input.uv);
            float signN = IS_FRONT_VFACE(face, 1.0, -1.0);
            float roughness = _SurfaceMode > 3.5 ? _MetalRoughness : 0.62;
            return CoastalNormalBuffer(signN * input.normalWS, roughness);
        }

        float FaceLighting(
            float3 N,
            float3 L,
            float3 headForward,
            float3 headUp,
            float3 headRight)
        {
            float vertical = dot(L, headUp);

            float3 horizontalLight =
                L - headUp * vertical;

            float horizontalLength = length(horizontalLight);

            horizontalLight = SafeDirection(
                horizontalLight,
                headForward
            );

            float forwardLight =
                dot(headForward, horizontalLight);

            float sideLight =
                dot(headRight, horizontalLight);

            float cheek =
                clamp(dot(N, headRight), -0.75, 0.75);

            float facePlane =
                0.5 + 0.5 * forwardLight;

            // WHY: VRM faces lack a shadow distance map. Mirror a soft cheek threshold around the head axis.
            float cheekThreshold = 0.43 - 0.19 * cheek * sideLight;
            float roundedFace = saturate(facePlane + 0.5 - cheekThreshold);

            float overhead =
                saturate(0.53 + vertical * 0.38);

            roundedFace = lerp(
                overhead,
                roundedFace,
                saturate(horizontalLength * 2.4)
            );

            float geometric =
                saturate(dot(N, L) * 0.5 + 0.5);

            float facialRegion =
                smoothstep(-0.12, 0.65, dot(N, headForward));

            float lighting =
                lerp(geometric, roundedFace, 0.96 * facialRegion);

            return AnimeStep(
                lighting,
                _ShadowThreshold - 0.045,
                max(_ShadowSmooth, 0.21)
            );
        }

        float3 SkinDiffuse(
            float3 albedo,
            float lighting,
            float visibility)
        {
            float3 peachFloor = float3(0.98, 0.775, 0.705);

            float3 warmShadow = lerp(peachFloor, saturate(_ShadowColor.rgb), 0.20);

            float lit = lighting * lerp(0.18, 1.0, visibility);

            float shoulder =
                4.0 * lighting * (1.0 - lighting);

            float3 tint = lerp(
                warmShadow,
                float3(1.0, 1.0, 1.0),
                lit
            );

            tint += float3(0.095, 0.020, 0.012)
                * shoulder * (1.0 - lit * 0.5);

            return albedo * tint;
        }

        float StrandLobe(
            float3 strand,
            float3 N,
            float3 H,
            float shift,
            float exponent)
        {
            float3 shifted =
                SafeDirection(strand + N * shift, strand);

            float tangentHalf =
                clamp(dot(shifted, H), -1.0, 1.0);

            float sinTheta =
                sqrt(saturate(1.0 - tangentHalf * tangentHalf));

            float directional =
                smoothstep(-0.85, 0.05, tangentHalf);

            return pow(saturate(sinTheta), exponent)
                * directional;
        }

        float3 HairHighlights(
            float3 albedo,
            float3 N,
            float3 V,
            float3 L,
            float3 strand,
            float3 headUp,
            float2 uv,
            float visibility)
        {
            float3 H = SafeDirection(V + L, V);

            float strandVariation =
                sin(uv.y * 31.0 + uv.x * 5.0) * 0.026
                + sin(uv.y * 11.0 - uv.x * 9.0) * 0.035;

            float shift = _HairSpecShift + strandVariation;

            // WHY: The sky keeps both ribbons visible when the sun moves behind the head.
            float3 skyHalf = SafeDirection(V + headUp * 0.54, V);
            float key = smoothstep(-0.35, 0.52, dot(N, L)) * visibility;
            float3 bandHalf = SafeDirection(lerp(skyHalf, H, key * 0.82), skyHalf);
            float primary = StrandLobe(strand, N, bandHalf, shift, 112.0);
            float secondary = StrandLobe(strand, N, bandHalf, shift - 0.34, 48.0);

            float viewBand =
                dot(N, V) + dot(N, headUp) * 0.24;

            float crown =
                smoothstep(0.30, 0.62, viewBand)
                * (1.0 - smoothstep(0.91, 1.18, viewBand));

            float phase = uv.x * 93.0 + uv.y * 8.0;
            float breaks = 0.84 + 0.16 * sin(phase) * (1.0 - smoothstep(0.6, 2.8, fwidth(phase)));

            float3 highlightTint =
                _HairSpecColor.rgb
                * lerp(float3(1.0, 1.0, 1.0), sqrt(saturate(albedo)), 0.32);

            float gloss = primary * 0.46 + smoothstep(0.38, 0.84, primary) * 0.39;
            float3 cool = lerp(highlightTint, float3(0.68, 0.82, 1.0), 0.45);
            return (highlightTint * gloss + cool * secondary * 0.36)
                * lerp(0.54, 1.0, crown) * breaks * lerp(0.68, 1.0, key);
        }

        float StarShape(float2 p, float radius)
        {
            p = abs(p) / max(radius, 0.0001);

            float crossShape =
                min(p.x * 5.0 + p.y, p.y * 5.0 + p.x);

            float diamond =
                (p.x + p.y) * 0.82;

            float shape =
                max(crossShape, diamond);

            return 1.0 - smoothstep(0.76, 1.0, shape);
        }

        float3 EyeCatchlights(
            float3 N,
            float3 V,
            float3 L,
            float3 headRight,
            float3 headUp,
            float2 uv)
        {
            float3 H = SafeDirection(V + L, V);

            float2 eyePlane = float2(
                dot(N - V, headRight),
                dot(N - V, headUp)
            );

            float2 movement = float2(
                dot(H, headRight),
                dot(H, headUp)
            ) * 0.24;

            float2 uvDetail = float2(
                frac(uv.x * 2.0) - 0.5,
                frac(uv.y) - 0.5
            );

            float2 p =
                eyePlane + uvDetail * 0.16 - movement;

            float2 starPosition =
                p - float2(-0.095, 0.115);

            float2 circlePosition =
                p - float2(0.115, -0.075);

            float star =
                StarShape(starPosition, 0.105);

            float circle =
                1.0 - smoothstep(
                    0.027,
                    0.042,
                    length(circlePosition)
                );

            float lens =
                pow(saturate(dot(N, H)), 128.0);

            float lensSecondary =
                pow(saturate(dot(N, H)), 32.0);

            return float3(1.0, 0.97, 0.89)
                    * (star * 1.3 + lens * 0.65)
                + float3(0.62, 0.87, 1.0)
                    * (circle * 0.95 + lensSecondary * 0.16);
        }

        float SilkGlint(float2 uv, float3 N, float3 H)
        {
            float2 grid = uv * float2(145.0, 185.0);
            float2 cell = floor(grid);
            float2 localUV = frac(grid) - 0.5;

            float seed = CharacterHash(cell);

            float density = smoothstep(0.962, 0.995, seed);

            float sparkle =
                1.0 - smoothstep(0.025, 0.15, length(localUV));

            float antiAlias =
                1.0 - smoothstep(
                    0.35,
                    1.4,
                    max(fwidth(grid.x), fwidth(grid.y))
                );

            float reflected =
                pow(saturate(dot(N, H)), 24.0);

            return sparkle * density * antiAlias * reflected;
        }

        float3 GoldHighlights(
            float3 albedo,
            float3 N,
            float3 V,
            float3 L,
            float3 T,
            float3 B,
            float visibility)
        {
            float3 H = SafeDirection(L + V, V);

            float roughness =
                clamp(_MetalRoughness, 0.04, 1.0);

            float NoH = saturate(dot(N, H));
            float NoV = saturate(dot(N, V));
            float NoL = saturate(dot(N, L));

            float exponent =
                lerp(240.0, 12.0, roughness);

            float sharp =
                pow(NoH, exponent);

            float tangentHalf = dot(T, H);
            float bitangentHalf = dot(B, H);

            float brushed =
                exp2(
                    -(tangentHalf * tangentHalf * 95.0
                    + bitangentHalf * bitangentHalf * 18.0)
                    / max(roughness * 2.0, 0.15)
                );

            brushed *= smoothstep(0.0, 0.55, NoH);

            float3 gold =
                lerp(float3(1.0, 0.56, 0.14), albedo, 0.42);

            float fresnel =
                pow(1.0 - NoV, 4.0);

            float3 metalTint =
                lerp(gold, float3(1.0, 0.93, 0.72), fresnel);

            return metalTint
                * (sharp * 1.65 + brushed * 0.72)
                * smoothstep(0.0, 0.32, NoL)
                * lerp(0.12, 1.0, visibility);
        }

        float3 EvaluateAdditionalLight(
            CoastalLight light,
            float3 N,
            float3 V,
            float3 albedo,
            float mode)
        {
            float3 L = light.direction;

            float attenuation =
                light.distanceAttenuation
                * light.shadowAttenuation;

            float NoL =
                saturate(dot(N, L) * 0.5 + 0.5);

            float diffuse =
                AnimeStep(
                    NoL,
                    _ShadowThreshold,
                    max(_ShadowSmooth, 0.10)
                );

            float3 H =
                SafeDirection(V + L, V);

            float specular =
                pow(saturate(dot(N, H)), 48.0);

            float intensity =
                mode < 0.5 ? 0.30 :
                mode < 1.5 ? 0.44 :
                mode < 2.5 ? 0.20 :
                mode < 3.5 ? 0.38 : 0.58;

            float specStrength =
                mode > 3.5 ? 0.65 :
                mode > 0.5 && mode < 1.5 ? 0.20 : 0.065;

            float3 contribution =
                albedo * diffuse * intensity
                + specular * specStrength;

            return contribution
                * light.color
                * attenuation;
        }

        // WHY: A shared scale preserves the hue of lit strands as RGB approaches the bloom threshold.
        float3 CompressPeak(float3 rgb, float knee, float ceiling)
        {
            float peak = max(rgb.r, max(rgb.g, rgb.b));
            float over = max(0.0, peak - knee);
            float width = ceiling - knee;
            return rgb * (1.0 - over * rcp(width + over) * over / max(peak, 1e-5));
        }

        half4 CharacterFragment(
            CharacterVaryings input,
            FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC
        ) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

            half4 baseSample = SampleCharacterBase(input.uv);

            float3 albedo = max(baseSample.rgb, 0.0);

            float faceSign =
                IS_FRONT_VFACE(facing, 1.0, -1.0);

            float3 N =
                SafeDirection(input.normalWS, float3(0,1,0))
                * faceSign;

            float3 V =
                CoastalViewDir(input.positionWS);

            float3 headUp =
                SafeDirection(_FaceUp.xyz, float3(0,1,0));

            float3 headForward =
                SafeDirection(
                    _FaceForward.xyz
                    - headUp * dot(_FaceForward.xyz, headUp),
                    float3(0,0,1)
                );

            float3 headRight =
                SafeDirection(
                    cross(headUp, headForward),
                    float3(1,0,0)
                );

            headForward =
                SafeDirection(cross(headRight, headUp), headForward);

            float3 fallbackTangent =
                SafeDirection(
                    cross(
                        abs(N.y) < 0.99
                            ? float3(0,1,0)
                            : float3(0,0,1),
                        N
                    ),
                    float3(1,0,0)
                );

            float3 T =
                SafeDirection(
                    input.tangentWS.xyz
                    - N * dot(input.tangentWS.xyz, N),
                    fallbackTangent
                );

            float tangentSign =
                input.tangentWS.w < 0.0 ? -1.0 : 1.0;

            float3 B =
                SafeDirection(cross(N, T), headUp)
                * tangentSign;


            CoastalLight mainLight = CoastalSun(input.positionCS.xy, input.positionWS, N);
            float ao = CoastalAO(input.positionCS.xy);

            float3 L =
                SafeDirection(mainLight.direction, headUp);

            float3 H =
                SafeDirection(L + V, V);

            float NoV = saturate(dot(N, V));
            float NoL = dot(N, L);
            float halfLambert = saturate(NoL * 0.5 + 0.5);

            float visibility =
                saturate(mainLight.shadowAttenuation);

            float3 sunlight = mainLight.color * mainLight.distanceAttenuation;
            float sunPeak = max(sunlight.r, max(sunlight.g, sunlight.b));
            float sunPower = sunPeak / (sunPeak + 0.85);
            float3 sunTint = lerp(float3(1,1,1), sunlight / max(sunPeak, 0.001), 0.38);
            float3 directColor = sunTint * sunPower;
            float3 ambient = CompressPeak(max(EvaluateAmbientProbe(N) * GetCurrentExposureMultiplier(), 0.0), 0.12, 0.28);
            float3 fill = float3(0.42, 0.47, 0.60) + ambient * 0.55;
            float toon = AnimeStep(halfLambert, _ShadowThreshold, _ShadowSmooth);
            float lit = toon * visibility;
            float wrap = saturate(0.5 + 0.5 * dot(N, headUp));
            float3 illumination = fill * (0.76 + 0.24 * wrap)
                + directColor * lit * (0.24 + 0.36 * saturate(NoL));
            float3 shadowTint = lerp(_ShadowColor.rgb, float3(1,1,1), lit);

            float rim = pow(saturate(1.0 - NoV), max(_RimPower, 0.1));
            float backlight = pow(saturate(dot(-L, V)), 3.0);
            float clearSky = (1.0 - saturate(_SanctuaryNight)) * (1.0 - smoothstep(0.44, 0.97, _SanctuaryCloud));
            float lowSun = 1.0 - smoothstep(0.38, 0.73, L.y);
            float sunEdge = (0.34 + 0.66 * backlight) * lowSun * sunPower * clearSky * lerp(0.55, 1.0, visibility);
            float rimUp = smoothstep(-0.25, 0.65, N.y);
            float warmSide = smoothstep(-0.45, 0.75, NoL + 0.25 * N.y);
            float3 rimTint = lerp(_RimColor.rgb, float3(1.0, 0.60, 0.21), lowSun * clearSky);
            float3 rimLight = rimTint * _RimStrength * rim * (0.32 + 0.68 * rimUp) * (0.48 + 0.52 * halfLambert);

            float mode = _SurfaceMode;
            float skinWeight = mode < 0.5 ? 1.0 : 0.0;
            float3 skyFill = lerp(float3(0.59, 0.52, 0.65), float3(0.78, 0.78, 0.92), wrap);
            skyFill *= 1.0 - 0.17 * saturate(_SanctuaryNight);

            float3 color = 0.0;

            UNITY_BRANCH
            if (mode < 0.5)
            {
                float faceLight =
                    FaceLighting(N, L, headForward, headUp, headRight);

                float faceVis = lerp(0.78, 1.0, visibility);
                float3 skin =
                    SkinDiffuse(albedo, faceLight, faceVis);

                float backWrap = backlight * (1.0 - NoV);
                float3 transmission = float3(0.20, 0.046, 0.023)
                    * saturate(backWrap + 0.42 * (1.0 - abs(NoL))) * sunPower
                    * lerp(0.28, 1.0, faceVis);
                float3 skinIllumination = transmission + float3(0.84, 0.79, 0.78) + ambient * 0.48
                    + directColor * (0.42 * faceLight * faceVis);
                float blush = (1.0 - saturate(abs(NoL) * 1.65)) * (1.0 - NoV * 0.55);
                color = skin * skinIllumination
                    + albedo * float3(0.085, 0.022, 0.014) * blush * sunPower;

                float softRim =
                    pow(saturate(1.0 - NoV), _RimPower * 0.78);

                color += rimTint * softRim * _RimStrength * 0.40;

                color += albedo * float3(0.035, 0.012, 0.008)
                    * (1.0 - faceLight);
            }
            else if (mode < 1.5)
            {
                float3 verticalStrand =
                    SafeDirection(
                        headUp - N * dot(headUp, N),
                        B
                    );

                float3 uvStrand =
                    dot(B, verticalStrand) < 0.0 ? -B : B;

                float3 strand =
                    SafeDirection(
                        lerp(verticalStrand, uvStrand, 0.64),
                        verticalStrand
                    );

                float hairLum = dot(albedo, float3(0.299, 0.587, 0.114));
                float silver = smoothstep(0.32, 0.78, hairLum);
                float paleDamp = lerp(0.60, 0.42, silver);

                color = albedo * max(shadowTint * illumination, skyFill * 0.83);

                color += HairHighlights(
                    albedo,
                    N,
                    V,
                    L,
                    strand,
                    headUp,
                    input.uv,
                    visibility
                ) * (directColor * 0.68 + 0.48) * paleDamp;

                float crown =
                    smoothstep(-0.30, 0.65, dot(N, headUp));

                float crispRim =
                    smoothstep(0.10, 0.64, rim);

                color += (rimLight * 0.52
                    + rimTint * crispRim
                    * _RimStrength * (0.34 + crown * 0.52)) * lerp(1.0, 0.52, silver);

            }
            else if (mode < 2.5)
            {
                float softLight =
                    0.95 + 0.12 * halfLambert;

                float3 eyeIllumination =
                    lerp(
                        float3(1.0, 1.0, 1.0),
                        illumination,
                        0.13
                    );

                float luminance =
                    dot(albedo, float3(0.2126, 0.7152, 0.0722));

                float3 vivid =
                    max(lerp(luminance.xxx, albedo, 1.12), 0.0);

                color = vivid * softLight * eyeIllumination;

                float eyeMask =
                    smoothstep(0.018, 0.14, luminance);

                float iris = eyeMask * (1.0 - smoothstep(0.50, 0.82, luminance));
                float upperLid = smoothstep(-0.15, 0.38, dot(N, headUp));
                float lensEdge = pow(1.0 - NoV, 2.0);
                float sapphire = smoothstep(0.03, 0.28, albedo.b - albedo.r);
                color *= 1.0 - iris * (0.19 * upperLid + 0.32 * lensEdge);
                color += float3(0.015, 0.13, 0.26) * sapphire * iris * (1.0 - upperLid * 0.65);
                color += sqrt(saturate(vivid)) * float3(0.065, 0.19, 0.24)
                    * iris * (1.0 - upperLid) * (1.0 - lensEdge);
                color += EyeCatchlights(
                    N,
                    V,
                    L,
                    headRight,
                    headUp,
                    input.uv
                ) * (iris + 0.12 * eyeMask);

                color += rimLight * 0.22;
            }
            else if (mode < 3.5)
            {
                float midtone =
                    AnimeStep(
                        halfLambert,
                        _ShadowThreshold + 0.22,
                        _ShadowSmooth * 0.85
                    );

                float3 clothRamp =
                    lerp(
                        _ShadowColor.rgb,
                        float3(0.93, 0.945, 0.975),
                        lit
                    );

                clothRamp = lerp(
                    clothRamp,
                    float3(1.03, 1.015, 1.0),
                    midtone * visibility
                );

                float clothLum = dot(albedo, float3(0.299, 0.587, 0.114));
                float ivory = smoothstep(0.35, 0.82, clothLum);
                float clothPaleDamp = lerp(1.0, 0.48, ivory);

                // WHY: A hard ambient floor erased the shading between adjacent white pleats.
                float fold = smoothstep(-0.52, 0.65, NoL) * lerp(0.52, 1.0, visibility);
                float3 clothFill = skyFill * (0.73 + 0.12 * ivory + 0.22 * fold);
                float3 clothLight = lerp(clothFill, illumination, 0.38);
                color = albedo * clothLight * lerp(clothRamp, 1.0, 0.56);

                float velvet =
                    pow(1.0 - NoV, 1.65)
                    * (0.28 + 0.72 * halfLambert);

                float3 sheenTint =
                    lerp(
                        rimTint,
                        sqrt(saturate(albedo)),
                        0.36
                    );

                float warp = exp2(-48.0 * Sq(dot(T, H)) - 10.0 * Sq(dot(B, H)))
                    * smoothstep(0.0, 0.65, dot(N, H));
                float pleat = smoothstep(0.46, 0.90, NoV) * (1.0 - smoothstep(0.90, 1.0, NoV));
                float silk = warp * visibility * sunPower * 0.18 + pleat * (0.05 + 0.085 * fold);
                color += sheenTint * silk * clothPaleDamp;
                color += sheenTint * velvet
                    * _RimStrength * 0.55 * clothPaleDamp;

                color += rimLight * 0.36 * clothPaleDamp;

                color += SilkGlint(input.uv, N, H)
                    * float3(0.88, 0.94, 1.0)
                    * visibility * directColor * 0.48 * clothPaleDamp;

                // WHY: Alicia_body shares exposed arms and blue cloth in a single cloth-mode atlas.
                skinWeight = smoothstep(0.56, 0.90, albedo.r) * smoothstep(0.04, 0.14, albedo.r - albedo.b)
                    * smoothstep(0.24, 0.48, albedo.g) * (1.0 - smoothstep(0.14, 0.26, abs(albedo.g - albedo.b)));
                float3 wrappedSkin = albedo * (float3(0.75, 0.62, 0.65) + ambient * 0.46
                    + directColor * (0.39 * halfLambert * lerp(0.72, 1.0, visibility)));
                color = lerp(color, wrappedSkin, skinWeight);
            }
            else
            {
                float3 amberShadow =
                    max(_ShadowColor.rgb, float3(0.42, 0.16, 0.035));

                float3 metalRamp =
                    lerp(
                        amberShadow,
                        float3(1.0, 0.97, 0.90),
                        lit
                    );

                color =
                    albedo * metalRamp * illumination * 0.89;

                color += GoldHighlights(
                    albedo,
                    N,
                    V,
                    L,
                    T,
                    B,
                    visibility
                ) * directColor;

                color += albedo * float3(0.19, 0.072, 0.012)
                    * (1.0 - lit);

                color += rimLight * 1.18;
            }


            float3 localLight = 0.0;
            uint start, count;
            GetCountAndStart(CoastalPosition(input.positionCS, input.positionWS), LIGHTCATEGORY_PUNCTUAL, start, count);
            UNITY_LOOP
            for (uint i = 0; i < count; i++)
                localLight += EvaluateAdditionalLight(CoastalPunctual(start, i, input.positionWS), N, V, albedo, mode);

            float3 emission =
                SAMPLE_TEXTURE2D(
                    _EmissionMap,
                    sampler_EmissionMap,
                    input.uv
                ).rgb * _EmissionColor.rgb;

            bool fabricOrHair = (mode > 0.5 && mode < 1.5) || (mode > 2.5 && mode < 3.5);
            color += CompressPeak(localLight, 0.045, fabricOrHair ? 0.13 : 0.24);

            float crease = saturate(1.0 - ao);
            float underFold = saturate(-dot(N, headUp));
            float cavity = saturate(crease * (fabricOrHair ? 1.18 : 0.94) + underFold * crease * 0.42);
            cavity *= (1.0 - 0.68 * skinWeight) * (mode < 2.5 ? 0.40 : mode < 3.5 ? 0.64 : 1.0);
            color *= lerp(float3(1,1,1), float3(0.43, 0.36, 0.56), cavity);
            float ink = smoothstep(0.97 - 0.065 * _OutlineWidth, 1.0, 1.0 - NoV);
            color *= lerp(float3(1,1,1), _OutlineColor.rgb, ink * saturate(_OutlineWidth) * 0.39 * (1.0 - 0.76 * skinWeight));
            color += emission;
            // WHY: Compress the sunset rim with the base so white satin holds its highlight detail.
            float edge = smoothstep(0.09, 0.51, rim) * sunEdge * (0.46 + 0.54 * rimUp) * (0.52 + 0.48 * warmSide);
            color += float3(1.0, 0.63, 0.25) * edge * _RimStrength * (fabricOrHair ? 2.55 : 0.90);
            if (fabricOrHair)
                color = CompressPeak(color, 0.64, 1.20);
            else if (mode < 0.5)
                color = CompressPeak(color, 0.70, 1.13);
            else if (mode < 2.5)
                color = CompressPeak(color, 0.86, 1.48);
            else
                color = CompressPeak(color, 0.62, 1.22);
            return half4(max(color, 0.0), 1.0);
        }

        ENDHLSL

        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode" = "ForwardOnly" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma require cubearray
            #pragma multi_compile_instancing
            #pragma vertex CharacterVertex
            #pragma fragment CharacterFragment
            #pragma multi_compile_fragment USE_FPTL_LIGHTLIST USE_CLUSTERED_LIGHTLIST
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthForwardOnly" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma require cubearray
            #pragma multi_compile_instancing
            #pragma vertex CharacterVertex
            #pragma fragment CharacterDepth
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual
            ColorMask 0
            ZClip [_ZClip]

            HLSLPROGRAM
            #pragma target 4.5
            #pragma require cubearray
            #pragma multi_compile_instancing
            #pragma vertex CharacterVertex
            #pragma fragment CharacterDepth
            ENDHLSL
        }
    }

    FallBack Off
}
