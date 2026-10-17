using System;
using UnityEngine;
using UnityEngine.AI;

namespace DragonCompanion
{
    /// <summary>
    /// Baby dragon behaviour: follows the tamer at a comfortable distance on the NavMesh (never dragged or
    /// slid), idles, naps, reacts to petting/feeding, fights the commanded target, and recovers gracefully
    /// (puff of sparkles next to the player) if it ever gets stuck. Animation is driven from real agent velocity.
    /// </summary>
    public class DragonCompanionAI : MonoBehaviour
    {
        public enum Mode { Follow, Idle, Sleep, Combat, Exhausted }

        public DragonRig Rig;
        public NavMeshAgent Agent;
        public PlayerController Player;
        public Combatant Combatant;
        public CombatSimulation Sim;
        public DragonDef Def;
        public ParticleSystem SleepFx;

        public Mode Current { get; private set; } = Mode.Follow;
        public Combatant EngageTarget { get; private set; }
        public bool SkillQueued { get; private set; }

        public float FollowDistance = 1.7f;
        public float CatchUpDistance = 6f;
        public float MaxSpeed = 7.6f;
        /// <summary>Ability the special move casts (an equipped research variant); empty = the dragon's own skill.</summary>
        public string SkillOverride;
        public string SkillId => string.IsNullOrEmpty(SkillOverride) ? Def.skillAbility : SkillOverride;
        public float NapAfterSeconds = 22f;

        /// <summary>Raised for vocal reactions: happy, attack, skill, hurt, sleepy, wake, poof.</summary>
        public event Action<string> Vocal;

        float _idleTimer, _repathTimer, _stuckTimer, _farTimer;
        Vector3 _lastPlayerPos;

        public static DragonCompanionAI Create(ElementId element, string name)
        {
            var rig = DragonFactory.Create(element, name);
            var go = rig.gameObject;
            go.layer = 13;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 13;
            var agent = go.AddComponent<NavMeshAgent>();
            agent.radius = 0.28f;
            agent.height = 0.6f;
            agent.baseOffset = 0f;
            agent.speed = 4.5f;
            agent.acceleration = 16f;
            agent.angularSpeed = 0f;
            agent.updateRotation = false;
            agent.stoppingDistance = 0.1f;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
            agent.avoidancePriority = 60;
            var col = go.AddComponent<CapsuleCollider>();
            col.isTrigger = true;
            col.radius = 0.32f;
            col.height = 0.7f;
            col.center = new Vector3(0, 0.33f, 0);
            var ai = go.AddComponent<DragonCompanionAI>();
            ai.Rig = rig;
            ai.Agent = agent;
            ai.SleepFx = VfxFactory.SleepZs(go.transform);
            VfxFactory.ElementAura(rig.Model, element);
            return ai;
        }

        public void Engage(Combatant target, bool useSkill)
        {
            if (target == null || !target.Alive || Combatant == null || Combatant.Exhausted) return;
            EngageTarget = target;
            if (useSkill) SkillQueued = true;
            WakeUp();
        }

        public void Disengage()
        {
            EngageTarget = null;
            SkillQueued = false;
        }

        public void WakeUp()
        {
            if (Current == Mode.Sleep) Vocal?.Invoke("wake");
            _idleTimer = 0f;
            if (Current == Mode.Sleep) Current = Mode.Follow;
        }

        public void PlayHappy()
        {
            WakeUp();
            Rig.PlayHappy();
            Vocal?.Invoke("happy");
        }

        public void SetExhausted(bool exhausted)
        {
            Combatant.Exhausted = exhausted;
            if (exhausted)
            {
                Disengage();
                Current = Mode.Exhausted;
                Vocal?.Invoke("hurt");
            }
            else if (Current == Mode.Exhausted) Current = Mode.Follow;
        }

