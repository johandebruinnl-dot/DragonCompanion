// Stylised animated water: fountain basins, ponds and waterfalls.
// _Flow.xy scrolls the ripple pattern (waterfalls use a strong downward flow on UV.y).
Shader "DragonCompanion/Water"
{
    Properties
    {
        _ShallowColor ("Shallow", Color) = (0.45,0.85,0.95,0.75)
        _DeepColor ("Deep", Color) = (0.10,0.45,0.75,0.9)
        _FoamColor ("Foam", Color) = (1,1,1,1)
        _Flow ("Flow (xy) Scale (z) Foam (w)", Vector) = (0.05,0.03,3,0.5)
        _Emission ("Emission", Float) = 0.15
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _FoamColor;
                float4 _Flow;
                float _Emission;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; float4 color : TEXCOORD3; float fog : TEXCOORD4; };

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p)
            {
                float2 i = floor(p); float2 f = frac(p);
                float a = hash21(i), b = hash21(i + float2(1,0)), c = hash21(i + float2(0,1)), d = hash21(i + float2(1,1));
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(a,b,u.x), lerp(c,d,u.x), u.y);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float t = _Time.y;
                ws.y += sin(t * 1.6 + ws.x * 1.3 + ws.z * 0.9) * 0.02;
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 uv = i.uv * _Flow.z;
                float n1 = vnoise(uv * 2.0 + _Flow.xy * t * 10.0);
                float n2 = vnoise(uv * 3.7 - _Flow.yx * t * 7.0 + 13.1);
                float ripple = (n1 + n2) * 0.5;
                float3 V = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                float3 N = normalize(i.normalWS + float3(ripple - 0.5, 0, n2 - 0.5) * 0.35);
                float fresnel = pow(1.0 - saturate(abs(dot(N, V))), 3.0);
                float4 col = lerp(_DeepColor, _ShallowColor, saturate(ripple * 1.3 - 0.1));
                Light ml = GetMainLight();
                float3 H = SafeNormalize(ml.direction + V);
                float spec = pow(saturate(dot(N, H)), 80.0) * 2.5;
                float foamLines = smoothstep(0.72, 0.8, ripple) * _Flow.w;
                // Vertex colour alpha < 1 marks basin edges: more foam there.
                float edgeFoam = saturate((0.42 - i.color.a) * 3.0) * (0.6 + 0.4 * n1);
                float foam = saturate(foamLines + edgeFoam);
                float3 rgb = col.rgb * (0.65 + 0.35 * ml.color) + fresnel * 0.22 + spec * ml.color;
                rgb = lerp(rgb, _FoamColor.rgb, foam);
                rgb += col.rgb * _Emission;
                float a = saturate(col.a + fresnel * 0.2 + foam * 0.5);
                rgb = MixFog(rgb, i.fog);
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }
}
