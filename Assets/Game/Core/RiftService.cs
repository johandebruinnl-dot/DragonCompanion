using System;
using System.Collections.Generic;

namespace DragonCompanion
{
    public enum RiftChallenge { ResourceRush, CreatureGauntlet, Survive }

    /// <summary>One challenge type as tuned in Resources/Data/rifts.json.</summary>
    [Serializable]
    public class RiftChallengeConfig
    {
        public string type;
        public string title;
        public string goal;              // "{n}" = target, "{s}" = seconds
        public float seconds = 60f;
        public int baseTarget = 8;       // motes / creatures / shields
        public float targetPerRank;      // added per rank step above F
        public float weight = 1f;        // chance to be picked
        public RiftChallenge Type => Enum.TryParse(type, true, out RiftChallenge c) ? c : RiftChallenge.ResourceRush;
    }

    /// <summary>[PROPOSED] Rift tuning (Resources/Data/rifts.json). Every value is data, not code.</summary>
    [Serializable]
    public class RiftConfig
    {
        public float firstOpenMin = 60f, firstOpenMax = 90f;    // the first fissure of a play session
        public float intervalMin = 240f, intervalMax = 360f;    // then every 4-6 minutes
        public float openSeconds = 180f;                         // a fissure stays open for 3 minutes
        public float questOpenDelay = 15f;                       // when a quest asks for a rift and none is open
        public int coinsBase = 25, coinsPerRank = 15;
        public int researchBase = 1;
        public float researchPerRank = 0.5f;
        public int materialKinds = 2, materialMin = 2, materialMax = 4;
        public string fallbackMaterial = "rift_shard";
        public int fallbackPerRank = 1;
        public int consolationCoins = 5;
        public float hazardEvery = 1.5f, hazardEveryPerRank = -0.08f, hazardEveryMin = 0.7f;
        public float hazardRadius = 1.7f, hazardWarn = 1.3f;
        public int historyCap = 20;
        public int arenaSlot = 12;
        public RiftChallengeConfig[] challenges = new RiftChallengeConfig[0];

        public RiftChallengeConfig Challenge(RiftChallenge c)
        {
            foreach (var x in challenges) if (x.Type == c) return x;
            return new RiftChallengeConfig { type = c.ToString(), title = c.ToString(), seconds = c == RiftChallenge.Survive ? 45f : 60f, baseTarget = c == RiftChallenge.Survive ? 3 : 6 };
        }
    }

    /// <summary>An open fissure on Mother Island.</summary>
    public class RiftInstance
    {
        public int Number;
        public ElementId Element;
        public Rank Rank;
        public RiftChallenge Challenge;
        public float X, Z;               // world position of the crack
        public float TimeLeft;           // seconds before it seals by itself
        public bool Entered;
        public int Seed;
        public string ZoneId => "rift_" + Number;
    }

    /// <summary>A challenge in progress inside a rift pocket. Pure rules: the session reports what happened.</summary>
    public class RiftRun
    {
        public RiftInstance Rift;
        public RiftChallenge Challenge;
        public int Target;               // motes to collect / creatures to calm
        public float Duration, TimeLeft;
        public int Progress;
        public int Shields, MaxShields;  // Survive: a pop that catches you costs a shield
        public bool Started, Finished, Success;
        public int Hits;

        public event Action<RiftRun> Ended;

        public void Begin() { if (!Started) { Started = true; TimeLeft = Duration; } }

        public void Tick(float dt)
        {
            if (!Started || Finished) return;
            TimeLeft -= dt;
            if (TimeLeft > 0f) return;
            TimeLeft = 0f;
            // Survive is won by lasting; the others are lost when time runs out.
            Finish(Challenge == RiftChallenge.Survive && Shields > 0);
        }

        /// <summary>A mote collected or a creature calmed.</summary>
        public bool Score(int amount = 1)
        {
            if (!Started || Finished || Challenge == RiftChallenge.Survive) return false;
            Progress = Math.Min(Target, Progress + amount);
            if (Progress >= Target) Finish(true);
            return true;
        }

        /// <summary>Survive: a telegraph popped on you.</summary>
        public bool Hit()
        {
            if (!Started || Finished || Challenge != RiftChallenge.Survive) return false;
            Hits++;
            Shields = Math.Max(0, Shields - 1);
            if (Shields == 0) Finish(false);
            return true;
        }

        public void Abandon() { if (!Finished) Finish(false); }

