using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Versioned, renderer-independent save model. Per-player state only (rank, quests, inventory, dragon,
    /// discoveries, sanctuary) — shared world geography is never stored here, so future multiplayer can keep
    /// the public world consistent while personal progress differs.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 3;

        public int version = CurrentVersion;
        public string savedAtUtc;
        public string playerName = "Tamer";
        public string starterElement = "Forest";
        public string dragonName = "Sprout";
        public float bond;
        public int playerHp = -1;
        public int dragonHp = -1;
        public string rank = "F";
        public int xp;
        public int sameRankWins;
        public List<string> research = new List<string>();
        public List<string> guardians = new List<string>();
        public List<QuestSave> quests = new List<QuestSave>();
        public List<SlotSave> ring = new List<SlotSave>();
        public List<SlotSave> bank = new List<SlotSave>();
        public int coins;
        public string zone = "mother_island";
        public float px, py, pz;
        public bool hasPosition;
        public List<string> discoveredIslands = new List<string> { "mother_island" };
        public List<string> unlockedPortals = new List<string>();
        public List<string> sanctuaryDecor = new List<string>();
        public float playTimeSeconds;

        // ---- v3: world expansion
        public List<FogSave> fog = new List<FogSave>();
        public string trackedQuest;
        public int researchPoints;
        public List<string> dragonPaths = new List<string>();     // committed dragon research paths (max 2)
        public List<string> tamerPaths = new List<string>();      // committed tamer paths (max 2)
        public List<string> researchNodes = new List<string>();   // learned path milestones and studies
        public List<string> spellVariants = new List<string>();   // "abilityId=variantId"
        public int evolutionStage;                                // 0 = hatchling
        public int respecs;
        public int riftsCompleted;
        public List<string> riftHistory = new List<string>();     // "element:type:result" (latest first, capped)
        public int bankPages = 1;
    }

    [Serializable]
    public class SettingsData
    {
        public float master = 0.9f;
        public float music = 0.7f;
        public float sfx = 0.9f;
        public float voice = 1f;
        public float ambience = 0.8f;
        public bool subtitles = true;
        public string touchControls = "Auto";   // Auto | On | Off
        public bool showScaleChart = false;
        public float cameraZoom = 14f;
        public bool explorerMode = false;       // testing: every isle and area open
    }

    /// <summary>Atomic JSON save/load with a backup copy and forward migration.</summary>
    public class SaveService
    {
        readonly string _dir;
        public string SavePath => Path.Combine(_dir, "save_slot1.json");
        public string BackupPath => Path.Combine(_dir, "save_slot1.bak");
        public string SettingsPath => Path.Combine(_dir, "settings.json");
        public string LastError { get; private set; }

        public SaveService(string directory = null)
        {
            _dir = directory ?? Application.persistentDataPath;
            Directory.CreateDirectory(_dir);
        }

        public bool HasSave => File.Exists(SavePath) || File.Exists(BackupPath);

        public bool Save(SaveData data)
        {
            try
            {
                data.version = SaveData.CurrentVersion;
                data.savedAtUtc = DateTime.UtcNow.ToString("o");
                WriteAtomic(SavePath, JsonUtility.ToJson(data, true), BackupPath);
                LastError = null;
                return true;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                Debug.LogError("[SaveService] Save failed: " + e);
                return false;
            }
        }

        public SaveData Load()
        {
            var d = TryRead(SavePath) ?? TryRead(BackupPath);
            if (d != null) Migrate(d);
            return d;
        }

        SaveData TryRead(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return null;
                var d = JsonUtility.FromJson<SaveData>(json);
                return d;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                Debug.LogWarning("[SaveService] Could not read " + path + ": " + e.Message);
                return null;
            }
        }

        /// <summary>Upgrades older save versions in place.</summary>
        public static void Migrate(SaveData d)
        {
            if (d.version < 2)
            {
                // v1 had no discovery/sanctuary lists.
                if (d.discoveredIslands == null || d.discoveredIslands.Count == 0) d.discoveredIslands = new List<string> { "mother_island" };
                if (d.unlockedPortals == null) d.unlockedPortals = new List<string>();
                if (d.sanctuaryDecor == null) d.sanctuaryDecor = new List<string>();
            }
            if (d.version < 3)
            {
                // v2 had no fog, research paths, evolution, rifts or bank pages.
                d.fog = new List<FogSave>();
                d.researchPoints = Math.Max(0, d.xp / 150);
                d.bankPages = 1;
            }
            if (d.fog == null) d.fog = new List<FogSave>();
            if (d.dragonPaths == null) d.dragonPaths = new List<string>();
            if (d.tamerPaths == null) d.tamerPaths = new List<string>();
            if (d.researchNodes == null) d.researchNodes = new List<string>();
            if (d.spellVariants == null) d.spellVariants = new List<string>();
            if (d.riftHistory == null) d.riftHistory = new List<string>();
            if (d.discoveredIslands == null || d.discoveredIslands.Count == 0) d.discoveredIslands = new List<string> { "mother_island" };
            if (d.unlockedPortals == null) d.unlockedPortals = new List<string>();
            if (d.bankPages < 1) d.bankPages = 1;
            if (string.IsNullOrEmpty(d.zone)) d.zone = "mother_island";
            if (d.research == null) d.research = new List<string>();
            if (d.guardians == null) d.guardians = new List<string>();
            if (d.quests == null) d.quests = new List<QuestSave>();
            if (d.ring == null) d.ring = new List<SlotSave>();
            if (d.bank == null) d.bank = new List<SlotSave>();
            d.version = SaveData.CurrentVersion;
        }

        public void Delete()
        {
            if (File.Exists(SavePath)) File.Delete(SavePath);
            if (File.Exists(BackupPath)) File.Delete(BackupPath);
        }

        public SettingsData LoadSettings()
        {
            try
            {
                if (File.Exists(SettingsPath)) return JsonUtility.FromJson<SettingsData>(File.ReadAllText(SettingsPath)) ?? new SettingsData();
            }
            catch (Exception e) { Debug.LogWarning("[SaveService] Settings unreadable: " + e.Message); }
            return new SettingsData();
        }

        public void SaveSettings(SettingsData s)
        {
            try { WriteAtomic(SettingsPath, JsonUtility.ToJson(s, true), null); }
            catch (Exception e) { Debug.LogWarning("[SaveService] Settings not saved: " + e.Message); }
        }

        static void WriteAtomic(string path, string contents, string backupPath)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, contents);
            if (!File.Exists(path))
            {
                File.Move(tmp, path);
                return;
            }
            try
            {
                // Atomic swap on NTFS / ext4; keeps the previous file as backup.
                File.Replace(tmp, path, backupPath);
            }
            catch (Exception)
            {
                // Fallback for platforms without File.Replace support.
                if (backupPath != null) File.Copy(path, backupPath, true);
                File.Delete(path);
                File.Move(tmp, path);
            }
        }
    }
}
