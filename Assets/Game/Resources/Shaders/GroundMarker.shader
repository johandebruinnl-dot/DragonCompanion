// Flat ground markers: attack telegraphs (filling disc), target rings, quest pins, blob shadows.
// _Mode: 0 = telegraph disc with fill, 1 = selection ring, 2 = soft blob shadow,
//        3 = line telegraph (fills from v = 0 to 1), 4 = cone telegraph (sector of _Angle degrees around +v).
Shader "DragonCompanion/GroundMarker"
{
    Properties
    {
        _Color ("Colour", Color) = (1,0.3,0.2,0.6)
        _FillColor ("Fill Colour", Color) = (1,0.5,0.3,0.6)
        _Fill ("Fill", Range(0,1)) = 0
        _Mode ("Mode", Float) = 0
        _Thickness ("Ring Thickness", Range(0.01,0.5)) = 0.08
        _Angle ("Cone Angle", Float) = 70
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
                float _Angle;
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

            half4 Shaped(float inside, float edgeDist, float progress)
            {
                // inside: 0/1 coverage, edgeDist: 0 at the outline growing inwards, progress: 0..1 along the attack.
                float ring = (1.0 - smoothstep(0.0, 0.05, edgeDist)) * inside;
                float inner = inside * (1.0 - ring);
                float filled = step(progress, _Fill) * inner;
                float front = smoothstep(_Fill - 0.06, _Fill, progress) * step(progress, _Fill) * inner;
                float4 c = _Color * ring + _Color * 0.25 * inner;
                c = lerp(c, _FillColor, filled * 0.85);
                c.rgb += front * 0.6;
                c.a = max(c.a, front * 0.9);
                return half4(c.rgb, saturate(c.a));
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (_Mode > 3.5)
                {
                    float2 q = i.uv * 2.0 - 1.0;
                    float rr = length(q);
                    float ang = degrees(abs(atan2(q.x, max(q.y, -1.0))));
                    float half_ = _Angle * 0.5;
                    float inside = step(rr, 1.0) * step(ang, half_);
                    float edge = min(1.0 - rr, radians(half_ - ang) * rr);
                    return Shaped(inside, max(edge, 0.0), rr);
                }
                if (_Mode > 2.5)
                {
                    float2 uv = i.uv;
                    float edge = min(min(uv.x, 1.0 - uv.x) * 0.5, min(uv.y, 1.0 - uv.y) * 0.5);
                    return Shaped(1.0, edge, uv.y);
                }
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
