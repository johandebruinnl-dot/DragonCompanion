using System;
using System.Collections.Generic;

namespace DragonCompanion
{
    /// <summary>
    /// Locked → (Available at the giver) → Active → ReadyToTurnIn → Completed. Available quests show a "!" on
    /// their giver; autoStart quests skip that step once their prerequisites are met.
    /// </summary>
    public enum QuestState { Locked, Active, ReadyToTurnIn, Completed, Available }

    [Serializable]
    public class QuestSave
    {
        public string id;
        public string state;
        public int[] counts;
    }

    public class QuestProgress
    {
        public QuestDef Def;
        public QuestState State;
        public int[] Counts;

        public bool ObjectivesDone
        {
            get
            {
                for (int i = 0; i < Def.objectives.Length; i++)
                    if (Counts[i] < Def.objectives[i].count) return false;
                return true;
            }
        }

        /// <summary>Index of the first unfinished objective (or -1).</summary>
        public int CurrentObjective
        {
            get
            {
                for (int i = 0; i < Def.objectives.Length; i++) if (Counts[i] < Def.objectives[i].count) return i;
                return -1;
            }
        }

        public bool IsOpen => State == QuestState.Active || State == QuestState.ReadyToTurnIn;
    }

    /// <summary>Receives quest rewards; implemented by the game session so quests stay engine-agnostic.</summary>
    public interface IRewardSink
    {
        void GrantXp(int amount);
        void GrantCoins(int amount);
        int GrantItem(string itemId, int amount);   // returns overflow
        void GrantBond(int amount);
    }

    /// <summary>World facts quests depend on (prerequisites, deliveries, rank objectives).</summary>
    public interface IQuestContext
    {
        Rank Rank { get; }
        bool HasDiscovered(string zoneId);
        int ItemCount(string itemId);
        bool ConsumeItem(string itemId, int count);
        void GrantResearchPoints(int amount);
    }

    /// <summary>
    /// Event-driven quest progress: gameplay reports what happened (gathered, calmed, talked, explored…)
    /// and matching active objectives advance. Rewards are granted through IRewardSink on completion.
    /// Several quests can be active at once; the HUD shows the tracked one.
    /// </summary>
    public class QuestService
    {
        readonly Dictionary<string, QuestProgress> _quests = new Dictionary<string, QuestProgress>();
        readonly List<QuestDef> _order;
        readonly IRewardSink _rewards;
        public IQuestContext Context;
        string _trackedId;

        public event Action<QuestProgress> Started;
        public event Action<QuestProgress> Offered;
        public event Action<QuestProgress> Progressed;
        public event Action<QuestProgress> ReadyToTurnIn;
        public event Action<QuestProgress> Completed;

        public QuestService(IEnumerable<QuestDef> defs, IRewardSink rewards, IQuestContext context = null)
        {
            _order = new List<QuestDef>(defs);
            _rewards = rewards;
            Context = context;
            foreach (var d in _order)
                _quests[d.id] = new QuestProgress { Def = d, State = QuestState.Locked, Counts = new int[d.objectives.Length] };
        }

        public QuestProgress Get(string id) => id != null && _quests.TryGetValue(id, out var q) ? q : null;

        public IEnumerable<QuestProgress> All { get { foreach (var d in _order) yield return _quests[d.id]; } }

        /// <summary>The quest the HUD tracker follows: the chosen one if still open, else the first open quest of the
        /// zone you are in, else the first open quest.</summary>
        public QuestProgress Tracked
        {
            get
            {
                var t = Get(_trackedId);
                if (t != null && t.IsOpen) return t;
                if (_zone != null)
                    foreach (var d in _order)
                        if (_quests[d.id].IsOpen && ZoneOf(d) == _zone) return _quests[d.id];
                foreach (var d in _order)
                {
                    var q = _quests[d.id];
                    if (q.IsOpen) return q;
                }
                return null;
            }
        }

        public string TrackedId { get => Tracked?.Def.id; set => _trackedId = value; }

        string _zone, _homeZone;
        string ZoneOf(QuestDef d) => string.IsNullOrEmpty(d.zone) ? _homeZone : d.zone;

        /// <summary>The zone the player is in, so the tracker falls back to a quest from there (quests without a zone
        /// belong to <paramref name="homeZoneId"/>). Keeps the tracked quest.</summary>
        public void SetZone(string zoneId, string homeZoneId)
        {
            _zone = zoneId;
            _homeZone = homeZoneId;
        }

        /// <summary>After travel: when the tracked quest happens in another zone, follow the first open quest of this
        /// zone instead. Stays put if there is none.</summary>
        public void FollowZone(string zoneId, string homeZoneId)
        {
            SetZone(zoneId, homeZoneId);
            var t = Tracked;
            if (t != null && ZoneOf(t.Def) == zoneId) return;
            foreach (var d in _order)
                if (_quests[d.id].IsOpen && ZoneOf(d) == zoneId) { _trackedId = d.id; return; }
        }

