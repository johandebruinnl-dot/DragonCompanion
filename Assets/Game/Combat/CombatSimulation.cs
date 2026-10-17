using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    public enum Faction { Player, Enemy, Neutral }

    public enum CastResult { Ok, Dead, Busy, Cooldown, NoMana, NoStamina, OutOfRange, InvalidTarget, UnknownAbility }

    /// <summary>Authoritative combat state for one participant. Presentation reads it; it never reads presentation.</summary>
    public class Combatant
    {
        public int Id;
        public string Name;
        public string DefId;
        public Faction Faction;
        public ElementId Element;
        public Rank Rank;
        public int MaxHp, Hp;
        public int Power, Defense;
        public float MaxMana, Mana;
        public float MaxStamina, Stamina;
        public Vector3 Position;
        public float Radius = 0.45f;
        public float InvulnerableUntil;
        public float LastCombatTime = -999f;
        public float HpRegenPerSecond = 3f;
        public float ManaRegenPerSecond = 3f;
        public float StaminaRegenPerSecond = 22f;
        public bool Exhausted;                  // dragon at 0 HP: tired, not dead
        public float RegenCarry;
        public int ShieldHp;                    // absorbs damage first (Shield abilities, boss phases)
        public float ShieldUntil;
        public float ShieldReflect;             // fraction of absorbed damage sent back
        public Vector3 Facing = Vector3.forward;
        public float DamageTakenMultiplier = 1f; // research guard variants (passive)
        public float ReflectFraction;           // research guard variants: part of each hit sent back
        public readonly Dictionary<string, float> CooldownEnds = new Dictionary<string, float>();
        public ActiveCast Casting;
        public Combatant LastAttacker;
        public object Owner;

        public bool Alive => Hp > 0 && !Exhausted;
        public float HpFraction => MaxHp > 0 ? (float)Hp / MaxHp : 0f;
    }

    public class ActiveCast
    {
        public AbilityDef Ability;
        public Combatant Target;
        public Vector3 Point;
        public Vector3 Origin;
        public Vector3 Dir = Vector3.forward;      // cone / line direction (flat, normalised)
        public List<Vector3> Points;               // MultiArea circles
        public float ResolveAt;
        public float StartedAt;
    }

    public enum TelegraphShape { Circle, Cone, Line }

    /// <summary>A ground warning for one area of an attack (multi-area attacks raise several).</summary>
    public struct Telegraph
    {
        public Combatant Caster;
        public AbilityDef Ability;
        public TelegraphShape Shape;
        public Vector3 Origin;      // circle centre, or cone / line start
        public Vector3 Dir;
        public float Radius;        // circle radius, or cone / line length
        public float Width;         // line width, or cone opening angle (degrees)
        public float Duration;
        public bool FollowCaster;
    }

    public class Projectile
    {
        public int Id;
        public Combatant Caster;
        public Combatant Target;
        public AbilityDef Ability;
        public ElementId Element;
        public Vector3 Position;
        public Vector3 LastTargetPos;
        public float Speed;
        public bool Done;
    }

    public struct DamageEvent
    {
        public Combatant Attacker;
        public Combatant Target;
        public AbilityDef Ability;
        public int Amount;
        public float Multiplier;
        public ElementId Element;
        public bool Absorbed;
        public int Shielded;        // damage soaked by a shield
    }

    /// <summary>
    /// Frame-rate independent combat model (fixed tick). Handles casting/windups, cooldowns, mana, projectiles,
    /// area telegraphs, elemental multipliers, healing, defeat and out-of-combat regeneration.
    /// </summary>
    public class CombatSimulation
    {
        public const float TickRate = 30f;
        public float Time { get; private set; }

        readonly List<Combatant> _combatants = new List<Combatant>();
        readonly List<Projectile> _projectiles = new List<Projectile>();
        readonly System.Random _rng;
        readonly ElementMatrix _matrix;
        readonly Func<string, AbilityDef> _abilityLookup;
        int _nextId = 1;
        float _accumulator;

        public float OutOfCombatDelay = 4f;
        /// <summary>
        /// Stat multiplier per rank (ranks.json: doubles each rank). Defence is divided by the attacker's multiplier,
        /// so equal ranks fight exactly like two rank-F combatants while a lower rank barely scratches a higher one.
        /// Heals scale with the healer's rank. Defaults to 1 (no rank effect) for tests and tools.
        /// </summary>
        public Func<Rank, float> RankMultiplier = r => 1f;

        public event Action<Combatant, ActiveCast> CastStarted;
        public event Action<Combatant, ActiveCast> CastResolved;
        public event Action<Combatant, AbilityDef, Vector3, float, float> TelegraphStarted; // caster, ability, point, radius, duration
        public event Action<Projectile> ProjectileSpawned;
        public event Action<Projectile, bool> ProjectileEnded;                              // projectile, hit
        public event Action<DamageEvent> Damaged;
        public event Action<Combatant, Combatant, int> Healed;                               // healer, target, amount
        public event Action<Combatant, Combatant> Defeated;                                  // victim, attacker
        public event Action<Telegraph> ShapeTelegraphed;                                     // cones, lines, multi-area circles
        public event Action<Combatant, AbilityDef> SummonRequested;                          // caster, ability (session spawns the adds)
        public event Action<Combatant, Vector3, float> KnockedBack;                          // target, from, distance
        public event Action<Combatant, int> ShieldRaised;                                    // caster, shield hp

        public IReadOnlyList<Combatant> Combatants => _combatants;
        public IReadOnlyList<Projectile> Projectiles => _projectiles;

        public CombatSimulation(ElementMatrix matrix, Func<string, AbilityDef> abilityLookup, int seed = 12345)
        {
            _matrix = matrix ?? new ElementMatrix();
            _abilityLookup = abilityLookup;
            _rng = new System.Random(seed);
        }

        public Combatant Register(string name, Faction faction, ElementId element, Rank rank, StatBlock stats, object owner = null, string defId = null)
        {
            var c = new Combatant
            {
                Id = _nextId++, Name = name, DefId = defId, Faction = faction, Element = element, Rank = rank,
                MaxHp = stats.health, Hp = stats.health, Power = stats.power, Defense = stats.defense,
                MaxMana = stats.mana, Mana = stats.mana, MaxStamina = stats.stamina, Stamina = stats.stamina,
                Owner = owner
            };
            _combatants.Add(c);
            return c;
        }

        public void Unregister(Combatant c)
        {
            if (c == null) return;
            _combatants.Remove(c);
            foreach (var other in _combatants) if (other.LastAttacker == c) other.LastAttacker = null;
            foreach (var p in _projectiles) if (p.Target == c || p.Caster == c) p.Done = true;
        }

        public static bool Hostile(Combatant a, Combatant b)
            => a != null && b != null && a.Faction != b.Faction && a.Faction != Faction.Neutral && b.Faction != Faction.Neutral;

        public bool InCombat(Combatant c) => Time - c.LastCombatTime < OutOfCombatDelay;

        public float CooldownRemaining(Combatant c, string abilityId)
            => c.CooldownEnds.TryGetValue(abilityId, out float end) ? Mathf.Max(0f, end - Time) : 0f;

        public ElementId ResolveElement(AbilityDef a, Combatant caster)
            => string.Equals(a.element, "Caster", StringComparison.OrdinalIgnoreCase) ? caster.Element : a.Element;

        /// <summary>Validates and begins a cast. Cooldown and costs are committed immediately.</summary>
        public CastResult TryCast(Combatant caster, string abilityId, Combatant target = null, Vector3? point = null)
        {
            var a = _abilityLookup?.Invoke(abilityId);
            if (a == null) return CastResult.UnknownAbility;
            if (caster == null || !caster.Alive) return CastResult.Dead;
            if (caster.Casting != null) return CastResult.Busy;
            if (CooldownRemaining(caster, a.id) > 0f) return CastResult.Cooldown;
            if (caster.Mana < a.manaCost) return CastResult.NoMana;
            if (caster.Stamina < a.staminaCost) return CastResult.NoStamina;

            var kind = a.Kind;
            bool aimed = kind == AbilityKind.AreaAtTarget || kind == AbilityKind.Cone || kind == AbilityKind.Line || kind == AbilityKind.MultiArea;
            bool needsTarget = kind == AbilityKind.Melee || kind == AbilityKind.Projectile || (aimed && !point.HasValue);
            if (needsTarget)
            {
                if (target == null || !target.Alive || !Hostile(caster, target)) return CastResult.InvalidTarget;
                float reach = a.range + target.Radius + caster.Radius;
                if (FlatDistance(caster.Position, target.Position) > reach) return CastResult.OutOfRange;
            }

            caster.Mana -= a.manaCost;
            caster.Stamina -= a.staminaCost;
            caster.CooldownEnds[a.id] = Time + a.cooldown;
            var cast = new ActiveCast
            {
                Ability = a, Target = target, StartedAt = Time, ResolveAt = Time + a.windup,
                Point = point ?? (target != null ? target.Position : caster.Position),
                Origin = caster.Position
            };
            Vector3 aim = cast.Point - caster.Position; aim.y = 0f;
            cast.Dir = aim.sqrMagnitude > 0.0001f ? aim.normalized : (caster.Facing.sqrMagnitude > 0.0001f ? caster.Facing.normalized : Vector3.forward);
            caster.Facing = cast.Dir;
            caster.Casting = cast;
            if (kind != AbilityKind.Heal && kind != AbilityKind.Shield) MarkCombat(caster);
            CastStarted?.Invoke(caster, cast);
            switch (kind)
            {
                case AbilityKind.AreaAroundSelf:
                case AbilityKind.Knockback:
                    TelegraphStarted?.Invoke(caster, a, caster.Position, a.radius, a.windup);
                    break;
                case AbilityKind.AreaAtTarget:
                    TelegraphStarted?.Invoke(caster, a, cast.Point, a.radius, a.windup);
                    break;
                case AbilityKind.Cone:
                    ShapeTelegraphed?.Invoke(new Telegraph { Caster = caster, Ability = a, Shape = TelegraphShape.Cone, Origin = caster.Position, Dir = cast.Dir, Radius = a.range, Width = a.angle, Duration = a.windup });
                    break;
                case AbilityKind.Line:
                    ShapeTelegraphed?.Invoke(new Telegraph { Caster = caster, Ability = a, Shape = TelegraphShape.Line, Origin = caster.Position, Dir = cast.Dir, Radius = a.range, Width = a.width, Duration = a.windup });
                    break;
                case AbilityKind.MultiArea:
                    cast.Points = new List<Vector3>();
                    for (int i = 0; i < Mathf.Max(1, a.count); i++)
                    {
                        Vector3 p = cast.Point;
                        if (i > 0)
                        {
                            float ang = (float)_rng.NextDouble() * Mathf.PI * 2f;
                            float r = Mathf.Sqrt((float)_rng.NextDouble()) * a.spread;
                            p += new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                        }
                        cast.Points.Add(p);
                        ShapeTelegraphed?.Invoke(new Telegraph { Caster = caster, Ability = a, Shape = TelegraphShape.Circle, Origin = p, Radius = a.radius, Duration = a.windup });
                    }
                    break;
            }
            return CastResult.Ok;
        }

        /// <summary>Cancels a cast in progress (e.g. the caster was interrupted). Cooldown stays committed.</summary>
        public void Interrupt(Combatant c) { if (c != null) c.Casting = null; }

        /// <summary>Advance by real elapsed time; internally steps at a fixed rate.</summary>
        public void Advance(float deltaTime)
        {
            _accumulator += Mathf.Min(deltaTime, 0.25f);
            float step = 1f / TickRate;
            while (_accumulator >= step)
            {
                _accumulator -= step;
                Step(step);
            }
        }

        public void Step(float dt)
        {
            Time += dt;
            // Resolve finished casts. Copy because resolution can unregister / defeat.
            for (int i = 0; i < _combatants.Count; i++)
            {
                var c = _combatants[i];
                if (c.Casting == null) continue;
                if (!c.Alive) { c.Casting = null; continue; }
                if (Time + 1e-5f >= c.Casting.ResolveAt)
                {
                    var cast = c.Casting;
                    c.Casting = null;
                    Resolve(c, cast);
                }
            }
            StepProjectiles(dt);
            Regenerate(dt);
        }

        void Resolve(Combatant caster, ActiveCast cast)
        {
            var a = cast.Ability;
            CastResolved?.Invoke(caster, cast);
            if (a.healOnCast > 0)
                foreach (var t in _combatants.ToArray())
                    if (t.Faction == caster.Faction && (t.Hp > 0 || t.Exhausted) && FlatDistance(t.Position, caster.Position) <= 3f) Heal(caster, t, Mathf.RoundToInt(a.healOnCast * RankMultiplier(caster.Rank)));
            switch (a.Kind)
            {
                case AbilityKind.Melee:
                    if (cast.Target != null && cast.Target.Alive &&
                        FlatDistance(caster.Position, cast.Target.Position) <= a.range + cast.Target.Radius + caster.Radius + 0.6f)
                        ApplyDamage(caster, cast.Target, a);
                    break;
                case AbilityKind.Projectile:
                    if (cast.Target != null && cast.Target.Alive)
                    {
                        var p = new Projectile
                        {
                            Id = _nextId++, Caster = caster, Target = cast.Target, Ability = a, Element = ResolveElement(a, caster),
                            Position = caster.Position + Vector3.up * 0.5f, LastTargetPos = cast.Target.Position,
                            Speed = Mathf.Max(1f, a.projectileSpeed)
                        };
                        _projectiles.Add(p);
                        ProjectileSpawned?.Invoke(p);
                    }
                    break;
                case AbilityKind.AreaAtTarget:
                    DamageArea(caster, a, cast.Point, a.radius);
                    break;
                case AbilityKind.AreaAroundSelf:
                    DamageArea(caster, a, caster.Position, a.radius);
                    break;
                case AbilityKind.Heal:
                    foreach (var t in _combatants.ToArray())
                    {
                        if (t.Faction != caster.Faction || t.Hp <= 0 && !t.Exhausted) continue;
                        if (FlatDistance(t.Position, caster.Position) > a.radius) continue;
                        Heal(caster, t, Mathf.RoundToInt(a.power * RankMultiplier(caster.Rank)));
                    }
                    break;
                case AbilityKind.Shield:
                    caster.ShieldHp = Mathf.Max(caster.ShieldHp, Mathf.RoundToInt(a.power * caster.Power / 10f));
                    caster.ShieldUntil = Time + Mathf.Max(0.5f, a.duration);
                    caster.ShieldReflect = a.reflect;
                    ShieldRaised?.Invoke(caster, caster.ShieldHp);
                    break;
                case AbilityKind.Cone:
                {
                    float cos = Mathf.Cos(a.angle * 0.5f * Mathf.Deg2Rad);
                    foreach (var t in _combatants.ToArray())
                    {
                        if (!t.Alive || !Hostile(caster, t)) continue;
                        Vector3 d = t.Position - caster.Position; d.y = 0f;
                        float dist = d.magnitude;
                        if (dist > a.range + t.Radius) continue;
                        if (dist > 0.3f && Vector3.Dot(d / dist, cast.Dir) < cos) continue;
                        ApplyDamage(caster, t, a);
                    }
                    break;
                }
                case AbilityKind.Line:
                    foreach (var t in _combatants.ToArray())
                    {
                        if (!t.Alive || !Hostile(caster, t)) continue;
                        Vector3 d = t.Position - cast.Origin; d.y = 0f;
                        float along = Vector3.Dot(d, cast.Dir);
                        if (along < -t.Radius || along > a.range + t.Radius) continue;
                        float side = (d - cast.Dir * along).magnitude;
                        if (side <= a.width * 0.5f + t.Radius * 0.5f) ApplyDamage(caster, t, a);
                    }
                    break;
                case AbilityKind.MultiArea:
                    var hit = new HashSet<Combatant>();
                    if (cast.Points != null)
                        foreach (var p in cast.Points)
                            foreach (var t in _combatants.ToArray())
                            {
                                if (!t.Alive || !Hostile(caster, t) || hit.Contains(t)) continue;
                                if (FlatDistance(t.Position, p) <= a.radius + t.Radius * 0.5f) { hit.Add(t); ApplyDamage(caster, t, a); }
                            }
                    break;
                case AbilityKind.Summon:
                    SummonRequested?.Invoke(caster, a);
                    break;
                case AbilityKind.Knockback:
                    foreach (var t in _combatants.ToArray())
                    {
                        if (!t.Alive || !Hostile(caster, t)) continue;
                        if (FlatDistance(t.Position, caster.Position) > a.radius + t.Radius * 0.5f) continue;
                        ApplyDamage(caster, t, a);
                        KnockedBack?.Invoke(t, caster.Position, a.knockback);
                    }
                    break;
            }
        }

        void DamageArea(Combatant caster, AbilityDef a, Vector3 center, float radius)
        {
            foreach (var t in _combatants.ToArray())
            {
                if (!t.Alive || !Hostile(caster, t)) continue;
                if (FlatDistance(t.Position, center) <= radius + t.Radius * 0.5f) ApplyDamage(caster, t, a);
            }
        }

        void StepProjectiles(float dt)
        {
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                var p = _projectiles[i];
                if (p.Done) { _projectiles.RemoveAt(i); ProjectileEnded?.Invoke(p, false); continue; }
                Vector3 targetPos = p.Target != null && p.Target.Alive ? p.Target.Position + Vector3.up * 0.4f : p.LastTargetPos;
                if (p.Target != null && p.Target.Alive) p.LastTargetPos = targetPos;
                Vector3 to = targetPos - p.Position;
                float dist = to.magnitude;
                float move = p.Speed * dt;
                float hitDist = (p.Target != null ? p.Target.Radius : 0.4f) + 0.15f;
                if (dist <= move + hitDist)
                {
                    p.Position = targetPos;
                    p.Done = true;
                    bool hit = p.Target != null && p.Target.Alive;
                    if (hit)
                    {
                        ApplyDamage(p.Caster, p.Target, p.Ability);
                        // Splash for larger projectiles.
                        if (p.Ability.radius >= 1f)
                            foreach (var t in _combatants.ToArray())
                                if (t != p.Target && t.Alive && Hostile(p.Caster, t) && FlatDistance(t.Position, p.Target.Position) <= p.Ability.radius)
                                    ApplyDamage(p.Caster, t, p.Ability, 0.5f);
                    }
                    _projectiles.RemoveAt(i);
                    ProjectileEnded?.Invoke(p, hit);
                }
                else
                {
                    p.Position += to / dist * move;
                }
            }
        }

        public int ComputeDamage(Combatant attacker, Combatant target, AbilityDef a, float scale, out float multiplier)
        {
            ElementId el = ResolveElement(a, attacker);
            multiplier = _matrix.Get(el, target.Element);
            float variance = 0.92f + (float)_rng.NextDouble() * 0.16f;
            float raw = a.power * (attacker.Power / 10f) * multiplier * variance * scale;
            float attackerRank = Mathf.Max(0.01f, RankMultiplier(attacker.Rank));
            float mitigated = raw * (100f / (100f + target.Defense * 5f / attackerRank));
            return Mathf.Max(1, Mathf.RoundToInt(mitigated));
        }

        public void ApplyDamage(Combatant attacker, Combatant target, AbilityDef a, float scale = 1f)
        {
            if (target == null || !target.Alive) return;
            MarkCombat(attacker);
            MarkCombat(target);
            if (Time < target.InvulnerableUntil)
            {
                Damaged?.Invoke(new DamageEvent { Attacker = attacker, Target = target, Ability = a, Amount = 0, Multiplier = 1, Element = ResolveElement(a, attacker), Absorbed = true });
                return;
            }
            int dmg = ComputeDamage(attacker, target, a, scale, out float mult);
            int absorbed = 0;
            if (target.ShieldHp > 0 && Time < target.ShieldUntil)
            {
                absorbed = Mathf.Min(target.ShieldHp, dmg);
                target.ShieldHp -= absorbed;
                dmg -= absorbed;
                if (target.ShieldReflect > 0f && attacker != null && attacker.Alive && absorbed > 0)
                {
                    int back = Mathf.Max(1, Mathf.RoundToInt(absorbed * target.ShieldReflect));
                    attacker.Hp = Mathf.Max(1, attacker.Hp - back);
                    Damaged?.Invoke(new DamageEvent { Attacker = target, Target = attacker, Ability = a, Amount = back, Multiplier = 1f, Element = target.Element });
                }
            }
            else if (target.ShieldHp > 0) target.ShieldHp = 0;
            if (target.DamageTakenMultiplier != 1f && dmg > 0) dmg = Mathf.Max(1, Mathf.RoundToInt(dmg * target.DamageTakenMultiplier));
            if (target.ReflectFraction > 0f && dmg > 0 && attacker != null && attacker != target && attacker.Alive)
            {
                int back = Mathf.Max(1, Mathf.RoundToInt(dmg * target.ReflectFraction));
                attacker.Hp = Mathf.Max(1, attacker.Hp - back);
                Damaged?.Invoke(new DamageEvent { Attacker = target, Target = attacker, Ability = a, Amount = back, Multiplier = 1f, Element = target.Element });
            }
            target.Hp = Mathf.Max(0, target.Hp - dmg);
            target.LastAttacker = attacker;
            Damaged?.Invoke(new DamageEvent { Attacker = attacker, Target = target, Ability = a, Amount = dmg, Multiplier = mult, Element = ResolveElement(a, attacker), Absorbed = dmg == 0 && absorbed > 0, Shielded = absorbed });
            if (a.healOnHit > 0f && attacker != null && attacker.Alive && dmg > 0) Heal(attacker, attacker, Mathf.Max(1, Mathf.RoundToInt(dmg * a.healOnHit)));
            if (target.Hp <= 0)
            {
                target.Casting = null;
                Defeated?.Invoke(target, attacker);
            }
        }

        public void Heal(Combatant healer, Combatant target, int amount)
        {
            if (target == null) return;
            if (target.Exhausted) { target.Exhausted = false; }
            int before = target.Hp;
            target.Hp = Mathf.Min(target.MaxHp, target.Hp + amount);
            int healed = target.Hp - before;
            if (healed > 0) Healed?.Invoke(healer, target, healed);
        }

        /// <summary>Restores a defeated/exhausted combatant (respawn, dragon recovery).</summary>
        public void Revive(Combatant c, float hpFraction)
        {
            c.Exhausted = false;
            c.Hp = Mathf.Max(1, Mathf.RoundToInt(c.MaxHp * Mathf.Clamp01(hpFraction)));
            c.Mana = c.MaxMana;
            c.Stamina = c.MaxStamina;
            c.Casting = null;
            c.LastAttacker = null;
            c.ShieldHp = 0;
        }

        public void MarkCombat(Combatant c) { if (c != null) c.LastCombatTime = Time; }

        void Regenerate(float dt)
        {
            foreach (var c in _combatants)
            {
                if (c.Hp <= 0 && !c.Exhausted) continue;
                c.Mana = Mathf.Min(c.MaxMana, c.Mana + c.ManaRegenPerSecond * dt);
                c.Stamina = Mathf.Min(c.MaxStamina, c.Stamina + c.StaminaRegenPerSecond * dt);
                if (!InCombat(c) && !c.Exhausted && c.Hp < c.MaxHp)
                {
                    float add = c.HpRegenPerSecond * dt + c.MaxHp * 0.03f * dt;
                    c.RegenCarry += add;
                    int whole = Mathf.FloorToInt(c.RegenCarry);
                    if (whole > 0) { c.Hp = Mathf.Min(c.MaxHp, c.Hp + whole); c.RegenCarry -= whole; }
                }
            }
        }

        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
