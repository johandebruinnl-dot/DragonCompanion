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

        public static void Build(Transform parent, bool mobile)
        {
            var root = new GameObject("Environment").transform;
            root.SetParent(parent, false);

            // ---------------------------------------------------------------- sun & ambient
            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(root, false);
            sunGo.transform.rotation = Quaternion.Euler(47f, -32f, 0f);
            Sun = sunGo.AddComponent<Light>();
            Sun.type = LightType.Directional;
            Sun.color = ColorUtil.Hex("#FFF0D6");
            Sun.intensity = 1.35f;
            Sun.shadows = LightShadows.Soft;
            Sun.shadowStrength = 0.85f;
            Sun.shadowBias = 0.04f;
            Sun.shadowNormalBias = 0.4f;
            RenderSettings.sun = Sun;

            Color sky = ColorUtil.Hex("#A9CBFF"), ground = ColorUtil.Hex("#8DA36E");
            Shader.SetGlobalColor("_DC_AmbientSky", sky.linear);
            Shader.SetGlobalColor("_DC_AmbientGround", ground.linear);
            Shader.SetGlobalVector("_DC_WindParams", new Vector4(1f, 0.35f, 1.1f, 0f));
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = ColorUtil.Hex("#C9D9E8");
            RenderSettings.ambientGroundColor = ground;

            var skyMat = MaterialLibrary.Sky();
            skyMat.SetVector("_SunDir", -sunGo.transform.forward);
            skyMat.SetColor("_ZenithColor", ColorUtil.Hex("#3D7EE0"));
            skyMat.SetColor("_HorizonColor", ColorUtil.Hex("#CDE6FF"));
            skyMat.SetColor("_GroundColor", ColorUtil.Hex("#6FA3E0"));
            skyMat.SetColor("_CloudShade", ColorUtil.Hex("#B9CCEA"));
            skyMat.SetFloat("_CloudCover", 0.42f);
            RenderSettings.skybox = skyMat;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0052f;
            RenderSettings.fogColor = ColorUtil.Hex("#C2DCF6");

            // ---------------------------------------------------------------- post-processing
            var volGo = new GameObject("PostProcess");
            volGo.transform.SetParent(root, false);
            PostVolume = volGo.AddComponent<Volume>();
            PostVolume.isGlobal = true;
            PostVolume.priority = 10;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.92f);
            bloom.intensity.Override(mobile ? 0.5f : 0.75f);
            bloom.scatter.Override(0.68f);
            bloom.tint.Override(ColorUtil.Hex("#FFF2DC"));
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.18f);
            ca.contrast.Override(10f);
            ca.saturation.Override(18f);
            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(5f);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.22f);
            vig.smoothness.Override(0.45f);
            if (!mobile)
            {
                var dof = profile.Add<DepthOfField>(true);
                dof.mode.Override(DepthOfFieldMode.Gaussian);
                dof.gaussianStart.Override(42f);
                dof.gaussianEnd.Override(140f);
                dof.gaussianMaxRadius.Override(1.2f);
                dof.highQualitySampling.Override(true);
            }
            PostVolume.sharedProfile = profile;

            // ---------------------------------------------------------------- clouds & distant isles
            VfxFactory.CloudLayer(root, Vector3.zero, 260f, -46f, mobile ? 90 : 170);
            VfxFactory.CloudLayer(root, Vector3.zero, 150f, -30f, mobile ? 30 : 60);
            BuildDistantIsles(root);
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
            foreach (var isle in Isles)
            {
                float a = isle.angleDeg * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(a) * isle.dist, isle.height, Mathf.Sin(a) * isle.dist);
                var go = BuildIsle(root, isle.el, isle.size);
                go.transform.position = pos;
                go.transform.rotation = Quaternion.LookRotation(-new Vector3(pos.x, 0, pos.z).normalized);
                var bob = go.AddComponent<FloatingBob>();
                bob.Amplitude = 0.8f;
                bob.Speed = 0.15f;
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
            var mat = MaterialLibrary.Toon("distant_isle", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0f, RampSmooth = 0.1f, Rim = new Color(1, 1, 1, 0.25f) });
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
