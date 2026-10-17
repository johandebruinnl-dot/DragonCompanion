using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>Shared bits for the Ghost Isle creature customisers.</summary>
    static class GhostCreatureParts
    {
        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        public static Mesh Cached(string key, Func<MeshBuilder> build)
        {
            if (Meshes.TryGetValue(key, out var m) && m != null) return m;
            m = build().ToMesh(key);
            Meshes[key] = m;
            return m;
        }

        public static Material Glass(string key, Color c, float k = 1.5f) => MaterialLibrary.Emissive("ghost_creature_glow_" + key, c.Lighten(0.35f), c * k);

        /// <summary>
        /// Adds a glowing part once the rig is running. The rig drives _EmissionColor on every renderer it collects
        /// at build time (hurt and telegraph flashes), which would switch an emissive part's own glow off.
        /// </summary>
        public static void GlowLater(CreatureBuilder b, int bone, string key, Func<MeshBuilder> build, Material mat)
        {
            var mesh = Cached(b.Def.id + "_" + key, build);
            Vector3 offset = -b.BonePos(bone);
            b.AfterBuild.Add((rig, bones) =>
            {
                var g = rig.GetComponent<GhostLateGlow>();
                if (g == null) g = rig.gameObject.AddComponent<GhostLateGlow>();
                g.Parts.Add((bones[bone], mesh, mat, offset));
            });
        }

        /// <summary>A little lantern hanging from a handle at <paramref name="handle"/> (model space).</summary>
        public static void Lantern(MeshBuilder frame, MeshBuilder glass, Vector3 handle, float s, Color metal)
        {
            var arc = new List<Vector3>(); var ar = new List<float>();
            for (int i = 0; i <= 6; i++)
            {
                float a = Mathf.Lerp(0f, Mathf.PI, i / 6f);
                arc.Add(handle + new Vector3(Mathf.Cos(a) * 0.05f * s, Mathf.Sin(a) * 0.045f * s - 0.045f * s, 0));
                ar.Add(0.008f * s);
            }
            frame.Tube(arc, ar, 4, (t, a) => metal, false, false);
            Vector3 top = handle - new Vector3(0, 0.04f * s, 0);
            frame.Matrix = Matrix4x4.Translate(top);
            frame.Lathe(new List<Vector2> { new Vector2(0.001f, -0.05f * s), new Vector2(0.075f * s, -0.05f * s), new Vector2(0.065f * s, -0.03f * s), new Vector2(0.015f * s, 0f) }, 6, (t, u) => metal);
            for (int i = 0; i < 4; i++)
            {
                float a = i / 4f * Mathf.PI * 2f + Mathf.PI / 4f;
                frame.Box(new Vector3(Mathf.Cos(a) * 0.05f * s, -0.11f * s, Mathf.Sin(a) * 0.05f * s), new Vector3(0.012f, 0.12f, 0.012f) * s, metal);
            }
            frame.Lathe(new List<Vector2> { new Vector2(0.001f, -0.18f * s), new Vector2(0.065f * s, -0.18f * s), new Vector2(0.055f * s, -0.165f * s) }, 6, (t, u) => metal);
            frame.ResetMatrix();
            glass.Matrix = Matrix4x4.Translate(top);
            glass.Lathe(new List<Vector2> { new Vector2(0.001f, -0.17f * s), new Vector2(0.035f * s, -0.17f * s), new Vector2(0.05f * s, -0.11f * s), new Vector2(0.035f * s, -0.055f * s), new Vector2(0.001f, -0.05f * s) }, 6, (t, u) => Color.white);
            glass.ResetMatrix();
        }
    }

    /// <summary>Spawns glowing parts after the rig has collected its renderers (see <see cref="GhostCreatureParts.GlowLater"/>).</summary>
    [UnityEngine.Scripting.Preserve]
    public class GhostLateGlow : MonoBehaviour
    {
        public readonly List<(Transform bone, Mesh mesh, Material mat, Vector3 offset)> Parts = new List<(Transform, Mesh, Material, Vector3)>();

        void Start()
        {
            foreach (var p in Parts)
            {
                if (p.bone == null || p.mesh == null) continue;
                var go = PropFactory.Spawn("Glow", p.mesh, p.mat, p.offset, Quaternion.identity, Vector3.one, p.bone, false);
                go.layer = p.bone.gameObject.layer;
            }
            Destroy(this);
        }
    }

    /// <summary>[PROPOSED] Lantern Wisp: a teal spirit with a flame curl, little nub arms and a warm lantern.</summary>
    [CreatureModel("lantern_wisp")]
    [UnityEngine.Scripting.Preserve]
    public class LanternWispModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            float Hs = b.Look.headSize;
            Vector3 hp = b.HeadPos, bp = b.BonePos(b.Body);
            // The trail stays spirit-teal; the lantern carries the warm light.
            foreach (var p in m.Prims) if (b.Tail.Contains(p.Bone)) p.Color = Color.Lerp(b.Primary, b.Belly, 0.45f);
            // A soft flame curl on top of the head.
            m.Cone(hp + new Vector3(0, 0.1f, -0.01f) * Hs, hp + new Vector3(0, 0.24f, -0.09f) * Hs, 0.065f * Hs, 0.016f * Hs, b.Head, b.Belly, 0.035f, 1f);
            m.Cone(hp + new Vector3(0, 0.24f, -0.09f) * Hs, hp + new Vector3(0, 0.27f, -0.01f) * Hs, 0.016f * Hs, 0.01f * Hs, b.Head, b.Belly, 0.012f, 1f);
            // Nub arms reaching forward to hold the lantern.
            for (int s = -1; s <= 1; s += 2)
                m.Ellipsoid(bp + new Vector3(0.1f * s, -0.02f, 0.14f), new Vector3(0.042f, 0.036f, 0.052f), b.Body, b.Primary, 0.03f, 1f);
            Vector3 handle = bp + new Vector3(0, 0.0f, 0.2f);
            var frame = new MeshBuilder();
            var glass = new MeshBuilder();
            GhostCreatureParts.Lantern(frame, glass, handle, 1.25f, ColorUtil.Hex("#3A3150"));
            b.Part(b.Body, "Lantern", frame, MaterialLibrary.VertexToon(0.7f));
            GhostCreatureParts.GlowLater(b, b.Body, "lantern_glass", () => glass, GhostCreatureParts.Glass("lantern", ColorUtil.Hex("#FFC45E")));
        }
    }

    /// <summary>[PROPOSED] Spectral Fox: cheek fluff, a chest ruff, dark ear tips, a crescent-moon mark and a spirit flame on its tail.</summary>
    [CreatureModel("spectral_fox")]
    [UnityEngine.Scripting.Preserve]
    public class SpectralFoxModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            var l = b.Look;
            float Hs = l.headSize, L = l.bodyLength, es = l.earSize;
            Vector3 hp = b.HeadPos, bp = b.BonePos(b.Body);
            for (int s = -1; s <= 1; s += 2)
            {
                m.Ellipsoid(hp + new Vector3(0.1f * s, -0.05f, -0.02f) * Hs, new Vector3(0.06f, 0.05f, 0.055f) * Hs, b.Head, b.Belly, 0.03f, 1f);
                Vector3 baseP = hp + new Vector3(0.075f * s, 0.095f, -0.03f) * Hs;
                Vector3 tip = baseP + new Vector3(0.035f * s, 0.12f, -0.02f) * Hs * es;
                m.PaintEllipsoid(Vector3.Lerp(baseP, tip, 0.88f), new Vector3(0.035f, 0.045f, 0.035f) * Hs * es, b.Secondary.Darken(0.15f), 0.35f);
            }
            m.Ellipsoid(bp + new Vector3(0, 0.04f, 0.26f * L), new Vector3(0.12f, 0.12f, 0.09f), b.Body, b.Belly, 0.05f, 1f);
            // Crescent-moon mark: a teal oval with a pale oval painted over its top half.
            m.PaintEllipsoid(hp + new Vector3(0, 0.095f, 0.095f) * Hs, new Vector3(0.05f, 0.032f, 0.045f) * Hs, b.Accent, 0.15f);
            m.PaintEllipsoid(hp + new Vector3(0, 0.113f, 0.1f) * Hs, new Vector3(0.046f, 0.026f, 0.045f) * Hs, b.Primary, 0.15f);
            // Spirit flame at the tip of the fluffy tail.
            if (b.Tail.Count > 0)
            {
                int last = b.Tail[b.Tail.Count - 1];
                Vector3 tip = b.BonePos(last) + new Vector3(0, 0.08f, -0.11f) * l.tailLength + new Vector3(0, 0.03f, -0.03f);
                GhostCreatureParts.GlowLater(b, last, "tail_flame", () =>
                {
                    var mb = new MeshBuilder();
                    mb.Ellipsoid(tip, new Vector3(0.055f, 0.06f, 0.055f), 6, 8, _ => Color.white);
                    mb.Matrix = Matrix4x4.Translate(tip + Vector3.up * 0.03f);
                    mb.Lathe(new List<Vector2> { new Vector2(0.045f, 0f), new Vector2(0.03f, 0.06f), new Vector2(0.001f, 0.12f) }, 6, (t, u) => Color.white);
                    mb.ResetMatrix();
                    return mb;
                }, GhostCreatureParts.Glass("fox_flame", ColorUtil.Hex("#7FF5EA"), 1.4f));
            }
        }
    }

    /// <summary>[PROPOSED] Shade Bat: enormous ears (Flyers have none), a head tuft, a pink nose and a fluffy chest.</summary>
    [CreatureModel("shade_bat")]
    [UnityEngine.Scripting.Preserve]
    public class ShadeBatModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            float Hs = b.Look.headSize, es = b.Look.earSize * 0.8f;
            Vector3 hp = b.HeadPos, bp = b.BonePos(b.Body);
            Color pink = ColorUtil.Hex("#F2A8C8");
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 baseP = hp + new Vector3(0.075f * s, 0.085f, -0.02f) * Hs;
                int ear = b.Bone(s > 0 ? "EarL" : "EarR", b.Head, baseP);
                b.Ears.Add(ear);
                Vector3 tip = baseP + new Vector3(0.09f * s, 0.2f, -0.03f) * Hs * es;
                m.Cone(baseP, tip, 0.072f * Hs * es, 0.02f * Hs, ear, b.Primary, 0.03f, 1f);
                m.PaintEllipsoid(Vector3.Lerp(baseP, tip, 0.45f) + new Vector3(0.005f * s, 0, 0.04f) * Hs, new Vector3(0.04f, 0.08f, 0.03f) * Hs * es, pink, 0.4f);
            }
            for (int i = 0; i < 3; i++)
                m.Ellipsoid(hp + new Vector3((i - 1) * 0.035f, 0.13f - Mathf.Abs(i - 1) * 0.012f, 0.02f) * Hs, Vector3.one * 0.036f * Hs, b.Head, b.Primary.Lighten(0.12f), 0.03f, 1f);
            m.Ellipsoid(hp + new Vector3(0, -0.01f, 0.137f) * Hs, new Vector3(0.03f, 0.022f, 0.02f) * Hs, b.Head, pink.Darken(0.12f), 0.01f, 1f);
            m.Ellipsoid(bp + new Vector3(0, 0.02f, 0.1f), new Vector3(0.1f, 0.1f, 0.06f), b.Body, b.Belly, 0.05f, 1f);
        }
    }

    /// <summary>
    /// [PROPOSED] Veil Keeper (and its Veil Echoes): a floating hooded spirit. The body becomes a robe with a hem,
    /// a hood with a floppy point frames the pale face, sleeved arms rise while it casts, and the Keeper carries a
    /// crescent staff with a moon lantern. Its "blink" (Veil Blink) is faked by <see cref="VeilKeeperBlink"/>.
    /// </summary>
    [CreatureModel("veil_keeper")]
    [UnityEngine.Scripting.Preserve]
    public class VeilKeeperModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            bool keeper = b.Def.id == "veil_keeper";
            var m = b.Sdf;
            var l = b.Look;
            float Hs = l.headSize, W = l.bodyWidth;
            Vector3 hp = b.HeadPos, bp = b.BonePos(b.Body);
            Color robe = b.Secondary, hood = b.Secondary.Darken(0.55f), trim = b.Accent;
            foreach (var p in m.Prims) if (p.Bone == b.Body || b.Tail.Contains(p.Bone)) p.Color = robe;
            // Robe skirt flaring to a hem; the Keeper floats, so the hem never touches the ground.
            m.Cone(bp + new Vector3(0, -0.02f, -0.02f), bp + new Vector3(0, -0.22f, -0.04f), 0.16f * W, 0.25f * W, b.Body, robe, 0.06f, 1f);
            m.PaintEllipsoid(bp + new Vector3(0, -0.255f, -0.04f), new Vector3(0.32f * W, 0.04f, 0.32f), trim, 0.3f);
            for (int k = 0; k < 3; k++) m.PaintEllipsoid(bp + new Vector3(0, 0.05f - k * 0.085f, 0.15f + k * 0.012f), Vector3.one * 0.026f, trim, 0.2f);
            // A pale, round face pushed forward out of a dark cowl, so the hood frames it from the front.
            m.Ellipsoid(hp + new Vector3(0, -0.01f, 0.055f) * Hs, new Vector3(0.125f, 0.12f, 0.1f) * Hs, b.Head, b.Belly, 0.03f, 1f);
            b.EyeDepth = 0.132f * Hs;   // eyes and mouth sit on the pushed-forward face
            m.Ellipsoid(hp + new Vector3(0, 0.04f, -0.06f) * Hs, new Vector3(0.19f, 0.19f, 0.165f) * Hs, b.Head, hood, 0.025f, 1f);
            // The hood's floppy point rises above the head and tips back, with a little teal pompom.
            m.Cone(hp + new Vector3(0, 0.16f, -0.06f) * Hs, hp + new Vector3(0.03f, 0.4f, -0.18f) * Hs, 0.11f * Hs, 0.022f * Hs, b.Head, hood, 0.04f, 1f);
            m.Ellipsoid(hp + new Vector3(0.03f, 0.41f, -0.19f) * Hs, Vector3.one * 0.035f * Hs, b.Head, trim, 0.01f, 1f);
            m.PaintEllipsoid(hp + new Vector3(0, -0.14f, 0.09f) * Hs, Vector3.one * 0.03f * Hs, trim, 0.2f);
            // A wavy sheet-ghost hem around the bottom of the robe.
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2f + 0.2f;
                m.Ellipsoid(bp + new Vector3(Mathf.Cos(a) * 0.2f * W, -0.24f, -0.04f + Mathf.Sin(a) * 0.19f), new Vector3(0.075f, 0.06f, 0.075f), b.Body, robe, 0.04f, 1f);
            }
            // Sculpt colours blend between neighbouring shapes, so the dark cowl and the pale face are painted on
            // (paint is applied after blending): the whole hood first, then the face oval over it.
            m.PaintEllipsoid(hp + new Vector3(0, 0.05f, -0.03f) * Hs, new Vector3(0.21f, 0.23f, 0.21f) * Hs, hood, 0.15f);
            m.PaintEllipsoid(hp + new Vector3(0, -0.01f, 0.13f) * Hs, new Vector3(0.11f, 0.105f, 0.07f) * Hs, b.Belly, 0.3f);
            // Sleeved arms with pale hands (the rig raises arms while casting).
            int staffArm = -1;
            Vector3 staffHand = Vector3.zero;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 sh = bp + new Vector3(0.14f * W * s, 0.07f, 0.02f);
                int arm = b.Bone(s > 0 ? "ArmL" : "ArmR", b.Body, sh);
                b.Arms.Add(arm);
                Vector3 wrist = sh + new Vector3(0.1f * W * s, -0.13f, 0.1f);
                m.Cone(sh, wrist, 0.05f, 0.078f, arm, robe, 0.03f, 1f);
                m.PaintEllipsoid(wrist, new Vector3(0.09f, 0.03f, 0.09f), trim, 0.3f);
                Vector3 hand = wrist + new Vector3(0, -0.025f, 0.03f);
                m.Ellipsoid(hand, Vector3.one * 0.04f, arm, b.Primary, 0.02f, 1f);
                if (s > 0) { staffArm = arm; staffHand = hand; }
            }
            if (!keeper || staffArm < 0) return;
            // Crescent staff with a hanging moon lantern.
            Color pale = ColorUtil.Hex("#DCD6F2");
            var staff = new MeshBuilder();
            var glass = new MeshBuilder();
            Vector3 bottom = staffHand + new Vector3(0, -0.22f, 0), top = staffHand + new Vector3(0, 0.3f, 0);
            staff.Tube(new List<Vector3> { bottom, staffHand, top }, new List<float> { 0.012f, 0.014f, 0.012f }, 6, (t, a) => pale);
            var arc = new List<Vector3>(); var ar = new List<float>();
            // A crescent moon (open to the side) sits on the staff; the lantern hangs inside it from its upper tip.
            for (int i = 0; i <= 12; i++)
            {
                float a = Mathf.Lerp(Mathf.PI / 3f, Mathf.PI * 5f / 3f, i / 12f);
                arc.Add(top + new Vector3(Mathf.Cos(a) * 0.1f, 0.1f + Mathf.Sin(a) * 0.1f, 0));
                ar.Add(Mathf.Lerp(0.006f, 0.022f, Mathf.Sin(i / 12f * Mathf.PI)));
            }
            staff.Tube(arc, ar, 5, (t, a) => pale, true, true);
            GhostCreatureParts.Lantern(staff, glass, top + new Vector3(0, 0.19f, 0), 0.75f, ColorUtil.Hex("#2E2848"));
            b.Part(staffArm, "MoonStaff", staff, MaterialLibrary.VertexToon(0.7f));
            GhostCreatureParts.GlowLater(b, staffArm, "moon_lantern", () => glass, GhostCreatureParts.Glass("moon_lantern", ColorUtil.Hex("#9FFFF0"), 1.5f));
            b.AfterBuild.Add((rig, bones) => rig.gameObject.AddComponent<VeilKeeperBlink>());
        }
    }

    /// <summary>
    /// Fakes the Veil Keeper's blink without a teleport: during Veil Blink's windup it fades into a swirl of mist
    /// (the model shrinks away), then pops back with a little bounce as the knockback ring goes off.
    /// </summary>
    [UnityEngine.Scripting.Preserve]
    public class VeilKeeperBlink : MonoBehaviour
    {
        EnemyController _e;
        CreatureRigBase _rig;
        Transform _model;
        Vector3 _scale;
        bool _vanished;
        float _pop = -1f;
        static readonly Color Mist = new Color(0.78f, 0.66f, 1f, 0.9f);

        void Start()
        {
            _e = GetComponent<EnemyController>();
            _rig = GetComponent<CreatureRig>();
            _model = (_rig as CreatureRig)?.Model;
            if (_model != null) _scale = _model.localScale;
        }

        void Update()
        {
            if (_e == null || _model == null || _e.Combatant == null || _e.Sim == null) return;
            var cast = _e.Combatant.Casting;
            bool blinking = cast != null && cast.Ability != null && cast.Ability.id == "veil_blink" && _e.Current != EnemyController.State.Calmed;
            Vector3 mid = transform.position + Vector3.up * _rig.Height * 0.5f;
            if (blinking)
            {
                float k = Mathf.InverseLerp(cast.StartedAt, cast.ResolveAt, _e.Sim.Time);
                float fade = MathUtil.Smooth(0.35f, 0.9f, k);
                if (!_vanished && k > 0.35f)
                {
                    _vanished = true;
                    VfxFactory.SwirlBurst(mid, Mist);
                    VfxFactory.Burst(mid, Mist, 26, 1.6f, 0.5f, 0.9f, false, -0.1f, 0.5f);
                }
                _model.localScale = new Vector3(_scale.x * (1f - fade * 0.92f), _scale.y * (1f - fade * 0.8f), _scale.z * (1f - fade * 0.92f));
                return;
            }
            if (_vanished)
            {
                _vanished = false;
                _pop = 0f;
                VfxFactory.Poof(mid, 1.6f);
                VfxFactory.Burst(mid, Mist, 30, 3.5f, 0.4f, 0.7f, true);
            }
            if (_pop >= 0f)
            {
                _pop += Time.deltaTime;
                float k = Mathf.Clamp01(_pop / 0.4f);
                float s = Mathf.Min(1f, k * 2.5f) * (1f + Mathf.Sin(k * Mathf.PI) * 0.18f);
                _model.localScale = _scale * Mathf.Max(0.05f, s);
                if (k >= 1f) { _pop = -1f; _model.localScale = _scale; }
            }
        }
    }
}