        public bool AllCompleted
        {
            get { foreach (var q in _quests.Values) if (q.State != QuestState.Completed && !q.Def.repeatable) return false; return true; }
        }

        public bool PrerequisitesMet(QuestDef d)
        {
            if (d.prereqQuests != null)
                foreach (var p in d.prereqQuests)
                {
                    var pq = Get(p);
                    if (pq == null || pq.State != QuestState.Completed) return false;
                }
            if (Context != null)
            {
                if (!string.IsNullOrEmpty(d.prereqRank) && Context.Rank < GameData.ParseRank(d.prereqRank)) return false;
                if (!string.IsNullOrEmpty(d.prereqZone) && !Context.HasDiscovered(d.prereqZone)) return false;
            }
            else if (!string.IsNullOrEmpty(d.prereqRank) || !string.IsNullOrEmpty(d.prereqZone)) return false;
            return true;
        }

        /// <summary>
        /// Moves locked quests whose prerequisites are met to Available (or starts autoStart ones), and refreshes
        /// state-based objectives (deliveries, rank, discovery). Call after anything that may change them.
        /// </summary>
        public void Refresh()
        {
            foreach (var d in _order)
            {
                var q = _quests[d.id];
                if (q.State == QuestState.Locked && HasPrerequisites(d) && PrerequisitesMet(d))
                {
                    if (d.autoStart) Start(d.id);
                    else { q.State = QuestState.Available; Offered?.Invoke(q); }
                }
            }
            if (Context == null) return;
            foreach (var d in _order)
            {
                var q = _quests[d.id];
                if (q.State != QuestState.Active && q.State != QuestState.ReadyToTurnIn) continue;
                bool changed = false;
                for (int i = 0; i < d.objectives.Length; i++)
                {
                    var o = d.objectives[i];
                    int value = -1;
                    switch (o.Type)
                    {
                        case ObjectiveType.Deliver: value = Math.Min(o.count, Context.ItemCount(o.target)); break;
                        case ObjectiveType.ReachRank: value = Context.Rank >= GameData.ParseRank(o.target) ? o.count : 0; break;
                        case ObjectiveType.Discover: value = Context.HasDiscovered(o.target) ? o.count : 0; break;
                    }
                    if (value < 0 || value == q.Counts[i]) continue;
                    // Deliveries can go back down (items sold or used); everything else only goes up.
                    if (value < q.Counts[i] && o.Type != ObjectiveType.Deliver) continue;
                    q.Counts[i] = value;
                    changed = true;
                }
                if (!changed) continue;
                if (q.State == QuestState.ReadyToTurnIn && !q.ObjectivesDone) q.State = QuestState.Active;
                Progressed?.Invoke(q);
                CheckReady(q);
            }
        }

        /// <summary>Quests chained only by "next" (no prerequisites) wait for their predecessor to start them.</summary>
        static bool HasPrerequisites(QuestDef d) =>
            (d.prereqQuests != null && d.prereqQuests.Length > 0) || !string.IsNullOrEmpty(d.prereqRank) || !string.IsNullOrEmpty(d.prereqZone);

        public bool Start(string id)
        {
            var q = Get(id);
            if (q == null || (q.State != QuestState.Locked && q.State != QuestState.Available)) return false;
            q.State = QuestState.Active;
            for (int i = 0; i < q.Counts.Length; i++) q.Counts[i] = 0;
            Started?.Invoke(q);
            Refresh();
            CheckReady(q);
            return true;
        }

        /// <summary>Accepts every quest this NPC is offering. Returns the started quests.</summary>
        public List<QuestProgress> AcceptFrom(string npcId)
        {
            var list = new List<QuestProgress>();
            foreach (var d in _order)
            {
                var q = _quests[d.id];
                if (q.State == QuestState.Available && d.giver == npcId && Start(d.id)) list.Add(q);
            }
            return list;
        }

        public bool Offers(string npcId)
        {
            foreach (var d in _order) if (_quests[d.id].State == QuestState.Available && d.giver == npcId) return true;
            return false;
        }

        /// <summary>Reports a gameplay event. Returns true if any objective advanced.</summary>
        public bool Report(ObjectiveType type, string target, int amount = 1)
        {
            bool any = false;
            foreach (var d in _order)
            {
                var q = _quests[d.id];
                if (q.State != QuestState.Active) continue;
                bool advanced = false;
                for (int i = 0; i < d.objectives.Length; i++)
                {
                    var o = d.objectives[i];
                    if (o.Type != type || !string.Equals(o.target, target, StringComparison.OrdinalIgnoreCase) || q.Counts[i] >= o.count) continue;
                    q.Counts[i] = Math.Min(o.count, q.Counts[i] + amount);
                    advanced = true;
                }
                if (advanced) { any = true; Progressed?.Invoke(q); }
                CheckReady(q);
            }
            return any;
        }

