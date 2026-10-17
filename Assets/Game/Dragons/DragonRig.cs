using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Procedural animation for the baby dragon (presentation only — never changes gameplay state).
    /// Walking is stride-locked: the gait phase advances by distance travelled, and each foot moves backwards
    /// linearly during stance at exactly ground speed, so the feet plant instead of sliding (quality gate #1).
    /// </summary>
    public class DragonRig : MonoBehaviour
    {
        public ElementId Element;
        public bool IsStatue;
        public Transform Model, Body, Neck, Head, Jaw, TailTip, BlobShadow;
        public Transform[] Eyes, Legs, Tail, Wings;
        public float LegLength = 0.2f;

        // ---- inputs (set by DragonFollower / presentation)
        public Vector3 Velocity;
        public bool Sleeping;
        public bool Exhausted;
        public Vector3? LookPoint;

        // ---- diagnostics (read by tests)
        public float GaitPhase { get; private set; }
        public float WalkBlend { get; private set; }
        public float DistanceTravelled { get; private set; }

        Vector3 _bodyRest, _modelRest;
        Quaternion _bodyRestRot, _neckRest, _headRest, _jawRest;
        float _jawOpen, _chatterT = -1f, _chatterDur;
        Quaternion[] _legRest, _tailRest, _wingRest;
        Vector3[] _legRestPos;
        float _blinkTimer = 2f, _blinkT = -1f;
        float _happyT = -1f, _attackT = -1f, _castT = -1f, _hurtT = -1f, _flapT = -1f;
        float _sleepBlend;
        float _prevYaw;
        float _yawRate;
        float _time;
        Vector3 _lookCurrent;
        float _idleLookTimer;
        Vector3 _idleLookOffset;

        public void Initialise()
        {
            _modelRest = Model.localPosition;
            _bodyRest = Body.localPosition;
            _bodyRestRot = Body.localRotation;
            _neckRest = Neck.localRotation;
            _headRest = Head.localRotation;
            if (Jaw) _jawRest = Jaw.localRotation;
            _legRest = new Quaternion[Legs.Length];
            _legRestPos = new Vector3[Legs.Length];
            for (int i = 0; i < Legs.Length; i++) { _legRest[i] = Legs[i].localRotation; _legRestPos[i] = Legs[i].localPosition; }
            _tailRest = new Quaternion[Tail.Length];
            for (int i = 0; i < Tail.Length; i++) _tailRest[i] = Tail[i].localRotation;
            _wingRest = new Quaternion[Wings.Length];
            for (int i = 0; i < Wings.Length; i++)
            {
                float side = i == 0 ? 1f : -1f;
                Wings[i].localRotation = Quaternion.Euler(0, 28f * side, 22f * side);
                _wingRest[i] = Wings[i].localRotation;
            }
            _prevYaw = transform.eulerAngles.y;
            _time = Random.value * 10f;
            if (IsStatue)
            {
                // A proud pose for fountain statues.
                for (int i = 0; i < Wings.Length; i++)
                {
                    float side = i == 0 ? 1f : -1f;
                    Wings[i].localRotation = Quaternion.Euler(-10f, 10f * side, 55f * side);
                }
                Neck.localRotation = Quaternion.Euler(-18f, 0, 0);
                enabled = false;
            }
        }

        public void PlayHappy() { _happyT = 0f; _flapT = 0f; Vocalize(0.7f); }

        /// <summary>Opens and closes the mouth in a little chatter (call when the dragon makes a sound).</summary>
        public void Vocalize(float seconds = 0.6f) { _chatterT = 0f; _chatterDur = seconds; }
        public void PlayAttack() { _attackT = 0f; }
        public void PlayCast() { _castT = 0f; _flapT = 0f; }
        public void PlayHurt() { _hurtT = 0f; }
        public void Flap() { _flapT = 0f; }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            _time += dt;
            float scale = Model.localScale.x;

            // Yaw rate (for tail lag and in-place shuffles).
            float yaw = transform.eulerAngles.y;
            float dyaw = Mathf.DeltaAngle(_prevYaw, yaw);
            _prevYaw = yaw;
            _yawRate = Mathf.Lerp(_yawRate, dyaw / dt, 1f - Mathf.Exp(-10f * dt));

            Vector3 v = Velocity; v.y = 0f;
            float speed = v.magnitude;
            DistanceTravelled += speed * dt;

            bool resting = Sleeping || Exhausted;
            _sleepBlend = Mathf.MoveTowards(_sleepBlend, resting ? 1f : 0f, dt * 1.5f);
            float targetWalk = resting ? 0f : Mathf.Clamp01(speed / 0.35f);
            WalkBlend = Mathf.MoveTowards(WalkBlend, targetWalk, dt * 6f);

            // ---------------------------------------------------- gait (stride locked)
            float stride = Mathf.Lerp(0.36f, 0.62f, Mathf.InverseLerp(0.5f, 5.5f, speed)) * scale;
            float legLen = LegLength * scale;
            float advance = speed / Mathf.Max(0.01f, stride);
            float shuffle = speed < 0.2f ? Mathf.Abs(_yawRate) / 360f * 1.2f : 0f;   // shuffle feet when turning in place
            GaitPhase += (advance + shuffle) * dt;
            float gaitBlend = Mathf.Max(WalkBlend, Mathf.Clamp01(shuffle * 3f));
            float halfStride = stride * 0.25f; // foot travel either side of neutral
            float lift = Mathf.Lerp(0.035f, 0.06f, Mathf.InverseLerp(1f, 5f, speed)) * scale;

            for (int i = 0; i < Legs.Length; i++)
            {
                // Trot: front-left with back-right, front-right with back-left.
                float offset = (i == 0 || i == 3) ? 0f : 0.5f;
                float u = Mathf.Repeat(GaitPhase + offset, 1f);
                float footZ, footY;
                if (u < 0.5f)
                {
                    float s = u / 0.5f;                       // stance: linear backwards at ground speed
                    footZ = Mathf.Lerp(halfStride, -halfStride, s);
                    footY = 0f;
                }
                else
                {
                    float s = (u - 0.5f) / 0.5f;              // swing: lift and bring forward
                    footZ = Mathf.Lerp(-halfStride, halfStride, Mathf.SmoothStep(0f, 1f, s));
                    footY = Mathf.Sin(s * Mathf.PI) * lift;
                }
                float angle = -Mathf.Asin(Mathf.Clamp(footZ / legLen, -0.9f, 0.9f)) * Mathf.Rad2Deg * gaitBlend;
                float splay = _sleepBlend * (i < 2 ? -55f : 50f);
                Legs[i].localRotation = _legRest[i] * Quaternion.Euler(angle + splay, 0, 0);
                Legs[i].localPosition = _legRestPos[i] + new Vector3(0, footY * gaitBlend / scale, 0);
            }

            // ---------------------------------------------------- body
            float bob = Mathf.Abs(Mathf.Sin(GaitPhase * Mathf.PI * 2f)) * 0.012f * WalkBlend;
            float breathe = Mathf.Sin(_time * 2.4f) * 0.006f * (1f - WalkBlend * 0.7f);
            Vector3 bodyPos = _bodyRest + new Vector3(0, bob - 0.006f * WalkBlend + breathe, 0);
            float bodyPitch = -4f * Mathf.InverseLerp(2f, 5f, speed);              // lean into a run
            float bodyRoll = Mathf.Clamp(-_yawRate * 0.04f, -12f, 12f) * WalkBlend;    // bank in turns
            Vector3 squash = Vector3.one;

            // Model-level hop for happiness.
            Vector3 modelPos = _modelRest;
            if (_happyT >= 0f)
            {
                _happyT += dt;
                float hop = Mathf.Abs(Mathf.Sin(_happyT * Mathf.PI * 2.6f)) * 0.07f * scale * Mathf.Clamp01(1.6f - _happyT);
                modelPos.y += hop;
                if (_happyT > 1.6f) _happyT = -1f;
            }
            if (_attackT >= 0f)
            {
                _attackT += dt;
                float k = _attackT < 0.12f ? _attackT / 0.12f : Mathf.Clamp01(1f - (_attackT - 0.12f) / 0.25f);
                bodyPos.z += 0.07f * k;
                bodyPitch += 10f * k;
                if (_attackT > 0.4f) _attackT = -1f;
            }
            if (_castT >= 0f)
            {
                _castT += dt;
                float rear = _castT < 0.3f ? _castT / 0.3f : Mathf.Clamp01(1f - (_castT - 0.3f) / 0.35f);
                bodyPitch -= 22f * rear;
                bodyPos.y += 0.03f * rear;
                if (_castT > 0.7f) _castT = -1f;
            }
            if (_hurtT >= 0f)
            {
                _hurtT += dt;
                float k = Mathf.Clamp01(1f - _hurtT / 0.3f);
                bodyPos.z -= 0.05f * k;
                squash = new Vector3(1f + 0.12f * k, 1f - 0.15f * k, 1f + 0.08f * k);
                if (_hurtT > 0.3f) _hurtT = -1f;
            }
            // Lie down when sleeping / exhausted.
            bodyPos.y -= 0.075f * _sleepBlend;
            Body.localPosition = bodyPos;
            Body.localRotation = _bodyRestRot * Quaternion.Euler(bodyPitch, 0, bodyRoll);
            Body.localScale = squash;
            Model.localPosition = modelPos;
            if (BlobShadow) BlobShadow.localScale = Vector3.one * 0.64f * scale * (1f - (modelPos.y - _modelRest.y) * 3f);

            // ---------------------------------------------------- head / look
            Vector3 lookWorld;
            if (LookPoint.HasValue) lookWorld = LookPoint.Value;
            else
            {
                _idleLookTimer -= dt;
                if (_idleLookTimer <= 0f)
                {
                    _idleLookTimer = Random.Range(1.5f, 4f);
                    _idleLookOffset = new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(-0.1f, 0.4f), Random.Range(0.5f, 1.5f));
                }
                lookWorld = transform.TransformPoint(_idleLookOffset + Vector3.forward * 1.5f);
            }
            _lookCurrent = Vector3.Lerp(_lookCurrent == Vector3.zero ? lookWorld : _lookCurrent, lookWorld, 1f - Mathf.Exp(-5f * dt));
            Vector3 localLook = transform.InverseTransformPoint(_lookCurrent) - (Neck.position - transform.position);
            float lookYaw = Mathf.Clamp(Mathf.Atan2(localLook.x, Mathf.Max(0.1f, localLook.z)) * Mathf.Rad2Deg, -55f, 55f);
            float lookPitch = Mathf.Clamp(-Mathf.Atan2(localLook.y, new Vector2(localLook.x, localLook.z).magnitude) * Mathf.Rad2Deg, -25f, 30f);
            float headBob = Mathf.Sin(GaitPhase * Mathf.PI * 4f) * 3f * WalkBlend;
            float tilt = Mathf.Sin(_time * 0.7f) * 6f * (1f - WalkBlend);
            if (_happyT >= 0f) tilt += Mathf.Sin(_happyT * 12f) * 10f;
            float castPitch = _castT >= 0f ? (_castT < 0.3f ? -20f : 15f) : 0f;
            float sleepPitch = 28f * _sleepBlend;
            float awake = 1f - _sleepBlend;
            Neck.localRotation = _neckRest * Quaternion.Euler((lookPitch * 0.4f + headBob * 0.5f) * awake + sleepPitch * 0.6f, lookYaw * 0.4f * awake, 0);
            Head.localRotation = _headRest * Quaternion.Euler((lookPitch * 0.6f + headBob) * awake + castPitch + sleepPitch * 0.4f, lookYaw * 0.6f * awake, tilt * awake);

            // ---------------------------------------------------- jaw (smile, chatter, bite)
            if (Jaw)
            {
                float open = 0.4f * awake;
                if (_chatterT >= 0f)
                {
                    _chatterT += dt;
                    open = Mathf.Max(open, (4f + 10f * Mathf.Abs(Mathf.Sin(_chatterT * 13f))) * Mathf.Clamp01((_chatterDur - _chatterT) * 6f));
                    if (_chatterT > _chatterDur) _chatterT = -1f;
                }
                if (_attackT >= 0f) open = Mathf.Max(open, 20f * Mathf.Clamp01(1f - Mathf.Abs(_attackT - 0.12f) / 0.2f));
                if (_castT >= 0f) open = Mathf.Max(open, 17f * Mathf.Clamp01(1f - Mathf.Abs(_castT - 0.35f) / 0.3f));
                if (_hurtT >= 0f) open = Mathf.Max(open, 9f);
                _jawOpen = Mathf.Lerp(_jawOpen, open, 1f - Mathf.Exp(-20f * dt));
                Jaw.localRotation = _jawRest * Quaternion.Euler(_jawOpen, 0, 0);
            }

            // ---------------------------------------------------- eyes (blink / sleep)
            _blinkTimer -= dt;
            if (_blinkTimer <= 0f) { _blinkT = 0f; _blinkTimer = Random.Range(2.2f, 5f); }
            float eyeOpen = 1f;
            if (_blinkT >= 0f)
            {
                _blinkT += dt;
                eyeOpen = Mathf.Abs(_blinkT - 0.07f) / 0.07f;
                if (_blinkT > 0.14f) { _blinkT = -1f; eyeOpen = 1f; }
            }
            if (_hurtT >= 0f) eyeOpen = Mathf.Min(eyeOpen, 0.2f);
            if (_happyT >= 0f && _happyT < 1.2f) eyeOpen = Mathf.Min(eyeOpen, 0.55f); // happy squint
            eyeOpen = Mathf.Lerp(eyeOpen, 0.08f, _sleepBlend);
            foreach (var e in Eyes) e.localScale = new Vector3(1f, Mathf.Clamp(eyeOpen, 0.08f, 1f), 1f);

            // ---------------------------------------------------- tail
            float wag = _happyT >= 0f ? 14f : 0f;
            float swayFreq = _happyT >= 0f ? 14f : Mathf.Lerp(1.6f, 6f, WalkBlend);
            float swayAmp = Mathf.Lerp(7f, 4f, WalkBlend) + wag;
            float stream = Mathf.InverseLerp(1.5f, 5f, speed) * 8f;
            for (int i = 0; i < Tail.Length; i++)
            {
                float k = (i + 1f) / Tail.Length;
                float sway = Mathf.Sin(_time * swayFreq - i * 0.7f) * swayAmp * k;
                float lag = Mathf.Clamp(-_yawRate * 0.03f, -15f, 15f) * k;
                float pitch = Mathf.Sin(_time * swayFreq * 0.5f - i * 0.5f) * 2f + stream * (i < 3 ? 1f : -0.6f) - 12f * _sleepBlend * (i < 2 ? 1f : 0f);
                Tail[i].localRotation = _tailRest[i] * Quaternion.Euler(pitch, sway + lag + (_sleepBlend * 18f * k), 0);
            }

            // ---------------------------------------------------- wings
            float flapping = 0f;
            if (_flapT >= 0f)
            {
                _flapT += dt;
                flapping = Mathf.Clamp01(1.2f - _flapT);
                if (_flapT > 1.2f) _flapT = -1f;
            }
            for (int i = 0; i < Wings.Length; i++)
            {
                float side = i == 0 ? 1f : -1f;
                float idleFlutter = Mathf.Sin(_time * 1.3f + i) * 3f;
                float walkFlutter = Mathf.Sin(GaitPhase * Mathf.PI * 2f) * 4f * WalkBlend;
                float flap = Mathf.Sin(_time * 22f) * 40f * flapping;
                float fold = -18f * _sleepBlend;
                Wings[i].localRotation = _wingRest[i] * Quaternion.Euler(0, 0, (idleFlutter + walkFlutter + flap + fold + 12f * flapping) * side);
            }
        }
    }
}
