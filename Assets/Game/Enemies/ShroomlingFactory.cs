using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Procedural "Grumpy Shroomling" [PROPOSED creature]: a cranky toadstool about 0.95 units tall. Grumpy
    /// face while hostile; when calmed it swaps to a happy face (child-friendly defeat presentation).
    /// </summary>
    public static class ShroomlingFactory
    {
        public static EnemyRig Create(string name)
        {
            var root = new GameObject(name);
            var rig = root.AddComponent<EnemyRig>();
            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            rig.Model = model;
            var mat = MaterialLibrary.Toon("shroom_body", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 1.1f, Rim = new Color(1, 0.95f, 0.9f, 0.4f), Spec = new Color(1, 1, 1, 0.2f) });
            var shine = MaterialLibrary.Emissive("eye_shine", Color.white, Color.white * 1.4f);

            Color stem = ColorUtil.Hex("#F6E7C8"), stemShade = ColorUtil.Hex("#E2CDA6");
            Color cap = ColorUtil.Hex("#E2483D"), capDark = ColorUtil.Hex("#B8322B");
            Color dark = ColorUtil.Hex("#3A2420");

            // Body (stem) — squat barrel with the face on the front.
            var body = Node("Body", model, new Vector3(0, 0.12f, 0));
            rig.Body = body;
            var bb = new MeshBuilder();
            bb.Lathe(new List<Vector2> { new Vector2(0.2f, -0.04f), new Vector2(0.27f, 0.08f), new Vector2(0.29f, 0.25f), new Vector2(0.25f, 0.42f), new Vector2(0.18f, 0.5f) }, 16,
                (t, u) => Color.Lerp(stemShade, stem, t));
            bb.Disc(new Vector3(0, -0.04f, 0), 0.2f, 16, stemShade, false);
            // Cheeks.
            Color blush = ColorUtil.Hex("#FF9C9C");
            bb.Ellipsoid(new Vector3(0.17f, 0.18f, 0.2f), new Vector3(0.05f, 0.03f, 0.02f), 5, 6, _ => blush);
            bb.Ellipsoid(new Vector3(-0.17f, 0.18f, 0.2f), new Vector3(0.05f, 0.03f, 0.02f), 5, 6, _ => blush);
            // Tiny arms.
            for (int s = -1; s <= 1; s += 2)
                bb.Ellipsoid(new Vector3(0.28f * s, 0.18f, 0.02f), new Vector3(0.06f, 0.09f, 0.06f), 6, 8, _ => stem);
            Attach(body, "Stem", bb, mat);

            // Eyes.
            rig.Eyes = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1f : -1f;
                var eye = Node(i == 0 ? "EyeL" : "EyeR", body, new Vector3(0.095f * side, 0.27f, 0.235f));
                var eb = new MeshBuilder();
                eb.Ellipsoid(Vector3.zero, new Vector3(0.055f, 0.065f, 0.025f), 8, 10, _ => Color.white);
                eb.Ellipsoid(new Vector3(-0.008f * side, -0.008f, 0.018f), new Vector3(0.03f, 0.038f, 0.012f), 8, 10, _ => dark);
                Attach(eye, "Eye", eb, mat, false);
                var sb = new MeshBuilder();
                sb.Sphere(new Vector3(0.008f, 0.014f, 0.03f), 0.011f, Color.white, 4, 6);
                Attach(eye, "Shine", sb, shine, false);
                rig.Eyes[i] = eye;
            }
            // Grumpy brows (rotate to happy when calmed).
            rig.Brows = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1f : -1f;
                var brow = Node(i == 0 ? "BrowL" : "BrowR", body, new Vector3(0.095f * side, 0.355f, 0.235f));
                brow.localRotation = Quaternion.Euler(0, 0, -22f * side);
                var br = new MeshBuilder();
                br.Tube(new List<Vector3> { new Vector3(-0.05f, 0, 0), new Vector3(0.05f, 0, 0) }, new List<float> { 0.016f, 0.016f }, 5, (t, a) => dark);
                Attach(brow, "Brow", br, mat, false);
                rig.Brows[i] = brow;
            }
            // Mouths: frown (hostile) and smile (calmed).
            var frown = new MeshBuilder();
            var smile = new MeshBuilder();
            var fp = new List<Vector3>(); var sp = new List<Vector3>(); var mr = new List<float>();
            for (int i = 0; i <= 6; i++)
            {
                float x = Mathf.Lerp(-0.055f, 0.055f, i / 6f);
                float k = Mathf.Pow(Mathf.Abs(x) / 0.055f, 2f);
                fp.Add(new Vector3(x, 0.17f - k * 0.025f, 0.272f - Mathf.Abs(x) * 0.3f));
                sp.Add(new Vector3(x, 0.15f + k * 0.03f, 0.272f - Mathf.Abs(x) * 0.3f));
                mr.Add(0.011f);
            }
            frown.Tube(fp, mr, 5, (t, a) => dark);
            smile.Tube(sp, mr, 5, (t, a) => dark);
            rig.Frown = Attach(body, "Frown", frown, mat, false);
            rig.Smile = Attach(body, "Smile", smile, mat, false);
            rig.Smile.SetActive(false);

            // Cap (separate node so it can inflate before a spore puff).
            var capNode = Node("Cap", body, new Vector3(0, 0.44f, 0));
            rig.Cap = capNode;
            var cb = new MeshBuilder();
            cb.Lathe(new List<Vector2>
            {
                new Vector2(0.12f, -0.02f), new Vector2(0.42f, -0.02f), new Vector2(0.5f, 0.04f), new Vector2(0.48f, 0.15f),
                new Vector2(0.38f, 0.3f), new Vector2(0.22f, 0.4f), new Vector2(0.01f, 0.43f)
            }, 22, (t, u) => t < 0.2f ? stemShade : Color.Lerp(capDark, cap, Mathf.Clamp01(t * 1.4f)));
            cb.Disc(new Vector3(0, -0.02f, 0), 0.42f, 22, ColorUtil.Hex("#EAD3AE"), false);
            // White spots.
            var rng = new Rng(4);
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f + rng.Range(-0.2f, 0.2f);
                float r = i % 3 == 0 ? 0.285f : 0.445f;
                float y = i % 3 == 0 ? 0.36f : 0.22f;
                Vector3 p = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                Vector3 n = new Vector3(p.x, 0.35f, p.z).normalized;
                cb.Matrix = Matrix4x4.TRS(p, Quaternion.FromToRotation(Vector3.up, n), Vector3.one);
                cb.Ellipsoid(Vector3.zero, new Vector3(0.08f, 0.025f, 0.08f) * rng.Range(0.8f, 1.25f), 4, 8, _ => Color.white);
                cb.ResetMatrix();
            }
            cb.Sphere(new Vector3(0, 0.44f, 0), 0.05f, Color.white, 5, 6);
            Attach(capNode, "CapMesh", cb, mat);

            // Feet.
            rig.Feet = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1f : -1f;
                var foot = Node(i == 0 ? "FootL" : "FootR", model, new Vector3(0.12f * side, 0.06f, 0.02f));
                var fb = new MeshBuilder();
                fb.Ellipsoid(new Vector3(0, 0, 0.03f), new Vector3(0.08f, 0.06f, 0.11f), 6, 8, d => d.y < -0.3f ? ColorUtil.Hex("#8A5A32") : ColorUtil.Hex("#A8743F"));
                Attach(foot, "Foot", fb, mat);
                rig.Feet[i] = foot;
            }

            rig.BlobShadow = DragonFactory.CreateBlobShadow(root.transform, 0.42f);
            rig.Initialise();
            return rig;
        }

        static Transform Node(string name, Transform parent, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        static GameObject Attach(Transform node, string name, MeshBuilder mb, Material mat, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(node, false);
            go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh(name);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }

    /// <summary>Waddle / telegraph / hurt / calmed animation for the Shroomling (presentation only).</summary>
    public class EnemyRig : MonoBehaviour
    {
        public Transform Model, Body, Cap, BlobShadow;
        public Transform[] Eyes, Brows, Feet;
        public GameObject Frown, Smile;

        public Vector3 Velocity;
        public float Telegraph;     // 0..1 windup progress (cap inflates)
        public bool Calm;

        Vector3[] _feetRest;
        Quaternion[] _browRest;
        float _phase, _time, _hurtT = -1f, _blinkTimer = 2f, _blinkT = -1f, _alertT = -1f;
        Renderer[] _renderers;
        MaterialPropertyBlock _mpb;

        public void Initialise()
        {
            _feetRest = new Vector3[Feet.Length];
            for (int i = 0; i < Feet.Length; i++) _feetRest[i] = Feet[i].localPosition;
            _browRest = new Quaternion[Brows.Length];
            for (int i = 0; i < Brows.Length; i++) _browRest[i] = Brows[i].localRotation;
            // Flash every body renderer except the emissive eye highlights.
            var list = new List<Renderer>();
            foreach (var r in Model.GetComponentsInChildren<Renderer>())
                if (r.sharedMaterial != null && r.sharedMaterial.name != "eye_shine") list.Add(r);
            _renderers = list.ToArray();
            _mpb = new MaterialPropertyBlock();
            _time = Random.value * 5f;
        }

        public void PlayHurt() => _hurtT = 0f;
        public void PlayAlert() => _alertT = 0f;

        public void SetCalm(bool calm)
        {
            Calm = calm;
            Frown.SetActive(!calm);
            Smile.SetActive(calm);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            _time += dt;
            Vector3 v = Velocity; v.y = 0;
            float speed = v.magnitude;
            float walk = Mathf.Clamp01(speed / 0.4f);
            _phase += speed / 0.42f * dt;                 // one waddle cycle every 0.42 units travelled

            for (int i = 0; i < Feet.Length; i++)
            {
                float u = Mathf.Repeat(_phase + i * 0.5f, 1f);
                float footZ = u < 0.5f ? Mathf.Lerp(0.1f, -0.1f, u / 0.5f) : Mathf.Lerp(-0.1f, 0.1f, Mathf.SmoothStep(0, 1, (u - 0.5f) / 0.5f));
                float lift = u < 0.5f ? 0f : Mathf.Sin((u - 0.5f) / 0.5f * Mathf.PI) * 0.06f;
                Feet[i].localPosition = _feetRest[i] + new Vector3(0, lift, footZ) * walk;
            }
            float waddle = Mathf.Sin(_phase * Mathf.PI * 2f) * 9f * walk;
            float hop = Mathf.Abs(Mathf.Sin(_phase * Mathf.PI * 2f)) * 0.05f * walk;
            float breathe = Mathf.Sin(_time * 2.2f) * 0.02f;

            float inflate = Telegraph > 0f ? Mathf.SmoothStep(0, 1, Telegraph) : 0f;
            float pulse = Telegraph > 0f ? Mathf.Sin(_time * 30f) * 0.03f * inflate : 0f;
            Vector3 bodyScale = new Vector3(1f + inflate * 0.12f + pulse, 1f - inflate * 0.1f + breathe, 1f + inflate * 0.12f + pulse);
            float hurtK = 0f;
            if (_hurtT >= 0f)
            {
                _hurtT += dt;
                hurtK = Mathf.Clamp01(1f - _hurtT / 0.25f);
                bodyScale += new Vector3(0.12f, -0.15f, 0.12f) * hurtK;
                if (_hurtT > 0.25f) _hurtT = -1f;
            }
            float alertHop = 0f;
            if (_alertT >= 0f)
            {
                _alertT += dt;
                alertHop = Mathf.Sin(Mathf.Clamp01(_alertT / 0.35f) * Mathf.PI) * 0.18f;
                if (_alertT > 0.35f) _alertT = -1f;
            }
            Body.localScale = bodyScale;
            Body.localRotation = Quaternion.Euler(0, 0, waddle);
            Model.localPosition = new Vector3(0, hop + alertHop, 0);
            Cap.localScale = Vector3.one * (1f + inflate * 0.25f + pulse * 2f);
            Cap.localRotation = Quaternion.Euler(Mathf.Sin(_time * 1.7f) * 3f, 0, -waddle * 0.6f);

            for (int i = 0; i < Brows.Length; i++)
            {
                float side = i == 0 ? 1f : -1f;
                Brows[i].localRotation = Calm ? Quaternion.Euler(0, 0, 18f * side) : _browRest[i] * Quaternion.Euler(0, 0, -inflate * 12f * side);
                Brows[i].localPosition = new Vector3(Brows[i].localPosition.x, Calm ? 0.37f : 0.355f, Brows[i].localPosition.z);
            }

            _blinkTimer -= dt;
            if (_blinkTimer <= 0f) { _blinkT = 0f; _blinkTimer = Random.Range(2f, 4.5f); }
            float open = 1f;
            if (_blinkT >= 0f) { _blinkT += dt; open = Mathf.Abs(_blinkT - 0.06f) / 0.06f; if (_blinkT > 0.12f) { _blinkT = -1f; open = 1f; } }
            if (Calm) open = Mathf.Min(open, 0.35f);   // happy squint
            foreach (var e in Eyes) e.localScale = new Vector3(1, Mathf.Clamp(open, 0.1f, 1f), 1);

            // Hit flash.
            Color flash = Color.white * (hurtK * 0.8f) + new Color(1f, 0.85f, 0.4f) * (inflate * 0.25f);
            foreach (var r in _renderers)
            {
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor("_EmissionColor", flash);
                r.SetPropertyBlock(_mpb);
            }
            if (BlobShadow) BlobShadow.localScale = Vector3.one * 0.84f * (1f - (hop + alertHop) * 2f);
        }
    }
}
