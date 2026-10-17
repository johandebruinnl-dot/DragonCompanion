using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>Presentation contract every creature rig fulfils (the Shroomling's EnemyRig and CreatureRig).</summary>
    public abstract class CreatureRigBase : MonoBehaviour
    {
        public Vector3 Velocity;
        public float Telegraph;     // 0..1 windup progress
        public bool Calm;
        /// <summary>Approximate height of the creature (nameplates, colliders).</summary>
        public float Height = 1f;
        public float Radius = 0.42f;
        /// <summary>Hovering creatures keep their body this high above the ground.</summary>
        public float Hover;

        public abstract void PlayHurt();
        public abstract void PlayAlert();
        public abstract void SetCalm(bool calm);
        /// <summary>Phase change / roar (bosses).</summary>
        public virtual void PlayRoar() => PlayAlert();
        /// <summary>Emissive tint for "too strong for you" or boss enrage glow (alpha = strength).</summary>
        public Color Aura;
    }

    public enum BodyPlan { Hopper, Quadruped, Flyer, Brute, Crawler }

    /// <summary>
    /// Procedural animation for generated creatures. Every gait is driven by distance travelled so feet never
    /// slide: quadrupeds trot (diagonal pairs), brutes stomp with counter-swinging arms, crawlers use a tripod
    /// gait, hoppers bounce and flyers hover with flapping wings. Telegraphs crouch and glow; calmed creatures
    /// swap to a happy face and bounce away.
    /// </summary>
    public class CreatureRig : CreatureRigBase
    {
        public BodyPlan Plan;
        public Transform Model, Body, Head;
        public Transform[] Legs = new Transform[0];
        public float[] LegPhase = new float[0];
        public Transform[] Arms = new Transform[0];
        public Transform[] Wings = new Transform[0];
        public Transform[] Tail = new Transform[0];
        public Transform[] Ears = new Transform[0];
        public Transform[] Eyes = new Transform[0];
        public Transform[] Brows = new Transform[0];
        public GameObject Frown, Smile;
        public Transform BlobShadow;
        public float Stride = 0.6f;          // metres per gait cycle
        public float Size = 1f;

        Quaternion[] _legRest, _armRest, _wingRest, _tailRest, _earRest, _browRest;
        Quaternion _headRest, _bodyRest;
        Vector3 _bodyPos;
        float _phase, _time, _hurtT = -1f, _alertT = -1f, _roarT = -1f, _blinkT = -1f, _blinkTimer = 2f, _calmT;
        Renderer[] _renderers;
        MaterialPropertyBlock _mpb;

        public void Initialise()
        {
            _legRest = Rest(Legs); _armRest = Rest(Arms); _wingRest = Rest(Wings); _tailRest = Rest(Tail); _earRest = Rest(Ears); _browRest = Rest(Brows);
            _headRest = Head != null ? Head.localRotation : Quaternion.identity;
            _bodyRest = Body != null ? Body.localRotation : Quaternion.identity;
            _bodyPos = Body != null ? Body.localPosition : Vector3.zero;
            var list = new List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>())
                if (r.sharedMaterial != null && !r.sharedMaterial.name.StartsWith("eye_shine") && !(r is ParticleSystemRenderer)) list.Add(r);
            _renderers = list.ToArray();
            _mpb = new MaterialPropertyBlock();
            _time = Random.value * 10f;
            if (Smile) Smile.SetActive(false);
        }

        static Quaternion[] Rest(Transform[] t)
        {
            var q = new Quaternion[t.Length];
            for (int i = 0; i < t.Length; i++) q[i] = t[i] != null ? t[i].localRotation : Quaternion.identity;
            return q;
        }

        public override void PlayHurt() => _hurtT = 0f;
        public override void PlayAlert() => _alertT = 0f;
        public override void PlayRoar() => _roarT = 0f;

        public override void SetCalm(bool calm)
        {
            Calm = calm;
            if (Frown) Frown.SetActive(!calm);
            if (Smile) Smile.SetActive(calm);
            _calmT = 0f;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            _time += dt;
            Vector3 v = Velocity; v.y = 0f;
            float speed = v.magnitude;
            float walk = Mathf.Clamp01(speed / (0.5f * Size));
            _phase += speed / Mathf.Max(0.05f, Stride * Size) * dt;
            float cyc = _phase * Mathf.PI * 2f;
            float tele = Telegraph > 0f ? Mathf.SmoothStep(0f, 1f, Telegraph) : 0f;
            float pulse = tele > 0f ? Mathf.Sin(_time * 28f) * 0.03f * tele : 0f;
            float breathe = Mathf.Sin(_time * 2.1f) * 0.018f;

            float hurtK = 0f;
            if (_hurtT >= 0f) { _hurtT += dt; hurtK = Mathf.Clamp01(1f - _hurtT / 0.25f); if (_hurtT > 0.25f) _hurtT = -1f; }
            float alert = 0f;
            if (_alertT >= 0f) { _alertT += dt; alert = Mathf.Sin(Mathf.Clamp01(_alertT / 0.4f) * Mathf.PI); if (_alertT > 0.4f) _alertT = -1f; }
            float roar = 0f;
            if (_roarT >= 0f) { _roarT += dt; roar = Mathf.Sin(Mathf.Clamp01(_roarT / 1.4f) * Mathf.PI); if (_roarT > 1.4f) _roarT = -1f; }
            if (Calm) _calmT += dt;
            float calmHop = Calm ? Mathf.Abs(Mathf.Sin(_calmT * 9f)) * 0.08f * Mathf.Clamp01(1.2f - _calmT * 0.5f) : 0f;

            // ---- body
            float bob = 0f, sway = 0f, pitch = 0f;
            switch (Plan)
            {
                case BodyPlan.Quadruped:
                    bob = Mathf.Abs(Mathf.Sin(cyc * 2f)) * 0.025f * walk;
                    sway = Mathf.Sin(cyc) * 3f * walk;
                    pitch = -tele * 8f;
                    break;
                case BodyPlan.Brute:
                    bob = (1f - Mathf.Abs(Mathf.Cos(cyc))) * 0.04f * walk;
                    sway = Mathf.Sin(cyc) * 6f * walk;
                    pitch = -tele * 10f + roar * 12f;
                    break;
                case BodyPlan.Crawler:
                    bob = Mathf.Abs(Mathf.Sin(cyc * 3f)) * 0.012f * walk;
                    sway = Mathf.Sin(cyc * 2f) * 2f * walk;
                    break;
                case BodyPlan.Hopper:
                    bob = Mathf.Abs(Mathf.Sin(cyc)) * 0.12f * walk;
                    sway = Mathf.Sin(cyc) * 7f * walk;
                    break;
                case BodyPlan.Flyer:
                    bob = Mathf.Sin(_time * 2.6f) * 0.08f + Mathf.Sin(_time * 7f) * 0.015f;
                    pitch = Mathf.Clamp(speed * 5f, 0f, 16f) - tele * 14f;
                    sway = Mathf.Sin(_time * 1.3f) * 6f;
                    break;
            }
            if (Body != null)
            {
                Vector3 squash = new Vector3(1f + tele * 0.08f + pulse + hurtK * 0.12f, 1f - tele * 0.1f + breathe - hurtK * 0.14f, 1f + tele * 0.06f + pulse);
                Body.localScale = squash;
                Body.localPosition = _bodyPos + Vector3.up * ((bob + alert * 0.12f + calmHop) * Size) - Vector3.up * (tele * 0.04f * Size);
                Body.localRotation = _bodyRest * Quaternion.Euler(pitch, 0f, sway);
            }

            // ---- legs (single joint swing, distance driven)
            for (int i = 0; i < Legs.Length; i++)
            {
                if (Legs[i] == null) continue;
                float u = cyc + (i < LegPhase.Length ? LegPhase[i] : 0f) * Mathf.PI * 2f;
                Quaternion q;
                switch (Plan)
                {
                    case BodyPlan.Crawler:
                        float side = Legs[i].localPosition.x >= 0f ? 1f : -1f;
                        q = Quaternion.Euler(0f, Mathf.Sin(u) * 22f * walk, (Mathf.Max(0f, Mathf.Cos(u)) * 18f * walk) * side);
                        break;
                    case BodyPlan.Brute:
                        q = Quaternion.Euler(Mathf.Sin(u) * 24f * walk + tele * 10f, 0f, 0f);
                        break;
                    case BodyPlan.Hopper:
                        q = Quaternion.Euler(Mathf.Sin(u) * 30f * walk, 0f, 0f);
                        break;
                    case BodyPlan.Flyer:
                        q = Quaternion.Euler(18f + Mathf.Sin(_time * 3f + i) * 6f, 0f, 0f);
                        break;
                    default:
                        // Front/back legs swing forward on the lift half; tuck (bend) during the swing.
                        q = Quaternion.Euler(Mathf.Sin(u) * 30f * walk - tele * (i < 2 ? -12f : 14f), 0f, 0f);
                        break;
                }
                Legs[i].localRotation = _legRest[i] * q;
            }

            // ---- arms (brutes): counter-swing, raise for telegraph / roar
            for (int i = 0; i < Arms.Length; i++)
            {
                if (Arms[i] == null) continue;
                float side = i == 0 ? 1f : -1f;
                float swing = -Mathf.Sin(cyc + (i == 0 ? 0f : Mathf.PI)) * 22f * walk;
                float raise = Mathf.Max(tele, roar) * 95f;
                Arms[i].localRotation = _armRest[i] * Quaternion.Euler(swing - raise, 0f, side * (8f + Mathf.Sin(_time * 1.7f) * 3f + roar * 25f));
            }

            // ---- wings
            for (int i = 0; i < Wings.Length; i++)
            {
                if (Wings[i] == null) continue;
                float side = i == 0 ? 1f : -1f;
                float rate = Plan == BodyPlan.Flyer ? 9f + speed * 2f : 3f;
                float amp = Plan == BodyPlan.Flyer ? 38f : 8f;
                float flap = Mathf.Sin(_time * rate) * amp + (Calm ? 10f : 0f) + tele * 25f;
                Wings[i].localRotation = _wingRest[i] * Quaternion.Euler(0f, 0f, flap * side);
            }

            // ---- tail chain
            for (int i = 0; i < Tail.Length; i++)
            {
                if (Tail[i] == null) continue;
                float w = Mathf.Sin(_time * (Calm ? 9f : 2.4f) - i * 0.8f) * (Calm ? 22f : 10f + walk * 8f);
                Tail[i].localRotation = _tailRest[i] * Quaternion.Euler(Mathf.Sin(cyc * 2f - i) * 4f * walk, w, 0f);
            }

            // ---- head
            if (Head != null)
            {
                float look = Mathf.Sin(_time * 0.43f) * 14f * (1f - walk) + Mathf.Sin(_time * 1.1f) * 3f;
                float nod = Mathf.Sin(cyc * 2f) * 4f * walk - alert * 12f + tele * 12f - roar * 25f;
                float tilt = Calm ? Mathf.Sin(_calmT * 3f) * 12f : Mathf.Sin(_time * 0.7f) * 4f;
                Head.localRotation = _headRest * Quaternion.Euler(nod, look, tilt);
            }
            for (int i = 0; i < Ears.Length; i++)
            {
                if (Ears[i] == null) continue;
                float side = i % 2 == 0 ? 1f : -1f;
                float flop = Mathf.Sin(_time * 3.1f + i) * 4f + Mathf.Sin(cyc * 2f) * 7f * walk + (Calm ? 0f : alert * -15f) + (Calm ? 14f : 0f);
                Ears[i].localRotation = _earRest[i] * Quaternion.Euler(flop, 0f, side * flop * 0.5f);
            }
            for (int i = 0; i < Brows.Length; i++)
            {
                if (Brows[i] == null) continue;
                float side = i == 0 ? 1f : -1f;
                Brows[i].localRotation = Calm ? Quaternion.Euler(0, 0, 16f * side) : _browRest[i] * Quaternion.Euler(0, 0, -tele * 12f * side);
            }

            // ---- eyes: blink, happy squint when calmed
            _blinkTimer -= dt;
            if (_blinkTimer <= 0f) { _blinkT = 0f; _blinkTimer = Random.Range(2f, 4.5f); }
            float open = 1f;
            if (_blinkT >= 0f) { _blinkT += dt; open = Mathf.Abs(_blinkT - 0.06f) / 0.06f; if (_blinkT > 0.12f) { _blinkT = -1f; open = 1f; } }
            if (Calm) open = Mathf.Min(open, 0.35f);
            foreach (var e in Eyes) if (e != null) e.localScale = new Vector3(1f, Mathf.Clamp(open, 0.1f, 1f), 1f);

            // ---- flash / aura
            Color flash = Color.white * (hurtK * 0.8f) + new Color(1f, 0.85f, 0.4f) * (tele * 0.25f) + new Color(1f, 0.4f, 0.3f) * (roar * 0.35f);
            flash += new Color(Aura.r, Aura.g, Aura.b) * Aura.a * (0.7f + 0.3f * Mathf.Sin(_time * 3f));
            if (Calm) flash += new Color(1f, 0.6f, 0.8f) * 0.2f * Mathf.Clamp01(1f - _calmT);
            foreach (var r in _renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor("_EmissionColor", flash);
                r.SetPropertyBlock(_mpb);
            }
            if (Model != null) Model.localPosition = Vector3.up * Hover;
            if (BlobShadow) BlobShadow.localScale = Vector3.one * Radius * 2f * (1f - Mathf.Clamp01((bob + Hover) * 0.4f));
        }
    }
}
