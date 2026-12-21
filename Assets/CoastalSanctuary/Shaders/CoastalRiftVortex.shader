Shader "CoastalSanctuary/RiftVortex"
{
    Properties
    {
        _Intensity ("Intensity", Range(0.2, 3.0)) = 1.25
        _Speed ("Swirl Speed", Range(0.05, 1.5)) = 0.24
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="HDRenderPipeline" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode"="ForwardOnly" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma require cubearray
            #pragma vertex vert
            #pragma fragment frag
            #include "CoastalHDRP.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Intensity;
                float _Speed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float2 p = v.uv * 2.0 - 1.0;
                float r = saturate(length(p));
                float hollow = 1.0 - smoothstep(0.0, 1.0, r);
                float3 pos = v.positionOS.xyz;
                pos.z -= hollow * (0.95 + 0.05 * sin(10.0 * r - _Time.y * 1.17));
                o.positionWS = CoastalObjectToWorld(pos);
                o.positionCS = CoastalWorldToHClip(o.positionWS);
                o.uv = v.uv;
                return o;
            }

            float RiftHash(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float RiftNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(RiftHash(i), RiftHash(i + float2(1, 0)), f.x),
                    lerp(RiftHash(i + float2(0, 1)), RiftHash(i + 1.0), f.x),
                    f.y);
            }

            float RiftClouds(float2 p)
            {
                return RiftNoise(p) * 0.50
                     + RiftNoise(p * 2.34) * 0.26
                     + RiftNoise(p * 5.24) * 0.14
                     + RiftNoise(p * 11.1) * 0.065
                     + RiftNoise(p * 21.0) * 0.035;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                if (r > 1.02) discard;

                float tm = _Time.y * (_Speed / 0.215);
                float angle = tm * 0.215 + 5.7 * log(0.26 + r) + 0.21 * sin(7.3 * r - 0.7 * tm);
                float ca = cos(angle), sa = sin(angle);
                float2 arc = mul(float2x2(ca, sa, -sa, ca), p);

                float banks = RiftClouds(arc * 3.1 + 0.27);
                float2 eddy = float2(banks, RiftClouds(arc * 3.74 - 0.4)) - 0.5;
                float2 flow = arc + 0.117 * eddy;

                float depth = RiftClouds(flow * 4.7 + float2(3.1, 0.019 * tm));
                float filaments = RiftClouds(flow * float2(13.0, 21.0) + banks);
                float roll = sin(flow.x * 10.0 + depth * 8.0 + 1.3 * sin(arc.y * 8.2));
                float dust = pow(max(0.0, RiftNoise(flow * 83.0 + tm * 0.12)), 15.0);
                float density = smoothstep(0.36, 0.81, depth + 0.25 * roll + 0.19 * (filaments - 0.5));
                float rim = exp(-abs(r - 0.965 - 0.009 * roll) * 85.0);
                float lineWave = pow(0.5 + 0.5 * cos(20.0 * flow.x + 12.0 * filaments + 6.0 * depth), 9.0) * density;
                float furnace = exp(-r * 11.0);

                float3 c = lerp(float3(0.008, 0.022, 0.095), float3(0.028, 0.24, 0.48), density);
                c += float3(0.18, 0.065, 0.26) * smoothstep(0.17, 0.86, banks) * (1.0 - density);
                c += float3(0.025, 0.54, 0.72) * density * (0.22 + 1.25 * filaments);
                c += float3(0.24, 0.96, 1.22) * (lineWave * 0.46 + dust * 0.65 + 0.88 * rim);
                c += float3(0.02, 0.34, 0.46) * smoothstep(0.84, 1.0, r);
                c += float3(0.96, 1.95, 2.75) * furnace;

                float alpha = 1.0 - smoothstep(0.94, 1.0, r);
                return half4(CoastalFog(c * _Intensity, i.positionCS, i.positionWS), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
