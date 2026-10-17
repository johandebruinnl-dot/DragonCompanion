using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DragonCompanion
{
    /// <summary>
    /// Hostile creature AI: wander near home → notice (clear "!" alert + sound) → chase → telegraphed attack
    /// → leash back home if pulled too far. Never aggroes inside a zone's safe circles so new players can't be
    /// trapped at a plaza or respawn point. Picks between its abilities (or its boss phase's set). Damage is
    /// resolved by CombatSimulation, never by animation.
    /// </summary>
    public class EnemyController : MonoBehaviour
    {
        public enum State { Idle, Wander, Alert, Chase, Attack, Return, Calmed }

        public const float SafeZoneRadius = 15f;   // around the Mother Island plaza / spawn

        public EnemyDef Def;
        public Combatant Combatant;
        public NavMeshAgent Agent;
        public CreatureRigBase Rig;
        public CombatSimulation Sim;
        public Vector3 Home;
        public string ZoneId;
        public string AreaId;
        public Func<IEnumerable<Combatant>> PlayerSide;
        /// <summary>Where the creature may roam / chase (defaults to Home and Def.leashRadius).</summary>
        public Vector3 LeashCenter;
        public float LeashRadius;
        public float SpeedMultiplier = 1f;
        /// <summary>Abilities in use (boss phases replace this list). The first one is the basic attack.</summary>
        public readonly List<string> Abilities = new List<string>();
        public BossController Boss;
        public bool IsSummon;

        public State Current { get; private set; } = State.Idle;
        public Combatant Target { get; private set; }
        public bool Engaged => Current == State.Alert || Current == State.Chase || Current == State.Attack;
        public bool IsBoss => Def != null && Def.isBoss;

        public event Action<EnemyController> Alerted;
        public event Action<EnemyController> Despawned;

        float _stateTime;
        float _wanderTimer;
        float _calmTimer;
        float _thinkTimer;
        Vector3 _calmDir;

        public static EnemyController Create(EnemyDef def, Vector3 home)
        {
            var rig = CreatureFactory.Create(def);
            var go = rig.gameObject;
            go.layer = 11;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 11;
            go.transform.position = home;
            float radius = Mathf.Clamp(rig.Radius * 0.9f, 0.3f, 2.4f);
            var agent = go.AddComponent<NavMeshAgent>();
            agent.radius = radius;
            agent.height = Mathf.Max(0.8f, rig.Height - rig.Hover);
            agent.speed = def.stats.moveSpeed;
            agent.acceleration = 12f;
            agent.angularSpeed = def.isBoss ? 180f : 360f;
            agent.stoppingDistance = 0.2f;
            agent.avoidancePriority = def.isBoss ? 20 : 40;
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = Mathf.Max(0.42f, rig.Radius);
            col.height = Mathf.Max(1.0f, rig.Height);
            col.center = new Vector3(0, col.height * 0.5f, 0);
            col.isTrigger = true;
            var ec = go.AddComponent<EnemyController>();
            ec.Def = def;
            ec.Agent = agent;
            ec.Rig = rig;
            ec.Home = home;
            ec.LeashCenter = home;
            ec.LeashRadius = def.leashRadius;
            ec.Abilities.Add(def.attackAbility);
            if (def.abilities != null) foreach (var a in def.abilities) if (!string.IsNullOrEmpty(a) && !ec.Abilities.Contains(a)) ec.Abilities.Add(a);
            return ec;
        }

        public static bool InSafeZone(Vector3 p) => ZoneRegistry.At(p).InSafeZone(p);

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
            Rig.Aura = Color.clear;
            Rig.SetCalm(true);
            _calmDir = (transform.position - Home).sqrMagnitude > 0.5f ? (Home - transform.position).normalized : -transform.forward;
            _calmDir.y = 0;
            VfxFactory.Burst(transform.position + Vector3.up * Mathf.Max(0.9f, Rig.Height * 0.6f), new Color(1f, 0.55f, 0.75f), IsBoss ? 40 : 10, IsBoss ? 3f : 1.6f, 0.3f, 1f, true, -0.3f, 1f);
        }

        /// <summary>Resets to home at full health (player left the arena / fainted).</summary>
        public void ResetToHome()
        {
            Target = null;
            if (Combatant != null) { Combatant.Hp = Combatant.MaxHp; Combatant.LastAttacker = null; Combatant.Casting = null; Combatant.ShieldHp = 0; }
            if (Agent.isOnNavMesh) Agent.Warp(Home);
            SetState(State.Idle);
            Boss?.ResetPhases();
        }

        /// <summary>Pushes the creature (knockback from player abilities). Bosses stand firm.</summary>
        public void Push(Vector3 offset)
        {
            if (Current == State.Calmed || !Agent.isOnNavMesh || IsBoss) return;
            if (NavMesh.SamplePosition(transform.position + offset, out var hit, 1.5f, NavMesh.AllAreas)) Agent.Warp(hit.position);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _stateTime += dt;
            if (Current == State.Calmed) { UpdateCalmed(dt); return; }
            if (Combatant == null || !Agent.isOnNavMesh) return;
            Combatant.Position = transform.position;
            Combatant.Facing = transform.forward;

            switch (Current)
            {
                case State.Idle:
                case State.Wander:
                    UpdateIdle(dt);
                    break;
                case State.Alert:
                    Agent.ResetPath();
                    Face(Target != null ? Target.Position : transform.position + transform.forward);
                    if (_stateTime > (IsBoss ? 1.1f : 0.55f)) SetState(State.Chase);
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
                        // Aimed shapes are locked in when the telegraph appears; everything else keeps facing.
                        if (Target != null && c.Ability.Kind != AbilityKind.Line && c.Ability.Kind != AbilityKind.Cone) Face(Target.Position);
                    }
                    else
                    {
                        Rig.Telegraph = 0f;
                        if (_stateTime > (IsBoss ? 0.7f : 0.35f)) SetState(State.Chase);
                    }
                    break;
                case State.Return:
                    Agent.speed = Def.stats.moveSpeed * 1.4f * SpeedMultiplier;
                    Agent.SetDestination(Home);
                    if ((transform.position - Home).sqrMagnitude < 1.2f)
                    {
                        Combatant.Hp = Combatant.MaxHp;
                        Combatant.LastAttacker = null;
                        SetState(State.Idle);
                        Boss?.ResetPhases();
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
                Vector2 r = UnityEngine.Random.insideUnitCircle * (IsBoss ? 2f : 3f);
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
                if (CombatSimulation.FlatDistance(c.Position, LeashCenter) > LeashRadius) continue;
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
                CombatSimulation.FlatDistance(Combatant.LastAttacker.Position, LeashCenter) < LeashRadius)
                Target = Combatant.LastAttacker;
            if (Target == null || !Target.Alive)
            {
                Target = null;
                if (PlayerSide != null)
                    foreach (var c in PlayerSide())
                        if (c != null && c.Alive && CombatSimulation.FlatDistance(c.Position, transform.position) < LeashRadius && !InSafeZone(c.Position)) { Target = c; break; }
                if (Target == null) { SetState(State.Return); return; }
            }
            bool leashed = CombatSimulation.FlatDistance(transform.position, LeashCenter) > LeashRadius ||
                           CombatSimulation.FlatDistance(Target.Position, LeashCenter) > LeashRadius + 2f ||
                           InSafeZone(Target.Position);
            if (leashed) { Target = null; SetState(State.Return); return; }

            float dist = CombatSimulation.FlatDistance(transform.position, Target.Position);
            _thinkTimer -= dt;
            if (_thinkTimer <= 0f && Combatant.Casting == null)
            {
                _thinkTimer = 0.2f;
                string pick = PickAbility(dist);
                if (pick != null)
                {
                    var a = GameData.Ability(pick);
                    bool selfCast = a.Kind == AbilityKind.AreaAroundSelf || a.Kind == AbilityKind.Knockback || a.Kind == AbilityKind.Summon || a.Kind == AbilityKind.Shield || a.Kind == AbilityKind.Heal;
                    var r = selfCast ? Sim.TryCast(Combatant, pick) : Sim.TryCast(Combatant, pick, Target);
                    if (r == CastResult.Ok) { Agent.ResetPath(); Face(Target.Position); SetState(State.Attack); return; }
                }
            }
            var basic = GameData.Ability(Abilities.Count > 0 ? Abilities[0] : Def.attackAbility);
            float reach = basic != null ? Reach(basic) + Target.Radius * 0.5f : 1.5f;
            if (dist > reach * 0.9f)
            {
                Agent.speed = Def.stats.moveSpeed * SpeedMultiplier;
                Agent.SetDestination(Target.Position);
            }
            else
            {
                Agent.ResetPath();
                Face(Target.Position);
            }
        }

        static float Reach(AbilityDef a)
        {
            switch (a.Kind)
            {
                case AbilityKind.AreaAroundSelf:
                case AbilityKind.Knockback: return Mathf.Max(0.8f, a.radius * 0.8f);
                case AbilityKind.Cone: return a.range * 0.8f;
                default: return a.range;
            }
        }

        /// <summary>Special abilities first (when ready and in reach), then the basic attack.</summary>
        string PickAbility(float dist)
        {
            if (Abilities.Count == 0) return null;
            if (Abilities.Count > 1)
            {
                int start = UnityEngine.Random.Range(0, Abilities.Count - 1);
                for (int k = 0; k < Abilities.Count - 1; k++)
                {
                    string id = Abilities[1 + (start + k) % (Abilities.Count - 1)];
                    if (Usable(id, dist)) return id;
                }
            }
            return Usable(Abilities[0], dist) ? Abilities[0] : null;
        }

        bool Usable(string id, float dist)
        {
            var a = GameData.Ability(id);
            if (a == null || Sim.CooldownRemaining(Combatant, id) > 0f) return false;
            switch (a.Kind)
            {
                case AbilityKind.Shield: return Combatant.ShieldHp <= 0 && Combatant.HpFraction < 0.85f;
                case AbilityKind.Heal: return Combatant.HpFraction < 0.6f;
                case AbilityKind.Summon: return true;
                case AbilityKind.AreaAroundSelf:
                case AbilityKind.Knockback: return dist <= a.radius * 0.9f + Target.Radius * 0.5f;
                default: return dist <= a.range + Target.Radius * 0.5f;
            }
        }

        void UpdateCalmed(float dt)
        {
            _calmTimer += dt;
            if (IsBoss)
            {
                // Guardians sit down happily, glow, then fade into light.
                Rig.Velocity = Vector3.zero;
                if (_calmTimer > 4.5f)
                {
                    float k = Mathf.Clamp01((_calmTimer - 4.5f) / 1f);
                    transform.localScale = Vector3.one * (1f - k);
                }
                if (_calmTimer > 5.5f)
                {
                    VfxFactory.SwirlBurst(transform.position + Vector3.up * Rig.Height * 0.5f, VfxFactory.ElementColor(Def.Element));
                    Despawned?.Invoke(this);
                    Destroy(gameObject);
                }
                return;
            }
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
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), (IsBoss ? 220f : 540f) * Time.deltaTime);
        }
    }
}
