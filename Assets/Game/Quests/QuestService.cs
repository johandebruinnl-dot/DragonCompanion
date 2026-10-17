using System;
using System.Collections.Generic;

namespace DragonCompanion
{
    public enum QuestState { Locked, Active, ReadyToTurnIn, Completed }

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
    }

    /// <summary>Receives quest rewards; implemented by the game session so quests stay engine-agnostic.</summary>
    public interface IRewardSink
    {
        void GrantXp(int amount);
        void GrantCoins(int amount);
        int GrantItem(string itemId, int amount);   // returns overflow
        void GrantBond(int amount);
    }

    /// <summary>
    /// Event-driven quest progress: gameplay reports what happened (gathered, calmed, talked, researched…)
    /// and matching active objectives advance. Rewards are granted through IRewardSink on completion.
    /// </summary>
    public class QuestService
    {
        readonly Dictionary<string, QuestProgress> _quests = new Dictionary<string, QuestProgress>();
        readonly List<QuestDef> _order;
        readonly IRewardSink _rewards;

        public event Action<QuestProgress> Started;
        public event Action<QuestProgress> Progressed;
        public event Action<QuestProgress> ReadyToTurnIn;
        public event Action<QuestProgress> Completed;

        public QuestService(IEnumerable<QuestDef> defs, IRewardSink rewards)
        {
            _order = new List<QuestDef>(defs);
            _rewards = rewards;
            foreach (var d in _order)
                _quests[d.id] = new QuestProgress { Def = d, State = QuestState.Locked, Counts = new int[d.objectives.Length] };
        }

        public QuestProgress Get(string id) => id != null && _quests.TryGetValue(id, out var q) ? q : null;

        public IEnumerable<QuestProgress> All { get { foreach (var d in _order) yield return _quests[d.id]; } }

        /// <summary>First active or ready quest — what the HUD tracker shows.</summary>
        public QuestProgress Tracked
        {
            get
            {
                foreach (var d in _order)
                {
                    var q = _quests[d.id];
                    if (q.State == QuestState.Active || q.State == QuestState.ReadyToTurnIn) return q;
                }
                return null;
            }
        }

        public bool AllCompleted
        {
            get { foreach (var q in _quests.Values) if (q.State != QuestState.Completed) return false; return true; }
        }

        public bool Start(string id)
        {
            var q = Get(id);
            if (q == null || q.State != QuestState.Locked) return false;
            q.State = QuestState.Active;
            for (int i = 0; i < q.Counts.Length; i++) q.Counts[i] = 0;
            Started?.Invoke(q);
            CheckReady(q);
            return true;
        }

        /// <summary>Reports a gameplay event. Returns true if any objective advanced.</summary>
        public bool Report(ObjectiveType type, string target, int amount = 1)
        {
            bool any = false;
            foreach (var d in _order)
            {
                var q = _quests[d.id];
                if (q.State != QuestState.Active) continue;
                for (int i = 0; i < d.objectives.Length; i++)
                {
                    var o = d.objectives[i];
                    if (o.Type != type || o.target != target || q.Counts[i] >= o.count) continue;
                    q.Counts[i] = Math.Min(o.count, q.Counts[i] + amount);
                    any = true;
                    Progressed?.Invoke(q);
                }
                CheckReady(q);
            }
            return any;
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
            foreach (var d in _order)
            {
                var q = _quests[d.id];
                if (q.State == QuestState.ReadyToTurnIn && d.turnInNpc == npcId)
                {
                    Complete(q);
                    done.Add(q);
                }
            }
            return done;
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
            Completed?.Invoke(q);
            if (!string.IsNullOrEmpty(d.next)) Start(d.next);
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
