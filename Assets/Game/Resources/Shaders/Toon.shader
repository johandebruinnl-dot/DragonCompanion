// Dragon Companion — stylised toon shader for URP (Forward renderer).
// Vertex colour * base colour * texture, banded main light with soft cast shadows,
// hemisphere ambient (set globally by EnvironmentBuilder), rim light, emission,
// optional wind sway (weight in UV1.x) and an inverted-hull outline pass.
Shader "DragonCompanion/Toon"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (1,1,1,1)
        _BaseMap ("Base Map", 2D) = "white" {}
        _ShadeColor ("Shadow Tint", Color) = (0.62,0.66,0.86,1)
        _RampThreshold ("Ramp Threshold", Range(0,1)) = 0.5
        _RampSmooth ("Ramp Smoothness", Range(0.001,0.5)) = 0.07
        _RimColor ("Rim Colour", Color) = (1,1,1,0.35)
        _RimPower ("Rim Power", Range(0.5,8)) = 3.2
        _SpecColor ("Specular Colour", Color) = (1,1,1,0)
        _SpecSize ("Specular Size", Range(0.8,1)) = 0.96
        _EmissionColor ("Emission", Color) = (0,0,0,0)
        _OutlineColor ("Outline Colour", Color) = (0.13,0.09,0.12,1)
        _OutlineWidth ("Outline Width", Range(0,4)) = 1
        _Wind ("Wind Strength", Range(0,1)) = 0
        _WorldUV ("World-space UV scale (0 = mesh UV)", Float) = 0
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        float4 _BaseColor;
        float4 _BaseMap_ST;
        float4 _ShadeColor;
        float _RampThreshold;
        float _RampSmooth;
        float4 _RimColor;
        float _RimPower;
        float4 _SpecColor;
        float _SpecSize;
        float4 _EmissionColor;
        float4 _OutlineColor;
        float _OutlineWidth;
        float _Wind;
        float _WorldUV;
    CBUFFER_END

    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

    // Global values set from C# (EnvironmentBuilder).
    float4 _DC_AmbientSky;
    float4 _DC_AmbientGround;
    float4 _DC_WindParams; // xy = direction, z = speed, w = time offset

    float3 ApplyWind(float3 positionWS, float weight)
    {
        if (_Wind <= 0.0001 || weight <= 0.0001) return positionWS;
        float t = _Time.y * max(_DC_WindParams.z, 0.5);
        float phase = dot(positionWS.xz, float2(0.37, 0.21));
        float sway = sin(t * 1.7 + phase) * 0.6 + sin(t * 3.1 + phase * 1.9) * 0.25;
        float2 dir = normalize(_DC_WindParams.xy + float2(0.0001, 0.0));
        positionWS.xz += dir * sway * _Wind * weight * 0.35;
        positionWS.y += sin(t * 2.3 + phase * 2.0) * _Wind * weight * 0.05;
        return positionWS;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 color      : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS = ApplyWind(positionWS, input.uv1.x);
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                if (_WorldUV > 0.0)
                    o.uv = positionWS.xz * _WorldUV * _BaseMap_ST.xy + _BaseMap_ST.zw;
                else
                    o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 N = normalize(i.normalWS);
                float3 V = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                float4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                float3 albedo = tex.rgb * _BaseColor.rgb * i.color.rgb;

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float NdotL = dot(N, mainLight.direction);
                float halfLambert = NdotL * 0.5 + 0.5;
                float ramp = smoothstep(_RampThreshold - _RampSmooth, _RampThreshold + _RampSmooth, halfLambert);
                float shadow = lerp(1.0, mainLight.shadowAttenuation, 0.92);
                float lit = ramp * shadow;

                float ao = 1.0;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    float2 ssUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(ssUV);
                    ao = aoFactor.indirectAmbientOcclusion;
                #endif

                float3 ambient = lerp(_DC_AmbientGround.rgb, _DC_AmbientSky.rgb, N.y * 0.5 + 0.5);
                float3 lightCol = mainLight.color;
                float3 shadedCol = albedo * _ShadeColor.rgb * (ambient * 1.25);
                float3 litCol = albedo * (lightCol + ambient * 0.35);
                float3 col = lerp(shadedCol, litCol, lit) * lerp(0.75, 1.0, ao);

                // Stylised specular highlight (hard edged).
                float3 H = SafeNormalize(mainLight.direction + V);
                float spec = smoothstep(_SpecSize - 0.01, _SpecSize + 0.01, dot(N, H)) * lit;
                col += _SpecColor.rgb * _SpecColor.a * spec;

                // Rim light, stronger on the lit side.
                float rim = pow(saturate(1.0 - dot(N, V)), _RimPower);
                col += _RimColor.rgb * _RimColor.a * rim * (0.35 + 0.65 * lit);

                #if defined(_ADDITIONAL_LIGHTS)
                    uint lightCount = GetAdditionalLightsCount();
                    for (uint li = 0u; li < lightCount; ++li)
                    {
                        Light l = GetAdditionalLight(li, i.positionWS);
                        float nl = saturate(dot(N, l.direction) * 0.5 + 0.5);
                        col += albedo * l.color * l.distanceAttenuation * smoothstep(0.35, 0.65, nl) * 0.9;
                    }
                #endif

                col += _EmissionColor.rgb;
                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv1        : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float fogFactor : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS = ApplyWind(positionWS, input.uv1.x);
                float3 normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                float dist = length(_WorldSpaceCameraPos - positionWS);
                float width = _OutlineWidth * 0.0011 * clamp(dist, 2.0, 45.0);
                positionWS += normalWS * width;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (_OutlineWidth <= 0.0001) discard;
                float3 col = MixFog(_OutlineColor.rgb, i.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv1        : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS = ApplyWind(positionWS, input.uv1.x);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = positionCS;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float2 uv1 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = ApplyWind(TransformObjectToWorld(input.positionOS.xyz), input.uv1.x);
                o.positionCS = TransformWorldToHClip(positionWS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv1 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = ApplyWind(TransformObjectToWorld(input.positionOS.xyz), input.uv1.x);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0.0); }
            ENDHLSL
        }
    }
    FallBack Off
}
