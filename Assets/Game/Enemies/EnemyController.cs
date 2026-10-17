using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DragonCompanion
{
    /// <summary>
    /// Hostile creature AI: wander near home → notice (clear "!" alert + sound) → chase → telegraphed attack
    /// → leash back home if pulled too far. Never aggroes inside the hub safe zone so new players can't be
    /// trapped at the plaza/respawn. Damage is resolved by CombatSimulation, never by animation.
    /// </summary>
    public class EnemyController : MonoBehaviour
    {
        public enum State { Idle, Wander, Alert, Chase, Attack, Return, Calmed }

        public const float SafeZoneRadius = 15f;   // around the plaza / spawn

        public EnemyDef Def;
        public Combatant Combatant;
        public NavMeshAgent Agent;
        public EnemyRig Rig;
        public CombatSimulation Sim;
        public Vector3 Home;
        public Func<IEnumerable<Combatant>> PlayerSide;

        public State Current { get; private set; } = State.Idle;
        public Combatant Target { get; private set; }
        public bool Engaged => Current == State.Alert || Current == State.Chase || Current == State.Attack;

        public event Action<EnemyController> Alerted;
        public event Action<EnemyController> Despawned;

        float _stateTime;
        float _wanderTimer;
        float _calmTimer;
        Vector3 _calmDir;

        public static EnemyController Create(EnemyDef def, Vector3 home)
        {
            var rig = ShroomlingFactory.Create(def.displayName);
            var go = rig.gameObject;
            go.layer = 11;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 11;
            go.transform.position = home;
            var agent = go.AddComponent<NavMeshAgent>();
            agent.radius = 0.38f;
            agent.height = 0.95f;
            agent.speed = def.stats.moveSpeed;
            agent.acceleration = 12f;
            agent.angularSpeed = 360f;
            agent.stoppingDistance = 0.2f;
            agent.avoidancePriority = 40;
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.42f;
            col.height = 1.0f;
            col.center = new Vector3(0, 0.5f, 0);
            col.isTrigger = true;
            var ec = go.AddComponent<EnemyController>();
            ec.Def = def;
            ec.Agent = agent;
            ec.Rig = rig;
            ec.Home = home;
            return ec;
        }

        public static bool InSafeZone(Vector3 p) => new Vector2(p.x, p.z).magnitude < SafeZoneRadius;

        void SetState(State s)
        {
            Current = s;
            _stateTime = 0f;
        }

        /// <summary>Called by the session when this enemy takes damage.</summary>
        public void OnDamaged(Combatant attacker)
        {
            if (Current == State.Calmed) return;
            Rig.PlayHurt();
            if (attacker != null && attacker.Alive && (Current == State.Idle || Current == State.Wander || Current == State.Return))
            {
                Target = attacker;
                SetState(State.Alert);
                Rig.PlayAlert();
                Alerted?.Invoke(this);
            }
        }

        public void BecomeCalmed()
        {
            if (Current == State.Calmed) return;
            SetState(State.Calmed);
            Target = null;
            if (Agent.isOnNavMesh) Agent.ResetPath();
            Agent.enabled = false;
            Rig.Telegraph = 0f;
            Rig.SetCalm(true);
            _calmDir = (transform.position - Home).sqrMagnitude > 0.5f ? (Home - transform.position).normalized : -transform.forward;
            _calmDir.y = 0;
            VfxFactory.Burst(transform.position + Vector3.up * 0.9f, new Color(1f, 0.55f, 0.75f), 10, 1.6f, 0.3f, 1f, true, -0.3f, 1f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _stateTime += dt;
            if (Current == State.Calmed) { UpdateCalmed(dt); return; }
            if (Combatant == null || !Agent.isOnNavMesh) return;
            Combatant.Position = transform.position;

            switch (Current)
            {
                case State.Idle:
                case State.Wander:
                    UpdateIdle(dt);
                    break;
                case State.Alert:
                    Agent.ResetPath();
                    Face(Target != null ? Target.Position : transform.position + transform.forward);
                    if (_stateTime > 0.55f) SetState(State.Chase);
                    break;
                case State.Chase:
                    UpdateChase(dt);
                    break;
                case State.Attack:
                    Agent.ResetPath();
                    if (Combatant.Casting != null)
                    {
                        var c = Combatant.Casting;
                        Rig.Telegraph = Mathf.Clamp01((Sim.Time - c.StartedAt) / Mathf.Max(0.01f, c.Ability.windup));
                    }
                    else
                    {
                        Rig.Telegraph = 0f;
                        if (_stateTime > 0.35f) SetState(State.Chase);
                    }
                    break;
                case State.Return:
                    Agent.speed = Def.stats.moveSpeed * 1.4f;
                    Agent.SetDestination(Home);
                    if ((transform.position - Home).sqrMagnitude < 1.2f)
                    {
                        Combatant.Hp = Combatant.MaxHp;
                        Combatant.LastAttacker = null;
                        SetState(State.Idle);
                    }
                    break;
            }
            Rig.Velocity = Agent.velocity;
            if (Current != State.Attack) Rig.Telegraph = 0f;
        }

        void UpdateIdle(float dt)
        {
            Agent.speed = Def.stats.moveSpeed * 0.45f;
            _wanderTimer -= dt;
            if (_wanderTimer <= 0f)
            {
                _wanderTimer = UnityEngine.Random.Range(2.5f, 5.5f);
                Vector2 r = UnityEngine.Random.insideUnitCircle * 3f;
                Vector3 to = Home + new Vector3(r.x, 0, r.y);
                if (NavMesh.SamplePosition(to, out var hit, 1.5f, NavMesh.AllAreas)) Agent.SetDestination(hit.position);
                SetState(State.Wander);
            }
            // Notice the player or dragon.
            if (PlayerSide == null) return;
            foreach (var c in PlayerSide())
            {
                if (c == null || !c.Alive || InSafeZone(c.Position)) continue;
                if (CombatSimulation.FlatDistance(c.Position, transform.position) > Def.aggroRadius) continue;
                if (CombatSimulation.FlatDistance(c.Position, Home) > Def.leashRadius) continue;
                Target = c;
                SetState(State.Alert);
                Rig.PlayAlert();
                Alerted?.Invoke(this);
                break;
            }
        }

        void UpdateChase(float dt)
        {
            // Prefer whoever hit us last.
            if (Combatant.LastAttacker != null && Combatant.LastAttacker.Alive && Combatant.LastAttacker != Target &&
                CombatSimulation.FlatDistance(Combatant.LastAttacker.Position, Home) < Def.leashRadius)
                Target = Combatant.LastAttacker;
            if (Target == null || !Target.Alive)
            {
                Target = null;
                if (PlayerSide != null)
                    foreach (var c in PlayerSide())
                        if (c != null && c.Alive && CombatSimulation.FlatDistance(c.Position, transform.position) < Def.leashRadius && !InSafeZone(c.Position)) { Target = c; break; }
                if (Target == null) { SetState(State.Return); return; }
            }
            bool leashed = CombatSimulation.FlatDistance(transform.position, Home) > Def.leashRadius ||
                           CombatSimulation.FlatDistance(Target.Position, Home) > Def.leashRadius + 2f ||
                           InSafeZone(Target.Position);
            if (leashed) { Target = null; SetState(State.Return); return; }

            var ability = GameData.Ability(Def.attackAbility);
            float dist = CombatSimulation.FlatDistance(transform.position, Target.Position);
            float reach = ability.range + Target.Radius * 0.5f;
            if (dist > reach)
            {
                Agent.speed = Def.stats.moveSpeed;
                Agent.SetDestination(Target.Position);
            }
            else
            {
                Agent.ResetPath();
                Face(Target.Position);
                if (Sim.CooldownRemaining(Combatant, ability.id) <= 0f && Sim.TryCast(Combatant, ability.id, Target) == CastResult.Ok)
                    SetState(State.Attack);
            }
        }

        void UpdateCalmed(float dt)
        {
            _calmTimer += dt;
            Rig.Velocity = _calmTimer > 0.8f ? _calmDir * 1.6f : Vector3.zero;
            if (_calmTimer > 0.8f)
            {
                transform.position += _calmDir * 1.6f * dt;
                if (_calmDir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(_calmDir), dt * 6f);
            }
            if (_calmTimer > 1.8f)
            {
                float k = Mathf.Clamp01((_calmTimer - 1.8f) / 0.5f);
                transform.localScale = Vector3.one * (1f - k);
            }
            if (_calmTimer > 2.3f)
            {
                VfxFactory.Poof(transform.position + Vector3.up * 0.3f, 0.7f);
                Despawned?.Invoke(this);
                Destroy(gameObject);
            }
        }

        void Face(Vector3 p)
        {
            Vector3 d = p - transform.position; d.y = 0;
            if (d.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 540f * Time.deltaTime);
        }
    }
}
