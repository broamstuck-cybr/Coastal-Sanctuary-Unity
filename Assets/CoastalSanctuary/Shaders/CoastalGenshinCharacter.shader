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
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "UniversalMaterialType" = "Lit"
        }

        LOD 350

        HLSLINCLUDE

        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        TEXTURE2D(_EmissionMap);
        SAMPLER(sampler_EmissionMap);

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
            return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv)
                * _BaseColor;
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

        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull [_Cull]
            ZWrite On
            ZTest LEqual
            Blend One Zero

            HLSLPROGRAM

            #pragma target 3.5
            #pragma vertex CharacterVertex
            #pragma fragment CharacterFragment

            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            struct CharacterVaryings
            {
                float4 positionCS     : SV_POSITION;
                float3 positionWS     : TEXCOORD0;
                half3 normalWS        : TEXCOORD1;
                half4 tangentWS       : TEXCOORD2;
                float2 uv             : TEXCOORD3;
                half fogFactor        : TEXCOORD4;
                half3 vertexLighting  : TEXCOORD5;

                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CharacterVaryings CharacterVertex(CharacterAttributes input)
            {
                CharacterVaryings output = (CharacterVaryings)0;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs positionInputs =
                    GetVertexPositionInputs(input.positionOS.xyz);

                VertexNormalInputs normalInputs =
                    GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = normalInputs.normalWS;

                output.tangentWS = half4(
                    normalInputs.tangentWS,
                    input.tangentOS.w * GetOddNegativeScale()
                );

                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);

                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    output.vertexLighting =
                        VertexLighting(positionInputs.positionWS, normalInputs.normalWS);
                #endif

                return output;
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

                float cheekWrap =
                    cheek * sideLight * 0.24;

                float roundedFace =
                    saturate(facePlane + cheekWrap + 0.08);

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
                    lerp(geometric, roundedFace, 0.88 * facialRegion);

                return AnimeStep(
                    lighting,
                    _ShadowThreshold - 0.045,
                    max(_ShadowSmooth, 0.115)
                );
            }

            float3 SkinDiffuse(
                float3 albedo,
                float lighting,
                float visibility)
            {
                float3 peachFloor = float3(0.68, 0.34, 0.31);

                float3 warmShadow = max(
                    _ShadowColor.rgb,
                    peachFloor
                );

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

                float primary =
                    StrandLobe(strand, N, H, shift, 105.0);

                float secondary =
                    StrandLobe(strand, N, H, shift - 0.31, 48.0);

                float viewBand =
                    dot(N, V) + dot(N, headUp) * 0.24;

                float crown =
                    smoothstep(0.30, 0.62, viewBand)
                    * (1.0 - smoothstep(0.91, 1.18, viewBand));

                float breaks =
                    0.78 + 0.22 * sin(uv.x * 93.0 + uv.y * 8.0);

                float lightGate =
                    smoothstep(-0.28, 0.38, dot(N, L));

                float3 highlightTint =
                    _HairSpecColor.rgb
                    * lerp(float3(1.0, 1.0, 1.0), sqrt(saturate(albedo)), 0.32);

                float ribbon =
                    primary * 0.85 + secondary * 0.36;

                ribbon *= lerp(0.46, 1.0, crown) * breaks;

                return highlightTint * ribbon
                    * lightGate * lerp(0.16, 1.0, visibility);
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
                Light light,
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
                clip(baseSample.a - _Cutoff);

                float3 albedo = max(baseSample.rgb, 0.0);

                float faceSign =
                    IS_FRONT_VFACE(facing, 1.0, -1.0);

                float3 N =
                    SafeDirection(input.normalWS, float3(0,1,0))
                    * faceSign;

                float3 V =
                    GetWorldSpaceNormalizeViewDir(input.positionWS);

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

                float4 shadowCoord;

                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    shadowCoord = ComputeScreenPos(
                        TransformWorldToHClip(input.positionWS)
                    );
                #else
                    shadowCoord =
                        TransformWorldToShadowCoord(input.positionWS);
                #endif

                Light mainLight = GetMainLight(shadowCoord);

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
                float3 ambient = CompressPeak(max(SampleSH(N), 0.0), 0.12, 0.28);
                float3 fill = float3(0.42, 0.47, 0.60) + ambient * 0.55;
                float toon = AnimeStep(halfLambert, _ShadowThreshold, _ShadowSmooth);
                float lit = toon * visibility;
                float wrap = saturate(0.5 + 0.5 * dot(N, headUp));
                float3 illumination = fill * (0.76 + 0.24 * wrap)
                    + directColor * lit * (0.24 + 0.36 * saturate(NoL));
                float3 shadowTint = lerp(_ShadowColor.rgb, float3(1,1,1), lit);

                float rim =
                    pow(saturate(1.0 - NoV), max(_RimPower, 0.1));

                float rimDirectional =
                    0.48 + 0.52 * saturate(NoL * 0.5 + 0.5);

                float3 rimLight =
                    _RimColor.rgb * _RimStrength
                    * rim * rimDirectional;

                float mode = _SurfaceMode;

                float3 color = 0.0;

                UNITY_BRANCH
                if (mode < 0.5)
                {
                    float faceLight =
                        FaceLighting(N, L, headForward, headUp, headRight);

                    float3 skin =
                        SkinDiffuse(albedo, faceLight, visibility);

                    float3 skinIllumination = float3(0.55, 0.52, 0.54) + ambient * 0.42
                        + directColor * (0.46 * faceLight * visibility);
                    float blush = (1.0 - saturate(abs(NoL) * 1.65)) * (1.0 - NoV * 0.55);
                    color = skin * skinIllumination
                        + albedo * float3(0.085, 0.022, 0.014) * blush * sunPower;

                    float softRim =
                        pow(saturate(1.0 - NoV), _RimPower * 0.78);

                    color += _RimColor.rgb * softRim
                        * _RimStrength * 0.64;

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
                    float paleDamp = lerp(0.59, 0.29, silver);
                    float3 lavender = lerp(float3(0.52,0.50,0.74), float3(0.77,0.81,1.00), wrap);
                    shadowTint = lerp(shadowTint, lavender, silver * (1.0 - lit) * 0.76);

                    color = albedo * shadowTint * illumination * lerp(1.0, 0.81, silver);

                    color += HairHighlights(
                        albedo,
                        N,
                        V,
                        L,
                        strand,
                        headUp,
                        input.uv,
                        visibility
                    ) * directColor * paleDamp;

                    float crown =
                        smoothstep(-0.30, 0.65, dot(N, headUp));

                    float crispRim =
                        smoothstep(0.10, 0.64, rim);

                    color += (rimLight * 0.52
                        + _RimColor.rgb * crispRim
                        * _RimStrength * (0.34 + crown * 0.52)) * lerp(1.0, 0.26, smoothstep(0.45, 0.86, hairLum));

                    float halo = pow(saturate(1.0 - NoV), 3.0) * saturate(-dot(V, L));
                    color += _HairSpecColor.rgb * halo * sunPower * visibility * 0.16;
                }
                else if (mode < 2.5)
                {
                    float softLight =
                        0.78 + 0.22 * halfLambert;

                    float3 eyeIllumination =
                        lerp(
                            float3(1.0, 1.0, 1.0),
                            illumination,
                            0.32
                        );

                    float luminance =
                        dot(albedo, float3(0.2126, 0.7152, 0.0722));

                    float3 vivid =
                        max(lerp(luminance.xxx, albedo, 1.12), 0.0);

                    color = vivid * softLight * eyeIllumination;

                    color *= lerp(
                        lerp(_ShadowColor.rgb, float3(1,1,1), 0.65),
                        float3(1,1,1),
                        visibility
                    );

                    float eyeMask =
                        smoothstep(0.018, 0.14, luminance);

                    color += EyeCatchlights(
                        N,
                        V,
                        L,
                        headRight,
                        headUp,
                        input.uv
                    ) * eyeMask;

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
                    float clothPaleDamp = lerp(1.0, 0.26, ivory);
                    float3 skyFold = lerp(float3(0.34,0.44,0.74), float3(0.58,0.74,0.98), wrap);
                    clothRamp = lerp(clothRamp, skyFold, ivory * (1.0 - lit) * 0.74);

                    color = albedo * clothRamp * illumination * lerp(1.0, 0.71, ivory);

                    float velvet =
                        pow(1.0 - NoV, 2.35)
                        * (0.28 + 0.72 * halfLambert);

                    float3 sheenTint =
                        lerp(
                            _RimColor.rgb,
                            sqrt(saturate(albedo)),
                            0.36
                        );

                    color += sheenTint * velvet
                        * _RimStrength * 0.55 * clothPaleDamp;

                    color += rimLight * 0.36 * clothPaleDamp;

                    color += SilkGlint(input.uv, N, H)
                        * float3(0.88, 0.94, 1.0)
                        * visibility * directColor * 0.48 * clothPaleDamp;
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
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalWS = N;
                    inputData.viewDirectionWS = V;
                    inputData.normalizedScreenSpaceUV =
                        GetNormalizedScreenSpaceUV(input.positionCS);

                    #if USE_CLUSTER_LIGHT_LOOP
                        UNITY_LOOP
                        for (uint lightIndex = 0u;
                             lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS);
                             ++lightIndex)
                        {
                            CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK

                            Light additional =
                                GetAdditionalLight(
                                    lightIndex,
                                    input.positionWS,
                                    half4(1,1,1,1)
                                );

                            localLight += EvaluateAdditionalLight(
                                additional, N, V, albedo, mode
                            );
                        }
                    #endif

                    uint pixelLightCount = GetAdditionalLightsCount();

                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light additional =
                            GetAdditionalLight(
                                lightIndex,
                                input.positionWS,
                                half4(1,1,1,1)
                            );

                        localLight += EvaluateAdditionalLight(
                            additional, N, V, albedo, mode
                        );
                    LIGHT_LOOP_END
                #endif

                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    localLight += input.vertexLighting * albedo * 0.35;
                #endif

                float3 emission =
                    SAMPLE_TEXTURE2D(
                        _EmissionMap,
                        sampler_EmissionMap,
                        input.uv
                    ).rgb * _EmissionColor.rgb;

                bool fabricOrHair = (mode > 0.5 && mode < 1.5) || (mode > 2.5 && mode < 3.5);
                color += CompressPeak(localLight, 0.045, fabricOrHair ? 0.13 : 0.24);
                color += emission;
                if (fabricOrHair)
                    color = CompressPeak(color, 0.38, 0.69);
                else if (mode < 0.5)
                    color = CompressPeak(color, 0.46, 0.82);
                color = MixFog(color, input.fogFactor);

                return half4(max(color, 0.0), 1.0);
            }

            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend One Zero

            HLSLPROGRAM

            #pragma target 3.5
            #pragma vertex OutlineVertex
            #pragma fragment OutlineFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            struct OutlineVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half fogFactor    : TEXCOORD1;

                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            OutlineVaryings OutlineVertex(CharacterAttributes input)
            {
                OutlineVaryings output = (OutlineVaryings)0;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS =
                    TransformObjectToWorld(input.positionOS.xyz);

                float3 normalWS =
                    TransformObjectToWorldNormal(input.normalOS);

                float3 normalVS =
                    TransformWorldToViewDir(normalWS, true);

                float4 positionCS =
                    TransformWorldToHClip(positionWS);

                float2 projectedNormal =
                    mul((float3x3)UNITY_MATRIX_P, normalVS).xy;

                float2 screenSize =
                    max(_ScaledScreenParams.xy, float2(1.0, 1.0));

                float2 pixelDirection =
                    projectedNormal * screenSize;

                pixelDirection *= rsqrt(
                    max(dot(pixelDirection, pixelDirection), 1e-6)
                );

                float distanceToCamera =
                    distance(positionWS, GetCameraPositionWS());

                float distanceScale =
                    lerp(
                        0.72,
                        1.09,
                        smoothstep(0.75, 8.0, distanceToCamera)
                    );

                float resolutionScale =
                    clamp(screenSize.y / 1080.0, 0.72, 1.65);

                float width =
                    min(_OutlineWidth * distanceScale * resolutionScale, 4.5);

                float2 ndcOffset =
                    pixelDirection * (2.0 * width / screenSize);

                positionCS.xy += ndcOffset * positionCS.w;

                #if UNITY_REVERSED_Z
                    positionCS.z -= 0.000015 * positionCS.w;
                #else
                    positionCS.z += 0.000015 * positionCS.w;
                #endif

                output.positionCS = positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(positionCS.z);

                return output;
            }

            half4 OutlineFragment(OutlineVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                clip(_OutlineWidth - 0.001);

                half4 baseSample = SampleCharacterBase(input.uv);
                clip(baseSample.a - _Cutoff);

                float3 tinted =
                    baseSample.rgb * _OutlineColor.rgb;

                float3 inkFloor =
                    float3(0.013, 0.007, 0.018)
                    + _OutlineColor.rgb * 0.045;

                float3 ink =
                    max(tinted, inkFloor);

                ink = MixFog(ink, input.fogFactor);

                return half4(ink, 1.0);
            }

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

            HLSLPROGRAM

            #pragma target 3.5
            #pragma vertex CharacterShadowVertex
            #pragma fragment CharacterShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;

                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            ShadowVaryings CharacterShadowVertex(CharacterAttributes input)
            {
                ShadowVaryings output = (ShadowVaryings)0;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS =
                    TransformObjectToWorld(input.positionOS.xyz);

                float3 normalWS =
                    TransformObjectToWorldNormal(input.normalOS);

                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDirectionWS =
                        normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                float3 biasedPositionWS =
                    ApplyShadowBias(positionWS, normalWS, lightDirectionWS);

                float4 positionCS =
                    TransformWorldToHClip(biasedPositionWS);

                #if UNITY_REVERSED_Z
                    positionCS.z = min(
                        positionCS.z,
                        UNITY_NEAR_CLIP_VALUE * positionCS.w
                    );
                #else
                    positionCS.z = max(
                        positionCS.z,
                        UNITY_NEAR_CLIP_VALUE * positionCS.w
                    );
                #endif

                output.positionCS = positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);

                return output;
            }

            half4 CharacterShadowFragment(ShadowVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half alpha = SampleCharacterBase(input.uv).a;
                clip(alpha - _Cutoff);

                return 0;
            }

            ENDHLSL
        }
    }

    FallBack Off
}
