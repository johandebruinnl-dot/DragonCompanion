// Procedural fairy-tale sky: vertical gradient, sun glow and drifting soft clouds.
Shader "DragonCompanion/Sky"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.24,0.52,0.92,1)
        _HorizonColor ("Horizon", Color) = (0.78,0.90,1.0,1)
        _GroundColor ("Below Horizon", Color) = (0.70,0.84,0.98,1)
        _SunColor ("Sun", Color) = (1.0,0.93,0.75,1)
        _SunDir ("Sun Direction", Vector) = (0.4,0.5,0.3,0)
        _CloudColor ("Clouds", Color) = (1,1,1,1)
        _CloudShade ("Cloud Shade", Color) = (0.72,0.80,0.95,1)
        _CloudCover ("Cloud Cover", Range(0,1)) = 0.5
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ZenithColor, _HorizonColor, _GroundColor, _SunColor, _SunDir, _CloudColor, _CloudShade;
                float _CloudCover;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            float hash31(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float noise3(float3 x)
            {
                float3 i = floor(x); float3 f = frac(x); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(hash31(i + float3(0,0,0)), hash31(i + float3(1,0,0)), f.x),
                                 lerp(hash31(i + float3(0,1,0)), hash31(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash31(i + float3(0,0,1)), hash31(i + float3(1,0,1)), f.x),
                                 lerp(hash31(i + float3(0,1,1)), hash31(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            float fbm(float3 p) { float s = 0, a = 0.5; for (int k = 0; k < 5; k++) { s += a * noise3(p); p *= 2.03; a *= 0.5; } return s; }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = d.y;
                float3 col = h > 0 ? lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(saturate(h), 0.55))
                                   : lerp(_HorizonColor.rgb, _GroundColor.rgb, pow(saturate(-h), 0.45));
                float3 sd = normalize(_SunDir.xyz);
                float sunDot = saturate(dot(d, sd));
                col += _SunColor.rgb * (pow(sunDot, 600.0) * 4.0 + pow(sunDot, 24.0) * 0.35 + pow(sunDot, 4.0) * 0.12);

                // Clouds on a virtual dome; also a soft cloud sea below the horizon.
                float t = _Time.y * 0.004;
                float2 cuv = d.xz / (abs(d.y) + 0.18);
                float c = fbm(float3(cuv * 1.3 + t, t * 2.0));
                float cover = smoothstep(1.0 - _CloudCover, 1.0 - _CloudCover + 0.25, c);
                float upperMask = smoothstep(0.0, 0.25, h);
                float lowerMask = smoothstep(-0.02, -0.25, h);
                float shade = saturate((c - 0.45) * 2.0);
                float3 cloudCol = lerp(_CloudColor.rgb, _CloudShade.rgb, shade * 0.6) + _SunColor.rgb * pow(sunDot, 8.0) * 0.3;
                col = lerp(col, cloudCol, cover * upperMask * 0.85);
                float seaCover = smoothstep(0.42, 0.62, fbm(float3(cuv * 0.7 - t, 3.0)));
                float seaShade = saturate((fbm(float3(cuv * 1.4 + 7.0, 1.0)) - 0.4) * 1.5);
                float3 seaCol = lerp(float3(1.0, 1.0, 1.0), _CloudShade.rgb, seaShade * 0.7);
                col = lerp(col, seaCol, seaCover * lowerMask * 0.92);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
