using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Anything the player can use with E / tap / click: NPCs, doors, the notice board, gatherables, the dragon.
    /// Every named building's door is an Interactable so no destination is decorative-only.
    /// </summary>
    public class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> All = new List<Interactable>();

        public string Id;
        public string Verb = "Use";
        public string DisplayName = "";
        public string Icon = "";
        public float Radius = 2.2f;
        public int Priority;
        public Vector3 PointOffset;
        public Func<bool> CanInteract;
        public Action OnInteract;

        public Vector3 Point => transform.position + transform.rotation * PointOffset;
        public string Prompt => string.IsNullOrEmpty(DisplayName) ? Verb : Verb + " " + DisplayName;
        public bool Available => isActiveAndEnabled && (CanInteract == null || CanInteract());

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public static Interactable Add(GameObject go, string id, string verb, string name, float radius, Action onInteract, Func<bool> canInteract = null, int priority = 0)
        {
            var i = go.AddComponent<Interactable>();
            i.Id = id; i.Verb = verb; i.DisplayName = name; i.Radius = radius; i.OnInteract = onInteract; i.CanInteract = canInteract; i.Priority = priority;
            return i;
        }

        /// <summary>Best interactable for a position: in range, available, highest priority then nearest.</summary>
        public static Interactable Best(Vector3 from, Vector3 forward)
        {
            Interactable best = null;
            float bestScore = float.MaxValue;
            foreach (var i in All)
            {
                if (i == null || !i.Available) continue;
                Vector3 d = i.Point - from; d.y = 0;
                float dist = d.magnitude;
                if (dist > i.Radius) continue;
                float facing = dist > 0.01f ? Vector3.Dot(forward, d / dist) : 1f;
                float score = dist - facing * 0.6f - i.Priority * 10f;
                if (score < bestScore) { bestScore = score; best = i; }
            }
            return best;
        }
    }

    /// <summary>Gatherable resource node (flower, herb, crystal). Respawns after a delay.</summary>
    public class GatherableNode : MonoBehaviour
    {
        public string ItemId;
        public int Amount = 1;
        public float RespawnSeconds = 40f;
        public Transform Visual;
        public ParticleSystem Sparkle;
        public Interactable Interactable;
        public bool Ready { get; private set; } = true;

        float _respawnAt;
        float _pop = 1f;

        public static GatherableNode Create(Transform parent, string itemId, Vector3 pos, float yaw)
        {
            var go = new GameObject("Gather_" + itemId);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var node = go.AddComponent<GatherableNode>();
            node.ItemId = itemId;
            var visual = new GameObject("Visual").transform;
            visual.SetParent(go.transform, false);
            node.Visual = visual;
            Color sparkle;
            switch (itemId)
            {
                case "sunpetal":
                {
                    var mesh = PropFactory.SunpetalFlower(out var glow);
                    PropFactory.Spawn("Flower", mesh, MaterialLibrary.VertexToon(0.8f, 1f), Vector3.zero, Quaternion.identity, Vector3.one * 1.3f, visual);
                    PropFactory.Spawn("Glow", glow, MaterialLibrary.Emissive("sunpetal_glow", ColorUtil.Hex("#FFE38A"), ColorUtil.Hex("#FFB627") * 1.8f), Vector3.zero, Quaternion.identity, Vector3.one * 1.3f, visual, false);
                    sparkle = new Color(1f, 0.85f, 0.35f);
                    break;
                }
                case "dewleaf":
                    PropFactory.Spawn("Herb", PropFactory.Dewleaf(), MaterialLibrary.VertexToon(0.8f, 1f), Vector3.zero, Quaternion.identity, Vector3.one * 1.4f, visual);
                    PropFactory.Spawn("Drops", PropFactory.DewDrops(), MaterialLibrary.Emissive("dew_glow", ColorUtil.Hex("#CFF6FF"), ColorUtil.Hex("#7FE0FF") * 1.2f), Vector3.zero, Quaternion.identity, Vector3.one * 1.4f, visual, false);
                    sparkle = new Color(0.55f, 0.95f, 1f);
                    break;
                default:
                    PropFactory.Spawn("Rock", PropFactory.Rock(9, ColorUtil.Hex("#9E9585"), true), MaterialLibrary.Toon("rock", default), new Vector3(0, -0.1f, 0), Quaternion.identity, Vector3.one * 0.9f, visual);
                    PropFactory.Spawn("Crystals", PropFactory.CrystalCluster(1, ColorUtil.Hex("#3FBF6A"), ColorUtil.Hex("#C8FFD6")),
                        MaterialLibrary.Toon("shard_crystal", new MaterialLibrary.ToonOptions { Color = Color.white, Emission = ColorUtil.Hex("#2FA866") * 0.7f, Outline = 0.7f, Rim = new Color(0.8f, 1f, 0.8f, 0.6f) }),
                        new Vector3(0.1f, 0.3f, 0), Quaternion.identity, Vector3.one, visual);
                    sparkle = new Color(0.5f, 1f, 0.6f);
                    break;
            }
            node.Sparkle = VfxFactory.GatherSparkle(go.transform, sparkle);
            var def = GameData.Item(itemId);
            node.Interactable = Interactable.Add(go, "gather_" + itemId, "Gather", def != null ? def.displayName : itemId, 1.9f, null, () => node.Ready, 1);
            return node;
        }

        public void Harvest()
        {
            Ready = false;
            _respawnAt = Time.time + RespawnSeconds;
            Visual.gameObject.SetActive(false);
            Sparkle.Stop();
        }

        void Update()
        {
            if (!Ready && Time.time >= _respawnAt)
            {
                Ready = true;
                Visual.gameObject.SetActive(true);
                Sparkle.Play();
                _pop = 0f;
            }
            if (_pop < 1f)
            {
                _pop = Mathf.Min(1f, _pop + Time.deltaTime * 2.5f);
                float s = 1f + Mathf.Sin(_pop * Mathf.PI) * 0.25f;
                Visual.localScale = Vector3.one * Mathf.Lerp(0.2f, 1f, _pop) * s;
            }
        }
    }
}
