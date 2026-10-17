using System.Collections;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Rank decides fights: an F-rank tamer and dragon must not be able to calm an A-rank creature with real
    /// combat (no injected damage), while the same team at rank A calms it normally.
    /// </summary>
    public partial class AutoTest
    {
        [AutoTestStep(5)]
        IEnumerator RankGapTest()
        {
            var baseDef = GameData.Enemies["shroomling"];
            var def = JsonUtility.FromJson<EnemyDef>(JsonUtility.ToJson(baseDef));
            def.id = "test_shroomling_a";
            def.displayName = "Ancient Shroomling";
            def.rank = "A";
            def.respawnSeconds = 99999f;
            def.drops = new DropDef[0];
            GameData.Enemies[def.id] = def;
            Rank home = _s.Progress.Rank;

            // F team against an A creature, real combat only.
            var (fCalmed, fHpLeft, fDealt, fTaken) = default((bool, float, int, int));
            yield return FightOnce(def, 15f, r => (fCalmed, fHpLeft, fDealt, fTaken) = r);
            Check("Rank decides fights: an F-rank team cannot calm an A-rank creature", !fCalmed && fHpLeft > 0.85f,
                $"creature HP left {fHpLeft * 100f:0}%, team dealt {fDealt}, took {fTaken}");
            Check("An A-rank creature hits an F-rank team very hard", fTaken >= _s.PlayerC.MaxHp, $"{fTaken} damage taken (tamer max HP {_s.PlayerC.MaxHp})");
            yield return WaitFaintOver();

            // The same team at rank A wins the same fight.
            SetTestRank(Rank.A);
            var (aCalmed, aHpLeft, aDealt, aTaken) = default((bool, float, int, int));
            yield return FightOnce(def, 40f, r => (aCalmed, aHpLeft, aDealt, aTaken) = r);
            Check("At equal rank (A vs A) the fight is winnable with real combat", aCalmed, $"creature HP left {aHpLeft * 100f:0}%, team dealt {aDealt}, took {aTaken}");
            yield return WaitFaintOver();
            SetTestRank(home);
            GameData.Enemies.Remove(def.id);
            yield return Wait(0.5f);
        }

        IEnumerator WaitFaintOver()
        {
            float t = 0f;
            while (_s.Fainting && t < 12f) { t += Time.deltaTime; yield return null; }
            yield return Wait(0.3f);
            _s.Sim.Revive(_s.PlayerC, 1f);
            _s.Sim.Revive(_s.DragonC, 1f);
            _s.Dragon.SetExhausted(false);
        }

        /// <summary>One real fight in the glade: the tamer keeps casting, the dragon uses its skill. No injected damage.</summary>
        IEnumerator FightOnce(EnemyDef def, float seconds, System.Action<(bool calmed, float hpLeft, int dealt, int taken)> done)
        {
            _s.Sim.Revive(_s.PlayerC, 1f);
            _s.Sim.Revive(_s.DragonC, 1f);
            _s.Dragon.SetExhausted(false);
            Vector3 spot = MotherIslandLayout.GladeCenter + new Vector3(6f, 0, 7f);
            var e = _s.SpawnEnemy(def, IslandBuilder.OnGround(spot), MotherIslandLayout.ZoneId, "glade");
            e.IsSummon = true;   // no respawn
            Teleport(spot + new Vector3(-5f, 0, -1f), 80f);
            yield return Wait(0.5f);
            int dealt = 0, taken = 0;
            System.Action<DamageEvent> count = ev =>
            {
                if (ev.Target == e.Combatant) dealt += ev.Amount;
                if (ev.Target == _s.PlayerC || ev.Target == _s.DragonC) taken += ev.Amount;
            };
            _s.Sim.Damaged += count;
            int calmed0 = _calmed;
            float t = 0f;
            while (t < seconds && _calmed == calmed0 && e != null && e.Combatant != null && e.Combatant.Alive)
            {
                t += Time.deltaTime;
                if (!_s.Fainting)
                {
                    if (_s.Target != e.Combatant) _s.SetTarget(e.Combatant);
                    Vector3 to = e.transform.position - _s.Player.transform.position; to.y = 0;
                    _in.ScriptedCommands.Move = to.magnitude > 7f ? new Vector2(to.x, to.z).normalized : to.magnitude < 3.5f ? -new Vector2(to.x, to.z).normalized : Vector2.zero;
                    if (Mathf.Repeat(t, 1.1f) < Time.deltaTime) _in.ScriptedCommands.SparkBolt = true;
                    if (Mathf.Repeat(t + 0.5f, 1.4f) < Time.deltaTime) _in.ScriptedCommands.DragonSkill = true;
                }
                yield return null;
            }
            _in.ScriptedCommands.Move = Vector2.zero;
            _s.Sim.Damaged -= count;
            bool calmed = _calmed > calmed0;
            float hpLeft = e != null && e.Combatant != null ? e.Combatant.HpFraction : 0f;
            if (e != null && !calmed) { _s.Sim.Unregister(e.Combatant); _s.Enemies.Remove(e); Destroy(e.gameObject); }
            done((calmed, hpLeft, dealt, taken));
            yield return Wait(calmed ? 2.6f : 0.3f);
        }
    }
}
