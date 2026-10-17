// Dragon egg shell for the hatching scene. Toon-lit like the rest of the world, plus glowing organic cracks:
//   UV0.x = distance (radians) to the nearest fragment border, UV0.y = order in which that spot cracks (0..1).
// _Crack (0..1) spreads the glowing lines from the crack origin; _Glow pulses the inner elemental light.
// Double sided: the inside of the shell is a soft cream that glows faintly.
Shader "DragonCompanion/Egg"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (1,1,1,1)
        _ShadeColor ("Shadow Tint", Color) = (0.62,0.66,0.86,1)
        _InsideColor ("Inside", Color) = (1,0.96,0.86,1)
        _CrackColor ("Crack Light", Color) = (1,0.9,0.5,1)
        _Crack ("Crack Progress", Range(0,1)) = 0
        _CrackWidth ("Crack Width", Range(0.005,0.2)) = 0.05
        _Glow ("Inner Glow", Range(0,4)) = 0
        _RimColor ("Rim", Color) = (1,1,1,0.4)
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    CBUFFER_START(UnityPerMaterial)
        float4 _BaseColor, _ShadeColor, _InsideColor, _CrackColor, _RimColor;
        float _Crack, _CrackWidth, _Glow;
    CBUFFER_END
    float4 _DC_AmbientSky;
    float4 _DC_AmbientGround;

    float CrackMask(float2 uv)
    {
        float aa = max(fwidth(uv.x), 0.0001);
        float edgeLine = 1.0 - smoothstep(_CrackWidth * 0.3, _CrackWidth * 0.3 + max(_CrackWidth * 0.7, aa * 1.5), uv.x);
        float revealed = saturate((_Crack * 1.12 - uv.y) * 18.0);
        return edgeLine * revealed;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float4 color : TEXCOORD2; float2 uv : TEXCOORD3; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 N = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float3 V = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                Light ml = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float hl = dot(N, ml.direction) * 0.5 + 0.5;
                float lit = smoothstep(0.42, 0.58, hl) * lerp(1.0, ml.shadowAttenuation, 0.85);
                float3 ambient = lerp(_DC_AmbientGround.rgb, _DC_AmbientSky.rgb, N.y * 0.5 + 0.5);
                float3 albedo = front ? i.color.rgb * _BaseColor.rgb : _InsideColor.rgb;
                float3 col = lerp(albedo * _ShadeColor.rgb * ambient * 1.3, albedo * (ml.color + ambient * 0.3), lit);
                float rim = pow(saturate(1.0 - dot(N, V)), 3.0);
                col += _RimColor.rgb * _RimColor.a * rim;
                // Elemental light glowing through the shell, strongest where it is about to crack.
                float crack = CrackMask(i.uv);
                float near = saturate((_Crack * 1.12 - i.uv.y) * 4.0) * (1.0 - smoothstep(0.0, 0.35, i.uv.x));
                col += _CrackColor.rgb * _Glow * (0.08 + near * 0.25);
                if (!front) col += _CrackColor.rgb * _Glow * 0.25;
                col = lerp(col, _CrackColor.rgb * (2.2 + _Glow * 1.5), crack);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            float4 vert(Attributes v) : SV_POSITION
            {
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, n, _LightDirection));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return cs;
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0.0); }
            ENDHLSL
        }
    }
    FallBack Off
}
