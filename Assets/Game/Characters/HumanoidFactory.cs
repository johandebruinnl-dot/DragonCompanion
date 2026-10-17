using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    public enum Outfit { Tamer, Mentor, Shopkeeper, Teacher, Guide, Banker, Auctioneer, Merchant, Warden }

    /// <summary>
    /// Procedural stylised humans (player tamer + NPCs). Exactly 1.6 world units tall, feet at y = 0, facing +Z.
    /// Limbs are separate transforms animated by HumanoidRig.
    /// </summary>
    public static class HumanoidFactory
    {
        public class Look
        {
            public Color Skin = ColorUtil.Hex("#F2C9A0");
            public Color Hair = ColorUtil.Hex("#7A4A2A");
            public Color Top = ColorUtil.Hex("#2F8F83");
            public Color TopTrim = ColorUtil.Hex("#F4D27A");
            public Color Pants = ColorUtil.Hex("#5B4A7A");
            public Color Boots = ColorUtil.Hex("#6B4428");
            public Color Cape = ColorUtil.Hex("#C8423A");
            public Color Eye = ColorUtil.Hex("#3B2A1E");
            public Color Accent = ColorUtil.Hex("#B8E986");
        }

        /// <summary>One-off look for the next figure built (isle guides tinted per element); cleared after use.</summary>
        public static Look PendingLook;

        public static Look LookFor(Outfit o)
        {
            if (PendingLook != null) return PendingLook;
            switch (o)
            {
                case Outfit.Guide:
                    return new Look { Skin = ColorUtil.Hex("#E8B98E"), Hair = ColorUtil.Hex("#5A3A22"), Top = ColorUtil.Hex("#4E7F3A"), TopTrim = ColorUtil.Hex("#E9D9A6"), Pants = ColorUtil.Hex("#6B5236"), Boots = ColorUtil.Hex("#4A3220"), Cape = ColorUtil.Hex("#8A6A3A"), Eye = ColorUtil.Hex("#2F4A2A"), Accent = ColorUtil.Hex("#9FE07A") };
                case Outfit.Mentor:
                    return new Look { Skin = ColorUtil.Hex("#EBC09A"), Hair = ColorUtil.Hex("#E8E4DC"), Top = ColorUtil.Hex("#2E4C8F"), TopTrim = ColorUtil.Hex("#E9C46A"), Pants = ColorUtil.Hex("#2E4C8F"), Boots = ColorUtil.Hex("#4A3426"), Cape = ColorUtil.Hex("#7C3AA6"), Eye = ColorUtil.Hex("#2B2B3A"), Accent = ColorUtil.Hex("#7FD6FF") };
                case Outfit.Shopkeeper:
                    return new Look { Skin = ColorUtil.Hex("#F5D2B0"), Hair = ColorUtil.Hex("#C8552E"), Top = ColorUtil.Hex("#5E9E44"), TopTrim = ColorUtil.Hex("#F6EBC8"), Pants = ColorUtil.Hex("#7A5236"), Boots = ColorUtil.Hex("#5A3A24"), Cape = ColorUtil.Hex("#F6EBC8"), Eye = ColorUtil.Hex("#2F5A2A"), Accent = ColorUtil.Hex("#FF9FC0") };
                case Outfit.Teacher:
                    return new Look { Skin = ColorUtil.Hex("#D9A27A"), Hair = ColorUtil.Hex("#D8D8E8"), Top = ColorUtil.Hex("#6A4C9C"), TopTrim = ColorUtil.Hex("#F2D48A"), Pants = ColorUtil.Hex("#3E2F5E"), Boots = ColorUtil.Hex("#3A2A1E"), Cape = ColorUtil.Hex("#3E2F5E"), Eye = ColorUtil.Hex("#2A2A44"), Accent = ColorUtil.Hex("#A0F0FF") };
                // [PROPOSED] Mother Island district NPCs.
                case Outfit.Banker:
                    return new Look { Skin = ColorUtil.Hex("#E8B98E"), Hair = ColorUtil.Hex("#3A2A22"), Top = ColorUtil.Hex("#2E3A5E"), TopTrim = ColorUtil.Hex("#E9C46A"), Pants = ColorUtil.Hex("#2B2B3A"), Boots = ColorUtil.Hex("#2A1E18"), Cape = ColorUtil.Hex("#2E3A5E"), Eye = ColorUtil.Hex("#2B2B3A"), Accent = ColorUtil.Hex("#E9C46A") };
                case Outfit.Auctioneer:
                    return new Look { Skin = ColorUtil.Hex("#F2C9A0"), Hair = ColorUtil.Hex("#C8783A"), Top = ColorUtil.Hex("#8E2E3E"), TopTrim = ColorUtil.Hex("#F4D27A"), Pants = ColorUtil.Hex("#3E2F2E"), Boots = ColorUtil.Hex("#4A3220"), Cape = ColorUtil.Hex("#8E2E3E"), Eye = ColorUtil.Hex("#3B2A1E"), Accent = ColorUtil.Hex("#FF9FC0") };
                case Outfit.Merchant:
                    return new Look { Skin = ColorUtil.Hex("#D9A27A"), Hair = ColorUtil.Hex("#4A3226"), Top = ColorUtil.Hex("#5E7FB8"), TopTrim = ColorUtil.Hex("#F6EBC8"), Pants = ColorUtil.Hex("#6B5236"), Boots = ColorUtil.Hex("#4A3220"), Cape = ColorUtil.Hex("#F6EBC8"), Eye = ColorUtil.Hex("#2F4A2A"), Accent = ColorUtil.Hex("#FFD27A") };
                case Outfit.Warden:
                    return new Look { Skin = ColorUtil.Hex("#E0B48C"), Hair = ColorUtil.Hex("#E8E4DC"), Top = ColorUtil.Hex("#3A4E8A"), TopTrim = ColorUtil.Hex("#9FE7FF"), Pants = ColorUtil.Hex("#2E3A6A"), Boots = ColorUtil.Hex("#3A2A1E"), Cape = ColorUtil.Hex("#4A3A7A"), Eye = ColorUtil.Hex("#2A3A5A"), Accent = ColorUtil.Hex("#9FE7FF") };
                default:
                    return new Look();
            }
        }

        public static bool HasCape(Outfit o) => o == Outfit.Tamer || o == Outfit.Mentor || o == Outfit.Warden;
        public static bool HasStaff(Outfit o) => o == Outfit.Tamer || o == Outfit.Mentor || o == Outfit.Warden;
        public static float CapeLength(Outfit o) => o == Outfit.Mentor ? 1.0f : o == Outfit.Warden ? 0.95f : 0.68f;

        public static Material BodyMaterial() => MaterialLibrary.Toon("human_body", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 1f, Paint = 0.15f, OutlineTint = 0.3f, Rim = new Color(1f, 0.96f, 0.9f, 0.35f) });
        static Material GlowMaterial(Outfit outfit, Look look) => MaterialLibrary.Emissive("human_glow_" + outfit + "_" + ColorUtility.ToHtmlStringRGB(look.Accent), Color.white, look.Accent * 1.8f);

        public static HumanoidRig Create(string name, Outfit outfit)
        {
            // An imported image-to-3D model (if present) supplies the body; the procedural rig still animates it.
            var imported = HumanoidModelImport.TryCreate(name, outfit);
            if (imported != null) return imported;
            return CreateProcedural(name, outfit);
        }

        /// <summary>The fully procedural figure (also the stand-in the auto-rig test bakes).</summary>
        public static HumanoidRig CreateProcedural(string name, Outfit outfit)
        {
            var look = LookFor(outfit);
            var root = new GameObject(name);
            var rig = root.AddComponent<HumanoidRig>();
            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            rig.Model = model;

            var mat = BodyMaterial();
            var glow = GlowMaterial(outfit, look);
            var eyeShine = MaterialLibrary.Emissive("eye_shine", Color.white, Color.white * 1.4f);
            bool robe = outfit == Outfit.Mentor || outfit == Outfit.Teacher || outfit == Outfit.Warden;

            // ---------------------------------------------------------------- hips & legs
            var hips = Node("Hips", model, new Vector3(0, 0.78f, 0));
            rig.Hips = hips;
            rig.Legs = new Transform[2];
            rig.Shins = new Transform[2];
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? 1f : -1f;
                var thigh = Node(s == 0 ? "ThighL" : "ThighR", hips, new Vector3(0.095f * side, -0.02f, 0));
                var tb = new MeshBuilder();
                tb.Tube(new List<Vector3> { Vector3.zero, new Vector3(0, -0.36f, 0.0f) }, new List<float> { 0.075f, 0.06f }, 10, (t, a) => look.Pants);
                tb.Sphere(Vector3.zero, 0.075f, look.Pants, 6, 10);
                Attach(thigh, tb, mat);
                var shin = Node("Shin", thigh, new Vector3(0, -0.36f, 0));
                var sb = new MeshBuilder();
                sb.Sphere(Vector3.zero, 0.06f, look.Pants, 6, 10);
                sb.Tube(new List<Vector3> { Vector3.zero, new Vector3(0, -0.2f, 0), new Vector3(0, -0.34f, 0) }, new List<float> { 0.058f, 0.066f, 0.07f }, 10, (t, a) => t < 0.3f ? look.Pants : look.Boots);
                sb.Ellipsoid(new Vector3(0, -0.36f, 0.04f), new Vector3(0.07f, 0.05f, 0.12f), 8, 10, d => d.y < -0.4f ? look.Boots.Darken(0.35f) : look.Boots);
                sb.Tube(new List<Vector3> { new Vector3(0, -0.18f, 0), new Vector3(0, -0.15f, 0) }, new List<float> { 0.072f, 0.072f }, 10, (t, a) => look.TopTrim.Darken(0.2f));
                Attach(shin, sb, mat);
                rig.Legs[s] = thigh;
                rig.Shins[s] = shin;
            }
            rig.LegLength = 0.76f;

            // ---------------------------------------------------------------- torso
            var torso = Node("Torso", hips, Vector3.zero);
            rig.Torso = torso;
            var tor = new MeshBuilder();
            if (robe)
            {
                var prof = new List<Vector2> { new Vector2(0.29f, -0.74f), new Vector2(0.25f, -0.4f), new Vector2(0.2f, -0.05f), new Vector2(0.19f, 0.2f), new Vector2(0.2f, 0.36f), new Vector2(0.12f, 0.46f), new Vector2(0.06f, 0.5f) };
                tor.Lathe(prof, 18, (t, u) => t < 0.04f ? look.TopTrim : look.Top, (t, u) => 1f + Mathf.Sin(u * Mathf.PI * 10f) * 0.02f * (1f - t));
                tor.Disc(new Vector3(0, -0.74f, 0), 0.29f, 18, look.Top.Darken(0.4f), false);
                // Front trim stripe.
                tor.Box(new Vector3(0, -0.1f, 0.2f), new Vector3(0.06f, 0.9f, 0.02f), look.TopTrim);
            }
            else
            {
                var prof = new List<Vector2> { new Vector2(0.2f, -0.16f), new Vector2(0.18f, 0.0f), new Vector2(0.17f, 0.2f), new Vector2(0.19f, 0.36f), new Vector2(0.12f, 0.45f), new Vector2(0.06f, 0.48f) };
                tor.Lathe(prof, 16, (t, u) => t < 0.12f ? look.TopTrim : look.Top);
                tor.Disc(new Vector3(0, -0.16f, 0), 0.2f, 16, look.Top.Darken(0.4f), false);
            }
            // Belt + buckle.
            tor.Tube(new List<Vector3> { new Vector3(0, 0.02f, 0), new Vector3(0, 0.07f, 0) }, new List<float> { robe ? 0.205f : 0.185f, robe ? 0.2f : 0.18f }, 16, (t, a) => ColorUtil.Hex("#5A3A24"), false, false);
            tor.Box(new Vector3(0, 0.045f, robe ? 0.205f : 0.185f), new Vector3(0.06f, 0.05f, 0.02f), ColorUtil.Hex("#F2C94C"));
            if (outfit == Outfit.Tamer)
            {
                // Satchel strap and bag.
                var strap = new List<Vector3>();
                var sr = new List<float>();
                for (int i = 0; i <= 8; i++)
                {
                    float a = i / 8f * Mathf.PI * 2f;
                    strap.Add(new Vector3(Mathf.Cos(a) * 0.195f, 0.2f + Mathf.Cos(a) * 0.17f, Mathf.Sin(a) * 0.16f));
                    sr.Add(0.016f);
                }
                tor.Tube(strap, sr, 5, (t, a) => ColorUtil.Hex("#7A4A2A"), false, false);
                tor.Box(new Vector3(-0.2f, 0.0f, 0.02f), new Vector3(0.08f, 0.16f, 0.18f), ColorUtil.Hex("#8A5A32"), ColorUtil.Hex("#9A6A3A"));
            }
            if (outfit == Outfit.Shopkeeper || outfit == Outfit.Merchant)
            {
                // Apron (merchants wear theirs in the shop's accent colour).
                tor.Box(new Vector3(0, -0.02f, 0.175f), new Vector3(0.26f, 0.4f, 0.02f), outfit == Outfit.Merchant ? look.Cape : ColorUtil.Hex("#F6EBC8"));
                if (outfit == Outfit.Merchant) tor.Box(new Vector3(0, 0.05f, 0.187f), new Vector3(0.12f, 0.08f, 0.01f), look.Accent);
            }
            if (outfit == Outfit.Banker)
            {
                // Waistcoat with gold buttons and a pocket watch chain.
                tor.Box(new Vector3(0, 0.14f, 0.168f), new Vector3(0.22f, 0.3f, 0.025f), look.Top.Darken(0.35f));
                for (int i = 0; i < 3; i++) tor.Sphere(new Vector3(0, 0.06f + i * 0.08f, 0.185f), 0.012f, look.TopTrim, 3, 4);
                tor.Tube(new List<Vector3> { new Vector3(0.02f, 0.1f, 0.185f), new Vector3(0.06f, 0.07f, 0.186f), new Vector3(0.09f, 0.1f, 0.184f) }, new List<float> { 0.005f, 0.005f, 0.005f }, 3, (t, a) => look.TopTrim);
            }
            if (outfit == Outfit.Banker || outfit == Outfit.Auctioneer)
            {
                // Bow tie.
                Color tie = outfit == Outfit.Banker ? ColorUtil.Hex("#C8322B") : look.TopTrim;
                tor.Ellipsoid(new Vector3(0.035f, 0.42f, 0.135f), new Vector3(0.035f, 0.025f, 0.015f), 4, 6, _ => tie);
                tor.Ellipsoid(new Vector3(-0.035f, 0.42f, 0.135f), new Vector3(0.035f, 0.025f, 0.015f), 4, 6, _ => tie);
                tor.Sphere(new Vector3(0, 0.42f, 0.145f), 0.014f, tie.Darken(0.2f), 3, 4);
            }
            Attach(torso, tor, mat);
            if (outfit == Outfit.Tamer)
            {
                // Pants skirt over thighs (short tunic hem).
                var hem = new MeshBuilder();
                var prof = new List<Vector2> { new Vector2(0.235f, -0.24f), new Vector2(0.21f, -0.12f), new Vector2(0.19f, -0.02f) };
                hem.Lathe(prof, 16, (t, u) => t < 0.3f ? look.TopTrim : look.Top);
                Attach(torso, hem, mat);
            }

            // Cape (tamer / mentor) — a curved strip hanging from the shoulders.
            if (HasCape(outfit)) AddCape(rig, torso, new Vector3(0, 0.42f, -0.12f), outfit, look, mat, 1f);

            // ---------------------------------------------------------------- arms
            rig.Arms = new Transform[2];
            rig.Forearms = new Transform[2];
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? 1f : -1f;
                var arm = Node(s == 0 ? "ArmL" : "ArmR", torso, new Vector3(0.215f * side, 0.38f, 0));
                arm.localRotation = Quaternion.Euler(0, 0, 8f * side);
                var ab = new MeshBuilder();
                Color sleeve = robe ? look.Top : look.Top;
                ab.Sphere(Vector3.zero, 0.07f, sleeve, 6, 10);
                ab.Tube(new List<Vector3> { Vector3.zero, new Vector3(0, -0.25f, 0) }, new List<float> { 0.062f, 0.052f }, 10, (t, a) => sleeve);
                Attach(arm, ab, mat);
                var fore = Node("Forearm", arm, new Vector3(0, -0.25f, 0));
                var fb = new MeshBuilder();
                fb.Sphere(Vector3.zero, 0.052f, sleeve, 6, 8);
                if (robe)
                    fb.Lathe(new List<Vector2> { new Vector2(0.05f, 0f), new Vector2(0.07f, -0.14f), new Vector2(0.085f, -0.2f) }, 10, (t, u) => t > 0.7f ? look.TopTrim : sleeve);
                else
                    fb.Tube(new List<Vector3> { Vector3.zero, new Vector3(0, -0.2f, 0.0f) }, new List<float> { 0.05f, 0.045f }, 10, (t, a) => t > 0.75f ? look.TopTrim : look.Skin);
                fb.Ellipsoid(new Vector3(0, -0.25f, 0.01f), new Vector3(0.05f, 0.06f, 0.045f), 8, 8, _ => look.Skin);
                Attach(fore, fb, mat);
                rig.Arms[s] = arm;
                rig.Forearms[s] = fore;
            }

            // Staff in the right hand (tamer, mentor).
            if (HasStaff(outfit)) AddStaff(rig, rig.Forearms[1], new Vector3(0, -0.25f, 0.03f), outfit, mat, glow);

            // ---------------------------------------------------------------- head
            var neck = Node("Neck", torso, new Vector3(0, 0.46f, 0));
            var head = Node("Head", neck, new Vector3(0, 0.05f, 0));
            rig.Head = head;
            var hb = new MeshBuilder();
            hb.Tube(new List<Vector3> { new Vector3(0, -0.06f, 0), new Vector3(0, 0.04f, 0) }, new List<float> { 0.05f, 0.05f }, 8, (t, a) => look.Skin, false, false);
            // Head ellipsoid: top of head ends at exactly 1.6.
            const float headCenterY = 0.15f;
            hb.Ellipsoid(new Vector3(0, headCenterY, 0.01f), new Vector3(0.155f, 0.16f, 0.15f), 14, 18, d => look.Skin);
            hb.Ellipsoid(new Vector3(0.155f, 0.13f, 0.0f), new Vector3(0.025f, 0.04f, 0.03f), 5, 6, _ => look.Skin.Darken(0.05f));
            hb.Ellipsoid(new Vector3(-0.155f, 0.13f, 0.0f), new Vector3(0.025f, 0.04f, 0.03f), 5, 6, _ => look.Skin.Darken(0.05f));
            hb.Ellipsoid(new Vector3(0, 0.105f, 0.158f), new Vector3(0.018f, 0.022f, 0.018f), 5, 6, _ => look.Skin.Darken(0.06f));
            Color blush = Color.Lerp(look.Skin, ColorUtil.Hex("#FF8FA3"), 0.45f);
            hb.Ellipsoid(new Vector3(0.085f, 0.085f, 0.125f), new Vector3(0.026f, 0.014f, 0.01f), 5, 6, _ => blush);
            hb.Ellipsoid(new Vector3(-0.085f, 0.085f, 0.125f), new Vector3(0.026f, 0.014f, 0.01f), 5, 6, _ => blush);
            // Smile.
            var sm = new List<Vector3>();
            var smr = new List<float>();
            for (int i = 0; i <= 6; i++)
            {
                float x = Mathf.Lerp(-0.035f, 0.035f, i / 6f);
                sm.Add(new Vector3(x, 0.055f + Mathf.Pow(Mathf.Abs(x) / 0.035f, 2) * 0.01f, 0.15f - Mathf.Abs(x) * 0.4f));
                smr.Add(0.005f);
            }
            hb.Tube(sm, smr, 4, (t, a) => ColorUtil.Hex("#7A3A32"));
            // Eyebrows.
            for (int s = -1; s <= 1; s += 2)
                hb.Tube(new List<Vector3> { new Vector3(0.03f * s, 0.205f, 0.145f), new Vector3(0.075f * s, 0.21f, 0.13f) }, new List<float> { 0.008f, 0.006f }, 4, (t, a) => look.Hair.Darken(0.3f));
            BuildHair(hb, outfit, look, headCenterY);
            Attach(head, hb, mat);

            // Eyes.
            rig.Eyes = new Transform[2];
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? 1f : -1f;
                var eye = Node(s == 0 ? "EyeL" : "EyeR", head, new Vector3(0.055f * side, 0.145f, 0.135f));
                eye.localRotation = Quaternion.Euler(0, 12f * side, 0);
                var eb = new MeshBuilder();
                eb.Ellipsoid(Vector3.zero, new Vector3(0.026f, 0.034f, 0.014f), 8, 10, _ => Color.white);
                eb.Ellipsoid(new Vector3(0, -0.003f, 0.009f), new Vector3(0.02f, 0.027f, 0.008f), 8, 10, d => Color.Lerp(look.Eye.Lighten(0.2f), look.Eye.Darken(0.3f), d.y * 0.5f + 0.5f));
                eb.Ellipsoid(new Vector3(0, -0.003f, 0.015f), new Vector3(0.01f, 0.014f, 0.004f), 6, 8, _ => ColorUtil.Hex("#140A12"));
                Attach(eye, eb, mat, false);
                var shine = new MeshBuilder();
                shine.Sphere(new Vector3(-0.007f * side, 0.01f, 0.018f), 0.0065f, Color.white, 5, 6);
                Attach(eye, shine, eyeShine, false);
                rig.Eyes[s] = eye;
            }
            if (outfit == Outfit.Teacher)
            {
                // Round spectacles.
                var gb = new MeshBuilder();
                for (int s = -1; s <= 1; s += 2)
                {
                    var ring = new List<Vector3>();
                    var rr = new List<float>();
                    for (int i = 0; i <= 16; i++)
                    {
                        float a = i / 16f * Mathf.PI * 2f;
                        ring.Add(new Vector3(0.055f * s + Mathf.Cos(a) * 0.04f, 0.145f + Mathf.Sin(a) * 0.04f, 0.16f));
                        rr.Add(0.0045f);
                    }
                    gb.Tube(ring, rr, 4, (t, a) => ColorUtil.Hex("#C9A44A"), false, false);
                }
                gb.Tube(new List<Vector3> { new Vector3(-0.015f, 0.15f, 0.165f), new Vector3(0.015f, 0.15f, 0.165f) }, new List<float> { 0.004f, 0.004f }, 4, (t, a) => ColorUtil.Hex("#C9A44A"));
                Attach(head, gb, mat);
            }

            rig.BlobShadow = DragonFactory.CreateBlobShadow(root.transform, 0.42f);
            rig.Initialise();
            return rig;
        }

        /// <summary>The cloth cape hanging from the shoulders; `pos` is its top centre in torso space.</summary>
        public static Transform AddCape(HumanoidRig rig, Transform torso, Vector3 pos, Outfit outfit, Look look, Material mat, float widthScale)
        {
            var capeNode = Node("Cape", torso, pos);
            var cb = new MeshBuilder();
            int rows = 6, cols = 6;
            float len = CapeLength(outfit);
            var idx = new int[rows + 1, cols + 1];
            for (int r = 0; r <= rows; r++)
            for (int c = 0; c <= cols; c++)
            {
                float u = c / (float)cols - 0.5f, v = r / (float)rows;
                float width = Mathf.Lerp(0.36f, 0.5f, v) * widthScale;
                float x = u * width;
                float z = -Mathf.Cos(u * Mathf.PI) * 0.06f - v * 0.08f;
                idx[r, c] = cb.AddVertex(new Vector3(x, -v * len, z), new Vector3(0, 0, -1), Color.Lerp(look.Cape, look.Cape.Darken(0.25f), v), new Vector2(u, v));
            }
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                cb.AddTriangle(idx[r, c], idx[r + 1, c], idx[r + 1, c + 1]);
                cb.AddTriangle(idx[r, c], idx[r + 1, c + 1], idx[r, c + 1]);
                cb.AddTriangle(idx[r, c], idx[r + 1, c + 1], idx[r + 1, c]);
                cb.AddTriangle(idx[r, c], idx[r, c + 1], idx[r + 1, c + 1]);
            }
            Attach(capeNode, cb, mat);
            rig.Cape = capeNode;
            return capeNode;
        }

        /// <summary>The wooden staff with its glowing gem, held at `pos` in the hand's (forearm's) space.</summary>
        public static Transform AddStaff(HumanoidRig rig, Transform forearm, Vector3 pos, Outfit outfit, Material mat, Material glow = null)
        {
            if (glow == null) glow = GlowMaterial(outfit, LookFor(outfit));
            var staff = Node("Staff", forearm, pos);
            staff.localRotation = Quaternion.Euler(-43f, 0, 0);
            var stb = new MeshBuilder();
            float sl = outfit == Outfit.Mentor ? 1.45f : 1.2f;
            Color wood = ColorUtil.Hex("#8A5A32");
            stb.Tube(new List<Vector3> { new Vector3(0, 0, -sl * 0.42f), new Vector3(0, 0, sl * 0.3f), new Vector3(0, 0.02f, sl * 0.55f) }, new List<float> { 0.02f, 0.024f, 0.03f }, 8, (t, a) => wood);
            // Curled head holding the gem.
            var curl = new List<Vector3>();
            var cr = new List<float>();
            for (int i = 0; i <= 10; i++)
            {
                float a = i / 10f * Mathf.PI * 1.6f;
                curl.Add(new Vector3(0, Mathf.Sin(a) * 0.09f + 0.02f, sl * 0.55f + 0.09f - Mathf.Cos(a) * 0.09f));
                cr.Add(Mathf.Lerp(0.03f, 0.012f, i / 10f));
            }
            stb.Tube(curl, cr, 6, (t, a) => wood.Lighten(0.1f));
            Attach(staff, stb, mat);
            var gem = new MeshBuilder();
            gem.Ellipsoid(new Vector3(0, 0.03f, sl * 0.55f + 0.09f), new Vector3(0.045f, 0.06f, 0.045f), 6, 8, _ => Color.white);
            Attach(staff, gem, glow, false);
            rig.Staff = staff;
            rig.StaffGem = staff.GetChild(staff.childCount - 1);
            return staff;
        }

        static void BuildHair(MeshBuilder hb, Outfit outfit, Look look, float cy)
        {
            Color h = look.Hair;
            switch (outfit)
            {
                case Outfit.Tamer:
                    hb.Ellipsoid(new Vector3(0, cy + 0.035f, -0.01f), new Vector3(0.165f, 0.135f, 0.16f), 10, 14,
                        d => d.y > -0.35f && !(d.z > 0.55f && d.y < 0.55f) ? h : look.Skin, d => d.y > -0.35f && !(d.z > 0.55f && d.y < 0.55f) ? 1f : 0.9f);
                    // Spiky tufts.
                    for (int i = 0; i < 7; i++)
                    {
                        float a = Mathf.Lerp(-1.2f, 1.2f, i / 6f);
                        Vector3 b = new Vector3(Mathf.Sin(a) * 0.12f, cy + 0.1f + Mathf.Cos(a) * 0.03f, Mathf.Cos(a) * 0.1f);
                        hb.Tube(new List<Vector3> { b, b + new Vector3(Mathf.Sin(a) * 0.05f, 0.06f, 0.06f), b + new Vector3(Mathf.Sin(a) * 0.07f, 0.04f, 0.12f) },
                            new List<float> { 0.045f, 0.025f, 0.002f }, 6, (t, aa) => h.Lighten(t * 0.15f), true, false);
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        float a = Mathf.Lerp(-0.9f, 0.9f, i / 3f);
                        Vector3 b = new Vector3(Mathf.Sin(a) * 0.1f, cy + 0.06f, -0.12f);
                        hb.Tube(new List<Vector3> { b, b + new Vector3(0, -0.04f, -0.06f), b + new Vector3(Mathf.Sin(a) * 0.03f, -0.1f, -0.07f) },
                            new List<float> { 0.04f, 0.025f, 0.002f }, 6, (t, aa) => h, true, false);
                    }
                    break;
                case Outfit.Mentor:
                    // Bald crown with a white fringe, bushy beard and a wizard-academy hat.
                    hb.Ellipsoid(new Vector3(0, cy - 0.01f, -0.04f), new Vector3(0.165f, 0.11f, 0.13f), 8, 12, d => d.z < 0.3f ? h : look.Skin);
                    hb.Ellipsoid(new Vector3(0, cy - 0.11f, 0.11f), new Vector3(0.12f, 0.14f, 0.09f), 10, 12, _ => h);
                    hb.Ellipsoid(new Vector3(0, cy - 0.21f, 0.12f), new Vector3(0.07f, 0.08f, 0.06f), 8, 10, _ => h);
                    hb.Ellipsoid(new Vector3(0.04f, cy - 0.05f, 0.155f), new Vector3(0.05f, 0.018f, 0.02f), 6, 8, _ => h);
                    hb.Ellipsoid(new Vector3(-0.04f, cy - 0.05f, 0.155f), new Vector3(0.05f, 0.018f, 0.02f), 6, 8, _ => h);
                    hb.Lathe(new List<Vector2> { new Vector2(0.24f, cy + 0.1f), new Vector2(0.2f, cy + 0.12f), new Vector2(0.15f, cy + 0.13f), new Vector2(0.14f, cy + 0.2f), new Vector2(0.09f, cy + 0.3f), new Vector2(0.03f, cy + 0.4f), new Vector2(0.005f, cy + 0.44f) },
                        16, (t, u) => t < 0.3f ? look.Top.Darken(0.15f) : (t < 0.42f ? look.TopTrim : look.Top), (t, u) => 1f + (t > 0.5f ? Mathf.Sin(u * 6.28f) * 0.08f * t : 0f));
                    break;
                case Outfit.Shopkeeper:
                    hb.Ellipsoid(new Vector3(0, cy + 0.03f, -0.015f), new Vector3(0.165f, 0.14f, 0.16f), 10, 14, d => d.y > -0.3f && !(d.z > 0.6f && d.y < 0.5f) ? h : look.Skin, d => d.y > -0.3f && !(d.z > 0.6f && d.y < 0.5f) ? 1f : 0.9f);
                    hb.Sphere(new Vector3(0, cy + 0.17f, -0.09f), 0.075f, h, 8, 10);
                    hb.Ellipsoid(new Vector3(0.1f, cy + 0.12f, 0.06f), new Vector3(0.025f, 0.025f, 0.012f), 5, 6, _ => ColorUtil.Hex("#FF9FC0"));
                    break;
                case Outfit.Teacher:
                    hb.Ellipsoid(new Vector3(0, cy + 0.02f, -0.02f), new Vector3(0.175f, 0.15f, 0.165f), 10, 14, d => d.y > -0.45f && !(d.z > 0.55f && d.y < 0.5f) ? h : look.Skin, d => d.y > -0.45f && !(d.z > 0.55f && d.y < 0.5f) ? 1f : 0.88f);
                    hb.Ellipsoid(new Vector3(0, cy - 0.06f, -0.08f), new Vector3(0.17f, 0.1f, 0.12f), 8, 10, _ => h);
                    break;
                case Outfit.Banker:
                {
                    // Neatly combed hair under a tall top hat, and a monocle.
                    hb.Ellipsoid(new Vector3(0, cy + 0.03f, -0.015f), new Vector3(0.165f, 0.13f, 0.16f), 10, 14, d => d.y > -0.3f && !(d.z > 0.6f && d.y < 0.5f) ? h : look.Skin, d => d.y > -0.3f && !(d.z > 0.6f && d.y < 0.5f) ? 1f : 0.9f);
                    hb.Lathe(new List<Vector2> { new Vector2(0.25f, cy + 0.1f), new Vector2(0.24f, cy + 0.125f), new Vector2(0.15f, cy + 0.13f), new Vector2(0.15f, cy + 0.2f), new Vector2(0.155f, cy + 0.42f), new Vector2(0.001f, cy + 0.43f) },
                        16, (t, u) => t > 0.35f && t < 0.55f ? look.TopTrim : ColorUtil.Hex("#22222E"));
                    var ring = new List<Vector3>(); var rr = new List<float>();
                    for (int i = 0; i <= 14; i++) { float a = i / 14f * Mathf.PI * 2f; ring.Add(new Vector3(-0.055f + Mathf.Cos(a) * 0.036f, 0.145f + Mathf.Sin(a) * 0.036f, 0.162f)); rr.Add(0.004f); }
                    hb.Tube(ring, rr, 3, (t, a) => look.TopTrim, false, false);
                    hb.Tube(new List<Vector3> { new Vector3(-0.09f, 0.13f, 0.155f), new Vector3(-0.15f, 0.0f, 0.12f) }, new List<float> { 0.002f, 0.002f }, 3, (t, a) => look.TopTrim, false, false);
                    break;
                }
                case Outfit.Auctioneer:
                    // Curly hair and a jaunty feathered hat.
                    hb.Ellipsoid(new Vector3(0, cy + 0.03f, -0.02f), new Vector3(0.17f, 0.14f, 0.165f), 10, 14, d => d.y > -0.3f && !(d.z > 0.6f && d.y < 0.5f) ? h : look.Skin, d => d.y > -0.3f && !(d.z > 0.6f && d.y < 0.5f) ? 1f : 0.9f);
                    for (int i = 0; i < 7; i++)
                    {
                        float a = Mathf.Lerp(-2.2f, 2.2f, i / 6f);
                        hb.Sphere(new Vector3(Mathf.Sin(a) * 0.16f, cy - 0.02f, Mathf.Cos(a) * -0.13f), 0.05f, h.Lighten(0.08f * (i % 2)), 5, 6);
                    }
                    hb.Lathe(new List<Vector2> { new Vector2(0.22f, cy + 0.11f), new Vector2(0.2f, cy + 0.14f), new Vector2(0.14f, cy + 0.15f), new Vector2(0.15f, cy + 0.24f), new Vector2(0.001f, cy + 0.27f) },
                        16, (t, u) => t > 0.3f && t < 0.5f ? look.TopTrim : look.Top.Darken(0.1f));
                    hb.Tube(new List<Vector3> { new Vector3(0.12f, cy + 0.2f, -0.04f), new Vector3(0.17f, cy + 0.32f, -0.12f), new Vector3(0.14f, cy + 0.42f, -0.22f) }, new List<float> { 0.025f, 0.02f, 0.004f }, 5, (t, a) => look.Accent, false, false);
                    break;
                case Outfit.Merchant:
                    // Short hair with a knotted head scarf in the shop's colour.
                    hb.Ellipsoid(new Vector3(0, cy + 0.03f, -0.015f), new Vector3(0.165f, 0.14f, 0.16f), 10, 14, d => d.y > -0.3f && !(d.z > 0.6f && d.y < 0.5f) ? h : look.Skin, d => d.y > -0.3f && !(d.z > 0.6f && d.y < 0.5f) ? 1f : 0.9f);
                    hb.Ellipsoid(new Vector3(0, cy + 0.07f, -0.02f), new Vector3(0.172f, 0.12f, 0.168f), 10, 14, d => d.y > 0.1f ? look.Cape : look.Skin, d => d.y > 0.1f ? 1f : 0.85f);
                    hb.Ellipsoid(new Vector3(0, cy + 0.04f, -0.17f), new Vector3(0.05f, 0.04f, 0.04f), 5, 6, _ => look.Cape.Darken(0.1f));
                    hb.Tube(new List<Vector3> { new Vector3(0.02f, cy + 0.03f, -0.18f), new Vector3(0.05f, cy - 0.08f, -0.2f) }, new List<float> { 0.03f, 0.01f }, 4, (t, a) => look.Cape.Darken(0.1f), false, false);
                    break;
                case Outfit.Warden:
                    // Silver hair framed by a deep hood with a glowing rune clasp.
                    hb.Ellipsoid(new Vector3(0, cy + 0.02f, -0.02f), new Vector3(0.168f, 0.14f, 0.16f), 10, 14, d => d.y > -0.3f && !(d.z > 0.6f && d.y < 0.5f) ? h : look.Skin, d => d.y > -0.3f && !(d.z > 0.6f && d.y < 0.5f) ? 1f : 0.9f);
                    hb.Ellipsoid(new Vector3(0, cy + 0.02f, -0.045f), new Vector3(0.205f, 0.2f, 0.2f), 10, 14, d => d.z > 0.45f ? look.Skin : look.Cape, d => d.z > 0.45f ? 0.6f : 1f);
                    hb.Lathe(new List<Vector2> { new Vector2(0.21f, cy - 0.2f), new Vector2(0.22f, cy - 0.12f), new Vector2(0.18f, cy - 0.06f) }, 14, (t, u) => look.Cape.Darken(0.1f));
                    hb.Ellipsoid(new Vector3(0, cy - 0.19f, 0.16f), new Vector3(0.03f, 0.03f, 0.015f), 4, 6, _ => look.Accent);
                    break;
                case Outfit.Guide:
                    // Short braid and a wide-brimmed explorer's hat with a feather.
                    hb.Ellipsoid(new Vector3(0, cy + 0.02f, -0.02f), new Vector3(0.168f, 0.14f, 0.16f), 10, 14, d => d.y > -0.3f && !(d.z > 0.6f && d.y < 0.5f) ? h : look.Skin, d => d.y > -0.3f && !(d.z > 0.6f && d.y < 0.5f) ? 1f : 0.9f);
                    hb.Tube(new List<Vector3> { new Vector3(0, cy - 0.02f, -0.14f), new Vector3(0, cy - 0.12f, -0.17f), new Vector3(0, cy - 0.22f, -0.15f) }, new List<float> { 0.045f, 0.035f, 0.02f }, 6, (t, a) => h, true, false);
                    hb.Lathe(new List<Vector2> { new Vector2(0.27f, cy + 0.09f), new Vector2(0.25f, cy + 0.11f), new Vector2(0.17f, cy + 0.12f), new Vector2(0.155f, cy + 0.2f), new Vector2(0.13f, cy + 0.26f), new Vector2(0.005f, cy + 0.27f) },
                        16, (t, u) => t < 0.35f ? look.Cape.Darken(0.1f) : (t < 0.5f ? look.TopTrim : look.Cape));
                    hb.Ellipsoid(new Vector3(0.12f, cy + 0.2f, -0.06f), new Vector3(0.02f, 0.09f, 0.03f), 4, 6, _ => look.Accent);
                    break;
            }
        }

        static Transform Node(string name, Transform parent, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        static void Attach(Transform node, MeshBuilder mb, Material mat, bool shadows = true)
        {
            var go = new GameObject("Mesh");
            go.transform.SetParent(node, false);
            go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh(node.name);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
