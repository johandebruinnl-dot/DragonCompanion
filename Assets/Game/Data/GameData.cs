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

    public enum AbilityKind { Melee, Projectile, AreaAtTarget, AreaAroundSelf, Heal, Shield }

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
        public ElementId Element => GameData.ParseElement(element);
        public AbilityKind Kind => (AbilityKind)Enum.Parse(typeof(AbilityKind), kind);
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
        public ItemType Type => (ItemType)Enum.Parse(typeof(ItemType), type);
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
    }

    public enum ObjectiveType { Talk, Gather, Defeat, UseItem, Research, Visit }

    [Serializable]
    public class QuestObjectiveDef
    {
        public string type;
        public string target;      // npc id, item id, enemy id, research id or place id
        public int count = 1;
        public string text;
        public ObjectiveType Type => (ObjectiveType)Enum.Parse(typeof(ObjectiveType), type);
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
            Validate();
            Loaded = true;
        }

        /// <summary>Loads from provided JSON strings (used by EditMode tests without Resources).</summary>
        public static void Clear()
        {
            Elements.Clear(); Dragons.Clear(); Abilities.Clear(); Items.Clear(); Enemies.Clear(); Ranks.Clear();
            Research.Clear(); Quests.Clear(); QuestOrder.Clear(); Dialogues.Clear(); Npcs.Clear(); Shops.Clear();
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
            }
            foreach (var i in Items.Values)
                if (i.stackLimit < 1 || i.stackLimit > InventoryService.MaxStack)
                    Warnings.Add($"Item {i.id}: stack limit {i.stackLimit} clamped to 1..{InventoryService.MaxStack}");
            foreach (var w in Warnings) Debug.LogWarning("[GameData] " + w);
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
