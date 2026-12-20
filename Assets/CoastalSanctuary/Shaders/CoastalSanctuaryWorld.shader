Shader "CoastalSanctuary/SanctuaryWorldLit"
{
    Properties
    {
        _MatKind ("Material Kind", Float) = 0
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _DirectAtlas ("Direct GI Atlas", 2D) = "gray" {}
        _IndirectAtlas ("Indirect GI Atlas", 2D) = "black" {}
        _HasGI ("Has Baked GI Atlas", Float) = 1
        _ZFlip ("GLB Z Flip Sign", Float) = -1
        _Wetness ("Wetness", Range(0,1)) = 0.58
        _LampPower ("Lamp Power", Range(0,4)) = 1.45
        _BounceGain ("Bounce Gain", Range(0,4)) = 1.48
        _WindStrength ("Wind Strength", Range(0,2)) = 0.45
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
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_DirectAtlas);
        SAMPLER(sampler_DirectAtlas);
        TEXTURE2D(_IndirectAtlas);
        SAMPLER(sampler_IndirectAtlas);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _MatKind;
            float _HasGI;
            float _ZFlip;
            float _Wetness;
            float _LampPower;
            float _BounceGain;
            float _WindStrength;
            float _Cull;
        CBUFFER_END

        float Hash21(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        float ValueNoise(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = Hash21(i);
            float b = Hash21(i + float2(1.0, 0.0));
            float c = Hash21(i + float2(0.0, 1.0));
            float d = Hash21(i + float2(1.0, 1.0));
            return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
        }

        float3 DecodeHDR(float3 x)
        {
            float3 sq = x * x;
            return sq / max(1.0 - sq, 0.004);
        }

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float4 color      : COLOR;
            float2 uv0        : TEXCOORD0;
            float2 uv1        : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 color      : COLOR;
                float2 uv1        : TEXCOORD2;
                half fogFactor    : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                if (abs(_MatKind - 5.0) < 0.25)
                {
                    float sway = sin(_Time.y * 1.45 + posWS.y * 0.75 + posWS.x * 0.55) * 0.085 * _WindStrength;
                    posWS.x += sway;
                    posWS.z += sway * 0.4;
                }

                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                o.uv1 = input.uv1;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 wp = input.positionWS;
                float3 N = normalize(input.normalWS * (facing < 0.0 ? -1.0 : 1.0));
                float3 V = GetWorldSpaceNormalizeViewDir(wp);
                float NoV = max(0.0, dot(N, V));

                float3 albedo = saturate(input.color.rgb * _BaseColor.rgb);
                if (dot(albedo, float3(1, 1, 1)) < 0.001)
                    albedo = _BaseColor.rgb;

                float4 shadowCoord = TransformWorldToShadowCoord(wp);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                float NoL = saturate(dot(N, L));
                float shadowAtten = lerp(0.28, 1.0, mainLight.shadowAttenuation);

                // Emissive lanterns, beacons, and Rift crystals.
                if (abs(_MatKind - 3.0) < 0.25)
                {
                    float tintWarm = smoothstep(0.02, 0.26, albedo.r - albedo.b);
                    float grain = 0.85 + 0.15 * ValueNoise(wp.xz * 8.0 + wp.y * 4.0);
                    float3 glowTint = lerp(float3(1.45, 2.05, 2.85), float3(2.85, 1.65, 0.92) * _LampPower, tintWarm);
                    float3 emissive = albedo * glowTint * grain;
                    emissive = MixFog(emissive, input.fogFactor);
                    return half4(emissive, 1.0);
                }

                // Baked Afterlight 5-bounce GI sampling (matching transport.ts).
                float threeZ = wp.z * _ZFlip;
                bool isDeck = (abs(_MatKind - 6.0) < 0.25) && (abs(wp.y) < 0.14) && (N.y > 0.90)
                    && (abs(wp.x) < 31.5) && (threeZ > -38.0) && (threeZ < 26.0);
                bool hasChart = (_HasGI > 0.5) && ((input.uv1.x >= 0.0 && input.uv1.y >= 0.0) || isDeck);

                float openSky = 0.65 + 0.35 * saturate(N.y * 0.5 + 0.5);
                float lampPool = 0.0;
                float3 bakedBounce = float3(0.0, 0.0, 0.0);

                if (hasChart)
                {
                    float2 sampleUV = isDeck
                        ? float2(0.0, 0.5) + float2(wp.x + 32.0, threeZ + 38.0) / float2(64.0, 128.0)
                        : input.uv1 * float2(1.0, 0.5);
                    sampleUV = clamp(sampleUV, float2(0.001, 0.001), float2(0.999, 0.999));
                    // WHY: PNG was written top-down matching Three.js DataTexture(flipY=false), so flip V once here.
                    float2 atlasUV = float2(sampleUV.x, 1.0 - sampleUV.y);
                    float4 dSamp = SAMPLE_TEXTURE2D(_DirectAtlas, sampler_DirectAtlas, atlasUV);
                    float4 iSamp = SAMPLE_TEXTURE2D(_IndirectAtlas, sampler_IndirectAtlas, atlasUV);
                    openSky = saturate(dSamp.r * 1.15);
                    lampPool = min(1.75, dSamp.g * dSamp.g / max(1.0 - dSamp.g * dSamp.g, 0.004));
                    float3 indRGB = DecodeHDR(iSamp.rgb);
                    float indSun = iSamp.a * iSamp.a / max(1.0 - iSamp.a * iSamp.a, 0.004);
                    bakedBounce = (indRGB + indSun * float3(0.95, 0.72, 0.52)) * _BounceGain * 0.42;
                }

                float crevice = 1.0 - smoothstep(0.06, 0.72, openSky);
                float3 sh = max(SampleSH(N), float3(0.05, 0.07, 0.12));
                float3 coolShadow = float3(0.14, 0.21, 0.34);
                float3 twilightAmb = lerp(coolShadow, sh * 1.12, 0.58) * (0.24 + 0.76 * openSky);
                float3 lampLight = float3(1.0, 0.44, 0.13) * _LampPower * lampPool * 0.85;

                // Material-specific Afterlight surface micro-detail.
                float roughness = 0.78;
                float metallic = 0.0;
                float3 specColor = float3(0.04, 0.04, 0.04);

                if (abs(_MatKind - 0.0) < 0.25) // Stone
                {
                    float grain = 0.88 + 0.22 * ValueNoise(wp.xz * 3.2 + wp.y * 2.1);
                    albedo *= grain;
                    roughness = 0.76;
                }
                else if (abs(_MatKind - 1.0) < 0.25) // Bronze
                {
                    metallic = 0.72;
                    roughness = 0.30;
                    specColor = lerp(float3(0.04, 0.04, 0.04), albedo * 1.15, 0.82);
                    float sheen = pow(max(0.0, dot(N, H)), 42.0) * shadowAtten;
                    lampLight += albedo * sheen * mainLight.color * 1.35;
                }
                else if (abs(_MatKind - 2.0) < 0.25) // Wood
                {
                    float fiber = 0.86 + 0.24 * ValueNoise(float2(wp.x * 9.0 + wp.z * 9.0, wp.y * 2.0));
                    albedo *= fiber;
                    roughness = 0.62;
                }
                else if (abs(_MatKind - 5.0) < 0.25) // Foliage & Blossoms
                {
                    float petal = ValueNoise((wp.xz + wp.y * 0.61) * 10.0);
                    albedo *= 0.82 + 0.28 * ValueNoise(wp.xz * 3.5 + wp.y * 2.0) + 0.14 * smoothstep(0.55, 0.78, petal);
                    float backLit = pow(saturate(dot(-L, V)), 2.2) * 0.45;
                    lampLight += albedo * mainLight.color * backLit * (0.4 + 0.6 * openSky);
                    roughness = 0.84;
                }
                else if (abs(_MatKind - 6.0) < 0.25) // Wet plaza & café paving tiles
                {
                    float2 tileUV = wp.xz * 0.78;
                    float2 cell = abs(frac(tileUV) - 0.5);
                    float mortar = smoothstep(0.455, 0.485, max(cell.x, cell.y));
                    float puddleNoise = ValueNoise(wp.xz * 0.28 + float2(3.1, 7.4));
                    float puddle = smoothstep(0.42, 0.68, puddleNoise) * _Wetness * (1.0 - mortar) * step(0.85, N.y);
                    float tileVar = 0.90 + 0.16 * Hash21(floor(tileUV));
                    albedo *= lerp(tileVar, 0.72, mortar);
                    albedo *= lerp(1.0, 0.74, puddle);
                    roughness = lerp(0.68, 0.12, puddle);

                    // Grazing reflection of warm dusk horizon & skylight inside puddles (breaks at mortar!).
                    float3 R = reflect(-V, N);
                    float skyMix = smoothstep(0.0, 0.45, R.y);
                    float3 envRefl = lerp(float3(0.52, 0.36, 0.38), float3(0.16, 0.27, 0.45), skyMix);
                    float fresnel = pow(1.0 - NoV, 3.6);
                    lampLight += envRefl * fresnel * puddle * 0.85;
                    lampLight += float3(1.0, 0.56, 0.24) * puddle * lampPool * 0.38 * (0.4 + 0.6 * fresnel);
                }
                else if (abs(_MatKind - 7.0) < 0.25) // Stratified coastal cliffs & headlands
                {
                    float n1 = ValueNoise(float2((wp.x + wp.z) * 0.055, wp.y * 0.16));
                    float n2 = ValueNoise(float2(wp.x * 0.14 - wp.z * 0.12, wp.y * 0.42 + n1 * 1.4));
                    float strata = 0.84 + 0.16 * n1 + 0.08 * n2;
                    float heightFade = smoothstep(-2.0, 28.0, wp.y);
                    float dampLine = smoothstep(2.0, -1.5, wp.y);
                    albedo *= strata * lerp(0.86, 1.06, heightFade) * lerp(1.0, 0.56, dampLine);
                    roughness = lerp(0.92, 0.38, dampLine);
                }

                float3 diffuse = albedo * (1.0 - metallic * 0.72);
                float3 direct = diffuse * mainLight.color * NoL * shadowAtten * 0.95;

                // Subtle specular highlight
                float specPow = lerp(8.0, 96.0, 1.0 - roughness);
                float spec = pow(max(0.0, dot(N, H)), specPow) * (1.0 - roughness) * 0.45 * shadowAtten;
                direct += specColor * spec * mainLight.color + spec * mainLight.color * (1.0 - roughness) * 0.32;

                // Additional realtime landmark PointLights
                float3 addLights = float3(0, 0, 0);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light al = GetAdditionalLight(lightIndex, wp, half4(1, 1, 1, 1));
                        float aNoL = saturate(dot(N, al.direction));
                        float aAtten = al.distanceAttenuation * al.shadowAttenuation;
                        addLights += diffuse * al.color * (aNoL * 0.85 + 0.15) * aAtten * 0.65;
                    LIGHT_LOOP_END
                #endif

                float3 indirect = diffuse * (twilightAmb + bakedBounce) * (1.0 - 0.22 * crevice) + diffuse * lampLight;
                float3 color = direct + indirect + addLights;
                color = MixFog(color, input.fogFactor);
                return half4(max(color, 0.0), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull [_Cull]
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            float3 _LightDirection;
            float3 _LightPosition;

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDir = normalize(_LightPosition - posWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normalWS, lightDir));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE * posCS.w);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE * posCS.w);
                #endif
                return posCS;
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
