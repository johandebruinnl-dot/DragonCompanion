using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// [PROPOSED] Rift presentation: the glowing fissure on Mother Island (crack, upheaved rocks, element steam or
    /// sparks, a beacon and a humming sound), the small pocket arena built through the isle template, the motes
    /// to collect and the telegraph circles to dodge. Gameplay rules live in <see cref="RiftService"/>.
    /// </summary>
    public static class RiftBuilder
    {
        public static Color Glow(ElementId e)
        {
            var el = GameData.Element(e);
            return el != null ? el.Glow : VfxFactory.ElementColor(e);
        }

        // ------------------------------------------------------------------ the fissure on Mother Island

        public static RiftFissureView Fissure(Transform parent, Vector3 groundPos, ElementId e, int seed)
        {
            var root = new GameObject("RiftFissure_" + e);
            root.transform.SetParent(parent, false);
            root.transform.position = groundPos;
            var rng = new Rng(seed);
            float yaw = rng.Range(0f, 360f);
            Quaternion rot = Quaternion.Euler(0, yaw, 0);
            Color glow = Glow(e);
            Color rim = Color.Lerp(ColorUtil.Hex("#2A2230"), glow, 0.18f);

            var dark = new MeshBuilder();
            var bright = new MeshBuilder();
            var chasm = new MeshBuilder();
            var main = new List<Vector2>();
            for (int i = 0; i <= 9; i++)
            {
                float t = i / 9f;
                main.Add(new Vector2(Mathf.Lerp(-2.6f, 2.6f, t), (i == 0 || i == 9) ? 0f : rng.Range(-0.38f, 0.38f)));
            }
            Crack(dark, chasm, bright, main, 0.46f, groundPos, rot, rim, rng);
            for (int b = 0; b < 5; b++)
            {
                int i = rng.Range(1, 8);
                Vector2 start = main[i];
                float side = rng.Chance(0.5f) ? 1f : -1f;
                float ang = rng.Range(35f, 70f) * side * Mathf.Deg2Rad + (rng.Chance(0.5f) ? 0f : Mathf.PI);
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                float len = rng.Range(0.9f, 1.9f);
                var br = new List<Vector2> { start };
                for (int k = 1; k <= 4; k++) br.Add(start + dir * len * k / 4f + new Vector2(-dir.y, dir.x) * rng.Range(-0.15f, 0.15f));
                Crack(dark, chasm, bright, br, 0.22f, groundPos, rot, rim, rng);
            }
            PropFactory.Spawn("CrackRim", dark.ToMesh("RiftCrackRim"), MaterialLibrary.VertexToon(0f), Vector3.zero, Quaternion.identity, Vector3.one, root.transform, false);
            PropFactory.Spawn("CrackChasm", chasm.ToMesh("RiftCrackChasm"), MaterialLibrary.Emissive("rift_chasm_" + e, ColorUtil.Hex("#1A1024"), glow * 0.18f), Vector3.zero, Quaternion.identity, Vector3.one, root.transform, false);
            var glowMat = MaterialLibrary.Emissive("rift_crack_" + e, glow.Lighten(0.25f), glow * 1.25f);
            PropFactory.Spawn("CrackGlow", bright.ToMesh("RiftCrackGlow"), glowMat, Vector3.zero, Quaternion.identity, Vector3.one, root.transform, false);

            // Upheaved rock chunks and element crystals along the crack.
            var rocks = new[] { PropFactory.Rock(0, ColorUtil.Hex("#6E6470"), false), PropFactory.Rock(2, ColorUtil.Hex("#7C7280"), false) };
            var rockMat = MaterialLibrary.RockMat("rift_rock", 0.5f, 0f, 0.8f);
            for (int i = 0; i < 10; i++)
            {
                Vector2 p = main[rng.Range(1, 9)];
                p += new Vector2(rng.Range(-0.4f, 0.4f), (rng.Chance(0.5f) ? 1f : -1f) * rng.Range(0.6f, 1.2f));
                Vector3 w = groundPos + rot * new Vector3(p.x, 0, p.y);
                w.y = IslandBuilder.Height(w.x, w.z) - 0.08f;
                PropFactory.Spawn("RiftRock", rocks[rng.Range(0, 2)], rockMat, w - groundPos, Quaternion.Euler(rng.Range(-30f, 30f), rng.Range(0, 360f), rng.Range(-30f, 30f)), Vector3.one * rng.Range(0.35f, 0.7f), root.transform);
            }
            var crystal = PropFactory.CrystalCluster(5, glow.Darken(0.25f), glow.Lighten(0.55f));
            var crystalMat = MaterialLibrary.Emissive("rift_crystal_" + e, glow.Lighten(0.3f), glow * 1.2f, 0.6f);
            foreach (float x in new[] { -2.9f, 2.9f })
            {
                Vector3 w = groundPos + rot * new Vector3(x, 0, rng.Range(-0.3f, 0.3f));
                w.y = IslandBuilder.Height(w.x, w.z) - 0.05f;
                PropFactory.Spawn("RiftCrystal", crystal, crystalMat, w - groundPos, Quaternion.Euler(0, rng.Range(0, 360f), 0), Vector3.one * rng.Range(0.9f, 1.4f), root.transform);
            }

            // Beacon: a floating gem high above the crack, visible from far away.
            var gem = new MeshBuilder();
            gem.Lathe(new List<Vector2> { new Vector2(0.001f, -0.55f), new Vector2(0.38f, 0f), new Vector2(0.001f, 0.75f) }, 4, (t, u) => Color.white);
            gem.FlatShade();
            var beacon = PropFactory.Spawn("Beacon", gem.ToMesh("RiftBeacon"), MaterialLibrary.Emissive("rift_beacon_" + e, glow.Lighten(0.3f), glow * 0.9f, 0.8f), new Vector3(0, 3.4f, 0), Quaternion.identity, Vector3.one, root.transform, false);

            var light = new GameObject("RiftLight").AddComponent<Light>();
            light.transform.SetParent(root.transform, false);
            light.transform.localPosition = new Vector3(0, 1.4f, 0);
            light.type = LightType.Point;
            light.color = glow;
            light.range = 8f;
            light.intensity = 1.4f;
            light.shadows = LightShadows.None;

            MotherFx.RiftColumn(root.transform, Vector3.zero, glow);
            MotherFx.ElementBurstLoop(root.transform, new Vector3(0, 0.2f, 0), e, glow);

            var view = root.AddComponent<RiftFissureView>();
            view.Light = light;
            view.Beacon = beacon.transform;
            view.Element = e;
            var src = root.AddComponent<AudioSource>();
            src.clip = RiftAudio.Hum(e);
            src.loop = true;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 2f;
            src.maxDistance = 26f;
            src.dopplerLevel = 0f;
            src.volume = 0f;
            src.Play();
            view.Hum = src;
            return view;
        }

        /// <summary>
        /// One crack line laid on the terrain: a jagged broken-earth rim, a deep dark chasm inside it and a thin
        /// glowing seam of wild magic at the bottom.
        /// </summary>
        static void Crack(MeshBuilder dark, MeshBuilder chasm, MeshBuilder bright, List<Vector2> pts, float width, Vector3 origin, Quaternion rot, Color rim, Rng rng)
        {
            // Subdivide so the edges can be jagged.
            var fine = new List<Vector2>();
            for (int i = 0; i < pts.Count - 1; i++)
                for (int k = 0; k < 3; k++) fine.Add(Vector2.Lerp(pts[i], pts[i + 1], k / 3f));
            fine.Add(pts[pts.Count - 1]);
            int pDL = -1, pDR = -1, pCL = -1, pCR = -1, pBL = -1, pBR = -1;
            Color rimOuter = rim.Lighten(0.12f), deep = ColorUtil.Hex("#140C1C");
            for (int i = 0; i < fine.Count; i++)
            {
                float t = i / (float)(fine.Count - 1);
                Vector2 dir = (i < fine.Count - 1 ? fine[i + 1] - fine[i] : fine[i] - fine[i - 1]).normalized;
                Vector2 side = new Vector2(-dir.y, dir.x);
                float w = width * Mathf.Pow(Mathf.Sin(Mathf.Lerp(0.06f, 0.94f, t) * Mathf.PI), 0.6f);
                float jl = rng.Range(0.75f, 1.35f), jr = rng.Range(0.75f, 1.35f);
                Vector3 L(Vector2 p, float lift)
                {
                    Vector3 wp = origin + rot * new Vector3(p.x, 0, p.y);
                    return new Vector3(wp.x - origin.x, IslandBuilder.Height(wp.x, wp.z) - origin.y + lift, wp.z - origin.z);
                }
                int dl = dark.AddVertex(L(fine[i] + side * w * 1.35f * jl, 0.03f), Vector3.up, rimOuter, Vector2.zero);
                int dr = dark.AddVertex(L(fine[i] - side * w * 1.35f * jr, 0.03f), Vector3.up, rimOuter, Vector2.zero);
                int cl = chasm.AddVertex(L(fine[i] + side * w * 0.72f * Mathf.Lerp(1f, jl, 0.5f), 0.04f), Vector3.up, deep, Vector2.zero);
                int cr = chasm.AddVertex(L(fine[i] - side * w * 0.72f * Mathf.Lerp(1f, jr, 0.5f), 0.04f), Vector3.up, deep, Vector2.zero);
                float core = w * (0.16f + 0.08f * Mathf.Sin(t * 37f));
                int bl = bright.AddVertex(L(fine[i] + side * core, 0.05f), Vector3.up, Color.white, Vector2.zero);
                int brr = bright.AddVertex(L(fine[i] - side * core, 0.05f), Vector3.up, Color.white, Vector2.zero);
                if (i > 0)
                {
                    dark.AddTriangle(pDL, dl, dr); dark.AddTriangle(pDL, dr, pDR);
                    chasm.AddTriangle(pCL, cl, cr); chasm.AddTriangle(pCL, cr, pCR);
                    bright.AddTriangle(pBL, bl, brr); bright.AddTriangle(pBL, brr, pBR);
                }
                pDL = dl; pDR = dr; pCL = cl; pCR = cr; pBL = bl; pBR = brr;
            }
        }

        // ------------------------------------------------------------------ the pocket arena

        public const float ArenaRadius = 22f;
        public static readonly Vector2 ArenaCenter = new Vector2(0f, 3f);

        /// <summary>
        /// A small one-landmass isle generated at runtime for a rift (slot 12+, kit "rift" wrapping the element's
        /// look). It is added to GameData.Isles for travel, never to IsleOrder, so it never shows on the portal list.
        /// </summary>
        public static IsleDef ArenaDef(RiftInstance r, RiftConfig cfg, string title, string goal)
        {
            var el = GameData.Element(r.Element);
            string elName = el != null ? el.displayName : r.Element.ToString();
            return new IsleDef
            {
                id = r.ZoneId,
                element = r.Element.ToString(),
                displayName = elName + " Rift" + (string.IsNullOrEmpty(title) ? "" : ": " + title),
                subtitle = goal,
                rankBand = GameData.RankLabel(r.Rank),
                minRank = "F",
                slot = Mathf.Max(12, cfg.arenaSlot),
                seed = 1 + Mathf.Abs(r.Seed) % 997,
                size = 0.7f,
                kit = "rift",
                landmasses = new[]
                {
                    new IsleLandmass
                    {
                        id = "pocket", x = 0, z = 0, baseHeight = 0f, noise = 0.12f, depth = 20f,
                        lobes = new[] { new IsleLobe { x = 0, z = 3, r = ArenaRadius }, new IsleLobe { x = 0, z = -11, r = 12f }, new IsleLobe { x = -9, z = 8, r = 11f }, new IsleLobe { x = 10, z = 7, r = 11f } }
                    }
                },
                flats = new[] { new IsleFlat { x = ArenaCenter.x, z = ArenaCenter.y, r = 15f } },
                arrival = new IslePoint { id = "arrival", x = 0, z = -14f, yaw = 0f },
                atmosphere = AtmosphereFor(r.Element),
                audio = new IsleAudio()
            };
        }

        /// <summary>The element isle's sky if it exists, otherwise an element-tinted twilight.</summary>
        public static IsleAtmosphere AtmosphereFor(ElementId e)
        {
            var isle = GameData.IsleFor(e);
            if (isle != null && isle.atmosphere != null) return isle.atmosphere;
            Color g = Glow(e);
            string H(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
            return new IsleAtmosphere
            {
                sunPitch = 34f, sunYaw = -40f, sunIntensity = 1.25f,
                sun = H(Color.Lerp(ColorUtil.Hex("#FFE2C8"), g, 0.25f)),
                ambientSky = H(Color.Lerp(ColorUtil.Hex("#8E8CE0"), g, 0.35f)),
                ambientEquator = H(Color.Lerp(ColorUtil.Hex("#C8BFE0"), g, 0.2f)),
                ambientGround = H(Color.Lerp(ColorUtil.Hex("#6E6488"), g, 0.15f)),
                haze = H(Color.Lerp(ColorUtil.Hex("#9C8FD6"), g, 0.35f)),
                fogDensity = 0.006f,
                skyZenith = H(Color.Lerp(ColorUtil.Hex("#2A1F5E"), g, 0.2f)),
                skyHorizon = H(Color.Lerp(ColorUtil.Hex("#B39CE8"), g, 0.45f)),
                skyWarm = H(g.Lighten(0.3f)),
                skyGround = H(Color.Lerp(ColorUtil.Hex("#4E3E8A"), g, 0.25f)),
                cloud = H(Color.Lerp(Color.white, g, 0.25f)),
                cloudShade = H(Color.Lerp(ColorUtil.Hex("#7A6AB8"), g, 0.3f)),
                cloudCover = 0.55f,
                veil = H(Color.Lerp(ColorUtil.Hex("#B8A8E0"), g, 0.3f))
            };
        }

        // ------------------------------------------------------------------ helpers for the challenges

        public static RiftMote Mote(Transform parent, Vector3 pos, Color glow)
        {
            var go = new GameObject("RiftMote");
            go.transform.SetParent(parent, true);
            go.transform.position = pos;
            var mb = new MeshBuilder();
            mb.Lathe(new List<Vector2> { new Vector2(0.001f, -0.3f), new Vector2(0.24f, 0f), new Vector2(0.001f, 0.36f) }, 6, (t, u) => Color.white);
            mb.FlatShade();
            var gem = PropFactory.Spawn("Gem", mb.ToMesh("RiftMoteGem"), MaterialLibrary.Emissive("rift_mote_" + ColorUtility.ToHtmlStringRGB(glow), glow.Lighten(0.5f), glow * 2.4f, 0.7f), new Vector3(0, 1f, 0), Quaternion.identity, Vector3.one, go.transform, false);
            MotherFx.MoteSparkle(go.transform, new Vector3(0, 1f, 0), glow);
            var m = go.AddComponent<RiftMote>();
            m.Gem = gem.transform;
            m.Glow = glow;
            return m;
        }

        public static RiftHazard Hazard(Transform parent, Vector3 pos, float radius, float warn, Color glow)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = "RiftHazard";
            go.transform.SetParent(parent, true);
            go.transform.position = pos + Vector3.up * 0.09f;
            go.transform.rotation = Quaternion.Euler(90, 0, 0);
            go.transform.localScale = Vector3.one * radius * 2f;
            var mat = MaterialLibrary.Marker(glow.WithAlpha(0.95f), Color.Lerp(glow, new Color(1f, 0.55f, 0.25f), 0.45f).WithAlpha(0.6f), 0f, 0.08f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var h = go.AddComponent<RiftHazard>();
            h.Mat = mat; h.Warn = Mathf.Max(0.2f, warn); h.Radius = radius; h.Glow = glow;
            return h;
        }
    }

    /// <summary>Animates an open fissure (pulsing glow, bobbing beacon, humming) and seals it.</summary>
    public class RiftFissureView : MonoBehaviour
    {
        public Light Light;
        public Transform Beacon;
        public AudioSource Hum;
        public ElementId Element;
        float _t, _seal = -1f;
        Vector3 _scale = Vector3.one;

        void Start()
        {
            _scale = transform.localScale;
            var s = GameSession.Instance;
            var clip = RiftAudio.Crack();
            if (clip != null && s != null && s.Settings != null) AudioSource.PlayClipAtPoint(clip, transform.position + Vector3.up, s.Settings.master * s.Settings.sfx * 0.9f);
            VfxFactory.SwirlBurst(transform.position + Vector3.up * 0.8f, RiftBuilder.Glow(Element));
        }

        void Update()
        {
            _t += Time.deltaTime;
            float k = 1f;
            if (_seal >= 0f)
            {
                _seal += Time.deltaTime;
                k = Mathf.Clamp01(1f - _seal / 0.9f);
                transform.localScale = _scale * Mathf.Max(0.02f, k);
                if (_seal >= 0.9f) { Destroy(gameObject); return; }
            }
            if (Light != null) Light.intensity = (1.3f + Mathf.Sin(_t * 3.1f) * 0.35f + Mathf.Sin(_t * 7.7f) * 0.15f) * k;
            if (Beacon != null)
            {
                Beacon.localPosition = new Vector3(0, 3.4f + Mathf.Sin(_t * 1.6f) * 0.25f, 0);
                Beacon.Rotate(0, 70f * Time.deltaTime, 0, Space.World);
            }
            var s = GameSession.Instance;
            if (Hum != null) Hum.volume = s != null && s.Settings != null ? s.Settings.master * Mathf.Max(s.Settings.ambience, 0.3f) * 0.75f * k : 0.5f;
        }

        public void Seal()
        {
            if (_seal >= 0f) return;
            _seal = 0f;
            VfxFactory.SwirlBurst(transform.position + Vector3.up * 0.6f, RiftBuilder.Glow(Element));
            VfxFactory.Poof(transform.position + Vector3.up * 0.3f, 1.4f);
        }
    }

    /// <summary>A glowing rift mote: walk through it to collect it.</summary>
    public class RiftMote : MonoBehaviour
    {
        public Transform Gem;
        public Color Glow;
        public Transform Collector;
        public System.Action<RiftMote> Collected;
        public float PickupRadius = 1.35f;
        float _phase;
        bool _done;

        void Start() { _phase = Random.value * 6f; }

        void Update()
        {
            if (_done) return;
            float t = Time.time + _phase;
            if (Gem != null)
            {
                Gem.localPosition = new Vector3(0, 1f + Mathf.Sin(t * 2.2f) * 0.18f, 0);
                Gem.Rotate(0, 120f * Time.deltaTime, 0, Space.World);
            }
            if (Collector == null) return;
            Vector3 d = Collector.position - transform.position;
            if (Mathf.Abs(d.y) < 2.5f && new Vector2(d.x, d.z).magnitude < PickupRadius) Collect();
        }

        public void Collect()
        {
            if (_done) return;
            _done = true;
            VfxFactory.Burst(transform.position + Vector3.up, Glow.Lighten(0.3f), 18, 2.4f, 0.22f, 0.7f, true);
            GameEvents.RaiseUiSound("pickup");
            Collected?.Invoke(this);
            Destroy(gameObject);
        }
    }

    /// <summary>A telegraph circle that fills up and pops; the session decides whether it caught the tamer.</summary>
    public class RiftHazard : MonoBehaviour
    {
        public Material Mat;
        public float Warn = 1.3f, Radius = 1.7f;
        public Color Glow;
        public System.Action<RiftHazard> Popped;
        float _t;

        void Update()
        {
            _t += Time.deltaTime;
            if (Mat != null) Mat.SetFloat("_Fill", Mathf.Clamp01(_t / Warn));
            if (_t < Warn) return;
            VfxFactory.Burst(transform.position + Vector3.up * 0.3f, Glow, 22, 3.2f, 0.25f, 0.6f, true, 0f, 1.5f);
            VfxFactory.RingPulse(transform.position, Glow, Radius, 0.45f);
            GameEvents.RaiseUiSound("spore");
            Popped?.Invoke(this);
            if (Mat != null) Destroy(Mat);
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// Look of a rift pocket: palette from the element's own kit (when that isle exists) and its own landmarks:
    /// a ring of tall crystal shards, a glowing sigil at the centre and floating rocks around the edge.
    /// The arena floor is kept open for the challenges.
    /// </summary>
    [IsleKit("rift")]
    public class RiftKit : IsleKit
    {
        IsleKit _inner;
        bool _innerBroken;

        IsleKit Inner(IsleBuildContext ctx)
        {
            if (_inner == null)
            {
                try { _inner = IsleKit.For(new IsleDef { id = ctx.Def.id, element = ctx.Def.element }); }
                catch { _inner = new GenericIsleKit(); }
                if (_inner is RiftKit) _inner = new GenericIsleKit();
            }
            return _innerBroken ? null : _inner;
        }

        T Safe<T>(IsleBuildContext ctx, System.Func<IsleKit, T> f, T fallback)
        {
            var k = Inner(ctx);
            if (k == null) return fallback;
            try { return f(k); }
            catch { _innerBroken = true; return fallback; }
        }

        public override Color Ground(IsleBuildContext ctx, Vector2 local, float height, int level, float slope, float rim)
        {
            Color c = Safe(ctx, k => k.Ground(ctx, local, height, level, slope, rim), base.Ground(ctx, local, height, level, slope, rim));
            Color glow = RiftBuilder.Glow(ctx.Def.Element);
            // Mottled light and shadow patches, a darker rim, and thin glowing veins of wild magic.
            float m = Noise.Fbm2(local.x * 0.11f + 5f, local.y * 0.11f - 3f, 3, 7f);
            c = Color.Lerp(c.Darken(0.22f), c.Lighten(0.12f), MathUtil.Smooth(0.25f, 0.75f, m));
            c = Color.Lerp(c, Color.Lerp(c, ColorUtil.Hex("#3E2E58"), 0.5f), MathUtil.Smooth(4f, 0f, rim) * 0.5f);
            float vein = 1f - Mathf.Abs(Noise.Fbm2(local.x * 0.07f - 11f, local.y * 0.07f + 4f, 3, 9f) * 2f - 1f);
            float d = (local - RiftBuilder.ArenaCenter).magnitude;
            c = Color.Lerp(c, glow.Lighten(0.2f), MathUtil.Smooth(0.9f, 0.97f, vein) * 0.75f * MathUtil.Smooth(19f, 8f, d));
            c = Color.Lerp(c, Color.Lerp(c, glow, 0.25f), MathUtil.Smooth(11f, 0f, d) * 0.35f);
            return c;
        }
        public override Color CliffLip(IsleBuildContext ctx) => Safe(ctx, k => k.CliffLip(ctx), base.CliffLip(ctx));
        public override Color[] Strata(IsleBuildContext ctx) => Safe(ctx, k => k.Strata(ctx), base.Strata(ctx));
        public override Material CliffMaterial(IsleBuildContext ctx) => Safe(ctx, k => k.CliffMaterial(ctx), base.CliffMaterial(ctx));
        public override Material GroundMaterial(IsleBuildContext ctx) => Safe(ctx, k => k.GroundMaterial(ctx), base.GroundMaterial(ctx));
        public override Color PathCenter(IsleBuildContext ctx) => Safe(ctx, k => k.PathCenter(ctx), base.PathCenter(ctx));
        public override Color PathEdge(IsleBuildContext ctx) => Safe(ctx, k => k.PathEdge(ctx), base.PathEdge(ctx));
        public override Color PlazaStone(IsleBuildContext ctx) => Safe(ctx, k => k.PlazaStone(ctx), base.PlazaStone(ctx));
        public override (Color baseCol, Color tip)? GrassColors(IsleBuildContext ctx) => Safe(ctx, k => k.GrassColors(ctx), base.GrassColors(ctx));
        public override float GrassDensity => 0.8f;

        public override void Landmarks(IsleBuildContext ctx)
        {
            var e = ctx.Def.Element;
            Color glow = RiftBuilder.Glow(e);
            Vector2 c = RiftBuilder.ArenaCenter;
            ctx.Reserve(c, 10.2f);
            // Glowing sigil: two rune rings and spokes on the arena floor.
            var sigil = new MeshBuilder();
            foreach (float r in new[] { 5.5f, 9.5f })
            {
                int segs = 72;
                for (int s = 0; s < segs; s++)
                {
                    if (s % 6 == 5) continue;
                    float a0 = s / (float)segs * Mathf.PI * 2f, a1 = (s + 1) / (float)segs * Mathf.PI * 2f;
                    Vector3 P(float a, float rr) { Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr; return new Vector3(p.x, ctx.Shape.LocalHeight(p) + 0.06f, p.y); }
                    sigil.Quad(P(a0, r - 0.12f), P(a0, r + 0.12f), P(a1, r + 0.12f), P(a1, r - 0.12f), Color.white);
                }
            }
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 p0 = c + d * 5.7f, p1 = c + d * 9.3f, side = new Vector2(-d.y, d.x) * 0.09f;
                Vector3 W(Vector2 p) => new Vector3(p.x, ctx.Shape.LocalHeight(p) + 0.06f, p.y);
                sigil.Quad(W(p0 - side), W(p1 - side), W(p1 + side), W(p0 + side), Color.white);
            }
            PropFactory.Spawn("RiftSigil", sigil.ToMesh("RiftSigil"), MaterialLibrary.Emissive("rift_sigil_" + e, glow.Lighten(0.4f), glow * 1.6f), Vector3.zero, Quaternion.identity, Vector3.one, ctx.Root, false);

            // Tall crystal shards in a ring.
            var shard = new MeshBuilder();
            shard.Lathe(new List<Vector2> { new Vector2(0.55f, -0.3f), new Vector2(0.7f, 0.8f), new Vector2(0.55f, 3.2f), new Vector2(0.001f, 4.4f) }, 5, (t, u) => Color.Lerp(glow.Darken(0.35f), glow.Lighten(0.5f), t));
            shard.FlatShade();
            var shardMesh = shard.ToMesh("RiftShard");
            var shardMat = MaterialLibrary.Emissive("rift_shard_" + e, glow.Lighten(0.2f), glow * 0.9f, 0.8f);
            for (int i = 0; i < 9; i++)
            {
                float a = (i + 0.5f) / 9f * Mathf.PI * 2f;
                Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 16.8f;
                if (!ctx.Shape.InsideLand(p, 2.2f) || (p - new Vector2(ctx.Def.arrival.x, ctx.Def.arrival.z)).magnitude < 9f) continue;
                var go = ctx.Prop("RiftShard", shardMesh, shardMat, p, ctx.Rng.Range(0f, 360f), ctx.Rng.Range(0.8f, 1.3f), 0.6f, 0.2f);
                go.transform.localRotation *= Quaternion.Euler(ctx.Rng.Range(-10f, 10f), 0, ctx.Rng.Range(-10f, 10f));
            }

            // Floating rocks drifting around the pocket.
            var mat = MaterialLibrary.Toon("cliff", default);
            for (int i = 0; i < 10; i++)
            {
                float a = ctx.Rng.Range(0f, Mathf.PI * 2f);
                float r = ctx.Rng.Range(30f, 44f);
                var mb = new MeshBuilder();
                float s = ctx.Rng.Range(0.8f, 2.4f);
                mb.Lathe(new List<Vector2> { new Vector2(0.02f, -2.2f * s), new Vector2(0.5f * s, -1.3f * s), new Vector2(1.1f * s, -0.3f * s), new Vector2(1.2f * s, 0), new Vector2(0.01f, 0.05f) }, 7,
                    (t, u) => t > 0.75f ? glow.Darken(0.2f) : Color.Lerp(ColorUtil.Hex("#4E4460"), ColorUtil.Hex("#7C7090"), t), (t, u) => 1f + Mathf.Sin(u * 19f + i) * 0.18f);
                mb.FlatShade();
                var go = PropFactory.Spawn("FloatingRock", mb.ToMesh("RiftFloatingRock"), mat, new Vector3(Mathf.Cos(a) * r, ctx.Rng.Range(-10f, 4f), Mathf.Sin(a) * r), Quaternion.identity, Vector3.one, ctx.Root, false);
                var bob = go.AddComponent<FloatingBob>();
                bob.Amplitude = ctx.Rng.Range(0.3f, 0.8f);
                bob.Speed = ctx.Rng.Range(0.2f, 0.5f);
            }
        }

        public override void Populate(IsleBuildContext ctx)
        {
            Color glow = RiftBuilder.Glow(ctx.Def.Element);
            var rocks = new[] { PropFactory.Rock(0, ColorUtil.Hex("#8A8098"), false), PropFactory.Rock(1, ColorUtil.Hex("#9A90A8"), false) };
            var rmat = MaterialLibrary.RockMat("rift_rock", 0.5f, 0f, 0.8f);
            var crystal = PropFactory.CrystalCluster(7, glow.Darken(0.25f), glow.Lighten(0.55f));
            var cmat = MaterialLibrary.Emissive("rift_crystal_" + ctx.Def.Element, glow.Lighten(0.3f), glow * 1.2f, 0.6f);
            for (int i = 0; i < 60; i++)
            {
                if (!ctx.TryRandomPoint(1.8f, out var p, 1.6f)) continue;
                if ((p - RiftBuilder.ArenaCenter).magnitude < 12.5f && ctx.Rng.Chance(0.6f)) continue;   // keep most of the play area open
                if (ctx.Rng.Chance(0.4f)) ctx.Prop("RiftCrystal", crystal, cmat, p, ctx.Rng.Range(0f, 360f), ctx.Rng.Range(0.8f, 1.6f), 0.4f);
                else ctx.Prop("Rock", rocks[ctx.Rng.Range(0, 2)], rmat, p, ctx.Rng.Range(0f, 360f), ctx.Rng.Range(0.7f, 1.7f), 0.45f, 0.1f);
            }
        }

        public override void Ambience(IsleBuildContext ctx)
        {
            Color glow = RiftBuilder.Glow(ctx.Def.Element);
            VfxFactory.Motes(ctx.Root, ctx.World(0, 3) + Vector3.up * 2f, 22f, 80);
            MotherFx.ElementBurstLoop(ctx.Root, ctx.ToLocal(ctx.GroundLocal(RiftBuilder.ArenaCenter.x, RiftBuilder.ArenaCenter.y)) + Vector3.up * 0.3f, ctx.Def.Element, glow, 9f);
        }
    }

    /// <summary>Small particle effects for the Mother Island districts and rifts.</summary>
    public static class MotherFx
    {
        static string Key(Color c) => ColorUtility.ToHtmlStringRGBA(c);
        static Material Glow(Color c) => MaterialLibrary.Particle("mfx_glow_" + Key(c), TextureFactory.SoftCircle(), c, true, 1.6f);
        static Material Soft(Color c) => MaterialLibrary.Particle("mfx_soft_" + Key(c), TextureFactory.SoftCircle(), c, false, 1f);
        static Material Sparkle(Color c) => MaterialLibrary.Particle("mfx_sparkle_" + Key(c), TextureFactory.Sparkle(), c, true, 2f);

        static Gradient Fade(Color c, float peak = 0.15f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0), new GradientColorKey(c, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, peak), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0, 1) });
            return g;
        }

        public static ParticleSystem Embers(Transform parent, Vector3 localPos, Color c, float radius, float rate)
        {
            var ps = VfxFactory.Make("Embers", parent, localPos, Glow(c));
            var m = ps.main; m.loop = true; m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f); m.maxParticles = 60; m.gravityModifier = -0.15f;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius;
            var n = ps.noise; n.enabled = true; n.strength = 0.4f; n.frequency = 0.8f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.1f);
            ps.Play();
            return ps;
        }

        public static ParticleSystem Snowfall(Transform parent, Vector3 localPos, float radius)
        {
            var ps = VfxFactory.Make("Snow", parent, localPos, Glow(new Color(1f, 1f, 1f, 0.85f)));
            var m = ps.main; m.loop = true; m.startLifetime = 5f; m.startSpeed = 0.1f; m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            m.maxParticles = 120; m.gravityModifier = 0.03f;
            var em = ps.emission; em.rateOverTime = 18f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(radius * 2f, 0.2f, radius * 1.4f);
            var n = ps.noise; n.enabled = true; n.strength = 0.3f; n.frequency = 0.3f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.1f);
            ps.Play();
            return ps;
        }

        public static ParticleSystem Wisps(Transform parent, Vector3 localPos, Color c, float radius)
        {
            var ps = VfxFactory.Make("Wisps", parent, localPos, Glow(c));
            var m = ps.main; m.loop = true; m.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f); m.startSpeed = 0.15f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.32f); m.maxParticles = 24;
            var em = ps.emission; em.rateOverTime = 4f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius; sh.scale = new Vector3(1, 0.35f, 1);
            var n = ps.noise; n.enabled = true; n.strength = 0.5f; n.frequency = 0.35f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.3f);
            ps.Play();
            return ps;
        }

        public static ParticleSystem Steam(Transform parent, Vector3 localPos, Color? tint = null, float rate = 5f)
        {
            var ps = VfxFactory.Make("Steam", parent, localPos, Soft((tint ?? Color.white).WithAlpha(0.45f)));
            var m = ps.main; m.loop = true; m.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.8f); m.maxParticles = 40;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 12f; sh.radius = 0.15f; sh.rotation = new Vector3(-90, 0, 0);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.2f);
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2f));
            ps.Play();
            return ps;
        }

        public static ParticleSystem Sparks(Transform parent, Vector3 localPos, Color c)
        {
            var ps = VfxFactory.Make("Sparks", parent, localPos, Sparkle(c));
            var m = ps.main; m.loop = true; m.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.35f); m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f); m.maxParticles = 60;
            var em = ps.emission; em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 6, 10, 0, 0.9f) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.2f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.05f);
            ps.Play();
            return ps;
        }

        public static ParticleSystem Breeze(Transform parent, Vector3 localPos)
        {
            var ps = VfxFactory.Make("Breeze", parent, localPos, Glow(new Color(0.9f, 0.97f, 1f, 0.6f)));
            var m = ps.main; m.loop = true; m.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.4f); m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f); m.maxParticles = 50;
            var em = ps.emission; em.rateOverTime = 14f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(4f, 2.4f, 1.5f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.x = new ParticleSystem.MinMaxCurve(1.6f, 2.4f); vel.y = new ParticleSystem.MinMaxCurve(-0.1f, 0.3f); vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.2f);
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.12f; r.lengthScale = 2f;
            ps.Play();
            return ps;
        }

        public static ParticleSystem MoteSparkle(Transform parent, Vector3 localPos, Color c)
        {
            var ps = VfxFactory.Make("MoteSparkle", parent, localPos, Sparkle(c), false);
            var m = ps.main; m.loop = true; m.startLifetime = 0.8f; m.startSpeed = 0.2f; m.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.25f); m.maxParticles = 20;
            var em = ps.emission; em.rateOverTime = 8f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.3f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.2f);
            ps.Play();
            return ps;
        }

        /// <summary>Rising column of soft glow over a fissure: reads as a beam from far away.</summary>
        public static ParticleSystem RiftColumn(Transform parent, Vector3 localPos, Color c)
        {
            var ps = VfxFactory.Make("RiftColumn", parent, localPos, Glow(c.WithAlpha(0.32f)));
            var m = ps.main; m.loop = true; m.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.2f); m.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f); m.maxParticles = 70;
            var em = ps.emission; em.rateOverTime = 16f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.55f; sh.rotation = new Vector3(-90, 0, 0);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.15f);
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1f, 1, 0.3f));
            ps.Play();
            return ps;
        }

        /// <summary>Element flavour rising from a crack: embers, frost mist, spores, wisps, dust, steam, sparks, wind.</summary>
        public static void ElementBurstLoop(Transform parent, Vector3 localPos, ElementId e, Color glow, float radius = 1.8f)
        {
            switch (e)
            {
                case ElementId.Fire: Embers(parent, localPos, ColorUtil.Hex("#FFB13B"), radius, 26f); Steam(parent, localPos, ColorUtil.Hex("#FFD2B0"), 4f); break;
                case ElementId.Ice: Steam(parent, localPos, ColorUtil.Hex("#DDF4FF"), 8f); Snowfall(parent, localPos + Vector3.up * 3f, radius + 1f); break;
                case ElementId.Ghost: Wisps(parent, localPos + Vector3.up * 1.2f, glow, radius); Steam(parent, localPos, ColorUtil.Hex("#C8B8E8"), 4f); break;
                case ElementId.Rock: Steam(parent, localPos, ColorUtil.Hex("#D8C8A8"), 6f); Embers(parent, localPos, ColorUtil.Hex("#FFD27A"), radius, 8f); break;
                case ElementId.Mechanical: Steam(parent, localPos, Color.white, 9f); Sparks(parent, localPos + Vector3.up * 0.3f, ColorUtil.Hex("#FFD27A")); break;
                case ElementId.Lightning: Sparks(parent, localPos + Vector3.up * 0.4f, ColorUtil.Hex("#FFF59A")); Embers(parent, localPos, ColorUtil.Hex("#FFF59A"), radius, 14f); break;
                case ElementId.Air: Breeze(parent, localPos + Vector3.up * 1f); Steam(parent, localPos, ColorUtil.Hex("#EAF8FF"), 5f); break;
                default: Embers(parent, localPos, glow, radius, 12f); Wisps(parent, localPos + Vector3.up, glow, radius); break;
            }
        }
    }

    /// <summary>Procedural rift sounds (a looping hum per element and a crack), generated once and cached.</summary>
    public static class RiftAudio
    {
        const int Rate = 22050;
        static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        public static AudioClip Hum(ElementId e)
        {
            string key = "rift_hum_" + e;
            if (Cache.TryGetValue(key, out var c)) return c;
            int n = Rate * 3;
            var d = new float[n];
            var rng = new System.Random(17 + (int)e);
            float noise = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float trem = 0.75f + 0.25f * Mathf.Sin(t * Mathf.PI * 2f * (2f / 3f));
                float v = Mathf.Sin(t * Mathf.PI * 2f * 70f) * 0.32f + Mathf.Sin(t * Mathf.PI * 2f * 105f) * 0.18f + Mathf.Sin(t * Mathf.PI * 2f * 140f) * 0.08f;
                noise = noise * 0.96f + ((float)rng.NextDouble() * 2f - 1f) * 0.04f;
                v += noise * 0.6f;
                switch (e)
                {
                    case ElementId.Fire: if (rng.NextDouble() < 0.0018) v += ((float)rng.NextDouble() - 0.5f) * 1.2f; break;
                    case ElementId.Ice: v += Mathf.Sin(t * Mathf.PI * 2f * 1260f + Mathf.Sin(t * 12.566f) * 3f) * 0.05f; break;
                    case ElementId.Lightning: v += (Mathf.Repeat(t * 110f, 1f) * 2f - 1f) * 0.07f * (0.5f + 0.5f * Mathf.Sin(t * 37.7f)); break;
                    case ElementId.Ghost: v += Mathf.Sin(t * Mathf.PI * 2f * 420f + Mathf.Sin(t * 4.19f) * 6f) * 0.06f; break;
                    case ElementId.Mechanical: v += (Mathf.Repeat(t * 4f, 1f) < 0.04f ? 0.35f : 0f) * Mathf.Sin(t * 3000f); break;
                    case ElementId.Air: v += noise * 1.2f * (0.5f + 0.5f * Mathf.Sin(t * 2.094f)); break;
                }
                d[i] = v * trem * 0.55f;
            }
            // Short cross-fade at the loop seam.
            int fade = Rate / 20;
            for (int i = 0; i < fade; i++) { float k = i / (float)fade; d[i] = d[i] * k + d[n - fade + i] * (1f - k); }
            c = AudioClip.Create(key, n - fade, 1, Rate, false);
            var trimmed = new float[n - fade];
            System.Array.Copy(d, 0, trimmed, 0, n - fade);
            c.SetData(trimmed, 0);
            Cache[key] = c;
            return c;
        }

        public static AudioClip Crack()
        {
            const string key = "rift_crack";
            if (Cache.TryGetValue(key, out var c)) return c;
            int n = (int)(Rate * 1.4f);
            var d = new float[n];
            var rng = new System.Random(5);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                lp = lp * 0.82f + ((float)rng.NextDouble() * 2f - 1f) * 0.18f;
                float thump = Mathf.Sin(t * Mathf.PI * 2f * Mathf.Lerp(90f, 40f, t)) * Mathf.Exp(-t * 4f);
                float rumble = lp * Mathf.Exp(-t * 3f) * 1.6f;
                float shimmer = Mathf.Sin(t * Mathf.PI * 2f * Mathf.Lerp(600f, 1400f, t)) * 0.12f * Mathf.Clamp01(t * 3f) * Mathf.Exp(-t * 2f);
                d[i] = (thump * 0.7f + rumble + shimmer) * 0.6f;
            }
            c = AudioClip.Create(key, n, 1, Rate, false);
            c.SetData(d, 0);
            Cache[key] = c;
            return c;
        }
    }
}
