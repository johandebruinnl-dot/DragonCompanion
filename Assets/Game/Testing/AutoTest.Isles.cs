using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Generic elemental-isle test, run for every isle in Resources/Data/Isles (or the ones passed with
    /// -isles a,b): travel through the portal → arrival and build time → fog reveals as you walk → save/load on
    /// the isle → meet the guide → calm one of each creature (close-up shots) → a barrier opens when its rule
    /// is met → the guardian goes through its phases (summons included) → calming it records the guardian →
    /// performance sample → travel home.
    /// </summary>
    /// <summary>
    /// Marks an extra autotest step in another AutoTest partial file (Mother Island districts, rifts, research…).
    /// Steps run after the isle tests, ordered by <see cref="Order"/>, while the player is on Mother Island.
    /// </summary>
    [System.AttributeUsage(System.AttributeTargets.Method)]
    public class AutoTestStepAttribute : System.Attribute
    {
        public readonly int Order;
        public AutoTestStepAttribute(int order = 0) { Order = order; }
    }

    public partial class AutoTest
    {
        IEnumerator ExtraSteps()
        {
            var steps = typeof(AutoTest).GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
                .Select(m => (m, a: (AutoTestStepAttribute)System.Attribute.GetCustomAttribute(m, typeof(AutoTestStepAttribute))))
                .Where(x => x.a != null && x.m.ReturnType == typeof(IEnumerator) && x.m.GetParameters().Length == 0)
                .OrderBy(x => x.a.Order).ThenBy(x => x.m.Name).ToList();
            foreach (var (m, _) in steps)
            {
                Debug.Log("[AutoTest] step " + m.Name);
                if (_s.ZoneId != MotherIslandLayout.ZoneId) { _s.Travel(MotherIslandLayout.ZoneId); yield return WaitTravel(); }
                yield return (IEnumerator)m.Invoke(this, null);
            }
        }

        IEnumerator IsleTests()
        {
            string only = GameBootstrap.Arg("-isles");
            var wanted = string.IsNullOrEmpty(only) ? null : new HashSet<string>(only.Split(','));
            Check("Isle data loaded (Resources/Data/Isles)", GameData.IsleOrder.Count > 0, GameData.IsleOrder.Count + " isle(s)");
            Check("The tutorial's last step leads to the portal quest", _s.Quests.Get("q_portal") != null && _s.Quests.Get("q_portal").State == QuestState.Active,
                _s.Quests.Get("q_portal")?.State.ToString());
            foreach (var isle in GameData.IsleOrder)
            {
                if (wanted != null && !wanted.Contains(isle.id)) continue;
                yield return IsleTest(isle);
            }
            _s.SetExplorerMode(false);
        }

        /// <summary>Test helper: sets the team's rank (keeps XP, wins, studies and guardians) and rescales stats.</summary>
        void SetTestRank(Rank r)
        {
            var p = _s.Progress;
            p.Restore(r, p.Xp, p.SameRankWins, new List<string>(p.CompletedResearch), new List<string>(p.DefeatedGuardians));
            _s.ApplyRankStats();
            _s.Sim.Revive(_s.PlayerC, 1f);
            _s.Sim.Revive(_s.DragonC, 1f);
        }

        IEnumerator WaitTravel(float timeout = 30f)
        {
            float t = 0f;
            yield return null;
            while (_s.Travelling && t < timeout) { t += Time.unscaledDeltaTime; yield return null; }
            yield return Wait(0.8f);
        }

        void TeleportWorld(Vector3 p, float yaw)
        {
            _s.Player.Teleport(_s.CurrentIsle != null ? _s.CurrentIsle.Shape.OnGround(p) : IslandBuilder.OnGround(p), yaw);
            _s.Cam.SnapTo(_s.Player.transform.position);
            _s.Dragon.RecoverToPlayer(false);
        }

        IEnumerator IsleTest(IsleDef isle)
        {
            string tag = isle.id;
            // Isles above rank F are reviewed in explorer mode; Forest Isle must open by the real rules.
            // Rank decides fights, so the test team visits each isle at that isle's own rank (restored afterwards).
            Rank homeRank = _s.Progress.Rank;
            int homeStage = _s.Evolution.Stage;   // the save/load step re-advances the life stage to the isle's rank
            if (isle.MinRank > homeRank) SetTestRank(isle.MinRank);
            bool explorer = !string.IsNullOrEmpty(isle.unlockQuest) && _s.Quests.Get(isle.unlockQuest)?.State != QuestState.Completed;
            _s.SetExplorerMode(explorer);

            // ---- travel from Mother Island through the waystone portal
            var way = _s.MotherPortals["waystone"];
            TeleportWorld(way.Front + way.Root.transform.forward * 1.2f, way.Root.transform.eulerAngles.y + 180f);
            yield return Wait(0.6f);
            if (isle == GameData.IsleOrder[0])
            {
                _in.ScriptedCommands.Interact = true;
                yield return Wait(0.8f);
                Check("Waystone opens the portal panel", _boot.Ui.Panels.Current == PanelId.Portal);
                yield return Shot("30_portal_panel");
                _boot.Ui.Panels.CloseAll();
                yield return Shot("31_waystone");
            }
            bool started = _s.Travel(isle.id);
            // Explorer mode only lets the trip through: the isle builds with its barriers closed, so the unlock
            // stage below is tested on every isle (the barrier step turns it back on if the quest can't open one).
            if (explorer) _s.SetExplorerMode(false);
            yield return WaitTravel();
            Check($"[{tag}] travel builds the isle and arrives", started && _s.ZoneId == isle.id && _s.CurrentIsle != null && IslandBuilder.InsideIsland(_s.Player.transform.position, 0f),
                $"zone {_s.ZoneId}, build {_s.LastBuildSeconds:0.00}s");
            if (_s.CurrentIsle == null) yield break;
            Metric($"{tag}_build_seconds", _s.LastBuildSeconds.ToString("0.00"));
            foreach (var g in isle.gather)
            {
                int placed = _s.CurrentIsle.Gatherables.Count(n => n != null && n.ItemId == g.item);
                Check($"[{tag}] gather nodes placed: {g.item}", placed >= Mathf.Max(1, g.count - 1), $"{placed}/{g.count}");
            }
            Check($"[{tag}] isle builds behind the fade in under 3 s (PC)", _s.LastBuildSeconds < 3f, _s.LastBuildSeconds.ToString("0.00") + " s");
            Check($"[{tag}] discovery recorded", _s.HasDiscovered(isle.id));
            Check($"[{tag}] NavMesh covers the arrival plaza", UnityEngine.AI.NavMesh.SamplePosition(_s.CurrentIsle.Arrival, out _, 1.5f, UnityEngine.AI.NavMesh.AllAreas));
            var tracked = _s.Quests.Tracked;
            Check($"[{tag}] the quest tracker follows this isle's quest on arrival", tracked == null || tracked.Def.zone == isle.id ||
                !_s.Quests.All.Any(q => q.IsOpen && q.Def.zone == isle.id), tracked != null ? tracked.Def.title : "no open quest");
            yield return Wait(1.5f);
            yield return Shot($"32_{tag}_arrival");

            // ---- fog of war
            float f0 = _s.Fog.ExploredFraction(isle.id);
            var shape = _s.CurrentIsle.Shape;
            foreach (var a in isle.areas)
            {
                TeleportWorld(shape.LocalToWorld(a.x, a.z), 0f);
                yield return Wait(0.5f);
            }
            float f1 = _s.Fog.ExploredFraction(isle.id);
            Check($"[{tag}] fog of war clears where you walk", f1 > f0 + 0.05f, $"{f0 * 100f:0}% → {f1 * 100f:0}%");
            TeleportWorld(_s.CurrentIsle.Arrival, isle.arrival.yaw);
            yield return Wait(0.5f);
            _boot.Ui.Panels.Open(PanelId.Map);
            yield return Wait(1.2f);
            yield return Shot($"33_{tag}_map_fog");
            _boot.Ui.Panels.CloseAll();

            // ---- save and load while on the isle
            _s.SaveNow();
            var loaded = _s.Saves.Load();
            if (loaded != null)
            {
                _s.Continue(loaded);
                _boot.Ui.SetGameplayVisible(true);
                yield return Wait(1.5f);
                Check($"[{tag}] save → load keeps the isle, position and explored fog", _s.ZoneId == isle.id && _s.CurrentIsle != null && _s.Fog.ExploredFraction(isle.id) >= f1 - 0.001f,
                    $"zone {_s.ZoneId}, fog {_s.Fog.ExploredFraction(isle.id) * 100f:0}%");
            }
            else Check($"[{tag}] save → load on the isle", false, "no save");
            if (_s.CurrentIsle == null) yield break;
            shape = _s.CurrentIsle.Shape;

            // ---- meet the guide (first story step)
            foreach (var n in isle.npcs)
            {
                if (!_s.Npcs.TryGetValue(n.npc, out var npc) || npc == null) continue;
                TeleportWorld(npc.transform.position + npc.transform.forward * 1.6f, npc.transform.eulerAngles.y + 180f);
                yield return Wait(0.5f);
                _s.TalkTo(n.npc);
                yield return Wait(0.6f);
                if (_s.Dialogue.Active) yield return Shot($"34_{tag}_guide");
                yield return FinishDialogues();
                yield return Wait(0.4f);
                yield return FinishDialogues();
                break;
            }
            var next = _s.Quests.Tracked;
            Check($"[{tag}] after the guide, the tracker stays on this isle's quests", next == null || next.Def.zone == isle.id ||
                !_s.Quests.All.Any(q => q.IsOpen && q.Def.zone == isle.id), next != null ? next.Def.title : "no open quest");

            // ---- calm one of each creature
            var kinds = new List<string>();
            foreach (var a in isle.areas) foreach (var sp in a.spawns) if (!kinds.Contains(sp.enemy)) kinds.Add(sp.enemy);
            int calmedKinds = 0;
            foreach (var kind in kinds)
            {
                EnemyController e = null;
                foreach (var x in _s.Enemies) if (x != null && x.ZoneId == isle.id && x.Def.id == kind && x.Combatant != null && x.Combatant.Alive) { e = x; break; }
                if (e == null) { Check($"[{tag}] creature {kind} spawned", false); continue; }
                // Stand to the creature's side so the close-up camera (in front of it) has a clear view.
                Vector3 side = e.transform.position + e.transform.right * (3.2f + e.Rig.Radius);
                TeleportWorld(side, e.transform.eulerAngles.y - 90f);
                _s.Cam.SetOverride(e.transform.position + Vector3.up * Mathf.Max(0.35f, e.Rig.Height * 0.45f), Mathf.Max(2.6f, e.Rig.Height * 3.0f), 12f, e.transform.eulerAngles.y + 180f, 0f);
                yield return Wait(0.8f);
                yield return Shot($"35_{tag}_creature_{kind}");
                _s.Cam.ClearOverride();
                _s.SetTarget(e.Combatant);
                int before = _calmed;
                float t = 0f;
                while (_calmed == before && t < 25f)
                {
                    t += Time.deltaTime;
                    if (e != null && e.Combatant != null && e.Combatant.Alive)
                    {
                        if (_s.Target != e.Combatant) _s.SetTarget(e.Combatant);
                        float d = CombatSimulation.FlatDistance(e.transform.position, _s.Player.transform.position);
                        Vector3 to = e.transform.position - _s.Player.transform.position;
                        _in.ScriptedCommands.Move = d > 7f ? new Vector2(to.x, to.z).normalized : Vector2.zero;
                        if (Mathf.Repeat(t, 1.1f) < Time.deltaTime) _in.ScriptedCommands.SparkBolt = true;
                        if (Mathf.Repeat(t + 0.5f, 1.5f) < Time.deltaTime) _in.ScriptedCommands.DragonSkill = true;
                        // Equal ranks: after a few real exchanges, speed the review up (never used across a rank gap).
                        if (t > 6f && Mathf.Repeat(t, 0.5f) < Time.deltaTime) _s.Sim.ApplyDamage(_s.PlayerC, e.Combatant, GameData.Ability("spark_bolt"), 3f);
                    }
                    if (_s.PlayerC.HpFraction < 0.5f) { _s.Sim.Heal(_s.PlayerC, _s.PlayerC, 40); }
                    yield return null;
                }
                _in.ScriptedCommands.Move = Vector2.zero;
                if (_calmed > before) calmedKinds++;
                yield return Wait(0.6f);
            }
            Check($"[{tag}] one of each creature calmed ({string.Join(", ", kinds)})", calmedKinds == kinds.Count && kinds.Count > 0, $"{calmedKinds}/{kinds.Count}");

            // ---- unlock stages: a barrier opens when its rule is met
            var barrier = _s.CurrentIsle.Barriers.FirstOrDefault(b => !b.Open);
            if (barrier != null)
            {
                TeleportWorld(barrier.Position - barrier.Root.transform.forward * 3.5f, barrier.Root.transform.eulerAngles.y);
                yield return Wait(0.8f);
                yield return Shot($"36_{tag}_barrier_closed");
                bool viaQuest = false;
                string q = barrier.Area.unlock != null ? barrier.Area.unlock.quest : null;
                var qp = _s.Quests.Get(q);
                if (qp != null && qp.State == QuestState.Active)
                {
                    // Finish the unlocking quest for real: gather what it asks for, then hand it in.
                    for (int i = 0; i < qp.Def.objectives.Length; i++)
                    {
                        var o = qp.Def.objectives[i];
                        if (o.Type != ObjectiveType.Gather) continue;
                        foreach (var node in _s.Gatherables.ToArray())
                        {
                            if (qp.Counts[i] >= o.count) break;
                            if (node == null || node.ItemId != o.target || !node.Ready || ZoneRegistry.At(node.transform.position).Id != isle.id) continue;
                            TeleportWorld(node.transform.position + new Vector3(0.9f, 0, -0.9f), -45f);
                            yield return Wait(0.3f);
                            if (_s.FocusInteractable != node.Interactable)
                            {
                                TeleportWorld(node.transform.position + new Vector3(0.5f, 0, -0.5f), -45f);
                                yield return Wait(0.3f);
                            }
                            _in.ScriptedCommands.Interact = true;
                            yield return Wait(1.1f);
                        }
                    }
                    for (int i = 0; i < qp.Def.objectives.Length; i++)
                        if (qp.Counts[i] < qp.Def.objectives[i].count && qp.Def.objectives[i].Type == ObjectiveType.DefeatAny)
                            _s.Quests.Report(ObjectiveType.DefeatAny, qp.Def.objectives[i].target, qp.Def.objectives[i].count);
                    if (qp.State == QuestState.ReadyToTurnIn && _s.Npcs.TryGetValue(qp.Def.turnInNpc, out var giver) && giver != null)
                    {
                        TeleportWorld(giver.transform.position + giver.transform.forward * 1.6f, giver.transform.eulerAngles.y + 180f);
                        yield return Wait(0.4f);
                        _s.TalkTo(giver.Def.id);
                        yield return Wait(0.4f);
                        yield return FinishDialogues();
                        yield return FinishDialogues();
                        viaQuest = qp.State == QuestState.Completed;
                    }
                }
                if (!viaQuest) _s.SetExplorerMode(true);
                float t = 0f;
                while (!barrier.Open && t < 4f) { t += Time.deltaTime; yield return null; }
                Check($"[{tag}] {barrier.Area.displayName} opens when its rule is met ({(viaQuest ? "quest " + q : "explorer mode")})", barrier.Open);
                TeleportWorld(barrier.Position - barrier.Root.transform.forward * 3.5f, barrier.Root.transform.eulerAngles.y);
                yield return Wait(0.8f);
                yield return Shot($"37_{tag}_barrier_open");
                Check($"[{tag}] the opened way is walkable (NavMesh through the barrier)", UnityEngine.AI.NavMesh.SamplePosition(barrier.Position, out _, 1.2f, UnityEngine.AI.NavMesh.AllAreas));
            }

            // ---- height levels: plateau tops are reachable on the NavMesh from the arrival
            if (shape.Plateaus.Count > 0)
            {
                // This checks the ramps, not the unlock stages: open every barrier that is still closed first.
                _s.SetExplorerMode(true);
                yield return Wait(1.5f);
                var top = shape.Plateaus[shape.Plateaus.Count - 1];
                Vector3 topW = shape.OnGroundLocal(top.C.x, top.C.y);
                var path = new UnityEngine.AI.NavMeshPath();
                bool okPath = UnityEngine.AI.NavMesh.SamplePosition(_s.CurrentIsle.Arrival, out var a0, 2f, UnityEngine.AI.NavMesh.AllAreas) &&
                              UnityEngine.AI.NavMesh.SamplePosition(topW, out var a1, 4f, UnityEngine.AI.NavMesh.AllAreas) &&
                              UnityEngine.AI.NavMesh.CalculatePath(a0.position, a1.position, UnityEngine.AI.NavMesh.AllAreas, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
                Check($"[{tag}] highest level ({top.Data.id}, {top.Data.height:0} m up) is reachable by ramps", okPath, path.status.ToString());
                TeleportWorld(shape.LocalToWorld(top.C.x + top.Data.radius * 0.4f, top.C.y - top.Data.radius * 0.6f), 30f);
                yield return Wait(1f);
                yield return Shot($"38_{tag}_terraces");
            }

            // ---- guardian
            EnemyController boss = null;
            foreach (var x in _s.Enemies) if (x != null && x.IsBoss && x.ZoneId == isle.id) boss = x;
            if (isle.boss != null && !string.IsNullOrEmpty(isle.boss.enemy))
            {
                Check($"[{tag}] guardian spawned in its arena", boss != null && boss.Boss != null);
                if (boss != null)
                {
                    var bc = boss.Boss;
                    Vector3 edge = bc.ArenaCenter + (shape.LocalToWorld(isle.arrival.x, isle.arrival.z) - bc.ArenaCenter).WithY(0).normalized * (bc.ArenaRadius - 1.5f);
                    TeleportWorld(edge, Quaternion.LookRotation((bc.ArenaCenter - edge).WithY(0)).eulerAngles.y);
                    _s.Cam.SetOverride(boss.transform.position + Vector3.up * boss.Rig.Height * 0.5f, Mathf.Max(8f, boss.Rig.Height * 3.4f), 16f, Quaternion.LookRotation((bc.ArenaCenter - edge).WithY(0)).eulerAngles.y, 0f);
                    yield return Wait(1.0f);
                    yield return Shot($"39_{tag}_guardian");
                    _s.Cam.ClearOverride();
                    int phases = 0, maxPhase = -1, summons = 0;
                    bc.PhaseChanged += (b, i) => { phases++; maxPhase = Mathf.Max(maxPhase, i); };
                    int enemiesBefore = _s.Enemies.Count(x => x != null && x.IsSummon);
                    int calmed0 = _calmed;
                    bool shotFight = false;
                    float t = 0f;
                    string guardian = boss.Def.guardianId;
                    while (boss != null && boss.Current != EnemyController.State.Calmed && t < 90f)
                    {
                        t += Time.deltaTime;
                        if (boss.Combatant != null && boss.Combatant.Alive)
                        {
                            if (_s.Target != boss.Combatant) _s.SetTarget(boss.Combatant);
                            // Stay at spell range, step out of telegraphs (like a player would).
                            Vector3 to = boss.transform.position - _s.Player.transform.position; to.y = 0;
                            float d = to.magnitude;
                            Vector2 move = d > 8f ? new Vector2(to.x, to.z).normalized : d < 4.5f ? -new Vector2(to.x, to.z).normalized : Vector2.zero;
                            if (boss.Combatant.Casting != null) move = new Vector2(-to.z, to.x).normalized;
                            _in.ScriptedCommands.Move = move;
                            if (Mathf.Repeat(t, 1.1f) < Time.deltaTime) _in.ScriptedCommands.SparkBolt = true;
                            if (Mathf.Repeat(t + 0.5f, 1.4f) < Time.deltaTime) _in.ScriptedCommands.DragonSkill = true;
                            if (boss.Combatant.ShieldHp > 0 && Mathf.Repeat(t, 0.4f) < Time.deltaTime) _s.Sim.ApplyDamage(_s.PlayerC, boss.Combatant, GameData.Ability("spark_bolt"), 6f);
                            // Equal ranks: step the fight along so every phase shows up in a few minutes of test time.
                            if (t > 4f && Mathf.Repeat(t, 0.6f) < Time.deltaTime) _s.Sim.ApplyDamage(_s.PlayerC, boss.Combatant, GameData.Ability("spark_bolt"), 4.5f);
                            if (!shotFight && (boss.Combatant.Casting != null || t > 12f) && bc.Phase >= 1) { shotFight = true; yield return Shot($"40_{tag}_guardian_fight"); }
                        }
                        if (_s.PlayerC.HpFraction < 0.45f) _s.Sim.Heal(_s.PlayerC, _s.PlayerC, 60);
                        summons = Mathf.Max(summons, _s.Enemies.Count(x => x != null && x.IsSummon) - enemiesBefore);
                        yield return null;
                    }
                    _in.ScriptedCommands.Move = Vector2.zero;
                    int want = isle.boss != null && GameData.Enemies.TryGetValue(isle.boss.enemy, out var bd) ? bd.phases.Length : 0;
                    Check($"[{tag}] guardian goes through every phase", maxPhase >= want - 1, $"{maxPhase + 1}/{want} phases in {t:0}s");
                    bool needSummon = GameData.Enemies.TryGetValue(isle.boss.enemy, out var bdef) && bdef.phases.Any(p => !string.IsNullOrEmpty(p.summon));
                    if (needSummon) Check($"[{tag}] guardian phase summons helpers", summons > 0, summons + " helper(s)");
                    Check($"[{tag}] guardian is calmed (never hurt) and recorded for the rank gate", boss == null || boss.Current == EnemyController.State.Calmed,
                        string.IsNullOrEmpty(guardian) ? "no guardian id" : (_s.Progress.DefeatedGuardians.Contains(guardian) ? "recorded " + guardian : "NOT recorded"));
                    if (!string.IsNullOrEmpty(guardian)) Check($"[{tag}] RecordGuardian({guardian})", _s.Progress.DefeatedGuardians.Contains(guardian));
                    yield return Wait(2.5f);
                    yield return Shot($"41_{tag}_guardian_calm");
                    yield return Wait(4f);
                }
            }

            // ---- performance on the isle
            TeleportWorld(_s.CurrentIsle.Arrival, isle.arrival.yaw);
            yield return Wait(1f);
            float sum = 0; int n2 = 0;
            for (float tt = 0; tt < 3f; tt += Time.unscaledDeltaTime)
            {
                sum += Time.unscaledDeltaTime; n2++;
                _in.ScriptedCommands.Move = new Vector2(Mathf.Sin(tt), Mathf.Cos(tt));
                yield return null;
            }
            _in.ScriptedCommands.Move = Vector2.zero;
            Metric($"avg_fps_{tag}", (1f / (sum / Mathf.Max(1, n2))).ToString("0"));
            Metric($"{tag}_enemies", _s.Enemies.Count(x => x != null && x.ZoneId == isle.id).ToString());

            // ---- home again
            var ret = _s.CurrentIsle.ReturnPortal;
            TeleportWorld(ret.Front, ret.Root.transform.eulerAngles.y + 180f);
            yield return Wait(0.5f);
            yield return Shot($"42_{tag}_return_portal");
            _s.Travel(MotherIslandLayout.ZoneId);
            yield return WaitTravel();
            if (_s.Progress.Rank != homeRank) { _s.Evolution.Restore(homeStage, homeRank); SetTestRank(homeRank); }
            Check($"[{tag}] return portal brings you home and the isle is unloaded", _s.ZoneId == MotherIslandLayout.ZoneId && _s.CurrentIsle == null &&
                !_s.Enemies.Any(x => x != null && x.ZoneId == isle.id) && ZoneRegistry.Get(isle.id) == null);
        }
    }
}
