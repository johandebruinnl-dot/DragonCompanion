using UnityEngine;
using UnityEngine.AI;

namespace DragonCompanion
{
    /// <summary>
    /// Player tamer movement: 8-direction (analog on touch) camera-relative movement with a CharacterController,
    /// sprint (stamina), dodge (brief invulnerability), gravity and fall recovery. Combat/interaction decisions
    /// are made by GameSession; this class only moves the body and feeds the animation rig its real velocity.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        public CharacterController Controller;
        public HumanoidRig Rig;
        public CameraRig Cam;
        public Combatant Combatant;
        public CombatSimulation Sim;

        public float RunSpeed = 4.6f;
        public float SprintSpeed = 6.8f;
        public float Acceleration = 26f;
        public float TurnSpeed = 720f;
        public float SprintStaminaPerSecond = 14f;
        public float DodgeStamina = 25f;
        public float DodgeDistance = 4.2f;
        public float DodgeDuration = 0.32f;

        public bool InputLocked;
        public Vector3? FaceTarget;
        public Vector3 Velocity { get; private set; }
        public bool IsMoving => Velocity.sqrMagnitude > 0.05f;
        public bool IsDodging => _dodgeT > 0f;
        public float DistanceMoved { get; private set; }

        Vector3 _planar;
        float _vy;
        float _dodgeT;
        Vector3 _dodgeDir;
        Vector3 _safePosition;

        public static PlayerController Create(CameraRig cam)
        {
            var rig = HumanoidFactory.Create("Player", Outfit.Tamer);
            var go = rig.gameObject;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 12;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.6f;
            cc.radius = 0.32f;
            cc.center = new Vector3(0, 0.82f, 0);
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 50f;
            cc.skinWidth = 0.04f;
            var obstacle = go.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Capsule;
            obstacle.radius = 0.35f;
            obstacle.height = 1.6f;
            obstacle.center = new Vector3(0, 0.8f, 0);
            obstacle.carving = false;
            var pc = go.AddComponent<PlayerController>();
            pc.Controller = cc;
            pc.Rig = rig;
            pc.Cam = cam;
            return pc;
        }

        public void Teleport(Vector3 pos, float yaw)
        {
            Controller.enabled = false;
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            Controller.enabled = true;
            _planar = Vector3.zero;
            _vy = 0f;
            _safePosition = pos;
            if (Combatant != null) Combatant.Position = pos;
        }

        Vector3 _knock;
        float _knockT;

        /// <summary>Shoves the tamer (boss knockback). The push plays out over a quarter second.</summary>
        public void Knockback(Vector3 push)
        {
            _knock = push / 0.25f;
            _knockT = 0.25f;
        }

        public bool TryDodge(Vector3 direction)
        {
            if (_dodgeT > 0f || Combatant == null || Sim == null) return false;
            if (Combatant.Stamina < DodgeStamina) return false;
            Combatant.Stamina -= DodgeStamina;
            Combatant.InvulnerableUntil = Sim.Time + DodgeDuration + 0.05f;
            _dodgeDir = direction.sqrMagnitude > 0.01f ? direction.normalized : transform.forward;
            _dodgeT = DodgeDuration;
            return true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            var input = InputAdapter.Instance != null ? InputAdapter.Instance.Current : default;
            bool locked = InputLocked || (Combatant != null && Combatant.Hp <= 0);

            Vector3 desired = Vector3.zero;
            bool sprinting = false;
            if (!locked && Cam != null)
            {
                desired = Cam.WorldFromScreen(input.Move);
                if (desired.sqrMagnitude > 1f) desired.Normalize();
                sprinting = input.Sprint && desired.sqrMagnitude > 0.1f && Combatant != null && Combatant.Stamina > 1f;
                float speed = sprinting ? SprintSpeed : RunSpeed;
                desired *= speed;
                if (sprinting && Combatant != null) Combatant.Stamina = Mathf.Max(0f, Combatant.Stamina - (SprintStaminaPerSecond + Combatant.StaminaRegenPerSecond) * dt);
            }

            Vector3 move;
            if (_dodgeT > 0f)
            {
                _dodgeT -= dt;
                move = _dodgeDir * (DodgeDistance / DodgeDuration);
                _planar = _dodgeDir * RunSpeed;
            }
            else
            {
                _planar = Vector3.MoveTowards(_planar, desired, Acceleration * dt);
                move = _planar;
            }
            if (_knockT > 0f)
            {
                _knockT -= dt;
                move += _knock;
            }

            // Facing: movement direction, or the current combat target while casting/standing.
            Vector3 face = move.sqrMagnitude > 0.2f ? move : Vector3.zero;
            if (FaceTarget.HasValue && move.sqrMagnitude < 4f)
            {
                Vector3 d = FaceTarget.Value - transform.position; d.y = 0;
                if (d.sqrMagnitude > 0.01f) face = d;
            }
            if (face.sqrMagnitude > 0.0001f)
            {
                Quaternion want = Quaternion.LookRotation(face.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, want, TurnSpeed * dt);
            }

            _vy = Controller.isGrounded ? -2f : _vy - 25f * dt;
            Vector3 before = transform.position;
            Controller.Move((move + Vector3.up * _vy) * dt);
            Vector3 delta = transform.position - before;
            delta.y = 0f;
            Velocity = delta / dt;
            DistanceMoved += delta.magnitude;

            if (Rig != null) Rig.Velocity = Velocity;
            if (Combatant != null) Combatant.Position = transform.position;

            // Fall / out-of-bounds safety: return to the last safe ground position.
            if (Controller.isGrounded && IslandBuilder.InsideIsland(transform.position, 1.5f)) _safePosition = transform.position;
            if (transform.position.y < -6f) Teleport(_safePosition + Vector3.up * 0.2f, transform.eulerAngles.y);
        }
    }
}