        /// <summary>Recover gracefully next to the player (used when stuck or after respawn).</summary>
        public void RecoverToPlayer(bool poof)
        {
            Vector3 want = Player.transform.position - Player.transform.forward * 1.3f + Player.transform.right * 0.6f;
            if (NavMesh.SamplePosition(want, out var hit, 3f, NavMesh.AllAreas) || NavMesh.SamplePosition(Player.transform.position, out hit, 3f, NavMesh.AllAreas))
            {
                if (poof) VfxFactory.Poof(transform.position + Vector3.up * 0.3f, 0.6f);
                Agent.Warp(hit.position);
                if (poof) { VfxFactory.Poof(hit.position + Vector3.up * 0.3f, 0.6f); Vocal?.Invoke("poof"); }
            }
            _stuckTimer = 0f;
            _farTimer = 0f;
        }

        void Update()
        {
            if (Player == null || Combatant == null || !Agent.isOnNavMesh) return;
            float dt = Time.deltaTime;
            Combatant.Position = transform.position;

            if (Combatant.Exhausted) Current = Mode.Exhausted;
            else if (EngageTarget != null && (!EngageTarget.Alive || CombatSimulation.FlatDistance(EngageTarget.Position, Player.transform.position) > 18f)) Disengage();

            if (Current == Mode.Exhausted && !Combatant.Exhausted) Current = Mode.Follow;
            if (EngageTarget != null && Current != Mode.Exhausted) Current = Mode.Combat;
            else if (Current == Mode.Combat) Current = Mode.Follow;

            switch (Current)
            {
                case Mode.Combat: UpdateCombat(dt); break;
                case Mode.Exhausted: UpdateExhausted(dt); break;
                default: UpdateFollow(dt); break;
            }

            // Turning: face movement, otherwise the thing we care about.
            Vector3 vel = Agent.velocity; vel.y = 0;
            Vector3 face = Vector3.zero;
            if (vel.sqrMagnitude > 0.04f) face = vel;
            else if (EngageTarget != null) face = EngageTarget.Position - transform.position;
            else if (Current != Mode.Sleep && Current != Mode.Exhausted && Player.IsMoving == false)
            {
                Vector3 toPlayer = Player.transform.position - transform.position;
                if (toPlayer.sqrMagnitude > 0.5f) face = toPlayer;
            }
            face.y = 0;
            if (face.sqrMagnitude > 0.001f)
            {
                Quaternion want = Quaternion.LookRotation(face.normalized);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 420f * dt);
            }

            Rig.Velocity = vel;
            Rig.Sleeping = Current == Mode.Sleep;
            Rig.Exhausted = Current == Mode.Exhausted;
            Rig.LookPoint = EngageTarget != null ? EngageTarget.Position + Vector3.up * 0.4f
                : (Current == Mode.Sleep || Current == Mode.Exhausted) ? (Vector3?)null
                : Player.transform.position + Vector3.up * 1.4f;
            bool resting = Current == Mode.Sleep || Current == Mode.Exhausted;
            if (resting && !SleepFx.isPlaying) SleepFx.Play();
            else if (!resting && SleepFx.isPlaying) SleepFx.Stop();

            UpdateStuck(dt);
        }

