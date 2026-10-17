using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Marks a character that scenery must never hide. Toon materials flagged as occluders (trees, bushes,
    /// buildings, the fountain) dither out inside a cylinder from the camera to this point.
    /// </summary>
    public class RevealTarget : MonoBehaviour
    {
        public static readonly List<RevealTarget> All = new List<RevealTarget>();

        public float Height = 0.9f;   // aim point above the pivot (chest height)
        public float Radius = 1.2f;   // radius of the see-through cylinder, metres
        public int Priority = 2;      // 0 = player, 1 = companion dragon, 2 = everyone else

        public Vector3 AimPoint => transform.position + Vector3.up * Height;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public static RevealTarget Add(GameObject go, float height, float radius, int priority)
        {
            var t = go.GetComponent<RevealTarget>();
            if (t == null) t = go.AddComponent<RevealTarget>();
            t.Height = height;
            t.Radius = radius;
            t.Priority = priority;
            return t;
        }
    }

    /// <summary>
    /// Each frame, sends up to eight on-screen characters (player and dragon first, then the nearest others) to
    /// the Toon shader as _DC_Reveal / _DC_RevealCount. Presentation only: no gameplay state lives here.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class OcclusionReveal : MonoBehaviour
    {
        public const int Max = 8;
        static readonly int RevealId = Shader.PropertyToID("_DC_Reveal");
        static readonly int CountId = Shader.PropertyToID("_DC_RevealCount");

        readonly Vector4[] _data = new Vector4[Max];
        readonly List<(RevealTarget t, float score)> _candidates = new List<(RevealTarget, float)>();
        Camera _cam;

        /// <summary>Number of characters currently being kept visible (for tests).</summary>
        public static int ActiveCount { get; private set; }

        void LateUpdate()
        {
            if (_cam == null) _cam = GetComponentInChildren<Camera>();
            int n = 0;
            var session = GameSession.Instance;
            if (_cam != null && session != null && session.Running)
            {
                _candidates.Clear();
                Vector3 camPos = _cam.transform.position;
                foreach (var t in RevealTarget.All)
                {
                    if (t == null || !t.isActiveAndEnabled) continue;
                    Vector3 p = t.AimPoint;
                    Vector3 vp = _cam.WorldToViewportPoint(p);
                    if (vp.z <= 0f || vp.x < -0.1f || vp.x > 1.1f || vp.y < -0.1f || vp.y > 1.1f) continue;
                    float score = t.Priority * 1000f + (p - camPos).sqrMagnitude * 0.01f;
                    _candidates.Add((t, score));
                }
                _candidates.Sort((a, b) => a.score.CompareTo(b.score));
                for (int i = 0; i < _candidates.Count && n < Max; i++, n++)
                {
                    var t = _candidates[i].t;
                    Vector3 p = t.AimPoint;
                    _data[n] = new Vector4(p.x, p.y, p.z, t.Radius);
                }
            }
            for (int i = n; i < Max; i++) _data[i] = Vector4.zero;
            Shader.SetGlobalVectorArray(RevealId, _data);
            Shader.SetGlobalFloat(CountId, n);
            ActiveCount = n;
        }
    }
}
