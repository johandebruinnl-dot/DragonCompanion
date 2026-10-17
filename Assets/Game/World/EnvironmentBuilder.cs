using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DragonCompanion
{
    /// <summary>
    /// Sky, sun, ambient light, fog, post-processing, the sea of clouds and the eight distant Dragon's Head
    /// isles (scenery only — undiscovered isles stay mysterious and are not reachable in this slice).
    /// </summary>
    public static class EnvironmentBuilder
    {
        public static Light Sun { get; private set; }
        public static Volume PostVolume { get; private set; }
        /// <summary>Background blur; CameraRig keeps its start just beyond whatever the camera is framing.</summary>
        public static DepthOfField Dof { get; private set; }

        /// <summary>Clouds, distant isles and sky pillars: moved to whichever zone the player is in.</summary>
        public static Transform Decor { get; private set; }
        static readonly Dictionary<ElementId, GameObject> DistantIsleObjects = new Dictionary<ElementId, GameObject>();
        static Material _skyMat;
        static bool _mobile;

        public static void Build(Transform parent, bool mobile)
        {
            _mobile = mobile;
            var root = new GameObject("Environment").transform;
            root.SetParent(parent, false);

            // ---------------------------------------------------------------- sun & ambient
            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(root, false);
            Sun = sunGo.AddComponent<Light>();
            Sun.type = LightType.Directional;
            Sun.shadows = LightShadows.Soft;
            Sun.shadowStrength = 0.82f;
            Sun.shadowBias = 0.04f;
            Sun.shadowNormalBias = 0.4f;
            RenderSettings.sun = Sun;
            Shader.SetGlobalVector("_DC_WindParams", new Vector4(1f, 0.35f, 1.1f, 0f));
            Shader.SetGlobalTexture("_DC_PaintTex", TextureFactory.PaintNoise());
            Shader.SetGlobalFloat("_DC_PaintOn", 1f);
            Shader.SetGlobalFloat("_DC_RevealCount", 0f);
            Shader.SetGlobalVector("_DC_FowColor", Vector4.zero);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            _skyMat = MaterialLibrary.Sky();
            RenderSettings.skybox = _skyMat;
            // Unity fog is only used by the water / particle shaders; Toon uses its own atmosphere (Apply).
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            Apply(AtmosphereProfile.MotherIsland);

            // ---------------------------------------------------------------- post-processing
            var volGo = new GameObject("PostProcess");
            volGo.transform.SetParent(root, false);
            PostVolume = volGo.AddComponent<Volume>();
            PostVolume.isGlobal = true;
            PostVolume.priority = 10;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>(true);
            // HDR threshold above 1: only emissives, sparkles and sun glints bloom, not sunlit grass.
            bloom.threshold.Override(1.12f);
            bloom.intensity.Override(mobile ? 0.45f : 0.6f);
            bloom.scatter.Override(0.66f);
            bloom.tint.Override(ColorUtil.Hex("#FFEBCF"));
            bloom.highQualityFiltering.Override(!mobile);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.12f);
            ca.contrast.Override(14f);
            ca.saturation.Override(16f);
            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(3f);
            wb.tint.Override(2f);
            // Painterly grade: cool blue-violet shadows, warm golden highlights.
            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(ColorUtil.Hex("#4A6FB5"));
            split.highlights.Override(ColorUtil.Hex("#FFD6A0"));
            split.balance.Override(-22f);
            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.95f, 0.98f, 1.08f, 0.02f));
            smh.highlights.Override(new Vector4(1.04f, 1.0f, 0.94f, 0f));
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.24f);
            vig.smoothness.Override(0.5f);
            vig.color.Override(ColorUtil.Hex("#1B2440"));
            if (!mobile)
            {
                var dof = Dof = profile.Add<DepthOfField>(true);
                dof.mode.Override(DepthOfFieldMode.Gaussian);
                dof.gaussianStart.Override(40f);
                dof.gaussianEnd.Override(150f);
                dof.gaussianMaxRadius.Override(1.1f);
                dof.highQualitySampling.Override(true);
            }
            PostVolume.sharedProfile = profile;

            // ---------------------------------------------------------------- clouds & distant isles
            Decor = new GameObject("Decor").transform;
            Decor.SetParent(root, false);
            VfxFactory.CloudLayer(Decor, Vector3.zero, 260f, -46f, mobile ? 90 : 170);
            VfxFactory.CloudLayer(Decor, Vector3.zero, 150f, -30f, mobile ? 30 : 60);
            BuildDistantIsles(Decor);
            BuildSkyPillars(Decor, mobile ? 8 : 16);
        }

        /// <summary>Sets sun, ambient light, sky colours and the painted haze from a zone's profile.</summary>
        public static void Apply(AtmosphereProfile a)
        {
            if (Sun != null)
            {
                Sun.transform.rotation = Quaternion.Euler(a.SunPitch, a.SunYaw, 0f);
                Sun.color = a.Sun;
                Sun.intensity = a.SunIntensity;
            }
            Shader.SetGlobalColor("_DC_AmbientSky", a.AmbientSky.linear);
            Shader.SetGlobalColor("_DC_AmbientGround", a.AmbientGround.linear);
            Shader.SetGlobalVector("_DC_Terminator", (Vector4)a.Terminator.linear);
            Shader.SetGlobalVector("_DC_FogColor", (Vector4)a.Haze.linear);
            Shader.SetGlobalVector("_DC_FogSun", (Vector4)a.FogSun.linear);
            // density, start distance, max amount, height falloff (thicker haze below the island top).
            Shader.SetGlobalVector("_DC_FogParams", new Vector4(a.FogDensity * (_mobile ? 0.86f : 1f), 20f, 0.94f, 0.06f));
            Shader.SetGlobalVector("_DC_FogHeight", new Vector4(a.FogHeight, 1.5f, 0f, 0f));
            RenderSettings.ambientSkyColor = a.AmbientSky;
            RenderSettings.ambientEquatorColor = a.AmbientEquator;
            RenderSettings.ambientGroundColor = a.AmbientGround;
            RenderSettings.fogDensity = a.FogDensity * 1.15f;
            RenderSettings.fogColor = a.Haze;
            if (_skyMat != null)
            {
                if (Sun != null) _skyMat.SetVector("_SunDir", -Sun.transform.forward);
                _skyMat.SetColor("_ZenithColor", a.SkyZenith);
                _skyMat.SetColor("_HorizonColor", a.SkyHorizon);
                _skyMat.SetColor("_HorizonWarm", a.SkyWarm);
                _skyMat.SetColor("_GroundColor", a.SkyGround);
                _skyMat.SetColor("_SunColor", a.SunDisc);
                _skyMat.SetColor("_CloudColor", a.Cloud);
                _skyMat.SetColor("_CloudShade", a.CloudShade);
                _skyMat.SetFloat("_CloudCover", a.CloudCover);
            }
        }

        /// <summary>Re-centres the clouds and distant scenery on a zone; the isle you stand on is hidden from the ring.</summary>
        public static void MoveDecor(Vector3 origin, ElementId? hideIsle)
        {
            if (Decor != null) Decor.position = new Vector3(origin.x, 0f, origin.z);
            foreach (var kv in DistantIsleObjects) if (kv.Value != null) kv.Value.SetActive(!hideIsle.HasValue || kv.Key != hideIsle.Value);
        }

        static readonly (ElementId el, float angleDeg, float dist, float height, float size)[] Isles =
        {
            (ElementId.Forest, 62f, 200f, 4f, 0.9f),
            (ElementId.Ice, 98f, 250f, 20f, 0.8f),
            (ElementId.Fire, 132f, 235f, 12f, 0.85f),
            (ElementId.Ghost, 178f, 225f, 2f, 0.75f),
            (ElementId.Lightning, 218f, 215f, -4f, 0.72f),
            (ElementId.Rock, 262f, 205f, -8f, 0.8f),
            (ElementId.Mechanical, 305f, 220f, 0f, 0.75f),
            (ElementId.Air, 20f, 255f, 28f, 0.8f),
        };

        static void BuildDistantIsles(Transform parent)
        {
            var root = new GameObject("DistantIsles").transform;
            root.SetParent(parent, false);
            DistantIsleObjects.Clear();
            foreach (var isle in Isles)
            {
                float a = isle.angleDeg * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(a) * isle.dist, isle.height, Mathf.Sin(a) * isle.dist);
                var go = BuildIsle(root, isle.el, isle.size);
                go.transform.localPosition = pos;
                DistantIsleObjects[isle.el] = go;
                go.transform.rotation = Quaternion.LookRotation(-new Vector3(pos.x, 0, pos.z).normalized);
                var bob = go.AddComponent<FloatingBob>();
                bob.Amplitude = 0.8f;
                bob.Speed = 0.15f;
            }
        }

        /// <summary>
        /// Tall floating rock spires in the middle distance (more of them south, behind the Sky Overlook), with
        /// grassy tops, a few trees, hanging vines and the odd ruin: the layered backdrop of the reference art.
        /// </summary>
        static void BuildSkyPillars(Transform parent, int count)
        {
            var root = new GameObject("SkyPillars").transform;
            root.SetParent(parent, false);
            var rng = new Rng(4040);
            var mat = MaterialLibrary.RockMat("sky_pillar", 0.05f, 0.7f, 0.9f);
            var leafy = MaterialLibrary.VertexToon(0f, 0f);
            Color rockA = ColorUtil.Hex("#9A8569"), rockB = ColorUtil.Hex("#5E5244"), grass = ColorUtil.Hex("#5FA236");
            for (int i = 0; i < count; i++)
            {
                // Two thirds in the southern arc (the overlook / hatching backdrop), the rest around.
                float deg = i < count * 2 / 3 ? rng.Range(205f, 335f) : rng.Range(0f, 360f);
                float a = deg * Mathf.Deg2Rad;
                float dist = rng.Range(72f, 150f);
                float h = rng.Range(22f, 55f), r = rng.Range(4.5f, 10f);
                float baseY = rng.Range(-38f, -12f);
                var mb = new MeshBuilder();
                var prof = new List<Vector2> { new Vector2(0.05f, -h * 0.35f), new Vector2(r * 0.45f, -h * 0.15f), new Vector2(r * 0.8f, h * 0.15f), new Vector2(r * 0.95f, h * 0.55f), new Vector2(r * 1.05f, h * 0.92f), new Vector2(r * 1.12f, h), new Vector2(0.01f, h + 0.3f) };
                int seed = rng.Range(0, 999);
                mb.Lathe(prof, 12, (t, u) => t > 0.9f ? grass : Color.Lerp(rockB, rockA, t), (t, u) => 1f + (Noise.Fbm2(u * 7f + seed, t * 5f, 3, seed) - 0.5f) * 0.4f);
                mb.Ellipsoid(new Vector3(0, h + 0.2f, 0), new Vector3(r * 1.15f, 1.2f, r * 1.15f), 5, 12, _ => grass, d => 1f + (Noise.Fbm3(d * 2.5f, 2, seed) - 0.5f) * 0.25f);
                // Hanging vines.
                for (int v = 0; v < 6; v++)
                {
                    float va = rng.Range(0f, Mathf.PI * 2f);
                    Vector3 top = new Vector3(Mathf.Cos(va) * r * 1.08f, h - 0.3f, Mathf.Sin(va) * r * 1.08f);
                    float len = rng.Range(4f, 12f);
                    mb.Tube(new List<Vector3> { top, top + new Vector3(0, -len * 0.5f, 0) + new Vector3(Mathf.Cos(va), 0, Mathf.Sin(va)) * 0.4f, top + new Vector3(0, -len, 0) },
                        new List<float> { 0.35f, 0.25f, 0.05f }, 4, (t, u) => Color.Lerp(ColorUtil.Hex("#3E7A2E"), ColorUtil.Hex("#5E9A36"), t), false, false);
                }
                // A ruin on some tops.
                if (rng.Chance(0.55f))
                {
                    Color ruin = ColorUtil.Hex("#DCD2BE");
                    int cols = rng.Range(2, 5);
                    for (int c = 0; c < cols; c++)
                    {
                        float ca = c / (float)cols * Mathf.PI * 2f + rng.Range(-0.3f, 0.3f);
                        float ch = rng.Range(2.5f, 6f);
                        mb.Matrix = Matrix4x4.Translate(new Vector3(Mathf.Cos(ca) * r * 0.55f, h + 0.5f, Mathf.Sin(ca) * r * 0.55f));
                        mb.Cylinder(Vector3.zero, 0.55f, ch, 8, ruin);
                        mb.ResetMatrix();
                    }
                    if (cols >= 3)
                    {
                        mb.Matrix = Matrix4x4.TRS(new Vector3(0, h + 5.6f, 0), Quaternion.Euler(0, rng.Range(0f, 180f), 0), Vector3.one);
                        mb.Box(Vector3.zero, new Vector3(r * 1.2f, 0.7f, 1.2f), ruin);
                        mb.ResetMatrix();
                    }
                }
                mb.FlatShade();
                var go = new GameObject("SkyPillar");
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(Mathf.Cos(a) * dist, baseY, Mathf.Sin(a) * dist);
                go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh("SkyPillar");
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                int trees = rng.Range(1, 5);
                for (int k = 0; k < trees; k++)
                {
                    float ta = rng.Range(0f, Mathf.PI * 2f), tr = rng.Range(0f, r * 0.8f);
                    PropFactory.Spawn("Tree", PropFactory.RoundTree(k % 3 + 4, 7f), leafy, new Vector3(Mathf.Cos(ta) * tr, h + 0.4f, Mathf.Sin(ta) * tr),
                        Quaternion.Euler(0, rng.Range(0, 360), 0), Vector3.one * rng.Range(0.9f, 1.6f), go.transform, false);
                }
                var bob = go.AddComponent<FloatingBob>();
                bob.Amplitude = rng.Range(0.4f, 1.2f);
                bob.Speed = rng.Range(0.08f, 0.16f);
            }
        }

        static GameObject BuildIsle(Transform parent, ElementId el, float size)
        {
            var go = new GameObject("Isle_" + el);
            go.transform.SetParent(parent, false);
            var pal = DragonFactory.PaletteFor(el);
            var rng = new Rng((int)el * 97 + 5);
            Color rockTop, rockBottom, top;
            switch (el)
            {
                case ElementId.Fire: rockTop = ColorUtil.Hex("#4A3A36"); rockBottom = ColorUtil.Hex("#2B2222"); top = ColorUtil.Hex("#5A4038"); break;
                case ElementId.Ice: rockTop = ColorUtil.Hex("#B8D4EA"); rockBottom = ColorUtil.Hex("#7FA2C2"); top = ColorUtil.Hex("#F4FAFF"); break;
                case ElementId.Ghost: rockTop = ColorUtil.Hex("#3E3352"); rockBottom = ColorUtil.Hex("#241D33"); top = ColorUtil.Hex("#4B3A66"); break;
                case ElementId.Rock: rockTop = ColorUtil.Hex("#A89A86"); rockBottom = ColorUtil.Hex("#776B5C"); top = ColorUtil.Hex("#B9AE97"); break;
                case ElementId.Mechanical: rockTop = ColorUtil.Hex("#8D7A62"); rockBottom = ColorUtil.Hex("#5E5244"); top = ColorUtil.Hex("#B08A52"); break;
                case ElementId.Lightning: rockTop = ColorUtil.Hex("#5C5468"); rockBottom = ColorUtil.Hex("#3A3444"); top = ColorUtil.Hex("#6B6A55"); break;
                case ElementId.Air: rockTop = ColorUtil.Hex("#E6E2DA"); rockBottom = ColorUtil.Hex("#B8B2A6"); top = ColorUtil.Hex("#F8F6F0"); break;
                default: rockTop = ColorUtil.Hex("#9C8468"); rockBottom = ColorUtil.Hex("#6E5A44"); top = ColorUtil.Hex("#5EA83C"); break;
            }
            float R = 26f * size;
            var mb = new MeshBuilder();
            // Floating landmass (inverted cone with strata) + flattish top.
            mb.Lathe(new List<Vector2>
            {
                new Vector2(0.01f, -R * 1.25f), new Vector2(R * 0.25f, -R * 0.9f), new Vector2(R * 0.55f, -R * 0.55f), new Vector2(R * 0.85f, -R * 0.22f),
                new Vector2(R, -2f), new Vector2(R * 1.02f, 0f)
            }, 18, (t, u) => Color.Lerp(rockBottom, rockTop, t), (t, u) => 1f + (Noise.Fbm2(u * 9f, t * 4f, 3, (int)el) - 0.5f) * 0.35f);
            mb.Ellipsoid(new Vector3(0, 0, 0), new Vector3(R * 1.0f, 2.5f, R * 1.0f), 6, 18, d => top, d => 1f + (Noise.Fbm3(d * 3f, 2, (int)el) - 0.5f) * 0.2f);

            // Dragon-head rock formation: every elemental isle reads as a dragon's head from afar.
            float H = R * 0.5f;
            Vector3 hc = new Vector3(0, H * 0.5f, -R * 0.05f);
            System.Func<Vector3, Color> rockCol = d => Color.Lerp(rockBottom, rockTop, d.y * 0.5f + 0.5f);
            // Skull, long tapering snout and jaw: reads as a dragon head in profile and from the front.
            mb.Ellipsoid(hc, new Vector3(R * 0.34f, H * 0.5f, R * 0.4f), 8, 12, rockCol, d => 1f + (Noise.Fbm3(d * 2f, 2, 3) - 0.5f) * 0.22f);
            mb.Tube(new List<Vector3> { hc + new Vector3(0, H * 0.05f, R * 0.2f), hc + new Vector3(0, -H * 0.02f, R * 0.55f), hc + new Vector3(0, -H * 0.12f, R * 0.85f) },
                new List<float> { R * 0.26f, R * 0.2f, R * 0.13f }, 8, (t, u) => Color.Lerp(rockTop, rockBottom, t * 0.5f), false, true);
            mb.Tube(new List<Vector3> { hc + new Vector3(0, -H * 0.35f, R * 0.1f), hc + new Vector3(0, -H * 0.45f, R * 0.6f) },
                new List<float> { R * 0.2f, R * 0.1f }, 8, (t, u) => rockBottom, false, true);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 hb = hc + new Vector3(s * R * 0.18f, H * 0.35f, -R * 0.12f);
                mb.Tube(new List<Vector3> { hb, hb + new Vector3(s * R * 0.08f, H * 0.35f, -R * 0.25f), hb + new Vector3(s * R * 0.12f, H * 0.5f, -R * 0.6f) },
                    new List<float> { R * 0.08f, R * 0.05f, 0.15f }, 6, (t, u) => rockTop.Lighten(0.15f), true, false);
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 sp = hc + new Vector3(0, H * (0.45f - i * 0.12f), -R * (0.3f + i * 0.14f));
                mb.Tube(new List<Vector3> { sp, sp + new Vector3(0, H * 0.3f, -R * 0.1f) }, new List<float> { R * 0.05f, 0.1f }, 5, (t, u) => rockTop, true, false);
            }
            // Theme dressing.
            switch (el)
            {
                case ElementId.Fire:
                    mb.Matrix = Matrix4x4.Translate(new Vector3(-R * 0.55f, 0, -R * 0.35f));
                    mb.Lathe(new List<Vector2> { new Vector2(R * 0.45f, 0), new Vector2(R * 0.3f, R * 0.35f), new Vector2(R * 0.12f, R * 0.62f), new Vector2(R * 0.08f, R * 0.6f) }, 12, (t, u) => Color.Lerp(rockBottom, rockTop, t));
                    mb.ResetMatrix();
                    break;
                case ElementId.Ice:
                case ElementId.Lightning:
                    for (int i = 0; i < 9; i++)
                    {
                        float a = rng.Range(0, Mathf.PI * 2f), r = rng.Range(R * 0.4f, R * 0.85f);
                        float h = rng.Range(R * 0.25f, R * 0.6f);
                        mb.Matrix = Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r), Quaternion.Euler(rng.Range(-10, 10), 0, rng.Range(-10, 10)), Vector3.one);
                        mb.Lathe(new List<Vector2> { new Vector2(h * 0.18f, 0), new Vector2(h * 0.14f, h * 0.7f), new Vector2(0.05f, h) }, 6, (t, u) => el == ElementId.Ice ? Color.Lerp(ColorUtil.Hex("#9FD3F5"), Color.white, t) : Color.Lerp(rockBottom, rockTop, t));
                        mb.ResetMatrix();
                    }
                    break;
                case ElementId.Ghost:
                case ElementId.Air:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = rng.Range(0, Mathf.PI * 2f), r = rng.Range(R * 0.4f, R * 0.85f);
                        float h = rng.Range(R * 0.3f, R * 0.7f);
                        mb.Matrix = Matrix4x4.Translate(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
                        mb.Cylinder(Vector3.zero, h * 0.1f, h * 0.8f, 8, el == ElementId.Air ? Color.white : rockTop);
                        mb.Cone(new Vector3(0, h * 0.8f, 0), h * 0.14f, h * 0.35f, 8, el == ElementId.Air ? ColorUtil.Hex("#7FB6E8") : ColorUtil.Hex("#5B3F8C"), el == ElementId.Air ? ColorUtil.Hex("#BFE6FF") : ColorUtil.Hex("#8B5CF6"));
                        mb.ResetMatrix();
                    }
                    break;
                case ElementId.Mechanical:
                    for (int i = 0; i < 5; i++)
                    {
                        float a = rng.Range(0, Mathf.PI * 2f), r = rng.Range(R * 0.35f, R * 0.8f);
                        float h = rng.Range(R * 0.2f, R * 0.5f);
                        mb.Matrix = Matrix4x4.Translate(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
                        mb.Cylinder(Vector3.zero, h * 0.18f, h, 10, ColorUtil.Hex("#B5874A"));
                        mb.Cone(new Vector3(0, h, 0), h * 0.24f, h * 0.3f, 10, ColorUtil.Hex("#8E6230"), ColorUtil.Hex("#D9A55A"));
                        mb.ResetMatrix();
                    }
                    break;
                case ElementId.Rock:
                    for (int i = 0; i < 7; i++)
                    {
                        float a = rng.Range(0, Mathf.PI * 2f), r = rng.Range(R * 0.3f, R * 0.85f);
                        float h = rng.Range(R * 0.3f, R * 0.75f);
                        mb.Matrix = Matrix4x4.Translate(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
                        mb.Lathe(new List<Vector2> { new Vector2(h * 0.35f, 0), new Vector2(h * 0.2f, h * 0.6f), new Vector2(0.1f, h) }, 7, (t, u) => Color.Lerp(rockBottom, rockTop, t));
                        mb.ResetMatrix();
                    }
                    break;
            }
            mb.FlatShade();
            var mat = MaterialLibrary.RockMat("distant_isle", 0.035f, 0.45f, 0.8f);
            var body = new GameObject("Body");
            body.transform.SetParent(go.transform, false);
            body.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh("Isle_" + el);
            var mr = body.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Trees for the forest isle; glowing elements for the others.
            if (el == ElementId.Forest)
            {
                var treeMat = MaterialLibrary.VertexToon(0f, 0f);
                for (int i = 0; i < 26; i++)
                {
                    float a = rng.Range(0, Mathf.PI * 2f), r = rng.Range(R * 0.2f, R * 0.92f);
                    if (r < R * 0.5f && Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 90f)) < 40f) continue;
                    PropFactory.Spawn("Tree", PropFactory.RoundTree(i % 3 + 4, 7f), treeMat, new Vector3(Mathf.Cos(a) * r, 1.5f, Mathf.Sin(a) * r), Quaternion.Euler(0, rng.Range(0, 360), 0), Vector3.one * rng.Range(1.8f, 3.2f), go.transform, false);
                }
            }
            // Glowing eyes of the dragon-head rock (mysterious beacon).
            var eyes = new MeshBuilder();
            for (int s = -1; s <= 1; s += 2)
            {
                eyes.Matrix = Matrix4x4.TRS(hc + new Vector3(s * R * 0.2f, H * 0.12f, R * 0.32f), Quaternion.Euler(0, s * 25f, s * -18f), Vector3.one);
                eyes.Ellipsoid(Vector3.zero, new Vector3(R * 0.07f, R * 0.025f, R * 0.03f), 6, 8, _ => Color.white);
                eyes.ResetMatrix();
            }
            if (el == ElementId.Fire)
                eyes.Disc(new Vector3(-R * 0.55f, R * 0.61f, -R * 0.35f), R * 0.1f, 12, Color.white, true);
            var eg = new GameObject("Glow");
            eg.transform.SetParent(go.transform, false);
            eg.AddComponent<MeshFilter>().sharedMesh = eyes.ToMesh("IsleGlow");
            var emr = eg.AddComponent<MeshRenderer>();
            emr.sharedMaterial = MaterialLibrary.Emissive("isle_glow_" + el, Color.white, pal.Glow * 2.2f);
            emr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}
