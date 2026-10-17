using System.Collections;
using System.Linq;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Research and evolution: choose paths (max 2), learn steps (stats grow), promote to rank E after the
    /// Forest guardian (evolution ceremony at the Hatching Nest, the dragon grows), unlock and switch on a
    /// spell variant, a tamer path, battle form, a fresh-start respec, and save → load keeps it all.
    /// </summary>
    public partial class AutoTest
    {
        [AutoTestStep(10)]
        IEnumerator ResearchEvolutionTest()
        {
            var academy = _boot.Ui.Panels.Get<AcademyPanel>(PanelId.Academy);
            _boot.Ui.Panels.Open(PanelId.Academy);
            yield return Wait(0.8f);
            yield return Shot("50_academy_studies");
            Check("Academy shows the research tree (studies, dragon and tamer paths)", _boot.Ui.Panels.Current == PanelId.Academy && academy != null);

            // Supplies for the test run.
            _s.GrantResearchPoints(14);
            foreach (var item in new[] { "heartwood", "verdant_shard", "sunpetal", "dewleaf", "glowcap" }) _s.GrantItem(item, 10);
            var paths = ResearchCatalog.DragonPaths(_s.StarterElement).ToList();
            Check("Four research paths for the dragon's element", paths.Count == 4, string.Join(", ", paths.Select(p => p.displayName)));
            if (paths.Count < 4) { _boot.Ui.Panels.CloseAll(); yield break; }

            int hp0 = _s.DragonC.MaxHp, pow0 = _s.DragonC.Power;
            bool two = _s.ChoosePath(paths[0].id) && _s.ChoosePath(paths[1].id);
            bool third = _s.ChoosePath(paths[2].id);
            Check("Your dragon can follow at most two paths", two && !third, $"{_s.Research.DragonPaths.Count} chosen");
            bool l0 = _s.LearnMilestone(paths[0].id, 0), l1 = _s.LearnMilestone(paths[1].id, 0);
            Check("Learning path steps makes the dragon stronger", l0 && l1 && _s.DragonC.Power > pow0 && _s.DragonC.MaxHp > hp0,
                $"power {pow0}→{_s.DragonC.Power}, health {hp0}→{_s.DragonC.MaxHp}");
            Check("Step II waits for rank E", !_s.Research.CanLearn(paths[0], 1, _s.Ring.Count, out string why), why);
            academy.ShowTab(1);
            yield return Wait(0.6f);
            yield return Shot("51_academy_dragon_paths");
            _boot.Ui.Panels.CloseAll();
            yield return Wait(0.4f);

            // Promote to E: the Forest guardian is calmed in the Forest Isle test. With -isles that skips it, record it here.
            if (!_s.Progress.DefeatedGuardians.Contains("elder_root_guardian"))
            {
                _s.Progress.RecordGuardian("elder_root_guardian");
                Debug.Log("[AutoTest] forest_isle was not tested this run; Elder Root Guardian recorded for the promotion check");
            }
            // Top up same-rank wins if the run fell short.
            while (_s.Progress.SameRankWins < _s.Progress.WinsRequired) _s.Progress.RecordVictory(_s.Progress.Rank);
            var form = _s.Dragon.GetComponent<DragonFormDriver>();
            float scale0 = form != null ? form.CurrentScale : 1f;
            int stage0 = _s.Evolution.Stage;
            bool promoted = _s.TryPromote();
            Check("Promotion to rank E after calming the Elder Root Guardian", promoted && _s.Progress.Rank == Rank.E, _s.Progress.Rank.ToString());
            float t = 0f;
            while (!_s.Evolving && t < 3f) { t += Time.deltaTime; yield return null; }
            yield return Wait(2.4f);
            yield return Shot("52_evolution_ceremony");
            t = 0f;
            while (_s.Evolving && t < 20f) { t += Time.deltaTime; yield return null; }
            yield return Wait(0.6f);
            float scale1 = form != null ? form.CurrentScale : 1f;
            Check("Evolution ceremony: the hatchling grows into a Fledgling", _s.Evolution.Stage > stage0 && scale1 > scale0 + 0.05f,
                $"{_s.Evolution.Current.displayName}, scale {scale0:0.00}→{scale1:0.00}");
            Check("Promotion keeps the dragon at companion size for gameplay (collider and NavMesh agent unchanged)",
                Mathf.Abs(_s.Dragon.Agent.radius - 0.28f) < 0.001f);

            // Spell variant from step II.
            string baseSkill = _s.Dragon.Def.skillAbility;
            bool l2 = _s.LearnMilestone(paths[0].id, 1);
            var variant = _s.Research.Unlocked(false).FirstOrDefault();
            Check("Step II unlocks a spell variant (not switched on by itself)", l2 && variant != null && _s.SkillId == baseSkill, variant?.displayName);
            if (variant != null)
            {
                bool eq = _s.EquipVariant(ResearchService.SlotFor(variant), variant.id);
                var a = GameData.Ability(_s.SkillId);
                var b = GameData.Ability(baseSkill);
                Check("Switching on the variant changes the special move", eq && _s.SkillId != baseSkill && a != null && b != null && Mathf.Abs(a.power - b.power * variant.power) < 0.01f,
                    $"{a?.displayName}: power {b?.power}→{a?.power}");
            }

            // Battle form (presentation only).
            form?.PreviewBattle(1.5f);
            yield return Wait(1.0f);
            Check("Battle form: the dragon grows bigger for a fight", form != null && form.CurrentScale > _s.Evolution.Current.scale + 0.05f, form != null ? form.CurrentScale.ToString("0.00") : "no form");
            yield return Shot("53_battle_form");
            yield return Wait(1.5f);

            // A tamer path.
            int mana0 = Mathf.RoundToInt(_s.PlayerC.MaxMana);
            var scholar = ResearchCatalog.TamerPaths().FirstOrDefault(p => p.id == "tamer_scholar");
            bool tp = scholar != null && _s.ChoosePath(scholar.id) && _s.LearnMilestone(scholar.id, 0);
            Check("Tamer path: Scholar adds magic energy", tp && _s.PlayerC.MaxMana > mana0, $"{mana0}→{_s.PlayerC.MaxMana:0}");

            // Fresh start for the dragon side.
            _s.GrantCoins(_s.RespecCost + 10);
            int points0 = _s.Research.Points, coins0 = _s.Coins;
            bool res = _s.RespecSide(false);
            Check("A fresh start resets the dragon's paths and refunds research points", res && _s.Research.DragonPaths.Count == 0 && _s.Research.Points > points0 &&
                _s.SkillId == baseSkill && _s.Coins == coins0 - _s.RespecCost, $"points {points0}→{_s.Research.Points}");

            // Save → load keeps stage, tamer path and points.
            _s.ChoosePath(paths[3].id);
            _s.SaveNow();
            var loaded = _s.Saves.Load();
            int stage = _s.Evolution.Stage, pts = _s.Research.Points;
            if (loaded != null)
            {
                _s.Continue(loaded);
                _boot.Ui.SetGameplayVisible(true);
                yield return Wait(1.2f);
            }
            Check("Save → load keeps research paths, points and the dragon's stage", loaded != null && _s.Evolution.Stage == stage && _s.Research.Points == pts &&
                _s.Research.TamerPaths.Contains("tamer_scholar") && _s.Research.DragonPaths.Contains(paths[3].id) && _s.PlayerC.MaxMana > mana0,
                $"stage {_s.Evolution.Stage}, points {_s.Research.Points}");
        }
    }
}
