using System.Collections;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Research paths, spell variants, Academy studies and the dragon's life stages: the session applies what
    /// ResearchService / EvolutionService decide (stats, passive guards, which ability each button casts, the
    /// dragon's size and battle form) and plays the evolution ceremony at the Hatching Nest.
    /// </summary>
    public partial class GameSession
    {
        public ResearchService Research { get; private set; }
        public EvolutionService Evolution { get; private set; }
        public bool Evolving { get; private set; }

        /// <summary>The ability each action button casts right now (base ability or its equipped variant).</summary>
        public string SkillId => Dragon != null ? Resolve(Dragon.Def.skillAbility, "dragonSkill") : null;
        public string SparkId => Resolve("spark_bolt", "spark_bolt");
        public string BloomId => Resolve("healing_bloom", "healing_bloom");

        void InitResearch()
        {
            Research = new ResearchService(() => Progress.Rank, CompletedStudies);
            Evolution = new EvolutionService();
        }

        void RestoreResearch(SaveData d)
        {
            Research.Restore(d);
            Evolution.Restore(d.evolutionStage, Progress.Rank);
            // Older saves (or a rank earned before stages existed) catch up without a ceremony.
            Evolution.Advance(Progress.Rank);
        }

        void SaveResearch(SaveData d)
        {
            Research.Save(d);
            d.evolutionStage = Evolution.Stage;
        }

        /// <summary>Academy studies completed (they gate path milestones).</summary>
        public int CompletedStudies()
        {
            int n = 0;
            if (ResearchCatalog.Data.studies != null)
                foreach (var s in ResearchCatalog.Data.studies) if (Progress != null && Progress.HasResearch(s.id)) n++;
            return n;
        }

        string Resolve(string baseId, string slot)
        {
            var v = Research?.EquippedOn(slot);
            if (v == null || string.IsNullOrEmpty(baseId)) return baseId;
            string id = baseId + "@" + v.id;
            if (!GameData.Abilities.ContainsKey(id))
            {
                var b = GameData.Ability(baseId);
                if (b == null) return baseId;
                var c = JsonUtility.FromJson<AbilityDef>(JsonUtility.ToJson(b));
                c.id = id;
                c.displayName = v.displayName;
                c.power *= v.power;
                c.cooldown *= v.cooldown;
                c.manaCost += v.manaCost;
                if (v.healOnHit > 0f) c.healOnHit = v.healOnHit;
                if (v.healOnCast > 0) c.healOnCast = v.healOnCast;
                c.description = v.text;
                GameData.Abilities[id] = c;
            }
            return id;
        }

        /// <summary>Stats (rank multiplier + research bonuses), passive guards, move speed and the dragon's stage look.</summary>
        public void ApplyResearch()
        {
            if (PlayerC == null || DragonC == null || Research == null) return;
            var pb = Research.Bonus(true);
            var db = Research.Bonus(false);
            var ps = GameData.Scaled(PlayerStats, Progress.Rank);
            ps.health += pb.health; ps.power += pb.power; ps.defense += pb.defense; ps.mana += pb.mana;
            var ds = GameData.Scaled(Dragon.Def.stats, Progress.Rank);
            ds.health += db.health; ds.power += db.power; ds.defense += db.defense + pb.dragonDefense;
            PlayerC.Rank = Progress.Rank;
            DragonC.Rank = Progress.Rank;
            Rescale(PlayerC, ps);
            Rescale(DragonC, ds);
            Player.RunSpeed = PlayerStats.moveSpeed + pb.moveSpeed;
            Dragon.MaxSpeed = 7.6f * (1f + db.moveSpeed / 4.6f);
            var tp = Research.EquippedOn("passive:tamer");
            PlayerC.DamageTakenMultiplier = tp != null ? tp.passiveTaken : 1f;
            PlayerC.ReflectFraction = tp != null ? tp.passiveReflect : 0f;
            var dp = Research.EquippedOn("passive:dragon");
            DragonC.DamageTakenMultiplier = dp != null ? dp.passiveTaken : 1f;
            DragonC.ReflectFraction = dp != null ? dp.passiveReflect : 0f;
            Dragon.SkillOverride = SkillId;
            ApplyStageLook();
        }

        void ApplyStageLook()
        {
            if (Dragon == null || Evolution == null) return;
            var form = Dragon.GetComponent<DragonFormDriver>() ?? Dragon.gameObject.AddComponent<DragonFormDriver>();
            form.Bind(Dragon, Evolution.Current, StarterElement);
        }

        // ------------------------------------------------------------------ player actions (Academy panel)

        public bool ChoosePath(string pathId)
        {
            if (!ResearchCatalog.Paths.TryGetValue(pathId ?? "", out var p)) return false;
            if (!Research.CanChoose(p, out string why)) { GameEvents.RaiseNotice(why, NoticeKind.Warning); GameEvents.RaiseUiSound("error"); return false; }
            Research.Choose(p);
            GameEvents.RaiseBanner("Path chosen", (p.ForTamer ? PlayerName : DragonName) + " follows the " + p.displayName + " path");
            GameEvents.RaiseUiSound("quest_new");
            SaveNow();
            return true;
        }

        public bool LearnMilestone(string pathId, int tier)
        {
            if (!ResearchCatalog.Paths.TryGetValue(pathId ?? "", out var p)) return false;
            if (!Research.CanLearn(p, tier, Ring.Count, out string why)) { GameEvents.RaiseNotice(why, NoticeKind.Warning); GameEvents.RaiseUiSound("error"); return false; }
            if (!Research.Learn(p, tier, Ring.Count, (item, n) => Ring.Remove(item, n))) return false;
            var m = p.milestones[tier];
            string what = !string.IsNullOrEmpty(m.variant) && ResearchCatalog.Variants.TryGetValue(m.variant, out var v) ? "New spell: " + v.displayName : "Grew stronger!";
            GameEvents.RaiseBanner(p.displayName + " " + (tier == 0 ? "I" : tier == 1 ? "II" : "III"), what);
            GameEvents.RaiseUiSound("quest_done");
            if (Player != null) VfxFactory.LevelUp(p.ForTamer ? Player.transform.position : Dragon.transform.position);
            ApplyResearch();
            Quests.Report(ObjectiveType.Research, p.id + ":" + tier);
            SaveNow();
            return true;
        }

        public bool EquipVariant(string slot, string variantId)
        {
            if (!Research.Equip(slot, variantId)) return false;
            GameEvents.RaiseUiSound("target");
            ApplyResearch();
            SaveNow();
            return true;
        }

        public int RespecCost => Mathf.Max(0, ResearchCatalog.Data.respecCoins);

        public bool RespecSide(bool tamer)
        {
            var list = tamer ? Research.TamerPaths : Research.DragonPaths;
            if (list.Count == 0) { GameEvents.RaiseNotice("Nothing to reset yet.", NoticeKind.Info); return false; }
            if (!SpendCoins(RespecCost)) { GameEvents.RaiseNotice($"A fresh start costs {RespecCost} coins.", NoticeKind.Warning); GameEvents.RaiseUiSound("error"); return false; }
            int refund = Research.Respec(tamer);
            GameEvents.RaiseBanner("Fresh start", $"{(tamer ? PlayerName : DragonName)}'s paths were reset (+{refund} research points)");
            ApplyResearch();
            SaveNow();
            return true;
        }

        // ------------------------------------------------------------------ evolution

        void CheckEvolution()
        {
            if (Evolution == null || Dragon == null) return;
            var from = Evolution.Current;
            if (!Evolution.Advance(Progress.Rank)) return;
            StartCoroutine(EvolutionCeremony(from, Evolution.Current));
        }

        /// <summary>The dragon glows, rises and grows into its next life stage; then a short battle-form preview.</summary>
        IEnumerator EvolutionCeremony(EvolutionStage from, EvolutionStage to)
        {
            while (InCutscene || Travelling || Dialogue.Active) yield return null;
            InCutscene = true;
            Evolving = true;
            var form = Dragon.GetComponent<DragonFormDriver>();
            if (UI != null) yield return UI.Fader.FadeTo(1f, 0.45f);
            Vector3 c = OnMother && Island.Nest != null ? Island.Nest.transform.position : Dragon.transform.position;
            if (OnMother && Island.Nest != null)
            {
                // The tamer watches from the side; the camera looks at the dragon's face.
                Player.Teleport(IslandBuilder.OnGround(c + new Vector3(2.1f, 0, -1.3f)), -58f);
                Dragon.Agent.Warp(UnityEngine.AI.NavMesh.SamplePosition(c, out var hit, 2f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position : c);
            }
            Dragon.Disengage();
            Dragon.transform.rotation = Quaternion.Euler(0, 180f, 0);
            Cam.SetOverride(Dragon.transform.position + Vector3.up * 0.6f, 3.6f, 14f, 0f, 0f);
            if (UI != null) yield return UI.Fader.FadeTo(0f, 0.45f);
            GameEvents.RaiseBanner(DragonName + " is evolving!", "Something wonderful is happening...");
            var gather = VfxFactory.HatchGather(Dragon.transform, Dragon.transform.position + Vector3.up * 0.4f, StarterElement);
            GameEvents.RaiseUiSound("heal_cast");
            float t = 0f, dur = 2.6f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / dur);
                float pulse = 1f + Mathf.Sin(t * 14f) * 0.04f * (1f - k);
                form?.SetStageBlend(from, to, k, pulse);
                yield return null;
            }
            if (gather != null) Destroy(gather.gameObject, 0.5f);
            VfxFactory.HatchBurst(Dragon.transform.position + Vector3.up * 0.5f, Dragon.transform.position, StarterElement);
            Cam.Shake(0.5f);
            GameEvents.RaiseUiSound("quest_done");
            ApplyStageLook();
            Dragon.PlayHappy();
            GameEvents.RaiseBanner(DragonName + " grew into a " + to.displayName + "!", $"Battle form unlocked: {DragonName} grows to ×{to.battleScale:0.0} in a fight.");
            yield return new WaitForSeconds(2.2f);
            // A short look at the new battle form.
            if (to.battleScale > to.scale + 0.01f && form != null)
            {
                form.PreviewBattle(1.6f);
                VfxFactory.SwirlBurst(Dragon.transform.position + Vector3.up * 0.5f, VfxFactory.ElementColor(StarterElement));
                yield return new WaitForSeconds(2f);
            }
            Cam.ClearOverride();
            Evolving = false;
            InCutscene = false;
            SaveNow();
        }
    }

    /// <summary>
    /// The dragon's size per life stage, and its battle form: it grows to the stage's battle scale while
    /// fighting and shrinks back to its companion size afterwards. Presentation only — the collider and
    /// NavMesh agent keep the companion size.
    /// </summary>
    public class DragonFormDriver : MonoBehaviour
    {
        DragonCompanionAI _ai;
        EvolutionStage _stage;
        ParticleSystem _aura;
        ElementId _element;
        float _battle, _preview, _blendScale = -1f;
        Vector3[] _wingRest, _tailRest;
        Vector3 _partsRest = Vector3.one, _leavesRest = Vector3.one;
        Transform _parts, _leaves;

        public float CurrentScale => _ai != null && _ai.Rig != null ? _ai.Rig.Model.localScale.x : 1f;

        public void Bind(DragonCompanionAI ai, EvolutionStage stage, ElementId element)
        {
            _ai = ai;
            _stage = stage;
            _element = element;
            _blendScale = -1f;
            var rig = ai.Rig;
            if (_wingRest == null && rig.Wings != null)
            {
                _wingRest = new Vector3[rig.Wings.Length];
                for (int i = 0; i < rig.Wings.Length; i++) _wingRest[i] = rig.Wings[i] != null ? rig.Wings[i].localScale : Vector3.one;
            }
            if (_tailRest == null && rig.Tail != null && rig.Tail.Length > 0) _tailRest = new[] { rig.Tail[0].localScale };
            if (_parts == null && rig.Head != null)
            {
                _parts = rig.Head.Find("HeadParts");
                _leaves = rig.Head.Find("HeadLeaves");
                if (_parts) _partsRest = _parts.localScale;
                if (_leaves) _leavesRest = _leaves.localScale;
            }
            ApplyParts(stage, 1f);
        }

        void ApplyParts(EvolutionStage s, float k)
        {
            var rig = _ai.Rig;
            if (_wingRest != null) for (int i = 0; i < rig.Wings.Length; i++) if (rig.Wings[i] != null) rig.Wings[i].localScale = _wingRest[i] * Mathf.Lerp(1f, s.wings, k);
            if (_tailRest != null && rig.Tail.Length > 0) rig.Tail[0].localScale = _tailRest[0] * Mathf.Lerp(1f, s.tail, k);
            if (_parts) _parts.localScale = _partsRest * Mathf.Lerp(1f, 1f + (s.horns - 1f) * 0.5f, k);
            if (_leaves) _leaves.localScale = _leavesRest * Mathf.Lerp(1f, s.horns, k);
        }

        /// <summary>Ceremony morph from one stage to the next (k = 0..1).</summary>
        public void SetStageBlend(EvolutionStage from, EvolutionStage to, float k, float pulse)
        {
            if (_ai == null) return;
            _blendScale = Mathf.Lerp(from.scale, to.scale, k) * pulse;
            var blended = new EvolutionStage
            {
                wings = Mathf.Lerp(from.wings, to.wings, k), tail = Mathf.Lerp(from.tail, to.tail, k), horns = Mathf.Lerp(from.horns, to.horns, k)
            };
            ApplyParts(blended, 1f);
        }

        public void PreviewBattle(float seconds) => _preview = seconds;

        void Update()
        {
            if (_ai == null || _stage == null || _ai.Rig == null) return;
            float dt = Time.deltaTime;
            _preview -= dt;
            bool fighting = _ai.Current == DragonCompanionAI.Mode.Combat || _preview > 0f;
            _battle = Mathf.MoveTowards(_battle, fighting ? 1f : 0f, dt * (fighting ? 2.2f : 1.2f));
            float s = _blendScale > 0f ? _blendScale : Mathf.Lerp(_stage.scale, _stage.battleScale, Mathf.SmoothStep(0f, 1f, _battle));
            _ai.Rig.Model.localScale = Vector3.one * s;
            if (_stage.glow > 0f && _battle > 0.5f && _aura == null) _aura = VfxFactory.ElementAura(_ai.Rig.Model, _element);
            if (_aura != null && _battle < 0.3f) { Destroy(_aura.gameObject); _aura = null; }
        }
    }
}
