using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Isle guardian behaviour on top of EnemyController: HP-threshold phases (new ability sets, summoned
    /// helpers, shields, arena hazards on a timer), a roar on every phase change and an arena it never leaves.
    /// Children's mode is unchanged: a guardian is calmed, never hurt; calming it records the guardian for
    /// the rank gate (GameSession).
    /// </summary>
    public class BossController : MonoBehaviour
    {
        public EnemyController Enemy;
        public Vector3 ArenaCenter;
        public float ArenaRadius = 13f;
        public int Phase { get; private set; } = -1;
        public int PhaseCount => _phases.Length;
        /// <summary>Raised to spawn helpers: (boss, enemy id, count).</summary>
        public event Action<BossController, string, int> SummonRequested;
        public event Action<BossController, int> PhaseChanged;

        BossPhaseDef[] _phases = new BossPhaseDef[0];
        readonly List<string> _baseAbilities = new List<string>();
        float _hazardTimer;
        float _hazardRetry;

        public static BossController Attach(EnemyController e, Vector3 arenaCenter, float arenaRadius)
        {
            var b = e.gameObject.AddComponent<BossController>();
            b.Enemy = e;
            b.ArenaCenter = arenaCenter;
            b.ArenaRadius = arenaRadius;
            b._phases = e.Def.phases ?? new BossPhaseDef[0];
            Array.Sort(b._phases, (x, y) => y.hpBelow.CompareTo(x.hpBelow));
            b._baseAbilities.AddRange(e.Abilities);
            e.Boss = b;
            e.LeashCenter = arenaCenter;
            e.LeashRadius = arenaRadius + 2f;
            return b;
        }

        /// <summary>Index of the phase that applies at an HP fraction (−1 = none yet). Pure helper for tests.</summary>
        public static int PhaseFor(BossPhaseDef[] phasesSortedDescending, float hpFraction)
        {
            int p = -1;
            for (int i = 0; i < phasesSortedDescending.Length; i++)
                if (hpFraction <= phasesSortedDescending[i].hpBelow + 1e-4f) p = i;
            return p;
        }

        public void ResetPhases()
        {
            Phase = -1;
            Enemy.Abilities.Clear();
            Enemy.Abilities.AddRange(_baseAbilities);
            Enemy.SpeedMultiplier = 1f;
            if (Enemy.Combatant != null) Enemy.Combatant.ShieldHp = 0;
            Enemy.Rig.Aura = Color.clear;
        }

        void Update()
        {
            if (Enemy == null || Enemy.Combatant == null || Enemy.Current == EnemyController.State.Calmed) return;
            if (!Enemy.Engaged) return;
            int want = PhaseFor(_phases, Enemy.Combatant.HpFraction);
            while (want > Phase) Enter(Phase + 1);

            var ph = Phase >= 0 && Phase < _phases.Length ? _phases[Phase] : null;
            if (ph == null || string.IsNullOrEmpty(ph.hazard)) return;
            _hazardTimer -= Time.deltaTime;
            if (_hazardTimer > 0f) return;
            var target = Enemy.Target;
            if (target == null || Enemy.Combatant.Casting != null) { _hazardTimer = 0.4f; return; }
            // Hazards land around whoever the guardian is fighting, inside the arena.
            Vector2 jitter = UnityEngine.Random.insideUnitCircle * 1.5f;
            Vector3 p = target.Position + new Vector3(jitter.x, 0, jitter.y);
            Vector3 d = p - ArenaCenter; d.y = 0;
            if (d.magnitude > ArenaRadius) p = ArenaCenter + d.normalized * ArenaRadius;
            var r = Enemy.Sim.TryCast(Enemy.Combatant, ph.hazard, null, p);
            if (r == CastResult.Cooldown || r == CastResult.Ok) _hazardTimer = Mathf.Max(2f, ph.hazardEvery);
            else _hazardTimer = 0.5f;
        }

        void Enter(int index)
        {
            Phase = index;
            var ph = _phases[index];
            if (ph.abilities != null && ph.abilities.Length > 0)
            {
                Enemy.Abilities.Clear();
                Enemy.Abilities.AddRange(ph.abilities);
            }
            Enemy.SpeedMultiplier = ph.speedMultiplier > 0f ? ph.speedMultiplier : 1f;
            if (ph.shield && Enemy.Combatant != null)
            {
                Enemy.Combatant.ShieldHp = Mathf.Max(1, ph.shieldHp);
                Enemy.Combatant.ShieldUntil = Enemy.Sim.Time + 9999f;
            }
            if (index > 0) Enemy.Rig.PlayRoar();
            Enemy.Rig.Aura = index >= _phases.Length - 1 && _phases.Length > 1 ? VfxFactory.ElementColor(Enemy.Def.Element).WithAlpha(0.35f) : Color.clear;
            _hazardTimer = 3f;
            if (!string.IsNullOrEmpty(ph.summon) && ph.summonCount > 0) SummonRequested?.Invoke(this, ph.summon, ph.summonCount);
            PhaseChanged?.Invoke(this, index);
            GameEvents.RaiseBossPhase(Enemy.Def.id, index, _phases.Length);
            if (index > 0 && !string.IsNullOrEmpty(ph.banner)) GameEvents.RaiseBanner(Enemy.Def.displayName, ph.banner);
        }
    }
}
