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
