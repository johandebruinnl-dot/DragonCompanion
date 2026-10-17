using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Runs one play session on Mother Island: owns the gameplay services, spawns the tamer and dragon,
    /// routes player commands, applies combat outcomes/rewards, drives quests, dialogue, music state and saves.
    /// Rendering, UI and audio only observe this class.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class GameSession : MonoBehaviour, IRewardSink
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

        // ---- world
        public IslandBuildResult Island { get; private set; }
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

        // ---- per-player state
        public ElementId StarterElement { get; private set; } = ElementId.Forest;
        public string DragonName { get; private set; } = "Sprout";
        public string PlayerName { get; private set; } = "Tamer";
        public float Bond { get; private set; }
        public int Coins { get; private set; }
        public float PlayTime { get; private set; }

        public bool Running { get; private set; }
        public Combatant Target { get; private set; }
        public Interactable FocusInteractable { get; private set; }
        public MusicState Music { get; private set; }
        public bool Fainting { get; private set; }
        public bool InCutscene { get; private set; }

        public static readonly StatBlock PlayerStats = new StatBlock { health = 100, power = 8, defense = 4, mana = 60, stamina = 100, moveSpeed = 4.6f }; // [PROPOSED]

        float _autosaveTimer = 60f;
        float _dragonRecoverTimer;
        float _petCooldown;
        float _victoryTimer;
        bool _restoring;
        readonly List<(float at, Vector3 home)> _respawns = new List<(float, Vector3)>();
        Transform _actorsRoot;
        GameObject _targetRing;
        Interactable _dragonInteract;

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
            Dialogue = new DialogueService(id => GameData.Dialogues.TryGetValue(id, out var d) ? d : null)
            {
                Format = FormatText,
                ActionHandler = OnDialogueAction
            };
            Dialogue.Ended += OnDialogueEnded;
            SpawnWorldActors();
            _targetRing = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(_targetRing.GetComponent<Collider>());
            _targetRing.name = "TargetRing";
            _targetRing.transform.rotation = Quaternion.Euler(90, 0, 0);
            _targetRing.GetComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.SharedMarker("target_ring", new Color(1f, 0.82f, 0.3f, 0.95f), Color.clear, 1f, 0.14f);
            _targetRing.SetActive(false);
        }

        string FormatText(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var el = GameData.Element(StarterElement);
            return s.Replace("{player}", PlayerName).Replace("{dragon}", DragonName).Replace("{element}", el != null ? el.displayName : StarterElement.ToString());
        }

        void SpawnWorldActors()
        {
            // NPCs.
            var mentor = NpcController.Create(GameData.Npcs["mentor"], Outfit.Mentor, IslandBuilder.OnGround(MotherIslandLayout.MentorPos), 200f);
            var fern = NpcController.Create(GameData.Npcs["fern"], Outfit.Shopkeeper, IslandBuilder.OnGround(MotherIslandLayout.FernPos), 250f);
            var lumi = NpcController.Create(GameData.Npcs["lumi"], Outfit.Teacher, IslandBuilder.OnGround(MotherIslandLayout.LumiPos), 180f);
            foreach (var n in new[] { mentor, fern, lumi })
            {
                n.transform.SetParent(_actorsRoot, true);
                Npcs[n.Def.id] = n;
                string id = n.Def.id;
                n.Interactable = Interactable.Add(n.gameObject, "npc_" + id, "Talk to", n.Def.displayName, 2.6f, () => TalkTo(id), null, 3);
                n.Interactable.Icon = "talk";
                RevealTarget.Add(n.gameObject, 1.0f, 1.2f, 2);
            }

            // Doors and services — every named place is reachable and usable.
            AddPoint("door_academy", "Enter", "Dragon Academy", Island.Academy.DoorPosition, 2.6f, () => UI.Panels.Open(PanelId.Academy), "door");
            AddPoint("door_shop", "Enter", "Forest Shop", Island.ForestShop.DoorPosition, 2.4f, () => UI.Panels.Open(PanelId.Shop), "door");
            AddPoint("notice", "Read", "Notice Board", IslandBuilder.OnGround(MotherIslandLayout.NoticeBoardPos) - new Vector3(MotherIslandLayout.NoticeBoardPos.x, 0, MotherIslandLayout.NoticeBoardPos.z).normalized * 1.2f, 2.4f, () => UI.Panels.Open(PanelId.Journal), "scroll");
            AddPoint("fountain", "Rest at", "the Fountain", new Vector3(0, 0, -3.3f), 2.2f, RestAtFountain, "fountain");
            AddPoint("telescope", "Look through", "Telescope", IslandBuilder.OnGround(MotherIslandLayout.OverlookCenter + new Vector3(2.2f, 0, -1.5f)), 2.2f, () => StartCoroutine(TelescopeView()), "map");

            // Gatherables.
            var gather = new GameObject("Gatherables").transform;
            gather.SetParent(_actorsRoot, false);
            var rng = new Rng(55);
            foreach (var p in MotherIslandLayout.SunpetalSpots) AddGatherable(gather, "sunpetal", p, rng);
            foreach (var p in MotherIslandLayout.DewleafSpots) AddGatherable(gather, "dewleaf", p, rng);
            foreach (var p in MotherIslandLayout.ShardSpots) AddGatherable(gather, "verdant_shard", p, rng);
        }

        void AddPoint(string id, string verb, string name, Vector3 pos, float radius, System.Action action, string icon)
        {
            var go = new GameObject("Point_" + id);
            go.transform.SetParent(_actorsRoot, false);
            go.transform.position = pos;
            var i = Interactable.Add(go, id, verb, name, radius, action, null, 2);
            i.Icon = icon;
        }

        void AddGatherable(Transform parent, string item, Vector3 p, Rng rng)
        {
            var node = GatherableNode.Create(parent, item, IslandBuilder.OnGround(p), rng.Range(0, 360f));
            node.Interactable.OnInteract = () => Gather(node);
            Gatherables.Add(node);
        }

        // ------------------------------------------------------------------ session lifecycle

        void CreateServices()
        {
            Ring = new InventoryService(GameData.Item);
            Bank = new InventoryService(GameData.Item, 60);
            Progress = new ProgressionService(GameData.RankInfo);
            Quests = new QuestService(GameData.QuestOrder, this);
            Quests.Started += OnQuestStarted;
            Quests.Progressed += OnQuestProgress;
            Quests.ReadyToTurnIn += OnQuestReady;
            Quests.Completed += OnQuestCompleted;
            Sim = new CombatSimulation(GameData.Matrix, GameData.Ability, Random.Range(1, 99999));
            Sim.Defeated += OnDefeated;
            if (CombatFx == null) CombatFx = gameObject.AddComponent<CombatPresentation>();
            CombatFx.Bind(Sim, Cam);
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
            SpawnEnemies();
            Running = true;
            _restoring = false;
            Quests.Start("q_welcome");
            GameEvents.RaiseBanner("Mother Island", "Welcome, young tamer!");
            Audio?.SetMusic(MusicState.Exploration, true);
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
            Progress.Restore(GameData.ParseRank(d.rank), d.xp, d.sameRankWins, d.research, d.guardians);
            Ring.LoadFrom(d.ring);
            Bank.LoadFrom(d.bank);
            Quests.LoadFrom(d.quests);
            Vector3 pos = d.hasPosition ? new Vector3(d.px, d.py, d.pz) : MotherIslandLayout.Spawn;
            if (!IslandBuilder.InsideIsland(pos, 2f) || EnemyNear(pos)) pos = MotherIslandLayout.Spawn;
            SpawnCompanions(IslandBuilder.OnGround(pos), 0f);
            if (d.playerHp > 0) PlayerC.Hp = Mathf.Clamp(d.playerHp, 1, PlayerC.MaxHp);
            if (d.dragonHp > 0) DragonC.Hp = Mathf.Clamp(d.dragonHp, 1, DragonC.MaxHp);
            SpawnEnemies();
            Running = true;
            _restoring = false;
            // If no quest is active (fresh data or all done), make sure the chain is in a valid state.
            if (Quests.Tracked == null && !Quests.AllCompleted && Quests.Get("q_welcome").State == QuestState.Locked) Quests.Start("q_welcome");
            GameEvents.RaiseBanner("Welcome back!", PlayerName + " & " + DragonName);
            Audio?.SetMusic(MusicState.Exploration, true);
        }

        bool EnemyNear(Vector3 p)
        {
            foreach (var h in MotherIslandLayout.ShroomlingHomes) if ((h - p).sqrMagnitude < 100f) return true;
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
            Player = null; Dragon = null; PlayerC = null; DragonC = null;
            if (CombatFx != null) { Destroy(CombatFx); CombatFx = null; }
            if (_targetRing) _targetRing.SetActive(false);
        }

        void SpawnCompanions(Vector3 pos, float yaw)
        {
            Player = PlayerController.Create(Cam);
            Player.transform.SetParent(_actorsRoot, true);
            Player.Teleport(pos, yaw);
            Player.Sim = Sim;
            PlayerC = Sim.Register(PlayerName, Faction.Player, ElementId.Neutral, Progress.Rank, PlayerStats, Player);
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
            DragonC = Sim.Register(DragonName, Faction.Player, StarterElement, Progress.Rank, def.stats, Dragon);
            DragonC.Radius = 0.3f;
            Dragon.Combatant = DragonC;
            RevealTarget.Add(Dragon.gameObject, 0.45f, 0.95f, 1);
            Dragon.Agent.Warp(UnityEngine.AI.NavMesh.SamplePosition(pos + new Vector3(1.0f, 0, -1.0f), out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position : pos);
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
            foreach (var n in Npcs.Values) n.Player = Player.transform;
        }

        void SpawnEnemies()
        {
            foreach (var h in MotherIslandLayout.ShroomlingHomes) SpawnEnemy(IslandBuilder.OnGround(h));
        }

        void SpawnEnemy(Vector3 home)
        {
            var def = GameData.Enemies["shroomling"];
            var e = EnemyController.Create(def, home);
            e.transform.SetParent(_actorsRoot, true);
            e.Sim = Sim;
            e.Combatant = Sim.Register(def.displayName, Faction.Enemy, def.Element, def.Rank, def.stats, e, def.id);
            e.Combatant.Radius = 0.42f;
            e.Combatant.HpRegenPerSecond = 0f;
            RevealTarget.Add(e.gameObject, 0.5f, 1.0f, 2);
            e.PlayerSide = PlayerSideCombatants;
            e.Alerted += OnEnemyAlerted;
            e.Despawned += OnEnemyDespawned;
            Enemies.Add(e);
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
            Player.InputLocked = uiBlocking || dialogue || Fainting || InCutscene || Player.Rig.Gathering;
            var input = InputAdapter.Instance.Current;

            if (dialogue)
            {
                if (input.Advance && UI != null) UI.DialogueUi.AdvanceOrComplete();
            }
            else if (!uiBlocking && !Fainting && !InCutscene)
            {
                HandleGameplayInput(input);
            }
            if (!dialogue && !Fainting && !InCutscene) HandlePanelInput(input, uiBlocking);

            UpdateFocus();
            Sim.Advance(dt);
            UpdateCombatFlow(dt);
            UpdateRespawns();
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
            FocusInteractable = (Dialogue.Active || Fainting) ? null : Interactable.Best(Player.transform.position, Player.transform.forward);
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
            var skill = GameData.Ability(Dragon.Def.skillAbility);
            if (Sim.CooldownRemaining(DragonC, skill.id) > 0f) { GameEvents.RaiseNotice(skill.displayName + " isn't ready yet.", NoticeKind.Warning); return; }
            if (!EnsureTarget(14f)) { GameEvents.RaiseNotice("Click a creature to choose a target first.", NoticeKind.Warning); return; }
            Dragon.Engage(Target, true);
        }

        public void CastSparkBolt()
        {
            if (!EnsureTarget(12f)) { GameEvents.RaiseNotice("Click a creature to choose a target first.", NoticeKind.Warning); return; }
            var r = Sim.TryCast(PlayerC, "spark_bolt", Target);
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
            var r = Sim.TryCast(PlayerC, "healing_bloom");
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
            GrantXp(def.xpReward);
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
            Quests.Report(ObjectiveType.Defeat, def.id);
            _respawns.Add((Time.time + def.respawnSeconds, ec.Home));
            bool othersEngaged = false;
            foreach (var e in Enemies) if (e != null && e != ec && e.Engaged) othersEngaged = true;
            if (!othersEngaged) { _victoryTimer = 3f; SetMusic(MusicState.Victory); }
        }

        void OnEnemyAlerted(EnemyController e)
        {
            Audio?.PlaySfx("alert", e.transform.position);
            GameEvents.RaiseFloatingText(e.transform.position + Vector3.up * 1.5f, "!", UIStyle.Red, 2.2f);
            if (Music == MusicState.Exploration || Music == MusicState.Victory) SetMusic(MusicState.Alert);
            // The dragon defends its tamer.
            if (!DragonC.Exhausted && Dragon.EngageTarget == null && e.Target != null) Dragon.Engage(e.Combatant, false);
        }

        void OnEnemyDespawned(EnemyController e)
        {
            Sim.Unregister(e.Combatant);
            Enemies.Remove(e);
        }

        void UpdateRespawns()
        {
            for (int i = _respawns.Count - 1; i >= 0; i--)
            {
                if (Time.time < _respawns[i].at) continue;
                if ((_respawns[i].home - Player.transform.position).sqrMagnitude < 36f) { _respawns[i] = (Time.time + 5f, _respawns[i].home); continue; }
                SpawnEnemy(_respawns[i].home);
                VfxFactory.Poof(_respawns[i].home + Vector3.up * 0.3f, 0.6f);
                _respawns.RemoveAt(i);
            }
        }

        void UpdateCombatFlow(float dt)
        {
            bool engaged = false;
            foreach (var e in Enemies)
                if (e != null && e.Engaged && e.Target != null && e.Target.Faction == Faction.Player) { engaged = true; break; }
            if (Player != null) Player.FaceTarget = Target != null && Target.Alive ? Target.Position : (Vector3?)null;

            if (engaged && Music != MusicState.Combat && Music != MusicState.Boss && _victoryTimer <= 0f) SetMusic(MusicState.Combat);
            if (_victoryTimer > 0f)
            {
                _victoryTimer -= dt;
                if (_victoryTimer <= 0f) SetMusic(engaged ? MusicState.Combat : MusicState.Exploration);
            }
            else if (!engaged && (Music == MusicState.Combat || Music == MusicState.Alert)) SetMusic(MusicState.Exploration);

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
            Player.Teleport(IslandBuilder.OnGround(MotherIslandLayout.Spawn), 0f);
            Sim.Revive(PlayerC, 1f);
            Sim.Revive(DragonC, 1f);
            Dragon.SetExhausted(false);
            Dragon.RecoverToPlayer(false);
            Cam.SnapTo(Player.transform.position);
            SetMusic(MusicState.Exploration);
            yield return new WaitForSeconds(0.3f);
            if (UI != null) yield return UI.Fader.FadeTo(0f, 0.6f);
            GameEvents.RaiseNotice("Master Rowan helped you back to the fountain. You're safe here!", NoticeKind.Info);
            Fainting = false;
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
            GameEvents.RaiseNotice("Forest Isle is closest. Your first expedition will begin there!", NoticeKind.Quest);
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
            if (!node.Ready) yield break;
            node.Harvest();
            int overflow = Ring.Add(node.ItemId, node.Amount);
            int got = node.Amount - overflow;
            if (got > 0)
            {
                GameEvents.RaiseItemCollected(node.ItemId, got);
                Quests.Report(ObjectiveType.Gather, node.ItemId, got);
                VfxFactory.Burst(node.transform.position + Vector3.up * 0.5f, new Color(1f, 0.95f, 0.6f), 16, 2f, 0.22f, 0.7f, true);
            }
        }

        public void TalkTo(string npcId)
        {
            if (Dialogue.Active || !Npcs.TryGetValue(npcId, out var npc)) return;
            npc.Rig.Talking = true;
            Cam.SetOverride((npc.transform.position + Player.transform.position) * 0.5f + Vector3.up * 1.1f, 7.5f, 28f, Cam.Yaw);
            Audio?.PlayVoice(npcId, npc.Def.voicePitch, "...");

            if (npcId == "fern") { Dialogue.Play("fern_hello", () => UI.Panels.Open(PanelId.Shop)); return; }
            if (npcId == "lumi") { Dialogue.Play("lumi_hello", () => UI.Panels.Open(PanelId.Academy)); return; }

            var turned = Quests.TurnInAt(npcId);
            if (turned.Count > 0) return; // completion dialogue is queued by OnQuestCompleted
            var welcome = Quests.Get("q_welcome");
            if (npcId == "mentor" && welcome != null && welcome.State == QuestState.Active) { Dialogue.Play("mentor_intro"); return; }
            foreach (var q in Quests.All)
            {
                if (q.State == QuestState.Active && q.Def.giver == npcId && !string.IsNullOrEmpty(q.Def.startDialogue))
                {
                    Dialogue.Play(q.Def.startDialogue);
                    return;
                }
            }
            Dialogue.Play(npc.Def.idleDialogue);
        }

        void OnDialogueAction(string action)
        {
            if (action == "complete_talk") Quests.Report(ObjectiveType.Talk, "mentor");
        }

        void OnDialogueEnded()
        {
            foreach (var n in Npcs.Values) n.Rig.Talking = false;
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

        void OnQuestProgress(QuestProgress q)
        {
            if (_restoring) return;
            for (int i = 0; i < q.Def.objectives.Length; i++)
            {
                var o = q.Def.objectives[i];
                if (o.Type == ObjectiveType.Talk || o.Type == ObjectiveType.Visit || o.Type == ObjectiveType.Research) continue;
                GameEvents.RaiseNotice($"{o.text}: {q.Counts[i]}/{o.count}", NoticeKind.Quest);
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
            Progress.AddXp(amount);
            GameEvents.RaiseXp(amount);
            if (Player != null) GameEvents.RaiseFloatingText(Player.transform.position + Vector3.up * 2.1f, "+" + amount + " XP", UIStyle.Xp, 0.9f);
        }

        public void GrantCoins(int amount)
        {
            Coins += amount;
            GameEvents.RaiseCoins(Coins);
            GameEvents.RaiseNotice("+" + amount + " Coins", NoticeKind.Reward);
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

        public bool TryResearch(string researchId)
        {
            if (!GameData.Research.TryGetValue(researchId, out var def)) return false;
            if (Progress.HasResearch(researchId)) return false;
            if (!Progress.CompleteResearch(def, Ring))
            {
                GameEvents.RaiseNotice("You still need more materials for " + def.displayName + ".", NoticeKind.Warning);
                GameEvents.RaiseUiSound("error");
                return false;
            }
            GameEvents.RaiseXp(def.xpReward);
            GameEvents.RaiseBanner("Research Complete", def.displayName);
            Quests.Report(ObjectiveType.Research, researchId);
            Dragon?.PlayHappy();
            SaveNow();
            return true;
        }

        public bool TryPromote()
        {
            if (!Progress.TryPromote(Ring)) { GameEvents.RaiseUiSound("error"); return false; }
            PlayerC.Rank = Progress.Rank;
            DragonC.Rank = Progress.Rank;
            GameEvents.RaiseRankChanged(Progress.Rank);
            GameEvents.RaiseBanner("Rank " + GameData.RankLabel(Progress.Rank) + "!", "You and " + DragonName + " grew stronger together.");
            VfxFactory.LevelUp(Player.transform.position);
            SaveNow();
            return true;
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
            return true;
        }

        // ------------------------------------------------------------------ markers / targeting visuals

        void UpdateMarkers()
        {
            foreach (var n in Npcs.Values) n.Marker = QuestMarker.None;
            foreach (var q in Quests.All)
            {
                if (q.State == QuestState.ReadyToTurnIn && Npcs.TryGetValue(q.Def.turnInNpc, out var t)) t.Marker = QuestMarker.TurnIn;
                if (q.State == QuestState.Active && q.Def.id == "q_welcome") Npcs["mentor"].Marker = QuestMarker.Available;
                if (q.State == QuestState.Active && q.Def.id == "q_academy" && Npcs["lumi"].Marker == QuestMarker.None) Npcs["lumi"].Marker = QuestMarker.Available;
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

        /// <summary>World position of the current quest objective (for the map pin and HUD arrow).</summary>
        public Vector3? QuestTargetPosition()
        {
            var q = Quests?.Tracked;
            if (q == null) return null;
            if (q.State == QuestState.ReadyToTurnIn && Npcs.TryGetValue(q.Def.turnInNpc, out var t)) return t.transform.position;
            foreach (var o in q.Def.objectives)
            {
                switch (o.Type)
                {
                    case ObjectiveType.Talk: return Npcs.TryGetValue(o.target, out var n) ? n.transform.position : (Vector3?)null;
                    case ObjectiveType.Gather:
                        foreach (var g in Gatherables) if (g.ItemId == o.target && g.Ready) return g.transform.position;
                        return MotherIslandLayout.GladeCenter;
                    case ObjectiveType.Defeat: return MotherIslandLayout.GladeCenter;
                    case ObjectiveType.Research: return Island.Academy.DoorPosition;
                    case ObjectiveType.UseItem: return Dragon != null ? Dragon.transform.position : (Vector3?)null;
                }
            }
            return null;
        }

        // ------------------------------------------------------------------ saving

        public SaveData BuildSave()
        {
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
                zone = MotherIslandLayout.ZoneId
            };
            if (Player != null && !Fainting)
            {
                var p = Player.transform.position;
                d.px = p.x; d.py = p.y; d.pz = p.z; d.hasPosition = true;
            }
            return d;
        }

        public bool SaveNow()
        {
            if (!Running || Saves == null) return false;
            bool ok = Saves.Save(BuildSave());
            Saves.SaveSettings(Settings);
            return ok;
        }

        void OnApplicationPause(bool paused) { if (paused) SaveNow(); }
        void OnApplicationQuit() { SaveNow(); }
    }
}