        void Finish(bool success)
        {
            Finished = true;
            Success = success;
            Ended?.Invoke(this);
        }
    }

    public class RiftReward
    {
        public int Coins, Research;
        public readonly List<MaterialRequirement> Items = new List<MaterialRequirement>();
    }

    /// <summary>
    /// Rifts on Mother Island, independent of rendering: every 4-6 minutes (data) a fissure opens at a random
    /// valid spot for 3 minutes. Its element is random and its difficulty follows the tamer's rank. Entering
    /// starts a short challenge (resource rush, creature gauntlet or survive); the result pays element
    /// materials, research points and coins. The session supplies spots, rank and item lookups.
    /// </summary>
    public class RiftService
    {
        public readonly RiftConfig Config;
        public RiftInstance Current { get; private set; }
        public RiftRun Run { get; private set; }
        public float NextOpenIn { get; private set; }
        public int OpenedCount { get; private set; }

        /// <summary>Returns a free spot (x, z) for a fissure, or false when none is available right now.</summary>
        public Func<Random, (bool ok, float x, float z)> PickSpot;
        public Func<Rank> CurrentRank = () => Rank.F;

        public event Action<RiftInstance> Opened;
        public event Action<RiftInstance> Closed;

        readonly Random _rng;

        public static readonly ElementId[] Elements =
        {
            ElementId.Fire, ElementId.Ice, ElementId.Forest, ElementId.Ghost, ElementId.Rock, ElementId.Mechanical, ElementId.Lightning, ElementId.Air
        };

        public RiftService(RiftConfig config, int seed)
        {
            Config = config ?? new RiftConfig();
            _rng = new Random(seed);
            NextOpenIn = Range(Config.firstOpenMin, Config.firstOpenMax);
        }

