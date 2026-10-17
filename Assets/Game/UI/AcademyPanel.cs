using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DragonCompanion
{
    /// <summary>
    /// The Dragon Academy research tree.
    /// - Studies: Academy studies that gate promotions and path steps.
    /// - Dragon paths: four per element; your dragon may follow two.
    /// - Tamer paths: four for you; you may follow two.
    /// Each path card shows its three steps, what they cost and what you still need, plus the
    /// spell variant you can switch on. A "fresh start" respec resets a side for coins.
    /// </summary>
    public class AcademyPanel : UIPanel
    {
        enum Tab { Studies, Dragon, Tamer }

        Tab _tab = Tab.Studies;
        RectTransform _content;
        Text _info;
        readonly List<(Tab tab, Image img)> _tabs = new List<(Tab, Image)>();
        int _lastHash = -1;

        protected override void Build(RectTransform root)
        {
            UI.TextAt(root, "Teacher", "Professor Lumi: \"Every great tamer is also a great student!\"", 21, UIStyle.Brown, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -104), new Vector2(980, 28));
            float x = -405;
            foreach (var (t, label) in new[] { (Tab.Studies, "Studies"), (Tab.Dragon, "Dragon paths"), (Tab.Tamer, "Tamer paths") })
            {
                var tab = t;
                var b = UI.Button(root, "Tab_" + t, label, new Vector2(0.5f, 1), new Vector2(x, -150), new Vector2(210, 50), () => { _tab = tab; _lastHash = -1; GameEvents.RaiseUiSound("click"); }, UIStyle.ButtonNavy, 22);
                _tabs.Add((t, b.GetComponent<Image>()));
                x += 220;
            }
            _info = UI.TextAt(root, "Info", "", 18, UIStyle.TextDark, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-178, -150), new Vector2(330, 54));
            _content = UI.Anchored("Content", root, new Vector2(0.5f, 1), new Vector2(0, -470), new Vector2(1050, 590));
        }

        public override void OnOpen() => _lastHash = -1;

        /// <summary>0 = studies, 1 = dragon paths, 2 = tamer paths (autotest and tutorial hints).</summary>
        public void ShowTab(int tab) { _tab = (Tab)Mathf.Clamp(tab, 0, 2); _lastHash = -1; }

        public override void Refresh()
        {
            var s = Session;
            if (s.Research == null) return;
            int hash = (int)_tab * 7919 + s.Research.Points * 31 + s.Coins * 17 + (int)s.Progress.Rank * 13 + s.Research.Learned.Count * 101 +
                       s.Research.DragonPaths.Count * 211 + s.Research.TamerPaths.Count * 307 + s.Progress.CompletedResearch.Count * 401;
            foreach (var kv in s.Research.Equipped) hash = hash * 31 + kv.Value.GetHashCode();
            foreach (var item in new[] { "sunpetal", "dewleaf", "glowcap", "verdant_shard", "heartwood", "elder_acorn" }) hash = hash * 31 + s.Ring.Count(item);
            if (hash == _lastHash) return;
            _lastHash = hash;
            foreach (var (t, img) in _tabs) img.sprite = t == _tab ? UIStyle.ButtonGold : UIStyle.ButtonNavy;
            _info.text = $"<b>{s.Research.Points}</b> research points\nstudies {s.CompletedStudies()}/{ResearchCatalog.Data.studies.Length}  ·  rank {GameData.RankLabel(s.Progress.Rank)}  ·  stage {s.Evolution.Current.displayName}";
            foreach (Transform c in _content) Destroy(c.gameObject);
            switch (_tab)
            {
                case Tab.Studies: BuildStudies(); break;
                case Tab.Dragon: BuildPaths(false); break;
                case Tab.Tamer: BuildPaths(true); break;
            }
        }

        // ------------------------------------------------------------------ studies

        void BuildStudies()
        {
            var s = Session;
            int row = 0;
            foreach (var sr in ResearchCatalog.Data.studies)
            {
                if (!GameData.Research.TryGetValue(sr.id, out var def)) continue;
                var r = UI.Anchored("Study", _content, new Vector2(0.5f, 1), new Vector2(0, -70 - row * 150), new Vector2(1020, 138));
                bool done = s.Progress.HasResearch(def.id);
                UI.Image(r, UIStyle.Slot, done ? new Color(0.85f, 1f, 0.85f) : Color.white);
                UI.Icon(r, "Icon", "academy", new Vector2(0, 0.5f), new Vector2(54, 0), 70);
                UI.TextAt(r, "Name", $"<b>{def.displayName}</b>  <size=17>rank {(string.IsNullOrEmpty(def.minRank) ? "F" : def.minRank)}</size>", 25, UIStyle.TextDark, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(330, -26), new Vector2(460, 34), true);
                UI.TextAt(r, "Desc", def.description, 18, UIStyle.Brown, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(330, -78), new Vector2(460, 60));
                var cost = new StringBuilder();
                foreach (var c in def.cost)
                {
                    int have = s.Ring.Count(c.item);
                    cost.Append(have >= c.count ? "<color=#3E8A3A>" : "<color=#C8322B>").Append(GameData.Item(c.item)?.displayName ?? c.item).Append($" {Mathf.Min(have, c.count)}/{c.count}</color>\n");
                }
                if (def.researchPoints > 0) cost.Append(s.Research.Points >= def.researchPoints ? "<color=#3E8A3A>" : "<color=#C8322B>").Append($"{def.researchPoints} research points</color>\n");
                cost.Append("Reward: ").Append(def.xpReward).Append(" XP");
                UI.TextAt(r, "Cost", done ? "<color=#3E8A3A><b>Completed!</b></color>" : cost.ToString(), 17, UIStyle.TextDark, TextAnchor.MiddleLeft, new Vector2(1, 0.5f), new Vector2(-330, 0), new Vector2(260, 128));
                if (!done)
                {
                    bool rankOk = s.Progress.Rank >= def.MinRank;
                    bool can = rankOk && s.Ring.HasAll(def.cost) && s.Research.Points >= def.researchPoints;
                    string id = def.id;
                    string label = !rankOk ? "Rank " + def.minRank : "Study";
                    var b = UI.Button(r, "Study", label, new Vector2(1, 0.5f), new Vector2(-96, 0), new Vector2(150, 56), () => { s.TryResearch(id); _lastHash = -1; }, can ? UIStyle.ButtonGold : UIStyle.ButtonDisabled, 22);
                    b.interactable = can;
                }
                row++;
            }
            var tips = UI.Anchored("Tips", _content, new Vector2(0.5f, 0), new Vector2(0, 60), new Vector2(1020, 110));
            UI.Image(tips, UIStyle.Slot, new Color(1, 1, 1, 0.7f));
            UI.TextAt(tips, "T", "<b>How research works</b>\nEarn research points from XP (1 per 150), quests and rifts. Studies open new path steps. " +
                "Each of you can follow <b>2 paths</b> — and a fresh start is always possible here for a few coins.", 18, UIStyle.TextDark, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980, 96));
        }

        // ------------------------------------------------------------------ path cards

        void BuildPaths(bool tamer)
        {
            var s = Session;
            var paths = new List<ResearchPath>(tamer ? ResearchCatalog.TamerPaths() : ResearchCatalog.DragonPaths(s.StarterElement));
            var chosen = tamer ? s.Research.TamerPaths : s.Research.DragonPaths;
            for (int i = 0; i < paths.Count && i < 4; i++)
            {
                var p = paths[i];
                bool committed = chosen.Contains(p.id);
                var card = UI.Anchored("Path", _content, new Vector2(0, 1), new Vector2(132 + i * 262, -250), new Vector2(252, 490));
                UI.Image(card, UIStyle.Slot, committed ? new Color(1f, 0.95f, 0.78f) : Color.white);
                UI.TextAt(card, "Role", p.role.ToUpperInvariant(), 15, UIStyle.TextMuted, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(230, 22));
                UI.TextAt(card, "Name", "<b>" + p.displayName + "</b>", 23, UIStyle.TextDark, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -46), new Vector2(236, 32), true);
                UI.TextAt(card, "Desc", p.description, 14, UIStyle.Brown, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -112), new Vector2(234, 96));
                string pid = p.id;
                if (!committed)
                {
                    bool can = s.Research.CanChoose(p, out string why);
                    var b = UI.Button(card, "Choose", can ? "Choose path" : "2 paths chosen", new Vector2(0.5f, 1), new Vector2(0, -184), new Vector2(200, 40), () => { s.ChoosePath(pid); _lastHash = -1; }, can ? UIStyle.ButtonGreen : UIStyle.ButtonDisabled, 18);
                    b.interactable = can;
                }
                else UI.TextAt(card, "Chosen", "<color=#3E8A3A><b>Your path!</b></color>", 19, UIStyle.TextDark, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -184), new Vector2(220, 40));
                for (int tier = 0; tier < p.milestones.Length && tier < 3; tier++) Milestone(card, p, tier, committed);
            }
            // Fresh start (respec) for this side.
            var bar = UI.Anchored("Respec", _content, new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(1020, 40));
            int refund = s.Research.RespecRefund(tamer);
            UI.TextAt(bar, "T", $"{chosen.Count}/{s.Research.MaxPaths} paths chosen" + (chosen.Count > 0 ? $"  ·  a fresh start refunds {refund} research points" : ""), 17, UIStyle.TextDark, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(330, 0), new Vector2(640, 36));
            if (chosen.Count > 0)
                UI.Button(bar, "Respec", $"Fresh start ({s.RespecCost} coins)", new Vector2(1, 0.5f), new Vector2(-140, 0), new Vector2(270, 40), () => { s.RespecSide(tamer); _lastHash = -1; }, s.Coins >= s.RespecCost ? UIStyle.ButtonNavy : UIStyle.ButtonDisabled, 18);
        }

        void Milestone(RectTransform card, ResearchPath p, int tier, bool committed)
        {
            var s = Session;
            var m = p.milestones[tier];
            var box = UI.Anchored("Step" + tier, card, new Vector2(0.5f, 1), new Vector2(0, -258 - tier * 86), new Vector2(236, 82));
            bool learned = s.Research.IsLearned(p.id, tier);
            UI.Image(box, UIStyle.Slot, learned ? new Color(0.8f, 1f, 0.8f) : new Color(1, 1, 1, 0.85f));
            string roman = tier == 0 ? "I" : tier == 1 ? "II" : "III";
            string effect;
            SpellVariant variant = null;
            if (!string.IsNullOrEmpty(m.variant) && ResearchCatalog.Variants.TryGetValue(m.variant, out variant)) effect = "<b>" + variant.displayName + "</b> · " + variant.text;
            else effect = StatsText(m.stats);
            UI.TextAt(box, "Head", $"<b>{roman}</b> · rank {m.rank}", 14, UIStyle.TextMuted, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(62, -11), new Vector2(116, 18));
            UI.TextAt(box, "Effect", effect, 13, UIStyle.TextDark, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(118, -37), new Vector2(226, 34));
            string pid = p.id;
            if (learned)
            {
                if (variant != null)
                {
                    string slot = ResearchService.SlotFor(variant);
                    bool on = s.Research.EquippedOn(slot) == variant;
                    UI.Button(box, "Use", on ? "In use - tap to switch off" : "Use this spell", new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(220, 24), () => { s.EquipVariant(slot, on ? null : variant.id); _lastHash = -1; }, on ? UIStyle.ButtonGreen : UIStyle.ButtonGold, 14);
                }
                else UI.TextAt(box, "Done", "<color=#3E8A3A><b>Learned</b></color>", 15, UIStyle.TextDark, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-40, -11), new Vector2(72, 20));
                return;
            }
            if (!committed) return;
            bool can = s.Research.CanLearn(p, tier, s.Ring.Count, out string why);
            var cost = ResearchCatalog.Cost(tier);
            string label = can ? $"Learn ({cost.points} RP, {cost.materials} {GameData.Item(p.material)?.displayName ?? p.material})" : why;
            var b = UI.Button(box, "Learn", label, new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(220, 24), () => { s.LearnMilestone(pid, tier); _lastHash = -1; }, can ? UIStyle.ButtonGold : UIStyle.ButtonDisabled, 13);
            b.interactable = can;
        }

        static string StatsText(StatBonus b)
        {
            if (b == null) return "";
            var sb = new StringBuilder();
            if (b.health != 0) sb.Append("+").Append(b.health).Append(" health  ");
            if (b.power != 0) sb.Append("+").Append(b.power).Append(" power  ");
            if (b.defense != 0) sb.Append("+").Append(b.defense).Append(" defence  ");
            if (b.mana != 0) sb.Append("+").Append(b.mana).Append(" magic  ");
            if (b.moveSpeed != 0) sb.Append("faster  ");
            if (b.dragonDefense != 0) sb.Append("dragon +").Append(b.dragonDefense).Append(" defence");
            return sb.ToString().Trim();
        }
    }
}
