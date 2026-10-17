using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Zone travel and the elemental isles: build an isle behind a fade (terrain, props, NavMesh, NPCs,
    /// creatures, guardian, fog), move the tamer and dragon there, run fog reveal / area exploration / barrier
    /// unlocks while there, and tear it down again on the way home.
    /// </summary>
    public partial class GameSession
    {
        readonly List<string> _isleNpcs = new List<string>();
        readonly List<GatherableNode> _isleGatherables = new List<GatherableNode>();
        /// <summary>Where the next trip home lands instead of the Portal Stone (a rift returns you to its fissure).</summary>
        Vector3? _returnPoint;
        float _returnYaw;

        public bool IsAreaUnlocked(IsleArea area)
        {
            if (area == null || area.unlock == null) return true;
            if (Zones != null && Zones.ExplorerMode) return true;
            bool hasQuest = !string.IsNullOrEmpty(area.unlock.quest), hasRank = !string.IsNullOrEmpty(area.unlock.rank);
            if (!hasQuest && !hasRank) return true;
            if (hasQuest && Quests.Get(area.unlock.quest)?.State == QuestState.Completed) return true;
            if (hasRank && Progress.Rank >= GameData.ParseRank(area.unlock.rank)) return true;
            return false;
        }

        /// <summary>Travel through a portal (fade, build, warp). Returns false when the trip is not allowed.</summary>
        public bool Travel(string zoneId)
        {
            if (Travelling || Fainting || !Running) return false;
            var block = Zones.CanTravel(zoneId, Progress.Rank, q => Quests.Get(q)?.State == QuestState.Completed);
            if (block != TravelBlock.None)
            {
                GameEvents.RaiseNotice(ZoneService.BlockMessage(block, GameData.Isle(zoneId)), NoticeKind.Warning);
                GameEvents.RaiseUiSound("error");
                return false;
            }
            StartCoroutine(TravelRoutine(zoneId));
            return true;
        }

        IEnumerator TravelRoutine(string zoneId)
        {
            Travelling = true;
            UI?.Panels.CloseAll();
            Dialogue.Clear();
            Target = null;
            Dragon.Disengage();
            GameEvents.RaiseUiSound("portal");
            VfxFactory.SwirlBurst(Player.transform.position + Vector3.up, ColorUtil.Hex("#9FE7FF"));
            if (UI != null) yield return UI.Fader.FadeTo(1f, 0.55f);
            SaveNowForce();

            Vector3 arrival; float yaw;
            float t0 = Time.realtimeSinceStartup;
            if (zoneId == MotherIslandLayout.ZoneId)
            {
                DestroyIsle();
                arrival = MotherPortals.TryGetValue("waystone", out var w) ? IslandBuilder.OnGround(w.Front) : IslandBuilder.OnGround(MotherIslandLayout.Spawn);
                yaw = WaystoneYaw + 180f;
                if (_returnPoint.HasValue) { arrival = IslandBuilder.OnGround(_returnPoint.Value); yaw = _returnYaw; _returnPoint = null; }
                Zones.Arrive(zoneId);
            }
            else BuildZone(zoneId, out arrival, out yaw);
            LastBuildSeconds = Time.realtimeSinceStartup - t0;

            Player.Teleport(arrival, yaw);
            WarpDragonNear(arrival);
            Dragon.RecoverToPlayer(false);
            Cam.SnapTo(arrival);
            ApplyZonePresentation(zoneId);
            yield return null;
            yield return null;
            if (UI != null) yield return UI.Fader.FadeTo(0f, 0.7f);
            Travelling = false;
            var isle = GameData.Isle(zoneId);
            GameEvents.RaiseBanner(isle != null ? isle.displayName : "Mother Island", isle != null ? isle.subtitle : "Home, sweet home.");
            GameEvents.RaiseZoneChanged(zoneId);
            Quests.Refresh();
            Quests.FollowZone(zoneId, MotherIslandLayout.ZoneId);
            SaveNow();
        }

        /// <summary>Seconds the last zone build took (behind the fade).</summary>
        public float LastBuildSeconds { get; private set; }

        bool SaveNowForce()
        {
            if (!Running || Saves == null) return false;
            return Saves.Save(BuildSave());
        }

        /// <summary>Builds an isle synchronously (used behind the travel fade and when loading a save there).</summary>
        void BuildZone(string zoneId, out Vector3 arrival, out float yaw)
        {
            DestroyIsle();
            var def = GameData.Isle(zoneId);
            CurrentIsle = IsleBuilder.Build(def, _worldRoot, Application.isMobilePlatform);
            var surface = CurrentIsle.Root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = (1 << IslandBuilder.GroundLayer) | (1 << IslandBuilder.ObstacleLayer) | (1 << IslandBuilder.BoundaryLayer);
            surface.BuildNavMesh();

            // Places for quest pins.
            foreach (var kv in CurrentIsle.Points) Locations[def.id + ":" + kv.Key] = (def.id, kv.Value);
            Locations[def.id] = (def.id, CurrentIsle.Arrival);

            // NPCs.
            foreach (var n in def.npcs)
            {
                if (Npcs.ContainsKey(n.npc)) continue;
                var outfit = System.Enum.TryParse(n.outfit, true, out Outfit o) ? o : Outfit.Guide;
                HumanoidFactory.Look look = null;
                if (!string.IsNullOrEmpty(n.top) || !string.IsNullOrEmpty(n.accent))
                {
                    look = HumanoidFactory.LookFor(outfit);
                    if (!string.IsNullOrEmpty(n.top)) look.Top = ColorUtil.Hex(n.top);
                    if (!string.IsNullOrEmpty(n.trim)) look.TopTrim = ColorUtil.Hex(n.trim);
                    if (!string.IsNullOrEmpty(n.hair)) look.Hair = ColorUtil.Hex(n.hair);
                    if (!string.IsNullOrEmpty(n.accent)) look.Accent = ColorUtil.Hex(n.accent);
                }
                var npc = SpawnNpc(n.npc, outfit, CurrentIsle.Shape.OnGroundLocal(n.x, n.z), n.yaw, look);
                if (npc != null) _isleNpcs.Add(n.npc);
            }

            // Gather nodes.
            foreach (var g in CurrentIsle.Gatherables) { HookGatherable(g); _isleGatherables.Add(g); }

            // Barriers: open the ones already unlocked; locked ones explain themselves.
            foreach (var b in CurrentIsle.Barriers)
            {
                if (IsAreaUnlocked(b.Area)) OpenBarrier(b, false);
                else
                {
                    var bar = b;
                    string hint = b.Area.unlock != null && !string.IsNullOrEmpty(b.Area.unlock.hint) ? b.Area.unlock.hint : "Something blocks the way to " + b.Area.displayName + ".";
                    var i = Interactable.Add(b.Root, "barrier_" + b.AreaId, "Look at", b.Area.displayName, 3.5f, () => GameEvents.RaiseNotice(hint, NoticeKind.Info), () => !bar.Open, 1);
                    i.Icon = "scroll";
                }
            }

            // Return portal.
            var ret = CurrentIsle.ReturnPortal;
            AddPoint("return_portal", "Travel to", "Mother Island", ret.Front, 2.8f, () => Travel(MotherIslandLayout.ZoneId), "map", CurrentIsle.Root.transform);

            // Creatures.
            foreach (var area in def.areas)
                foreach (var sp in area.spawns)
                {
                    if (!GameData.Enemies.TryGetValue(sp.enemy, out var ed)) continue;
                    for (int k = 0; k < sp.count; k++)
                    {
                        Vector2 off = Random.insideUnitCircle * sp.radius;
                        Vector3 p = CurrentIsle.Shape.OnGroundLocal(sp.x + off.x, sp.z + off.y);
                        if (!UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                        if (EnemyController.InSafeZone(hit.position)) continue;
                        SpawnEnemy(ed, hit.position, def.id, area.id);
                    }
                }
            if (def.boss != null && !string.IsNullOrEmpty(def.boss.enemy) && GameData.Enemies.TryGetValue(def.boss.enemy, out var bd))
            {
                Vector3 bp = CurrentIsle.BossPosition;
                if (UnityEngine.AI.NavMesh.SamplePosition(bp, out var hit, 4f, UnityEngine.AI.NavMesh.AllAreas)) bp = hit.position;
                var boss = SpawnEnemy(bd, bp, def.id, def.boss.area);
                var bc = BossController.Attach(boss, CurrentIsle.BossPosition, def.boss.arenaRadius);
                bc.SummonRequested += (b, id, count) => { if (GameData.Enemies.TryGetValue(id, out var sd)) SummonAround(b.Enemy, sd, count); };
            }

            // Fog of war grid (4 m cells over the isle bounds).
            var bounds = CurrentIsle.Shape.LocalBounds();
            var shape = CurrentIsle.Shape;
            Vector3 o0 = shape.Origin;
            Fog.Ensure(def.id, o0.x + bounds.x - 6f, o0.z + bounds.y - 6f, bounds.z - bounds.x + 12f, bounds.w - bounds.y + 12f, 4f,
                (x, z) => shape.Inside(new Vector3(x, 0, z), 0f));
            Fog.Reveal(def.id, CurrentIsle.Arrival.x, CurrentIsle.Arrival.z, 18f);

            bool first = Zones.Arrive(zoneId);
            if (IsRiftZone(zoneId))
            {
                // Rift pockets are short-lived: never recorded as discovered or attuned (they would pollute the save).
                Zones.Discovered.Remove(zoneId);
                Fog.Reveal(def.id, CurrentIsle.Arrival.x, CurrentIsle.Arrival.z, 60f);
            }
            else
            {
                if (first)
                {
                    GameEvents.RaiseZoneDiscovered(zoneId);
                    Quests.Report(ObjectiveType.Discover, zoneId);
                }
                Zones.Attune(zoneId);
            }
            arrival = CurrentIsle.Arrival;
            yaw = CurrentIsle.ArrivalYaw;
        }

        void DestroyIsle()
        {
            if (CurrentIsle == null) return;
            string id = CurrentIsle.Def.id;
            foreach (var e in Enemies.ToArray())
                if (e != null && e.ZoneId == id) { Sim?.Unregister(e.Combatant); Enemies.Remove(e); Destroy(e.gameObject); }
            for (int i = _respawns.Count - 1; i >= 0; i--) if (_respawns[i].Zone == id) _respawns.RemoveAt(i);
            foreach (var n in _isleNpcs) { if (Npcs.TryGetValue(n, out var npc) && npc != null) Destroy(npc.gameObject); Npcs.Remove(n); }
            _isleNpcs.Clear();
            foreach (var g in _isleGatherables) Gatherables.Remove(g);
            _isleGatherables.Clear();
            var stale = new List<string>();
            foreach (var kv in Locations) if (kv.Value.zone == id) stale.Add(kv.Key);
            foreach (var k in stale) Locations.Remove(k);
            if (ActiveBoss != null) { ActiveBoss = null; GameEvents.RaiseBossEngaged(null); }
            IsleBuilder.Destroy(CurrentIsle);
            CurrentIsle = null;
            if (IsRiftZone(id)) OnRiftZoneLeft(id);
        }

        /// <summary>Lighting, haze, decor ring, fog veil and ambience for the zone the player is in.</summary>
        void ApplyZonePresentation(string zoneId)
        {
            var isle = zoneId != MotherIslandLayout.ZoneId ? GameData.Isle(zoneId) : null;
            if (isle == null)
            {
                EnvironmentBuilder.Apply(AtmosphereProfile.MotherIsland);
                EnvironmentBuilder.MoveDecor(Vector3.zero, null);
                Audio?.SetZoneAmbience(null);
                _fogView?.Show(null, null, AtmosphereProfile.MotherIsland.Veil);
                return;
            }
            var atm = AtmosphereProfile.From(isle.atmosphere);
            EnvironmentBuilder.Apply(atm);
            EnvironmentBuilder.MoveDecor(isle.Origin, isle.Element);
            Audio?.SetZoneAmbience(isle.audio != null ? isle.audio.ambience : null);
            _fogView?.Show(Fog, CurrentIsle, atm.Veil);
        }

        /// <summary>Fog reveal, area exploration and unlock checks (throttled).</summary>
        void UpdateZone(float dt)
        {
            if (CurrentIsle == null || Travelling) return;
            string id = CurrentIsle.Def.id;
            _fogTimer -= dt;
            if (_fogTimer <= 0f)
            {
                _fogTimer = 0.25f;
                Vector3 p = Player.transform.position;
                Fog.Reveal(id, p.x, p.z, 15f);
                int pct = Mathf.FloorToInt(Fog.ExploredFraction(id) * 100f);
                Quests.ReportAtLeast(ObjectiveType.Explore, id, pct);
            }
            _zoneTimer -= dt;
            if (_zoneTimer > 0f) return;
            _zoneTimer = 1f;
            foreach (var a in CurrentIsle.Def.areas)
            {
                string key = id + ":" + a.id;
                if (_exploredAreas.Contains(key)) continue;
                Vector3 c = CurrentIsle.Shape.LocalToWorld(a.x, a.z);
                if (Fog.CircleFraction(id, c.x, c.z, a.radius * 0.6f) < 0.45f) continue;
                _exploredAreas.Add(key);
                Quests.Report(ObjectiveType.Explore, a.id);
                Quests.Report(ObjectiveType.Visit, key);
                GameEvents.RaiseNotice("Explored: " + a.displayName, NoticeKind.Info);
            }
            foreach (var b in CurrentIsle.Barriers)
                if (!b.Open && IsAreaUnlocked(b.Area)) OpenBarrier(b, true);
        }

        void OpenBarrier(IsleBarrierInstance b, bool announce)
        {
            b.Open = true;
            if (b.Root == null) return;
            if (announce)
            {
                VfxFactory.SwirlBurst(b.Position + Vector3.up * 1.5f, VfxFactory.ElementColor(CurrentIsle.Def.Element));
                VfxFactory.LeafBurst(b.Position + Vector3.up * 1.2f, VfxFactory.ElementColor(CurrentIsle.Def.Element), 30);
                GameEvents.RaiseBanner(b.Area.displayName, "The way is open!");
                GameEvents.RaiseAreaUnlocked(CurrentIsle.Def.id + ":" + b.AreaId);
                GameEvents.RaiseUiSound("unlock");
            }
            b.Root.SetActive(false);
        }

        /// <summary>Explorer mode (testing): every isle and area open. Saved in settings.</summary>
        public void SetExplorerMode(bool on)
        {
            Settings.explorerMode = on;
            if (Zones != null) Zones.ExplorerMode = on;
            Saves.SaveSettings(Settings);
        }
    }
}
