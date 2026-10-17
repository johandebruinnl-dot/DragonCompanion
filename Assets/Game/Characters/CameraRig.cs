using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DragonCompanion
{
    /// <summary>
    /// Controlled angled 3/4 camera (about 42° down, north-up; the brief asks for 35–45°) that follows the player — the readable
    /// "isometric-like" framing from the design doc, rendered in real 3D with a narrow field of view.
    /// No free orbit: only zoom, plus scripted framing for menus and cut-ins.
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        public Camera Camera { get; private set; }
        public Transform Target;
        public float Pitch = 42f;
        public float Yaw = 0f;
        public float Distance = 14f;
        public float MinDistance = 9f, MaxDistance = 30f;
        public float FieldOfView = 30f;

        Vector3 _focus;
        Vector3 _velocity;
        Vector3? _overrideFocus;
        float? _overrideDistance;
        float? _overridePitch;
        float? _overrideYaw;
        float _shake;
        float _orbitSpeed;

        public static CameraRig Create(bool mobile)
        {
            var go = new GameObject("CameraRig");
            var rig = go.AddComponent<CameraRig>();
            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(go.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = rig.FieldOfView;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 900f;
            cam.clearFlags = CameraClearFlags.Skybox;
            camGo.AddComponent<AudioListener>();
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = mobile ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.renderShadows = true;
            rig.Camera = cam;
            go.AddComponent<OcclusionReveal>();
            return rig;
        }

        public void SnapTo(Vector3 focus)
        {
            _focus = focus;
            _velocity = Vector3.zero;
            Apply(0f);
        }

        /// <summary>Frames a specific point (dialogue close-ups, starter selection, title orbit).</summary>
        public void SetOverride(Vector3? focus, float? distance = null, float? pitch = null, float? yaw = null, float orbitSpeed = 0f)
        {
            _overrideFocus = focus;
            _overrideDistance = distance;
            _overridePitch = pitch;
            _overrideYaw = yaw;
            _orbitSpeed = orbitSpeed;
        }

        public void ClearOverride() => SetOverride(null);

        public void Shake(float amount) => _shake = Mathf.Max(_shake, amount);

        public void Zoom(float scrollDelta)
        {
            if (Mathf.Abs(scrollDelta) < 0.01f) return;
            Distance = Mathf.Clamp(Distance - Mathf.Sign(scrollDelta) * 1.5f, MinDistance, MaxDistance);
        }

        void LateUpdate() => Apply(Time.unscaledDeltaTime);

        void Apply(float dt)
        {
            Vector3 desired = _overrideFocus ?? (Target ? Target.position + Vector3.up * 0.9f : _focus);
            if (dt <= 0f) _focus = desired;
            else _focus = Vector3.SmoothDamp(_focus, desired, ref _velocity, _overrideFocus.HasValue ? 0.35f : 0.12f, Mathf.Infinity, dt);
            if (_orbitSpeed != 0f && _overrideYaw.HasValue) _overrideYaw = _overrideYaw.Value + _orbitSpeed * dt;
            float dist = _overrideDistance ?? Distance;
            float pitch = _overridePitch ?? Pitch;
            float yaw = _overrideYaw ?? Yaw;
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
            Vector3 pos = _focus - rot * Vector3.forward * dist;
            if (_shake > 0f)
            {
                pos += Random.insideUnitSphere * _shake * 0.15f;
                _shake = Mathf.MoveTowards(_shake, 0f, dt * 3f);
            }
            Camera.transform.SetPositionAndRotation(pos, rot);
            var dof = EnvironmentBuilder.Dof;
            if (dof != null)
            {
                // Only blur what lies well behind the framed subject (far isles, cloud sea), at any zoom.
                dof.gaussianStart.value = dist + 26f;
                dof.gaussianEnd.value = dist + 140f;
            }
        }

        /// <summary>Movement basis for screen-relative input (flattened camera axes).</summary>
        public Vector3 WorldFromScreen(Vector2 move)
        {
            Vector3 fwd = Camera.transform.forward; fwd.y = 0; fwd.Normalize();
            Vector3 right = Camera.transform.right; right.y = 0; right.Normalize();
            return fwd * move.y + right * move.x;
        }
    }
}
