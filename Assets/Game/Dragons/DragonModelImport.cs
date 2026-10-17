using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Uses an imported image-to-3D model (Resources/Art/Characters/&lt;Element&gt;Dragon/&lt;Element&gt;Dragon) as a dragon's
    /// look while keeping the game's own procedural animation. The model is normalised (facing +Z, feet on y = 0,
    /// baby size), a skeleton matching DragonRig is fitted from the mesh's shape (four feet, hips, body, neck, head,
    /// a six-joint tail, both wings), and smooth skin weights are computed from distance to the bones and blended
    /// across neighbouring vertices. Falls back to the procedural sculpt when no model is present.
    /// </summary>
    public static class DragonModelImport
    {
        public const float TargetHeight = 0.7f;   // incl. horns; top of head ≈ 0.6 like the procedural baby
        const int Body = 0, Neck = 1, Head = 2, Leg0 = 3, Tail0 = 7, TailCount = 6, WingL = 13, WingR = 14, BoneCount = 15;

        public class Fitted
        {
            public Mesh Mesh;
            public Texture2D Texture;
            public Vector3[] Bones = new Vector3[BoneCount];   // rest positions, model space
            public float HipHeight;
            public string Source;
        }

        static readonly Dictionary<string, Fitted> Cache = new Dictionary<string, Fitted>();

        public static string ModelName(ElementId e) => e + "Dragon";

        public static bool HasModel(ElementId e) => CharacterModels.LoadPrefab(ModelName(e)) != null;

        /// <summary>Builds a rigged dragon from the imported model, or returns null when there is none.</summary>
        public static DragonRig TryCreate(ElementId element, string name, float scale, bool statue)
        {
            string key = ModelName(element);
            if (!Cache.TryGetValue(key, out var fit))
            {
                var prefab = CharacterModels.LoadPrefab(key);
                if (prefab == null) return null;
                var mesh = CharacterModels.CombinedMesh(prefab);
                if (mesh == null || mesh.vertexCount < 100) return null;
                fit = Fit(mesh, CharacterModels.LoadBaseColor(key), key);
                Cache[key] = fit;
            }
            return Build(fit, element, name, scale, statue);
        }

        /// <summary>Rigs an arbitrary mesh the same way (used by the automated test with a stand-in mesh).</summary>
        public static DragonRig CreateFromMesh(Mesh source, Texture2D texture, ElementId element, string name)
        {
            return Build(Fit(source, texture, "test_" + name), element, name, 1f, false);
        }

        // ------------------------------------------------------------------ fitting

        static Fitted Fit(Mesh src, Texture2D tex, string label)
        {
            var v = src.vertices;
            var n = src.normals;
            if (n == null || n.Length != v.Length) { src.RecalculateNormals(); n = src.normals; }
            int count = v.Length;

            // --- facing: the tail is the part of the lower body that reaches farthest from the feet; the head
            // faces the other way. Generators export axis-aligned models, so test the four axis directions.
            var b = new Bounds(v[0], Vector3.zero);
            foreach (var p in v) b.Encapsulate(p);
            float H = b.size.y;
            Vector3 c = b.center;
            Vector3 feetC = Vector3.zero; int feetN = 0;
            for (int i = 0; i < count; i++) if (v[i].y < b.min.y + H * 0.05f) { feetC += v[i]; feetN++; }
            feetC = feetN > 0 ? feetC / feetN : c;
            Vector2[] dirs = { new Vector2(0, 1), new Vector2(0, -1), new Vector2(1, 0), new Vector2(-1, 0) };
            var reach = new float[4];
            var vals = new List<float>(count);
            for (int k = 0; k < 4; k++)
            {
                vals.Clear();
                for (int i = 0; i < count; i++)
                {
                    if (v[i].y > b.min.y + H * 0.5f) continue;
                    vals.Add((v[i].x - feetC.x) * dirs[k].x + (v[i].z - feetC.z) * dirs[k].y);
                }
                vals.Sort();
                reach[k] = vals.Count > 0 ? vals[(int)(vals.Count * 0.97f)] : 0f;
            }
            int tailK = 0;
            for (int k = 1; k < 4; k++) if (reach[k] > reach[tailK]) tailK = k;
            Vector2 fwd = -dirs[tailK];
            float yaw = Mathf.Abs(fwd.x) > Mathf.Abs(fwd.y) ? (fwd.x > 0 ? 90f : -90f) : (fwd.y > 0 ? 0f : 180f);
            var rot = Quaternion.Euler(0, -yaw, 0);
            float s = TargetHeight / Mathf.Max(H, 1e-5f);

            var pv = new Vector3[count];
            var pn = new Vector3[count];
            var nb = new Bounds(rot * (v[0] - c) * s, Vector3.zero);
            for (int i = 0; i < count; i++)
            {
                pv[i] = rot * (v[i] - c) * s;
                pn[i] = (rot * n[i]).normalized;
                nb.Encapsulate(pv[i]);
            }
            for (int i = 0; i < count; i++) pv[i].y -= nb.min.y;
            H = TargetHeight;

            // --- feet: lowest vertices, split into the four quadrants.
            var feet = new Vector3[4];
            var fc = new int[4];
            float lowY = H * 0.05f;
            float medZ = 0f; int lowN = 0;
            for (int i = 0; i < count; i++) if (pv[i].y < lowY) { medZ += pv[i].z; lowN++; }
            medZ = lowN > 0 ? medZ / lowN : 0f;
            for (int i = 0; i < count; i++)
            {
                if (pv[i].y >= lowY) continue;
                int q = (pv[i].z >= medZ ? 0 : 2) + (pv[i].x >= 0 ? 0 : 1);
                feet[q] += pv[i]; fc[q]++;
            }
            Vector3[] fallback = { new Vector3(0.1f, 0, 0.12f), new Vector3(-0.1f, 0, 0.12f), new Vector3(0.11f, 0, -0.1f), new Vector3(-0.11f, 0, -0.1f) };
            for (int q = 0; q < 4; q++) feet[q] = fc[q] > 0 ? feet[q] / fc[q] : fallback[q];
            // Re-centre so the footprint sits on the origin.
            Vector3 foot = (feet[0] + feet[1] + feet[2] + feet[3]) * 0.25f;
            foot.y = 0f;
            for (int i = 0; i < count; i++) pv[i] -= foot;
            for (int q = 0; q < 4; q++) { feet[q] -= foot; feet[q].y = 0.02f; }

            float hipY = H * 0.34f;
            var hips = new Vector3[4];
            for (int q = 0; q < 4; q++) hips[q] = new Vector3(feet[q].x * 0.85f, hipY, feet[q].z);
            float frontZ = (hips[0].z + hips[1].z) * 0.5f, backZ = (hips[2].z + hips[3].z) * 0.5f;
            float halfW = Mathf.Max(Mathf.Abs(feet[0].x), Mathf.Abs(feet[2].x), 0.05f);

            // --- head: the high, central region in front of the front legs.
            Vector3 headC = Vector3.zero; int hn = 0;
            float headMinY = H;
            for (int i = 0; i < count; i++)
            {
                var p = pv[i];
                if (p.y > H * 0.58f && p.z > frontZ - H * 0.05f && Mathf.Abs(p.x) < halfW * 1.6f) { headC += p; hn++; headMinY = Mathf.Min(headMinY, p.y); }
            }
            headC = hn > 0 ? headC / hn : new Vector3(0, H * 0.72f, frontZ + 0.08f);
            headC.x = 0f;
            Vector3 headPivot = new Vector3(0, Mathf.Lerp(headMinY, headC.y, 0.3f), headC.z - H * 0.08f);
            Vector3 neckBase = new Vector3(0, H * 0.5f, frontZ + H * 0.04f);
            Vector3 bodyP = new Vector3(0, H * 0.37f, (frontZ + backZ) * 0.5f);

            // --- tail: everything well behind the back legs, sliced into six joints.
            float tailStartZ = backZ - H * 0.06f, tailEndZ = tailStartZ;
            for (int i = 0; i < count; i++) if (pv[i].y > H * 0.02f && pv[i].z < tailEndZ) tailEndZ = pv[i].z;
            var tailJ = new Vector3[TailCount + 1];
            for (int j = 0; j <= TailCount; j++)
            {
                float z0 = Mathf.Lerp(tailStartZ, tailEndZ, j / (float)TailCount);
                Vector3 acc = Vector3.zero; int an = 0;
                float band = Mathf.Abs(tailStartZ - tailEndZ) / TailCount * 0.6f + 0.005f;
                for (int i = 0; i < count; i++) if (Mathf.Abs(pv[i].z - z0) < band && pv[i].y < H * 0.55f) { acc += pv[i]; an++; }
                tailJ[j] = an > 0 ? acc / an : new Vector3(0, hipY * (1f - j / (float)TailCount * 0.6f), z0);
            }
            tailJ[0] = new Vector3(0, Mathf.Max(tailJ[0].y, hipY * 0.95f), tailStartZ);

            // --- wings: high, far-out vertices on each side.
            var wingC = new Vector3[2];
            var wingN = new int[2];
            var isWing = new int[count];
            for (int i = 0; i < count; i++)
            {
                var p = pv[i];
                if (p.y > H * 0.42f && Mathf.Abs(p.x) > halfW * 1.35f && p.z > backZ - H * 0.15f && p.z < headC.z)
                {
                    int sd = p.x >= 0 ? 0 : 1;
                    isWing[i] = sd + 1;
                    wingC[sd] += p; wingN[sd]++;
                }
            }
            var wingRoot = new Vector3[2];
            for (int sd = 0; sd < 2; sd++)
            {
                float side = sd == 0 ? 1f : -1f;
                wingRoot[sd] = new Vector3(halfW * 0.8f * side, H * 0.5f, Mathf.Lerp(frontZ, backZ, 0.35f));
                wingC[sd] = wingN[sd] > 0 ? wingC[sd] / wingN[sd] : wingRoot[sd] + new Vector3(0.1f * side, 0.05f, -0.05f);
            }

            var bones = new Vector3[BoneCount];
            bones[Body] = bodyP; bones[Neck] = neckBase; bones[Head] = headPivot;
            for (int q = 0; q < 4; q++) bones[Leg0 + q] = hips[q];
            for (int j = 0; j < TailCount; j++) bones[Tail0 + j] = tailJ[j];
            bones[WingL] = wingRoot[0]; bones[WingR] = wingRoot[1];

            // --- weights: distance to each bone's segment, normalised by the bone's thickness.
            var segA = new Vector3[BoneCount]; var segB = new Vector3[BoneCount]; var rad = new float[BoneCount];
            segA[Body] = new Vector3(0, H * 0.37f, backZ); segB[Body] = new Vector3(0, H * 0.4f, frontZ); rad[Body] = H * 0.17f;
            segA[Neck] = neckBase; segB[Neck] = headPivot; rad[Neck] = H * 0.1f;
            segA[Head] = headPivot; segB[Head] = headC + new Vector3(0, 0, H * 0.08f); rad[Head] = H * 0.17f;
            for (int q = 0; q < 4; q++) { segA[Leg0 + q] = hips[q]; segB[Leg0 + q] = feet[q]; rad[Leg0 + q] = H * 0.075f; }
            for (int j = 0; j < TailCount; j++) { segA[Tail0 + j] = tailJ[j]; segB[Tail0 + j] = tailJ[j + 1]; rad[Tail0 + j] = H * Mathf.Lerp(0.09f, 0.03f, j / (float)TailCount); }
            for (int sd = 0; sd < 2; sd++) { segA[WingL + sd] = wingRoot[sd]; segB[WingL + sd] = wingC[sd]; rad[WingL + sd] = H * 0.2f; }

            var w = new float[count, BoneCount];
            for (int i = 0; i < count; i++)
            {
                var p = pv[i];
                float best = float.MaxValue;
                var nd = new float[BoneCount];
                for (int k = 0; k < BoneCount; k++)
                {
                    if ((k == WingL || k == WingR) && isWing[i] != k - WingL + 1) { nd[k] = float.MaxValue; continue; }
                    nd[k] = SegDist(p, segA[k], segB[k]) / rad[k];
                    best = Mathf.Min(best, nd[k]);
                }
                if (isWing[i] > 0)
                {
                    int wb = WingL + isWing[i] - 1;
                    float nearRoot = Mathf.Clamp01((p - wingRoot[isWing[i] - 1]).magnitude / (H * 0.08f));
                    w[i, wb] = nearRoot;
                    w[i, Body] = 1f - nearRoot;
                    continue;
                }
                for (int k = 0; k < BoneCount; k++)
                    if (nd[k] < float.MaxValue) w[i, k] = Mathf.Exp(-(nd[k] - best) * 5f);
                // Below the belly, the legs own their vertices.
                if (p.y < hipY * 0.75f)
                    for (int q = 0; q < 4; q++) w[i, Leg0 + q] *= 2.5f;
            }
            SmoothWeights(w, pv, src.triangles, count, 3);

            var weights = new BoneWeight[count];
            var tmp = new float[BoneCount];
            for (int i = 0; i < count; i++)
            {
                for (int k = 0; k < BoneCount; k++) tmp[k] = w[i, k];
                weights[i] = TopFour(tmp);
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
            mesh.triangles = src.triangles;
            mesh.boneWeights = weights;
            mesh.RecalculateBounds();
            Debug.Log($"[DragonModelImport] Fitted {label}: {count} verts, yaw {yaw}, scale {s:0.000}, hips y {hipY:0.00}, head {headC}, tail end z {tailEndZ:0.00}, wing verts {wingN[0]}/{wingN[1]}");
            return new Fitted { Mesh = mesh, Texture = tex, Bones = bones, HipHeight = hipY, Source = label };
        }

        internal static float SegDist(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-8f));
            return (a + ab * t - p).magnitude;
        }

        /// <summary>Averages weights over welded vertex neighbours so seams and creases bend smoothly.</summary>
        internal static void SmoothWeights(float[,] w, Vector3[] pv, int[] tris, int count, int iterations)
        {
            // Weld by position (generators split vertices along UV seams).
            var key = new Dictionary<Vector3Int, int>();
            var weld = new int[count];
            for (int i = 0; i < count; i++)
            {
                var k = new Vector3Int(Mathf.RoundToInt(pv[i].x * 2000f), Mathf.RoundToInt(pv[i].y * 2000f), Mathf.RoundToInt(pv[i].z * 2000f));
                if (!key.TryGetValue(k, out int id)) { id = key.Count; key[k] = id; }
                weld[i] = id;
            }
            int u = key.Count, bc = w.GetLength(1);
            var nbr = new List<int>[u];
            for (int i = 0; i < u; i++) nbr[i] = new List<int>(6);
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = weld[tris[t]], b = weld[tris[t + 1]], c = weld[tris[t + 2]];
                if (a != b) { nbr[a].Add(b); nbr[b].Add(a); }
                if (b != c) { nbr[b].Add(c); nbr[c].Add(b); }
                if (a != c) { nbr[a].Add(c); nbr[c].Add(a); }
            }
            var acc = new float[u, bc];
            var cnt = new int[u];
            for (int i = 0; i < count; i++) { cnt[weld[i]]++; for (int k = 0; k < bc; k++) acc[weld[i], k] += w[i, k]; }
            var cur = new float[u, bc];
            for (int i = 0; i < u; i++) for (int k = 0; k < bc; k++) cur[i, k] = acc[i, k] / Mathf.Max(1, cnt[i]);
            var next = new float[u, bc];
            for (int it = 0; it < iterations; it++)
            {
                for (int i = 0; i < u; i++)
                {
                    int m = nbr[i].Count;
                    for (int k = 0; k < bc; k++)
                    {
                        float s = 0f;
                        foreach (int j in nbr[i]) s += cur[j, k];
                        next[i, k] = m > 0 ? cur[i, k] * 0.5f + s / m * 0.5f : cur[i, k];
                    }
                }
                var swap = cur; cur = next; next = swap;
            }
            for (int i = 0; i < count; i++) for (int k = 0; k < bc; k++) w[i, k] = cur[weld[i], k];
        }

        internal static BoneWeight TopFour(float[] w)
        {
            var idx = new List<int>();
            for (int i = 0; i < w.Length; i++) if (w[i] > 1e-4f) idx.Add(i);
            idx.Sort((a, b) => w[b].CompareTo(w[a]));
            float s = 0f;
            for (int i = 0; i < Mathf.Min(4, idx.Count); i++) s += w[idx[i]];
            if (s <= 0f) return new BoneWeight { boneIndex0 = Body, weight0 = 1f };
            var bw = new BoneWeight();
            if (idx.Count > 0) { bw.boneIndex0 = idx[0]; bw.weight0 = w[idx[0]] / s; }
            if (idx.Count > 1) { bw.boneIndex1 = idx[1]; bw.weight1 = w[idx[1]] / s; }
            if (idx.Count > 2) { bw.boneIndex2 = idx[2]; bw.weight2 = w[idx[2]] / s; }
            if (idx.Count > 3) { bw.boneIndex3 = idx[3]; bw.weight3 = w[idx[3]] / s; }
            return bw;
        }

        // ------------------------------------------------------------------ rig

        static Transform Node(string name, Transform parent, Vector3 modelPos, Transform model)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.position = model.TransformPoint(modelPos);
            return t;
        }

        static DragonRig Build(Fitted fit, ElementId element, string name, float scale, bool statue)
        {
            var root = new GameObject(name);
            var rig = root.AddComponent<DragonRig>();
            rig.Element = element;
            rig.IsStatue = statue;
            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            model.localScale = Vector3.one * scale;
            rig.Model = model;

            var B = fit.Bones;
            var body = Node("Body", model, B[Body], model);
            var neck = Node("Neck", body, B[Neck], model);
            var head = Node("Head", neck, B[Head], model);
            rig.Body = body; rig.Neck = neck; rig.Head = head;
            rig.Legs = new Transform[4];
            for (int q = 0; q < 4; q++) rig.Legs[q] = Node("Leg" + q, body, B[Leg0 + q], model);
            rig.Tail = new Transform[TailCount];
            Transform parent = body;
            for (int j = 0; j < TailCount; j++) { rig.Tail[j] = Node("Tail" + j, parent, B[Tail0 + j], model); parent = rig.Tail[j]; }
            rig.TailTip = rig.Tail[TailCount - 1];
            rig.Wings = new Transform[2];
            rig.Wings[0] = Node("WingL", body, B[WingL], model);
            rig.Wings[1] = Node("WingR", body, B[WingR], model);
            rig.Eyes = new Transform[0];
            rig.LegLength = Mathf.Max(0.12f, fit.HipHeight - 0.03f);
            if (!statue) rig.BlobShadow = DragonFactory.CreateBlobShadow(root.transform, 0.32f * scale);
            rig.Initialise();

            // Bind AFTER Initialise so the wings' rest rotation is part of the bind pose (the model keeps its sculpted wing pose).
            var bones = new Transform[BoneCount];
            bones[Body] = body; bones[Neck] = neck; bones[Head] = head;
            for (int q = 0; q < 4; q++) bones[Leg0 + q] = rig.Legs[q];
            for (int j = 0; j < TailCount; j++) bones[Tail0 + j] = rig.Tail[j];
            bones[WingL] = rig.Wings[0]; bones[WingR] = rig.Wings[1];
            var skinGo = new GameObject("Skin");
            skinGo.transform.SetParent(model, false);
            var mesh = Object.Instantiate(fit.Mesh);
            var bind = new Matrix4x4[BoneCount];
            for (int k = 0; k < BoneCount; k++) bind[k] = bones[k].worldToLocalMatrix * skinGo.transform.localToWorldMatrix;
            mesh.bindposes = bind;
            var smr = skinGo.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.quality = SkinQuality.Bone4;
            var bb = mesh.bounds;
            bb.Expand(new Vector3(0.12f, 0.02f, 0.12f));
            smr.localBounds = bb;
            smr.sharedMaterial = MaterialLibrary.Toon("model_" + fit.Source + (statue ? "_statue" : ""), new MaterialLibrary.ToonOptions
            {
                Color = statue ? ColorUtil.Hex("#C9C2B4") : Color.white, Texture = statue ? null : fit.Texture, Outline = 0.55f, OutlineTint = 0.5f, Paint = statue ? 0.5f : 0f,
                RampSmooth = 0.3f, Shade = new Color(0.78f, 0.78f, 0.88f), Rim = new Color(1f, 0.97f, 0.9f, 0.3f), Spec = new Color(1, 1, 1, 0.08f)
            });
            if (statue) rig.enabled = false;
            return rig;
        }
    }

    /// <summary>Loads imported character models (and their base-colour texture) from Resources/Art/Characters.</summary>
    public static class CharacterModels
    {
        public static GameObject LoadPrefab(string name) => Resources.Load<GameObject>("Art/Characters/" + name + "/" + name);

        public static Texture2D LoadBaseColor(string name)
        {
            Texture2D best = null;
            int bestScore = int.MinValue;
            foreach (var t in Resources.LoadAll<Texture2D>("Art/Characters/" + name))
            {
                string n = t.name.ToLowerInvariant();
                if (n.Contains("normal") || n.Contains("rough") || n.Contains("metal") || n.Contains("_ao") || n.Contains("height")) continue;
                int score = t.width * t.height / 1024 + (n.Contains("base") || n.Contains("albedo") || n.Contains("diffuse") || n.Contains("color") ? 100000 : 0);
                if (score > bestScore) { bestScore = score; best = t; }
            }
            return best;
        }

        /// <summary>All meshes of the prefab merged into one, in the prefab's root space.</summary>
        public static Mesh CombinedMesh(GameObject prefab)
        {
            var parts = new List<CombineInstance>();
            var rootInv = prefab.transform.worldToLocalMatrix;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && mf.sharedMesh.isReadable)
                    for (int s = 0; s < mf.sharedMesh.subMeshCount; s++)
                        parts.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = s, transform = rootInv * mf.transform.localToWorldMatrix });
            foreach (var sk in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (sk.sharedMesh != null && sk.sharedMesh.isReadable)
                    for (int s = 0; s < sk.sharedMesh.subMeshCount; s++)
                        parts.Add(new CombineInstance { mesh = sk.sharedMesh, subMeshIndex = s, transform = rootInv * sk.transform.localToWorldMatrix });
            if (parts.Count == 0) return null;
            var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.CombineMeshes(parts.ToArray(), true, true);
            return m;
        }
    }
}
