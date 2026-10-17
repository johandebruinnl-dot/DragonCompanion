// Procedural painted fantasy sky: saturated zenith, warm sun-side horizon glow, sun disc + halo,
// puffy clouds lit from the sun side with bright edges, and a soft sea of clouds below the horizon.
Shader "DragonCompanion/Sky"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.24,0.52,0.92,1)
        _HorizonColor ("Horizon", Color) = (0.78,0.90,1.0,1)
        _HorizonWarm ("Sun-side horizon glow (a = strength)", Color) = (1.0,0.82,0.6,0.6)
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
                float4 _ZenithColor, _HorizonColor, _HorizonWarm, _GroundColor, _SunColor, _SunDir, _CloudColor, _CloudShade;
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
                float3 sd = normalize(_SunDir.xyz);
                float sunDot = dot(d, sd);
                float s01 = saturate(sunDot);

                // Gradient with a luminous band just above the horizon, warmer on the sun side.
                float3 col = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(saturate(h), 0.5));
                float band = exp(-abs(h) * 7.0);
                float sunSide = pow(saturate(sunDot * 0.5 + 0.5), 2.5);
                col = lerp(col, _HorizonWarm.rgb, band * sunSide * _HorizonWarm.a);
                col += _HorizonColor.rgb * band * 0.08;
                if (h < 0.0) col = lerp(col, _GroundColor.rgb, pow(saturate(-h), 0.45));

                // Sun disc, halo and wide glow.
                col += _SunColor.rgb * (smoothstep(0.9993, 0.9997, sunDot) * 5.0 + pow(s01, 64.0) * 0.55 + pow(s01, 8.0) * 0.22);

                // Upper clouds: two samples (one nudged towards the sun) give a lit side and a shaded side.
                float t = _Time.y * 0.004;
                float2 cuv = d.xz / (abs(d.y) + 0.16);
                float3 cp = float3(cuv * 1.15 + t, t * 2.0);
                float c = fbm(cp);
                float cs = fbm(cp + float3(sd.x, 0.0, sd.z) * 0.09);
                float cover = smoothstep(1.0 - _CloudCover, 1.0 - _CloudCover + 0.16, c);
                float lightAmt = saturate((c - cs) * 7.0 + 0.55);
                float3 cloudCol = lerp(_CloudShade.rgb, _CloudColor.rgb, smoothstep(0.2, 0.8, lightAmt));
                float edge = saturate(1.0 - abs(cover * 2.0 - 1.0)); // thin rim where cover is partial
                cloudCol += _SunColor.rgb * (edge * 0.45 + pow(s01, 5.0) * 0.4) * (0.5 + 0.5 * lightAmt);
                cloudCol = lerp(cloudCol, _HorizonColor.rgb, band * 0.35); // distant clouds melt into haze
                float upperMask = smoothstep(0.0, 0.22, h);
                col = lerp(col, cloudCol, cover * upperMask * 0.9);

                // Sea of clouds below the islands.
                float sc = fbm(float3(cuv * 0.7 - t, 3.0));
                float seaCover = smoothstep(0.4, 0.6, sc);
                float seaLit = saturate((sc - fbm(float3(cuv * 0.7 - t + float2(sd.x, sd.z) * 0.12, 3.0))) * 6.0 + 0.5);
                float3 seaCol = lerp(_CloudShade.rgb, float3(1.0, 1.0, 1.0), seaLit);
                seaCol += _SunColor.rgb * pow(s01, 4.0) * 0.25;
                seaCol = lerp(seaCol, _HorizonColor.rgb, saturate(1.0 - (-h) * 4.0) * 0.5);
                float lowerMask = smoothstep(-0.02, -0.22, h);
                col = lerp(col, seaCol, seaCover * lowerMask * 0.94);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
