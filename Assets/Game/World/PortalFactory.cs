using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// [PROPOSED] Portal arches: a carved stone ring with element runes and a swirling glow, used for the isle
    /// portals on Mother Island and the return portal on every isle. Locked portals show a soft grey veil.
    /// </summary>
    public static class PortalFactory
    {
        public class Portal
        {
            public GameObject Root;
            public Renderer Swirl;
            public ParticleSystem Motes;
            public Vector3 Front;      // world point in front of the arch where the player stands
            Material _swirlMat;
            Color _color;

            public void SetLocked(bool locked)
            {
                if (_swirlMat == null) return;
                Color c = locked ? new Color(0.62f, 0.64f, 0.72f) : _color;
                _swirlMat.SetColor("_ShallowColor", c.WithAlpha(locked ? 0.3f : 0.75f));
                _swirlMat.SetColor("_DeepColor", c.Darken(0.35f).WithAlpha(locked ? 0.4f : 0.9f));
                _swirlMat.SetFloat("_Emission", locked ? 0.1f : 0.9f);
                if (Motes != null) { if (locked) Motes.Stop(); else if (!Motes.isPlaying) Motes.Play(); }
            }

            public void Bind(Material m, Color c) { _swirlMat = m; _color = c; }
        }

        /// <summary>Builds an arch facing +Z (local) at a world position; height ≈ 4.6 u, opening 2.6 u wide.</summary>
        public static Portal Arch(Transform parent, Vector3 worldPos, float yaw, Color glow, string name = "Portal")
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, true);
            root.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0, yaw, 0));

            Color stone = ColorUtil.Hex("#DCD2BF"), stoneDark = ColorUtil.Hex("#B4A890");
            var mb = new MeshBuilder();
            // Plinth steps.
            mb.Box(new Vector3(0, 0.1f, 0), new Vector3(4.6f, 0.2f, 2.2f), stoneDark);
            mb.Box(new Vector3(0, 0.28f, 0), new Vector3(3.9f, 0.16f, 1.6f), stone);
            // Ring of 14 carved blocks.
            const int blocks = 14;
            float rOuter = 2.15f, rInner = 1.55f, cy = 2.55f;
            for (int i = 0; i < blocks; i++)
            {
                float a0 = Mathf.Lerp(-Mathf.PI * 0.08f, Mathf.PI * 1.08f, i / (float)blocks);
                float a1 = Mathf.Lerp(-Mathf.PI * 0.08f, Mathf.PI * 1.08f, (i + 1) / (float)blocks);
                float am = (a0 + a1) * 0.5f;
                Vector3 c = new Vector3(Mathf.Cos(am) * (rOuter + rInner) * 0.5f, cy + Mathf.Sin(am) * (rOuter + rInner) * 0.5f, 0);
                mb.Matrix = Matrix4x4.TRS(c, Quaternion.Euler(0, 0, am * Mathf.Rad2Deg + 90f), Vector3.one);
                float len = (a1 - a0) * (rOuter + rInner) * 0.5f * 0.94f;
                mb.Box(Vector3.zero, new Vector3(len, rOuter - rInner, 0.75f), i % 2 == 0 ? stone : stoneDark);
                mb.ResetMatrix();
            }
            // Pillars down to the plinth.
            for (int s = -1; s <= 1; s += 2)
            {
                mb.Box(new Vector3(1.85f * s, 1.25f, 0), new Vector3(0.62f, 2.2f, 0.8f), stoneDark);
                mb.Box(new Vector3(1.85f * s, 2.4f, 0), new Vector3(0.78f, 0.18f, 0.92f), stone);
            }
            // Keystone with a rune gem socket.
            mb.Box(new Vector3(0, cy + 1.9f, 0), new Vector3(0.7f, 0.62f, 0.9f), stone);
            mb.FlatShade();
            var stoneMat = MaterialLibrary.Toon("portal_stone", new MaterialLibrary.ToonOptions
            {
                Color = Color.white, Texture = TextureFactory.PaintedRock(), Triplanar = true, WorldUV = 0.6f, Outline = 0.8f, Paint = 0.6f,
                Shade = new Color(0.66f, 0.68f, 0.84f), Moss = ColorUtil.Hex("#6BA040").WithAlpha(0.25f), Grime = 0.6f
            });
            var arch = PropFactory.Spawn("Arch", mb.ToMesh("PortalArch"), stoneMat, Vector3.zero, Quaternion.identity, Vector3.one, root.transform);
            arch.layer = IslandBuilder.ObstacleLayer;
            for (int s = -1; s <= 1; s += 2)
            {
                var col = new GameObject("Pillar").AddComponent<BoxCollider>();
                col.transform.SetParent(root.transform, false);
                col.transform.localPosition = new Vector3(1.85f * s, 1.6f, 0);
                col.size = new Vector3(0.7f, 3.2f, 0.9f);
                col.gameObject.layer = IslandBuilder.ObstacleLayer;
            }

            // Rune gems.
            var gem = new MeshBuilder();
            gem.Ellipsoid(new Vector3(0, cy + 1.9f, 0.46f), new Vector3(0.16f, 0.2f, 0.08f), 5, 6, _ => Color.white);
            for (int i = 0; i < 5; i++)
            {
                float a = Mathf.Lerp(0.2f, Mathf.PI - 0.2f, i / 4f);
                gem.Ellipsoid(new Vector3(Mathf.Cos(a) * 1.85f, cy + Mathf.Sin(a) * 1.85f, 0.39f), new Vector3(0.07f, 0.07f, 0.04f), 4, 5, _ => Color.white);
            }
            PropFactory.Spawn("Runes", gem.ToMesh("PortalRunes"), MaterialLibrary.Emissive("portal_rune_" + ColorUtility.ToHtmlStringRGB(glow), glow, glow * 2.2f), Vector3.zero, Quaternion.identity, Vector3.one, root.transform, false);

            // Swirling disc inside the ring.
            var disc = new MeshBuilder();
            int segs = 40;
            int center = disc.AddVertex(Vector3.zero, Vector3.forward, Color.white, new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2f;
                disc.AddVertex(new Vector3(Mathf.Cos(a) * rInner, Mathf.Sin(a) * rInner, 0), Vector3.forward, new Color(1, 1, 1, 0.2f), new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < segs; i++) disc.AddTriangle(center, center + i + 2, center + i + 1);
            var swirlMat = new Material(MaterialLibrary.WaterShader) { name = "portal_swirl" };
            swirlMat.SetColor("_ShallowColor", glow.WithAlpha(0.75f));
            swirlMat.SetColor("_DeepColor", glow.Darken(0.35f).WithAlpha(0.9f));
            swirlMat.SetColor("_FoamColor", Color.white);
            swirlMat.SetVector("_Flow", new Vector4(0.25f, 0.1f, 2.2f, 0.9f));
            swirlMat.SetFloat("_Emission", 0.9f);
            swirlMat.renderQueue = 2990;
            var swirl = PropFactory.Spawn("Swirl", disc.ToMesh("PortalSwirl"), swirlMat, new Vector3(0, cy, 0), Quaternion.identity, Vector3.one, root.transform, false);
            swirl.AddComponent<Spin>().Speed = 25f;

            var motes = VfxFactory.Make("PortalMotes", root.transform, new Vector3(0, cy, 0), MaterialLibrary.Particle("p_portal_" + ColorUtility.ToHtmlStringRGB(glow), TextureFactory.SoftCircle(), glow, true, 1.4f), false);
            var main = motes.main;
            main.startLifetime = 1.8f; main.startSpeed = 0.4f; main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f); main.maxParticles = 60;
            var em = motes.emission; em.rateOverTime = 24f;
            var sh = motes.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = rInner * 0.95f; sh.rotation = new Vector3(0, 0, 0);
            motes.Play();

            var light = new GameObject("Glow").AddComponent<Light>();
            light.transform.SetParent(root.transform, false);
            light.transform.localPosition = new Vector3(0, cy, 0.8f);
            light.type = LightType.Point;
            light.color = glow;
            light.range = 7f;
            light.intensity = 1.6f;
            light.shadows = LightShadows.None;

            MaterialLibrary.MakeOccluders(arch);
            var portal = new Portal { Root = root, Swirl = swirl.GetComponent<Renderer>(), Motes = motes, Front = root.transform.TransformPoint(new Vector3(0, 0, 2.2f)) };
            portal.Bind(swirlMat, glow);
            return portal;
        }
    }

    /// <summary>Constant rotation around the local forward axis (portal swirls) or up axis.</summary>
    public class Spin : MonoBehaviour
    {
        public float Speed = 30f;
        public bool AroundUp;
        void Update() => transform.Rotate(AroundUp ? Vector3.up : Vector3.forward, Speed * Time.deltaTime, Space.Self);
    }
}
