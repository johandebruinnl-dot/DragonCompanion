using System;
using System.Collections.Generic;

namespace DragonCompanion
{
    public enum TravelBlock { None, UnknownZone, RankTooLow, QuestNeeded, AlreadyThere }

    /// <summary>
    /// Pure travel rules and discovery state (no rendering): which zone the player is in, which isles have
    /// been discovered and which portals are attuned. Explorer mode (testing) opens every isle.
    /// </summary>
    public class ZoneService
    {
        public const string Mother = MotherIslandLayout.ZoneId;

        public string Current { get; private set; } = Mother;
        public readonly HashSet<string> Discovered = new HashSet<string> { Mother };
        public readonly HashSet<string> Attuned = new HashSet<string>();
        public bool ExplorerMode;

        public event Action<string> ZoneDiscovered;
        public event Action<string> PortalAttuned;

        readonly Func<string, IsleDef> _isle;
        public ZoneService(Func<string, IsleDef> isleLookup) { _isle = isleLookup; }

        public bool IsMother => Current == Mother;

        public TravelBlock CanTravel(string zoneId, Rank rank, Func<string, bool> questCompleted)
        {
            if (zoneId == Current) return TravelBlock.AlreadyThere;
            if (zoneId == Mother) return TravelBlock.None;
            var isle = _isle?.Invoke(zoneId);
            if (isle == null) return TravelBlock.UnknownZone;
            if (ExplorerMode) return TravelBlock.None;
            if (rank < isle.MinRank) return TravelBlock.RankTooLow;
            if (!string.IsNullOrEmpty(isle.unlockQuest) && (questCompleted == null || !questCompleted(isle.unlockQuest))) return TravelBlock.QuestNeeded;
            return TravelBlock.None;
        }

        /// <summary>Called when the player arrives in a zone; returns true the first time it is discovered.</summary>
        public bool Arrive(string zoneId)
        {
            Current = zoneId;
            if (!Discovered.Add(zoneId)) return false;
            ZoneDiscovered?.Invoke(zoneId);
            return true;
        }

        /// <summary>Marks an isle's portal as usable (its rank / quest requirement was met at least once).</summary>
        public bool Attune(string zoneId)
        {
            if (!Attuned.Add(zoneId)) return false;
            PortalAttuned?.Invoke(zoneId);
            return true;
        }

        public void Restore(string current, IEnumerable<string> discovered, IEnumerable<string> attuned)
        {
            Discovered.Clear();
            Discovered.Add(Mother);
            if (discovered != null) foreach (var d in discovered) if (!string.IsNullOrEmpty(d)) Discovered.Add(d);
            Attuned.Clear();
            if (attuned != null) foreach (var a in attuned) if (!string.IsNullOrEmpty(a)) Attuned.Add(a);
            Current = string.IsNullOrEmpty(current) ? Mother : current;
        }

        public static string BlockMessage(TravelBlock b, IsleDef isle)
        {
            switch (b)
            {
                case TravelBlock.RankTooLow: return $"{isle?.displayName} needs rank {isle?.minRank}. Keep training with your dragon!";
                case TravelBlock.QuestNeeded:
                    var q = isle != null ? GameData.Quests.TryGetValue(isle.unlockQuest ?? "", out var d) ? d : null : null;
                    return q != null ? $"Finish \"{q.title}\" first." : "This portal is still asleep.";
                case TravelBlock.UnknownZone: return "That place is lost in the clouds.";
                case TravelBlock.AlreadyThere: return "You are already here!";
                default: return "";
            }
        }
    }
}
