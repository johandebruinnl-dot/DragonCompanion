using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    public class BuildingInfo
    {
        public GameObject Root;
        public Vector3 DoorPosition;     // world position just outside the door (interaction point)
        public Vector3 DoorForward;      // direction the door faces (out of the building)
        public Vector3 LabelAnchor;      // world position for the floating name banner
    }

    /// <summary>
    /// Fairy-tale buildings (half-timbered cottages, the Dragon Academy). Every building has a real door,
    /// exactly 2.2 units tall, and a box collider footprint so it is solid but reachable.
    /// Local space: front faces -Z, door centred on the front wall.
    /// </summary>
    public static class BuildingFactory
    {
        public const float DoorHeight = 2.2f;
        public const float DoorWidth = 1.3f;

        static Material RoofMat(Color c)
            => MaterialLibrary.Toon("roof_" + ColorUtility.ToHtmlStringRGB(c), new MaterialLibrary.ToonOptions
            {
                Color = c, Texture = TextureFactory.RoofTiles(), Outline = 0.9f
            });

        static Material BrickMat(Color c)
        {
            var m = MaterialLibrary.Toon("bricks_" + ColorUtility.ToHtmlStringRGB(c), new MaterialLibrary.ToonOptions { Color = c, Texture = TextureFactory.StoneBricks(), Outline = 0.9f, Grime = 1.1f, Paint = 0.8f });
            m.SetTextureScale("_BaseMap", new Vector2(0.5f, 0.67f));
            return m;
        }

        static Material WoodMat(Color c)
        {
            var m = MaterialLibrary.Toon("planks_" + ColorUtility.ToHtmlStringRGB(c), new MaterialLibrary.ToonOptions { Color = c, Texture = TextureFactory.WoodPlanks(), Outline = 0.9f });
            m.SetTextureScale("_BaseMap", new Vector2(1.6f, 0.6f));
            return m;
        }

        static Material Glass => MaterialLibrary.Emissive("window_glass", ColorUtil.Hex("#FFE7A8"), ColorUtil.Hex("#FFB040") * 1.1f, 0.6f);

        static GameObject Part(string name, Transform parent, MeshBuilder mb, Material mat, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh(name);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Gable roof with UVs in metres (for the tile texture). Ridge runs along X.</summary>
        static void Roof(MeshBuilder mb, Vector3 baseCenter, float width, float depth, float height, float overhang)
        {
            float hw = width * 0.5f + overhang, hd = depth * 0.5f + overhang;
            float slope = Mathf.Sqrt(hd * hd + height * height);
            Vector3 b = baseCenter;
            Vector3 fl = b + new Vector3(-hw, 0, -hd), fr = b + new Vector3(hw, 0, -hd);
            Vector3 bl = b + new Vector3(-hw, 0, hd), br = b + new Vector3(hw, 0, hd);
            Vector3 rl = b + new Vector3(-hw, height, 0), rr = b + new Vector3(hw, height, 0);
            Color w = Color.white;
            void Q(Vector3 a, Vector3 c1, Vector3 c2, Vector3 d, float uw)
            {
                Vector3 n = Vector3.Cross(c1 - a, c2 - a).normalized;
                int i0 = mb.AddVertex(a, n, w, new Vector2(0, 0));
                int i1 = mb.AddVertex(c1, n, w, new Vector2(0, slope));
                int i2 = mb.AddVertex(c2, n, w, new Vector2(uw, slope));
                int i3 = mb.AddVertex(d, n, w, new Vector2(uw, 0));
                mb.AddQuadIndices(i0, i1, i2, i3);
                // Thickness: underside.
                int j0 = mb.AddVertex(a, -n, w * 0.55f, Vector2.zero);
                int j1 = mb.AddVertex(c1, -n, w * 0.55f, Vector2.zero);
                int j2 = mb.AddVertex(c2, -n, w * 0.55f, Vector2.zero);
                int j3 = mb.AddVertex(d, -n, w * 0.55f, Vector2.zero);
                mb.AddQuadIndices(j0, j3, j2, j1);
            }
            Q(fl, rl, rr, fr, hw * 2f);
            Q(br, rr, rl, bl, hw * 2f);
        }

        static void Window(MeshBuilder frame, MeshBuilder glass, Vector3 center, float w, float h, Color frameColor, Color shutter, bool arched)
        {
            // Center lies on the wall surface; window protrudes slightly along -Z.
            frame.Box(center + new Vector3(0, -h * 0.5f - 0.06f, -0.06f), new Vector3(w + 0.3f, 0.1f, 0.18f), frameColor.Lighten(0.1f));
            frame.Box(center + new Vector3(-w * 0.5f - 0.05f, 0, -0.03f), new Vector3(0.1f, h, 0.1f), frameColor);
            frame.Box(center + new Vector3(w * 0.5f + 0.05f, 0, -0.03f), new Vector3(0.1f, h, 0.1f), frameColor);
            frame.Box(center + new Vector3(0, h * 0.5f + 0.05f, -0.03f), new Vector3(w + 0.2f, 0.1f, 0.1f), frameColor);
            frame.Box(center + new Vector3(0, 0, -0.04f), new Vector3(0.05f, h, 0.05f), frameColor);
            frame.Box(center + new Vector3(0, 0.05f, -0.04f), new Vector3(w, 0.05f, 0.05f), frameColor);
            if (shutter.a > 0)
            {
                frame.Box(center + new Vector3(-w * 0.5f - 0.32f, 0, -0.05f), new Vector3(w * 0.5f, h, 0.05f), shutter, shutter.Lighten(0.1f));
                frame.Box(center + new Vector3(w * 0.5f + 0.32f, 0, -0.05f), new Vector3(w * 0.5f, h, 0.05f), shutter, shutter.Lighten(0.1f));
            }
            glass.Box(center + new Vector3(0, 0, 0.0f), new Vector3(w, h, 0.04f), Color.white);
            if (arched)
            {
                glass.Matrix = Matrix4x4.TRS(center + new Vector3(0, h * 0.5f, 0), Quaternion.Euler(-90, 0, 0), new Vector3(1, 1, 1));
                glass.Disc(Vector3.zero, w * 0.5f, 12, Color.white, true);
                glass.ResetMatrix();
            }
        }

        static void Door(MeshBuilder frame, MeshBuilder door, Vector3 baseCenter, Color frameColor)
        {
            // Door slab (planks material), 2.2 tall including the rounded top.
            float rectH = DoorHeight - DoorWidth * 0.5f;
            door.Box(baseCenter + new Vector3(0, rectH * 0.5f, -0.02f), new Vector3(DoorWidth, rectH, 0.08f), Color.white);
            door.Matrix = Matrix4x4.TRS(baseCenter + new Vector3(0, rectH, -0.065f), Quaternion.Euler(-90, 0, 0), Vector3.one);
            door.Disc(Vector3.zero, DoorWidth * 0.5f, 14, Color.white, true);
            door.ResetMatrix();
            // Stone arch frame.
            var arch = new List<Vector3>();
            var r = new List<float>();
            for (int i = 0; i <= 12; i++)
            {
                float a = Mathf.PI * i / 12f;
                arch.Add(baseCenter + new Vector3(Mathf.Cos(a) * (DoorWidth * 0.5f + 0.1f), rectH + Mathf.Sin(a) * (DoorWidth * 0.5f + 0.1f), -0.08f));
                r.Add(0.1f);
            }
            frame.Tube(arch, r, 6, (t, a) => frameColor);
            frame.Box(baseCenter + new Vector3(-DoorWidth * 0.5f - 0.1f, rectH * 0.5f, -0.08f), new Vector3(0.2f, rectH, 0.2f), frameColor);
            frame.Box(baseCenter + new Vector3(DoorWidth * 0.5f + 0.1f, rectH * 0.5f, -0.08f), new Vector3(0.2f, rectH, 0.2f), frameColor);
            // Handle + step.
            frame.Sphere(baseCenter + new Vector3(0.4f, 1.0f, -0.1f), 0.05f, ColorUtil.Hex("#F2C94C"), 4, 6);
            frame.Box(baseCenter + new Vector3(0, 0.08f, -0.45f), new Vector3(DoorWidth + 0.8f, 0.16f, 0.7f), frameColor.Lighten(0.05f), frameColor.Lighten(0.12f));
        }

        // ------------------------------------------------------------------ cottage

        public static BuildingInfo Cottage(Transform parent, string name, Vector3 pos, float yaw, float width, float depth,
            Color wall, Color roof, Color timber, Color shutter, Color awning)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;
            root.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var t = root.transform;
            const float baseH = 0.45f, wallH = 3.8f, roofH = 2.6f;

            var stone = new MeshBuilder();
            stone.Box(new Vector3(0, baseH * 0.5f, 0), new Vector3(width + 0.3f, baseH, depth + 0.3f), Color.white);
            // Chimney.
            stone.Box(new Vector3(width * 0.28f, baseH + wallH + roofH * 0.6f, depth * 0.15f), new Vector3(0.7f, roofH * 1.2f, 0.7f), Color.white);
            Part("Stone", t, stone, BrickMat(ColorUtil.Hex("#CFC5B4")));

            var plaster = new MeshBuilder();
            plaster.Box(new Vector3(0, baseH + wallH * 0.5f, 0), new Vector3(width, wallH, depth), wall);
            // Gable ends (triangles) on left/right.
            float hw = width * 0.5f, hd = depth * 0.5f, top = baseH + wallH;
            plaster.Triangle(new Vector3(-hw, top, -hd), new Vector3(-hw, top, hd), new Vector3(-hw, top + roofH, 0), wall, wall, wall, true);
            plaster.Triangle(new Vector3(hw, top, hd), new Vector3(hw, top, -hd), new Vector3(hw, top + roofH, 0), wall, wall, wall, true);
            Part("Walls", t, plaster, MaterialLibrary.Toon("plaster_walls", new MaterialLibrary.ToonOptions
            {
                Color = Color.white, Texture = TextureFactory.Plaster(), Triplanar = true, WorldUV = 0.32f, Outline = 0.9f, Grime = 0.9f, Paint = 0.7f
            }));

            var frame = new MeshBuilder();
            var glass = new MeshBuilder();
            // Timber frame on the front.
            float fz = -hd - 0.02f;
            frame.Box(new Vector3(0, baseH + 0.08f, fz), new Vector3(width + 0.06f, 0.16f, 0.1f), timber);
            frame.Box(new Vector3(0, baseH + wallH * 0.55f, fz), new Vector3(width + 0.06f, 0.16f, 0.1f), timber);
            frame.Box(new Vector3(0, top - 0.08f, fz), new Vector3(width + 0.06f, 0.16f, 0.1f), timber);
            foreach (float x in new[] { -hw, -hw * 0.45f, hw * 0.45f, hw })
                frame.Box(new Vector3(x, baseH + wallH * 0.5f, fz), new Vector3(0.18f, wallH, 0.12f), timber);
            // Diagonal braces upstairs.
            for (int s = -1; s <= 1; s += 2)
            {
                frame.Matrix = Matrix4x4.TRS(new Vector3(s * hw * 0.72f, baseH + wallH * 0.78f, fz), Quaternion.Euler(0, 0, 40f * s), Vector3.one);
                frame.Box(Vector3.zero, new Vector3(0.14f, 1.9f, 0.1f), timber);
                frame.ResetMatrix();
            }
            // Side timbers.
            foreach (float sx in new[] { -hw - 0.02f, hw + 0.02f })
            {
                frame.Box(new Vector3(sx, baseH + wallH * 0.55f, 0), new Vector3(0.1f, 0.16f, depth), timber);
                frame.Box(new Vector3(sx, baseH + wallH * 0.5f, 0), new Vector3(0.12f, wallH, 0.18f), timber);
            }
            // Windows: two downstairs flanking the door, two upstairs, one in each gable side.
            Window(frame, glass, new Vector3(-hw * 0.72f, baseH + 1.55f, -hd), 0.85f, 1.0f, timber, shutter, false);
            Window(frame, glass, new Vector3(hw * 0.72f, baseH + 1.55f, -hd), 0.85f, 1.0f, timber, shutter, false);
            Window(frame, glass, new Vector3(-hw * 0.3f, baseH + wallH * 0.78f, -hd), 0.7f, 0.85f, timber, new Color(0, 0, 0, 0), true);
            Window(frame, glass, new Vector3(hw * 0.3f, baseH + wallH * 0.78f, -hd), 0.7f, 0.85f, timber, new Color(0, 0, 0, 0), true);
            var doorMb = new MeshBuilder();
            Door(frame, doorMb, new Vector3(0, baseH, -hd), ColorUtil.Hex("#BDB2A0"));
            // Awning over the door.
            if (awning.a > 0)
            {
                for (int i = 0; i < 6; i++)
                {
                    Color c = i % 2 == 0 ? awning : Color.white;
                    float x0 = -1.5f + i * 0.5f;
                    frame.Quad(new Vector3(x0, baseH + 2.95f, -hd - 0.02f), new Vector3(x0, baseH + 2.95f, -hd - 0.02f) + new Vector3(0, -0.45f, -1.0f),
                        new Vector3(x0 + 0.5f, baseH + 2.5f, -hd - 1.02f), new Vector3(x0 + 0.5f, baseH + 2.95f, -hd - 0.02f), c, true);
                }
            }
            // Flower boxes under downstairs windows.
            for (int s = -1; s <= 1; s += 2)
            {
                frame.Box(new Vector3(s * hw * 0.72f, baseH + 0.92f, -hd - 0.2f), new Vector3(1.1f, 0.25f, 0.3f), timber.Lighten(0.1f));
                var rng = new Rng(s + 10);
                for (int i = 0; i < 6; i++)
                    PropFactory.AddFlower(frame, new Vector3(s * hw * 0.72f - 0.45f + i * 0.18f, baseH + 1.04f, -hd - 0.2f), rng, PropFactory.FlowerColors[rng.Range(0, PropFactory.FlowerColors.Length)], 1.2f);
            }
            Part("Frame", t, frame, MaterialLibrary.VertexToon(0.9f));
            Part("Glass", t, glass, Glass, false);
            Part("Door", t, doorMb, WoodMat(ColorUtil.Hex("#8A5A32")));

            var roofMb = new MeshBuilder();
            Roof(roofMb, new Vector3(0, top, 0), width, depth, roofH, 0.55f);
            var roofGo = Part("Roof", t, roofMb, RoofMat(roof));
            roofGo.GetComponent<MeshRenderer>().sharedMaterial.SetTextureScale("_BaseMap", new Vector2(1f / 2.1f, 1f / 2.4f));

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0, (baseH + wallH) * 0.5f, 0);
            col.size = new Vector3(width + 0.3f, baseH + wallH, depth + 0.3f);

            return new BuildingInfo
            {
                Root = root,
                DoorPosition = t.TransformPoint(new Vector3(0, 0, -hd - 1.1f)),
                DoorForward = t.TransformDirection(Vector3.back),
                LabelAnchor = t.TransformPoint(new Vector3(0, top + roofH + 1.2f, 0))
            };
        }

        // ------------------------------------------------------------------ [PROPOSED] element shops on Market Row

        public struct ShopPalette { public Color Wall, Roof, Timber, Shutter, Awning, Sign; }

        public static ShopPalette PaletteFor(ElementId e)
        {
            switch (e)
            {
                case ElementId.Fire: return P("#F7E6D2", "#D9542B", "#6B3A22", "#C8402A", "#E8662E", "#FFB13B");
                case ElementId.Ice: return P("#EEF6FA", "#6FB8E8", "#4A6A8A", "#8FD0F0", "#9FDCFF", "#BFE9FF");
                case ElementId.Ghost: return P("#ECE4F4", "#6A4C9C", "#3E2F5E", "#8A6AC8", "#A88AE0", "#D9B8FF");
                case ElementId.Rock: return P("#E9DDC6", "#8A7058", "#5A4632", "#A08868", "#C2A27A", "#E6D2AE");
                case ElementId.Mechanical: return P("#EFE6D6", "#B8743A", "#4A4A55", "#6A7A8A", "#D49A4A", "#FFD27A");
                case ElementId.Lightning: return P("#FBF3D6", "#E8B020", "#4A3A6A", "#3A5AA8", "#F2C832", "#FFF59A");
                case ElementId.Air: return P("#F4FAFF", "#8FC8E8", "#6A8AA8", "#BFE4F6", "#CDEBFA", "#EAF8FF");
                default: return P("#F6EBD3", "#4E9A3C", "#7A4E2E", "#3E8A4A", "#5EAA48", "#B6F07A");
            }
        }

        static ShopPalette P(string wall, string roof, string timber, string shutter, string awning, string sign) => new ShopPalette
        {
            Wall = ColorUtil.Hex(wall), Roof = ColorUtil.Hex(roof), Timber = ColorUtil.Hex(timber), Shutter = ColorUtil.Hex(shutter), Awning = ColorUtil.Hex(awning), Sign = ColorUtil.Hex(sign)
        };

        /// <summary>
        /// An element shop: the fairy-tale cottage in the element's colours, a hanging sign with the element emblem
        /// and a few element touches (brazier and embers, snow and icicles, spooky lanterns, ore cart, turning gears,
        /// a crackling coil, spinning pinwheels).
        /// </summary>
        public static BuildingInfo ElementShop(Transform parent, ElementId e, string name, Vector3 pos, float yaw)
        {
            var p = PaletteFor(e);
            var info = Cottage(parent, name, pos, yaw, 7f, 6f, p.Wall, p.Roof, p.Timber, p.Shutter, p.Awning);
            var t = info.Root.transform;
            const float hw = 3.5f, hd = 3f, top = 4.25f, ridge = 6.85f;

            // Hanging sign on an iron bracket, perpendicular to the facade so it reads along the street.
            var sign = new MeshBuilder();
            Color iron = ColorUtil.Hex("#2F3440");
            sign.Box(new Vector3(-hw + 0.25f, 3.75f, -hd - 0.6f), new Vector3(0.06f, 0.06f, 1.25f), iron);
            sign.Box(new Vector3(-hw + 0.25f, 3.45f, -hd - 0.12f), new Vector3(0.05f, 0.6f, 0.05f), iron);
            sign.Matrix = Matrix4x4.TRS(new Vector3(-hw + 0.25f, 3.08f, -hd - 0.85f), Quaternion.Euler(0, 0, 90f), Vector3.one);
            sign.Lathe(new List<Vector2> { new Vector2(0.001f, -0.05f), new Vector2(0.5f, -0.05f), new Vector2(0.55f, 0f), new Vector2(0.5f, 0.05f), new Vector2(0.001f, 0.05f) }, 20,
                (tt, u) => tt > 0.2f && tt < 0.8f ? p.Timber : p.Sign.Lighten(0.3f), null);
            sign.ResetMatrix();
            foreach (float zz in new[] { -hd - 0.62f, -hd - 1.08f })
                sign.Box(new Vector3(-hw + 0.25f, 3.65f, zz), new Vector3(0.02f, 0.18f, 0.02f), iron);
            Part("Sign", t, sign, MaterialLibrary.VertexToon(0.8f));
            var emblem = new MeshBuilder();
            for (int side = -1; side <= 1; side += 2)
            {
                emblem.Matrix = Matrix4x4.TRS(new Vector3(-hw + 0.25f + side * 0.075f, 3.08f, -hd - 0.85f), Quaternion.Euler(0, -side * 90f, 0), Vector3.one);
                Emblem(emblem, e, Color.white, 0.62f);
            }
            emblem.ResetMatrix();
            Part("SignEmblem", t, emblem, MaterialLibrary.Emissive("emblem_" + e, p.Sign, p.Sign * 0.9f, 0.5f), false);

            var deco = new MeshBuilder();
            var glow = new MeshBuilder();
            Color glowCol = p.Sign;
            switch (e)
            {
                case ElementId.Fire:
                {
                    var brazier = PropFactory.Brazier(out var coals);
                    PropFactory.Spawn("Brazier", brazier, MaterialLibrary.VertexToon(0.8f), new Vector3(hw - 0.4f, 0, -hd - 1.4f), Quaternion.identity, Vector3.one, t);
                    PropFactory.Spawn("Coals", coals, MaterialLibrary.Emissive("coals", ColorUtil.Hex("#FF8A3A"), ColorUtil.Hex("#FF5A1E") * 2.2f), new Vector3(hw - 0.4f, 0, -hd - 1.4f), Quaternion.identity, Vector3.one, t, false);
                    MotherFx.Embers(t, new Vector3(hw - 0.4f, 1.1f, -hd - 1.4f), ColorUtil.Hex("#FFB13B"), 0.25f, 14f);
                    MotherFx.Embers(t, new Vector3(hw * 0.56f, 7.4f, hd * 0.15f), ColorUtil.Hex("#FF8A3A"), 0.2f, 6f);
                    // Paper lanterns hanging under the awning.
                    for (int i = -1; i <= 1; i += 2)
                    {
                        deco.Box(new Vector3(i * 1.25f, 3.18f, -hd - 0.95f), new Vector3(0.02f, 0.3f, 0.02f), iron);
                        glow.Ellipsoid(new Vector3(i * 1.25f, 2.86f, -hd - 0.95f), new Vector3(0.17f, 0.21f, 0.17f), 6, 8, _ => Color.white);
                    }
                    glowCol = ColorUtil.Hex("#FF7A3A");
                    break;
                }
                case ElementId.Ice:
                {
                    Color snow = ColorUtil.Hex("#F6FBFF");
                    float slope = Mathf.Atan2(ridge - top, hd + 0.55f) * Mathf.Rad2Deg;
                    float len = Mathf.Sqrt((ridge - top) * (ridge - top) + (hd + 0.55f) * (hd + 0.55f));
                    for (int s = -1; s <= 1; s += 2)
                    {
                        deco.Matrix = Matrix4x4.TRS(new Vector3(0, (top + ridge) * 0.5f + 0.13f, s * (hd + 0.55f) * 0.5f), Quaternion.Euler(s * slope, 0, 0), Vector3.one);
                        deco.Box(Vector3.zero, new Vector3(2f * hw + 1.2f, 0.16f, len * 0.92f), snow, snow);
                        deco.ResetMatrix();
                    }
                    var rng = new Rng(17);
                    for (float x = -hw - 0.3f; x <= hw + 0.3f; x += 0.42f)
                    {
                        float l = rng.Range(0.18f, 0.5f);
                        glow.Matrix = Matrix4x4.Translate(new Vector3(x, top - 0.08f, -hd - 0.5f));
                        glow.Lathe(new List<Vector2> { new Vector2(0.06f, 0f), new Vector2(0.04f, -l * 0.5f), new Vector2(0.001f, -l) }, 5, (tt, u) => Color.white);
                    }
                    glow.ResetMatrix();
                    var crystal = PropFactory.CrystalCluster(3, ColorUtil.Hex("#7FD0FF"), ColorUtil.Hex("#F0FBFF"));
                    var cmat = MaterialLibrary.Emissive("ice_crystal", ColorUtil.Hex("#BFE9FF"), ColorUtil.Hex("#7FD0FF") * 0.8f, 0.6f);
                    PropFactory.Spawn("IceCrystals", crystal, cmat, new Vector3(hw - 0.3f, 0, -hd - 1.2f), Quaternion.Euler(0, 30, 0), Vector3.one * 1.5f, t);
                    PropFactory.Spawn("IceCrystals", crystal, cmat, new Vector3(-hw + 0.9f, 0, -hd - 1.5f), Quaternion.Euler(0, 160, 0), Vector3.one * 1.1f, t);
                    MotherFx.Snowfall(t, new Vector3(0, 6f, -1.5f), 5f);
                    glowCol = ColorUtil.Hex("#DDF4FF");
                    break;
                }
                case ElementId.Ghost:
                {
                    var lantern = PropFactory.SpookyLantern(out var light);
                    PropFactory.Spawn("SpookyLantern", lantern, MaterialLibrary.VertexToon(0.8f), new Vector3(hw - 0.2f, 0, -hd - 1.3f), Quaternion.Euler(0, 200, 0), Vector3.one, t);
                    PropFactory.Spawn("LanternGlow", light, MaterialLibrary.Emissive("ghost_lantern", ColorUtil.Hex("#C8A8FF"), ColorUtil.Hex("#9A6AFF") * 2f), new Vector3(hw - 0.2f, 0, -hd - 1.3f), Quaternion.Euler(0, 200, 0), Vector3.one, t, false);
                    MotherFx.Wisps(t, new Vector3(0, 2.2f, -hd - 1.2f), ColorUtil.Hex("#C8A8FF"), 3.2f);
                    // A crooked little spire on the ridge.
                    deco.Matrix = Matrix4x4.TRS(new Vector3(-hw * 0.5f, ridge - 0.1f, 0), Quaternion.Euler(0, 0, 8f), Vector3.one);
                    deco.Lathe(new List<Vector2> { new Vector2(0.35f, 0), new Vector2(0.3f, 0.4f), new Vector2(0.12f, 1.3f), new Vector2(0.001f, 1.6f) }, 6, (tt, u) => p.Roof.Lighten(tt * 0.2f));
                    deco.ResetMatrix();
                    glow.Sphere(new Vector3(-hw * 0.5f + 0.24f, ridge + 1.6f, 0), 0.12f, Color.white, 5, 6);
                    glowCol = ColorUtil.Hex("#C8A8FF");
                    break;
                }
                case ElementId.Rock:
                {
                    var rocks = new[] { PropFactory.Rock(0, ColorUtil.Hex("#B8AD9C"), false), PropFactory.Rock(1, ColorUtil.Hex("#A89E8E"), true) };
                    var rmat = MaterialLibrary.RockMat("rock", 0.55f, 0.65f);
                    PropFactory.Spawn("Boulder", rocks[0], rmat, new Vector3(hw + 0.5f, 0, -hd + 0.6f), Quaternion.Euler(0, 40, 0), Vector3.one * 2.1f, t);
                    PropFactory.Spawn("Boulder", rocks[1], rmat, new Vector3(hw + 0.2f, 0, -hd - 0.6f), Quaternion.Euler(0, 110, 0), Vector3.one * 1.3f, t);
                    PropFactory.Spawn("MineCart", PropFactory.MineCart(), MaterialLibrary.VertexToon(0.8f), new Vector3(-hw + 0.6f, 0, -hd - 1.6f), Quaternion.Euler(0, 75, 0), Vector3.one, t);
                    // Stone slabs on the roof ridge.
                    for (int i = 0; i < 6; i++)
                        deco.Box(new Vector3(-hw + 0.6f + i * 1.17f, ridge + 0.05f, 0), new Vector3(1.0f, 0.22f, 0.5f), ColorUtil.Hex("#C9BBA3"), ColorUtil.Hex("#DCD0BA"));
                    glow.Ellipsoid(new Vector3(-hw + 0.7f, 0.95f, -hd - 1.6f), new Vector3(0.12f, 0.1f, 0.12f), 4, 5, _ => Color.white);
                    glowCol = ColorUtil.Hex("#FFD27A");
                    break;
                }
                case ElementId.Mechanical:
                {
                    var gear = PropFactory.Gear(1.1f, 10, ColorUtil.Hex("#C8943A"));
                    var g = PropFactory.Spawn("Gear", gear, MaterialLibrary.VertexToon(0.8f), new Vector3(hw + 0.12f, top + 0.9f, 0), Quaternion.Euler(0, 90, 0), Vector3.one, t);
                    g.AddComponent<Spin>().Speed = 22f;
                    var small = PropFactory.Spawn("GearSmall", PropFactory.Gear(0.6f, 8, ColorUtil.Hex("#8A9AAA")), MaterialLibrary.VertexToon(0.8f), new Vector3(hw + 0.16f, top - 0.55f, 1.25f), Quaternion.Euler(0, 90, 0), Vector3.one, t);
                    small.AddComponent<Spin>().Speed = -40f;
                    // Copper pipes along the front wall.
                    Color copper = ColorUtil.Hex("#C8743A");
                    deco.Tube(new List<Vector3> { new Vector3(hw - 0.3f, 0.2f, -hd - 0.15f), new Vector3(hw - 0.3f, 3.6f, -hd - 0.15f), new Vector3(hw - 0.3f, 3.8f, -hd + 0.2f) }, new List<float> { 0.07f, 0.07f, 0.07f }, 6, (tt, u) => copper);
                    deco.Tube(new List<Vector3> { new Vector3(hw - 0.3f, 2.4f, -hd - 0.15f), new Vector3(hw - 1.2f, 2.4f, -hd - 0.15f) }, new List<float> { 0.05f, 0.05f }, 6, (tt, u) => copper.Darken(0.1f));
                    deco.Matrix = Matrix4x4.TRS(new Vector3(hw - 0.3f, 1.5f, -hd - 0.2f), Quaternion.Euler(90, 0, 0), Vector3.one);
                    deco.Cylinder(Vector3.zero, 0.16f, 0.1f, 10, ColorUtil.Hex("#E9C46A"));
                    deco.ResetMatrix();
                    MotherFx.Steam(t, new Vector3(hw * 0.56f, 7.4f, hd * 0.15f));
                    glow.Ellipsoid(new Vector3(hw - 0.3f, 1.5f, -hd - 0.32f), new Vector3(0.1f, 0.1f, 0.03f), 4, 6, _ => Color.white);
                    glowCol = ColorUtil.Hex("#9FE7FF");
                    break;
                }
                case ElementId.Lightning:
                {
                    var coil = PropFactory.TeslaCoil(out var orb);
                    PropFactory.Spawn("TeslaCoil", coil, MaterialLibrary.VertexToon(0.8f), new Vector3(hw + 0.2f, 0, -hd - 1.1f), Quaternion.identity, Vector3.one, t);
                    PropFactory.Spawn("TeslaOrb", orb, MaterialLibrary.Emissive("tesla_orb", ColorUtil.Hex("#FFF59A"), ColorUtil.Hex("#F2D414") * 2.4f), new Vector3(hw + 0.2f, 0, -hd - 1.1f), Quaternion.identity, Vector3.one, t, false);
                    MotherFx.Sparks(t, new Vector3(hw + 0.2f, 2.55f, -hd - 1.1f), ColorUtil.Hex("#FFF59A"));
                    // Lightning rod on the ridge.
                    deco.Tube(new List<Vector3> { new Vector3(hw * 0.4f, ridge - 0.05f, 0), new Vector3(hw * 0.4f, ridge + 1.4f, 0) }, new List<float> { 0.05f, 0.025f }, 6, (tt, u) => ColorUtil.Hex("#C8743A"));
                    glow.Sphere(new Vector3(hw * 0.4f, ridge + 1.45f, 0), 0.1f, Color.white, 5, 6);
                    glowCol = ColorUtil.Hex("#FFF59A");
                    break;
                }
                case ElementId.Air:
                {
                    var wheel = PropFactory.Pinwheel(1.0f, ColorUtil.Hex("#8FC8E8"), ColorUtil.Hex("#FFFFFF"));
                    var rotor = PropFactory.Spawn("Windmill", wheel, MaterialLibrary.VertexToon(0.6f), new Vector3(-hw - 0.15f, top + 1.0f, 0), Quaternion.Euler(0, -90, 0), Vector3.one, t);
                    rotor.AddComponent<Spin>().Speed = 70f;
                    var small = PropFactory.Pinwheel(0.32f, ColorUtil.Hex("#FF9FC0"), ColorUtil.Hex("#FFE27A"));
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 pp = new Vector3(hw - 0.2f - i * 0.5f, 0, -hd - 1.2f - (i % 2) * 0.35f);
                        deco.Box(pp + new Vector3(0, 0.6f, 0), new Vector3(0.04f, 1.2f, 0.04f), ColorUtil.Hex("#8A5A32"));
                        var pw = PropFactory.Spawn("Pinwheel", small, MaterialLibrary.VertexToon(0.5f), pp + new Vector3(0, 1.2f, -0.05f), Quaternion.Euler(0, 180f, 0), Vector3.one, t);
                        pw.AddComponent<Spin>().Speed = 160f + i * 40f;
                    }
                    // Ribbons streaming from the ridge.
                    for (int i = 0; i < 4; i++)
                    {
                        Color rc = i % 2 == 0 ? ColorUtil.Hex("#8FC8E8") : ColorUtil.Hex("#FFFFFF");
                        Vector3 a = new Vector3(-hw + 1.2f + i * 1.6f, ridge, 0);
                        deco.Quad(a, a + new Vector3(0.6f, -0.9f, -0.3f), a + new Vector3(0.75f, -0.9f, -0.3f), a + new Vector3(0.15f, 0, 0), rc, true);
                    }
                    MotherFx.Breeze(t, new Vector3(0, 2.5f, -hd - 1.5f));
                    glowCol = ColorUtil.Hex("#EAF8FF");
                    break;
                }
            }
            if (deco.VertexCount > 0) Part("ElementDecor", t, deco, MaterialLibrary.VertexToon(0.8f));
            if (glow.VertexCount > 0) Part("ElementGlow", t, glow, MaterialLibrary.Emissive("element_glow_" + e, glowCol, glowCol * 1.8f), false);
            return info;
        }

        /// <summary>Flat element emblem in the local XY plane (double sided), about `size` across.</summary>
        public static void Emblem(MeshBuilder mb, ElementId e, Color c, float size)
        {
            void Poly(Vector2[] pts, Vector2 fanCenter)
            {
                Vector3 V(Vector2 p) => new Vector3((p.x - 0.5f) * size, (p.y - 0.5f) * size, 0);
                for (int i = 0; i < pts.Length; i++)
                    mb.Triangle(V(fanCenter), V(pts[i]), V(pts[(i + 1) % pts.Length]), c, c, c, true);
            }
            void Tri(Vector2 a, Vector2 b, Vector2 d) => mb.Triangle(new Vector3((a.x - 0.5f) * size, (a.y - 0.5f) * size, 0), new Vector3((b.x - 0.5f) * size, (b.y - 0.5f) * size, 0), new Vector3((d.x - 0.5f) * size, (d.y - 0.5f) * size, 0), c, c, c, true);
            void Bar(Vector2 a, Vector2 b, float w)
            {
                Vector2 d = (b - a).normalized, n = new Vector2(-d.y, d.x) * w * 0.5f;
                Tri(a + n, b + n, b - n); Tri(a + n, b - n, a - n);
            }
            switch (e)
            {
                case ElementId.Fire:
                    Poly(new[] { new Vector2(0.5f, 0.94f), new Vector2(0.6f, 0.76f), new Vector2(0.76f, 0.58f), new Vector2(0.8f, 0.38f), new Vector2(0.7f, 0.18f), new Vector2(0.5f, 0.08f), new Vector2(0.3f, 0.18f), new Vector2(0.2f, 0.38f), new Vector2(0.25f, 0.58f), new Vector2(0.34f, 0.66f), new Vector2(0.38f, 0.52f), new Vector2(0.44f, 0.74f) }, new Vector2(0.5f, 0.4f));
                    break;
                case ElementId.Ice:
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad + Mathf.PI / 2f;
                        Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.4f, ctr = new Vector2(0.5f, 0.5f);
                        Bar(ctr - d, ctr + d, 0.09f);
                        for (int s = -1; s <= 1; s += 2)
                        {
                            Vector2 b = ctr + d * 0.62f * s, perp = new Vector2(-d.y, d.x).normalized * 0.12f;
                            Bar(b, b + d.normalized * 0.13f * s + perp, 0.06f);
                            Bar(b, b + d.normalized * 0.13f * s - perp, 0.06f);
                        }
                    }
                    break;
                case ElementId.Ghost:
                {
                    var pts = new List<Vector2>();
                    for (int i = 0; i <= 10; i++) { float a = i / 10f * Mathf.PI; pts.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.32f, 0.56f + Mathf.Sin(a) * 0.34f)); }
                    pts.AddRange(new[] { new Vector2(0.18f, 0.18f), new Vector2(0.29f, 0.28f), new Vector2(0.39f, 0.14f), new Vector2(0.5f, 0.27f), new Vector2(0.61f, 0.14f), new Vector2(0.71f, 0.28f), new Vector2(0.82f, 0.18f) });
                    pts.Reverse();
                    Poly(pts.ToArray(), new Vector2(0.5f, 0.5f));
                    break;
                }
                case ElementId.Rock:
                    Tri(new Vector2(0.06f, 0.18f), new Vector2(0.36f, 0.78f), new Vector2(0.62f, 0.18f));
                    Tri(new Vector2(0.38f, 0.18f), new Vector2(0.64f, 0.66f), new Vector2(0.94f, 0.18f));
                    break;
                case ElementId.Mechanical:
                {
                    var pts = new List<Vector2>();
                    for (int i = 0; i < 32; i++)
                    {
                        float a = i / 32f * Mathf.PI * 2f;
                        float r = (i / 2) % 2 == 0 ? 0.42f : 0.32f;
                        pts.Add(new Vector2(0.5f + Mathf.Cos(a) * r, 0.5f + Mathf.Sin(a) * r));
                    }
                    Poly(pts.ToArray(), new Vector2(0.5f, 0.5f));
                    break;
                }
                case ElementId.Lightning:
                {
                    Vector2 A = new Vector2(0.6f, 0.94f), B = new Vector2(0.26f, 0.48f), C = new Vector2(0.47f, 0.48f), D = new Vector2(0.36f, 0.06f), E = new Vector2(0.76f, 0.56f), F = new Vector2(0.54f, 0.56f), G = new Vector2(0.7f, 0.94f);
                    Tri(A, B, C); Tri(A, C, F); Tri(A, F, G); Tri(C, D, E); Tri(C, E, F);
                    break;
                }
                case ElementId.Air:
                {
                    Vector2 prev = new Vector2(0.5f, 0.52f);
                    for (int i = 1; i <= 20; i++)
                    {
                        float tt = i / 20f, a = tt * Mathf.PI * 3.1f, r = 0.03f + tt * 0.3f;
                        Vector2 q = new Vector2(0.5f, 0.52f) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                        Bar(prev, q, 0.07f);
                        prev = q;
                    }
                    Bar(new Vector2(0.18f, 0.2f), new Vector2(0.62f, 0.2f), 0.07f);
                    break;
                }
                default:
                {
                    var pts = new List<Vector2>();
                    for (int i = 0; i <= 8; i++) { float tt = i / 8f; pts.Add(new Vector2(0.2f + tt * 0.6f, 0.2f + tt * 0.6f) + new Vector2(-0.7f, 0.7f) * Mathf.Sin(tt * Mathf.PI) * 0.17f); }
                    for (int i = 7; i >= 1; i--) { float tt = i / 8f; pts.Add(new Vector2(0.2f + tt * 0.6f, 0.2f + tt * 0.6f) - new Vector2(-0.7f, 0.7f) * Mathf.Sin(tt * Mathf.PI) * 0.17f); }
                    Poly(pts.ToArray(), new Vector2(0.5f, 0.5f));
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ [PROPOSED] bank

        /// <summary>
        /// The Bank of Mother Island: a stone hall with a columned portico, a pediment carrying a golden coin,
        /// a green copper roof and a little dome. Faces -Z like the cottages; the door is 2.2 u tall.
        /// </summary>
        public static BuildingInfo Bank(Transform parent, Vector3 pos, float yaw)
        {
            var root = new GameObject("Bank");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;
            root.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var t = root.transform;
            const float width = 13f, depth = 8f, baseH = 0.7f, wallH = 5.6f, roofH = 2.6f;
            float hw = width / 2f, hd = depth / 2f, top = baseH + wallH;
            Color stone = ColorUtil.Hex("#EFE6D2"), trim = ColorUtil.Hex("#D8C9A8"), roofCol = ColorUtil.Hex("#3E8E7E"), gold = ColorUtil.Hex("#E9C46A");

            var walls = new MeshBuilder();
            walls.Box(new Vector3(0, baseH * 0.5f, 0), new Vector3(width + 0.8f, baseH, depth + 0.8f), Color.white * 0.85f);
            walls.Box(new Vector3(0, baseH + wallH * 0.5f, 0), new Vector3(width, wallH, depth), Color.white);
            Part("Walls", t, walls, BrickMat(stone));

            var trimMb = new MeshBuilder();
            float pz = -hd - 1.7f;   // portico front line
            // Portico floor + steps.
            trimMb.Box(new Vector3(0, baseH * 0.5f, -hd - 0.85f), new Vector3(9.2f, baseH, 1.9f), trim, trim.Lighten(0.12f));
            for (int i = 0; i < 3; i++)
                trimMb.Box(new Vector3(0, baseH - 0.23f * (i + 1) + 0.115f, pz - 0.2f - i * 0.42f), new Vector3(7.4f + i * 0.5f, 0.23f, 0.45f), trim.Lighten(0.06f), trim.Lighten(0.16f));
            // Columns.
            for (int i = 0; i < 6; i++)
            {
                float x = -3.75f + i * 1.5f;
                if (Mathf.Abs(x) < 0.8f) continue;
                trimMb.Matrix = Matrix4x4.Translate(new Vector3(x, baseH, pz + 0.45f));
                trimMb.Lathe(new List<Vector2> { new Vector2(0.36f, 0), new Vector2(0.36f, 0.2f), new Vector2(0.27f, 0.32f), new Vector2(0.24f, 4.2f), new Vector2(0.32f, 4.4f), new Vector2(0.38f, 4.6f) }, 12,
                    (tt, u) => Color.Lerp(ColorUtil.Hex("#F6EEDD"), Color.white, tt), (tt, u) => 1f + Mathf.Sin(u * Mathf.PI * 24f) * 0.04f * (tt > 0.1f && tt < 0.85f ? 1f : 0f));
                trimMb.ResetMatrix();
            }
            // Entablature and pediment with the coin.
            trimMb.Box(new Vector3(0, baseH + 4.85f, pz + 0.75f), new Vector3(9.4f, 0.5f, 2.3f), trim, trim.Lighten(0.12f));
            trimMb.Triangle(new Vector3(-4.8f, baseH + 5.1f, pz - 0.38f), new Vector3(0, baseH + 6.9f, pz - 0.38f), new Vector3(4.8f, baseH + 5.1f, pz - 0.38f), trim, trim.Lighten(0.15f), trim, true);
            trimMb.Quad(new Vector3(-4.8f, baseH + 5.1f, pz - 0.38f), new Vector3(-4.8f, baseH + 5.1f, -hd), new Vector3(0, baseH + 6.9f, -hd), new Vector3(0, baseH + 6.9f, pz - 0.38f), roofCol, true);
            trimMb.Quad(new Vector3(0, baseH + 6.9f, pz - 0.38f), new Vector3(0, baseH + 6.9f, -hd), new Vector3(4.8f, baseH + 5.1f, -hd), new Vector3(4.8f, baseH + 5.1f, pz - 0.38f), roofCol, true);
            trimMb.Box(new Vector3(0, top - 0.15f, 0), new Vector3(width + 0.35f, 0.3f, depth + 0.35f), trim, trim.Lighten(0.1f));
            trimMb.Box(new Vector3(0, baseH + 2.6f, 0), new Vector3(width + 0.2f, 0.18f, depth + 0.2f), trim, trim.Lighten(0.1f));
            Color gable = ColorUtil.Hex("#E8DCC4");
            trimMb.Triangle(new Vector3(-hw, top, -hd), new Vector3(-hw, top, hd), new Vector3(-hw, top + roofH, 0), gable, gable, gable, true);
            trimMb.Triangle(new Vector3(hw, top, hd), new Vector3(hw, top, -hd), new Vector3(hw, top + roofH, 0), gable, gable, gable, true);
            Part("Trim", t, trimMb, MaterialLibrary.VertexToon(0.9f));

            var frame = new MeshBuilder();
            var glass = new MeshBuilder();
            Color wood = ColorUtil.Hex("#5A3E2A");
            foreach (float x in new[] { -5.0f, -3.4f, 3.4f, 5.0f })
            {
                Window(frame, glass, new Vector3(x, baseH + 1.6f, -hd), 0.9f, 1.5f, wood, new Color(0, 0, 0, 0), true);
                Window(frame, glass, new Vector3(x, baseH + 4.0f, -hd), 0.9f, 1.2f, wood, new Color(0, 0, 0, 0), true);
            }
            var doorMb = new MeshBuilder();
            Door(frame, doorMb, new Vector3(0, baseH, -hd), ColorUtil.Hex("#E6D9C0"));
            Part("Frame", t, frame, MaterialLibrary.VertexToon(0.9f));
            Part("Glass", t, glass, Glass, false);
            Part("Door", t, doorMb, WoodMat(ColorUtil.Hex("#6A3E22")));

            var roofMb = new MeshBuilder();
            Roof(roofMb, new Vector3(0, top, 0), width, depth, roofH, 0.5f);
            var roofGo = Part("Roof", t, roofMb, RoofMat(roofCol));
            roofGo.GetComponent<MeshRenderer>().sharedMaterial.SetTextureScale("_BaseMap", new Vector2(1f / 2.1f, 1f / 2.4f));

            // Dome with a golden finial on the ridge.
            var dome = new MeshBuilder();
            dome.Matrix = Matrix4x4.Translate(new Vector3(0, top + roofH - 0.6f, 0.4f));
            dome.Lathe(new List<Vector2> { new Vector2(1.5f, 0), new Vector2(1.5f, 0.9f), new Vector2(1.62f, 1.0f), new Vector2(1.45f, 1.3f), new Vector2(1.1f, 2.0f), new Vector2(0.55f, 2.45f), new Vector2(0.001f, 2.6f) },
                18, (tt, u) => tt < 0.3f ? ColorUtil.Hex("#EFE6D2") : roofCol.Lighten(tt * 0.12f));
            dome.Lathe(new List<Vector2> { new Vector2(0.12f, 2.55f), new Vector2(0.06f, 2.9f), new Vector2(0.001f, 3.1f) }, 8, (tt, u) => gold);
            dome.ResetMatrix();
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                Vector3 c = new Vector3(Mathf.Cos(a) * 1.52f, top + roofH - 0.6f + 0.5f, 0.4f + Mathf.Sin(a) * 1.52f);
                glass.Matrix = Matrix4x4.TRS(c, Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a))), Vector3.one);
                glass.Box(Vector3.zero, new Vector3(0.4f, 0.55f, 0.06f), Color.white);
                glass.ResetMatrix();
            }
            Part("Dome", t, dome, MaterialLibrary.VertexToon(0.9f));
            Part("DomeGlass", t, glass, Glass, false);

            // Golden coin on the pediment and coin banners either side of the door.
            var coin = new MeshBuilder();
            coin.Matrix = Matrix4x4.TRS(new Vector3(0, baseH + 5.75f, pz - 0.45f), Quaternion.Euler(-90, 0, 0), Vector3.one);
            coin.Lathe(new List<Vector2> { new Vector2(0.001f, -0.06f), new Vector2(0.62f, -0.06f), new Vector2(0.66f, 0f), new Vector2(0.62f, 0.06f), new Vector2(0.48f, 0.08f), new Vector2(0.001f, 0.08f) }, 24, (tt, u) => tt > 0.6f ? gold.Darken(0.12f) : gold);
            coin.ResetMatrix();
            Part("Coin", t, coin, MaterialLibrary.Emissive("bank_coin", gold, gold * 0.6f, 0.8f));
            var banners = new MeshBuilder();
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 b = new Vector3(s * 1.55f, baseH + 2.35f, -hd - 0.06f);
                banners.Quad(b + new Vector3(-0.38f, 0, 0), b + new Vector3(-0.38f, 2.1f, 0), b + new Vector3(0.38f, 2.1f, 0), b + new Vector3(0.38f, 0, 0), roofCol, true);
                banners.Triangle(b + new Vector3(-0.38f, 0, -0.005f), b + new Vector3(0, -0.35f, -0.005f), b + new Vector3(0.38f, 0, -0.005f), roofCol, roofCol, roofCol, true);
                banners.Sphere(b + new Vector3(0, 1.3f, -0.05f), 0.2f, gold, 6, 8);
            }
            Part("Banners", t, banners, MaterialLibrary.VertexToon(0.7f));

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0, (baseH + wallH) * 0.5f, 0);
            col.size = new Vector3(width + 0.8f, baseH + wallH, depth + 0.8f);
            for (int i = 0; i < 6; i++)
            {
                float x = -3.75f + i * 1.5f;
                if (Mathf.Abs(x) < 0.8f) continue;
                var cc = new GameObject("ColumnCollider").AddComponent<CapsuleCollider>();
                cc.transform.SetParent(t, false);
                cc.transform.localPosition = new Vector3(x, baseH + 2.3f, pz + 0.45f);
                cc.radius = 0.36f; cc.height = 4.6f;
            }
            var steps = root.AddComponent<BoxCollider>();
            steps.center = new Vector3(0, baseH * 0.5f - 0.05f, -hd - 0.85f);
            steps.size = new Vector3(9.2f, baseH - 0.1f, 1.9f);

            return new BuildingInfo
            {
                Root = root,
                DoorPosition = t.TransformPoint(new Vector3(0, 0, pz - 1.6f)),
                DoorForward = t.TransformDirection(Vector3.back),
                LabelAnchor = t.TransformPoint(new Vector3(0, top + roofH + 2.8f, 0))
            };
        }

        // ------------------------------------------------------------------ [PROPOSED] auction house

        /// <summary>
        /// The Auction House: an open pavilion under a striped scalloped canopy, with a wooden floor, the
        /// auctioneer's podium and the big listing board at the back. Faces -Z.
        /// </summary>
        public static BuildingInfo AuctionHouse(Transform parent, Vector3 pos, float yaw)
        {
            var root = new GameObject("Auction House");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;
            root.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var t = root.transform;
            Color wood = ColorUtil.Hex("#8A5A32"), plank = ColorUtil.Hex("#C08A55"), red = ColorUtil.Hex("#C8322B"), cream = ColorUtil.Hex("#FFF4DE"), gold = ColorUtil.Hex("#E9C46A");
            const float hw = 4.6f, hd = 4.2f, postH = 3.6f;

            var mb = new MeshBuilder();
            // Floor boards (visual only, flush with the ground).
            for (int i = 0; i < 12; i++)
            {
                float z = -hd + 0.35f + i * (2f * hd - 0.7f) / 11f;
                mb.Box(new Vector3(0, 0.05f, z), new Vector3(2f * hw, 0.1f, 0.66f), i % 2 == 0 ? plank : plank.Lighten(0.08f), i % 2 == 0 ? plank.Lighten(0.05f) : plank.Lighten(0.14f));
            }
            // Posts.
            var posts = new List<Vector2>();
            for (int i = 0; i < 3; i++) { float x = -hw + 0.3f + i * (2f * hw - 0.6f) / 2f; posts.Add(new Vector2(x, -hd + 0.3f)); posts.Add(new Vector2(x, hd - 0.3f)); }
            foreach (var p in posts)
            {
                mb.Matrix = Matrix4x4.Translate(new Vector3(p.x, 0.1f, p.y));
                mb.Lathe(new List<Vector2> { new Vector2(0.2f, 0), new Vector2(0.16f, 0.2f), new Vector2(0.13f, 0.3f), new Vector2(0.12f, postH), new Vector2(0.18f, postH + 0.12f) }, 8, (tt, u) => tt < 0.15f ? wood.Darken(0.2f) : wood);
                mb.ResetMatrix();
            }
            // Low railing at the sides.
            for (int s = -1; s <= 1; s += 2)
            {
                mb.Box(new Vector3(s * (hw - 0.3f), 0.85f, 0), new Vector3(0.1f, 0.1f, 2f * hd - 0.6f), wood, wood.Lighten(0.1f));
                for (int k = 0; k < 7; k++) mb.Box(new Vector3(s * (hw - 0.3f), 0.45f, -hd + 0.9f + k * (2f * hd - 1.8f) / 6f), new Vector3(0.07f, 0.8f, 0.07f), wood);
            }
            // Podium with a gavel.
            mb.Box(new Vector3(-1.6f, 0.62f, -0.6f), new Vector3(1.1f, 1.04f, 0.7f), wood, plank);
            mb.Box(new Vector3(-1.6f, 1.16f, -0.72f), new Vector3(1.25f, 0.06f, 0.8f), plank.Lighten(0.1f));
            mb.Box(new Vector3(-1.6f, 0.7f, -0.96f), new Vector3(0.6f, 0.4f, 0.02f), red);
            mb.Box(new Vector3(-1.6f, 0.7f, -0.975f), new Vector3(0.24f, 0.24f, 0.01f), gold);
            mb.Matrix = Matrix4x4.TRS(new Vector3(-1.35f, 1.25f, -0.8f), Quaternion.Euler(0, 30, 90), Vector3.one);
            mb.Cylinder(new Vector3(0, -0.12f, 0), 0.06f, 0.24f, 8, wood.Darken(0.25f));
            mb.ResetMatrix();
            mb.Tube(new List<Vector3> { new Vector3(-1.35f, 1.22f, -0.8f), new Vector3(-1.62f, 1.22f, -0.62f) }, new List<float> { 0.018f, 0.018f }, 5, (tt, u) => wood);
            // Display tables with treasures.
            foreach (float x in new[] { 1.4f, 3.0f })
            {
                mb.Box(new Vector3(x, 0.75f, -0.4f), new Vector3(1.2f, 0.08f, 0.8f), plank.Lighten(0.06f));
                mb.Box(new Vector3(x, 0.38f, -0.4f), new Vector3(1.0f, 0.7f, 0.6f), red.Darken(0.1f));
                mb.Lathe(new List<Vector2> { new Vector2(0.12f, 0.8f), new Vector2(0.16f, 0.9f), new Vector2(0.08f, 1.08f), new Vector2(0.12f, 1.14f) }, 8, (tt, u) => gold);
            }
            Part("Pavilion", t, mb, MaterialLibrary.VertexToon(0.9f));
            var gems = new MeshBuilder();
            gems.Ellipsoid(new Vector3(3.0f, 0.95f, -0.45f), new Vector3(0.14f, 0.18f, 0.14f), 4, 6, _ => Color.white);
            gems.Ellipsoid(new Vector3(1.2f, 0.92f, -0.3f), new Vector3(0.1f, 0.13f, 0.1f), 4, 6, _ => Color.white);
            Part("Gems", t, gems, MaterialLibrary.Emissive("auction_gem", ColorUtil.Hex("#9FE7FF"), ColorUtil.Hex("#5FC3E4") * 1.4f, 0.6f), false);
            // Hide-the-loop chest on the side.
            PropFactory.Spawn("Chest", PropFactory.TreasureChest(), MaterialLibrary.VertexToon(0.9f), new Vector3(hw - 1.1f, 0.1f, hd - 1.4f), Quaternion.Euler(0, -20, 0), Vector3.one, t);
            PropFactory.Spawn("Rug", PropFactory.Rug(ColorUtil.Hex("#B5452E"), gold, 3.4f, 2.4f), MaterialLibrary.VertexToon(0f), new Vector3(0.6f, 0.1f, -1.9f), Quaternion.identity, Vector3.one, t, false);
            var board = PropFactory.Spawn("ListingBoard", PropFactory.ListingBoard(), MaterialLibrary.VertexToon(0.9f), new Vector3(0.6f, 0.1f, hd - 0.7f), Quaternion.identity, Vector3.one, t);

            // Scalloped striped canopy: a shallow pyramid with a centre peak and a flag.
            var canopy = new MeshBuilder();
            int sides = 16;
            float cy = postH + 0.15f, peak = postH + 2.1f;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i / (float)sides * Mathf.PI * 2f, a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
                Vector3 p0 = Rim(a0, hw + 0.5f, hd + 0.5f, cy), p1 = Rim(a1, hw + 0.5f, hd + 0.5f, cy);
                Color c = i % 2 == 0 ? red : cream;
                canopy.Triangle(new Vector3(0, peak, 0), p1, p0, c, c, c, true);
                Vector3 m = (p0 + p1) * 0.5f + Vector3.down * 0.42f;
                canopy.Triangle(p0, p1, m, c, c, c, true);
            }
            canopy.Tube(new List<Vector3> { new Vector3(0, peak - 0.1f, 0), new Vector3(0, peak + 1.2f, 0) }, new List<float> { 0.05f, 0.03f }, 6, (tt, u) => wood.Darken(0.2f));
            canopy.Triangle(new Vector3(0, peak + 1.15f, 0), new Vector3(0.9f, peak + 0.95f, 0), new Vector3(0, peak + 0.72f, 0), gold, red, gold, true);
            Part("Canopy", t, canopy, MaterialLibrary.VertexToon(0.8f));

            foreach (var p in posts)
            {
                var cc = new GameObject("PostCollider").AddComponent<CapsuleCollider>();
                cc.transform.SetParent(t, false);
                cc.transform.localPosition = new Vector3(p.x, postH * 0.5f, p.y);
                cc.radius = 0.2f; cc.height = postH;
            }
            var bc = board.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, 1.5f, 0); bc.size = new Vector3(3.5f, 3f, 0.4f);
            var pc = root.AddComponent<BoxCollider>();
            pc.center = new Vector3(-1.6f, 0.6f, -0.6f); pc.size = new Vector3(1.2f, 1.2f, 0.8f);
            for (int s = -1; s <= 1; s += 2)
            {
                var rc = root.AddComponent<BoxCollider>();
                rc.center = new Vector3(s * (hw - 0.3f), 0.5f, 0); rc.size = new Vector3(0.25f, 1f, 2f * hd - 0.6f);
            }

            return new BuildingInfo
            {
                Root = root,
                DoorPosition = t.TransformPoint(new Vector3(-1.6f, 0, -2.3f)),
                DoorForward = t.TransformDirection(Vector3.back),
                LabelAnchor = t.TransformPoint(new Vector3(0, peak + 2.0f, 0))
            };
        }

        static Vector3 Rim(float a, float hx, float hz, float y)
        {
            // Superellipse rim so the canopy is rectangular with soft corners.
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            float k = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(c), 4f) + Mathf.Pow(Mathf.Abs(s), 4f), 0.25f);
            return new Vector3(c * hx * k, y, s * hz * k);
        }

        /// <summary>The sanctuary barn: a warm red-roofed cottage with a hay loft door.</summary>
        public static BuildingInfo Barn(Transform parent, Vector3 pos, float yaw)
        {
            var info = Cottage(parent, "Sanctuary Barn", pos, yaw, 7f, 6f, ColorUtil.Hex("#F2E6D0"), ColorUtil.Hex("#B5462E"), ColorUtil.Hex("#7A4A2E"), ColorUtil.Hex("#4E9A3C"), new Color(0, 0, 0, 0));
            var mb = new MeshBuilder();
            // Hay loft door on the left gable with a pulley beam.
            mb.Box(new Vector3(-3.52f, 5.0f, 0), new Vector3(0.06f, 1.1f, 1.2f), ColorUtil.Hex("#7A4A2E"));
            mb.Box(new Vector3(-3.55f, 5.0f, 0), new Vector3(0.04f, 0.08f, 1.25f), ColorUtil.Hex("#E9C46A"));
            mb.Box(new Vector3(-4.0f, 5.9f, 0), new Vector3(1.0f, 0.14f, 0.14f), ColorUtil.Hex("#6E4426"));
            mb.Tube(new List<Vector3> { new Vector3(-4.4f, 5.85f, 0), new Vector3(-4.4f, 4.9f, 0) }, new List<float> { 0.015f, 0.015f }, 4, (tt, u) => ColorUtil.Hex("#C8A060"));
            // Paw-print plaque over the door.
            mb.Box(new Vector3(0, 4.0f, -3.08f), new Vector3(0.9f, 0.5f, 0.05f), ColorUtil.Hex("#F6EBD3"));
            mb.Ellipsoid(new Vector3(0, 3.95f, -3.12f), new Vector3(0.12f, 0.1f, 0.02f), 4, 6, _ => ColorUtil.Hex("#7A4A2E"));
            for (int i = 0; i < 3; i++) mb.Ellipsoid(new Vector3(-0.13f + i * 0.13f, 4.1f, -3.12f), new Vector3(0.045f, 0.05f, 0.02f), 3, 5, _ => ColorUtil.Hex("#7A4A2E"));
            Part("BarnDecor", info.Root.transform, mb, MaterialLibrary.VertexToon(0.8f));
            return info;
        }

        // ------------------------------------------------------------------ academy

        public static BuildingInfo Academy(Transform parent, Vector3 pos, float yaw)
        {
            var root = new GameObject("Dragon Academy");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;
            root.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var t = root.transform;
            const float width = 14f, depth = 9f, baseH = 0.6f, wallH = 6.2f, roofH = 3.6f;
            float hw = width / 2f, hd = depth / 2f, top = baseH + wallH;
            Color wallTint = ColorUtil.Hex("#F1E7D3");
            Color trim = ColorUtil.Hex("#C9B79A");
            Color roofCol = ColorUtil.Hex("#4466B0");

            var walls = new MeshBuilder();
            walls.Box(new Vector3(0, baseH * 0.5f, 0), new Vector3(width + 0.6f, baseH, depth + 0.6f), Color.white * 0.85f);
            walls.Box(new Vector3(0, baseH + wallH * 0.5f, 0), new Vector3(width, wallH, depth), Color.white);
            // Front porch block.
            walls.Box(new Vector3(0, baseH + 2.2f, -hd - 0.7f), new Vector3(4.4f, 4.4f, 1.4f), Color.white);
            Part("Walls", t, walls, BrickMat(wallTint));

            var trimMb = new MeshBuilder();
            trimMb.Box(new Vector3(0, top - 0.15f, 0), new Vector3(width + 0.3f, 0.3f, depth + 0.3f), trim, trim.Lighten(0.1f));
            trimMb.Box(new Vector3(0, baseH + 3.1f, 0), new Vector3(width + 0.2f, 0.22f, depth + 0.2f), trim, trim.Lighten(0.1f));
            // Gable end walls.
            Color gable = ColorUtil.Hex("#E8DCC4");
            trimMb.Triangle(new Vector3(-hw, top, -hd), new Vector3(-hw, top, hd), new Vector3(-hw, top + roofH, 0), gable, gable, gable, true);
            trimMb.Triangle(new Vector3(hw, top, hd), new Vector3(hw, top, -hd), new Vector3(hw, top + roofH, 0), gable, gable, gable, true);
            // Porch pediment + columns.
            float pz = -hd - 1.45f;
            trimMb.Triangle(new Vector3(-2.5f, baseH + 4.4f, pz), new Vector3(0, baseH + 6.0f, pz), new Vector3(2.5f, baseH + 4.4f, pz), trim, trim.Lighten(0.15f), trim, true);
            trimMb.Box(new Vector3(0, baseH + 4.5f, -hd - 0.7f), new Vector3(5.0f, 0.25f, 1.6f), trim, trim.Lighten(0.1f));
            for (int s = -1; s <= 1; s += 2)
            {
                trimMb.Matrix = Matrix4x4.Translate(new Vector3(1.95f * s, baseH, -hd - 1.25f));
                trimMb.Lathe(new List<Vector2> { new Vector2(0.32f, 0), new Vector2(0.28f, 0.25f), new Vector2(0.22f, 0.4f), new Vector2(0.2f, 3.9f), new Vector2(0.3f, 4.1f), new Vector2(0.32f, 4.4f) }, 12, (tt, u) => ColorUtil.Hex("#F6EEDD"));
                trimMb.ResetMatrix();
            }
            // Wide entrance stairs.
            for (int i = 0; i < 3; i++)
                trimMb.Box(new Vector3(0, baseH - 0.2f * (i + 1) + 0.1f, -hd - 1.6f - i * 0.4f), new Vector3(5.2f + i * 0.4f, 0.2f, 0.6f), trim.Lighten(0.08f), trim.Lighten(0.15f));
            Part("Trim", t, trimMb, MaterialLibrary.VertexToon(0.9f));

            var frame = new MeshBuilder();
            var glass = new MeshBuilder();
            Color wood = ColorUtil.Hex("#6B4A32");
            for (int i = 0; i < 4; i++)
            {
                float x = (i < 2 ? -1 : 1) * (3.2f + (i % 2) * 2.4f);
                Window(frame, glass, new Vector3(x, baseH + 1.7f, -hd), 1.0f, 1.6f, wood, new Color(0, 0, 0, 0), true);
                Window(frame, glass, new Vector3(x, baseH + 4.6f, -hd), 1.0f, 1.5f, wood, new Color(0, 0, 0, 0), true);
            }
            // Round rose window above the porch.
            glass.Matrix = Matrix4x4.TRS(new Vector3(0, baseH + 5.2f, pz - 0.02f), Quaternion.Euler(-90, 0, 0), Vector3.one);
            glass.Disc(Vector3.zero, 0.6f, 16, Color.white, true);
            glass.ResetMatrix();
            var doorMb = new MeshBuilder();
            Door(frame, doorMb, new Vector3(0, baseH, -hd - 1.4f), ColorUtil.Hex("#E6D9C0"));
            Part("Frame", t, frame, MaterialLibrary.VertexToon(0.9f));
            Part("Glass", t, glass, Glass, false);
            Part("Door", t, doorMb, WoodMat(ColorUtil.Hex("#7A4A2A")));

            var roofMb = new MeshBuilder();
            Roof(roofMb, new Vector3(0, top, 0), width, depth, roofH, 0.6f);
            var roofGo = Part("Roof", t, roofMb, RoofMat(roofCol));
            roofGo.GetComponent<MeshRenderer>().sharedMaterial.SetTextureScale("_BaseMap", new Vector2(1f / 2.1f, 1f / 2.4f));

            // Twin towers with conical roofs and pennants.
            var towers = new MeshBuilder();
            var towerRoofs = new MeshBuilder();
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 c = new Vector3(s * (hw + 0.6f), 0, -hd + 0.6f);
                towers.Matrix = Matrix4x4.Translate(c);
                towers.Lathe(new List<Vector2> { new Vector2(2.0f, 0), new Vector2(1.85f, 0.6f), new Vector2(1.7f, 0.7f), new Vector2(1.7f, 9.2f), new Vector2(1.95f, 9.4f), new Vector2(1.95f, 9.8f) }, 16, (tt, u) => Color.white);
                towers.ResetMatrix();
                towerRoofs.Matrix = Matrix4x4.Translate(c + new Vector3(0, 9.8f, 0));
                towerRoofs.Lathe(new List<Vector2> { new Vector2(2.35f, -0.1f), new Vector2(2.1f, 0.4f), new Vector2(1.2f, 2.2f), new Vector2(0.35f, 4.0f), new Vector2(0.02f, 4.6f) }, 16, (tt, u) => roofCol.Lighten(tt * 0.15f));
                towerRoofs.ResetMatrix();
                // Tower windows (glow).
                for (int k = 0; k < 2; k++)
                {
                    float a = -Mathf.PI / 2f + s * 0.5f;
                    Vector3 wp = c + new Vector3(Mathf.Cos(a) * 1.72f, 3.4f + k * 3.2f, Mathf.Sin(a) * 1.72f);
                    glass.Matrix = Matrix4x4.TRS(wp, Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a))), Vector3.one);
                    glass.Box(Vector3.zero, new Vector3(0.7f, 1.2f, 0.08f), Color.white);
                    glass.ResetMatrix();
                }
            }
            Part("Towers", t, towers, BrickMat(ColorUtil.Hex("#E9DFC9")));
            var trRoof = Part("TowerRoofs", t, towerRoofs, MaterialLibrary.VertexToon(0.9f));
            Part("TowerGlass", t, glass, Glass, false);

            // Pennant flags (green / gold — academy colours [PROPOSED]).
            var flags = new MeshBuilder();
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 c = new Vector3(s * (hw + 0.6f), 14.4f, -hd + 0.6f);
                flags.Tube(new List<Vector3> { c, c + new Vector3(0, 1.6f, 0) }, new List<float> { 0.04f, 0.03f }, 5, (tt, u) => ColorUtil.Hex("#3B3B44"));
                flags.Triangle(c + new Vector3(0, 1.55f, 0), c + new Vector3(1.3f * s, 1.25f, 0), c + new Vector3(0, 0.95f, 0), ColorUtil.Hex("#E9C46A"), ColorUtil.Hex("#3FAE6A"), ColorUtil.Hex("#E9C46A"), true);
            }
            // Hanging banners either side of the porch.
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 b = new Vector3(s * 3.1f, baseH + 3.0f, -hd - 0.06f);
                flags.Quad(b + new Vector3(-0.45f, 0, 0), b + new Vector3(-0.45f, 2.6f, 0), b + new Vector3(0.45f, 2.6f, 0), b + new Vector3(0.45f, 0, 0), ColorUtil.Hex("#2F7D4F"), true);
                flags.Triangle(b + new Vector3(-0.45f, 0, -0.005f), b + new Vector3(0, -0.4f, -0.005f), b + new Vector3(0.45f, 0, -0.005f), ColorUtil.Hex("#2F7D4F"), ColorUtil.Hex("#2F7D4F"), ColorUtil.Hex("#2F7D4F"), true);
                flags.Sphere(b + new Vector3(0, 1.6f, -0.05f), 0.25f, ColorUtil.Hex("#E9C46A"), 6, 8);
            }
            Part("Flags", t, flags, MaterialLibrary.VertexToon(0.7f));

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0, (baseH + wallH) * 0.5f, 0.1f);
            col.size = new Vector3(width + 0.6f, baseH + wallH, depth + 0.4f);
            var porchCol = root.AddComponent<BoxCollider>();
            porchCol.center = new Vector3(0, 2.5f, -hd - 0.8f);
            porchCol.size = new Vector3(5.2f, 5f, 1.4f);
            for (int s = -1; s <= 1; s += 2)
            {
                var towerCol = new GameObject("TowerCollider");
                towerCol.transform.SetParent(t, false);
                towerCol.transform.localPosition = new Vector3(s * (hw + 0.6f), 4f, -hd + 0.6f);
                var cc = towerCol.AddComponent<CapsuleCollider>();
                cc.radius = 2.0f;
                cc.height = 9f;
            }

            return new BuildingInfo
            {
                Root = root,
                DoorPosition = t.TransformPoint(new Vector3(0, 0, -hd - 3.1f)),
                DoorForward = t.TransformDirection(Vector3.back),
                LabelAnchor = t.TransformPoint(new Vector3(0, top + roofH + 1.5f, -hd))
            };
        }
    }
}
