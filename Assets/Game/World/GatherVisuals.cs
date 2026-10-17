using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Data-driven gather-node models: an item's "node" field picks the shape (flower, herb, crystal, ore,
    /// mushroom, log, bloom) and nodeColor / nodeGlow tint it. Returns the sparkle colour.
    /// </summary>
    public static class GatherVisuals
    {
        public static Color Build(ItemDef def, Transform visual)
        {
            string kind = def != null && !string.IsNullOrEmpty(def.node) ? def.node.ToLowerInvariant() : "crystal";
            Color main = def != null && !string.IsNullOrEmpty(def.nodeColor) ? ColorUtil.Hex(def.nodeColor) : ColorUtil.Hex("#3FBF6A");
            Color glow = def != null && !string.IsNullOrEmpty(def.nodeGlow) ? ColorUtil.Hex(def.nodeGlow) : main.Lighten(0.45f);
            string key = (def != null ? def.id : "node") + "_" + kind;
            var vt = MaterialLibrary.VertexToon(0.8f, 1f);
            switch (kind)
            {
                case "flower":
                case "bloom":
                {
                    var mb = new MeshBuilder();
                    var rng = new Rng(key.GetHashCode());
                    int stems = kind == "bloom" ? 1 : 3;
                    for (int s = 0; s < stems; s++)
                    {
                        Vector3 b = new Vector3(rng.Range(-0.12f, 0.12f), 0, rng.Range(-0.12f, 0.12f));
                        float h = kind == "bloom" ? 0.55f : rng.Range(0.3f, 0.45f);
                        mb.Tube(new List<Vector3> { b, b + new Vector3(0.02f, h * 0.5f, 0), b + new Vector3(0, h, 0.02f) }, new List<float> { 0.018f, 0.015f, 0.012f }, 5, (t, a) => ColorUtil.Hex("#4E8F35"), false, false);
                        int petals = kind == "bloom" ? 8 : 6;
                        float pr = kind == "bloom" ? 0.16f : 0.09f;
                        for (int p = 0; p < petals; p++)
                        {
                            float a = p / (float)petals * Mathf.PI * 2f;
                            Vector3 c = b + new Vector3(Mathf.Cos(a) * pr, h + 0.01f, Mathf.Sin(a) * pr);
                            mb.Ellipsoid(c, new Vector3(pr * 0.75f, 0.025f, pr * 0.45f), 4, 6, _ => main);
                        }
                        mb.Sphere(b + new Vector3(0, h + 0.04f, 0), pr * 0.4f, glow, 4, 6);
                        mb.Ellipsoid(b + new Vector3(0.06f, 0.08f, 0), new Vector3(0.08f, 0.015f, 0.04f), 3, 5, _ => ColorUtil.Hex("#5E9A36"));
                    }
                    PropFactory.Spawn("Flower", mb.ToMesh(key), vt, Vector3.zero, Quaternion.identity, Vector3.one * 1.3f, visual);
                    var glowMb = new MeshBuilder();
                    glowMb.Sphere(new Vector3(0, 0.5f, 0), 0.05f, glow, 4, 6);
                    PropFactory.Spawn("Glow", glowMb.ToMesh(key + "_g"), MaterialLibrary.Emissive("node_glow_" + key, glow, glow * 1.6f), Vector3.zero, Quaternion.identity, Vector3.one, visual, false);
                    return glow;
                }
                case "herb":
                {
                    var mb = new MeshBuilder();
                    for (int i = 0; i < 7; i++)
                    {
                        float a = i / 7f * Mathf.PI * 2f;
                        Vector3 tip = new Vector3(Mathf.Cos(a) * 0.22f, 0.32f + (i % 2) * 0.08f, Mathf.Sin(a) * 0.22f);
                        mb.Tube(new List<Vector3> { Vector3.zero, tip * 0.5f + Vector3.up * 0.12f, tip }, new List<float> { 0.04f, 0.05f, 0.005f }, 4, (t, u) => Color.Lerp(main.Darken(0.25f), main, t), false, false);
                    }
                    PropFactory.Spawn("Herb", mb.ToMesh(key), vt, Vector3.zero, Quaternion.identity, Vector3.one * 1.3f, visual);
                    return glow;
                }
                case "mushroom":
                {
                    var glowMat = MaterialLibrary.Toon("node_shroom_" + key, new MaterialLibrary.ToonOptions { Color = Color.white, Emission = glow * 0.8f, Outline = 0.6f });
                    PropFactory.Spawn("Shroom", PropFactory.Mushroom(1, true), glowMat, Vector3.zero, Quaternion.identity, Vector3.one * 1.6f, visual);
                    PropFactory.Spawn("Shroom2", PropFactory.Mushroom(2, true), glowMat, new Vector3(0.22f, 0, 0.1f), Quaternion.Euler(0, 40, 0), Vector3.one * 1.1f, visual);
                    return glow;
                }
                case "log":
                {
                    var mb = new MeshBuilder();
                    mb.Tube(new List<Vector3> { new Vector3(-0.55f, 0.18f, 0), new Vector3(0.55f, 0.2f, 0.08f) }, new List<float> { 0.2f, 0.18f }, 9, (t, a) => a > 0.15f && a < 0.4f ? ColorUtil.Hex("#7DB548") : main, true, true);
                    mb.Disc(new Vector3(0.56f, 0.2f, 0.08f), 0.17f, 9, glow, false);
                    PropFactory.Spawn("Log", mb.ToMesh(key), vt, Vector3.zero, Quaternion.identity, Vector3.one * 1.2f, visual);
                    return glow;
                }
                case "ore":
                {
                    PropFactory.Spawn("Rock", PropFactory.Rock(9, ColorUtil.Hex("#8E877A"), false), MaterialLibrary.Toon("rock", default), new Vector3(0, -0.1f, 0), Quaternion.identity, Vector3.one, visual);
                    var veins = new MeshBuilder();
                    var rng = new Rng(key.GetHashCode());
                    for (int i = 0; i < 6; i++)
                    {
                        Vector3 d = new Vector3(rng.Range(-1f, 1f), rng.Range(0.2f, 0.8f), rng.Range(-1f, 1f));
                        veins.Ellipsoid(new Vector3(0, 0.25f, 0) + d.normalized * 0.42f, new Vector3(0.1f, 0.08f, 0.1f) * rng.Range(0.7f, 1.3f), 3, 5, _ => main);
                    }
                    PropFactory.Spawn("Veins", veins.ToMesh(key), MaterialLibrary.Emissive("node_ore_" + key, main, glow * 0.9f, 0.6f), Vector3.zero, Quaternion.identity, Vector3.one, visual);
                    return glow;
                }
                default:
                    PropFactory.Spawn("Rock", PropFactory.Rock(9, ColorUtil.Hex("#9E9585"), true), MaterialLibrary.Toon("rock", default), new Vector3(0, -0.1f, 0), Quaternion.identity, Vector3.one * 0.9f, visual);
                    PropFactory.Spawn("Crystals", PropFactory.CrystalCluster(1, main, glow),
                        MaterialLibrary.Toon("node_crystal_" + key, new MaterialLibrary.ToonOptions { Color = Color.white, Emission = main * 0.7f, Outline = 0.7f, Rim = new Color(glow.r, glow.g, glow.b, 0.6f) }),
                        new Vector3(0.1f, 0.3f, 0), Quaternion.identity, Vector3.one, visual);
                    return glow;
            }
        }
    }
}
