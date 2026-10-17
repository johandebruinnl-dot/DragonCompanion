using System;
using UnityEngine;

namespace DragonCompanion
{
    public enum NoticeKind { Info, Item, Quest, Reward, Warning, Rank }

    public enum MusicState { Exploration, Alert, Combat, Boss, Victory }

    /// <summary>
    /// Lightweight global event hub that decouples simulation/services from presentation (UI, audio, VFX).
    /// Reset() is called by the bootstrap so stale listeners never survive a restart.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<string, NoticeKind> Notice;
        public static event Action<string, int> ItemCollected;            // itemId, amount
        public static event Action<string> InventoryFull;                  // itemId
        public static event Action<int> XpGained;
        public static event Action<Rank> RankChanged;
        public static event Action<int, int> SameRankWin;                  // current wins, required
        public static event Action<int> CoinsChanged;
        public static event Action<string> EnemyCalmed;                    // enemy def id
        public static event Action<MusicState> MusicStateRequested;
        public static event Action<string> UiSound;                        // sound id
        public static event Action<string, string> DialogueVoice;          // speaker id, text
        public static event Action<float> BondChanged;
        public static event Action<string, string> Banner;                 // title, subtitle
        public static event Action<Vector3, string, Color, float> FloatingText; // world pos, text, colour, scale
        public static event Action<string> ZoneChanged;                    // zone id (after arrival)
        public static event Action<string> ZoneDiscovered;                 // zone id (first visit)
        public static event Action<string> AreaUnlocked;                   // "zone:area"
        public static event Action<string, int, int> BossPhase;            // enemy id, phase index, phase count
        public static event Action<EnemyController> BossEngaged;           // null = boss fight over

        public static void RaiseZoneChanged(string zone) => ZoneChanged?.Invoke(zone);
        public static void RaiseZoneDiscovered(string zone) => ZoneDiscovered?.Invoke(zone);
        public static void RaiseAreaUnlocked(string id) => AreaUnlocked?.Invoke(id);
        public static void RaiseBossPhase(string id, int phase, int count) => BossPhase?.Invoke(id, phase, count);
        public static void RaiseBossEngaged(EnemyController e) => BossEngaged?.Invoke(e);

        public static void RaiseBanner(string title, string subtitle) => Banner?.Invoke(title, subtitle);
        public static void RaiseFloatingText(Vector3 pos, string text, Color color, float scale = 1f) => FloatingText?.Invoke(pos, text, color, scale);

        public static void RaiseNotice(string text, NoticeKind kind = NoticeKind.Info) => Notice?.Invoke(text, kind);
        public static void RaiseItemCollected(string id, int amount) => ItemCollected?.Invoke(id, amount);
        public static void RaiseInventoryFull(string id) => InventoryFull?.Invoke(id);
        public static void RaiseXp(int amount) => XpGained?.Invoke(amount);
        public static void RaiseRankChanged(Rank r) => RankChanged?.Invoke(r);
        public static void RaiseSameRankWin(int wins, int required) => SameRankWin?.Invoke(wins, required);
        public static void RaiseCoins(int coins) => CoinsChanged?.Invoke(coins);
        public static void RaiseEnemyCalmed(string id) => EnemyCalmed?.Invoke(id);
        public static void RaiseMusic(MusicState s) => MusicStateRequested?.Invoke(s);
        public static void RaiseUiSound(string id) => UiSound?.Invoke(id);
        public static void RaiseDialogueVoice(string speaker, string text) => DialogueVoice?.Invoke(speaker, text);
        public static void RaiseBond(float bond) => BondChanged?.Invoke(bond);

        public static void Reset()
        {
            Notice = null; ItemCollected = null; InventoryFull = null; XpGained = null; RankChanged = null;
            SameRankWin = null; CoinsChanged = null; EnemyCalmed = null; MusicStateRequested = null; UiSound = null;
            DialogueVoice = null; BondChanged = null; Banner = null; FloatingText = null;
            ZoneChanged = null; ZoneDiscovered = null; AreaUnlocked = null; BossPhase = null; BossEngaged = null;
        }
    }
}
