using UnityEngine;

namespace DragonCompanion
{
    /// <summary>Procedural particle effects. Purely presentational — no gameplay state lives here.</summary>
    public static class VfxFactory
    {
        static Texture2D _zTex, _ringTex;

        static Material Glow(Color tint) => MaterialLibrary.Particle("p_glow_" + ColorUtility.ToHtmlStringRGBA(tint), TextureFactory.SoftCircle(), tint, true, 1.6f);
        static Material Soft(Color tint) => MaterialLibrary.Particle("p_soft_" + ColorUtility.ToHtmlStringRGBA(tint), TextureFactory.SoftCircle(), tint, false, 1f);
        static Material SparkleMat(Color tint) => MaterialLibrary.Particle("p_sparkle_" + ColorUtility.ToHtmlStringRGBA(tint), TextureFactory.Sparkle(), tint, true, 2f);
        static Material LeafMat(Color tint) => MaterialLibrary.Particle("p_leaf_" + ColorUtility.ToHtmlStringRGBA(tint), TextureFactory.LeafParticle(), tint, false, 1f);

        public static ParticleSystem Make(string name, Transform parent, Vector3 localPos, Material mat, bool worldSpace = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.playOnAwake = true;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static Gradient Fade(Color c, float peak = 0.15f, float endAlpha = 0f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0), new GradientColorKey(c, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, peak), new GradientAlphaKey(1, 0.6f), new GradientAlphaKey(endAlpha, 1) });
            return g;
        }

        // ------------------------------------------------------------------ ambient

        public static void FountainSpray(Transform parent, Vector3 localPos, float scale)
        {
            var ps = Make("FountainSpray", parent, localPos, Soft(new Color(0.85f, 0.95f, 1f, 0.9f)));
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.6f * scale, 3.4f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.gravityModifier = 1.1f;
            main.maxParticles = 600;
            var em = ps.emission; em.rateOverTime = 140;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 28f; sh.radius = 0.12f;
            sh.rotation = new Vector3(-90, 0, 0);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.05f, 0.2f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.06f;
            r.lengthScale = 1.5f;
            ps.Play();
            // Sparkles where water lands.
            var sp = Make("FountainSparkle", parent, new Vector3(0, 0.6f, 0), SparkleMat(new Color(1f, 1f, 1f, 0.8f)));
            var m2 = sp.main; m2.loop = true; m2.startLifetime = 0.6f; m2.startSpeed = 0.2f; m2.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.25f); m2.maxParticles = 80;
            var e2 = sp.emission; e2.rateOverTime = 18;
            var s2 = sp.shape; s2.shapeType = ParticleSystemShapeType.Circle; s2.radius = 2.2f; s2.rotation = new Vector3(-90, 0, 0);
            var c2 = sp.colorOverLifetime; c2.enabled = true; c2.color = Fade(Color.white, 0.3f);
            sp.Play();
        }

        public static void WaterfallMist(Transform parent, Vector3 worldPos)
        {
            var ps = Make("Mist", parent, Vector3.zero, Soft(new Color(1f, 1f, 1f, 0.35f)));
            ps.transform.position = worldPos;
            var main = ps.main;
            main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f); main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 3f);
            main.maxParticles = 60;
            var em = ps.emission; em.rateOverTime = 10;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.8f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.3f);
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.4f));
            ps.Play();
        }

        public static void Fireflies(Transform parent, Vector3 worldCenter, float radius, int count)
        {
            var ps = Make("Fireflies", parent, Vector3.zero, Glow(new Color(0.85f, 1f, 0.45f, 1f)));
            ps.transform.position = worldCenter;
            var main = ps.main;
            main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = 0.15f; main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.2f); main.maxParticles = count;
            var em = ps.emission; em.rateOverTime = count / 5f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius; sh.scale = new Vector3(1, 0.15f, 1);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.6f; noise.frequency = 0.4f; noise.scrollSpeed = 0.2f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(0.2f, 0.35f), new GradientAlphaKey(1, 0.5f), new GradientAlphaKey(0.3f, 0.7f), new GradientAlphaKey(1, 0.85f), new GradientAlphaKey(0, 1) });
            col.color = g;
            ps.Play();
        }

        public static void Pollen(Transform parent, Vector3 worldCenter, float radius, int count)
        {
            var ps = Make("Pollen", parent, Vector3.zero, Glow(new Color(1f, 0.97f, 0.8f, 0.55f)));
            ps.transform.position = worldCenter;
            var main = ps.main;
            main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = 0.1f; main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f); main.maxParticles = count;
            var em = ps.emission; em.rateOverTime = count / 8f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius; sh.scale = new Vector3(1, 0.08f, 1);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.35f; noise.frequency = 0.2f;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.x = new ParticleSystem.MinMaxCurve(0.15f); vel.y = new ParticleSystem.MinMaxCurve(0.05f); vel.z = new ParticleSystem.MinMaxCurve(0.08f);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.2f);
            ps.Play();
        }

        public static ParticleSystem FallingLeaves(Transform parent, Vector3 worldCenter, float radius, Color color)
        {
            var ps = Make("Leaves", parent, Vector3.zero, LeafMat(color));
            ps.transform.position = worldCenter;
            var main = ps.main;
            main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
            main.startSpeed = 0.1f; main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.25f); main.maxParticles = 40;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2f);
            main.gravityModifier = 0.03f;
            var em = ps.emission; em.rateOverTime = 3;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.5f; noise.frequency = 0.5f;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.1f);
            ps.Play();
            return ps;
        }

        /// <summary>Huge soft cloud sprites forming the sea of clouds below the islands.</summary>
        public static void CloudLayer(Transform parent, Vector3 center, float radius, float y, int count)
        {
            var ps = Make("CloudSea", parent, Vector3.zero, Soft(new Color(1f, 1f, 1f, 0.9f)));
            ps.transform.position = new Vector3(center.x, y, center.z);
            var main = ps.main;
            main.loop = true; main.prewarm = true; main.startLifetime = 1000f; main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(26f, 60f); main.maxParticles = count;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.85f), new Color(0.86f, 0.92f, 1f, 0.75f));
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = radius; sh.rotation = new Vector3(-90, 0, 0); sh.radiusThickness = 1f;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sortMode = ParticleSystemSortMode.Distance;
            r.maxParticleSize = 4f;
            ps.Play();
        }

        // ------------------------------------------------------------------ one-shots

        public static void Burst(Vector3 pos, Color color, int count, float speed, float size, float life = 0.6f, bool sparkle = false, float gravity = 0f, float upward = 0f)
        {
            var ps = Make("Burst", null, Vector3.zero, sparkle ? SparkleMat(color) : Glow(color));
            ps.transform.position = pos;
            var main = ps.main;
            main.loop = false; main.duration = 0.2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.gravityModifier = gravity;
            main.maxParticles = count;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.15f;
            if (upward > 0)
            {
                var vel = ps.velocityOverLifetime; vel.enabled = true; vel.y = new ParticleSystem.MinMaxCurve(upward);
                vel.x = new ParticleSystem.MinMaxCurve(0f); vel.z = new ParticleSystem.MinMaxCurve(0f);
            }
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.05f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1f, 1, 0.2f));
            ps.Play();
        }

        public static void Poof(Vector3 pos, float scale = 1f)
        {
            var ps = Make("Poof", null, Vector3.zero, Soft(new Color(1f, 1f, 1f, 0.9f)));
            ps.transform.position = pos;
            var main = ps.main;
            main.loop = false; main.duration = 0.2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f * scale, 2.2f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.4f * scale, 0.9f * scale);
            main.maxParticles = 24;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.3f * scale; sh.rotation = new Vector3(-90, 0, 0);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.05f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 0.6f, 1, 1.4f));
            ps.Play();
            Burst(pos + Vector3.up * 0.4f, new Color(1f, 0.95f, 0.6f, 1f), 12, 2.5f, 0.25f, 0.7f, true);
        }

        public static void Heal(Vector3 pos)
        {
            Burst(pos + Vector3.up * 0.3f, new Color(0.55f, 1f, 0.55f, 1f), 26, 1.2f, 0.25f, 1.1f, true, -0.15f, 1.6f);
            RingPulse(pos, new Color(0.5f, 1f, 0.6f, 0.8f), 2.5f, 0.6f);
        }

        public static void LevelUp(Vector3 pos)
        {
            Burst(pos + Vector3.up * 0.2f, new Color(1f, 0.85f, 0.3f, 1f), 50, 3f, 0.3f, 1.4f, true, -0.2f, 2.2f);
            RingPulse(pos, new Color(1f, 0.85f, 0.3f, 0.9f), 3.5f, 0.8f);
        }

        /// <summary>Expanding glowing ring on the ground (uses the GroundMarker shader in ring mode).</summary>
        public static void RingPulse(Vector3 pos, Color color, float radius, float duration)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = "RingPulse";
            go.transform.position = pos + Vector3.up * 0.06f;
            go.transform.rotation = Quaternion.Euler(90, 0, 0);
            var mat = MaterialLibrary.Marker(color, color, 1f, 0.12f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            var anim = go.AddComponent<RingPulseAnim>();
            anim.Radius = radius;
            anim.Duration = duration;
            anim.Mat = mat;
            anim.BaseColor = color;
        }

        // ------------------------------------------------------------------ element flavour

        public static Color ElementColor(ElementId e)
        {
            var def = GameData.Element(e);
            return def != null ? def.Glow : new Color(0.75f, 0.85f, 1f);
        }

        public static ParticleSystem ElementAura(Transform parent, ElementId e)
        {
            Color c = ElementColor(e);
            ParticleSystem ps;
            switch (e)
            {
                case ElementId.Forest:
                    ps = Make("Aura", parent, new Vector3(0, 0.4f, 0), LeafMat(ColorUtil.Hex("#9BE06A")));
                    break;
                case ElementId.Ghost:
                    ps = Make("Aura", parent, new Vector3(0, 0.3f, 0), Glow(new Color(0.7f, 0.45f, 1f, 0.8f)));
                    break;
                case ElementId.Rock:
                    ps = Make("Aura", parent, new Vector3(0, 0.05f, 0), Soft(new Color(0.85f, 0.78f, 0.65f, 0.5f)));
                    break;
                case ElementId.Mechanical:
                    ps = Make("Aura", parent, new Vector3(0, 0.45f, 0), Soft(new Color(1f, 1f, 1f, 0.5f)));
                    break;
                case ElementId.Ice:
                    ps = Make("Aura", parent, new Vector3(0, 0.5f, 0), SparkleMat(new Color(0.8f, 0.95f, 1f, 1f)));
                    break;
                default:
                    ps = Make("Aura", parent, new Vector3(0, 0.35f, 0), SparkleMat(c));
                    break;
            }
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.maxParticles = 40;
            var em = ps.emission; em.rateOverTime = 6;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.28f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.2f);
            var vel = ps.velocityOverLifetime; vel.enabled = true;
            float up = e == ElementId.Ice ? -0.15f : e == ElementId.Rock ? 0.02f : e == ElementId.Forest ? -0.1f : 0.3f;
            vel.x = new ParticleSystem.MinMaxCurve(0f); vel.z = new ParticleSystem.MinMaxCurve(0f); vel.y = new ParticleSystem.MinMaxCurve(up);
            if (e == ElementId.Lightning) { em.rateOverTime = 4; main.startLifetime = new ParticleSystem.MinMaxCurve(0.1f, 0.25f); main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f); }
            if (e == ElementId.Mechanical) { em.rateOverTime = 2; main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.2f); }
            if (e == ElementId.Forest) { em.rateOverTime = 1.5f; main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.1f); main.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); }
            if (e == ElementId.Air)
            {
                var orb = ps.velocityOverLifetime; orb.orbitalY = new ParticleSystem.MinMaxCurve(3f);
            }
            ps.Play();
            return ps;
        }

        /// <summary>Visual for a combat projectile: glowing core, trail and sparkles in the element colour.</summary>
        public static GameObject ProjectileVisual(ElementId e, float scale = 1f)
        {
            Color c = ElementColor(e);
            var go = new GameObject("Projectile_" + e);
            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(go.transform, false);
            core.transform.localScale = Vector3.one * 0.28f * scale;
            core.GetComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Emissive("proj_core_" + e, Color.white, c * 2.4f);
            core.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.28f;
            trail.startWidth = 0.26f * scale;
            trail.endWidth = 0.0f;
            trail.sharedMaterial = Glow(c);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var tg = new Gradient();
            tg.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(c, 1) },
                new[] { new GradientAlphaKey(1f, 0), new GradientAlphaKey(0f, 1) });
            trail.colorGradient = tg;
            var sparks = Make("Sparks", go.transform, Vector3.zero, e == ElementId.Forest ? LeafMat(ColorUtil.Hex("#9BE06A")) : SparkleMat(c));
            var main = sparks.main;
            main.loop = true; main.startLifetime = 0.4f; main.startSpeed = 0.4f; main.startSize = new ParticleSystem.MinMaxCurve(0.08f * scale, 0.18f * scale); main.maxParticles = 60;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            var em = sparks.emission; em.rateOverTime = 50;
            var sh = sparks.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.12f * scale;
            var col = sparks.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.05f);
            sparks.Play();
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = c;
            light.range = 3.5f;
            light.intensity = 2.2f;
            light.shadows = LightShadows.None;
            return go;
        }

        public static void Impact(Vector3 pos, ElementId e, float scale = 1f)
        {
            Color c = ElementColor(e);
            Burst(pos, c, 22, 3.2f * scale, 0.22f * scale, 0.5f, true, 0.4f);
            Burst(pos, Color.white, 8, 1.5f * scale, 0.35f * scale, 0.25f);
        }

        /// <summary>Floating "Z" particles for a sleeping / tired dragon.</summary>
        public static ParticleSystem SleepZs(Transform parent)
        {
            if (_zTex == null)
            {
                const int s = 64;
                _zTex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[s * s];
                for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) / s, (y + 0.5f) / s);
                    float d = Mathf.Min(TextureFactory.SdSegment(p, new Vector2(0.2f, 0.8f), new Vector2(0.8f, 0.8f), 0.07f),
                        Mathf.Min(TextureFactory.SdSegment(p, new Vector2(0.8f, 0.8f), new Vector2(0.2f, 0.2f), 0.07f),
                            TextureFactory.SdSegment(p, new Vector2(0.2f, 0.2f), new Vector2(0.8f, 0.2f), 0.07f)));
                    float a = Mathf.Clamp01(0.5f - d * s);
                    float o = Mathf.Clamp01(0.5f - (d - 0.05f) * s);
                    px[y * s + x] = new Color(Mathf.Lerp(0.25f, 1f, a), Mathf.Lerp(0.3f, 1f, a), Mathf.Lerp(0.5f, 1f, a), o);
                }
                _zTex.SetPixels(px);
                _zTex.Apply();
            }
            var ps = Make("SleepZ", parent, new Vector3(0.1f, 0.7f, 0.1f), MaterialLibrary.Particle("p_zzz", _zTex, Color.white, false));
            var main = ps.main;
            main.loop = true; main.startLifetime = 1.8f; main.startSpeed = 0.25f; main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.2f); main.maxParticles = 6;
            var em = ps.emission; em.rateOverTime = 1.1f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 15f; sh.radius = 0.02f; sh.rotation = new Vector3(-90, 0, 0);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.2f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.3f));
            ps.Stop();
            return ps;
        }

        /// <summary>Gentle sparkle column over gatherable nodes so they read from a distance.</summary>
        public static ParticleSystem GatherSparkle(Transform parent, Color color)
        {
            var ps = Make("GatherSparkle", parent, new Vector3(0, 0.4f, 0), SparkleMat(color));
            var main = ps.main;
            main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f); main.startSpeed = 0.3f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f); main.maxParticles = 20;
            var em = ps.emission; em.rateOverTime = 5;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.35f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.3f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.y = new ParticleSystem.MinMaxCurve(0.35f); vel.x = new ParticleSystem.MinMaxCurve(0f); vel.z = new ParticleSystem.MinMaxCurve(0f);
            ps.Play();
            return ps;
        }
    }

    public class RingPulseAnim : MonoBehaviour
    {
        public float Radius = 2f, Duration = 0.6f;
        public Material Mat;
        public Color BaseColor;
        float _t;

        void Update()
        {
            _t += Time.deltaTime;
            float k = Mathf.Clamp01(_t / Duration);
            transform.localScale = Vector3.one * Mathf.Lerp(0.2f, Radius * 2f, 1f - (1f - k) * (1f - k));
            Mat.SetColor("_Color", BaseColor.WithAlpha(BaseColor.a * (1f - k)));
            if (_t >= Duration) { Destroy(Mat); Destroy(gameObject); }
        }
    }
}
