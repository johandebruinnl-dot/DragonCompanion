using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>Creates and caches the handful of materials the procedural art uses.</summary>
    public static class MaterialLibrary
    {
        static Shader _toon, _water, _particle, _marker, _sky, _egg;
        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        public static Shader ToonShader => _toon ? _toon : (_toon = Load("Toon"));
        public static Shader WaterShader => _water ? _water : (_water = Load("Water"));
        public static Shader ParticleShader => _particle ? _particle : (_particle = Load("Particle"));
        public static Shader MarkerShader => _marker ? _marker : (_marker = Load("GroundMarker"));
        public static Shader SkyShader => _sky ? _sky : (_sky = Load("Sky"));
        public static Shader EggShader => _egg ? _egg : (_egg = Load("Egg"));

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
            public float? Paint;        // painterly colour variation (shader default 0.6)
            public float Translucency;  // back-lit glow for foliage
            public bool Occluder;       // fades where it hides a character
            public bool AlphaClip;      // cut-out using the texture alpha (foliage cards)
            public bool DoubleSided;
            public float? OutlineTint;  // 0 = flat outline colour, 1 = deep surface colour
            public bool Creature;       // scaled skin + belly plates (needs the sculpt's rest-pose UV2/UV3)
            public bool Triplanar;      // project Texture in world space (scale = WorldUV)
            public Color? Moss;         // moss on upward faces (rgb + amount in alpha)
            public float Grime;         // darken the lowest N metres of the object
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
            if (o.Paint.HasValue) m.SetFloat("_Paint", o.Paint.Value);
            if (o.OutlineTint.HasValue) m.SetFloat("_OutlineTint", o.OutlineTint.Value);
            m.SetFloat("_Translucency", o.Translucency);
            m.SetFloat("_Occluder", o.Occluder ? 1f : 0f);
            m.SetFloat("_AlphaClip", o.AlphaClip ? 1f : 0f);
            m.SetFloat("_Cull", o.DoubleSided ? (float)UnityEngine.Rendering.CullMode.Off : (float)UnityEngine.Rendering.CullMode.Back);
            if (o.AlphaClip) m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            if (o.Triplanar) m.SetFloat("_Triplanar", 1f);
            if (o.Moss.HasValue) m.SetColor("_MossColor", o.Moss.Value);
            if (o.Grime > 0f) m.SetFloat("_Grime", o.Grime);
            if (o.Creature)
            {
                m.SetFloat("_Creature", 1f);
                m.SetTexture("_ScaleTex", TextureFactory.DragonScales());
                m.SetFloat("_ScaleTiling", 9f);
                m.SetFloat("_ScaleBump", 0.6f);
                m.SetFloat("_ScaleShade", 0.27f);
            }
            if (o.Outline <= 0f) m.SetShaderPassEnabled("SRPDefaultUnlit", false);
            Cache[key] = m;
            return m;
        }

        /// <summary>Painted rock (triplanar strata/cracks) with moss on top; for cliffs, boulders, ruins and isles.</summary>
        public static Material RockMat(string key, float scale, float moss, float paint = 0.9f) => Toon(key, new ToonOptions
        {
            Color = Color.white, Texture = TextureFactory.PaintedRock(), Triplanar = true, WorldUV = scale, Outline = 0f, Paint = paint, RampSmooth = 0.1f,
            Shade = new Color(0.6f, 0.64f, 0.8f), Rim = new Color(1f, 0.9f, 0.78f, 0.1f), Moss = ColorUtil.Hex("#5E9A36").WithAlpha(moss)
        });

        /// <summary>Tree trunk + canopy blobs (vertex coloured, wind-swayed, fades when hiding characters).</summary>
        public static Material TreeMat => Toon("tree", new ToonOptions { Color = Color.white, Outline = 0.7f, Wind = 1f, Occluder = true, Paint = 0.9f, RampSmooth = 0.18f, Translucency = 0.12f, Shade = new Color(0.6f, 0.78f, 0.66f), Rim = new Color(1f, 0.95f, 0.82f, 0.12f) });

        public static Material BushMat => Toon("bush", new ToonOptions { Color = Color.white, Outline = 0.6f, Wind = 1f, Occluder = true, Paint = 0.9f, RampSmooth = 0.18f, Translucency = 0.12f, Shade = new Color(0.6f, 0.78f, 0.66f), Rim = new Color(1f, 0.95f, 0.82f, 0.12f) });

        /// <summary>Alpha-clipped, double-sided leaf cards that give canopies a soft painted silhouette.</summary>
        public static Material Foliage(int variant = 0) => Toon("foliage" + variant, new ToonOptions
        {
            Color = Color.white, Texture = TextureFactory.LeafClump(variant), Outline = 0f, Wind = 1f, Occluder = true, AlphaClip = true,
            DoubleSided = true, Translucency = 0.38f, Paint = 0.8f, RampSmooth = 0.24f, Shade = new Color(0.6f, 0.78f, 0.66f), Rim = new Color(1f, 0.95f, 0.8f, 0.14f)
        });

        static readonly Dictionary<Material, Material> OccluderVariants = new Dictionary<Material, Material>();

        /// <summary>Swaps every Toon material under <paramref name="root"/> for a variant that fades when it hides a character.</summary>
        public static void MakeOccluders(GameObject root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || m.shader != ToonShader || m.GetFloat("_Occluder") > 0.5f) continue;
                    if (!OccluderVariants.TryGetValue(m, out var occ))
                    {
                        occ = new Material(m) { name = m.name + "_occ" };
                        occ.SetFloat("_Occluder", 1f);
                        OccluderVariants[m] = occ;
                    }
                    mats[i] = occ;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        /// <summary>White vertex-coloured toon material (most generated meshes use vertex colours).</summary>
        public static Material VertexToon(float outline = 1f, float wind = 0f)
        {
            string key = $"vtoon_{outline:0.00}_{wind:0.00}";
            return Toon(key, new ToonOptions { Color = Color.white, Outline = outline, Wind = wind });
        }

        public static Material Emissive(string key, Color baseColor, Color emission, float outline = 0f)
        {
            return Toon(key, new ToonOptions { Color = baseColor, Emission = emission, Outline = outline, Rim = new Color(1, 1, 1, 0.2f), Paint = 0.1f });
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
