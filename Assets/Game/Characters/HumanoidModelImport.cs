using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Uses an imported image-to-3D model (Resources/Art/Characters/&lt;Name&gt;/&lt;Name&gt;: Tamer, MasterRowan,
    /// ProfessorLumi, Fern) as a person's body while keeping HumanoidRig's procedural animation. The A-pose mesh is
    /// normalised (facing +Z, feet on y = 0, the procedural figure's height) and a skeleton matching HumanoidFactory's is
    /// fitted from its shape: foot clusters, crotch and pelvis height, hands at the lateral extremes, the arm axis up to
    /// the armpit and shoulder, the neck and head at the top. Skin weights come from distance to the bones, smoothed
    /// across neighbouring vertices like DragonModelImport's. The arms are lowered from the A-pose to the procedural
    /// rest pose through the bind poses, so HumanoidRig sees the same rest pose and swing axes as on the procedural
    /// figure. The procedural staff and cape attach to the fitted hand and back. Without a model nothing changes.
    /// </summary>
    public static class HumanoidModelImport
    {
        const int Torso = 0, Hips = 1, Head = 2, Thigh0 = 3, Shin0 = 5, Arm0 = 7, Fore0 = 9, BoneCount = 11;
        const float MinRestArm = 8f, MaxRestArm = 30f;   // arm tilt from vertical at rest; 8° is the procedural figure's
        const int SampleCount = 48000;

        public class Fitted
        {
            public Mesh Mesh;
            public Texture2D Texture;
            public string Source;
            public float Height;
            public Matrix4x4 Normalize;   // source mesh space → fitted model space
            // Joints in model space, as found on the A-pose mesh.
            public Vector3 HipsPos, NeckBase, HeadPivot, HeadCenter;
            public Vector3[] Foot = new Vector3[2], Thigh = new Vector3[2], Knee = new Vector3[2];
            public Vector3[] Shoulder = new Vector3[2], Elbow = new Vector3[2], Hand = new Vector3[2], HandTip = new Vector3[2];
            public float[] ArmAPose = new float[2], ArmRest = new float[2];   // degrees from vertical
            public Quaternion[] ArmDrop = new Quaternion[2];                  // A-pose → rest, about the shoulder
            public float CrotchY = -1f, NeckY;
            public Vector3 CapeAnchor;
            public float CapeTilt, CapeWidth = 1f;
            public bool[] FootFound = new bool[2], HandFound = new bool[2];
            public bool HeadFound;
            public bool AllFound => FootFound[0] && FootFound[1] && HandFound[0] && HandFound[1] && HeadFound;
            public string Summary;
        }

        static readonly Dictionary<string, Fitted> Cache = new Dictionary<string, Fitted>();

        public static string ModelName(Outfit o)
        {
            switch (o)
            {
                case Outfit.Mentor: return "MasterRowan";
                case Outfit.Teacher: return "ProfessorLumi";
                case Outfit.Shopkeeper: return "Fern";
                case Outfit.Tamer: return "Tamer";
                case Outfit.Banker: return "Banker";
                case Outfit.Auctioneer: return "Auctioneer";
                case Outfit.Merchant: return "Merchant";
                case Outfit.Warden: return "PortalWarden";
                default: return o.ToString();
            }
        }

        /// <summary>Overall height (hair or hat included) the model is scaled to: the procedural figure's, whose head top is at 1.6 u.</summary>
        public static float TargetHeight(Outfit o)
        {
            switch (o)
            {
                case Outfit.Mentor: return 1.88f;       // wizard hat
                case Outfit.Shopkeeper: return 1.68f;   // hair bun
                case Outfit.Teacher: return 1.62f;
                default: return 1.65f;                  // spiky hair
            }
        }

        public static bool HasModel(Outfit o) => CharacterModels.LoadPrefab(ModelName(o)) != null;

        /// <summary>Builds a rigged person from the imported model, or returns null when there is none.</summary>
        public static HumanoidRig TryCreate(string name, Outfit outfit)
        {
            string key = ModelName(outfit);
            if (!Cache.TryGetValue(key, out var fit))
            {
                var prefab = CharacterModels.LoadPrefab(key);
                if (prefab == null) return null;
                var mesh = CharacterModels.CombinedMesh(prefab);
                if (mesh == null || mesh.vertexCount < 100) return null;
                fit = Fit(mesh, CharacterModels.LoadBaseColor(key), key, outfit);
                if (!fit.AllFound) Debug.LogWarning("[HumanoidModelImport] " + key + " is not a clean A-pose; some joints are guessed: " + fit.Summary);
                Cache[key] = fit;
            }
            return Build(fit, name, outfit);
        }

        /// <summary>Rigs an arbitrary mesh the same way (used by the automated test with a stand-in mesh).</summary>
        public static HumanoidRig CreateFromMesh(Mesh source, Texture2D texture, Outfit outfit, string name, out Fitted fit)
        {
            fit = Fit(source, texture, "test_" + name, outfit);
            return Build(fit, name, outfit);
        }

        // ------------------------------------------------------------------ fitting

        static Fitted Fit(Mesh src, Texture2D tex, string label, Outfit outfit)
        {
            float H = TargetHeight(outfit);
            var v = src.vertices;
            var n = src.normals;
            if (n == null || n.Length != v.Length) { src.RecalculateNormals(); n = src.normals; }
            var tris = src.triangles;
            int count = v.Length;
            var fit = new Fitted { Texture = tex, Source = label, Height = H };

            // Area-weighted surface samples make the shape analysis independent of how the generator tessellated.
            var b = new Bounds(v[0], Vector3.zero);
            foreach (var p in v) b.Encapsulate(p);
            float s = H / Mathf.Max(b.size.y, 1e-5f);
            var raw = SampleSurface(v, tris, SampleCount);

            // --- facing: in an A-pose the hands make the body widest from side to side, and the toes point forward
            // of the ankles. Generators export axis-aligned models, so only the four axis directions are tested.
            var xl = new List<float>(); var zl = new List<float>();
            foreach (var p in raw) if (p.y > b.center.y) { xl.Add(p.x); zl.Add(p.z); }
            float yaw = Spread(zl) > Spread(xl) ? 90f : 0f;
            float toe = ToeCue(raw, b, s, H, yaw);
            if (toe < -0.003f * H) { yaw += 180f; toe = -toe; }
            var rot = Quaternion.Euler(0, yaw, 0);
            Matrix4x4 M = Matrix4x4.TRS(Vector3.zero, rot, Vector3.one * s) * Matrix4x4.Translate(-b.center);
            var pv = new Vector3[count];
            var pn = new Vector3[count];
            float minY = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                pv[i] = M.MultiplyPoint3x4(v[i]);
                pn[i] = (rot * n[i]).normalized;
                minY = Mathf.Min(minY, pv[i].y);
            }
            var sp = new Vector3[raw.Length];
            for (int i = 0; i < raw.Length; i++) sp[i] = M.MultiplyPoint3x4(raw[i]);

            // --- feet: the lowest samples, split into left (+x) and right (-x). Found when there is a clear gap between them.
            var sole = new List<Vector3>();
            foreach (var p in sp) if (p.y - minY < 0.05f * H) sole.Add(p);
            xl.Clear();
            foreach (var p in sole) xl.Add(p.x);
            float midX = xl.Count > 0 ? (Percentile(xl, 0.05f) + Percentile(xl, 0.95f)) * 0.5f : 0f;
            var foot = new Vector3[2];
            var footN = new int[2];
            int gapN = 0;
            foreach (var p in sole)
            {
                int k = p.x >= midX ? 0 : 1;
                foot[k] += p; footN[k]++;
                if (Mathf.Abs(p.x - midX) < 0.012f * H) gapN++;
            }
            for (int k = 0; k < 2; k++)
            {
                foot[k] = footN[k] > 0 ? foot[k] / footN[k] : new Vector3(midX + (k == 0 ? 0.06f : -0.06f) * H, minY, 0f);
                foot[k].y -= minY;
            }
            bool feetApart = gapN < 0.03f * sole.Count && foot[0].x - foot[1].x > 0.06f * H;
            for (int k = 0; k < 2; k++) fit.FootFound[k] = footN[k] >= 20 && feetApart;

            // Re-centre: feet midway on x, the ankle column on z (the support point under an upright figure).
            float ankleZ = 0f; int ankleN = 0;
            foreach (var p in sp)
            {
                float y = p.y - minY;
                if (y > 0.07f * H && y < 0.15f * H && Mathf.Abs(p.x - midX) < 0.2f * H) { ankleZ += p.z; ankleN++; }
            }
            ankleZ = ankleN >= 20 ? ankleZ / ankleN : (foot[0].z + foot[1].z) * 0.5f;
            var offset = new Vector3(-(foot[0].x + foot[1].x) * 0.5f, -minY, -ankleZ);
            M = Matrix4x4.Translate(offset) * M;
            fit.Normalize = M;
            for (int i = 0; i < count; i++) pv[i] += offset;
            for (int i = 0; i < sp.Length; i++) sp[i] += offset;
            for (int k = 0; k < 2; k++) { foot[k].x += offset.x; foot[k].z += offset.z; }

            // Samples sorted by height for band queries.
            System.Array.Sort(sp, (p1, p2) => p1.y.CompareTo(p2.y));
            var sy = new float[sp.Length];
            for (int i = 0; i < sp.Length; i++) sy[i] = sp[i].y;
            var band = new List<Vector3>(4096);
            void Band(float y0, float y1)
            {
                band.Clear();
                int lo = 0, hi = sy.Length;
                while (lo < hi) { int mid = (lo + hi) >> 1; if (sy[mid] < y0) lo = mid + 1; else hi = mid; }
                for (int i = lo; i < sp.Length && sy[i] < y1; i++) band.Add(sp[i]);
            }
            float BodyZ(float y0, float y1, float halfX)
            {
                Band(y0, y1);
                zl.Clear();
                foreach (var p in band) if (Mathf.Abs(p.x) < halfX) zl.Add(p.z);
                return zl.Count < 10 ? 0f : (Percentile(zl, 0.1f) + Percentile(zl, 0.9f)) * 0.5f;
            }
            float step = 0.01f * H;

            // --- crotch: scanning up between the legs, the first height where the surface crosses the middle (one
            // band is enough: under a tunic it can be a flat bottom).
            if (fit.FootFound[0] && fit.FootFound[1])
            {
                for (float y = 0.12f * H; y < 0.62f * H && fit.CrotchY < 0f; y += step)
                {
                    Band(y, y + step);
                    int central = 0;
                    foreach (var p in band) if (Mathf.Abs(p.x) < 0.012f * H && Mathf.Abs(p.z) < 0.1f * H) central++;
                    if (central >= 3) fit.CrotchY = y + step * 0.5f;
                }
            }
            // The hip joints sit a little above the crotch.
            float hipY = fit.CrotchY > 0f ? Mathf.Clamp(fit.CrotchY + 0.07f * H, 0.4f * H, 0.56f * H) : 0.47f * H;
            float hipsZ = BodyZ(hipY - 0.05f * H, hipY + 0.05f * H, 0.08f * H);

            // --- legs: straight lines from the hip joints over the knees to the feet.
            float kneeY = Mathf.Lerp(0.04f * H, hipY, 0.5f);
            for (int k = 0; k < 2; k++)
            {
                float sg = k == 0 ? 1f : -1f;
                Band(kneeY - 0.03f * H, kneeY + 0.03f * H);
                Vector3 kc = Vector3.zero; int kn = 0;
                foreach (var p in band) if (sg * p.x > 0.008f * H && sg * p.x < 0.22f * H) { kc += p; kn++; }
                float kx = foot[k].x, kz = hipsZ;
                if (kn >= 15 && fit.FootFound[k])
                {
                    kc /= kn;
                    if (Mathf.Abs(kc.x - foot[k].x) < 0.04f * H) { kx = kc.x; kz = kc.z; }
                }
                kx = sg * Mathf.Clamp(sg * kx, 0.03f * H, 0.09f * H);
                float tx = kx + (kx - foot[k].x) * (hipY - kneeY) / Mathf.Max(kneeY - 0.03f * H, 0.01f);
                tx = sg * Mathf.Clamp(sg * tx, 0.03f * H, 0.08f * H);
                fit.Knee[k] = new Vector3(kx, kneeY, kz);
                fit.Thigh[k] = new Vector3(tx, hipY, kz);
                fit.Foot[k] = new Vector3(foot[k].x, Mathf.Max(foot[k].y, 0.02f * H), foot[k].z);
            }
            fit.HipsPos = new Vector3(0, hipY + 0.0125f * H, (fit.Thigh[0].z + fit.Thigh[1].z) * 0.5f);
            float upperZ = BodyZ(0.55f * H, 0.7f * H, 0.08f * H);

            // --- arms. The hands are the lateral extremes. Walking up from the hand, horizontal slices of the arm stay
            // separated from the torso until the armpit; the slice centres trace the arm's axis up to the shoulder.
            float gap = 0.025f * H, bandH = 0.015f * H;
            var edges = new List<Vector2>[2];
            var armpit = new float[2];
            var armR = new float[2];
            var xs = new List<float>();
            for (int k = 0; k < 2; k++)
            {
                float sg = k == 0 ? 1f : -1f;
                edges[k] = new List<Vector2>();
                Band(0.2f * H, 0.92f * H);
                Vector3 tip = new Vector3(sg * 0.3f * H, 0.5f * H, upperZ);
                float far = float.MinValue;
                foreach (var p in band) if (sg * p.x > far) { far = sg * p.x; tip = p; }
                Band(tip.y - 0.07f * H, tip.y + 0.07f * H);
                Vector3 hc = Vector3.zero; int hn = 0;
                foreach (var p in band) if ((p - tip).sqrMagnitude < 0.06f * H * 0.06f * H) { hc += p; hn++; }
                hc = hn > 0 ? hc / hn : tip;

                var axis = new List<Vector3>();
                var radii = new List<float>();
                armpit[k] = -1f;
                int merged = 0;
                for (float y = hc.y; y < 0.9f * H; y += step)
                {
                    Band(y, y + bandH);
                    xs.Clear();
                    foreach (var p in band) if (sg * p.x > 0f) xs.Add(sg * p.x);
                    if (xs.Count < 4) continue;
                    xs.Sort();
                    float outer = xs[xs.Count - 1], inner = -1f, edge = -1f;
                    for (int i = xs.Count - 1; i > 0; i--)
                        if (xs[i] - xs[i - 1] > gap) { inner = xs[i]; edge = xs[i - 1]; break; }
                    if (inner > 0f)
                    {
                        merged = 0;
                        Vector3 m = Vector3.zero; int mn = 0;
                        foreach (var p in band) if (sg * p.x >= inner) { m.z += p.z; mn++; }
                        axis.Add(new Vector3(sg * (outer + inner) * 0.5f, y + bandH * 0.5f, m.z / Mathf.Max(1, mn)));
                        radii.Add((outer - inner) * 0.5f);
                        edges[k].Add(new Vector2(y + bandH * 0.5f, edge));
                    }
                    else if (axis.Count > 0) { if (++merged >= 2) { armpit[k] = y - step + bandH * 0.5f; break; } }
                    else if (y > hc.y + 0.15f * H) break;   // never separated: the arm rests against the body
                }

                Vector3 S;
                if (armpit[k] > 0f && axis.Count >= 4)
                {
                    LineFit(axis, out var mean, out var d);
                    if (d.y > 0f) d = -d;
                    float alpha = Mathf.Acos(Mathf.Clamp(-d.y, -1f, 1f)) * Mathf.Rad2Deg;
                    // The slices separate a little below the real armpit crease; the shoulder joint is above it.
                    float crease = armpit[k] + Mathf.Min(gap / Mathf.Tan(Mathf.Clamp(alpha, 20f, 70f) * Mathf.Deg2Rad), 0.06f * H);
                    float shY = Mathf.Min(crease + 0.03f * H, 0.85f * H);
                    S = mean + d * ((shY - mean.y) / Mathf.Min(d.y, -0.05f));
                    float torsoEdge = Mathf.Max(edges[k][edges[k].Count - 1].y, 0.05f * H);   // torso side just below the armpit
                    S.x = sg * Mathf.Clamp(sg * S.x, torsoEdge - 0.04f * H, torsoEdge + 0.05f * H);
                    radii.Sort();
                    armR[k] = Mathf.Clamp(radii[radii.Count / 2] * Mathf.Cos(alpha * Mathf.Deg2Rad), 0.02f * H, 0.06f * H);
                }
                else
                {
                    S = new Vector3(sg * 0.13f * H, 0.72f * H, upperZ);
                    armR[k] = 0.035f * H;
                }
                fit.Shoulder[k] = S;
                fit.Hand[k] = hc;
                fit.HandTip[k] = tip;
                fit.Elbow[k] = (S + hc) * 0.5f;
                fit.ArmAPose[k] = Vector3.Angle(hc - S, Vector3.down);
                fit.HandFound[k] = hn >= 15 && armpit[k] > 0f && hc.y > 0.2f * H && hc.y < 0.85f * H && sg * hc.x > sg * S.x;
            }

            // Rest pose: lower each arm to the procedural tilt, or as far as it clears the body beside it.
            for (int k = 0; k < 2; k++)
            {
                float sg = k == 0 ? 1f : -1f;
                Vector3 S = fit.Shoulder[k];
                float L = (fit.Hand[k] - S).magnitude;
                float handLow = fit.Hand[k].y - 0.07f * H;
                float BodyEdge(float y)
                {
                    if (y >= handLow && edges[k].Count > 0)
                    {
                        // Beside the A-pose arm: the torso edge found while scanning it.
                        Vector2 best = edges[k][0];
                        foreach (var e in edges[k]) if (Mathf.Abs(e.x - y) < Mathf.Abs(best.x - y)) best = e;
                        return best.y;
                    }
                    Band(y - 0.01f * H, y + 0.01f * H);
                    float m = 0f;
                    foreach (var p in band) m = Mathf.Max(m, sg * p.x);
                    return m;
                }
                float rest = MinRestArm;
                for (; rest < MaxRestArm; rest += 1f)
                {
                    bool clear = true;
                    float sn = Mathf.Sin(rest * Mathf.Deg2Rad), cs = Mathf.Cos(rest * Mathf.Deg2Rad);
                    for (float t = 0.35f; t <= 1.001f && clear; t += 0.13f)
                        if (sg * S.x + sn * L * t - armR[k] < BodyEdge(S.y - cs * L * t) + 0.01f * H) clear = false;
                    if (clear) break;
                }
                fit.ArmRest[k] = rest;
                Vector3 relaxed = Quaternion.Euler(0, 0, sg * rest) * Vector3.down;
                fit.ArmDrop[k] = Quaternion.FromToRotation((fit.Hand[k] - S).normalized, relaxed);
            }
            float shoulderY = (fit.Shoulder[0].y + fit.Shoulder[1].y) * 0.5f;
            float shoulderX = (fit.Shoulder[0].x - fit.Shoulder[1].x) * 0.5f;
            float chestZ = BodyZ(hipY + 0.1f * H, shoulderY - 0.04f * H, 0.08f * H);

            // --- neck and head: the narrowest slice between the shoulders and the widest part of the head.
            var slices = new List<Vector3>();   // (y, width + depth, centre z)
            for (float y = shoulderY; y < 0.98f * H; y += step)
            {
                Band(y, y + step);
                float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue, zs = 0f;
                int c = 0;
                foreach (var p in band)
                {
                    if (Mathf.Abs(p.x) > shoulderX + 0.02f * H) continue;
                    x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z); zs += p.z; c++;
                }
                if (c >= 6) slices.Add(new Vector3(y + step * 0.5f, (x1 - x0) + (z1 - z0), zs / c));
            }
            int wi = -1, ni = -1;
            for (int i = 0; i < slices.Count; i++) if (slices[i].x > shoulderY + 0.1f * H && (wi < 0 || slices[i].y > slices[wi].y)) wi = i;
            for (int i = 0; i < wi; i++) if (slices[i].x > shoulderY + 0.01f * H && (ni < 0 || slices[i].y < slices[ni].y)) ni = i;
            float neckY = ni >= 0 ? slices[ni].x : shoulderY + 0.07f * H;
            float neckZ = ni >= 0 ? slices[ni].z : chestZ;
            bool narrowNeck = ni >= 0 && slices[ni].y < 0.8f * slices[wi].y && H - neckY > 0.1f * H;
            fit.NeckY = neckY;
            fit.NeckBase = new Vector3(0, neckY - 0.02f * H, neckZ);
            fit.HeadPivot = new Vector3(0, neckY + 0.02f * H, neckZ);
            Band(neckY + 0.02f * H, H + 1f);
            Vector3 headC = Vector3.zero; int headN = 0;
            foreach (var p in band) if (Mathf.Abs(p.x) < shoulderX) { headC += p; headN++; }
            fit.HeadCenter = headN > 0 ? headC / headN : new Vector3(0, Mathf.Lerp(neckY, H, 0.5f), neckZ);
            fit.HeadFound = narrowNeck && headN > 100 && Mathf.Abs(fit.HeadCenter.x) < 0.05f * H;

            // --- cape: hangs from just above the shoulders, behind the back, tilted back until it clears the body.
            const int gx = 50, gy = 50;
            float cell = H / gy;
            var back = new float[gx, gy];
            for (int i = 0; i < gx; i++) for (int j = 0; j < gy; j++) back[i, j] = float.MaxValue;
            foreach (var p in sp)
            {
                if (Mathf.Abs(p.x) > shoulderX) continue;   // without the A-posed arms
                int ix = Mathf.Clamp((int)(p.x / cell + gx * 0.5f), 0, gx - 1), iy = Mathf.Clamp((int)(p.y / cell), 0, gy - 1);
                back[ix, iy] = Mathf.Min(back[ix, iy], p.z);
            }
            float BackZ(float x, float y)
            {
                int ix = (int)(x / cell + gx * 0.5f), iy = (int)(y / cell);
                float m = float.MaxValue;
                for (int i = ix - 1; i <= ix + 1; i++) if (i >= 0 && i < gx && iy >= 0 && iy < gy) m = Mathf.Min(m, back[i, iy]);
                return m;
            }
            float capeTop = shoulderY + 0.025f * H;
            float backTop = Mathf.Min(BackZ(0f, capeTop - 0.02f * H), BackZ(0f, capeTop - 0.05f * H));
            if (backTop == float.MaxValue) backTop = chestZ - 0.1f * H;
            fit.CapeAnchor = new Vector3(0, capeTop, backTop - 0.03f + 0.06f);
            fit.CapeWidth = Mathf.Clamp(2f * shoulderX / 0.43f, 0.85f, 1.35f);
            float capeLen = HumanoidFactory.CapeLength(outfit);
            float tilt = 0f;
            for (; tilt < 45f; tilt += 1.5f)
            {
                bool clear = true;
                var tr = Quaternion.Euler(tilt, 0, 0);
                for (int r = 1; r <= 6 && clear; r++)
                for (int u = -1; u <= 1 && clear; u++)
                {
                    float vv = r / 6f, uu = u * 0.25f;
                    var local = new Vector3(uu * Mathf.Lerp(0.36f, 0.5f, vv) * fit.CapeWidth, -vv * capeLen, -Mathf.Cos(uu * Mathf.PI) * 0.06f - vv * 0.08f);
                    Vector3 q = fit.CapeAnchor + tr * local;
                    if (q.y > 0.05f * H && q.z > BackZ(q.x, q.y) - 0.015f) clear = false;
                }
                if (clear) break;
            }
            fit.CapeTilt = Mathf.Max(0f, tilt - 4f);   // HumanoidRig always swings it back at least ~4°

            // --- weights: distance to each bone's segment, normalised by the bone's thickness, gated by side and height.
            var segA = new Vector3[BoneCount]; var segB = new Vector3[BoneCount]; var rad = new float[BoneCount];
            segA[Hips] = new Vector3(0, hipY - 0.06f * H, hipsZ); segB[Hips] = new Vector3(0, hipY + 0.04f * H, hipsZ); rad[Hips] = 0.1f * H;
            segA[Torso] = new Vector3(0, hipY + 0.08f * H, chestZ); segB[Torso] = new Vector3(0, neckY - 0.03f * H, chestZ); rad[Torso] = 0.11f * H;
            segA[Head] = fit.HeadPivot; segB[Head] = fit.HeadCenter + Vector3.up * 0.05f * H; rad[Head] = 0.12f * H;
            for (int k = 0; k < 2; k++)
            {
                segA[Thigh0 + k] = fit.Thigh[k]; segB[Thigh0 + k] = fit.Knee[k]; rad[Thigh0 + k] = 0.06f * H;
                segA[Shin0 + k] = fit.Knee[k]; segB[Shin0 + k] = fit.Foot[k]; rad[Shin0 + k] = 0.055f * H;
                segA[Arm0 + k] = fit.Shoulder[k]; segB[Arm0 + k] = fit.Elbow[k]; rad[Arm0 + k] = Mathf.Max(armR[k] * 1.3f, 0.04f * H);
                segA[Fore0 + k] = fit.Elbow[k]; segB[Fore0 + k] = fit.HandTip[k]; rad[Fore0 + k] = Mathf.Max(armR[k] * 1.2f, 0.035f * H);
            }
            float crotch = fit.CrotchY > 0f ? fit.CrotchY : hipY - 0.07f * H;
            var w = new float[count, BoneCount];
            var nd = new float[BoneCount];
            var gate = new float[BoneCount];
            for (int i = 0; i < count; i++)
            {
                var p = pv[i];
                float left = MathUtil.Smooth(-0.012f * H, 0.012f * H, p.x);
                float legs = MathUtil.Smooth(hipY + 0.04f * H, hipY - 0.02f * H, p.y) * (p.y < crotch ? 3f : 1f);
                gate[Hips] = 1f;
                gate[Torso] = MathUtil.Smooth(neckY + 0.05f * H, neckY, p.y);
                gate[Head] = MathUtil.Smooth(neckY - 0.04f * H, neckY + 0.01f * H, p.y);
                for (int k = 0; k < 2; k++)
                {
                    float side = k == 0 ? left : 1f - left;
                    float sg = k == 0 ? 1f : -1f;
                    gate[Thigh0 + k] = gate[Shin0 + k] = side * legs;
                    float arm = side * MathUtil.Smooth(shoulderX - 0.07f * H, shoulderX - 0.02f * H, sg * p.x);
                    gate[Arm0 + k] = gate[Fore0 + k] = arm;
                }
                float best = float.MaxValue;
                for (int k = 0; k < BoneCount; k++)
                {
                    nd[k] = DragonModelImport.SegDist(p, segA[k], segB[k]) / rad[k];
                    if (gate[k] > 0f) best = Mathf.Min(best, nd[k]);
                }
                for (int k = 0; k < BoneCount; k++)
                    if (gate[k] > 0f) w[i, k] = gate[k] * Mathf.Exp(-(nd[k] - best) * 5f);
            }
            DragonModelImport.SmoothWeights(w, pv, tris, count, 3);
            var weights = new BoneWeight[count];
            var tmp = new float[BoneCount];
            for (int i = 0; i < count; i++)
            {
                for (int k = 0; k < BoneCount; k++) tmp[k] = w[i, k];
                weights[i] = DragonModelImport.TopFour(tmp);
            }

            var mesh = new Mesh { name = "Fitted_" + label, indexFormat = count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.vertices = pv;
            mesh.normals = pn;
            var uv = new List<Vector2>();
            src.GetUVs(0, uv);
            if (uv.Count == count) mesh.SetUVs(0, uv);
            var colors = src.colors;
            if (colors == null || colors.Length != count) { colors = new Color[count]; for (int i = 0; i < count; i++) colors[i] = Color.white; }
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.boneWeights = weights;
            mesh.RecalculateBounds();
            fit.Mesh = mesh;

            fit.Summary = $"feet {Yes(fit.FootFound[0])}/{Yes(fit.FootFound[1])}, hands {Yes(fit.HandFound[0])}/{Yes(fit.HandFound[1])}, head {Yes(fit.HeadFound)}; " +
                          $"yaw {yaw:0}, toe cue {toe / H:0.000}, crotch y {fit.CrotchY:0.00}, hips y {hipY:0.00}, shoulders y {shoulderY:0.00} x ±{shoulderX:0.00}, " +
                          $"arms {fit.ArmAPose[0]:0}°/{fit.ArmAPose[1]:0}° → rest {fit.ArmRest[0]:0}°/{fit.ArmRest[1]:0}°, neck y {neckY:0.00}, cape tilt {fit.CapeTilt:0}°";
            Debug.Log($"[HumanoidModelImport] Fitted {label}: {count} verts, scale {s:0.000}, {fit.Summary}");
            return fit;
        }

        static string Yes(bool b) => b ? "found" : "guessed";

        /// <summary>Uniform random points on the surface (deterministic), area-weighted.</summary>
        static Vector3[] SampleSurface(Vector3[] v, int[] tris, int target)
        {
            int tc = tris.Length / 3;
            var cum = new float[tc];
            float total = 0f;
            for (int t = 0; t < tc; t++)
            {
                Vector3 a = v[tris[t * 3]], b = v[tris[t * 3 + 1]], c = v[tris[t * 3 + 2]];
                total += Vector3.Cross(b - a, c - a).magnitude * 0.5f;
                cum[t] = total;
            }
            var rnd = new System.Random(20241017);
            var pts = new Vector3[target];
            for (int i = 0; i < target; i++)
            {
                float r = (float)rnd.NextDouble() * total;
                int lo = 0, hi = tc - 1;
                while (lo < hi) { int mid = (lo + hi) >> 1; if (cum[mid] < r) lo = mid + 1; else hi = mid; }
                Vector3 a = v[tris[lo * 3]], b = v[tris[lo * 3 + 1]], c = v[tris[lo * 3 + 2]];
                float u = (float)rnd.NextDouble(), w = (float)rnd.NextDouble();
                if (u + w > 1f) { u = 1f - u; w = 1f - w; }
                pts[i] = a + (b - a) * u + (c - a) * w;
            }
            return pts;
        }

        /// <summary>Soles minus ankles along the forward axis, after turning the model by `yaw`: positive when it faces +Z.</summary>
        static float ToeCue(Vector3[] pts, Bounds b, float s, float H, float yaw)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            float soleZ = 0f, ankleZ = 0f; int soleN = 0, ankleN = 0;
            foreach (var raw in pts)
            {
                var p = rot * (raw - b.center) * s;
                float y = p.y + H * 0.5f;
                if (Mathf.Abs(p.x) > 0.25f * H) continue;
                if (y < 0.04f * H) { soleZ += p.z; soleN++; }
                else if (y > 0.07f * H && y < 0.15f * H) { ankleZ += p.z; ankleN++; }
            }
            return soleN > 0 && ankleN > 0 ? soleZ / soleN - ankleZ / ankleN : 0f;
        }

        static float Spread(List<float> vals) => vals.Count == 0 ? 0f : Percentile(vals, 0.995f) - Percentile(vals, 0.005f);

        static float Percentile(List<float> vals, float q)
        {
            vals.Sort();
            return vals[Mathf.Clamp((int)(q * (vals.Count - 1)), 0, vals.Count - 1)];
        }

        /// <summary>Least-squares line through points: their mean and principal direction.</summary>
        static void LineFit(List<Vector3> pts, out Vector3 mean, out Vector3 dir)
        {
            mean = Vector3.zero;
            foreach (var p in pts) mean += p;
            mean /= pts.Count;
            float xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
            foreach (var p in pts)
            {
                var d = p - mean;
                xx += d.x * d.x; xy += d.x * d.y; xz += d.x * d.z; yy += d.y * d.y; yz += d.y * d.z; zz += d.z * d.z;
            }
            dir = (pts[pts.Count - 1] - pts[0]).normalized;
            if (dir == Vector3.zero) dir = Vector3.down;
            for (int it = 0; it < 32; it++)   // power iteration
            {
                var nd = new Vector3(xx * dir.x + xy * dir.y + xz * dir.z, xy * dir.x + yy * dir.y + yz * dir.z, xz * dir.x + yz * dir.y + zz * dir.z);
                if (nd.sqrMagnitude < 1e-12f) break;
                dir = nd.normalized;
            }
        }

        // ------------------------------------------------------------------ rig

        static Transform Node(string name, Transform parent, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        static HumanoidRig Build(Fitted fit, string name, Outfit outfit)
        {
            var root = new GameObject(name);
            var rig = root.AddComponent<HumanoidRig>();
            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            rig.Model = model;
            var look = HumanoidFactory.LookFor(outfit);
            var mat = HumanoidFactory.BodyMaterial();

            // Same hierarchy and rest pose as HumanoidFactory's figure, so HumanoidRig animates it unchanged.
            var hips = Node("Hips", model, fit.HipsPos);
            rig.Hips = hips;
            rig.Legs = new Transform[2];
            rig.Shins = new Transform[2];
            for (int k = 0; k < 2; k++)
            {
                rig.Legs[k] = Node(k == 0 ? "ThighL" : "ThighR", hips, fit.Thigh[k] - fit.HipsPos);
                rig.Shins[k] = Node("Shin", rig.Legs[k], fit.Knee[k] - fit.Thigh[k]);
            }
            rig.LegLength = Mathf.Max(0.3f, (fit.Thigh[0].y + fit.Thigh[1].y) * 0.5f);
            var torso = Node("Torso", hips, Vector3.zero);
            rig.Torso = torso;
            if (HumanoidFactory.HasCape(outfit))
            {
                HumanoidFactory.AddCape(rig, torso, fit.CapeAnchor - fit.HipsPos, outfit, look, mat, fit.CapeWidth);
                rig.Cape.localRotation = Quaternion.Euler(fit.CapeTilt, 0, 0);
            }
            rig.Arms = new Transform[2];
            rig.Forearms = new Transform[2];
            for (int k = 0; k < 2; k++)
            {
                float sg = k == 0 ? 1f : -1f;
                var arm = Node(k == 0 ? "ArmL" : "ArmR", torso, fit.Shoulder[k] - fit.HipsPos);
                arm.localRotation = Quaternion.Euler(0, 0, fit.ArmRest[k] * sg);
                rig.Arms[k] = arm;
                rig.Forearms[k] = Node("Forearm", arm, new Vector3(0, -(fit.Elbow[k] - fit.Shoulder[k]).magnitude, 0));
            }
            if (HumanoidFactory.HasStaff(outfit))
                HumanoidFactory.AddStaff(rig, rig.Forearms[1], new Vector3(0, -(fit.Hand[1] - fit.Elbow[1]).magnitude, 0.03f), outfit, mat);
            var neck = Node("Neck", torso, fit.NeckBase - fit.HipsPos);
            rig.Head = Node("Head", neck, fit.HeadPivot - fit.NeckBase);
            rig.Eyes = new Transform[0];

            var bones = new Transform[BoneCount];
            bones[Torso] = torso; bones[Hips] = hips; bones[Head] = rig.Head;
            for (int k = 0; k < 2; k++)
            {
                bones[Thigh0 + k] = rig.Legs[k]; bones[Shin0 + k] = rig.Shins[k];
                bones[Arm0 + k] = rig.Arms[k]; bones[Fore0 + k] = rig.Forearms[k];
            }
            var skinGo = new GameObject("Skin");
            skinGo.transform.SetParent(model, false);
            var mesh = Object.Instantiate(fit.Mesh);
            var bind = new Matrix4x4[BoneCount];
            for (int k = 0; k < BoneCount; k++)
            {
                // Arm vertices are lowered from the A-pose into the rest pose (a rotation about the shoulder) as part of the bind.
                Matrix4x4 pose = Matrix4x4.identity;
                if (k >= Arm0)
                {
                    int side = (k - Arm0) % 2;
                    Vector3 S = fit.Shoulder[side];
                    pose = Matrix4x4.Translate(S) * Matrix4x4.Rotate(fit.ArmDrop[side]) * Matrix4x4.Translate(-S);
                }
                bind[k] = bones[k].worldToLocalMatrix * skinGo.transform.localToWorldMatrix * pose;
            }
            mesh.bindposes = bind;
            var smr = skinGo.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.quality = SkinQuality.Bone4;
            // Room for every pose HumanoidRig plays (arms up, kneeling, fainting).
            smr.localBounds = new Bounds(new Vector3(0, fit.Height * 0.55f, 0), new Vector3(1.6f, fit.Height * 1.35f, 1.9f));
            smr.sharedMaterial = fit.Texture == null ? mat : MaterialLibrary.Toon("model_" + fit.Source, new MaterialLibrary.ToonOptions
            {
                Color = Color.white, Texture = fit.Texture, Outline = 0.8f, OutlineTint = 0.4f, RampSmooth = 0.3f,
                Shade = new Color(0.8f, 0.78f, 0.88f), Rim = new Color(1f, 0.96f, 0.9f, 0.3f), Spec = new Color(1, 1, 1, 0.06f)
            });

            rig.BlobShadow = DragonFactory.CreateBlobShadow(root.transform, 0.42f);
            rig.Initialise();
            return rig;
        }
    }
}
