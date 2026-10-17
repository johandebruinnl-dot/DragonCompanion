using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// [PROPOSED] Hatching Nest — the hub's "hatching/bonding space" (brief §4.1), placed at the heart of the Sky
    /// Overlook where the starters are presented. A low stone dais with a rune ring, a woven twig nest with a moss
    /// bed, and eight element crystals; the chosen element's crystal and the runes glow while an egg hatches.
    /// Presentation only.
    /// </summary>
    public class HatchingNest : MonoBehaviour
    {
        /// <summary>World point where an egg rests (bottom of the egg, on the moss bed).</summary>
        public Vector3 EggRest { get; private set; }

        readonly Dictionary<ElementId, Material> _crystals = new Dictionary<ElementId, Material>();
        readonly Dictionary<ElementId, Color> _crystalGlow = new Dictionary<ElementId, Color>();
        Material _runes;
        Color _runeColor = new Color(1f, 0.85f, 0.5f, 0.35f);
        ElementId? _lit;
        float _litAmount, _runePulse;

        public static HatchingNest Build(Transform parent, Vector3 center)
        {
            var root = new GameObject("HatchingNest");
            root.transform.SetParent(parent, false);
            root.transform.position = center;
            var nest = root.AddComponent<HatchingNest>();
            var rng = new Rng(808);

            // Stone dais.
            var dais = new MeshBuilder();
            Color stone = ColorUtil.Hex("#DCD2BE"), stoneDark = ColorUtil.Hex("#BDB09A");
            dais.Lathe(new List<Vector2>
            {
                new Vector2(1.22f, 0f), new Vector2(1.26f, 0.05f), new Vector2(1.2f, 0.13f), new Vector2(1.08f, 0.16f), new Vector2(0.001f, 0.16f)
            }, 40, (t, u) => t < 0.5f ? stoneDark : stone);
            PropFactory.Spawn("Dais", dais.ToMesh("NestDais"), MaterialLibrary.Toon("nest_stone", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.6f, Paint = 0.9f, Shade = new Color(0.66f, 0.7f, 0.86f) }),
                Vector3.zero, Quaternion.identity, Vector3.one, root.transform);

            // Rune ring on the dais (GroundMarker ring mode, own instance so it can pulse).
            var runes = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(runes.GetComponent<Collider>());
            runes.name = "Runes";
            runes.transform.SetParent(root.transform, false);
            runes.transform.localPosition = new Vector3(0, 0.165f, 0);
            runes.transform.localRotation = Quaternion.Euler(90, 0, 0);
            runes.transform.localScale = Vector3.one * 2.0f;
            nest._runes = MaterialLibrary.Marker(nest._runeColor, Color.clear, 1f, 0.06f);
            runes.GetComponent<MeshRenderer>().sharedMaterial = nest._runes;
            runes.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Woven twig ring + moss bed + a few feathers and blossoms.
            var twigs = new MeshBuilder();
            Color[] bark = { ColorUtil.Hex("#7A5234"), ColorUtil.Hex("#8E6A44"), ColorUtil.Hex("#5E3F27"), ColorUtil.Hex("#A07A4E") };
            for (int i = 0; i < 34; i++)
            {
                float a0 = rng.Range(0f, Mathf.PI * 2f), span = rng.Range(0.7f, 1.3f);
                float r = rng.Range(0.4f, 0.56f), h = rng.Range(0.2f, 0.36f);
                var pts = new List<Vector3>();
                var rad = new List<float>();
                for (int k = 0; k <= 6; k++)
                {
                    float a = a0 + span * k / 6f;
                    float wave = Mathf.Sin(k / 6f * Mathf.PI * 2f + i) * 0.03f;
                    pts.Add(new Vector3(Mathf.Cos(a) * (r + wave), h + Mathf.Sin(k / 6f * Mathf.PI) * 0.05f - 0.02f * k / 6f, Mathf.Sin(a) * (r + wave)));
                    rad.Add(Mathf.Lerp(0.032f, 0.018f, k / 6f));
                }
                Color c = bark[rng.Range(0, bark.Length)];
                twigs.Tube(pts, rad, 5, (t, aa) => c, false, false);
            }
            // Outer flare so the nest sits on the dais.
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f + rng.Range(-0.2f, 0.2f);
                Vector3 inner = new Vector3(Mathf.Cos(a) * 0.45f, 0.28f, Mathf.Sin(a) * 0.45f);
                Vector3 outer = new Vector3(Mathf.Cos(a + 0.4f) * 0.72f, 0.17f, Mathf.Sin(a + 0.4f) * 0.72f);
                twigs.Tube(new List<Vector3> { inner, (inner + outer) * 0.5f + Vector3.up * 0.03f, outer }, new List<float> { 0.026f, 0.02f, 0.01f }, 4, (t, aa) => bark[i % bark.Length], false, false);
            }
            twigs.Disc(new Vector3(0, 0.215f, 0), 0.46f, 24, ColorUtil.Hex("#6FAE4A"), true);
            for (int i = 0; i < 9; i++)
            {
                float a = rng.Range(0f, Mathf.PI * 2f), r = rng.Range(0.18f, 0.38f);
                twigs.Ellipsoid(new Vector3(Mathf.Cos(a) * r, 0.23f, Mathf.Sin(a) * r), new Vector3(0.07f, 0.025f, 0.035f), 4, 6, _ => ColorUtil.Hex("#FFF6E6"));
            }
            for (int i = 0; i < 7; i++)
            {
                float a = rng.Range(0f, Mathf.PI * 2f);
                PropFactory.AddFlower(twigs, new Vector3(Mathf.Cos(a) * 0.62f, 0.16f, Mathf.Sin(a) * 0.62f), rng, PropFactory.FlowerColors[i % PropFactory.FlowerColors.Length], 0.9f);
            }
            PropFactory.Spawn("Nest", twigs.ToMesh("NestTwigs"), MaterialLibrary.Toon("nest_twigs", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.5f, Paint = 0.8f, Shade = new Color(0.62f, 0.66f, 0.84f) }),
                Vector3.zero, Quaternion.identity, Vector3.one, root.transform);

            // Eight element crystals around the rim (clockwise from the north).
            var els = GameData.StarterElements;
            for (int i = 0; i < els.Length; i++)
            {
                var def = GameData.Element(els[i]);
                Color glow = def != null ? def.Glow : Color.white;
                Color baseC = def != null ? def.Primary : Color.gray;
                float a = (90f - 22.5f - i * 45f) * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Cos(a), 0.14f, Mathf.Sin(a)) * 1.0f;
                p.y = 0.14f;
                var mat = new Material(MaterialLibrary.Toon("nest_crystal_base", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.5f, Paint = 0.2f, Rim = new Color(1f, 1f, 1f, 0.5f) }))
                { name = "nest_crystal_" + els[i] };
                mat.SetColor("_EmissionColor", glow * 0.18f);
                nest._crystals[els[i]] = mat;
                nest._crystalGlow[els[i]] = glow;
                PropFactory.Spawn("Crystal_" + els[i], PropFactory.CrystalCluster(i, Color.Lerp(baseC, Color.white, 0.25f), Color.Lerp(glow, Color.white, 0.5f)), mat,
                    p, Quaternion.Euler(0, i * 37f, 0), Vector3.one * 0.32f, root.transform);
            }

            var col = root.AddComponent<CapsuleCollider>();
            col.radius = 1.2f;
            col.height = 2.6f;
            col.center = new Vector3(0, 0.4f, 0);
            root.layer = IslandBuilder.ObstacleLayer;
            nest.EggRest = center + new Vector3(0, 0.22f, 0);
            return nest;
        }

        /// <summary>Lights the given element's crystal and the runes (null = back to idle).</summary>
        public void Glow(ElementId? element) => _lit = element;

        void Update()
        {
            _litAmount = Mathf.MoveTowards(_litAmount, _lit.HasValue ? 1f : 0f, Time.deltaTime * 1.2f);
            _runePulse += Time.deltaTime * (_lit.HasValue ? 2.4f : 0.8f);
            float pulse = 0.75f + 0.25f * Mathf.Sin(_runePulse);
            Color rc = _lit.HasValue && _crystalGlow.TryGetValue(_lit.Value, out var g) ? Color.Lerp(_runeColor, g, _litAmount) : _runeColor;
            _runes.SetColor("_Color", rc.WithAlpha(Mathf.Lerp(0.3f, 0.95f, _litAmount) * pulse));
            foreach (var kv in _crystals)
            {
                bool on = _lit.HasValue && kv.Key == _lit.Value;
                float k = on ? Mathf.Lerp(0.18f, 2.2f * pulse, _litAmount) : Mathf.Lerp(0.18f, 0.06f, _litAmount);
                kv.Value.SetColor("_EmissionColor", _crystalGlow[kv.Key] * k);
            }
        }
    }
}
