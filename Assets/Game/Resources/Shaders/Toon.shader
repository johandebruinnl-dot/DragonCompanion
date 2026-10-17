// Dragon Companion — stylised "painted fantasy" shader for URP (Forward renderer).
// Vertex colour * base colour * texture, with:
//   * painterly world-space colour variation (global _DC_PaintTex) so flat vertex colours read as brushwork,
//   * warm sunlight / cool saturated shadows with a soft toon ramp and a warm terminator band,
//   * hemisphere ambient, sky-tinted rim light, optional foliage translucency,
//   * atmospheric height + distance haze with sun in-scatter (replaces Unity fog for this shader),
//   * optional wind sway (weight in UV1.x), alpha-clipped foliage cards, tinted inverted-hull outline,
//   * "occluder" dithering: trees/buildings fade where they hide a character (_DC_Reveal, set by OcclusionReveal).
Shader "DragonCompanion/Toon"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (1,1,1,1)
        _BaseMap ("Base Map", 2D) = "white" {}
        _ShadeColor ("Shadow Tint", Color) = (0.62,0.66,0.86,1)
        _RampThreshold ("Ramp Threshold", Range(0,1)) = 0.5
        _RampSmooth ("Ramp Smoothness", Range(0.001,0.5)) = 0.1
        _RimColor ("Rim Colour", Color) = (1,1,1,0.35)
        _RimPower ("Rim Power", Range(0.5,8)) = 3.2
        _SpecColor ("Specular Colour", Color) = (1,1,1,0)
        _SpecSize ("Specular Size", Range(0.8,1)) = 0.96
        _EmissionColor ("Emission", Color) = (0,0,0,0)
        _OutlineColor ("Outline Colour", Color) = (0.13,0.09,0.12,1)
        _OutlineWidth ("Outline Width", Range(0,4)) = 1
        _OutlineTint ("Outline takes surface colour", Range(0,1)) = 0.45
        _Wind ("Wind Strength", Range(0,1)) = 0
        _WorldUV ("World-space UV scale (0 = mesh UV)", Float) = 0
        _Paint ("Painterly variation", Range(0,1.5)) = 0.6
        _PaintScale ("Painterly scale", Float) = 1
        _Translucency ("Back-lit translucency", Range(0,1)) = 0
        _Occluder ("Fades when hiding characters", Float) = 0
        _AlphaClip ("Alpha clip", Float) = 0
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _Creature ("Creature skin (scales + belly plates)", Float) = 0
        _ScaleTex ("Scale height/normal/random", 2D) = "black" {}
        _ScaleTiling ("Scale tiling (per model unit)", Float) = 6.5
        _ScaleBump ("Scale relief", Float) = 0.7
        _ScaleShade ("Scale edge shading", Float) = 0.3
        _Triplanar ("Triplanar base map (world space, uses World UV scale)", Float) = 0
        _MossColor ("Moss on upward faces (a = amount)", Color) = (0.38,0.6,0.22,0)
        _Grime ("Darken near the object's base (m)", Float) = 0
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
        float _OutlineTint;
        float _Wind;
        float _WorldUV;
        float _Paint;
        float _PaintScale;
        float _Translucency;
        float _Occluder;
        float _AlphaClip;
        float _Cutoff;
        float _Cull;
        float _Creature;
        float _ScaleTiling;
        float _ScaleBump;
        float _ScaleShade;
        float _Triplanar;
        float4 _MossColor;
        float _Grime;
    CBUFFER_END

    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    TEXTURE2D(_DC_PaintTex); SAMPLER(sampler_DC_PaintTex);
    TEXTURE2D(_ScaleTex); SAMPLER(sampler_ScaleTex);
    TEXTURE2D(_DC_FowMask); SAMPLER(sampler_DC_FowMask);

    // Global values set from C# (EnvironmentBuilder / OcclusionReveal).
    float4 _DC_AmbientSky;
    float4 _DC_AmbientGround;
    float4 _DC_WindParams;      // xy = direction, z = speed, w = time offset
    float4 _DC_Terminator;      // rgb = warm band colour, a = strength
    float4 _DC_FogColor;        // rgb = haze colour
    float4 _DC_FogSun;          // rgb = in-scatter colour towards the sun, a = strength
    float4 _DC_FogParams;       // x = density, y = start distance, z = max amount, w = height falloff
    float4 _DC_FogHeight;       // x = reference height (denser below), y = extra density below
    float4 _DC_Reveal[8];       // xyz = character chest position, w = radius
    float _DC_RevealCount;
    float _DC_PaintOn;
    float4 _DC_FowRect;         // xy = world min (x, z), zw = 1 / size
    float4 _DC_FowColor;        // rgb = veil colour, a = strength (0 = no fog of war in this zone)

    static const float kBayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

    float3 ApplyWind(float3 positionWS, float weight)
    {
        if (_Wind <= 0.0001 || weight <= 0.0001) return positionWS;
        float t = _Time.y * max(_DC_WindParams.z, 0.5);
        float phase = dot(positionWS.xz, float2(0.37, 0.21));
        float gust = 0.75 + 0.25 * sin(t * 0.31 + phase * 0.13);
        float sway = (sin(t * 1.7 + phase) * 0.6 + sin(t * 3.1 + phase * 1.9) * 0.25) * gust;
        float2 dir = normalize(_DC_WindParams.xy + float2(0.0001, 0.0));
        positionWS.xz += dir * sway * _Wind * weight * 0.35;
        positionWS.y += sin(t * 2.3 + phase * 2.0) * _Wind * weight * 0.05;
        return positionWS;
    }

    // 0 = fully visible, ~1 = this fragment sits between the camera and a character.
    float RevealAmount(float3 positionWS)
    {
        float fade = 0.0;
        float3 cam = _WorldSpaceCameraPos;
        int count = min((int)_DC_RevealCount, 8);
        for (int k = 0; k < count; k++)
        {
            float3 tgt = _DC_Reveal[k].xyz;
            float r = _DC_Reveal[k].w;
            float3 seg = tgt - cam;
            float len = max(length(seg), 0.001);
            float3 dir = seg / len;
            float t = dot(positionWS - cam, dir);
            float3 q = cam + dir * clamp(t, 0.0, len);
            float d = length(positionWS - q);
            // Only geometry in front of the character (towards the camera) fades.
            float inFront = 1.0 - smoothstep(len - 1.6, len - 0.4, t);
            float rr = r * clamp(t / len, 0.3, 1.0);
            fade = max(fade, (1.0 - smoothstep(rr * 0.5, rr, d)) * inFront);
        }
        return fade;
    }

    // Unexplored ground on an isle sinks into a thick, softly moving veil.
    float3 FogOfWar(float3 col, float3 positionWS)
    {
        if (_DC_FowColor.a < 0.001) return col;
        float2 uv = (positionWS.xz - _DC_FowRect.xy) * _DC_FowRect.zw;
        float seen = SAMPLE_TEXTURE2D_LOD(_DC_FowMask, sampler_DC_FowMask, uv, 0).r;
        float n = SAMPLE_TEXTURE2D_LOD(_DC_PaintTex, sampler_DC_PaintTex, positionWS.xz * 0.021 + _Time.y * float2(0.004, 0.003), 0).r;
        float hidden = 1.0 - smoothstep(0.25 + (n - 0.5) * 0.3, 0.8 + (n - 0.5) * 0.3, seen);
        float3 veil = _DC_FowColor.rgb * (0.86 + 0.22 * n);
        return lerp(col, veil, hidden * _DC_FowColor.a);
    }

    float3 Atmosphere(float3 col, float3 positionWS)
    {
        col = FogOfWar(col, positionWS);
        float3 v = positionWS - _WorldSpaceCameraPos;
        float dist = length(v);
        float3 dir = v / max(dist, 0.0001);
        float below = saturate((_DC_FogHeight.x - positionWS.y) * _DC_FogParams.w);
        float density = _DC_FogParams.x * (1.0 + below * _DC_FogHeight.y);
        float fog = 1.0 - exp(-max(dist - _DC_FogParams.y, 0.0) * density);
        fog = min(fog, _DC_FogParams.z);
        float sun = pow(saturate(dot(dir, _MainLightPosition.xyz)), 6.0);
        float3 fogCol = lerp(_DC_FogColor.rgb, _DC_FogSun.rgb, sun * _DC_FogSun.a);
        return lerp(col, fogCol, fog);
    }

    void OcclusionClip(float3 positionWS, float4 positionCS)
    {
        if (_Occluder < 0.5 || _DC_RevealCount < 0.5) return;
        float f = RevealAmount(positionWS) * 0.86;
        // Anything much closer to the camera than the player (a tall canopy right under the camera) fades too.
        float playerDist = length(_DC_Reveal[0].xyz - _WorldSpaceCameraPos);
        float camDist = length(positionWS - _WorldSpaceCameraPos);
        f = max(f, (1.0 - smoothstep(playerDist * 0.5, playerDist * 0.66, camDist)) * 0.8);
        if (f <= 0.001) return;
        uint2 p = uint2(positionCS.xy) % 4u;
        float threshold = (kBayer[p.y * 4u + p.x] + 0.5) / 16.0;
        clip(threshold - f);
    }

    float2 BaseUV(float2 meshUV, float3 positionWS)
    {
        return _WorldUV > 0.0 ? positionWS.xz * _WorldUV * _BaseMap_ST.xy + _BaseMap_ST.zw : meshUV * _BaseMap_ST.xy + _BaseMap_ST.zw;
    }

    void AlphaClipTest(float2 uv)
    {
        if (_AlphaClip < 0.5) return;
        float a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _BaseColor.a;
        clip(a - _Cutoff);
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
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                float3 uv2        : TEXCOORD2;   // creature: rest-pose position (model space)
                float3 uv3        : TEXCOORD3;   // creature: rest-pose normal
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 color      : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                float3 restPos    : TEXCOORD4;
                float4 restNrmBand : TEXCOORD5;
                float  smoothSkin : TEXCOORD6;
                float  objY       : TEXCOORD7;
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
                o.uv = BaseUV(input.uv, positionWS);
                o.restPos = input.uv2;
                o.restNrmBand = float4(input.uv3, input.uv1.y);
                o.smoothSkin = _Creature > 0.5 ? input.uv1.x : 0.0;
                o.objY = input.positionOS.y;
                return o;
            }

            // Creature skin: triplanar scales on the rest pose (so they never swim while the body bends) with
            // relief from the scale normals, and banded belly plates where vertex alpha marks the belly.
            void CreatureSkin(inout float3 albedo, inout float3 N, float4 color, float3 restPos, float4 restNrmBand, float smoothSkin)
            {
                float3 rp = restPos * _ScaleTiling;
                float3 rn = normalize(restNrmBand.xyz + 1e-5);
                float3 bw = pow(abs(rn), 4.0);
                bw /= (bw.x + bw.y + bw.z + 1e-5);
                float4 sx = SAMPLE_TEXTURE2D(_ScaleTex, sampler_ScaleTex, rp.zy);
                float4 sy = SAMPLE_TEXTURE2D(_ScaleTex, sampler_ScaleTex, rp.xz);
                float4 sz = SAMPLE_TEXTURE2D(_ScaleTex, sampler_ScaleTex, rp.xy);
                float4 sc = sx * bw.x + sy * bw.y + sz * bw.z;
                float2 gx = sx.gb * 2.0 - 1.0, gy = sy.gb * 2.0 - 1.0, gz = sz.gb * 2.0 - 1.0;
                float3 bumpObj = float3(0.0, gx.y, gx.x) * bw.x + float3(gy.x, 0.0, gy.y) * bw.y + float3(gz.x, gz.y, 0.0) * bw.z;
                float plate = saturate(1.0 - color.a);
                float band = frac(restNrmBand.w);
                float groove = smoothstep(0.0, 0.14, band) * smoothstep(1.0, 0.84, band);
                float scaleShade = lerp(1.0 - _ScaleShade, 1.0 + _ScaleShade * 0.3, sc.r) * lerp(0.93, 1.07, sc.a);
                float plateShade = lerp(0.8, 1.05, groove) * (0.97 + 0.03 * sin(restPos.x * 90.0));
                scaleShade = lerp(scaleShade, 1.0, smoothSkin * 0.85);
                albedo *= lerp(scaleShade, plateShade, plate);
                // A hint of warm yellow on scale centres, like the reference sheet.
                albedo = lerp(albedo, albedo * float3(1.08, 1.06, 0.86), saturate(sc.r - 0.55) * (1.0 - plate) * 0.8);
                float3 bumpW = TransformObjectToWorldDir(bumpObj);
                N = normalize(N + bumpW * _ScaleBump * (1.0 - plate) * (1.0 - smoothSkin * 0.9));
            }

            float3 PaintAlbedo(float3 albedo, float3 positionWS)
            {
                float strength = _Paint * _DC_PaintOn;
                if (strength <= 0.001) return albedo;
                float s = _PaintScale;
                float2 uvA = positionWS.xz * (0.09 * s) + positionWS.y * float2(0.19, 0.11) * s;
                float2 uvB = positionWS.xz * (0.41 * s) + positionWS.y * float2(-0.31, 0.37) * s + 0.37;
                float4 a = SAMPLE_TEXTURE2D(_DC_PaintTex, sampler_DC_PaintTex, uvA);
                float4 b = SAMPLE_TEXTURE2D(_DC_PaintTex, sampler_DC_PaintTex, uvB);
                float value = (a.r - 0.5) * 0.55 + (b.g - 0.5) * 0.45;
                float hue = a.b * 0.7 + b.b * 0.3;
                float3 warm = float3(1.10, 1.04, 0.80);
                float3 cool = float3(0.86, 0.97, 1.12);
                float3 tint = lerp(cool, warm, saturate(hue * 1.6 - 0.3));
                float3 c = albedo * (1.0 + value * 0.5 * strength);
                return c * lerp(float3(1, 1, 1), tint, saturate(0.55 * strength));
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                OcclusionClip(i.positionWS, i.positionCS);
                float3 N = normalize(i.normalWS);
                float4 tex;
                if (_Triplanar > 0.5)
                {
                    // World-space triplanar: rock and plaster never stretch on steep faces.
                    float3 tp = i.positionWS * _WorldUV;
                    float3 tw = pow(abs(N), 4.0);
                    tw /= (tw.x + tw.y + tw.z + 1e-5);
                    tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, tp.zy) * tw.x
                        + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, tp.xz) * tw.y
                        + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, tp.xy + 0.37) * tw.z;
                }
                else tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                if (_AlphaClip > 0.5) clip(tex.a * _BaseColor.a - _Cutoff);

                float3 V = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                float3 albedo = PaintAlbedo(tex.rgb * _BaseColor.rgb * i.color.rgb, i.positionWS);
                if (_Creature > 0.5) CreatureSkin(albedo, N, i.color, i.restPos, i.restNrmBand, i.smoothSkin);
                if (_MossColor.a > 0.001)
                {
                    // Moss creeps over upward-facing surfaces, broken up by the paint noise.
                    float2 mUV = i.positionWS.xz * 0.21 + i.positionWS.y * 0.13;
                    float mn = SAMPLE_TEXTURE2D(_DC_PaintTex, sampler_DC_PaintTex, mUV).r;
                    float moss = smoothstep(0.35, 0.75, N.y + (mn - 0.5) * 0.7) * _MossColor.a;
                    albedo = lerp(albedo, _MossColor.rgb * (0.8 + 0.45 * mn), moss);
                }
                if (_Grime > 0.001) albedo *= lerp(0.72, 1.0, saturate(i.objY / _Grime));

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float NdotL = dot(N, mainLight.direction);
                float halfLambert = NdotL * 0.5 + 0.5;
                float ramp = smoothstep(_RampThreshold - _RampSmooth, _RampThreshold + _RampSmooth, halfLambert);
                float shadow = lerp(1.0, mainLight.shadowAttenuation, 0.9);
                float lit = ramp * shadow;

                float ao = 1.0;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    float2 ssUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(ssUV);
                    ao = aoFactor.indirectAmbientOcclusion;
                #endif

                float3 skyAmb = _DC_AmbientSky.rgb;
                float3 ambient = lerp(_DC_AmbientGround.rgb, skyAmb, N.y * 0.5 + 0.5);
                float3 lightCol = mainLight.color;

                // Cool, slightly more saturated shadows; warm direct light with a gentle gradient.
                float3 shadedCol = albedo * _ShadeColor.rgb * (ambient * 1.3);
                float grey = dot(shadedCol, float3(0.299, 0.587, 0.114));
                shadedCol = lerp(grey.xxx, shadedCol, 1.15);
                float3 litCol = albedo * (lightCol * lerp(0.8, 1.0, saturate(NdotL)) + ambient * 0.32);
                float3 col = lerp(shadedCol, litCol, lit);

                // Warm band where light turns into shadow (painted "terminator").
                float term = saturate(1.0 - abs(lit * 2.0 - 1.0));
                col += albedo * _DC_Terminator.rgb * (term * term) * _DC_Terminator.a;
                col *= lerp(0.68, 1.0, ao);

                // Foliage glows when the sun shines through it towards the camera.
                if (_Translucency > 0.001)
                {
                    float back = pow(saturate(dot(V, -mainLight.direction)), 3.0);
                    col += albedo * lightCol * back * _Translucency * (0.4 + 0.6 * shadow);
                }

                // Stylised specular highlight (hard edged).
                float3 H = SafeNormalize(mainLight.direction + V);
                float spec = smoothstep(_SpecSize - 0.01, _SpecSize + 0.01, dot(N, H)) * lit;
                col += _SpecColor.rgb * _SpecColor.a * spec;

                // Rim light: warm on the lit side, sky-tinted bounce on the shadow side.
                float rim = pow(saturate(1.0 - dot(N, V)), _RimPower);
                float3 rimCol = lerp(skyAmb * 1.1, _RimColor.rgb, lit);
                col += rimCol * _RimColor.a * rim * (0.45 + 0.55 * lit);

                #if defined(_ADDITIONAL_LIGHTS)
                    uint lightCount = GetAdditionalLightsCount();
                    for (uint li = 0u; li < lightCount; ++li)
                    {
                        Light l = GetAdditionalLight(li, i.positionWS);
                        float nl = saturate(dot(N, l.direction) * 0.5 + 0.5);
                        col += albedo * l.color * l.distanceAttenuation * smoothstep(0.3, 0.7, nl) * 0.9;
                    }
                #endif

                col += _EmissionColor.rgb;
                col = Atmosphere(col, i.positionWS);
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
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                float2 uv1        : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 color : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS = ApplyWind(positionWS, input.uv1.x);
                float3 normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                float dist = length(_WorldSpaceCameraPos - positionWS);
                float width = _OutlineWidth * 0.00095 * clamp(dist, 2.0, 40.0);
                positionWS += normalWS * width;
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                // Tinted line: a deep version of the surface colour instead of flat black.
                o.color = lerp(_OutlineColor.rgb, input.color.rgb * _BaseColor.rgb * 0.28, _OutlineTint);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (_OutlineWidth <= 0.0001) discard;
                OcclusionClip(i.positionWS, i.positionCS);
                float3 col = Atmosphere(i.color, i.positionWS);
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
            Cull [_Cull]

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
                float2 uv         : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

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
                o.uv = BaseUV(input.uv, positionWS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { AlphaClipTest(i.uv); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; };
            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = ApplyWind(TransformObjectToWorld(input.positionOS.xyz), input.uv1.x);
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = BaseUV(input.uv, positionWS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                OcclusionClip(i.positionWS, i.positionCS);
                AlphaClipTest(i.uv);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; float2 uv : TEXCOORD2; };
            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = ApplyWind(TransformObjectToWorld(input.positionOS.xyz), input.uv1.x);
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = BaseUV(input.uv, positionWS);
                return o;
            }
            half4 frag(Varyings i, bool facing : SV_IsFrontFace) : SV_Target
            {
                OcclusionClip(i.positionWS, i.positionCS);
                AlphaClipTest(i.uv);
                float3 n = normalize(i.normalWS) * (facing ? 1.0 : -1.0);
                return half4(n, 0.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
