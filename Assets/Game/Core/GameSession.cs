using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Runs one play session: owns the gameplay services, spawns the tamer and dragon, routes player commands,
    /// applies combat outcomes/rewards, drives quests, dialogue, music state, zone travel (Mother Island and the
    /// elemental isles), fog of war and saves. Rendering, UI and audio only observe this class.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public partial class GameSession : MonoBehaviour, IRewardSink, IQuestContext
    {
        public static GameSession Instance { get; private set; }

        // ---- services
        public InventoryService Ring { get; private set; }
        public InventoryService Bank { get; private set; }
        public ProgressionService Progress { get; private set; }
        public QuestService Quests { get; private set; }
        public CombatSimulation Sim { get; private set; }
        public DialogueService Dialogue { get; private set; }
        public SaveService Saves { get; private set; }
        public SettingsData Settings { get; private set; }
        public ZoneService Zones { get; private set; }
        public FogOfWarService Fog { get; private set; }

        // ---- world
        public IslandBuildResult Island { get; private set; }
        public IsleBuildResult CurrentIsle { get; private set; }
        public CameraRig Cam { get; private set; }
        public UIRoot UI { get; private set; }
        public AudioDirector Audio { get; private set; }
        public CombatPresentation CombatFx { get; private set; }
        public PlayerController Player { get; private set; }
        public DragonCompanionAI Dragon { get; private set; }
        public Combatant PlayerC { get; private set; }
        public Combatant DragonC { get; private set; }
        public readonly Dictionary<string, NpcController> Npcs = new Dictionary<string, NpcController>();
        public readonly List<EnemyController> Enemies = new List<EnemyController>();
        public readonly List<GatherableNode> Gatherables = new List<GatherableNode>();
        /// <summary>Isle portals on Mother Island by isle id (the Portal Terrace replaces the single waystone later).</summary>
        public readonly Dictionary<string, PortalFactory.Portal> MotherPortals = new Dictionary<string, PortalFactory.Portal>();
        /// <summary>Named places for quest pins: "glade", "academy", "forest_isle:heartland", ...</summary>
        public readonly Dictionary<string, (string zone, Vector3 pos)> Locations = new Dictionary<string, (string, Vector3)>();

        // ---- per-player state
        public ElementId StarterElement { get; private set; } = ElementId.Forest;
        public string DragonName { get; private set; } = "Sprout";
        public string PlayerName { get; private set; } = "Tamer";
        public float Bond { get; private set; }
        public int Coins { get; private set; }
        public float PlayTime { get; private set; }
        public int ResearchPoints => Research != null ? Research.Points : 0;
        public int BankPages { get; private set; } = 1;
        public int RiftsCompleted { get; private set; }
        /// <summary>v3 research / evolution fields kept for the research package (stored, not yet interpreted).</summary>
        public SaveData ResearchState { get; private set; } = new SaveData();

        public bool Running { get; private set; }
        public Combatant Target { get; private set; }
        public Interactable FocusInteractable { get; private set; }
        public MusicState Music { get; private set; }
        public bool Fainting { get; private set; }
        public bool InCutscene { get; private set; }
        public bool Travelling { get; private set; }
        public EnemyController ActiveBoss { get; private set; }
        public string ZoneId => Zones != null ? Zones.Current : MotherIslandLayout.ZoneId;
        public bool OnMother => Zones == null || Zones.IsMother;

        public static readonly StatBlock PlayerStats = new StatBlock { health = 100, power = 8, defense = 4, mana = 60, stamina = 100, moveSpeed = 4.6f }; // [PROPOSED]

        /// <summary>[PROPOSED] Waystone portal on Mother Island until the Portal Terrace district exists.</summary>
        public static readonly Vector3 WaystonePos = MotherIslandLayout.WaystonePos;
        public const float WaystoneYaw = -35f;

        float _autosaveTimer = 60f;
        float _dragonRecoverTimer;
        float _petCooldown;
        float _victoryTimer;
        float _fogTimer, _zoneTimer, _bossAwayTimer;
        bool _restoring;
        string _talkingTo;
        readonly List<Respawn> _respawns = new List<Respawn>();
        readonly HashSet<string> _exploredAreas = new HashSet<string>();
        Transform _actorsRoot, _worldRoot;
        GameObject _targetRing;
        Interactable _dragonInteract;
        FogOfWarPresenter _fogView;

        struct Respawn { public float At; public Vector3 Home; public EnemyDef Def; public string Zone; public string Area; }

        // ------------------------------------------------------------------ setup

        public void Init(IslandBuildResult island, CameraRig cam, UIRoot ui, AudioDirector audio, SaveService saves, SettingsData settings)
        {
            Instance = this;
            Island = island;
            Cam = cam;
            UI = ui;
            Audio = audio;
            Saves = saves;
            Settings = settings;
            _actorsRoot = new GameObject("Actors").transform;
            _worldRoot = island.Root.transform.parent;
            Dialogue = new DialogueService(id => GameData.Dialogues.TryGetValue(id, out var d) ? d : null)
            {
                Format = FormatText,
                ActionHandler = OnDialogueAction
            };
            Dialogue.Ended += OnDialogueEnded;
            ZoneRegistry.Register(ZoneRegistry.Mother);
            RegisterMotherLocations();
            SpawnWorldActors();
            _targetRing = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(_targetRing.GetComponent<Collider>());
            _targetRing.name = "TargetRing";
            _targetRing.transform.rotation = Quaternion.Euler(90, 0, 0);
            _targetRing.GetComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.SharedMarker("target_ring", new Color(1f, 0.82f, 0.3f, 0.95f), Color.clear, 1f, 0.14f);
            _targetRing.SetActive(false);
            _fogView = gameObject.AddComponent<FogOfWarPresenter>();
        }

        string FormatText(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var el = GameData.Element(StarterElement);
            return s.Replace("{player}", PlayerName).Replace("{dragon}", DragonName).Replace("{element}", el != null ? el.displayName : StarterElement.ToString());
        }

        void RegisterMotherLocations()
        {
            string m = MotherIslandLayout.ZoneId;
            Locations["fountain"] = (m, Vector3.zero);
            Locations["glade"] = (m, MotherIslandLayout.GladeCenter);
            Locations["academy"] = (m, Island.Academy.DoorPosition);
            Locations["forest_shop"] = (m, Island.ForestShop.DoorPosition);
            Locations["overlook"] = (m, MotherIslandLayout.OverlookCenter);
            Locations["notice"] = (m, MotherIslandLayout.NoticeBoardPos);
            Locations["portal"] = (m, IslandBuilder.OnGround(WaystonePos));
        }

        void SpawnWorldActors()
        {
            // NPCs.
            SpawnNpc("mentor", Outfit.Mentor, IslandBuilder.OnGround(MotherIslandLayout.MentorPos), 200f, null);
            SpawnNpc("fern", Outfit.Shopkeeper, IslandBuilder.OnGround(MotherIslandLayout.FernPos), 250f, null);
            SpawnNpc("lumi", Outfit.Teacher, IslandBuilder.OnGround(MotherIslandLayout.LumiPos), 180f, null);

            // Doors and services — every named place is reachable and usable.
            AddPoint("door_academy", "Enter", "Dragon Academy", Island.Academy.DoorPosition, 2.6f, () => UI.Panels.Open(PanelId.Academy), "door");
            AddPoint("door_shop", "Enter", "Forest Shop", Island.ForestShop.DoorPosition, 2.4f, () => OpenShop("forest_shop"), "door");
            AddPoint("notice", "Read", "Notice Board", IslandBuilder.OnGround(MotherIslandLayout.NoticeBoardPos) - new Vector3(MotherIslandLayout.NoticeBoardPos.x, 0, MotherIslandLayout.NoticeBoardPos.z).normalized * 1.2f, 2.4f, () => UI.Panels.Open(PanelId.Journal), "scroll");
            AddPoint("fountain", "Rest at", "the Fountain", new Vector3(0, 0, -3.3f), 2.2f, RestAtFountain, "fountain");
            AddPoint("telescope", "Look through", "Telescope", IslandBuilder.OnGround(MotherIslandLayout.OverlookCenter + new Vector3(2.2f, 0, -1.5f)), 2.2f, () => StartCoroutine(TelescopeView()), "map");

            // The waystone portal: travel to every attuned isle.
            var way = PortalFactory.Arch(Island.Root.transform, IslandBuilder.OnGround(WaystonePos), WaystoneYaw, ColorUtil.Hex("#9FE7FF"), "Waystone");
            MotherPortals["waystone"] = way;
            AddPoint("portal", "Use", "the Waystone Portal", way.Front, 2.8f, () => OpenPortalPanel(), "map");
            Island.Labels.Add(new WorldLabelInfo { Id = "waystone", Text = "Waystone Portal", Icon = "map", Position = IslandBuilder.OnGround(WaystonePos) + Vector3.up * 5.6f });
            ZoneRegistry.Mother.AddSafeCircle(IslandBuilder.OnGround(WaystonePos), 6f);
            MotherIslandShape.StonePads.Add(new Vector3(WaystonePos.x, 3.2f, WaystonePos.z));

            // Gatherables.
            var gather = new GameObject("Gatherables").transform;
            gather.SetParent(_actorsRoot, false);
            var rng = new Rng(55);
            foreach (var p in MotherIslandLayout.SunpetalSpots) AddGatherable(gather, "sunpetal", IslandBuilder.OnGround(p), rng);
            foreach (var p in MotherIslandLayout.DewleafSpots) AddGatherable(gather, "dewleaf", IslandBuilder.OnGround(p), rng);
            foreach (var p in MotherIslandLayout.ShardSpots) AddGatherable(gather, "verdant_shard", IslandBuilder.OnGround(p), rng);
        }

        NpcController SpawnNpc(string id, Outfit outfit, Vector3 pos, float yaw, HumanoidFactory.Look look)
        {
            if (!GameData.Npcs.TryGetValue(id, out var def)) { Debug.LogWarning("[GameSession] Unknown NPC " + id); return null; }
            var n = NpcController.Create(def, outfit, pos, yaw, look);
            n.transform.SetParent(_actorsRoot, true);
            Npcs[id] = n;
            n.Interactable = Interactable.Add(n.gameObject, "npc_" + id, "Talk to", def.displayName, 2.6f, () => TalkTo(id), null, 3);
            n.Interactable.Icon = "talk";
            RevealTarget.Add(n.gameObject, 1.0f, 1.2f, 2);
            if (Player != null) n.Player = Player.transform;
            return n;
        }

        void AddPoint(string id, string verb, string name, Vector3 pos, float radius, System.Action action, string icon, Transform parent = null)
        {
            var go = new GameObject("Point_" + id);
            go.transform.SetParent(parent != null ? parent : _actorsRoot, false);
            go.transform.position = pos;
            var i = Interactable.Add(go, id, verb, name, radius, action, null, 2);
            i.Icon = icon;
        }

        void AddGatherable(Transform parent, string item, Vector3 worldPos, Rng rng)
        {
            var node = GatherableNode.Create(parent, item, worldPos, rng.Range(0, 360f));
            HookGatherable(node);
        }

        void HookGatherable(GatherableNode node)
        {
            node.Interactable.OnInteract = () => Gather(node);
            Gatherables.Add(node);
        }

        // ------------------------------------------------------------------ session lifecycle

        void CreateServices()
        {
            Ring = new InventoryService(GameData.Item);
            Bank = new InventoryService(GameData.Item, 60);
            Progress = new ProgressionService(GameData.RankInfo);
            Zones = new ZoneService(GameData.Isle) { ExplorerMode = Settings != null && Settings.explorerMode };
            Fog = new FogOfWarService();
            Quests = new QuestService(GameData.QuestOrder, this, this);
            Quests.Started += OnQuestStarted;
            Quests.Progressed += OnQuestProgress;
            Quests.ReadyToTurnIn += OnQuestReady;
            Quests.Completed += OnQuestCompleted;
            Quests.Offered += OnQuestOffered;
            Sim = new CombatSimulation(GameData.Matrix, GameData.Ability, Random.Range(1, 99999)) { RankMultiplier = GameData.RankMultiplier };
            Sim.Defeated += OnDefeated;
            Sim.SummonRequested += OnSummonAbility;
            Sim.KnockedBack += OnKnockedBack;
            if (CombatFx == null) CombatFx = gameObject.AddComponent<CombatPresentation>();
            CombatFx.Bind(Sim, Cam);
            InitResearch();
            BankPages = 1;
            RiftsCompleted = 0;
            ResearchState = new SaveData();
            _exploredAreas.Clear();
        }

        public void StartNew(ElementId element, string playerName = "Tamer")
        {
            EndSession();
            CreateServices();
            StarterElement = element;
            DragonName = GameData.Dragons.TryGetValue(element, out var dd) ? dd.defaultName : element.ToString();
            PlayerName = string.IsNullOrEmpty(playerName) ? "Tamer" : playerName;
            Bond = 10f;
            Coins = 0;
            PlayTime = 0f;
            SpawnCompanions(IslandBuilder.OnGround(MotherIslandLayout.Spawn), 0f);
            SpawnMotherEnemies();
            Running = true;
            _restoring = false;
            Quests.Start("q_welcome");
            Quests.Refresh();
            GameEvents.RaiseBanner("Mother Island", "Welcome, young tamer!");
            Audio?.SetMusic(MusicState.Exploration, true);
            GameEvents.RaiseZoneChanged(ZoneId);
            SaveNow();
        }

        public void Continue(SaveData d)
        {
            EndSession();
            CreateServices();
            _restoring = true;
            StarterElement = GameData.ParseElement(d.starterElement);
            if (!GameData.Dragons.ContainsKey(StarterElement)) StarterElement = ElementId.Forest;
            DragonName = string.IsNullOrEmpty(d.dragonName) ? GameData.Dragons[StarterElement].defaultName : d.dragonName;
            PlayerName = string.IsNullOrEmpty(d.playerName) ? "Tamer" : d.playerName;
            Bond = Mathf.Clamp(d.bond, 0, 100);
            Coins = Mathf.Max(0, d.coins);
            PlayTime = d.playTimeSeconds;
            BankPages = Mathf.Clamp(d.bankPages, 1, 3);
            RiftsCompleted = Mathf.Max(0, d.riftsCompleted);
            ResearchState = d;
            Progress.Restore(GameData.ParseRank(d.rank), d.xp, d.sameRankWins, d.research, d.guardians);
            RestoreResearch(d);
            Ring.LoadFrom(d.ring);
            Bank.LoadFrom(d.bank);
            Quests.LoadFrom(d.quests);
            Quests.TrackedId = d.trackedQuest;
            Fog.LoadFrom(d.fog);
            Zones.Restore(MotherIslandLayout.ZoneId, d.discoveredIslands, d.unlockedPortals);

            string zone = string.IsNullOrEmpty(d.zone) ? MotherIslandLayout.ZoneId : d.zone;
            if (zone != MotherIslandLayout.ZoneId && GameData.Isle(zone) == null) zone = MotherIslandLayout.ZoneId;
            Vector3 pos = d.hasPosition ? new Vector3(d.px, d.py, d.pz) : MotherIslandLayout.Spawn;
            float yaw = 0f;
            SpawnMotherEnemies();
            if (zone != MotherIslandLayout.ZoneId)
            {
                BuildZone(zone, out var arrival, out yaw);
                if (!IslandBuilder.InsideIsland(pos, 2f) || EnemyNear(pos)) { pos = arrival; }
            }
            else if (!IslandBuilder.InsideIsland(pos, 2f) || EnemyNear(pos)) pos = MotherIslandLayout.Spawn;
            SpawnCompanions(IslandBuilder.OnGround(pos), yaw);
            if (d.playerHp > 0) PlayerC.Hp = Mathf.Clamp(d.playerHp, 1, PlayerC.MaxHp);
            if (d.dragonHp > 0) DragonC.Hp = Mathf.Clamp(d.dragonHp, 1, DragonC.MaxHp);
            Running = true;
            Quests.Refresh();
            _restoring = false;
            // If no quest is active (fresh data or all done), make sure the chain is in a valid state.
            if (Quests.Tracked == null && Quests.Get("q_welcome").State == QuestState.Locked) Quests.Start("q_welcome");
            ApplyZonePresentation(zone);
            GameEvents.RaiseBanner("Welcome back!", PlayerName + " & " + DragonName);
            Audio?.SetMusic(MusicState.Exploration, true);
            GameEvents.RaiseZoneChanged(ZoneId);
        }

        bool EnemyNear(Vector3 p)
        {
            foreach (var e in Enemies) if (e != null && (e.Home - p).sqrMagnitude < 100f) return true;
            return false;
        }

        /// <summary>Tears down the player-specific part of the session (used before new game / load / title).</summary>
        public void EndSession()
        {
            Running = false;
            Dialogue?.Clear();
            Target = null;
            if (Player != null) Destroy(Player.gameObject);
            if (Dragon != null) Destroy(Dragon.gameObject);
            foreach (var e in Enemies) if (e != null) Destroy(e.gameObject);
            Enemies.Clear();
            _respawns.Clear();
            DestroyIsle();
            Player = null; Dragon = null; PlayerC = null; DragonC = null;
            ActiveBoss = null;
            if (CombatFx != null) { Destroy(CombatFx); CombatFx = null; }
            if (_targetRing) _targetRing.SetActive(false);
            ApplyZonePresentation(MotherIslandLayout.ZoneId);
        }

        void SpawnCompanions(Vector3 pos, float yaw)
        {
            Player = PlayerController.Create(Cam);
            Player.transform.SetParent(_actorsRoot, true);
            Player.Teleport(pos, yaw);
            Player.Sim = Sim;
            PlayerC = Sim.Register(PlayerName, Faction.Player, ElementId.Neutral, Progress.Rank, GameData.Scaled(PlayerStats, Progress.Rank), Player);
            PlayerC.Radius = 0.35f;
            PlayerC.HpRegenPerSecond = 2f;
            Player.Combatant = PlayerC;
            RevealTarget.Add(Player.gameObject, 1.0f, 1.3f, 0);
            Cam.Target = Player.transform;
            Cam.SnapTo(pos);

            var def = GameData.Dragons[StarterElement];
            Dragon = DragonCompanionAI.Create(StarterElement, DragonName);
            Dragon.transform.SetParent(_actorsRoot, true);
            Dragon.Player = Player;
            Dragon.Def = def;
            Dragon.Sim = Sim;
            DragonC = Sim.Register(DragonName, Faction.Player, StarterElement, Progress.Rank, GameData.Scaled(def.stats, Progress.Rank), Dragon);
            DragonC.Radius = 0.3f;
            Dragon.Combatant = DragonC;
            RevealTarget.Add(Dragon.gameObject, 0.45f, 0.95f, 1);
            WarpDragonNear(pos);
            Dragon.Vocal += kind =>
            {
                Audio?.PlayDragonVocal(kind, StarterElement, def.voicePitch, Dragon.transform.position);
                if (kind != "sleepy") Dragon.Rig.Vocalize(kind == "happy" ? 0.7f : 0.45f);
            };
            _dragonInteract = Interactable.Add(Dragon.gameObject, "dragon", "Pet", DragonName, 1.8f, () => PetOrFeed(), () => !DragonC.Exhausted, -1);
            _dragonInteract.Icon = "heart";
            Player.gameObject.AddComponent<Footsteps>().Human = Player.Rig;
            var dragonSteps = Dragon.gameObject.AddComponent<Footsteps>();
            dragonSteps.Dragon = Dragon.Rig;
            dragonSteps.Volume = 0.45f;
            foreach (var n in Npcs.Values) if (n != null) n.Player = Player.transform;
            ApplyResearch();
        }

        void WarpDragonNear(Vector3 pos)
        {
            if (Dragon == null) return;
            Vector3 want = pos + new Vector3(1.0f, 0, -1.0f);
            Dragon.Agent.Warp(UnityEngine.AI.NavMesh.SamplePosition(want, out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position :
                UnityEngine.AI.NavMesh.SamplePosition(pos, out hit, 4f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position : pos);
        }

        void SpawnMotherEnemies()
        {
            var def = GameData.Enemies["shroomling"];
            foreach (var h in MotherIslandLayout.ShroomlingHomes) SpawnEnemy(def, IslandBuilder.OnGround(h), MotherIslandLayout.ZoneId, "glade");
        }

        public EnemyController SpawnEnemy(EnemyDef def, Vector3 home, string zone, string area)
        {
            var e = EnemyController.Create(def, home);
            e.transform.SetParent(_actorsRoot, true);
            e.ZoneId = zone;
            e.AreaId = area;
            e.Sim = Sim;
            e.Combatant = Sim.Register(def.displayName, Faction.Enemy, def.Element, def.Rank, GameData.Scaled(def.stats, def.Rank), e, def.id);
            e.Combatant.Radius = Mathf.Max(0.42f, e.Rig.Radius);
            e.Combatant.HpRegenPerSecond = 0f;
            RevealTarget.Add(e.gameObject, Mathf.Max(0.5f, e.Rig.Height * 0.55f), Mathf.Max(1.0f, e.Rig.Height * 0.9f), 2);
            e.PlayerSide = PlayerSideCombatants;
            e.Alerted += OnEnemyAlerted;
            e.Despawned += OnEnemyDespawned;
            if (Progress != null && def.Rank > Progress.Rank && !def.isBoss) e.Rig.Aura = new Color(0.9f, 0.1f, 0.15f, 0.25f);
            Enemies.Add(e);
            return e;
        }

        IEnumerable<Combatant> PlayerSideCombatants()
        {
            if (PlayerC != null) yield return PlayerC;
            if (DragonC != null) yield return DragonC;
        }

        // ------------------------------------------------------------------ per-frame

        void Update()
        {
            if (!Running || Player == null) return;
            float dt = Time.deltaTime;
            PlayTime += dt;
            _petCooldown -= dt;

            bool uiBlocking = UI != null && (UI.Panels.IsAnyOpen || UI.ModalScreenOpen);
            bool dialogue = Dialogue.Active;
            Player.InputLocked = uiBlocking || dialogue || Fainting || InCutscene || Travelling || Player.Rig.Gathering;
            var input = InputAdapter.Instance.Current;

            if (dialogue)
            {
                if (input.Advance && UI != null) UI.DialogueUi.AdvanceOrComplete();
            }
            else if (!uiBlocking && !Fainting && !InCutscene && !Travelling)
            {
                HandleGameplayInput(input);
            }
            if (!dialogue && !Fainting && !InCutscene && !Travelling) HandlePanelInput(input, uiBlocking);

            UpdateFocus();
            Sim.Advance(dt);
            UpdateCombatFlow(dt);
            UpdateRespawns();
            UpdateZone(dt);
            UpdateMarkers();
            UpdateTargetRing();

            _autosaveTimer -= dt;
            if (_autosaveTimer <= 0f) { _autosaveTimer = 60f; SaveNow(); }
        }

        void HandlePanelInput(PlayerCommands input, bool uiBlocking)
        {
            if (input.OpenRing) UI.Panels.Toggle(PanelId.Ring);
            if (input.OpenMap) UI.Panels.Toggle(PanelId.Map);
            if (input.OpenJournal) UI.Panels.Toggle(PanelId.Journal);
            if (input.OpenRank) UI.Panels.Toggle(PanelId.Rank);
            if (input.Pause)
            {
                if (UI.Panels.IsAnyOpen) UI.Panels.CloseAll();
                else if (Target != null) SetTarget(null);
                else UI.Panels.Open(PanelId.Settings);
            }
            if (input.ToggleScaleChart && Island.ScaleChart != null)
            {
                Settings.showScaleChart = !Island.ScaleChart.activeSelf;
                Island.ScaleChart.SetActive(Settings.showScaleChart);
                Saves.SaveSettings(Settings);
            }
        }

        void HandleGameplayInput(PlayerCommands input)
        {
            if (Mathf.Abs(input.Zoom) > 0.01f) { Cam.Zoom(input.Zoom); Settings.cameraZoom = Cam.Distance; }
            if (input.Click) HandleClick(input.PointerPosition);
            if (input.TargetNext) CycleTarget();
            if (input.Interact && FocusInteractable != null) FocusInteractable.OnInteract?.Invoke();
            if (input.Dodge)
            {
                Vector3 dir = Cam.WorldFromScreen(input.Move);
                if (Player.TryDodge(dir.sqrMagnitude > 0.01f ? dir : Player.transform.forward)) { GameEvents.RaiseUiSound("dodge"); VfxFactory.Poof(Player.transform.position, 0.5f); }
                else if (PlayerC.Stamina < Player.DodgeStamina) GameEvents.RaiseNotice("Not enough stamina to dodge.", NoticeKind.Warning);
            }
            if (input.DragonSkill) CommandDragonSkill();
            if (input.SparkBolt) CastSparkBolt();
            if (input.HealingBloom) CastHeal();
            if (input.UseTonic) UseTonic();
            if (input.PetDragon) PetOrFeed();
        }

        void UpdateFocus()
        {
            if (Player == null) return;
            FocusInteractable = (Dialogue.Active || Fainting || Travelling) ? null : Interactable.Best(Player.transform.position, Player.transform.forward);
            if (FocusInteractable == _dragonInteract && Target != null) FocusInteractable = null;
        }

        // ------------------------------------------------------------------ targeting & combat commands

        void HandleClick(Vector2 screen)
        {
            Ray ray = Cam.Camera.ScreenPointToRay(screen);
            int mask = (1 << 11) | (1 << 13) | (1 << IslandBuilder.ObstacleLayer);
            if (Physics.Raycast(ray, out var hit, 200f, mask, QueryTriggerInteraction.Collide))
            {
                var enemy = hit.collider.GetComponentInParent<EnemyController>();
                if (enemy != null && enemy.Combatant != null && enemy.Combatant.Alive) { SetTarget(enemy.Combatant); return; }
                var npc = hit.collider.GetComponentInParent<NpcController>();
                if (npc != null)
                {
                    if (Vector3.Distance(npc.transform.position, Player.transform.position) < 3.2f) TalkTo(npc.Def.id);
                    else GameEvents.RaiseNotice("Walk closer to talk to " + npc.Def.displayName + ".");
                    return;
                }
                if (hit.collider.GetComponentInParent<DragonCompanionAI>() != null) { PetOrFeed(); return; }
            }
        }

        public void SetTarget(Combatant c)
        {
            Target = c;
            if (c != null) GameEvents.RaiseUiSound("target");
            if (c != null && c.Owner is EnemyController ec && ec.Def.Rank > Progress.Rank && !ec.IsBoss)
                GameEvents.RaiseNotice(ec.Def.displayName + " looks too strong for now (rank " + ec.Def.rank + ").", NoticeKind.Warning);
        }

        void CycleTarget()
        {
            Combatant best = null;
            float bestD = 14f;
            foreach (var e in Enemies)
            {
                if (e == null || e.Combatant == null || !e.Combatant.Alive || e.Combatant == Target) continue;
                float d = CombatSimulation.FlatDistance(e.transform.position, Player.transform.position);
                if (d < bestD) { bestD = d; best = e.Combatant; }
            }
            if (best != null) SetTarget(best);
            else if (Target == null) GameEvents.RaiseNotice("No creatures nearby.");
        }

        bool EnsureTarget(float range)
        {
            if (Target != null && Target.Alive) return true;
            Target = null;
            CycleTarget();
            if (Target != null && CombatSimulation.FlatDistance(Target.Position, Player.transform.position) <= range) return true;
            Target = null;
            return false;
        }

        public void CommandDragonSkill()
        {
            if (DragonC.Exhausted) { GameEvents.RaiseNotice(DragonName + " is too tired right now.", NoticeKind.Warning); return; }
            var skill = GameData.Ability(SkillId);
            if (Sim.CooldownRemaining(DragonC, skill.id) > 0f) { GameEvents.RaiseNotice(skill.displayName + " isn't ready yet.", NoticeKind.Warning); return; }
            if (!EnsureTarget(14f)) { GameEvents.RaiseNotice("Click a creature to choose a target first.", NoticeKind.Warning); return; }
            Dragon.Engage(Target, true);
        }

        public void CastSparkBolt()
        {
            if (!EnsureTarget(12f)) { GameEvents.RaiseNotice("Click a creature to choose a target first.", NoticeKind.Warning); return; }
            var r = Sim.TryCast(PlayerC, SparkId, Target);
            switch (r)
            {
                case CastResult.Ok:
                    if (!DragonC.Exhausted && Dragon.EngageTarget == null) Dragon.Engage(Target, false);
                    break;
                case CastResult.OutOfRange: GameEvents.RaiseNotice("Too far away — move closer!", NoticeKind.Warning); break;
                case CastResult.NoMana: GameEvents.RaiseNotice("Not enough magic energy.", NoticeKind.Warning); break;
            }
        }

        public void CastHeal()
        {
            var r = Sim.TryCast(PlayerC, BloomId);
            if (r == CastResult.NoMana) GameEvents.RaiseNotice("Not enough magic energy.", NoticeKind.Warning);
            else if (r == CastResult.Cooldown) GameEvents.RaiseNotice("Healing Bloom isn't ready yet.", NoticeKind.Warning);
        }

        public void UseTonic()
        {
            if (!Ring.Has("healing_tonic", 1)) { GameEvents.RaiseNotice("You don't have a Healing Tonic.", NoticeKind.Warning); return; }
            if (PlayerC.Hp >= PlayerC.MaxHp) { GameEvents.RaiseNotice("You're already at full health."); return; }
            UseItem("healing_tonic");
        }

        /// <summary>Uses a consumable / food item from the Storage Ring.</summary>
        public bool UseItem(string itemId)
        {
            var def = GameData.Item(itemId);
            if (def == null || !Ring.Has(itemId, 1)) return false;
            switch (def.Type)
            {
                case ItemType.Consumable:
                    Ring.Remove(itemId, 1);
                    Sim.Heal(PlayerC, PlayerC, def.healAmount);
                    VfxFactory.Heal(Player.transform.position);
                    GameEvents.RaiseUiSound("drink");
                    return true;
                case ItemType.Food:
                    return FeedDragon(itemId);
                default:
                    GameEvents.RaiseNotice(def.displayName + " can't be used right now.");
                    return false;
            }
        }

        public void PetOrFeed()
        {
            if (Dragon == null) return;
            float d = Vector3.Distance(Dragon.transform.position, Player.transform.position);
            if (d > 3.2f) { GameEvents.RaiseNotice("Get closer to " + DragonName + "."); return; }
            var q = Quests.Get("q_bond");
            bool wantsTreat = Ring.Has("dragon_treat", 1) && (q != null && q.State == QuestState.Active || DragonC.Hp < DragonC.MaxHp || DragonC.Exhausted);
            if (wantsTreat) { FeedDragon("dragon_treat"); return; }
            if (DragonC.Exhausted) { GameEvents.RaiseNotice(DragonName + " is resting. A Dragon Treat would help!"); return; }
            if (_petCooldown > 0f) { Dragon.PlayHappy(); return; }
            _petCooldown = 6f;
            Dragon.PlayHappy();
            Player.Rig.PlayWave();
            GrantBond(1);
            VfxFactory.Burst(Dragon.transform.position + Vector3.up * 0.7f, new Color(1f, 0.6f, 0.8f), 8, 1f, 0.25f, 1f, true, -0.2f, 1f);
        }

        bool FeedDragon(string itemId)
        {
            var def = GameData.Item(itemId);
            if (def == null || !Ring.Remove(itemId, 1)) return false;
            if (DragonC.Exhausted) { Sim.Revive(DragonC, 0.3f); Dragon.SetExhausted(false); }
            Sim.Heal(PlayerC, DragonC, def.healAmount);
            Dragon.PlayHappy();
            Audio?.PlayDragonVocal("eat", StarterElement, Dragon.Def.voicePitch, Dragon.transform.position);
            GrantBond(def.bondAmount);
            Quests.Report(ObjectiveType.UseItem, itemId);
            Quests.Refresh();
            VfxFactory.Burst(Dragon.transform.position + Vector3.up * 0.6f, new Color(1f, 0.85f, 0.4f), 14, 1.4f, 0.25f, 0.9f, true, -0.2f, 1f);
            GameEvents.RaiseNotice(DragonName + " munched a " + def.displayName + "!", NoticeKind.Item);
            return true;
        }

        // ------------------------------------------------------------------ combat outcomes

        void OnDefeated(Combatant victim, Combatant attacker)
        {
            if (victim.Owner is EnemyController ec) OnEnemyCalmed(ec);
            else if (victim == DragonC)
            {
                Dragon.SetExhausted(true);
                _dragonRecoverTimer = 0f;
                GameEvents.RaiseNotice(DragonName + " is tired! Keep fighting — it will recover after the battle.", NoticeKind.Warning);
            }
            else if (victim == PlayerC) StartCoroutine(FaintRoutine());
        }

        void OnEnemyCalmed(EnemyController ec)
        {
            var def = ec.Def;
            ec.BecomeCalmed();
            if (Target == ec.Combatant) Target = null;
            if (Dragon.EngageTarget == ec.Combatant) Dragon.Disengage();
            GameEvents.RaiseNotice(def.displayName.Replace("Grumpy ", "") + " calmed down!", NoticeKind.Reward);
            GameEvents.RaiseEnemyCalmed(def.id);
            // Weaker creatures give much less XP (a quarter per rank of difference) and never count as same-rank wins.
            int rankGap = Progress.Rank - def.Rank;
            GrantXp(rankGap > 0 ? Mathf.Max(1, Mathf.FloorToInt(def.xpReward * Mathf.Pow(0.25f, rankGap))) : def.xpReward);
            if (Progress.RecordVictory(def.Rank))
            {
                int req = Progress.WinsRequired;
                GameEvents.RaiseSameRankWin(Progress.SameRankWins, req);
                GameEvents.RaiseNotice($"Rank {GameData.RankLabel(Progress.Rank)} wins: {Mathf.Min(Progress.SameRankWins, req)}/{req}", NoticeKind.Rank);
            }
            foreach (var drop in def.drops)
            {
                if (Random.value > drop.chance) continue;
                int n = Random.Range(drop.min, drop.max + 1);
                GrantItem(drop.item, n);
            }
            Quests.ReportDefeat(def.id, def.Element, ec.ZoneId, def.tags);
            if (ec.IsBoss) OnBossCalmed(ec);
            else if (!ec.IsSummon) _respawns.Add(new Respawn { At = Time.time + def.respawnSeconds, Home = ec.Home, Def = def, Zone = ec.ZoneId, Area = ec.AreaId });
            Quests.Refresh();
            bool othersEngaged = false;
            foreach (var e in Enemies) if (e != null && e != ec && e.Engaged) othersEngaged = true;
            if (!othersEngaged) { _victoryTimer = ec.IsBoss ? 6f : 3f; SetMusic(MusicState.Victory); }
        }

        void OnBossCalmed(EnemyController boss)
        {
            var def = boss.Def;
            if (!string.IsNullOrEmpty(def.guardianId))
            {
                bool first = !Progress.DefeatedGuardians.Contains(def.guardianId);
                Progress.RecordGuardian(def.guardianId);
                Quests.Report(ObjectiveType.DefeatGuardian, def.guardianId);
                if (first) GameEvents.RaiseNotice("Guardian calmed! Your rank trial is complete — visit the Rank Progress panel (R).", NoticeKind.Rank);
            }
            GameEvents.RaiseBanner(def.displayName, string.IsNullOrEmpty(def.calmLine) ? "is at peace again." : def.calmLine);
            // Its helpers calm down with it.
            foreach (var e in Enemies.ToArray())
                if (e != null && e != boss && e.IsSummon && e.Combatant != null && e.Combatant.Alive) { e.Combatant.Hp = 0; OnEnemyCalmed(e); }
            ActiveBoss = null;
            GameEvents.RaiseBossEngaged(null);
            SaveNow();
        }

        void OnEnemyAlerted(EnemyController e)
        {
            Audio?.PlaySfx("alert", e.transform.position);
            GameEvents.RaiseFloatingText(e.transform.position + Vector3.up * Mathf.Max(1.5f, e.Rig.Height + 0.4f), "!", UIStyle.Red, e.IsBoss ? 3.2f : 2.2f);
            if (e.IsBoss)
            {
                ActiveBoss = e;
                _bossAwayTimer = 0f;
                GameEvents.RaiseBossEngaged(e);
                SetMusic(MusicState.Boss);
                Cam.Shake(0.8f);
            }
            else if (Music == MusicState.Exploration || Music == MusicState.Victory) SetMusic(MusicState.Alert);
            // The dragon defends its tamer.
            if (!DragonC.Exhausted && Dragon.EngageTarget == null && e.Target != null) Dragon.Engage(e.Combatant, false);
        }

        void OnEnemyDespawned(EnemyController e)
        {
            Sim.Unregister(e.Combatant);
            Enemies.Remove(e);
        }

        void OnSummonAbility(Combatant caster, AbilityDef a)
        {
            if (!(caster.Owner is EnemyController ec) || string.IsNullOrEmpty(a.summon) || !GameData.Enemies.TryGetValue(a.summon, out var def)) return;
            SummonAround(ec, def, Mathf.Max(1, a.count));
        }

        void SummonAround(EnemyController owner, EnemyDef def, int count)
        {
            int alive = 0;
            foreach (var e in Enemies) if (e != null && e.IsSummon && e.Combatant != null && e.Combatant.Alive) alive++;
            count = Mathf.Min(count, 6 - alive);
            for (int i = 0; i < count; i++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                Vector3 p = owner.transform.position + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * Random.Range(2.5f, 4.5f);
                if (!UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                var add = SpawnEnemy(def, hit.position, owner.ZoneId, owner.AreaId);
                add.IsSummon = true;
                add.LeashCenter = owner.LeashCenter;
                add.LeashRadius = owner.LeashRadius;
                VfxFactory.Poof(hit.position + Vector3.up * 0.3f, 0.9f);
            }
        }

        void OnKnockedBack(Combatant target, Vector3 from, float distance)
        {
            Vector3 d = target.Position - from; d.y = 0;
            Vector3 push = (d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward) * distance;
            if (target == PlayerC) Player.Knockback(push);
            else if (target == DragonC) Dragon.Agent.Warp(UnityEngine.AI.NavMesh.SamplePosition(Dragon.transform.position + push, out var hit, 2f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position : Dragon.transform.position);
            else if (target.Owner is EnemyController ec) ec.Push(push);
        }

        void UpdateRespawns()
        {
            for (int i = _respawns.Count - 1; i >= 0; i--)
            {
                var r = _respawns[i];
                if (Time.time < r.At) continue;
                if (r.Zone != MotherIslandLayout.ZoneId && (CurrentIsle == null || CurrentIsle.Def.id != r.Zone)) { _respawns.RemoveAt(i); continue; }
                if ((r.Home - Player.transform.position).sqrMagnitude < 36f) { r.At = Time.time + 5f; _respawns[i] = r; continue; }
                SpawnEnemy(r.Def, r.Home, r.Zone, r.Area);
                VfxFactory.Poof(r.Home + Vector3.up * 0.3f, 0.6f);
                _respawns.RemoveAt(i);
            }
        }

        void UpdateCombatFlow(float dt)
        {
            bool engaged = false;
            foreach (var e in Enemies)
                if (e != null && e.Engaged && e.Target != null && e.Target.Faction == Faction.Player) { engaged = true; break; }
            if (Player != null) Player.FaceTarget = Target != null && Target.Alive ? Target.Position : (Vector3?)null;

            bool bossFight = ActiveBoss != null && ActiveBoss.Engaged;
            if (bossFight && Music != MusicState.Boss && _victoryTimer <= 0f) SetMusic(MusicState.Boss);
            else if (engaged && !bossFight && Music != MusicState.Combat && Music != MusicState.Boss && _victoryTimer <= 0f) SetMusic(MusicState.Combat);
            if (_victoryTimer > 0f)
            {
                _victoryTimer -= dt;
                if (_victoryTimer <= 0f) SetMusic(engaged ? MusicState.Combat : MusicState.Exploration);
            }
            else if (!engaged && (Music == MusicState.Combat || Music == MusicState.Alert || Music == MusicState.Boss)) SetMusic(MusicState.Exploration);

            // Leaving the arena resets the guardian (no cheap kiting).
            if (ActiveBoss != null)
            {
                if (ActiveBoss == null || ActiveBoss.Current == EnemyController.State.Calmed) { }
                else
                {
                    var b = ActiveBoss.Boss;
                    float d = b != null ? CombatSimulation.FlatDistance(Player.transform.position, b.ArenaCenter) : 0f;
                    _bossAwayTimer = b != null && d > b.ArenaRadius + 5f ? _bossAwayTimer + dt : 0f;
                    if (_bossAwayTimer > 3f || !ActiveBoss.Engaged && ActiveBoss.Current == EnemyController.State.Idle)
                    {
                        ActiveBoss.ResetToHome();
                        foreach (var e in Enemies.ToArray()) if (e != null && e.IsSummon) { Sim.Unregister(e.Combatant); Enemies.Remove(e); Destroy(e.gameObject); }
                        ActiveBoss = null;
                        GameEvents.RaiseBossEngaged(null);
                    }
                }
            }

            // Exhausted dragon recovers once the fight is over.
            if (DragonC != null && DragonC.Exhausted)
            {
                _dragonRecoverTimer = engaged ? 0f : _dragonRecoverTimer + dt;
                if (_dragonRecoverTimer > 4f)
                {
                    Sim.Revive(DragonC, 0.4f);
                    Dragon.SetExhausted(false);
                    Dragon.PlayHappy();
                    GameEvents.RaiseNotice(DragonName + " feels better!", NoticeKind.Info);
                }
            }
            if (Target != null && !Target.Alive) Target = null;
        }

        void SetMusic(MusicState s)
        {
            if (Music == s) return;
            Music = s;
            Audio?.SetMusic(s);
            GameEvents.RaiseMusic(s);
        }

        IEnumerator FaintRoutine()
        {
            if (Fainting) yield break;
            Fainting = true;
            Target = null;
            Dragon.Disengage();
            Player.Rig.Fainted = true;
            GameEvents.RaiseNotice("You feel dizzy...", NoticeKind.Warning);
            yield return new WaitForSeconds(1.8f);
            if (UI != null) yield return UI.Fader.FadeTo(1f, 0.6f);
            Player.Rig.Fainted = false;
            Vector3 safe = SafeSpawn(out float yaw);
            Player.Teleport(safe, yaw);
            Sim.Revive(PlayerC, 1f);
            Sim.Revive(DragonC, 1f);
            Dragon.SetExhausted(false);
            Dragon.RecoverToPlayer(false);
            Cam.SnapTo(Player.transform.position);
            if (ActiveBoss != null) { ActiveBoss.ResetToHome(); ActiveBoss = null; GameEvents.RaiseBossEngaged(null); }
            SetMusic(MusicState.Exploration);
            yield return new WaitForSeconds(0.3f);
            if (UI != null) yield return UI.Fader.FadeTo(0f, 0.6f);
            GameEvents.RaiseNotice(OnMother ? "Master Rowan helped you back to the fountain. You're safe here!" : "You woke up safe by the portal. Take a breath and try again!", NoticeKind.Info);
            Fainting = false;
        }

        /// <summary>The zone's safe respawn point (Mother Island fountain or the isle's arrival plaza).</summary>
        public Vector3 SafeSpawn(out float yaw)
        {
            yaw = 0f;
            if (CurrentIsle != null) { yaw = CurrentIsle.ArrivalYaw; return CurrentIsle.Arrival; }
            return IslandBuilder.OnGround(MotherIslandLayout.Spawn);
        }

        void RestAtFountain()
        {
            if (PlayerC == null) return;
            Sim.Revive(PlayerC, 1f);
            Sim.Revive(DragonC, 1f);
            Dragon.SetExhausted(false);
            VfxFactory.Heal(Player.transform.position);
            VfxFactory.Heal(Dragon.transform.position);
            GameEvents.RaiseNotice("The fountain's sparkling water refreshes you both.", NoticeKind.Info);
            GameEvents.RaiseUiSound("heal_cast");
        }

        IEnumerator TelescopeView()
        {
            if (InCutscene) yield break;
            InCutscene = true;
            Vector3 c = IslandBuilder.OnGround(MotherIslandLayout.OverlookCenter);
            Cam.SetOverride(c + new Vector3(0, 6f, 0), 30f, 4f, 230f, 6f);
            GameEvents.RaiseBanner("The Dragon's Head Isles", "Eight mysterious isles drift beyond the clouds...");
            yield return new WaitForSeconds(4.5f);
            Cam.SetOverride(c + new Vector3(0, 6f, 0), 30f, 4f, 62f, 0f);
            GameEvents.RaiseNotice("Forest Isle is closest. The Waystone Portal will carry you there!", NoticeKind.Quest);
            yield return new WaitForSeconds(3f);
            Cam.ClearOverride();
            InCutscene = false;
        }

        // ------------------------------------------------------------------ gathering, NPCs, dialogue

        void Gather(GatherableNode node)
        {
            if (!node.Ready || Player.Rig.Gathering) return;
            if (!Ring.CanAdd(node.ItemId, node.Amount))
            {
                GameEvents.RaiseInventoryFull(node.ItemId);
                GameEvents.RaiseNotice("Your Storage Ring is full! (20 slots, up to 20 per stack)", NoticeKind.Warning);
                GameEvents.RaiseUiSound("error");
                return;
            }
            StartCoroutine(GatherRoutine(node));
        }

        IEnumerator GatherRoutine(GatherableNode node)
        {
            Vector3 d = node.transform.position - Player.transform.position; d.y = 0;
            if (d.sqrMagnitude > 0.01f) Player.transform.rotation = Quaternion.LookRotation(d);
            Player.Rig.Gathering = true;
            GameEvents.RaiseUiSound("gather");
            yield return new WaitForSeconds(0.75f);
            Player.Rig.Gathering = false;
            if (node == null || !node.Ready) yield break;
            node.Harvest();
            int overflow = Ring.Add(node.ItemId, node.Amount);
            int got = node.Amount - overflow;
            if (got > 0)
            {
                GameEvents.RaiseItemCollected(node.ItemId, got);
                Quests.Report(ObjectiveType.Gather, node.ItemId, got);
                Quests.Refresh();
                VfxFactory.Burst(node.transform.position + Vector3.up * 0.5f, new Color(1f, 0.95f, 0.6f), 16, 2f, 0.22f, 0.7f, true);
            }
        }

        /// <summary>
        /// Talking to an NPC, in order: hand in finished quests, finish a "talk to" objective (with its dialogue),
        /// accept quests they offer, repeat an active quest's briefing, then their service (shop, academy, portal…)
        /// or their idle line.
        /// </summary>
        public void TalkTo(string npcId)
        {
            if (Dialogue.Active || !Npcs.TryGetValue(npcId, out var npc) || npc == null) return;
            npc.Rig.Talking = true;
            _talkingTo = npcId;
            Cam.SetOverride((npc.transform.position + Player.transform.position) * 0.5f + Vector3.up * 1.1f, 7.5f, 28f, Cam.Yaw);
            Audio?.PlayVoice(npcId, npc.Def.voicePitch, "...");

            var turned = Quests.TurnInAt(npcId);
            if (turned.Count > 0) return; // completion dialogue is queued by OnQuestCompleted

            var (talkQuest, objective) = Quests.PendingTalk(npcId);
            if (talkQuest != null)
            {
                string dlg = talkQuest.Def.objectives[objective].dialogue;
                if (string.IsNullOrEmpty(dlg) || !Dialogue.Play(dlg, () => Quests.Report(ObjectiveType.Talk, npcId)))
                {
                    Quests.Report(ObjectiveType.Talk, npcId);
                    if (!Dialogue.Active) Dialogue.Play(npc.Def.idleDialogue);
                }
                return;
            }
            if (Quests.Offers(npcId)) { Quests.AcceptFrom(npcId); if (Dialogue.Active) return; }
            foreach (var q in Quests.All)
            {
                if (q.State == QuestState.Active && q.Def.giver == npcId && !string.IsNullOrEmpty(q.Def.startDialogue) && string.IsNullOrEmpty(npc.Def.service))
                {
                    Dialogue.Play(q.Def.startDialogue);
                    return;
                }
            }
            if (!string.IsNullOrEmpty(npc.Def.service))
            {
                string greet = string.IsNullOrEmpty(npc.Def.greeting) ? npc.Def.idleDialogue : npc.Def.greeting;
                string service = npc.Def.service;
                if (!Dialogue.Play(greet, () => OpenService(service))) OpenService(service);
                return;
            }
            Dialogue.Play(npc.Def.idleDialogue);
        }

        /// <summary>Opens an NPC service: "shop:&lt;id&gt;", "academy", "portal", "bank", "auction".</summary>
        public void OpenService(string service)
        {
            if (string.IsNullOrEmpty(service)) return;
            if (service.StartsWith("shop:")) { OpenShop(service.Substring(5)); return; }
            switch (service)
            {
                case "academy": UI.Panels.Open(PanelId.Academy); break;
                case "portal": OpenPortalPanel(); break;
                default: ServiceHandlers.TryGetValue(service, out var h); h?.Invoke(); break;
            }
        }

        /// <summary>Extra services registered by other packages (bank, auction board, sanctuary…).</summary>
        public static readonly Dictionary<string, System.Action> ServiceHandlers = new Dictionary<string, System.Action>();

        public void OpenShop(string shopId)
        {
            var panel = UI.Panels.Get<ShopPanel>(PanelId.Shop);
            if (panel != null) panel.SetShop(shopId);
            UI.Panels.Open(PanelId.Shop);
        }

        public void OpenPortalPanel() => UI.Panels.Open(PanelId.Portal);

        void OnDialogueAction(string action)
        {
            if (action == "complete_talk") Quests.Report(ObjectiveType.Talk, string.IsNullOrEmpty(_talkingTo) ? "mentor" : _talkingTo);
            else if (action.StartsWith("start_quest:")) Quests.Start(action.Substring(12));
            else if (action.StartsWith("open:")) OpenService(action.Substring(5));
        }

        void OnDialogueEnded()
        {
            foreach (var n in Npcs.Values) if (n != null) n.Rig.Talking = false;
            _talkingTo = null;
            if (!InCutscene) Cam.ClearOverride();
        }

        // ------------------------------------------------------------------ quests & rewards

        void OnQuestStarted(QuestProgress q)
        {
            if (_restoring) return;
            GameEvents.RaiseBanner("New Quest", q.Def.title);
            GameEvents.RaiseUiSound("quest_new");
            if (!string.IsNullOrEmpty(q.Def.startDialogue)) Dialogue.Play(q.Def.startDialogue);
        }

        void OnQuestOffered(QuestProgress q)
        {
            if (_restoring || q.Def.hidden) return;
            string who = GameData.Npcs.TryGetValue(q.Def.giver ?? "", out var n) ? n.displayName : "someone";
            GameEvents.RaiseNotice($"{who} has a new quest for you: \"{q.Def.title}\"", NoticeKind.Quest);
        }

        void OnQuestProgress(QuestProgress q)
        {
            if (_restoring) return;
            for (int i = 0; i < q.Def.objectives.Length; i++)
            {
                var o = q.Def.objectives[i];
                if (o.Type == ObjectiveType.Talk || o.Type == ObjectiveType.Visit || o.Type == ObjectiveType.Research || o.Type == ObjectiveType.Discover ||
                    o.Type == ObjectiveType.ReachRank || o.Type == ObjectiveType.DefeatGuardian) continue;
                if (q.Counts[i] == 0) continue;
                string unit = o.Type == ObjectiveType.Explore && o.count > 1 ? "%" : "";
                GameEvents.RaiseNotice($"{o.text}: {q.Counts[i]}{unit}/{o.count}{unit}", NoticeKind.Quest);
            }
        }

        void OnQuestReady(QuestProgress q)
        {
            if (_restoring) return;
            string who = GameData.Npcs.TryGetValue(q.Def.turnInNpc, out var n) ? n.displayName : q.Def.turnInNpc;
            GameEvents.RaiseNotice($"\"{q.Def.title}\" complete! Return to {who}.", NoticeKind.Quest);
            GameEvents.RaiseUiSound("quest_ready");
        }

        void OnQuestCompleted(QuestProgress q)
        {
            if (_restoring) return;
            GameEvents.RaiseBanner("Quest Complete!", q.Def.title);
            GameEvents.RaiseUiSound("quest_done");
            if (!string.IsNullOrEmpty(q.Def.completeDialogue)) Dialogue.Play(q.Def.completeDialogue);
            if (Player != null) VfxFactory.LevelUp(Player.transform.position);
            SaveNow();
        }

        public void GrantXp(int amount)
        {
            int before = Progress.Xp;
            Progress.AddXp(amount);
            GameEvents.RaiseXp(amount);
            // [PROPOSED] 1 research point per 150 XP earned.
            int rp = Progress.Xp / 150 - before / 150;
            if (rp > 0) GrantResearchPoints(rp);
            if (Player != null) GameEvents.RaiseFloatingText(Player.transform.position + Vector3.up * 2.1f, "+" + amount + " XP", UIStyle.Xp, 0.9f);
        }

        public void GrantCoins(int amount)
        {
            Coins += amount;
            GameEvents.RaiseCoins(Coins);
            GameEvents.RaiseNotice("+" + amount + " Coins", NoticeKind.Reward);
        }

        /// <summary>Spends coins (bank pages, respec, shops). Returns false when there are not enough.</summary>
        public bool SpendCoins(int amount)
        {
            if (amount < 0 || Coins < amount) return false;
            Coins -= amount;
            GameEvents.RaiseCoins(Coins);
            return true;
        }

        public int GrantItem(string itemId, int amount)
        {
            int overflow = Ring.Add(itemId, amount);
            int got = amount - overflow;
            if (got > 0) GameEvents.RaiseItemCollected(itemId, got);
            if (overflow > 0)
            {
                int bankOverflow = Bank.Add(itemId, overflow);
                var def = GameData.Item(itemId);
                GameEvents.RaiseNotice($"Storage Ring full: {overflow - bankOverflow} {def?.displayName} sent to your Bank.", NoticeKind.Warning);
            }
            return overflow;
        }

        public void GrantBond(int amount)
        {
            Bond = Mathf.Clamp(Bond + amount, 0f, 100f);
            GameEvents.RaiseBond(Bond);
        }

        // IQuestContext
        public Rank Rank => Progress != null ? Progress.Rank : Rank.F;
        public bool HasDiscovered(string zoneId) => Zones != null && Zones.Discovered.Contains(zoneId);
        public int ItemCount(string itemId) => Ring != null ? Ring.Count(itemId) : 0;
        public bool ConsumeItem(string itemId, int count) => Ring != null && Ring.Remove(itemId, count);

        public void GrantResearchPoints(int amount)
        {
            if (amount <= 0 || Research == null) return;
            Research.AddPoints(amount);
            GameEvents.RaiseNotice("+" + amount + " Research Point" + (amount > 1 ? "s" : ""), NoticeKind.Reward);
        }

        public bool SpendResearchPoints(int amount) => Research != null && Research.SpendPoints(amount);

        public void SetBankPages(int pages) => BankPages = Mathf.Clamp(pages, 1, 3);
        public void RecordRift() => RiftsCompleted++;

        public bool TryResearch(string researchId)
        {
            if (!GameData.Research.TryGetValue(researchId, out var def)) return false;
            if (Progress.HasResearch(researchId)) return false;
            if (Progress.Rank < def.MinRank)
            {
                GameEvents.RaiseNotice(def.displayName + " needs rank " + def.minRank + ".", NoticeKind.Warning);
                GameEvents.RaiseUiSound("error");
                return false;
            }
            if (ResearchPoints < def.researchPoints)
            {
                GameEvents.RaiseNotice($"{def.displayName} needs {def.researchPoints} research points.", NoticeKind.Warning);
                GameEvents.RaiseUiSound("error");
                return false;
            }
            if (!Progress.CompleteResearch(def, Ring))
            {
                GameEvents.RaiseNotice("You still need more materials for " + def.displayName + ".", NoticeKind.Warning);
                GameEvents.RaiseUiSound("error");
                return false;
            }
            if (def.researchPoints > 0) Research.SpendPoints(def.researchPoints);
            GameEvents.RaiseXp(def.xpReward);
            GameEvents.RaiseBanner("Research Complete", def.displayName);
            Quests.Report(ObjectiveType.Research, researchId);
            Quests.Refresh();
            Dragon?.PlayHappy();
            SaveNow();
            return true;
        }

        public bool TryPromote()
        {
            if (!Progress.TryPromote(Ring)) { GameEvents.RaiseUiSound("error"); return false; }
            ApplyRankStats();
            CheckEvolution();
            GameEvents.RaiseRankChanged(Progress.Rank);
            GameEvents.RaiseBanner("Rank " + GameData.RankLabel(Progress.Rank) + "!", "You and " + DragonName + " grew stronger together.");
            VfxFactory.LevelUp(Player.transform.position);
            Quests.Refresh();
            foreach (var e in Enemies) if (e != null && !e.IsBoss) e.Rig.Aura = e.Def.Rank > Progress.Rank ? new Color(0.9f, 0.1f, 0.15f, 0.25f) : Color.clear;
            SaveNow();
            return true;
        }

        /// <summary>Rescales your and your dragon's stats to the current rank (keeps HP fraction).</summary>
        public void ApplyRankStats() => ApplyResearch();

        static void Rescale(Combatant c, StatBlock s)
        {
            float f = c.HpFraction;
            float mf = c.MaxMana > 0f ? c.Mana / c.MaxMana : 1f;
            c.MaxHp = s.health; c.Power = s.power; c.Defense = s.defense;
            c.Hp = c.Exhausted ? 0 : Mathf.Max(1, Mathf.RoundToInt(c.MaxHp * f));
            c.MaxMana = s.mana; c.Mana = c.MaxMana * mf;
        }

        public void ReportVisit(string id) => Quests?.Report(ObjectiveType.Visit, id);

        // ------------------------------------------------------------------ shop

        public bool Buy(string itemId, int price)
        {
            if (Coins < price) { GameEvents.RaiseNotice("Not enough coins.", NoticeKind.Warning); GameEvents.RaiseUiSound("error"); return false; }
            if (!Ring.CanAdd(itemId, 1)) { GameEvents.RaiseNotice("Your Storage Ring is full!", NoticeKind.Warning); GameEvents.RaiseUiSound("error"); return false; }
            Coins -= price;
            Ring.Add(itemId, 1);
            GameEvents.RaiseCoins(Coins);
            GameEvents.RaiseUiSound("coin");
            Quests.Refresh();
            return true;
        }

        public bool SellSlot(int slot, float rate)
        {
            var s = Ring.Get(slot);
            if (s == null) return false;
            var def = GameData.Item(s.ItemId);
            if (def == null || def.Type == ItemType.Quest || def.value <= 0) { GameEvents.RaiseNotice("That item can't be sold.", NoticeKind.Warning); return false; }
            int price = Mathf.Max(1, Mathf.RoundToInt(def.value * rate));
            Ring.RemoveAt(slot, 1);
            Coins += price;
            GameEvents.RaiseCoins(Coins);
            GameEvents.RaiseUiSound("coin");
            Quests.Refresh();
            return true;
        }

        // ------------------------------------------------------------------ markers / targeting visuals

        void UpdateMarkers()
        {
            foreach (var n in Npcs.Values) if (n != null) n.Marker = QuestMarker.None;
            foreach (var q in Quests.All)
            {
                if (q.State == QuestState.Available && !string.IsNullOrEmpty(q.Def.giver) && Npcs.TryGetValue(q.Def.giver, out var g) && g != null && g.Marker == QuestMarker.None)
                    g.Marker = QuestMarker.Available;
                if (q.State == QuestState.ReadyToTurnIn && !string.IsNullOrEmpty(q.Def.turnInNpc) && Npcs.TryGetValue(q.Def.turnInNpc, out var t) && t != null)
                    t.Marker = QuestMarker.TurnIn;
                if (q.State != QuestState.Active) continue;
                int cur = q.CurrentObjective;
                if (cur < 0) continue;
                var o = q.Def.objectives[cur];
                string who = o.Type == ObjectiveType.Talk ? o.target : o.npc;
                if (!string.IsNullOrEmpty(who) && Npcs.TryGetValue(who, out var w) && w != null && w.Marker == QuestMarker.None) w.Marker = QuestMarker.Available;
            }
        }

        void UpdateTargetRing()
        {
            bool show = Target != null && Target.Alive;
            _targetRing.SetActive(show);
            if (!show) return;
            _targetRing.transform.position = Target.Position + Vector3.up * 0.07f;
            _targetRing.transform.localScale = Vector3.one * (Target.Radius * 2f + 0.6f);
        }

        /// <summary>World position of the tracked quest's next step (map pin and HUD arrow). Other zones point to the portal.</summary>
        public Vector3? QuestTargetPosition()
        {
            var q = Quests?.Tracked;
            if (q == null) return null;
            if (q.State == QuestState.ReadyToTurnIn) return NpcPin(q.Def.turnInNpc, q.Def.zone);
            int cur = q.CurrentObjective;
            if (cur < 0) return null;
            var o = q.Def.objectives[cur];
            if (!string.IsNullOrEmpty(o.location)) return LocationPin(o.location);
            switch (o.Type)
            {
                case ObjectiveType.Talk: return NpcPin(o.target, q.Def.zone);
                case ObjectiveType.Gather:
                {
                    Vector3? best = null; float bd = float.MaxValue;
                    foreach (var g in Gatherables)
                    {
                        if (g == null || g.ItemId != o.target || !g.Ready || ZoneRegistry.At(g.transform.position).Id != ZoneId) continue;
                        float d = (g.transform.position - Player.transform.position).sqrMagnitude;
                        if (d < bd) { bd = d; best = g.transform.position; }
                    }
                    if (best.HasValue) return best;
                    return ZonePin(q.Def.zone, OnMother ? MotherIslandLayout.GladeCenter : (Vector3?)null);
                }
                case ObjectiveType.Defeat:
                case ObjectiveType.DefeatAny:
                {
                    Vector3? best = null; float bd = float.MaxValue;
                    foreach (var e in Enemies)
                    {
                        if (e == null || e.Combatant == null || !e.Combatant.Alive || e.ZoneId != ZoneId || e.IsBoss) continue;
                        if (o.Type == ObjectiveType.Defeat && e.Def.id != o.target) continue;
                        float d = (e.transform.position - Player.transform.position).sqrMagnitude;
                        if (d < bd) { bd = d; best = e.transform.position; }
                    }
                    if (best.HasValue) return best;
                    return ZonePin(q.Def.zone, OnMother ? MotherIslandLayout.GladeCenter : (Vector3?)null);
                }
                case ObjectiveType.DefeatGuardian:
                    return CurrentIsle != null && CurrentIsle.Def.boss != null ? CurrentIsle.BossPosition : ZonePin(q.Def.zone, null);
                case ObjectiveType.Discover:
                    return ZonePin(o.target, null);
                case ObjectiveType.Explore:
                    return ZonePin(q.Def.zone ?? o.target, null);
                case ObjectiveType.Research: return Island.Academy.DoorPosition;
                case ObjectiveType.UseItem: return Dragon != null ? Dragon.transform.position : (Vector3?)null;
                case ObjectiveType.Deliver: return NpcPin(q.Def.turnInNpc, q.Def.zone);
            }
            return null;
        }

        Vector3? NpcPin(string npcId, string zone)
        {
            if (!string.IsNullOrEmpty(npcId) && Npcs.TryGetValue(npcId, out var n) && n != null) return n.transform.position;
            return ZonePin(zone, null);
        }

        /// <summary>Inside the zone: the fallback point. Another zone: the portal that leads there.</summary>
        Vector3? ZonePin(string zone, Vector3? fallback)
        {
            if (string.IsNullOrEmpty(zone) || zone == ZoneId) return fallback;
            if (OnMother) return Locations.TryGetValue("portal", out var p) ? p.pos : (Vector3?)null;
            return CurrentIsle != null && CurrentIsle.ReturnPortal != null ? CurrentIsle.ReturnPortal.Root.transform.position : (Vector3?)null;
        }

        Vector3? LocationPin(string id)
        {
            if (Locations.TryGetValue(id, out var loc)) return loc.zone == ZoneId ? loc.pos : ZonePin(loc.zone, null);
            int colon = id.IndexOf(':');
            if (colon > 0) return ZonePin(id.Substring(0, colon), null);
            return null;
        }

        // ------------------------------------------------------------------ saving

        public SaveData BuildSave()
        {
            var r = ResearchState ?? new SaveData();
            var d = new SaveData
            {
                playerName = PlayerName,
                starterElement = StarterElement.ToString(),
                dragonName = DragonName,
                bond = Bond,
                coins = Coins,
                rank = Progress.Rank.ToString(),
                xp = Progress.Xp,
                sameRankWins = Progress.SameRankWins,
                research = new List<string>(Progress.CompletedResearch),
                guardians = new List<string>(Progress.DefeatedGuardians),
                quests = Quests.ToSave(),
                ring = Ring.ToSave(),
                bank = Bank.ToSave(),
                playerHp = PlayerC != null ? PlayerC.Hp : -1,
                dragonHp = DragonC != null ? Mathf.Max(1, DragonC.Hp) : -1,
                playTimeSeconds = PlayTime,
                zone = ZoneId,
                discoveredIslands = new List<string>(Zones.Discovered),
                unlockedPortals = new List<string>(Zones.Attuned),
                fog = Fog.ToSave(),
                trackedQuest = Quests.TrackedId,
                riftsCompleted = RiftsCompleted,
                riftHistory = new List<string>(r.riftHistory ?? new List<string>()),
                bankPages = BankPages
            };
            SaveResearch(d);
            if (Player != null && !Fainting && !Travelling)
            {
                var p = Player.transform.position;
                d.px = p.x; d.py = p.y; d.pz = p.z; d.hasPosition = true;
            }
            return d;
        }

        public bool SaveNow()
        {
            if (!Running || Saves == null || Travelling) return false;
            bool ok = Saves.Save(BuildSave());
            Saves.SaveSettings(Settings);
            return ok;
        }

        void OnApplicationPause(bool paused) { if (paused) SaveNow(); }
        void OnApplicationQuit() { SaveNow(); }
    }
}
