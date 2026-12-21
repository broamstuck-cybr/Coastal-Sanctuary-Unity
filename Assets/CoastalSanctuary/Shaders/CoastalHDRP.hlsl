#ifndef COASTAL_HDRP_INCLUDED
#define COASTAL_HDRP_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/AmbientProbe.hlsl"
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/NormalBuffer.hlsl"

#define DIRECTIONAL_SHADOW_LOW
#define PUNCTUAL_SHADOW_LOW
#define AREA_SHADOW_LOW
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Lighting/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Lighting/LightLoop/LightLoopDef.hlsl"
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Lighting/AtmosphericScattering/AtmosphericScattering.hlsl"

// WHY: The art, wind, pool and GI coordinates are absolute. HDRP lighting and matrices are camera relative.
float3 CoastalObjectToWorld(float3 p) { return GetAbsolutePositionWS(TransformObjectToWorld(p)); }
float4 CoastalWorldToHClip(float3 p) { return TransformWorldToHClip(GetCameraRelativePositionWS(p)); }
float3 CoastalWorldToView(float3 p) { return TransformWorldToView(GetCameraRelativePositionWS(p)); }
float3 CoastalViewDir(float3 p) { return GetWorldSpaceNormalizeViewDir(GetCameraRelativePositionWS(p)); }

float2 GetNormalizedScreenSpaceUV(float4 p) { return p.xy * _ScreenSize.zw; }
float SampleSceneDepth(float2 uv) { return SampleCameraDepth(uv); }

float4 ComputeScreenPos(float4 p)
{
    return float4(0.5 * (p.xy * float2(1, _ProjectionParams.x) + p.w), p.zw);
}

PositionInputs CoastalPosition(float4 pixel, float3 world)
{
    float3 rws = GetCameraRelativePositionWS(world);
    return GetPositionInput(pixel.xy, _ScreenSize.zw, pixel.z, -TransformWorldToView(rws).z,
                            rws, uint2(pixel.xy) / GetTileSize());
}

// WHY: HDRP composites opaque fog once after forward rendering. Only transparents call this.
float3 CoastalFog(float3 color, float4 pixel, float3 world)
{
    float3 scattering, opacity;
    EvaluateAtmosphericScattering(CoastalPosition(pixel, world), CoastalViewDir(world), scattering, opacity);
    return color * (1.0 - opacity) + scattering;
}

float CoastalAO(float2 pixel)
{
    return 1.0 - saturate(LOAD_TEXTURE2D_X(_AmbientOcclusionTexture, uint2(pixel)).r);
}

float4 CoastalNormalBuffer(float3 normalWS, float roughness)
{
    NormalData data;
    data.normalWS = SafeNormalize(normalWS);
    data.perceptualRoughness = saturate(roughness);
    float4 packed;
    EncodeIntoNormalBuffer(data, packed);
    return packed;
}

struct CoastalLight
{
    float3 direction;
    float3 color;
    float distanceAttenuation;
    float shadowAttenuation;
};

CoastalLight CoastalSun()
{
    CoastalLight sun;
    sun.color = 0.0;
    sun.direction = float3(0, 1, 0);
    sun.distanceAttenuation = sun.shadowAttenuation = 1.0;
    if (_DirectionalLightCount > 0)
    {
        DirectionalLightData source = _DirectionalLightDatas[max(_DirectionalShadowIndex, 0)];
        sun.direction = -source.forward;
        sun.color = source.color * source.lightDimmer * GetCurrentExposureMultiplier();
    }
    return sun;
}

CoastalLight CoastalSun(float2 pixel, float3 world, float3 normalWS)
{
    CoastalLight sun = CoastalSun();
    if (_DirectionalShadowIndex >= 0)
    {
        DirectionalLightData source = _DirectionalLightDatas[_DirectionalShadowIndex];
        if (source.shadowIndex >= 0)
        {
            HDShadowContext context = InitShadowContext();
            float visibility = GetDirectionalShadowAttenuation(context, pixel,
                GetCameraRelativePositionWS(world), normalWS, source.shadowIndex, sun.direction);
            sun.shadowAttenuation = lerp(1.0, visibility, source.shadowDimmer);
        }
        if (source.contactShadowMask != 0)
        {
            uint mask;
            float fade;
            UnpackContactShadowData(LOAD_TEXTURE2D_X(_ContactShadowTexture, uint2(pixel)).x, fade, mask);
            if ((mask & uint(source.contactShadowMask)) != 0)
                sun.shadowAttenuation *= 1.0 - fade * _ContactShadowOpacity;
        }
    }
    return sun;
}

CoastalLight CoastalPunctual(uint start, uint index, float3 world)
{
    LightData source = FetchLight(start, index);
    float3 delta = source.positionRWS - GetCameraRelativePositionWS(world);
    float d2 = max(dot(delta, delta), 1e-5);
    float invD = rsqrt(d2);
    CoastalLight result;
    result.direction = delta * invD;
    result.color = source.color * source.lightDimmer * GetCurrentExposureMultiplier();
    result.distanceAttenuation = PunctualLightAttenuation(
        float4(d2 * invD, d2, invD, -dot(delta, source.forward)),
        source.rangeAttenuationScale, source.rangeAttenuationBias, source.angleScale, source.angleOffset);
    result.shadowAttenuation = 1.0;
    return result;
}
#endif
