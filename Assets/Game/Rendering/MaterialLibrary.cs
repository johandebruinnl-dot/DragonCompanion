using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>Creates and caches the handful of materials the procedural art uses.</summary>
    public static class MaterialLibrary
    {
        static Shader _toon, _water, _particle, _marker, _sky;
        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        public static Shader ToonShader => _toon ? _toon : (_toon = Load("Toon"));
        public static Shader WaterShader => _water ? _water : (_water = Load("Water"));
        public static Shader ParticleShader => _particle ? _particle : (_particle = Load("Particle"));
        public static Shader MarkerShader => _marker ? _marker : (_marker = Load("GroundMarker"));
        public static Shader SkyShader => _sky ? _sky : (_sky = Load("Sky"));

        static Shader Load(string name)
        {
            var s = Resources.Load<Shader>("Shaders/" + name);
            if (s == null) Debug.LogError("[MaterialLibrary] Missing shader Resources/Shaders/" + name);
            return s;
        }

        public struct ToonOptions
        {
            public Color Color;
            public Texture Texture;
            public float WorldUV;       // > 0: planar world-space UV with this scale
            public float Outline;       // outline width multiplier (0 = off)
            public Color? OutlineColor;
            public Color? Emission;
            public Color? Rim;          // rgb + strength in alpha
            public Color? Shade;
            public Color? Spec;         // rgb + strength in alpha
            public float Wind;
            public float RampSmooth;
        }

        /// <summary>Character / prop toon material, cached by key.</summary>
        public static Material Toon(string key, ToonOptions o)
        {
            if (Cache.TryGetValue(key, out var m)) return m;
            m = new Material(ToonShader) { name = key, enableInstancing = true };
            m.SetColor("_BaseColor", o.Color == default ? Color.white : o.Color);
            if (o.Texture) m.SetTexture("_BaseMap", o.Texture);
            m.SetFloat("_WorldUV", o.WorldUV);
            m.SetFloat("_OutlineWidth", o.Outline);
            if (o.OutlineColor.HasValue) m.SetColor("_OutlineColor", o.OutlineColor.Value);
            if (o.Emission.HasValue) m.SetColor("_EmissionColor", o.Emission.Value);
            if (o.Rim.HasValue) m.SetColor("_RimColor", o.Rim.Value);
            if (o.Shade.HasValue) m.SetColor("_ShadeColor", o.Shade.Value);
            if (o.Spec.HasValue) m.SetColor("_SpecColor", o.Spec.Value);
            if (o.RampSmooth > 0) m.SetFloat("_RampSmooth", o.RampSmooth);
            m.SetFloat("_Wind", o.Wind);
            if (o.Outline <= 0f) m.SetShaderPassEnabled("SRPDefaultUnlit", false);
            Cache[key] = m;
            return m;
        }

        /// <summary>White vertex-coloured toon material (most generated meshes use vertex colours).</summary>
        public static Material VertexToon(float outline = 1f, float wind = 0f)
        {
            string key = $"vtoon_{outline:0.00}_{wind:0.00}";
            return Toon(key, new ToonOptions { Color = Color.white, Outline = outline, Wind = wind });
        }

        public static Material Emissive(string key, Color baseColor, Color emission, float outline = 0f)
        {
            return Toon(key, new ToonOptions { Color = baseColor, Emission = emission, Outline = outline, Rim = new Color(1, 1, 1, 0.2f) });
        }

        public static Material Water(string key, Color shallow, Color deep, Vector4 flow, float emission = 0.15f)
        {
            if (Cache.TryGetValue(key, out var m)) return m;
            m = new Material(WaterShader) { name = key };
            m.SetColor("_ShallowColor", shallow);
            m.SetColor("_DeepColor", deep);
            m.SetVector("_Flow", flow);
            m.SetFloat("_Emission", emission);
            m.renderQueue = 2990;
            Cache[key] = m;
            return m;
        }

        /// <summary>Particle material; additive = glow, otherwise alpha blended.</summary>
        public static Material Particle(string key, Texture tex, Color tint, bool additive, float intensity = 1f, bool alwaysOnTop = false)
        {
            if (Cache.TryGetValue(key, out var m)) return m;
            m = new Material(ParticleShader) { name = key };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_TintColor", tint);
            m.SetFloat("_Intensity", intensity);
            m.SetFloat("_SrcBlend", additive ? (float)UnityEngine.Rendering.BlendMode.SrcAlpha : (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZTest", alwaysOnTop ? (float)UnityEngine.Rendering.CompareFunction.Always : (float)UnityEngine.Rendering.CompareFunction.LessEqual);
            m.renderQueue = 3100;
            Cache[key] = m;
            return m;
        }

        /// <summary>New (uncached) ground marker material so each telegraph can animate its own fill.</summary>
        public static Material Marker(Color color, Color fill, float mode, float thickness = 0.08f)
        {
            var m = new Material(MarkerShader) { name = "marker" };
            m.SetColor("_Color", color);
            m.SetColor("_FillColor", fill);
            m.SetFloat("_Mode", mode);
            m.SetFloat("_Thickness", thickness);
            m.renderQueue = 2980;
            return m;
        }

        public static Material SharedMarker(string key, Color color, Color fill, float mode, float thickness = 0.08f)
        {
            if (Cache.TryGetValue(key, out var m)) return m;
            m = Marker(color, fill, mode, thickness);
            m.name = key;
            Cache[key] = m;
            return m;
        }

        public static Material Sky()
        {
            if (Cache.TryGetValue("sky", out var m)) return m;
            m = new Material(SkyShader) { name = "sky" };
            Cache["sky"] = m;
            return m;
        }
    }
}
