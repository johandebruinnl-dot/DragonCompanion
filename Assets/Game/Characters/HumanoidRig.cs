using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Procedural biped animation. Stride-locked like DragonRig: the stance foot moves backwards at ground
    /// speed so feet stay planted. Also handles cast / gather / hurt / faint / talk / wave poses and look-at.
    /// </summary>
    public class HumanoidRig : MonoBehaviour
    {
        public Transform Model, Hips, Torso, Head, Cape, Staff, StaffGem, BlobShadow;
        public Transform[] Legs, Shins, Arms, Forearms, Eyes;
        public float LegLength = 0.76f;

        public Vector3 Velocity;
        public Vector3? LookPoint;
        public bool Talking;
        public bool Fainted;
        public bool Gathering;

        public float GaitPhase { get; private set; }
        public float WalkBlend { get; private set; }

        Quaternion[] _legRest, _shinRest, _armRest, _foreRest;
        Vector3 _hipsRest;
        Quaternion _torsoRest, _headRest, _capeRest;
        float _time, _blinkTimer = 3f, _blinkT = -1f;
        float _castT = -1f, _hurtT = -1f, _waveT = -1f, _cheerT = -1f;
        float _gatherBlend, _faintBlend;
        Vector3 _look;
        float _gestureTimer = 3f;

        public void Initialise()
        {
            _hipsRest = Hips.localPosition;
            _torsoRest = Torso.localRotation;
            _headRest = Head.localRotation;
            _capeRest = Cape ? Cape.localRotation : Quaternion.identity;
            _legRest = new Quaternion[2]; _shinRest = new Quaternion[2]; _armRest = new Quaternion[2]; _foreRest = new Quaternion[2];
            for (int i = 0; i < 2; i++)
            {
                _legRest[i] = Legs[i].localRotation; _shinRest[i] = Shins[i].localRotation;
                _armRest[i] = Arms[i].localRotation; _foreRest[i] = Forearms[i].localRotation;
            }
            _time = Random.value * 10f;
        }

        public void PlayCast() => _castT = 0f;
        public void PlayHurt() => _hurtT = 0f;
        public void PlayWave() => _waveT = 0f;
        public void PlayCheer() => _cheerT = 0f;

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            _time += dt;

            Vector3 v = Velocity; v.y = 0;
            float speed = v.magnitude;
            WalkBlend = Mathf.MoveTowards(WalkBlend, Fainted || Gathering ? 0f : Mathf.Clamp01(speed / 0.5f), dt * 6f);
            _gatherBlend = Mathf.MoveTowards(_gatherBlend, Gathering ? 1f : 0f, dt * 5f);
            _faintBlend = Mathf.MoveTowards(_faintBlend, Fainted ? 1f : 0f, dt * 2.5f);

            float stride = Mathf.Lerp(1.15f, 2.3f, Mathf.InverseLerp(2f, 6f, speed));
            GaitPhase += speed / stride * dt;
            float half = stride * 0.25f;
            float running = Mathf.InverseLerp(3f, 5.5f, speed);

            float[] legAngle = new float[2];
            for (int i = 0; i < 2; i++)
            {
                float u = Mathf.Repeat(GaitPhase + i * 0.5f, 1f);
                float footZ, knee;
                if (u < 0.5f)
                {
                    float s = u / 0.5f;
                    footZ = Mathf.Lerp(half, -half, s);
                    knee = Mathf.Sin(s * Mathf.PI) * 8f;
                }
                else
                {
                    float s = (u - 0.5f) / 0.5f;
                    footZ = Mathf.Lerp(-half, half, Mathf.SmoothStep(0, 1, s));
                    knee = Mathf.Sin(s * Mathf.PI) * Mathf.Lerp(45f, 85f, running);
                }
                float ang = -Mathf.Asin(Mathf.Clamp(footZ / LegLength, -0.85f, 0.85f)) * Mathf.Rad2Deg * WalkBlend;
                legAngle[i] = ang;
                float gatherThigh = -75f * _gatherBlend * (i == 0 ? 1f : 0.55f);
                float gatherKnee = 105f * _gatherBlend * (i == 0 ? 1f : 0.7f);
                float faintThigh = -80f * _faintBlend;
                float faintKnee = 70f * _faintBlend;
                Legs[i].localRotation = _legRest[i] * Quaternion.Euler(ang + gatherThigh + faintThigh, 0, 0);
                Shins[i].localRotation = _shinRest[i] * Quaternion.Euler(knee * WalkBlend + gatherKnee + faintKnee, 0, 0);
            }

            // Hips: bob twice per stride, lower when kneeling / sitting.
            float bob = (Mathf.Abs(Mathf.Cos(GaitPhase * Mathf.PI * 2f)) - 0.5f) * 0.035f * WalkBlend;
            float breathe = Mathf.Sin(_time * 2f) * 0.004f;
            Hips.localPosition = _hipsRest + new Vector3(0, bob + breathe - 0.3f * _gatherBlend - 0.48f * _faintBlend, -0.08f * _gatherBlend);

            float lean = 6f * running + 25f * _gatherBlend - 12f * _faintBlend;
            float twist = Mathf.Sin(GaitPhase * Mathf.PI * 2f) * 6f * WalkBlend;
            float hurtK = 0f;
            if (_hurtT >= 0f) { _hurtT += dt; hurtK = Mathf.Clamp01(1f - _hurtT / 0.35f); if (_hurtT > 0.35f) _hurtT = -1f; }
            Torso.localRotation = _torsoRest * Quaternion.Euler(lean - 14f * hurtK, twist, 0);

            // Arms: counter-swing, plus action overrides.
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1f : -1f;
                float swing = legAngle[1 - i] * 0.9f;   // arm moves forward together with the opposite leg
                float idle = Mathf.Sin(_time * 1.8f + i) * 2f;
                Quaternion arm = Quaternion.Euler(swing + idle, 0, 4f * side * (1f - WalkBlend));
                Quaternion fore = Quaternion.Euler(-12f - 20f * running, 0, 0);
                bool staffArm = i == 1 && Staff != null;
                if (staffArm) { arm = Quaternion.Euler(swing * 0.5f - 12f, 0, 0); fore = Quaternion.Euler(-35f, 0, 0); }
                if (staffArm && _castT >= 0f)
                {
                    float k = _castT < 0.18f ? _castT / 0.18f : Mathf.Clamp01(1f - (_castT - 0.35f) / 0.3f);
                    arm = Quaternion.Slerp(arm, Quaternion.Euler(-120f, 0, -10f), k);
                    fore = Quaternion.Slerp(fore, Quaternion.Euler(-10f, 0, 0), k);
                }
                if (i == 0 && _waveT >= 0f)
                {
                    float k = Mathf.Clamp01(Mathf.Min(_waveT / 0.2f, (1.6f - _waveT) / 0.2f));
                    arm = Quaternion.Slerp(arm, Quaternion.Euler(-20f, 0, 150f), k);
                    fore = Quaternion.Slerp(fore, Quaternion.Euler(0, 0, Mathf.Sin(_waveT * 14f) * 30f), k);
                }
                if (_cheerT >= 0f)
                {
                    float k = Mathf.Clamp01(Mathf.Min(_cheerT / 0.2f, (1.2f - _cheerT) / 0.2f));
                    arm = Quaternion.Slerp(arm, Quaternion.Euler(-10f, 0, 160f * side), k);
                }
                if (Talking && i == 0 && _waveT < 0f)
                {
                    float g = Mathf.Sin(_time * 3.1f) * 0.5f + 0.5f;
                    arm = Quaternion.Slerp(arm, Quaternion.Euler(-35f, 0, 20f), 0.6f);
                    fore = Quaternion.Euler(-50f - g * 25f, 0, 0);
                }
                if (_gatherBlend > 0f && i == 0)
                {
                    arm = Quaternion.Slerp(arm, Quaternion.Euler(-60f, 0, 5f), _gatherBlend);
                    fore = Quaternion.Slerp(fore, Quaternion.Euler(-30f + Mathf.Sin(_time * 9f) * 15f, 0, 0), _gatherBlend);
                }
                if (_faintBlend > 0f)
                {
                    arm = Quaternion.Slerp(arm, Quaternion.Euler(20f, 0, 25f * side), _faintBlend);
                }
                Arms[i].localRotation = _armRest[i] * arm;
                Forearms[i].localRotation = _foreRest[i] * fore;
            }
            if (_castT >= 0f) { _castT += dt; if (_castT > 0.7f) _castT = -1f; }
            if (_waveT >= 0f) { _waveT += dt; if (_waveT > 1.6f) _waveT = -1f; }
            if (_cheerT >= 0f) { _cheerT += dt; if (_cheerT > 1.2f) _cheerT = -1f; }

            // Head look-at.
            Vector3 target = LookPoint ?? (transform.position + transform.forward * 3f + Vector3.up * 1.4f);
            _look = _look == Vector3.zero ? target : Vector3.Lerp(_look, target, 1f - Mathf.Exp(-6f * dt));
            Vector3 local = transform.InverseTransformPoint(_look) - new Vector3(0, 1.45f, 0);
            float yaw = Mathf.Clamp(Mathf.Atan2(local.x, Mathf.Max(0.1f, local.z)) * Mathf.Rad2Deg, -60f, 60f);
            float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -25f, 25f);
            float nod = Talking ? Mathf.Sin(_time * 5f) * 4f : 0f;
            _gestureTimer -= dt;
            Head.localRotation = _headRest * Quaternion.Euler(pitch + nod + 20f * _gatherBlend + 15f * _faintBlend - lean * 0.5f, yaw, Mathf.Sin(_time * 0.6f) * 2f);

            // Cape follows motion.
            if (Cape)
            {
                float flow = 10f + 35f * Mathf.InverseLerp(0.5f, 6f, speed);
                float flutter = Mathf.Sin(_time * (3f + speed)) * (2f + speed * 1.2f);
                Cape.localRotation = _capeRest * Quaternion.Euler(flow * 0.6f + flutter - lean * 0.5f, 0, Mathf.Sin(_time * 1.3f) * 2f);
            }
            if (StaffGem)
            {
                float pulse = 1f + Mathf.Sin(_time * 3f) * 0.08f + (_castT >= 0f ? 0.4f : 0f);
                StaffGem.localScale = Vector3.one * pulse;
            }

            // Blink.
            _blinkTimer -= dt;
            if (_blinkTimer <= 0f) { _blinkT = 0f; _blinkTimer = Random.Range(2.5f, 5.5f); }
            float open = 1f;
            if (_blinkT >= 0f)
            {
                _blinkT += dt;
                open = Mathf.Abs(_blinkT - 0.07f) / 0.07f;
                if (_blinkT > 0.14f) { _blinkT = -1f; open = 1f; }
            }
            if (_faintBlend > 0.5f) open = 0.1f;
            foreach (var e in Eyes) e.localScale = new Vector3(1f, Mathf.Clamp(open, 0.1f, 1f), 1f);

            if (BlobShadow) BlobShadow.localScale = Vector3.one * 0.84f;
        }
    }
}
