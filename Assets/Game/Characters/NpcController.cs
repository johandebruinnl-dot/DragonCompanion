using UnityEngine;

namespace DragonCompanion
{
    public enum QuestMarker { None, Available, TurnIn }

    /// <summary>Friendly NPC: idles, turns to look at the player, waves, shows a floating quest marker.</summary>
    public class NpcController : MonoBehaviour
    {
        public NpcDef Def;
        public HumanoidRig Rig;
        public Interactable Interactable;
        public Transform Player;
        public QuestMarker Marker;

        Transform _markerRoot;
        GameObject _exclaim, _question;
        float _waveCooldown;
        Quaternion _homeRot;

        public static NpcController Create(NpcDef def, Outfit outfit, Vector3 pos, float yaw, HumanoidFactory.Look look = null)
        {
            HumanoidFactory.PendingLook = look;
            HumanoidRig rig;
            try { rig = HumanoidFactory.Create(def.displayName, outfit); }
            finally { HumanoidFactory.PendingLook = null; }
            var go = rig.gameObject;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.35f;
            col.height = 1.6f;
            col.center = new Vector3(0, 0.8f, 0);
            go.layer = IslandBuilder.ObstacleLayer;
            var npc = go.AddComponent<NpcController>();
            npc.Def = def;
            npc.Rig = rig;
            npc._homeRot = go.transform.rotation;
            npc.BuildMarkers();
            return npc;
        }

        void BuildMarkers()
        {
            _markerRoot = new GameObject("QuestMarker").transform;
            _markerRoot.SetParent(transform, false);
            _markerRoot.localPosition = new Vector3(0, 2.25f, 0);
            var mat = MaterialLibrary.Emissive("quest_marker", ColorUtil.Hex("#FFD84A"), ColorUtil.Hex("#FFB800") * 1.6f, 1.2f);
            var ex = new MeshBuilder();
            ex.Ellipsoid(new Vector3(0, 0.28f, 0), new Vector3(0.09f, 0.24f, 0.09f), 8, 10, _ => Color.white);
            ex.Sphere(new Vector3(0, -0.06f, 0), 0.09f, Color.white, 6, 8);
            _exclaim = PropFactory.Spawn("Exclaim", ex.ToMesh("Exclaim"), mat, Vector3.zero, Quaternion.identity, Vector3.one, _markerRoot, false);
            var q = new MeshBuilder();
            var pts = new System.Collections.Generic.List<Vector3>();
            var rad = new System.Collections.Generic.List<float>();
            for (int i = 0; i <= 12; i++)
            {
                float a = Mathf.Lerp(Mathf.PI * 0.95f, -Mathf.PI * 0.55f, i / 12f);
                pts.Add(new Vector3(Mathf.Cos(a) * 0.14f, 0.36f + Mathf.Sin(a) * 0.14f, 0));
                rad.Add(0.055f);
            }
            pts.Add(new Vector3(0, 0.12f, 0)); rad.Add(0.055f);
            q.Tube(pts, rad, 6, (t, a) => Color.white);
            q.Sphere(new Vector3(0, -0.06f, 0), 0.08f, Color.white, 6, 8);
            _question = PropFactory.Spawn("Question", q.ToMesh("Question"), mat, Vector3.zero, Quaternion.identity, Vector3.one, _markerRoot, false);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _exclaim.SetActive(Marker == QuestMarker.Available);
            _question.SetActive(Marker == QuestMarker.TurnIn);
            _markerRoot.localPosition = new Vector3(0, 2.25f + Mathf.Sin(Time.time * 3f) * 0.08f, 0);
            _markerRoot.Rotate(0, 90f * dt, 0, Space.Self);

            if (Player == null) return;
            Vector3 d = Player.position - transform.position; d.y = 0;
            float dist = d.magnitude;
            bool near = dist < 6f;
            Rig.LookPoint = near ? Player.position + Vector3.up * 1.45f : (Vector3?)null;
            Quaternion want = near && dist > 0.3f ? Quaternion.LookRotation(d / dist) : _homeRot;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, (near ? 160f : 60f) * dt);
            _waveCooldown -= dt;
            if (near && dist < 4.5f && _waveCooldown <= 0f && !Rig.Talking)
            {
                Rig.PlayWave();
                _waveCooldown = 25f;
            }
            Rig.Velocity = Vector3.zero;
        }
    }
}
