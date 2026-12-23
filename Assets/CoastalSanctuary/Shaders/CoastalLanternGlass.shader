Shader "CoastalSanctuary/LanternGlass"
{
    Properties
    {
        [Header(Filament)]
        _CoreTint ("Cream filament", Color) = (1, 0.964706, 0.839216, 1)
        _HoneyTint ("Honey diffuser", Color) = (0.949020, 0.603922, 0.219608, 1)
        _BronzeTint ("Smoked edges", Color) = (0.352941, 0.152941, 0.043137, 1)
        _Intensity ("Peak luminance (nits)", Range(500, 6000)) = 3400
        _Flicker ("Breathing amplitude", Range(0, 0.06)) = 0.045
        [Header(Frosted Glass)]
        _SkyTint ("Twilight reflection", Color) = (0.63, 0.79, 1, 1)
        _Frost ("Grain", Range(0, 0.15)) = 0.085
        _Pane ("Single pane center and half height", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="HDRenderPipeline" }
        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode"="ForwardOnly" }
            Cull Back
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 4.5
            #pragma require cubearray
            #pragma vertex vert
            #pragma fragment frag
            #include "CoastalHDRP.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreTint, _HoneyTint, _BronzeTint, _SkyTint, _Pane;
                float _Intensity, _Flicker, _Frost;
            CBUFFER_END
            float _SanctuaryLampPower;
            float _SanctuaryReducedMotion;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 pane : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 bulb : TEXCOORD2;
                float breath : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = CoastalObjectToWorld(v.positionOS);
                o.positionCS = CoastalWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);

                // WHY: One café draw contains many lamps. UV3 carries each pane's center and negative half height.
                float4 pane = v.pane.w < 0.0 ? float4(v.pane.xyz, -v.pane.w) : _Pane;
                float3 center = CoastalObjectToWorld(pane.xyz);
                float3 delta = o.positionWS - center;
                float height = (v.positionOS.y - pane.y) / max(pane.w, 1e-5);
                o.bulb = float3(SafeNormalize(float3(delta.xz, 0.0)).xy, height);
                if (pane.w <= 0.0)
                {
                    o.bulb = float3(o.normalWS.xz, clamp(o.normalWS.y * 2.5, -1.0, 1.0));
                    center = o.positionWS;
                }

                float phase = dot(center, float3(2.37, 4.11, 1.73));
                float wave = 0.64 * sin(1.73 * _Time.y + phase)
                           + 0.36 * sin(2.81 * _Time.y - phase * 1.43);
                o.breath = 1.0 + wave * clamp(_Flicker, 0.0, 0.06) * (1.0 - saturate(_SanctuaryReducedMotion));
                return o;
            }

            float FrostHash(float2 p)
            {
                float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float FrostNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = smoothstep(0.0, 1.0, frac(p));
                float a = lerp(FrostHash(cell), FrostHash(cell + float2(1, 0)), f.x);
                float b = lerp(FrostHash(cell + float2(0, 1)), FrostHash(cell + 1.0), f.x);
                float footprint = max(length(ddx(p)), length(ddy(p)));
                return (lerp(a, b, f.y) - 0.5) * (1.0 - smoothstep(0.55, 1.45, footprint));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = SafeNormalize(i.normalWS);
                float3 v = CoastalViewDir(i.positionWS);
                float grazing = 1.0 - saturate(dot(n, v));
                float rim = grazing * grazing * grazing * grazing;
                float2 radial = SafeNormalize(float3(i.bulb.xy, 0.0)).xy;
                float side = abs(dot(radial, SafeNormalize(float3(v.z, -v.x, 0.0)).xy));
                float cap = abs(i.bulb.z);
                float smoke = max(smoothstep(0.53, 1.0, cap), smoothstep(0.61, 1.0, side));
                float filament = exp2(-46.0 * side * side) * (1.0 - smoothstep(0.23, 0.68, cap));
                float halo = exp2(-4.1 * side * side - 2.8 * cap * cap);
                float3 glow = lerp(_HoneyTint.rgb, _CoreTint.rgb, 0.45 * halo + 0.55 * filament);
                glow *= 0.34 + 0.35 * halo + 0.31 * filament;
                glow = lerp(glow, _BronzeTint.rgb * 0.54, smoke);

                float2 grainUV = i.positionWS.xy + i.positionWS.z * float2(0.69, -0.78);
                float frost = 1.0 + _Frost * FrostNoise(grainUV * 430.0);
                float schedule = 0.48 + 0.52 * saturate(_SanctuaryLampPower);
                float3 color = glow * (_Intensity * GetCurrentExposureMultiplier() * schedule * i.breath * frost);
                color += _SkyTint.rgb * rim * (0.32 + 0.36 * saturate(reflect(-v, n).y));
                float alpha = 0.78 + 0.16 * halo + 0.05 * rim;
                return half4(CoastalFog(color, i.positionCS, i.positionWS), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
