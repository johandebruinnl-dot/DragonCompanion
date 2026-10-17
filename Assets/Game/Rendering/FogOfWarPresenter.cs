using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Shows the fog of war: uploads the explored-cell grid as a soft mask the Toon shader turns into a thick
    /// tinted veil over unexplored ground (_DC_FowMask / _DC_FowRect / _DC_FowColor), keeps a UI copy for the
    /// map and minimap, and drifts soft cloud banks over unexplored land that thin out as you explore.
    /// Presentation only: the grid lives in FogOfWarService.
    /// </summary>
    public class FogOfWarPresenter : MonoBehaviour
    {
        public Texture2D Mask { get; private set; }      // R8, 1 = explored
        public Texture2D MapOverlay { get; private set; } // RGBA, cloud colour with alpha = unexplored
        public FogGrid Grid { get; private set; }

        FogOfWarService _fog;
        IsleBuildResult _isle;
        Color _veil;
        int _version = -1;
        readonly List<Cloud> _clouds = new List<Cloud>();
        Transform _cloudRoot;
        Material _cloudMat;
        float _cloudTimer;

        class Cloud { public Transform T; public Material M; public float Alpha; public float Target; public Vector3 Drift; public float Size; }

        public void Show(FogOfWarService fog, IsleBuildResult isle, Color veil)
        {
            _fog = fog;
            _isle = isle;
            _veil = veil;
            _version = -1;
            Grid = fog != null && isle != null ? fog.Get(isle.Def.id) : null;
            ClearClouds();
            if (Grid == null)
            {
                Shader.SetGlobalVector("_DC_FowColor", Vector4.zero);
                return;
            }
            if (Mask == null || Mask.width != Grid.W || Mask.height != Grid.H)
            {
                if (Mask != null) Destroy(Mask);
                if (MapOverlay != null) Destroy(MapOverlay);
                Mask = new Texture2D(Grid.W, Grid.H, TextureFormat.R8, false) { name = "FogMask", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                MapOverlay = new Texture2D(Grid.W, Grid.H, TextureFormat.RGBA32, false) { name = "FogMapOverlay", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            }
            Upload();
            Shader.SetGlobalTexture("_DC_FowMask", Mask);
            Shader.SetGlobalVector("_DC_FowRect", new Vector4(Grid.MinX, Grid.MinZ, 1f / (Grid.W * Grid.Cell), 1f / (Grid.H * Grid.Cell)));
            Shader.SetGlobalVector("_DC_FowColor", new Vector4(veil.linear.r, veil.linear.g, veil.linear.b, 0.92f));
            SpawnClouds();
        }

        void Upload()
        {
            if (Grid == null) return;
            var px = new byte[Grid.W * Grid.H];
            var map = new Color32[Grid.W * Grid.H];
            Color32 cloud = new Color(0.92f, 0.94f, 0.98f, 1f);
            for (int i = 0; i < px.Length; i++)
            {
                bool seen = Grid.Revealed[i];
                px[i] = (byte)(seen ? 255 : 0);
                map[i] = new Color32(cloud.r, cloud.g, cloud.b, (byte)(seen ? 0 : (Grid.Land[i] ? 235 : 150)));
            }
            Mask.SetPixelData(px, 0);
            Mask.Apply(false);
            MapOverlay.SetPixels32(map);
            MapOverlay.Apply(false);
            _version = Grid.Version;
        }

        void Update()
        {
            if (Grid == null) return;
            if (Grid.Version != _version) Upload();
            _cloudTimer -= Time.deltaTime;
            bool check = _cloudTimer <= 0f;
            if (check) _cloudTimer = 0.3f;
            var cam = Camera.main;
            foreach (var c in _clouds)
            {
                if (c.T == null) continue;
                if (check) c.Target = _fog.IsRevealed(Grid.Zone, c.T.position.x, c.T.position.z) ? 0f : 0.55f;
                c.Alpha = Mathf.MoveTowards(c.Alpha, c.Target, Time.deltaTime * 0.5f);
                c.T.position += c.Drift * Time.deltaTime;
                if (cam != null) c.T.rotation = Quaternion.LookRotation(c.T.position - cam.transform.position);
                c.M.SetColor("_TintColor", new Color(1f, 1f, 1f, c.Alpha));
                c.M.SetColor("_BaseColor", new Color(1f, 1f, 1f, c.Alpha));
                c.T.gameObject.SetActive(c.Alpha > 0.01f);
            }
        }

        void SpawnClouds()
        {
            _cloudRoot = new GameObject("FogClouds").transform;
            if (_isle != null) _cloudRoot.SetParent(_isle.Root.transform, true);
            var rng = new Rng(_isle.Def.seed * 3 + 1);
            int n = Application.isMobilePlatform ? 26 : 60;
            var shape = _isle.Shape;
            var bounds = shape.LocalBounds();
            var baseMat = MaterialLibrary.Particle("fog_cloud", TextureFactory.SoftCircle(), Color.white, false, 1f);
            for (int i = 0, tries = 0; i < n && tries < n * 6; tries++)
            {
                Vector2 p = new Vector2(rng.Range(bounds.x, bounds.z), rng.Range(bounds.y, bounds.w));
                if (!shape.InsideLand(p, 3f)) continue;
                Vector3 w = shape.OnGroundLocal(p.x, p.y);
                if (_fog.IsRevealed(Grid.Zone, w.x, w.z)) continue;
                var q = new GameObject("FogCloud");
                q.AddComponent<MeshFilter>().sharedMesh = CloudMesh();
                q.AddComponent<MeshRenderer>();
                q.layer = 15;
                q.transform.SetParent(_cloudRoot, true);
                float size = rng.Range(9f, 17f);
                q.transform.position = w + Vector3.up * rng.Range(2.5f, 5f);
                q.transform.localScale = new Vector3(size * 1.6f, size, 1f);
                var mr = q.GetComponent<MeshRenderer>();
                var m = new Material(baseMat);
                mr.sharedMaterial = m;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                _clouds.Add(new Cloud { T = q.transform, M = m, Alpha = 0.55f, Target = 0.55f, Drift = new Vector3(rng.Range(-0.2f, 0.2f), 0, rng.Range(-0.2f, 0.2f)), Size = size });
                i++;
            }
        }

        static Mesh _cloudMesh;

        static Mesh CloudMesh()
        {
            if (_cloudMesh != null) return _cloudMesh;
            var mb = new MeshBuilder();
            mb.Quad(new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0), Color.white, true);
            _cloudMesh = mb.ToMesh("FogCloudQuad");
            return _cloudMesh;
        }

        void ClearClouds()
        {
            foreach (var c in _clouds) if (c.M != null) Destroy(c.M);
            _clouds.Clear();
            if (_cloudRoot != null) Destroy(_cloudRoot.gameObject);
            _cloudRoot = null;
        }

        /// <summary>Normalised map UV (0..1) of a world point inside the fog grid.</summary>
        public Vector2 ToUv(Vector3 world) => Grid == null ? Vector2.zero : new Vector2((world.x - Grid.MinX) / (Grid.W * Grid.Cell), (world.z - Grid.MinZ) / (Grid.H * Grid.Cell));
    }
}