        float Range(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        /// <summary>Counts down to the next fissure and closes an unvisited one when its time is up.</summary>
        public void Tick(float dt, bool canOpen)
        {
            if (Current == null)
            {
                if (!canOpen) return;
                NextOpenIn -= dt;
                if (NextOpenIn <= 0f && Open() == null) NextOpenIn = 10f;   // no free spot right now: try again soon
                return;
            }
            if (Current.Entered) return;
            Current.TimeLeft -= dt;
            if (Current.TimeLeft <= 0f) Close();
        }

        public ElementId PickElement() => Elements[_rng.Next(Elements.Length)];

        public RiftChallenge PickChallenge()
        {
            float total = 0f;
            var kinds = (RiftChallenge[])Enum.GetValues(typeof(RiftChallenge));
            foreach (var k in kinds) total += Math.Max(0f, Config.Challenge(k).weight);
            if (total <= 0f) return kinds[_rng.Next(kinds.Length)];
            float r = (float)_rng.NextDouble() * total;
            foreach (var k in kinds)
            {
                r -= Math.Max(0f, Config.Challenge(k).weight);
                if (r <= 0f) return k;
            }
            return kinds[kinds.Length - 1];
        }

        /// <summary>Opens a fissure now (random element / challenge / spot unless given). Null when no spot fits.</summary>
        public RiftInstance Open(ElementId? element = null, RiftChallenge? challenge = null, float? x = null, float? z = null)
        {
            if (Current != null) return null;
            float px, pz;
            if (x.HasValue && z.HasValue) { px = x.Value; pz = z.Value; }
            else
            {
                if (PickSpot == null) return null;
                var spot = PickSpot(_rng);
                if (!spot.ok) return null;
                px = spot.x; pz = spot.z;
            }
            OpenedCount++;
            Current = new RiftInstance
            {
                Number = OpenedCount,
                Element = element ?? PickElement(),
                Challenge = challenge ?? PickChallenge(),
                Rank = CurrentRank != null ? CurrentRank() : Rank.F,
                X = px, Z = pz,
                TimeLeft = Config.openSeconds,
                Seed = _rng.Next(1, 999999)
            };
            Opened?.Invoke(Current);
            return Current;
        }

        /// <summary>Seals the current fissure and schedules the next one.</summary>
        public void Close()
        {
            if (Current == null) return;
            var c = Current;
            Current = null;
            Run = null;
            NextOpenIn = Range(Config.intervalMin, Config.intervalMax);
            Closed?.Invoke(c);
        }

        /// <summary>Asks for a fissure soon (used when a quest needs one).</summary>
        public void Hurry(float seconds)
        {
            if (Current == null && NextOpenIn > seconds) NextOpenIn = seconds;
        }

        public static int TargetFor(RiftConfig cfg, RiftChallenge c, Rank rank)
        {
            var ch = cfg.Challenge(c);
            return Math.Max(1, ch.baseTarget + (int)Math.Floor(ch.targetPerRank * (int)rank));
        }

        /// <summary>Seconds between telegraph waves in Survive (faster at higher ranks).</summary>
        public static float HazardInterval(RiftConfig cfg, Rank rank) => Math.Max(cfg.hazardEveryMin, cfg.hazardEvery + cfg.hazardEveryPerRank * (int)rank);

        /// <summary>Marks the fissure as entered (it stays until the run ends) and creates its run.</summary>
        public RiftRun Enter()
        {
            if (Current == null) return null;
            Current.Entered = true;
            var ch = Config.Challenge(Current.Challenge);
            Run = new RiftRun
            {
                Rift = Current,
                Challenge = Current.Challenge,
                Duration = ch.seconds,
                TimeLeft = ch.seconds,
                Target = Current.Challenge == RiftChallenge.Survive ? 0 : TargetFor(Config, Current.Challenge, Current.Rank),
                MaxShields = Current.Challenge == RiftChallenge.Survive ? TargetFor(Config, RiftChallenge.Survive, Rank.F) : 0
            };
            Run.Shields = Run.MaxShields;
            return Run;
        }

        public string Goal(RiftRun run)
        {
            var ch = Config.Challenge(run.Challenge);
            string g = string.IsNullOrEmpty(ch.goal) ? ch.title : ch.goal;
            return g.Replace("{n}", run.Target.ToString()).Replace("{s}", ((int)run.Duration).ToString());
        }

        /// <summary>
        /// The reward for a finished run. Success pays coins and research scaled by rank, plus a few element
        /// materials (Common / Uncommon materials of the rift's element, or the fallback rift shard). A failed run
        /// pays a small consolation in coins.
        /// </summary>
        public static RiftReward RewardFor(RiftConfig cfg, RiftInstance rift, bool success, IList<string> elementMaterials, Random rng)
        {
            var r = new RiftReward();
            int rank = (int)rift.Rank;
            if (!success) { r.Coins = cfg.consolationCoins; return r; }
            r.Coins = cfg.coinsBase + cfg.coinsPerRank * rank;
            r.Research = cfg.researchBase + (int)Math.Floor(cfg.researchPerRank * rank);
            var pool = new List<string>(elementMaterials ?? new string[0]);
            int kinds = Math.Min(cfg.materialKinds, pool.Count);
            for (int i = 0; i < kinds; i++)
            {
                int pick = rng.Next(pool.Count);
                r.Items.Add(new MaterialRequirement { item = pool[pick], count = rng.Next(cfg.materialMin, cfg.materialMax + 1) + rank / 2 });
                pool.RemoveAt(pick);
            }
            if (r.Items.Count == 0 && !string.IsNullOrEmpty(cfg.fallbackMaterial))
                r.Items.Add(new MaterialRequirement { item = cfg.fallbackMaterial, count = rng.Next(cfg.materialMin, cfg.materialMax + 1) + cfg.fallbackPerRank * rank });
            return r;
        }

        /// <summary>Resolves the finished run: computes the reward and seals the fissure.</summary>
        public RiftReward Resolve(Func<ElementId, IList<string>> materialsFor)
        {
            if (Run == null || !Run.Finished || Current == null) return null;
            var reward = RewardFor(Config, Current, Run.Success, materialsFor?.Invoke(Current.Element), _rng);
            return reward;
        }

        /// <summary>History line kept in the save: "element:challenge:won|lost".</summary>
        public static string HistoryEntry(RiftRun run) => $"{run.Rift.Element}:{run.Challenge}:{(run.Success ? "won" : "lost")}";

        /// <summary>Materials a rift of this element can pay: Common / Uncommon materials of that element.</summary>
        public static List<string> MaterialsFor(ElementId e, IEnumerable<ItemDef> items)
        {
            var list = new List<string>();
            foreach (var i in items)
            {
                if (i == null || i.Type != ItemType.Material || GameData.ParseElement(i.element) != e) continue;
                string rar = i.rarity ?? "";
                if (!rar.Equals("Common", StringComparison.OrdinalIgnoreCase) && !rar.Equals("Uncommon", StringComparison.OrdinalIgnoreCase)) continue;
                list.Add(i.id);
            }
            list.Sort(StringComparer.Ordinal);
            return list;
        }
    }
}
