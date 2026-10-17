// Flat ground markers: attack telegraphs (filling disc), target rings, quest pins, blob shadows.
// _Mode: 0 = telegraph disc with fill, 1 = selection ring, 2 = soft blob shadow.
Shader "DragonCompanion/GroundMarker"
{
    Properties
    {
        _Color ("Colour", Color) = (1,0.3,0.2,0.6)
        _FillColor ("Fill Colour", Color) = (1,0.5,0.3,0.6)
        _Fill ("Fill", Range(0,1)) = 0
        _Mode ("Mode", Float) = 0
        _Thickness ("Ring Thickness", Range(0.01,0.5)) = 0.08
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _FillColor;
                float _Fill;
                float _Mode;
                float _Thickness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                if (_Mode > 1.5)
                {
                    float a = saturate(1.0 - r);
                    a = a * a * (3.0 - 2.0 * a);
                    return half4(_Color.rgb, _Color.a * a);
                }
                float edge = 1.0 - smoothstep(0.96, 1.0, r);
                float ring = smoothstep(1.0 - _Thickness - 0.03, 1.0 - _Thickness, r) * edge;
                if (_Mode > 0.5)
                {
                    float pulse = 0.75 + 0.25 * sin(_Time.y * 5.0);
                    return half4(_Color.rgb, _Color.a * ring * pulse);
                }
                float inner = edge * (1.0 - ring);
                float filled = step(r, _Fill) * inner;
                float front = smoothstep(_Fill - 0.06, _Fill, r) * step(r, _Fill) * inner;
                float4 c = _Color * ring + _Color * 0.25 * inner;
                c = lerp(c, _FillColor, filled * 0.85);
                c.rgb += front * 0.6;
                c.a = max(c.a, front * 0.9);
                return half4(c.rgb, saturate(c.a));
            }
            ENDHLSL
        }
    }
}