        /// <summary>Raises an objective to an absolute value (exploration percent, rift score…). Never lowers it.</summary>
        public bool ReportAtLeast(ObjectiveType type, string target, int value)
        {
            bool any = false;
            foreach (var d in _order)
            {
                var q = _quests[d.id];
                if (q.State != QuestState.Active) continue;
                bool advanced = false;
                for (int i = 0; i < d.objectives.Length; i++)
                {
                    var o = d.objectives[i];
                    if (o.Type != type || !string.Equals(o.target, target, StringComparison.OrdinalIgnoreCase)) continue;
                    int v = Math.Min(o.count, value);
                    if (v <= q.Counts[i]) continue;
                    q.Counts[i] = v;
                    advanced = true;
                }
                if (advanced) { any = true; Progressed?.Invoke(q); }
                CheckReady(q);
            }
            return any;
        }

        /// <summary>A creature was calmed: advances Defeat (by id) and DefeatAny (any / element / zone / tags).</summary>
        public bool ReportDefeat(string enemyId, ElementId element, string zoneId, IEnumerable<string> tags = null)
        {
            bool any = Report(ObjectiveType.Defeat, enemyId);
            any |= Report(ObjectiveType.DefeatAny, "any");
            any |= Report(ObjectiveType.DefeatAny, "id:" + enemyId);
            any |= Report(ObjectiveType.DefeatAny, "element:" + element);
            if (!string.IsNullOrEmpty(zoneId)) any |= Report(ObjectiveType.DefeatAny, "zone:" + zoneId);
            if (tags != null) foreach (var t in tags) any |= Report(ObjectiveType.DefeatAny, "tag:" + t);
            return any;
        }

        /// <summary>The Talk objective (if any) that is waiting for this NPC, with its dialogue.</summary>
        public (QuestProgress quest, int objective) PendingTalk(string npcId)
        {
            foreach (var d in _order)
            {
                var q = _quests[d.id];
                if (q.State != QuestState.Active) continue;
                for (int i = 0; i < d.objectives.Length; i++)
                {
                    var o = d.objectives[i];
                    if (o.Type == ObjectiveType.Talk && o.target == npcId && q.Counts[i] < o.count) return (q, i);
                }
            }
            return (null, -1);
        }

        void CheckReady(QuestProgress q)
        {
            if (q.State != QuestState.Active || !q.ObjectivesDone) return;
            if (string.IsNullOrEmpty(q.Def.turnInNpc)) Complete(q);
            else
            {
                q.State = QuestState.ReadyToTurnIn;
                ReadyToTurnIn?.Invoke(q);
            }
        }

        /// <summary>Turns in every ready quest whose turn-in NPC is this one. Returns completed quests.</summary>
        public List<QuestProgress> TurnInAt(string npcId)
        {
            var done = new List<QuestProgress>();
            Refresh();
            foreach (var d in _order)
            {
                var q = _quests[d.id];
                if (q.State != QuestState.ReadyToTurnIn || d.turnInNpc != npcId) continue;
                if (!ConsumeDeliveries(q)) continue;
                Complete(q);
                done.Add(q);
            }
            return done;
        }

        bool ConsumeDeliveries(QuestProgress q)
        {
            if (Context == null) return true;
            foreach (var o in q.Def.objectives)
                if (o.Type == ObjectiveType.Deliver && Context.ItemCount(o.target) < o.count) return false;
            foreach (var o in q.Def.objectives)
                if (o.Type == ObjectiveType.Deliver) Context.ConsumeItem(o.target, o.count);
            return true;
        }

        void Complete(QuestProgress q)
        {
            q.State = QuestState.Completed;
            var d = q.Def;
            if (_rewards != null)
            {
                if (d.rewardXp > 0) _rewards.GrantXp(d.rewardXp);
                if (d.rewardCoins > 0) _rewards.GrantCoins(d.rewardCoins);
                foreach (var it in d.rewardItems) _rewards.GrantItem(it.item, it.count);
                if (d.rewardBond > 0) _rewards.GrantBond(d.rewardBond);
            }
            if (d.rewardResearch > 0) Context?.GrantResearchPoints(d.rewardResearch);
            Completed?.Invoke(q);
            if (d.repeatable) { q.State = QuestState.Locked; for (int i = 0; i < q.Counts.Length; i++) q.Counts[i] = 0; }
            if (!string.IsNullOrEmpty(d.next)) Start(d.next);
            Refresh();
        }

        public List<QuestSave> ToSave()
        {
            var list = new List<QuestSave>();
            foreach (var d in _order)
            {
                var q = _quests[d.id];
                list.Add(new QuestSave { id = d.id, state = q.State.ToString(), counts = (int[])q.Counts.Clone() });
            }
            return list;
        }

        public void LoadFrom(List<QuestSave> data)
        {
            if (data == null) return;
            foreach (var s in data)
            {
                var q = Get(s.id);
                if (q == null) continue;
                q.State = Enum.TryParse(s.state, out QuestState st) ? st : QuestState.Locked;
                for (int i = 0; i < q.Counts.Length; i++)
                    q.Counts[i] = s.counts != null && i < s.counts.Length ? Math.Max(0, Math.Min(q.Def.objectives[i].count, s.counts[i])) : 0;
            }
        }
    }
}
