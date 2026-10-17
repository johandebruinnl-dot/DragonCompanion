using System;

namespace DragonCompanion
{
    // ------------------------------------------------------------------ elemental isle definitions
    // One file per isle in Resources/Data/Isles/<element>.json (so parallel work never edits the same file).
    // Coordinates are LOCAL metres around the isle's origin: x = east, z = north. Everything named or numbered
    // in those files is [PROPOSED] unless the design brief says otherwise.

    [Serializable]
    public class IsleLobe
    {
        public float x, z, r;
    }

    /// <summary>A floating landmass (most isles have one; Air has several joined by bridges).</summary>
    [Serializable]
    public class IsleLandmass
    {
        public string id;
        public float x, z;
        public float baseHeight;
        public IsleLobe[] lobes = new IsleLobe[0];
        public float noise = 0.14f;      // outline wobble
        public float depth = 30f;        // how far the rocky underside hangs down
    }

    /// <summary>A raised plateau ("height level"). Height is absolute (local y of the flat top).</summary>
    [Serializable]
    public class IsleTerrace
    {
        public string id;
        public float x, z, radius, height;
        public float noise = 0.18f;
        public int seed;
        public float cliff = 1.6f;       // width of the steep band (non-walkable)
    }

    /// <summary>A walkable slope between two levels (end heights come from the terrain).</summary>
    [Serializable]
    public class IsleRamp
    {
        public float x0, z0, x1, z1;
        public float width = 4.5f;
    }

    /// <summary>A plank / stone bridge between landmasses (deck height follows the two ends).</summary>
    [Serializable]
    public class IsleBridge
    {
        public float x0, z0, x1, z1;
        public float width = 3.2f;
        public string style;             // "planks" (default), "stone", "cloud"
    }

    [Serializable]
    public class IsleFlat
    {
        public float x, z, r;
    }

    [Serializable]
    public class IslePath
    {
        public float[] points = new float[0];   // x0, z0, x1, z1, ...
        public float width = 3f;
    }

    [Serializable]
    public class IsleSpawn
    {
        public string enemy;
        public int count = 1;
        public float x, z, radius = 6f;
    }

    [Serializable]
    public class IsleUnlock
    {
        public string quest;             // completed quest that opens it
        public string rank;              // or this rank (either one is enough when both are set)
        public string hint;              // shown at the barrier while locked
    }

    [Serializable]
    public class IsleBarrier
    {
        public float x, z, yaw, width = 7f;
        public string style;             // kit-specific look ("vines", "ice", "lava", ...)
    }

    /// <summary>A region of the isle with its own rank band, spawns and unlock stage.</summary>
    [Serializable]
    public class IsleArea
    {
        public string id;
        public string displayName;
        public string rank = "F";
        public float x, z, radius = 20f;
        public IsleUnlock unlock;        // null / empty = open from the start
        public IsleBarrier[] barriers = new IsleBarrier[0];
        public IsleSpawn[] spawns = new IsleSpawn[0];
    }

    [Serializable]
    public class IsleGather
    {
        public string item;
        public int count = 4;
        public string area;              // scatter inside this area, or around (x, z, radius)
        public float x, z, radius;
    }

    /// <summary>A named spot: arrival, landmarks, quest locations (also map markers when label is set).</summary>
    [Serializable]
    public class IslePoint
    {
        public string id;
        public string label;
        public string icon;
        public float x, z, yaw;
    }

    [Serializable]
    public class IsleNpc
    {
        public string npc;               // NpcDef id
        public string outfit = "Guide";
        public float x, z, yaw;
        public string top, trim, hair, accent;   // optional look tints
    }

    [Serializable]
    public class IsleBoss
    {
        public string enemy;
        public float x, z;
        public float arenaRadius = 13f;
        public string area;
    }

    [Serializable]
    public class IsleAtmosphere
    {
        public float sunPitch, sunYaw, sunIntensity;
        public string sun, ambientSky, ambientEquator, ambientGround, terminator, haze, fogSun;
        public float fogDensity;
        public string skyZenith, skyHorizon, skyWarm, skyGround, cloud, cloudShade, veil;
        public float cloudCover;
    }

