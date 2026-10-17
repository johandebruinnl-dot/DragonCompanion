using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    public enum ElementId { Fire, Ice, Forest, Ghost, Rock, Mechanical, Lightning, Air, Neutral }

    public enum Rank { F, E, D, C, B, A, S, SS, SSS, Legendary }

    // ------------------------------------------------------------------ definitions (JsonUtility friendly)

    [Serializable]
    public class ElementDef
    {
        public string id;
        public string displayName;
        public string primary;
        public string secondary;
        public string accent;
        public string glow;
        public string eye;
        public string description;
        public ElementId Id => GameData.ParseElement(id);
        public Color Primary => ColorUtil.Hex(primary);
        public Color Secondary => ColorUtil.Hex(secondary);
        public Color Accent => ColorUtil.Hex(accent);
        public Color Glow => ColorUtil.Hex(glow);
        public Color Eye => ColorUtil.Hex(eye);
    }

    [Serializable]
    public class MatchupDef
    {
        public string attacker;
        public string defender;
        public float multiplier;
    }

    [Serializable]
    public class StatBlock
    {
        public int health = 100;
        public int power = 10;
        public int defense = 5;
        public int mana = 50;
        public int stamina = 100;
        public float moveSpeed = 4f;
    }

    [Serializable]
    public class DragonDef
    {
        public string element;
        public string defaultName;
        public string title;
        public string personality;
        public string description;
        public string basicAbility;
        public string skillAbility;
        public float voicePitch = 1f;
        public string hatchLine;   // [PROPOSED] newborn's first words in the hatching scene
        public string acceptLine;  // reply when the tamer accepts
        public string waitLine;    // reply to "Not yet, little one"
        public StatBlock stats = new StatBlock();
        public ElementId Element => GameData.ParseElement(element);
    }

    public enum AbilityKind { Melee, Projectile, AreaAtTarget, AreaAroundSelf, Heal, Shield, Cone, Line, MultiArea, Summon, Knockback }

    [Serializable]
    public class AbilityDef
    {
        public string id;
        public string displayName;
        public string element;
        public string kind;
        public float power;
        public float cooldown;
        public float range;
        public float windup;
        public float radius;
        public int manaCost;
        public int staminaCost;
        public float projectileSpeed;
        public string description;
        public string icon;
        public float angle = 70f;        // Cone: full opening angle in degrees
        public float width = 1.6f;       // Line: corridor width
        public int count = 3;            // MultiArea: number of circles / Summon: number of adds
        public float spread = 4f;        // MultiArea: scatter radius around the target point
        public string summon;            // Summon: enemy id
        public float duration = 6f;      // Shield: seconds
        public float knockback = 4f;     // Knockback: push distance (metres)
        public float healOnHit;          // fraction of damage dealt returned as healing (spell variants)
        public float reflect;            // fraction of damage taken reflected while shielded (spell variants)
        public int healOnCast;           // heals the caster and allies within 3 m when it lands (spell variants)
        public ElementId Element => GameData.ParseElement(element);
        public AbilityKind Kind => Enum.TryParse(kind, true, out AbilityKind k) ? k : AbilityKind.Melee;
    }

    public enum ItemType { Material, Consumable, Food, Quest, Equipment }

    [Serializable]
    public class ItemDef
    {
        public string id;
        public string displayName;
        public string description;
        public string type;
        public string element;
        public string rarity;
        public int stackLimit = 20;
        public int value;
        public string icon;
        public int healAmount;
        public int bondAmount;
        public string node;              // gather-node look: flower, herb, crystal, ore, mushroom, log, bloom (default crystal)
        public string nodeColor;         // main colour of the node (hex)
        public string nodeGlow;          // glow colour (hex, optional)
        public ItemType Type => Enum.TryParse(type, true, out ItemType t) ? t : ItemType.Material;
    }

    [Serializable]
    public class DropDef
    {
        public string item;
        public float chance = 1f;
        public int min = 1;
        public int max = 1;
    }

    [Serializable]
    public class EnemyDef
    {
        public string id;
        public string displayName;
        public string element;
        public string rank;
        public StatBlock stats = new StatBlock();
        public float aggroRadius = 6f;
        public float leashRadius = 14f;
        public string attackAbility;
        public int xpReward = 20;
        public float respawnSeconds = 25f;
        public DropDef[] drops = new DropDef[0];
        public string model;             // [CreatureModel] id; empty = built from bodyPlan + look
        public string bodyPlan = "Hopper"; // Hopper | Quadruped | Flyer | Brute | Crawler
        public float size = 1f;          // overall scale (1 = about 0.9 u tall)
        public CreatureLook look = new CreatureLook();
        public string[] abilities = new string[0];   // extra abilities used when ready (attackAbility is the basic one)
        public bool isBoss;
        public BossPhaseDef[] phases = new BossPhaseDef[0];
        public string guardianId;        // recorded when calmed (rank gate)
        public string calmLine;          // what it says when calmed
        public string summary;
        public string[] tags = new string[0];
        public ElementId Element => GameData.ParseElement(element);
        public Rank Rank => GameData.ParseRank(rank);
    }

    [Serializable]
    public class MaterialRequirement
    {
        public string item;
        public int count;
    }

    [Serializable]
    public class RankDef
    {
        public string rank;
        public int xpRequired;           // XP needed (cumulative) to be eligible to promote FROM this rank
        public int sameRankWins = 10;
        public MaterialRequirement[] materials = new MaterialRequirement[0];
        public string[] research = new string[0];
        public string guardianId;
        public string guardianDisplayName;
        public bool guardianAvailable;   // false until the guardian encounter exists in the build
        public string unlockText;
        public float statMultiplier = 1f; // [PROPOSED] stats of creatures and of you + your dragon at this rank
        public Rank Rank => GameData.ParseRank(rank);
    }

    [Serializable]
    public class ResearchDef
    {
        public string id;
        public string displayName;
        public string description;
        public MaterialRequirement[] cost = new MaterialRequirement[0];
        public int xpReward;
        public string minRank;           // rank needed to start this study
        public int researchPoints;       // research points it costs
        public Rank MinRank => GameData.ParseRank(minRank);
    }

    public enum ObjectiveType { Talk, Gather, Defeat, UseItem, Research, Visit, DefeatAny, DefeatGuardian, Explore, Discover, Deliver, ReachRank, CompleteRift }

    [Serializable]
    public class QuestObjectiveDef
    {
        public string type;
        // Talk: npc id · Gather/Deliver/UseItem: item id · Defeat: enemy id · DefeatAny: "any", "element:Fire",
        // "zone:fire_isle" or "tag:x" · DefeatGuardian: guardian id · Research: research id · Visit: place id ·
        // Explore: zone id (count = percent) or area id (count 1) · Discover: zone id · ReachRank: rank ·
        // CompleteRift: "any" or an element.
        public string target;
        public int count = 1;
        public string text;
        public string location;    // place id for the map pin ("glade", "forest_isle:heartland", ...)
        public string npc;         // NPC that shows a "!" while this objective is open
        public string dialogue;    // Talk: dialogue played when talking to the target (completes on end)
        public ObjectiveType Type => Enum.TryParse(type, true, out ObjectiveType t) ? t : ObjectiveType.Visit;
    }

    [Serializable]
    public class QuestDef
    {
        public string id;
        public string title;
        public string category;
        public string giver;
        public string summary;
        public string startDialogue;
        public string completeDialogue;
        public string turnInNpc;
        public string next;
        public QuestObjectiveDef[] objectives = new QuestObjectiveDef[0];
        public int rewardXp;
        public int rewardCoins;
        public MaterialRequirement[] rewardItems = new MaterialRequirement[0];
        public int rewardBond;
        public int rewardResearch;               // research points
        public string[] prereqQuests = new string[0];
        public string prereqRank;
        public string prereqZone;                // must have discovered this zone
        public string zone;                      // where the quest happens (journal grouping, pins)
        public bool autoStart;                   // starts by itself once prerequisites are met (else offered by the giver)
        public bool repeatable;
        public bool hidden;                      // not listed until active (e.g. rift dailies)
    }

    [Serializable]
    public class DialogueLine
    {
        public string speaker;
        public string text;
    }

    [Serializable]
    public class DialogueChoice
    {
        public string text;
        public string next;      // dialogue id to continue with (empty = end)
        public string action;    // optional action keyword handled by DialogueService
    }

    [Serializable]
    public class DialogueDef
    {
        public string id;
        public DialogueLine[] lines = new DialogueLine[0];
        public DialogueChoice[] choices = new DialogueChoice[0];
    }

    [Serializable]
    public class NpcDef
    {
        public string id;
        public string displayName;
        public string role;
        public float voicePitch = 1f;
        public string idleDialogue;
        public string service;     // opened after the greeting: "shop:<id>", "academy", "portal", "bank", "auction"
        public string greeting;    // dialogue played before a service opens (defaults to idleDialogue)
    }

    [Serializable]
    public class ShopEntry
    {
        public string item;
        public int price;
    }

    [Serializable]
    public class ShopDef
    {
        public string id;
        public string displayName;
        public string element;
        public string keeper;
        public ShopEntry[] stock = new ShopEntry[0];
        public float sellRate = 0.5f;
    }

    // ------------------------------------------------------------------ file wrappers

    [Serializable] class ElementsFile { public ElementDef[] elements; public MatchupDef[] matchups; public float defaultMultiplier = 1f; }
    [Serializable] class DragonsFile { public DragonDef[] dragons; public HatchingTexts hatching; }

    /// <summary>[PROPOSED] hatching-scene UI text ({dragon} / {element} are replaced at runtime).</summary>
    [Serializable]
    public class HatchingTexts
    {
        public string acceptChoice = "Yes! Let's be friends forever!";
        public string declineChoice = "Not yet, little one.";
        public string hatchedTitle = "{dragon} hatched!";
        public string hatchedSubtitle = "A baby {element} Dragon";
        public string skipHint = "Esc  Skip";
        public string returnLine = "*wakes up and wiggles* You came back for me!";
    }
    [Serializable] class AbilitiesFile { public AbilityDef[] abilities; }
    [Serializable] class ItemsFile { public ItemDef[] items; }
    [Serializable] class EnemiesFile { public EnemyDef[] enemies; }
    [Serializable] class RanksFile { public RankDef[] ranks; public ResearchDef[] research; }
    [Serializable] class QuestsFile { public QuestDef[] quests; }
    [Serializable] class DialogueFile { public DialogueDef[] dialogues; public NpcDef[] npcs; }
    [Serializable] class ShopsFile { public ShopDef[] shops; }

    /// <summary>
    /// Loads every editable definition from Resources/Data/*.json. Values marked [PROPOSED] in those files are
    /// placeholders pending design approval — they are data, not code, so they can be tuned without recompiling.
    /// </summary>
    public static class GameData
    {
        public static readonly Dictionary<ElementId, ElementDef> Elements = new Dictionary<ElementId, ElementDef>();
        public static readonly Dictionary<ElementId, DragonDef> Dragons = new Dictionary<ElementId, DragonDef>();
        public static HatchingTexts Hatching { get; private set; } = new HatchingTexts();
        public static readonly Dictionary<string, AbilityDef> Abilities = new Dictionary<string, AbilityDef>();
        public static readonly Dictionary<string, ItemDef> Items = new Dictionary<string, ItemDef>();
        public static readonly Dictionary<string, EnemyDef> Enemies = new Dictionary<string, EnemyDef>();
        public static readonly List<RankDef> Ranks = new List<RankDef>();
        public static readonly Dictionary<string, ResearchDef> Research = new Dictionary<string, ResearchDef>();
        public static readonly Dictionary<string, QuestDef> Quests = new Dictionary<string, QuestDef>();
        public static readonly List<QuestDef> QuestOrder = new List<QuestDef>();
        public static readonly Dictionary<string, DialogueDef> Dialogues = new Dictionary<string, DialogueDef>();
        public static readonly Dictionary<string, NpcDef> Npcs = new Dictionary<string, NpcDef>();
        public static readonly Dictionary<string, ShopDef> Shops = new Dictionary<string, ShopDef>();
        public static readonly Dictionary<string, IsleDef> Isles = new Dictionary<string, IsleDef>();
        public static readonly List<IsleDef> IsleOrder = new List<IsleDef>();
        public static ElementMatrix Matrix = new ElementMatrix();
        public static readonly List<string> Warnings = new List<string>();

        public static bool Loaded { get; private set; }

        public static readonly ElementId[] StarterElements =
        {
            ElementId.Fire, ElementId.Ice, ElementId.Forest, ElementId.Ghost,
            ElementId.Rock, ElementId.Mechanical, ElementId.Lightning, ElementId.Air
        };

        public static void LoadAll()
        {
            if (Loaded) return;
            Clear();
            var ef = Read<ElementsFile>("elements");
            foreach (var e in ef.elements) Elements[e.Id] = e;
            Matrix = new ElementMatrix(ef.defaultMultiplier);
            foreach (var m in ef.matchups) Matrix.Set(ParseElement(m.attacker), ParseElement(m.defender), m.multiplier);

            var dragonsFile = Read<DragonsFile>("dragons");
            foreach (var d in dragonsFile.dragons) Dragons[d.Element] = d;
            Hatching = dragonsFile.hatching ?? new HatchingTexts();
            foreach (var a in Read<AbilitiesFile>("abilities").abilities) AddUnique(Abilities, a.id, a, "ability");
            foreach (var i in Read<ItemsFile>("items").items) AddUnique(Items, i.id, i, "item");
            foreach (var e in Read<EnemiesFile>("enemies").enemies) AddUnique(Enemies, e.id, e, "enemy");
            var rf = Read<RanksFile>("ranks");
            Ranks.AddRange(rf.ranks);
            foreach (var r in rf.research) AddUnique(Research, r.id, r, "research");
            foreach (var q in Read<QuestsFile>("quests").quests) { AddUnique(Quests, q.id, q, "quest"); QuestOrder.Add(q); }
            var df = Read<DialogueFile>("dialogue");
            foreach (var d in df.dialogues) AddUnique(Dialogues, d.id, d, "dialogue");
            foreach (var n in df.npcs) AddUnique(Npcs, n.id, n, "npc");
            foreach (var s in Read<ShopsFile>("shops").shops) AddUnique(Shops, s.id, s, "shop");
            var isleFiles = new List<IsleFile>();
            foreach (var ta in Resources.LoadAll<TextAsset>("Data/Isles"))
            {
                IsleFile f = null;
                try { f = JsonUtility.FromJson<IsleFile>(ta.text); }
                catch (Exception e) { Warnings.Add("Isle file " + ta.name + " unreadable: " + e.Message); }
                if (f != null) isleFiles.Add(f);
            }
            isleFiles.Sort((a, b) => (a.isle != null ? a.isle.slot : 99).CompareTo(b.isle != null ? b.isle.slot : 99));
            foreach (var f in isleFiles) AddIsleFile(f);
            ResearchCatalog.Load(Read<ResearchFile>("research"), Read<EvolutionFile>("evolution"));
            Validate();
            Loaded = true;
        }

        /// <summary>Merges one isle file (also used by EditMode tests with JSON text).</summary>
        public static void AddIsleFile(IsleFile f)
        {
            if (f == null) return;
            if (f.isle != null && !string.IsNullOrEmpty(f.isle.id))
            {
                if (Isles.ContainsKey(f.isle.id)) Warnings.Add($"Duplicate isle id '{f.isle.id}' ignored");
                else { Isles[f.isle.id] = f.isle; IsleOrder.Add(f.isle); }
            }
            if (f.abilities != null) foreach (var a in f.abilities) AddUnique(Abilities, a.id, a, "ability");
            if (f.items != null) foreach (var i in f.items) AddUnique(Items, i.id, i, "item");
            if (f.enemies != null) foreach (var e in f.enemies) AddUnique(Enemies, e.id, e, "enemy");
            if (f.quests != null)
                foreach (var q in f.quests)
                {
                    if (string.IsNullOrEmpty(q.id) || Quests.ContainsKey(q.id)) { Warnings.Add($"Duplicate or empty quest id '{q.id}' ignored"); continue; }
                    Quests[q.id] = q;
                    QuestOrder.Add(q);
                }
            if (f.dialogues != null) foreach (var d in f.dialogues) AddUnique(Dialogues, d.id, d, "dialogue");
            if (f.npcs != null) foreach (var n in f.npcs) AddUnique(Npcs, n.id, n, "npc");
            if (f.shops != null) foreach (var s in f.shops) AddUnique(Shops, s.id, s, "shop");
        }

        public static IsleDef Isle(string id) => id != null && Isles.TryGetValue(id, out var d) ? d : null;

        public static IsleDef IsleFor(ElementId e)
        {
            foreach (var i in IsleOrder) if (i.Element == e) return i;
            return null;
        }

        /// <summary>Loads from provided JSON strings (used by EditMode tests without Resources).</summary>
        public static void Clear()
        {
            Elements.Clear(); Dragons.Clear(); Abilities.Clear(); Items.Clear(); Enemies.Clear(); Ranks.Clear();
            Research.Clear(); Quests.Clear(); QuestOrder.Clear(); Dialogues.Clear(); Npcs.Clear(); Shops.Clear();
            Isles.Clear(); IsleOrder.Clear();
            Warnings.Clear();
            Loaded = false;
        }

        static T Read<T>(string file) where T : new()
        {
            var ta = Resources.Load<TextAsset>("Data/" + file);
            if (ta == null)
            {
                Warnings.Add("Missing data file Resources/Data/" + file + ".json");
                Debug.LogError("[GameData] Missing Resources/Data/" + file + ".json");
                return new T();
            }
            return JsonUtility.FromJson<T>(ta.text);
        }

        static void AddUnique<T>(Dictionary<string, T> dict, string id, T value, string kind)
        {
            if (string.IsNullOrEmpty(id)) { Warnings.Add($"{kind} with empty id ignored"); return; }
            if (dict.ContainsKey(id)) { Warnings.Add($"Duplicate {kind} id '{id}' ignored"); return; }
            dict[id] = value;
        }

        static void Validate()
        {
            foreach (var d in Dragons.Values)
            {
                if (!Abilities.ContainsKey(d.basicAbility)) Warnings.Add($"Dragon {d.element}: unknown ability {d.basicAbility}");
                if (!Abilities.ContainsKey(d.skillAbility)) Warnings.Add($"Dragon {d.element}: unknown ability {d.skillAbility}");
            }
            foreach (var e in Enemies.Values)
            {
                if (!Abilities.ContainsKey(e.attackAbility)) Warnings.Add($"Enemy {e.id}: unknown ability {e.attackAbility}");
                foreach (var dr in e.drops) if (!Items.ContainsKey(dr.item)) Warnings.Add($"Enemy {e.id}: unknown drop {dr.item}");
                if (e.abilities != null) foreach (var a in e.abilities) if (!Abilities.ContainsKey(a)) Warnings.Add($"Enemy {e.id}: unknown ability {a}");
                if (e.phases != null)
                    foreach (var ph in e.phases)
                    {
                        if (ph.abilities != null) foreach (var a in ph.abilities) if (!Abilities.ContainsKey(a)) Warnings.Add($"Enemy {e.id}: phase ability {a} unknown");
                        if (!string.IsNullOrEmpty(ph.summon) && !Enemies.ContainsKey(ph.summon)) Warnings.Add($"Enemy {e.id}: phase summon {ph.summon} unknown");
                        if (!string.IsNullOrEmpty(ph.hazard) && !Abilities.ContainsKey(ph.hazard)) Warnings.Add($"Enemy {e.id}: phase hazard {ph.hazard} unknown");
                    }
            }
            foreach (var a in Abilities.Values)
            {
                if (!Enum.TryParse(a.kind, true, out AbilityKind _)) Warnings.Add($"Ability {a.id}: unknown kind '{a.kind}' (treated as Melee)");
                if (!string.IsNullOrEmpty(a.summon) && !Enemies.ContainsKey(a.summon)) Warnings.Add($"Ability {a.id}: summons unknown enemy {a.summon}");
            }
            foreach (var q in QuestOrder)
            {
                if (!string.IsNullOrEmpty(q.next) && !Quests.ContainsKey(q.next)) Warnings.Add($"Quest {q.id}: next quest {q.next} unknown");
                if (q.prereqQuests != null) foreach (var pq in q.prereqQuests) if (!Quests.ContainsKey(pq)) Warnings.Add($"Quest {q.id}: prerequisite {pq} unknown");
                foreach (var o in q.objectives)
                {
                    if (!Enum.TryParse(o.type, true, out ObjectiveType _)) Warnings.Add($"Quest {q.id}: unknown objective type '{o.type}'");
                    if ((o.Type == ObjectiveType.Gather || o.Type == ObjectiveType.Deliver || o.Type == ObjectiveType.UseItem) && !Items.ContainsKey(o.target)) Warnings.Add($"Quest {q.id}: unknown item {o.target}");
                    if (o.Type == ObjectiveType.Defeat && !Enemies.ContainsKey(o.target)) Warnings.Add($"Quest {q.id}: unknown enemy {o.target}");
                    if (o.Type == ObjectiveType.Talk && !Npcs.ContainsKey(o.target)) Warnings.Add($"Quest {q.id}: unknown npc {o.target}");
                    if (!string.IsNullOrEmpty(o.dialogue) && !Dialogues.ContainsKey(o.dialogue)) Warnings.Add($"Quest {q.id}: unknown dialogue {o.dialogue}");
                }
                if (!string.IsNullOrEmpty(q.startDialogue) && !Dialogues.ContainsKey(q.startDialogue)) Warnings.Add($"Quest {q.id}: unknown start dialogue {q.startDialogue}");
                if (!string.IsNullOrEmpty(q.completeDialogue) && !Dialogues.ContainsKey(q.completeDialogue)) Warnings.Add($"Quest {q.id}: unknown complete dialogue {q.completeDialogue}");
                foreach (var r in q.rewardItems) if (!Items.ContainsKey(r.item)) Warnings.Add($"Quest {q.id}: unknown reward item {r.item}");
            }
            foreach (var isle in IsleOrder) ValidateIsle(isle);
            ResearchCatalog.Validate(Warnings);
            foreach (var i in Items.Values)
                if (i.stackLimit < 1 || i.stackLimit > InventoryService.MaxStack)
                    Warnings.Add($"Item {i.id}: stack limit {i.stackLimit} clamped to 1..{InventoryService.MaxStack}");
            foreach (var w in Warnings) Debug.LogWarning("[GameData] " + w);
        }

        static void ValidateIsle(IsleDef i)
        {
            if (i.slot < 1 || i.slot > 20) Warnings.Add($"Isle {i.id}: slot {i.slot} outside 1..20");
            foreach (var other in IsleOrder) if (other != i && other.slot == i.slot) Warnings.Add($"Isle {i.id}: slot {i.slot} also used by {other.id}");
            if (i.landmasses == null || i.landmasses.Length == 0) Warnings.Add($"Isle {i.id}: no landmass");
            foreach (var a in i.areas)
            {
                foreach (var sp in a.spawns) if (!Enemies.ContainsKey(sp.enemy)) Warnings.Add($"Isle {i.id}: area {a.id} spawns unknown enemy {sp.enemy}");
                if (a.unlock != null && !string.IsNullOrEmpty(a.unlock.quest) && !Quests.ContainsKey(a.unlock.quest)) Warnings.Add($"Isle {i.id}: area {a.id} unlock quest {a.unlock.quest} unknown");
            }
            foreach (var g in i.gather) if (!Items.ContainsKey(g.item)) Warnings.Add($"Isle {i.id}: unknown gather item {g.item}");
            foreach (var n in i.npcs) if (!Npcs.ContainsKey(n.npc)) Warnings.Add($"Isle {i.id}: unknown npc {n.npc}");
            if (i.boss != null && !string.IsNullOrEmpty(i.boss.enemy) && !Enemies.ContainsKey(i.boss.enemy)) Warnings.Add($"Isle {i.id}: unknown boss {i.boss.enemy}");
        }

        public static ElementId ParseElement(string s)
        {
            if (string.IsNullOrEmpty(s)) return ElementId.Neutral;
            return Enum.TryParse(s, true, out ElementId e) ? e : ElementId.Neutral;
        }

        public static Rank ParseRank(string s)
        {
            if (string.IsNullOrEmpty(s)) return Rank.F;
            return Enum.TryParse(s, true, out Rank r) ? r : Rank.F;
        }

        public static ItemDef Item(string id) => id != null && Items.TryGetValue(id, out var d) ? d : null;
        public static AbilityDef Ability(string id) => id != null && Abilities.TryGetValue(id, out var d) ? d : null;
        public static ElementDef Element(ElementId id) => Elements.TryGetValue(id, out var d) ? d : null;
        public static RankDef RankInfo(Rank r) => Ranks.Find(x => x.Rank == r);

        /// <summary>Stat multiplier for a rank ([PROPOSED] values in ranks.json; 1 when missing).</summary>
        public static float RankMultiplier(Rank r)
        {
            var d = RankInfo(r);
            return d != null && d.statMultiplier > 0f ? d.statMultiplier : 1f;
        }

        /// <summary>Health, mana, power and defence scaled to a rank (they double each rank).</summary>
        public static StatBlock Scaled(StatBlock b, Rank r)
        {
            float m = RankMultiplier(r);
            return new StatBlock
            {
                health = Mathf.RoundToInt(b.health * m), power = Mathf.RoundToInt(b.power * m), defense = Mathf.RoundToInt(b.defense * m),
                mana = Mathf.RoundToInt(b.mana * m), stamina = b.stamina, moveSpeed = b.moveSpeed
            };
        }

        public static string RankLabel(Rank r) => r == Rank.Legendary ? "Legendary" : r.ToString();
    }

    /// <summary>Editable elemental effectiveness table. Unlisted pairs use the default multiplier.</summary>
    public class ElementMatrix
    {
        readonly Dictionary<(ElementId, ElementId), float> _table = new Dictionary<(ElementId, ElementId), float>();
        public float DefaultMultiplier { get; }

        public ElementMatrix(float defaultMultiplier = 1f) { DefaultMultiplier = defaultMultiplier; }

        public void Set(ElementId attacker, ElementId defender, float multiplier) => _table[(attacker, defender)] = multiplier;

        public float Get(ElementId attacker, ElementId defender)
            => _table.TryGetValue((attacker, defender), out var m) ? m : DefaultMultiplier;
    }
}