        void UpdateFollow(float dt)
        {
            Vector3 p = Player.transform.position;
            float dist = CombatSimulation.FlatDistance(transform.position, p);
            bool playerMoving = Player.IsMoving;

            if (Current == Mode.Sleep)
            {
                if (dist > 3.2f || playerMoving && dist > 2.4f) { WakeUp(); Current = Mode.Follow; }
                else { Agent.ResetPath(); return; }
            }

            bool needMove = dist > (playerMoving ? FollowDistance + 0.2f : FollowDistance + 1.1f);
            if (needMove)
            {
                _idleTimer = 0f;
                Current = Mode.Follow;
                _repathTimer -= dt;
                if (_repathTimer <= 0f || (p - _lastPlayerPos).sqrMagnitude > 0.25f)
                {
                    _repathTimer = 0.2f;
                    _lastPlayerPos = p;
                    // Trail slightly behind and to the side of the player.
                    Vector3 slot = p - Player.transform.forward * 1.15f + Player.transform.right * 0.75f;
                    if (NavMesh.SamplePosition(slot, out var hit, 1.5f, NavMesh.AllAreas)) Agent.SetDestination(hit.position);
                    else Agent.SetDestination(p);
                }
                float playerSpeed = Player.Velocity.magnitude;
                float speed = dist > CatchUpDistance ? MaxSpeed : Mathf.Clamp(playerSpeed + (dist - FollowDistance) * 1.6f, 1.6f, MaxSpeed);
                Agent.speed = Mathf.MoveTowards(Agent.speed, speed, 18f * dt);
                Agent.isStopped = false;
            }
            else
            {
                if (Agent.hasPath && Agent.remainingDistance < 0.4f) Agent.ResetPath();
                if (!playerMoving)
                {
                    _idleTimer += dt;
                    Current = Mode.Idle;
                    if (_idleTimer > NapAfterSeconds)
                    {
                        Current = Mode.Sleep;
                        Agent.ResetPath();
                        Vocal?.Invoke("sleepy");
                    }
                }
            }
        }

        void UpdateCombat(float dt)
        {
            var t = EngageTarget;
            float dist = CombatSimulation.FlatDistance(transform.position, t.Position);
            var skill = GameData.Ability(SkillId);
            var bite = GameData.Ability(Def.basicAbility);
            bool skillReady = SkillQueued && skill != null && Sim.CooldownRemaining(Combatant, skill.id) <= 0f;
            float wantRange = skillReady ? skill.range * 0.8f : bite.range + t.Radius + Combatant.Radius - 0.15f;
            if (dist > wantRange)
            {
                Agent.isStopped = false;
                Agent.speed = 5.6f;
                _repathTimer -= dt;
                if (_repathTimer <= 0f)
                {
                    _repathTimer = 0.15f;
                    Vector3 dir = (transform.position - t.Position); dir.y = 0;
                    Vector3 spot = t.Position + (dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.back) * Mathf.Max(0.5f, wantRange - 0.3f);
                    Agent.SetDestination(NavMesh.SamplePosition(spot, out var hit, 2f, NavMesh.AllAreas) ? hit.position : t.Position);
                }
                return;
            }
            Agent.ResetPath();
            if (Combatant.Casting != null) return;
            if (skillReady)
            {
                if (Sim.TryCast(Combatant, skill.id, t) == CastResult.Ok)
                {
                    SkillQueued = false;
                    Rig.PlayCast();
                    Vocal?.Invoke("skill");
                }
                return;
            }
            if (Sim.TryCast(Combatant, bite.id, t) == CastResult.Ok)
            {
                Rig.PlayAttack();
                Vocal?.Invoke("attack");
            }
        }

        void UpdateExhausted(float dt)
        {
            Agent.ResetPath();
            float dist = CombatSimulation.FlatDistance(transform.position, Player.transform.position);
            // Too far behind while tired: hop back to the player rather than being left alone.
            if (dist > 10f) RecoverToPlayer(true);
        }

        void UpdateStuck(float dt)
        {
            float dist = CombatSimulation.FlatDistance(transform.position, Player.transform.position);
            if (dist > 18f) _farTimer += dt; else _farTimer = 0f;
            bool trying = Agent.hasPath && Agent.remainingDistance > 0.8f && Agent.velocity.sqrMagnitude < 0.04f;
            if (trying || (Agent.hasPath && Agent.pathStatus != NavMeshPathStatus.PathComplete && dist > 4f)) _stuckTimer += dt; else _stuckTimer = 0f;
            if (_farTimer > 2f || _stuckTimer > 2.5f) RecoverToPlayer(true);
        }
    }
}