    [Serializable]
    public class IsleAudio
    {
        public string ambience;          // clip name (Resources/Audio or generated), e.g. "amb_forest"
        public string music;             // exploration track name
    }

    [Serializable]
    public class IsleDef
    {
        public string id;                // zone id, e.g. "forest_isle"
        public string element;
        public string displayName;
        public string subtitle;
        public string rankBand = "F";    // shown on the portal ("F-E")
        public string minRank = "F";     // rank needed to travel there
        public string unlockQuest;       // optional quest that must be done first
        public int slot;                 // 1..8: isle k sits at x = 3000·k
        public int seed = 1;
        public float size = 1f;          // prop density multiplier
        public string kit;               // [IsleKit] id (defaults to the element)
        public IsleLandmass[] landmasses = new IsleLandmass[0];
        public IsleTerrace[] terraces = new IsleTerrace[0];
        public IsleRamp[] ramps = new IsleRamp[0];
        public IsleBridge[] bridges = new IsleBridge[0];
        public IsleFlat[] flats = new IsleFlat[0];
        public IslePath[] paths = new IslePath[0];
        public IsleArea[] areas = new IsleArea[0];
        public IsleGather[] gather = new IsleGather[0];
        public IslePoint arrival = new IslePoint();
        public IslePoint[] points = new IslePoint[0];
        public IsleNpc[] npcs = new IsleNpc[0];
        public IsleBoss boss;
        public IsleAtmosphere atmosphere;
        public IsleAudio audio;

        public ElementId Element => GameData.ParseElement(element);
        public Rank MinRank => GameData.ParseRank(minRank);
        public UnityEngine.Vector3 Origin => new UnityEngine.Vector3(3000f * slot, 0f, 0f);

        public IsleArea Area(string areaId)
        {
            foreach (var a in areas) if (a.id == areaId) return a;
            return null;
        }

        public IslePoint Point(string pointId)
        {
            if (arrival != null && arrival.id == pointId) return arrival;
            foreach (var p in points) if (p.id == pointId) return p;
            return null;
        }
    }

    /// <summary>Everything one isle file brings: the isle plus its creatures, abilities, items, quests, dialogue.</summary>
    [Serializable]
    public class IsleFile
    {
        public IsleDef isle;
        public EnemyDef[] enemies = new EnemyDef[0];
        public AbilityDef[] abilities = new AbilityDef[0];
        public ItemDef[] items = new ItemDef[0];
        public QuestDef[] quests = new QuestDef[0];
        public DialogueDef[] dialogues = new DialogueDef[0];
        public NpcDef[] npcs = new NpcDef[0];
        public ShopDef[] shops = new ShopDef[0];
    }

    // ------------------------------------------------------------------ creatures & bosses

    /// <summary>Procedural creature look (used by CreatureFactory body plans). Colours are hex strings.</summary>
    [Serializable]
    public class CreatureLook
    {
        public string primary = "#7FB84A";
        public string secondary = "#4E7F35";
        public string belly = "#F2E2B8";
        public string accent = "#FFD166";
        public string eye = "#2B2B3A";
        public string glow;              // optional emissive colour (wisps, crystals, embers)
        public string[] features = new string[0];
        public float bodyLength = 1f, bodyWidth = 1f, headSize = 1f, legLength = 1f, tailLength = 1f, earSize = 1f;
        public string pattern;           // "spots", "stripes" or empty
    }

    /// <summary>A boss phase: starts when HP falls below <see cref="hpBelow"/>.</summary>
    [Serializable]
    public class BossPhaseDef
    {
        public float hpBelow = 1f;
        public string[] abilities = new string[0];
        public string summon;
        public int summonCount;
        public string hazard;            // ability cast on a timer anywhere in the arena
        public float hazardEvery = 8f;
        public string banner;
        public float speedMultiplier = 1f;
        public bool shield;              // starts the phase behind a shield (absorbs damage until broken)
        public int shieldHp;
    }
}
