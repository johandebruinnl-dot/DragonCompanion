using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DragonCompanion
{
    /// <summary>[PROPOSED] Bank pages (shops.json "bank"): owner decision is 3 pages of 20, page 2 = 100, page 3 = 250 coins.</summary>
    [Serializable]
    public class BankConfig
    {
        public int pageSize = 20;
        public int maxPages = 3;
        public int[] pagePrices = { 0, 100, 250 };
        public int PriceOf(int page) => page >= 1 && page <= pagePrices.Length ? pagePrices[page - 1] : -1;
    }

    /// <summary>[PROPOSED] Auction House tuning (shops.json "auction").</summary>
    [Serializable]
    public class AuctionConfig
    {
        public float rotationSeconds = 180f;
        public int listings = 6;
        public float priceJitter = 0.2f;
        public float buyRate = 0.7f;
    }

    [Serializable] class MotherShopExtras { public BankConfig bank; public AuctionConfig auction; }

    /// <summary>
    /// Bank rules on top of two inventories (pure C#): moves between the Storage Ring and the unlocked bank pages.
    /// Every operation works on copies of the slot lists and commits both inventories only at the end, so nothing
    /// is lost or duplicated; "Deposit all" is all-or-nothing.
    /// </summary>
    public static class BankLedger
    {
        public static int UnlockedSlots(int pages, int pageSize = 20) => Mathf.Clamp(pages, 1, 3) * pageSize;

        static SlotSave At(List<SlotSave> list, int slot)
        {
            foreach (var s in list) if (s.slot == slot) return s;
            return null;
        }

        /// <summary>Places items into slots [0, limit): existing stacks first, then empty slots. Returns what did not fit.</summary>
        public static int Place(List<SlotSave> list, string item, int amount, int stackLimit, int limit)
        {
            if (amount <= 0 || stackLimit <= 0) return amount;
            list.Sort((a, b) => a.slot.CompareTo(b.slot));
            foreach (var s in list)
            {
                if (amount <= 0) break;
                if (s.slot >= limit || s.item != item || s.count >= stackLimit) continue;
                int put = Mathf.Min(stackLimit - s.count, amount);
                s.count += put;
                amount -= put;
            }
            for (int i = 0; i < limit && amount > 0; i++)
            {
                if (At(list, i) != null) continue;
                int put = Mathf.Min(stackLimit, amount);
                list.Add(new SlotSave { slot = i, item = item, count = put });
                amount -= put;
            }
            return amount;
        }

        static void Take(List<SlotSave> list, int slot, int amount)
        {
            var s = At(list, slot);
            if (s == null) return;
            s.count -= amount;
            if (s.count <= 0) list.Remove(s);
        }

        /// <summary>Moves as much of a Storage Ring stack as fits into the unlocked bank pages. Returns how many moved.</summary>
        public static int Deposit(InventoryService ring, InventoryService bank, int ringSlot, int unlockedSlots)
        {
            var stack = ring.Get(ringSlot);
            if (stack == null) return 0;
            var r = ring.ToSave(); var b = bank.ToSave();
            int left = Place(b, stack.ItemId, stack.Count, bank.StackLimit(stack.ItemId), Mathf.Min(unlockedSlots, bank.Capacity));
            int moved = stack.Count - left;
            if (moved <= 0) return 0;
            Take(r, ringSlot, moved);
            bank.LoadFrom(b);
            ring.LoadFrom(r);
            return moved;
        }

        /// <summary>Moves as much of a bank stack as fits into the Storage Ring. Returns how many moved.</summary>
        public static int Withdraw(InventoryService bank, InventoryService ring, int bankSlot)
        {
            var stack = bank.Get(bankSlot);
            if (stack == null) return 0;
            var r = ring.ToSave(); var b = bank.ToSave();
            int left = Place(r, stack.ItemId, stack.Count, ring.StackLimit(stack.ItemId), ring.Capacity);
            int moved = stack.Count - left;
            if (moved <= 0) return 0;
            Take(b, bankSlot, moved);
            ring.LoadFrom(r);
            bank.LoadFrom(b);
            return moved;
        }

        /// <summary>
        /// Deposits every Storage Ring stack the filter allows. Atomic: if anything would not fit, nothing moves.
        /// Returns false (with the item that did not fit) in that case.
        /// </summary>
        public static bool DepositAll(InventoryService ring, InventoryService bank, int unlockedSlots, Func<string, bool> canDeposit, out int moved, out string blockedItem)
        {
            moved = 0; blockedItem = null;
            var r = ring.ToSave(); var b = bank.ToSave();
            var keep = new List<SlotSave>();
            foreach (var s in r)
            {
                if (canDeposit != null && !canDeposit(s.item)) { keep.Add(s); continue; }
                int left = Place(b, s.item, s.count, bank.StackLimit(s.item), Mathf.Min(unlockedSlots, bank.Capacity));
                if (left > 0) { blockedItem = s.item; moved = 0; return false; }
                moved += s.count;
            }
            if (moved == 0) return true;
            bank.LoadFrom(b);
            ring.LoadFrom(keep);
            return true;
        }
    }

    /// <summary>The Auction House's rotating listings (pure C#, deterministic per rotation).</summary>
    public static class AuctionRules
    {
        public struct Listing { public string Item; public int Count; public int Price; }

        public static List<Listing> Rotation(ShopDef pool, int rotation, int count, float jitter, Func<string, ItemDef> lookup)
        {
            var list = new List<Listing>();
            if (pool == null || pool.stock == null) return list;
            var entries = new List<ShopEntry>();
            foreach (var e in pool.stock) if (lookup == null || lookup(e.item) != null) entries.Add(e);
            var rng = new System.Random(rotation * 7919 + 13);
            for (int i = 0; i < count && entries.Count > 0; i++)
            {
                int pick = rng.Next(entries.Count);
                var e = entries[pick];
                entries.RemoveAt(pick);
                var def = lookup?.Invoke(e.item);
                int stack = def != null && def.stackLimit > 1 ? 1 + rng.Next(3) : 1;
                float k = 1f + ((float)rng.NextDouble() * 2f - 1f) * jitter;
                list.Add(new Listing { Item = e.item, Count = stack, Price = Mathf.Max(1, Mathf.RoundToInt(e.price * stack * k)) });
            }
            return list;
        }
    }

    /// <summary>A rift pocket in progress (state for the session, HUD and tests).</summary>
    public class RiftArena
    {
        public RiftInstance Rift;
        public RiftRun Run;
        public IsleDef Def;
        public string ZoneId => Def.id;
        public bool Ready, Resolved, Abandoning;
        public float Countdown;
        public Vector3 Center;
        public readonly List<RiftMote> Motes = new List<RiftMote>();
        public readonly List<EnemyController> Creatures = new List<EnemyController>();
        public readonly List<RiftHazard> Hazards = new List<RiftHazard>();
        public int Spawned, CalmedCounted;
        public float HazardTimer;
        public RiftReward Reward;
        public string ResultTitle, ResultText;
        public System.Random Rng;
    }

    /// <summary>
    /// Mother Island districts and rifts: NPCs, doors and services of Market Row, Coin Court, the Portal Terrace
    /// and the Dragon Sanctuary; bank and auction operations; terrace arches that wake by rank; and the rift cycle
    /// (fissure → pocket arena → challenge → reward → back to the fissure).
    /// </summary>
    public partial class GameSession
    {
        public RiftService Rifts { get; private set; }
        public RiftConfig RiftSettings { get; private set; } = new RiftConfig();
        public BankConfig BankSettings { get; private set; } = new BankConfig();
        public AuctionConfig AuctionSettings { get; private set; } = new AuctionConfig();
        public RiftArena Arena { get; private set; }
        public RiftFissureView RiftView { get; private set; }
        public bool Napping => _napTimer > 0f;

        readonly List<(TerraceArch arch, Interactable point)> _archPoints = new List<(TerraceArch, Interactable)>();
        readonly Dictionary<TerraceArch, Light> _archLights = new Dictionary<TerraceArch, Light>();
        readonly HashSet<int> _auctionSold = new HashSet<int>();
        int _auctionRotation = -1;
        List<AuctionRules.Listing> _auctionListings = new List<AuctionRules.Listing>();
        GameObject _riftPoint;
        PlayerController _motherPlayer;
        float _archTimer, _troughCooldown, _napTimer, _napTotal;
        string _lastShopVisit;
        static bool _motherRegistered;

        public static readonly string[] MotherQuests = { "q_m_bank", "q_m_shops", "q_m_terrace", "q_m_rift", "q_m_care" };

        // ------------------------------------------------------------------ setup

        static void RegisterMotherServices()
        {
            if (_motherRegistered) return;
            _motherRegistered = true;
            ServiceHandlers["bank"] = () => Instance?.OpenBank();
            ServiceHandlers["auction"] = () => Instance?.OpenAuction();
            PanelManager.ExtraPanels.Add((pm, s, root) => pm.Add<BankPanel>(PanelId.Bank, s, root, "Bank", new Vector2(1560, 900), "bank"));
            PanelManager.ExtraPanels.Add((pm, s, root) => pm.Add<AuctionPanel>(PanelId.Auction, s, root, "Auction House", new Vector2(1320, 860), "auction"));
        }

        void LoadMotherData()
        {
            var shops = Resources.Load<TextAsset>("Data/shops");
            if (shops != null)
            {
                var x = JsonUtility.FromJson<MotherShopExtras>(shops.text);
                if (x != null && x.bank != null) BankSettings = x.bank;
                if (x != null && x.auction != null) AuctionSettings = x.auction;
            }
            var rifts = Resources.Load<TextAsset>("Data/rifts");
            if (rifts != null) RiftSettings = JsonUtility.FromJson<RiftConfig>(rifts.text) ?? new RiftConfig();
        }

        /// <summary>Called from the world-actor setup: NPCs, doors, services and the Portal Terrace of the new districts.</summary>
        void SpawnMotherDistricts()
        {
            RegisterMotherServices();
            LoadMotherData();
            var I = Island;
            string m = MotherIslandLayout.ZoneId;

            // ---- NPCs
            SpawnSpot("banker", Outfit.Banker, null);
            SpawnSpot("auctioneer", Outfit.Auctioneer, null);
            SpawnSpot("portal_warden", Outfit.Warden, null);
            var care = HumanoidFactory.LookFor(Outfit.Guide);
            care.Top = ColorUtil.Hex("#7AA84A"); care.Cape = ColorUtil.Hex("#C8A060"); care.Accent = ColorUtil.Hex("#FF9FC0"); care.Hair = ColorUtil.Hex("#A85A32");
            SpawnSpot("caretaker", Outfit.Guide, care);
            string[] skins = { "#F2C9A0", "#D9A27A", "#E8B98E", "#B8805A", "#F5D2B0", "#C8916A", "#EBC09A" };
            string[] hairs = { "#3A2A22", "#E8D8A0", "#7A4A2A", "#2B2B3A", "#C8552E", "#D8D8E8", "#5A3A22" };
            for (int i = 0; i < MotherIslandLayout.ElementShops.Length; i++)
            {
                var site = MotherIslandLayout.ElementShops[i];
                var pal = BuildingFactory.PaletteFor(site.Element);
                var look = HumanoidFactory.LookFor(Outfit.Merchant);
                look.Top = pal.Roof; look.TopTrim = pal.Wall; look.Cape = pal.Awning.Lighten(0.15f); look.Accent = pal.Sign;
                look.Skin = ColorUtil.Hex(skins[i % skins.Length]); look.Hair = ColorUtil.Hex(hairs[i % hairs.Length]);
                SpawnSpot(site.Keeper, Outfit.Merchant, look);
            }

            // ---- doors and services
            AddPoint("door_bank", "Enter", "the Bank", I.Bank.DoorPosition, 2.6f, OpenBank, "bank");
            AddPoint("bank_counter", "Shop at", "the General Counter", I.CounterFront, 2.4f, () => OpenShop("bank_counter"), "potion");
            AddPoint("door_auction", "Visit", "the Auction House", I.Auction.DoorPosition, 2.2f, OpenAuction, "auction");
            foreach (var site in MotherIslandLayout.ElementShops)
            {
                if (!I.ElementShops.TryGetValue(site.Element, out var shop)) continue;
                string id = site.ShopId;
                string name = GameData.Shops.TryGetValue(id, out var sd) ? sd.displayName : site.Element + " Shop";
                AddPoint("door_" + id, "Enter", name, shop.DoorPosition, 2.4f, () => OpenShop(id), "door");
                Locations[id] = (m, shop.DoorPosition);
            }

            // ---- Portal Terrace: the Portal Stone (old Waystone) and the eight element arches
            if (I.Hub != null)
            {
                MotherPortals["waystone"] = I.Hub;
                AddPoint("portal", "Use", "the Portal Stone", I.Hub.Front, 2.8f, UsePortalStone, "portal");
            }
            _archPoints.Clear();
            foreach (var arch in I.Arches)
            {
                MotherPortals["arch_" + arch.Element] = arch.Portal;
                var go = new GameObject("Point_arch_" + arch.Element);
                go.transform.SetParent(_actorsRoot, false);
                go.transform.position = arch.Portal.Front;
                var a = arch;
                var point = Interactable.Add(go, "arch_" + arch.Element, "Look at", "the Veiled Arch", 2.8f, () => UseArch(a), null, 2);
                point.Icon = "portal";
                _archPoints.Add((arch, point));
                var light = arch.Portal.Root.GetComponentInChildren<Light>();
                if (light != null) _archLights[arch] = light;
            }
            RefreshArches();

            // ---- Dragon Sanctuary
            AddPoint("trough", "Feed your dragon at", "the Trough", I.TroughFront, 2.4f, FeedAtTrough, "treat");
            AddPoint("nap_spot", "Let your dragon nap in", "the Straw Nest", I.NapSpot, 2.4f, NapAtSpot, "nest");
            AddPoint("decor_spot", "Look at", "the Decor Pedestal", I.DecorFront, 2.2f,
                () => GameEvents.RaiseNotice("Sanctuary decorations are coming soon!", NoticeKind.Info), "star");

            // ---- places for quest pins and safe ground
            Locations["bank"] = (m, I.Bank.DoorPosition);
            Locations["auction"] = (m, I.Auction.DoorPosition);
            Locations["market"] = (m, IslandBuilder.OnGround(new Vector3(MotherIslandLayout.MarketGate.x, 0, MotherIslandLayout.MarketGate.y)));
            Locations["terrace"] = Locations["portal"];
            Locations["sanctuary"] = (m, IslandBuilder.OnGround(MotherIslandLayout.SanctuaryCenter));
            Locations["trough"] = (m, I.TroughFront);
            Locations["nap_spot"] = (m, I.NapSpot);
            ZoneRegistry.Mother.AddSafeCircle(IslandBuilder.OnGround(MotherIslandLayout.TerraceCenter), 21f);
            ZoneRegistry.Mother.AddSafeCircle(IslandBuilder.OnGround(new Vector3(49f, 0, MotherIslandLayout.MarketStreetZ)), 21f);
            ZoneRegistry.Mother.AddSafeCircle(IslandBuilder.OnGround(MotherIslandLayout.CourtCenter + new Vector3(4f, 0, 6f)), 16f);
            ZoneRegistry.Mother.AddSafeCircle(IslandBuilder.OnGround(MotherIslandLayout.SanctuaryCenter), 13f);

            gameObject.AddComponent<MotherIslandDirector>().Session = this;
            if (UI != null) UI.HudLayer.gameObject.AddComponent<RiftHud>().Bind(this, UI);
            Rifts = NewRiftService();
        }

        void SpawnSpot(string npcId, Outfit outfit, HumanoidFactory.Look look)
        {
            if (!Island.NpcSpots.TryGetValue(npcId, out var spot)) { Debug.LogWarning("[GameSession] No spot for NPC " + npcId); return; }
            var n = SpawnNpc(npcId, outfit, spot.pos, spot.yaw, look);
            if (n != null) Locations["npc:" + npcId] = (MotherIslandLayout.ZoneId, spot.pos);
        }

        RiftService NewRiftService()
        {
            var r = new RiftService(RiftSettings, UnityEngine.Random.Range(1, 999999))
            {
                PickSpot = PickRiftSpot,
                CurrentRank = () => Progress != null ? Progress.Rank : Rank.F
            };
            r.Opened += OnRiftOpened;
            r.Closed += OnRiftClosed;
            return r;
        }

        /// <summary>A fresh play session started (new game, continue, load): reset rifts, auction sales and naps.</summary>
        void OnMotherSessionStarted()
        {
            ClearRiftView();
            Arena = null;
            _returnPoint = null;
            _napTimer = 0f;
            _auctionSold.Clear();
            _auctionRotation = -1;
            _lastShopVisit = null;
            Rifts = NewRiftService();
            RefreshArches();
            var portalPanel = UI != null ? UI.Panels.Get<PortalPanel>(PanelId.Portal) : null;
            var title = portalPanel != null ? portalPanel.Root.Find("Header/Title") : null;
            var text = title != null ? title.GetComponentInChildren<UnityEngine.UI.Text>() : null;
            if (text != null) text.text = "Portal Terrace";
        }

        // ------------------------------------------------------------------ per frame (driven by MotherIslandDirector)

        internal void TickMother(float dt)
        {
            if (Player != _motherPlayer)
            {
                _motherPlayer = Player;
                if (Player != null) OnMotherSessionStarted();
            }
            if (!Running || Player == null)
            {
                if (RiftView != null) ClearRiftView();
                return;
            }

            _archTimer -= dt;
            if (_archTimer <= 0f) { _archTimer = 1f; RefreshArches(); }
            _troughCooldown -= dt;

            // Shop visits (shop tour quest): whichever way the shop was opened.
            if (UI != null && UI.Panels.Current == PanelId.Shop)
            {
                var sp = UI.Panels.Get<ShopPanel>(PanelId.Shop);
                string id = sp != null && sp.Shop != null ? sp.Shop.id : null;
                if (id != null && id != _lastShopVisit) { _lastShopVisit = id; ReportVisit("shop:" + id); Quests.Refresh(); }
            }
            else _lastShopVisit = null;

            UpdateNap(dt);

            // Rifts open only while you are on Mother Island and free to walk about.
            bool canOpen = OnMother && !Travelling && !Fainting && !InCutscene;
            var rq = Quests.Get("q_m_rift");
            if (rq != null && rq.State == QuestState.Active && Rifts.Current == null) Rifts.Hurry(RiftSettings.questOpenDelay);
            Rifts.Tick(dt, canOpen);
            if (Arena != null) UpdateArena(dt);
        }

        // ------------------------------------------------------------------ Portal Terrace

        public enum ArchState { Veiled, Locked, Open }

        public ArchState StateOf(TerraceArch arch, out IsleDef isle, out TravelBlock block)
        {
            isle = GameData.IsleFor(arch.Element);
            block = TravelBlock.UnknownZone;
            if (isle == null) return ArchState.Veiled;
            block = Zones != null && Progress != null ? Zones.CanTravel(isle.id, Progress.Rank, q => Quests.Get(q)?.State == QuestState.Completed) : TravelBlock.RankTooLow;
            if (block == TravelBlock.AlreadyThere) block = TravelBlock.None;
            return block == TravelBlock.None ? ArchState.Open : ArchState.Locked;
        }

        void RefreshArches()
        {
            foreach (var (arch, point) in _archPoints)
            {
                var state = StateOf(arch, out var isle, out var block);
                arch.Portal.SetLocked(state != ArchState.Open);
                if (arch.Veil != null) arch.Veil.SetActive(state == ArchState.Veiled);
                // A sleeping arch only glimmers (a bright light right on the veil would bloom out).
                if (_archLights.TryGetValue(arch, out var light) && light != null) light.intensity = state == ArchState.Open ? 1.6f : state == ArchState.Locked ? 0.45f : 0f;
                string el = GameData.Element(arch.Element)?.displayName ?? arch.Element.ToString();
                point.Verb = state == ArchState.Open ? "Travel to" : "Look at";
                point.DisplayName = state == ArchState.Open ? isle.displayName
                    : state == ArchState.Locked ? "the " + el + " Arch" + (block == TravelBlock.RankTooLow ? $" (needs rank {isle.minRank})" : "")
                    : "the Veiled Arch";
            }
        }

        void UseArch(TerraceArch arch)
        {
            var state = StateOf(arch, out var isle, out var block);
            string el = GameData.Element(arch.Element)?.displayName ?? arch.Element.ToString();
            switch (state)
            {
                case ArchState.Open:
                    Travel(isle.id);
                    break;
                case ArchState.Locked:
                    GameEvents.RaiseUiSound("click");
                    if (block == TravelBlock.RankTooLow)
                        GameEvents.RaiseNotice($"This arch needs rank {isle.minRank}. Keep training!", NoticeKind.Info);
                    else GameEvents.RaiseNotice(ZoneService.BlockMessage(block, isle), NoticeKind.Info);
                    VfxFactory.Burst(arch.Portal.Root.transform.position + Vector3.up * 2.5f, RiftBuilder.Glow(arch.Element), 10, 1.2f, 0.2f, 0.8f, true);
                    break;
                default:
                    GameEvents.RaiseUiSound("click");
                    GameEvents.RaiseNotice($"The {el} Isle is still hidden in clouds.", NoticeKind.Info);
                    break;
            }
        }

        void UsePortalStone()
        {
            var q = Quests.Get("q_m_terrace");
            if (q != null && q.State == QuestState.Active && Island.Hub != null)
            {
                VfxFactory.SwirlBurst(Island.Hub.Root.transform.position + Vector3.up * 3.5f, ColorUtil.Hex("#9FE7FF"));
                VfxFactory.RingPulse(Island.Hub.Root.transform.position + Vector3.up * 0.1f, ColorUtil.Hex("#9FE7FF"), 9f, 1.2f);
                GameEvents.RaiseUiSound("unlock");
            }
            ReportVisit("terrace_attune");
            Quests.Refresh();
            // The attunement's thank-you comes first; use the stone again for the isle list.
            if (!Dialogue.Active) OpenPortalPanel();
        }

        // ------------------------------------------------------------------ bank

        public void OpenBank() { if (UI != null) UI.Panels.Open(PanelId.Bank); }

        public int BankUnlockedSlots => BankLedger.UnlockedSlots(BankPages, BankSettings.pageSize);

        public static bool CanBank(string itemId)
        {
            var def = GameData.Item(itemId);
            return def != null && def.Type != ItemType.Quest;
        }

        public bool BankDeposit(int ringSlot)
        {
            var s = Ring.Get(ringSlot);
            if (s == null) return false;
            if (!CanBank(s.ItemId)) { GameEvents.RaiseNotice("Keep that one with you: it's for a quest!", NoticeKind.Warning); GameEvents.RaiseUiSound("error"); return false; }
            int moved = BankLedger.Deposit(Ring, Bank, ringSlot, BankUnlockedSlots);
            if (moved <= 0) { GameEvents.RaiseNotice("Your bank pages are full. Unlock another page!", NoticeKind.Warning); GameEvents.RaiseUiSound("error"); return false; }
            GameEvents.RaiseUiSound("coin");
            ReportVisit("bank_deposit");
            Quests.Refresh();
            return true;
        }

        public bool BankWithdraw(int bankSlot)
        {
            if (bankSlot >= BankUnlockedSlots) { GameEvents.RaiseNotice("Unlock this page to reach what's inside.", NoticeKind.Warning); GameEvents.RaiseUiSound("error"); return false; }
            int moved = BankLedger.Withdraw(Bank, Ring, bankSlot);
            if (moved <= 0) { GameEvents.RaiseNotice("Your Storage Ring is full!", NoticeKind.Warning); GameEvents.RaiseUiSound("error"); return false; }
            GameEvents.RaiseUiSound("pickup");
            ReportVisit("bank_withdraw");
            Quests.Refresh();
            return true;
        }

        /// <summary>Deposits everything except quest items, all or nothing.</summary>
        public bool BankDepositAll()
        {
            bool ok = BankLedger.DepositAll(Ring, Bank, BankUnlockedSlots, CanBank, out int moved, out string blocked);
            if (!ok)
            {
                GameEvents.RaiseNotice($"{GameData.Item(blocked)?.displayName ?? blocked} won't fit. Nothing was moved.", NoticeKind.Warning);
                GameEvents.RaiseUiSound("error");
                return false;
            }
            if (moved > 0) { GameEvents.RaiseUiSound("coin"); ReportVisit("bank_deposit"); Quests.Refresh(); }
            return true;
        }

        public int NextBankPagePrice => BankPages < BankSettings.maxPages ? BankSettings.PriceOf(BankPages + 1) : -1;

        public bool BuyBankPage()
        {
            int price = NextBankPagePrice;
            if (price < 0) return false;
            if (!SpendCoins(price)) { GameEvents.RaiseNotice($"Page {BankPages + 1} costs {price} coins.", NoticeKind.Warning); GameEvents.RaiseUiSound("error"); return false; }
            SetBankPages(BankPages + 1);
            GameEvents.RaiseBanner("Bank page " + BankPages + " unlocked!", (BankSettings.pageSize * BankPages) + " bank slots");
            GameEvents.RaiseUiSound("unlock");
            SaveNow();
            return true;
        }

        // ------------------------------------------------------------------ auction house

        public void OpenAuction() { if (UI != null) UI.Panels.Open(PanelId.Auction); }

        public int AuctionRotationIndex => Mathf.FloorToInt(PlayTime / Mathf.Max(30f, AuctionSettings.rotationSeconds));
        public float AuctionSecondsLeft => Mathf.Max(30f, AuctionSettings.rotationSeconds) - Mathf.Repeat(PlayTime, Mathf.Max(30f, AuctionSettings.rotationSeconds));

        public List<AuctionRules.Listing> AuctionListings
        {
            get
            {
                int rot = AuctionRotationIndex;
                if (rot != _auctionRotation)
                {
                    _auctionRotation = rot;
                    _auctionSold.Clear();
                    GameData.Shops.TryGetValue("auction_house", out var pool);
                    _auctionListings = AuctionRules.Rotation(pool, rot, AuctionSettings.listings, AuctionSettings.priceJitter, GameData.Item);
                }
                return _auctionListings;
            }
        }

        public bool IsListingSold(int i) => _auctionSold.Contains(i);

        public bool BuyListing(int i)
        {
            var list = AuctionListings;
            if (i < 0 || i >= list.Count || _auctionSold.Contains(i)) return false;
            var l = list[i];
            if (Coins < l.Price) { GameEvents.RaiseNotice("Not enough coins.", NoticeKind.Warning); GameEvents.RaiseUiSound("error"); return false; }
            if (!Ring.CanAdd(l.Item, l.Count)) { GameEvents.RaiseNotice("Your Storage Ring is full!", NoticeKind.Warning); GameEvents.RaiseUiSound("error"); return false; }
            SpendCoins(l.Price);
            Ring.Add(l.Item, l.Count);
            _auctionSold.Add(i);
            GameEvents.RaiseItemCollected(l.Item, l.Count);
            GameEvents.RaiseUiSound("coin");
            Quests.Refresh();
            return true;
        }

        public int AuctionOffer(string itemId)
        {
            var def = GameData.Item(itemId);
            return def == null || def.value <= 0 || def.Type == ItemType.Quest ? 0 : Mathf.Max(1, Mathf.RoundToInt(def.value * AuctionSettings.buyRate));
        }

        public bool SellToAuctioneer(int ringSlot) => SellSlot(ringSlot, AuctionSettings.buyRate);

        // ------------------------------------------------------------------ sanctuary care

        void FeedAtTrough()
        {
            if (Dragon == null) return;
            if (_troughCooldown > 0f) { GameEvents.RaiseNotice(DragonName + " is still munching!"); return; }
            string food = null;
            if (Ring.Has("dragon_treat", 1)) food = "dragon_treat";
            else for (int i = 0; i < Ring.Capacity && food == null; i++) { var s = Ring.Get(i); if (s != null && GameData.Item(s.ItemId)?.Type == ItemType.Food) food = s.ItemId; }
            if (food == null) { GameEvents.RaiseNotice("No treats! Any shop sells them.", NoticeKind.Warning); GameEvents.RaiseUiSound("error"); return; }
            Vector3 spot = Island.TroughFront;
            Vector3 toTrough = (IslandBuilder.OnGround(MotherIslandLayout.TroughPos) - spot).WithY(0).normalized;
            if (NavMesh.SamplePosition(spot + toTrough * 0.4f, out var hit, 2f, NavMesh.AllAreas)) Dragon.Agent.Warp(hit.position);
            Dragon.transform.rotation = Quaternion.LookRotation(toTrough.sqrMagnitude > 0.01f ? toTrough : Vector3.forward);
            if (!FeedDragon(food)) return;
            GrantBond(3);
            if (DragonC != null) Sim.Heal(PlayerC, DragonC, DragonC.MaxHp);
            _troughCooldown = 6f;
            VfxFactory.Burst(Dragon.transform.position + Vector3.up * 0.8f, new Color(1f, 0.6f, 0.8f), 12, 1.2f, 0.25f, 1f, true, -0.2f, 1f);
            ReportVisit("sanctuary_feed");
            Quests.Refresh();
        }

        void NapAtSpot()
        {
            if (Dragon == null || Napping) return;
            if (DragonC != null && DragonC.Exhausted) { Sim.Revive(DragonC, 0.3f); Dragon.SetExhausted(false); }
            if (NavMesh.SamplePosition(Island.NapSpot, out var hit, 2f, NavMesh.AllAreas)) Dragon.Agent.Warp(hit.position);
            _napTimer = 4.5f;
            _napTotal = 0f;
            var helper = Dragon.GetComponent<NapHelper>();
            if (helper == null) helper = Dragon.gameObject.AddComponent<NapHelper>();
            helper.Ai = Dragon;
            helper.Until = Time.time + 4.5f;
            GameEvents.RaiseNotice(DragonName + " curls up for a cozy nap... zzz", NoticeKind.Info);
            Audio?.PlayDragonVocal("sleepy", StarterElement, Dragon.Def.voicePitch, Dragon.transform.position);
        }

        void UpdateNap(float dt)
        {
            if (_napTimer <= 0f) return;
            _napTimer -= dt;
            _napTotal += dt;
            bool walkedAway = Player != null && (Player.transform.position - Island.NapSpot).WithY(0).magnitude > 6f;
            if (_napTimer > 0f && !walkedAway) return;
            _napTimer = 0f;
            var helper = Dragon != null ? Dragon.GetComponent<NapHelper>() : null;
            if (helper != null) helper.Until = 0f;
            if (Dragon == null) return;
            if (_napTotal < 2f) { GameEvents.RaiseNotice(DragonName + " woke too soon. Stay close!"); return; }
            Dragon.PlayHappy();
            if (DragonC != null) Sim.Heal(PlayerC, DragonC, DragonC.MaxHp);
            GrantBond(2);
            VfxFactory.Heal(Dragon.transform.position);
            GameEvents.RaiseNotice(DragonName + " wakes up refreshed and happy!", NoticeKind.Reward);
            ReportVisit("sanctuary_nap");
            Quests.Refresh();
        }

        // ------------------------------------------------------------------ rifts: fissures on Mother Island

        public static bool IsRiftZone(string zoneId) => zoneId != null && zoneId.StartsWith("rift_");

        /// <summary>A random open spot for a fissure: meadows first, then anywhere clear of buildings, roads and creatures.</summary>
        (bool ok, float x, float z) PickRiftSpot(System.Random rng)
        {
            var meadows = new List<Vector2>(MotherIslandLayout.Meadows);
            for (int i = meadows.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var t = meadows[i]; meadows[i] = meadows[j]; meadows[j] = t; }
            foreach (var mp in meadows)
            {
                Vector2 p = mp + new Vector2((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f);
                if (ValidRiftSpot(p, true)) return (true, p.x, p.y);
            }
            for (int tries = 0; tries < 80; tries++)
            {
                float th = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = IslandBuilder.OutlineRadius(th) * Mathf.Lerp(0.3f, 0.88f, (float)rng.NextDouble());
                Vector2 p = new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * r;
                if (ValidRiftSpot(p, false)) return (true, p.x, p.y);
            }
            return (false, 0f, 0f);
        }

        public bool ValidRiftSpot(Vector2 p, bool meadow) => RiftSpotProblem(p, meadow) == null;

        /// <summary>Why a fissure can't open here (null = fine). Also used by the autotest to explain a miss.</summary>
        public string RiftSpotProblem(Vector2 p, bool meadow)
        {
            Vector3 w = IslandBuilder.OnGround(new Vector3(p.x, 0, p.y));
            if (!IslandBuilder.InsideMother(w, 6f)) return "near the shore";
            if (p.magnitude < 13f) return "plaza";
            if ((p - MotherIslandLayout.V2(MotherIslandLayout.GladeCenter)).magnitude < 17f) return "glade";
            if ((p - MotherIslandLayout.V2(MotherIslandLayout.TerraceCenter)).magnitude < 18f) return "terrace";
            if ((p - MotherIslandLayout.V2(MotherIslandLayout.SanctuaryCenter)).magnitude < 11f) return "sanctuary";
            if (!meadow && IslandBuilder.IsReserved(p, 3f)) return "reserved";
            foreach (var road in MotherIslandLayout.Roads)
                if (MotherIslandLayout.DistanceToPath(p, road.Points) < road.Width * 0.5f + 3f) return "road " + road.Id;
            // The crack is about 5 m long with rocks around it: keep 4 m clear of trees, buildings and walls.
            var hits = Physics.OverlapSphere(w + Vector3.up * 1.2f, 4f, (1 << IslandBuilder.ObstacleLayer) | (1 << IslandBuilder.BoundaryLayer), QueryTriggerInteraction.Ignore);
            if (hits.Length > 0) return "blocked by " + hits[0].name;
            if (!NavMesh.SamplePosition(w, out _, 1.2f, NavMesh.AllAreas)) return "no NavMesh";
            foreach (var kv in Npcs) if (kv.Value != null && (kv.Value.transform.position - w).WithY(0).magnitude < 7f) return "NPC " + kv.Key;
            if (Player != null && (Player.transform.position - w).WithY(0).magnitude < 4f) return "player";
            return null;
        }

        string NearestPlaceName(Vector3 w)
        {
            string best = "island"; float bd = float.MaxValue;
            foreach (var mk in MotherIslandLayout.MapMarkers)
            {
                float d = (mk.pos - w).WithY(0).magnitude;
                if (d < bd) { bd = d; best = mk.label; }
            }
            return best;
        }

        void OnRiftOpened(RiftInstance r)
        {
            ClearRiftView();
            Vector3 pos = IslandBuilder.OnGround(new Vector3(r.X, 0, r.Z));
            RiftView = RiftBuilder.Fissure(Island.Root.transform, pos, r.Element, r.Seed);
            string el = GameData.Element(r.Element)?.displayName ?? r.Element.ToString();
            _riftPoint = new GameObject("Point_rift");
            _riftPoint.transform.SetParent(_actorsRoot, false);
            _riftPoint.transform.position = pos;
            var point = Interactable.Add(_riftPoint, "rift", "Enter", "the " + el + " Rift", 3.8f, () => EnterRift(), () => Rifts.Current != null && !Rifts.Current.Entered, 3);
            point.Icon = "rift";
            Locations["rift"] = (MotherIslandLayout.ZoneId, pos);
            // Toasts fit about 46 characters: name the element when it fits.
            string place = NearestPlaceName(pos);
            string line = $"A {el} rift opened near the {place}!";
            GameEvents.RaiseNotice(line.Length <= 46 ? line : $"A rift opened near the {place}!", NoticeKind.Quest);
        }

        void OnRiftClosed(RiftInstance r)
        {
            Locations.Remove("rift");
            if (_riftPoint != null) Destroy(_riftPoint);
            _riftPoint = null;
            if (RiftView != null)
            {
                RiftView.Seal();
                if (!r.Entered && OnMother && Running) GameEvents.RaiseNotice("The rift closed. Another will open soon!", NoticeKind.Info);
            }
            RiftView = null;
        }

        void ClearRiftView()
        {
            if (RiftView != null) Destroy(RiftView.gameObject);
            RiftView = null;
            if (_riftPoint != null) Destroy(_riftPoint);
            _riftPoint = null;
            Locations.Remove("rift");
        }

        /// <summary>Steps into the open fissure: builds its pocket arena (a runtime isle) and travels there.</summary>
        public bool EnterRift()
        {
            var r = Rifts?.Current;
            if (r == null || r.Entered || Travelling || !Running) return false;
            var run = Rifts.Enter();
            var ch = RiftSettings.Challenge(r.Challenge);
            var def = RiftBuilder.ArenaDef(r, RiftSettings, ch.title, Rifts.Goal(run));
            GameData.Isles[def.id] = def;
            Vector3 fissure = IslandBuilder.OnGround(new Vector3(r.X, 0, r.Z));
            Vector3 away = (Player.transform.position - fissure).WithY(0);
            if (away.sqrMagnitude < 0.01f) away = Vector3.back;
            Vector3 back = fissure + away.normalized * 3.2f;
            if (NavMesh.SamplePosition(back, out var hit, 2.5f, NavMesh.AllAreas)) back = hit.position;
            _returnPoint = back;
            _returnYaw = Quaternion.LookRotation(-away.normalized).eulerAngles.y;
            Arena = new RiftArena { Rift = r, Run = run, Def = def, Rng = new System.Random(r.Seed) };
            var arena = Arena;
            run.Ended += _ => ResolveArena(arena, arena.Abandoning);
            if (Travel(def.id)) return true;
            // Not allowed right now: undo.
            GameData.Isles.Remove(def.id);
            Arena = null;
            _returnPoint = null;
            r.Entered = false;
            return false;
        }

        // ------------------------------------------------------------------ rifts: the pocket arena

        void UpdateArena(float dt)
        {
            var a = Arena;
            if (Travelling) return;
            if (CurrentIsle == null || CurrentIsle.Def.id != a.ZoneId) return;
            if (!a.Ready) SetupArena(a);
            bool paused = UI != null && UI.Panels.IsAnyOpen || Dialogue.Active || Fainting;
            if (paused) return;
            var run = a.Run;
            if (!run.Started && !a.Resolved)
            {
                a.Countdown -= dt;
                if (a.Countdown <= 0f) StartArenaRun(a);
                return;
            }
            if (run.Finished) return;
            run.Tick(dt);
            switch (run.Challenge)
            {
                case RiftChallenge.CreatureGauntlet: UpdateGauntlet(a, dt); break;
                case RiftChallenge.Survive: UpdateSurvive(a, dt); break;
            }
        }

        void SetupArena(RiftArena a)
        {
            a.Ready = true;
            var shape = CurrentIsle.Shape;
            a.Center = shape.OnGroundLocal(RiftBuilder.ArenaCenter.x, RiftBuilder.ArenaCenter.y);
            // An isle's 11 m safe circle at the arrival would cover half the arena (rift creatures won't fight inside
            // it and run home to heal): keep only a small rest spot at the exit portal.
            shape.SafeCircles.Clear();
            if (CurrentIsle.ReturnPortal != null) shape.AddSafeCircle(CurrentIsle.ReturnPortal.Front, 3f);
            Fog.Reveal(a.ZoneId, a.Center.x, a.Center.z, 60f);
            a.Countdown = 3.2f;
            if (a.Run.Challenge == RiftChallenge.ResourceRush)
            {
                Color glow = RiftBuilder.Glow(a.Rift.Element);
                int want = a.Run.Target + 3;
                var placed = new List<Vector3>();
                for (int tries = 0; tries < 400 && placed.Count < want; tries++)
                {
                    float ang = (float)a.Rng.NextDouble() * Mathf.PI * 2f;
                    float rad = Mathf.Lerp(3.5f, 14.5f, Mathf.Sqrt((float)a.Rng.NextDouble()));
                    Vector3 p = a.Center + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * rad;
                    p = shape.OnGround(p);
                    if (!shape.Inside(p, 2.5f) || !NavMesh.SamplePosition(p, out var hit, 1.2f, NavMesh.AllAreas)) continue;
                    bool free = (p - CurrentIsle.Arrival).WithY(0).magnitude > 4f;
                    foreach (var q in placed) if ((q - p).WithY(0).magnitude < 3f) free = false;
                    if (!free) continue;
                    placed.Add(hit.position);
                }
                foreach (var p in placed)
                {
                    var mote = RiftBuilder.Mote(CurrentIsle.Root.transform, p, glow);
                    mote.Collected = OnMoteCollected;
                    a.Motes.Add(mote);
                }
            }
        }

        void StartArenaRun(RiftArena a)
        {
            a.Run.Begin();
            GameEvents.RaiseUiSound("unlock");
            foreach (var mote in a.Motes) if (mote != null) mote.Collector = Player.transform;
            if (a.Run.Challenge == RiftChallenge.CreatureGauntlet) UpdateGauntlet(a, 0f);
            a.HazardTimer = 0.8f;
        }

        void OnMoteCollected(RiftMote m)
        {
            var a = Arena;
            if (a == null) return;
            a.Motes.Remove(m);
            if (a.Run.Score()) Audio?.PlaySfx("spark", m.transform.position, 0.7f, 1.2f + a.Run.Progress * 0.03f);
        }

        static readonly Dictionary<string, EnemyDef> _riftRanked = new Dictionary<string, EnemyDef>();

        /// <summary>A copy of a creature at the rift's rank (stats scale with it), so gauntlets are always a fair fight.</summary>
        public static EnemyDef AtRiftRank(EnemyDef def, Rank rank)
        {
            if (def.Rank == rank) return def;
            string key = def.id + "@" + rank;
            if (_riftRanked.TryGetValue(key, out var copy)) return copy;
            copy = JsonUtility.FromJson<EnemyDef>(JsonUtility.ToJson(def));
            copy.rank = GameData.RankLabel(rank);
            _riftRanked[key] = copy;
            return copy;
        }

        /// <summary>Creatures for a gauntlet: the rift's element at or below your rank, else any gentle creature.
        /// They are spawned at the rift's rank (= your rank when it opened), see <see cref="AtRiftRank"/>.</summary>
        public static List<EnemyDef> RiftCreatures(ElementId e, Rank rank)
        {
            var list = new List<EnemyDef>();
            foreach (var d in GameData.Enemies.Values) if (!d.isBoss && d.Element == e && d.Rank <= rank) list.Add(d);
            if (list.Count == 0) foreach (var d in GameData.Enemies.Values) if (!d.isBoss && d.Rank <= rank) list.Add(d);
            if (list.Count == 0 && GameData.Enemies.TryGetValue("shroomling", out var s)) list.Add(s);
            list.Sort((x, y) => string.CompareOrdinal(x.id, y.id));
            return list;
        }

        void UpdateGauntlet(RiftArena a, float dt)
        {
            int calmed = 0, active = 0;
            for (int i = a.Creatures.Count - 1; i >= 0; i--)
            {
                var c = a.Creatures[i];
                if (c == null || c.Combatant == null || !c.Combatant.Alive || c.Current == EnemyController.State.Calmed) calmed++;
                else active++;
            }
            if (calmed > a.CalmedCounted) { a.Run.Score(calmed - a.CalmedCounted); a.CalmedCounted = calmed; }
            if (a.Run.Finished) return;
            int remaining = a.Run.Target - a.Run.Progress;
            int wantActive = Mathf.Min(remaining, 2 + (int)a.Rift.Rank / 3);
            var pool = RiftCreatures(a.Rift.Element, a.Rift.Rank);
            while (active < wantActive && pool.Count > 0)
            {
                var def = pool[a.Rng.Next(pool.Count)];
                Vector3 p = Vector3.zero; bool ok = false;
                for (int tries = 0; tries < 20 && !ok; tries++)
                {
                    float ang = (float)a.Rng.NextDouble() * Mathf.PI * 2f;
                    Vector3 cand = CurrentIsle.Shape.OnGround(a.Center + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * Mathf.Lerp(4f, 12f, (float)a.Rng.NextDouble()));
                    if ((cand - Player.transform.position).WithY(0).magnitude < 5f) continue;
                    ok = NavMesh.SamplePosition(cand, out var hit, 2f, NavMesh.AllAreas);
                    p = hit.position;
                }
                if (!ok) break;
                var e = SpawnEnemy(AtRiftRank(def, a.Rift.Rank), p, a.ZoneId, "rift");
                e.IsSummon = true;
                e.LeashCenter = a.Center;
                e.LeashRadius = 17f;
                e.Rig.Aura = RiftBuilder.Glow(a.Rift.Element).WithAlpha(0.3f);
                VfxFactory.SwirlBurst(p + Vector3.up * 0.6f, RiftBuilder.Glow(a.Rift.Element));
                a.Creatures.Add(e);
                a.Spawned++;
                active++;
            }
        }

        void UpdateSurvive(RiftArena a, float dt)
        {
            a.HazardTimer -= dt;
            if (a.HazardTimer > 0f) return;
            a.HazardTimer = RiftService.HazardInterval(RiftSettings, a.Rift.Rank);
            Color glow = RiftBuilder.Glow(a.Rift.Element);
            var shape = CurrentIsle.Shape;
            Vector3 pp = Player.transform.position;
            // One under your feet (keep moving!), one or two around you.
            int extra = 1 + (int)a.Rift.Rank / 3;
            for (int i = 0; i <= extra; i++)
            {
                Vector2 off = i == 0 ? new Vector2((float)a.Rng.NextDouble() - 0.5f, (float)a.Rng.NextDouble() - 0.5f) * 1.4f
                    : new Vector2(Mathf.Cos((float)a.Rng.NextDouble() * 6.283f), Mathf.Sin((float)a.Rng.NextDouble() * 6.283f)) * Mathf.Lerp(2.5f, 6.5f, (float)a.Rng.NextDouble());
                Vector3 p = shape.OnGround(pp + new Vector3(off.x, 0, off.y));
                if (!shape.Inside(p, 1f)) continue;
                var h = RiftBuilder.Hazard(CurrentIsle.Root.transform, p, RiftSettings.hazardRadius, RiftSettings.hazardWarn, glow);
                h.Popped = OnHazardPopped;
                a.Hazards.Add(h);
            }
        }

        void OnHazardPopped(RiftHazard h)
        {
            var a = Arena;
            if (a == null || Player == null) return;
            a.Hazards.Remove(h);
            if (a.Run.Finished) return;
            float d = (Player.transform.position - h.transform.position).WithY(0).magnitude;
            if (d > h.Radius + 0.25f || Player.IsDodging) return;
            if (!a.Run.Hit()) return;
            Vector3 push = (Player.transform.position - h.transform.position).WithY(0);
            Player.Knockback((push.sqrMagnitude > 0.01f ? push.normalized : Player.transform.forward) * 2.2f);
            Cam.Shake(0.35f);
            VfxFactory.Poof(Player.transform.position + Vector3.up * 0.5f, 0.8f);
            GameEvents.RaiseUiSound("error");
            if (!a.Run.Finished) GameEvents.RaiseNotice($"Bonk! Shields left: {a.Run.Shields}", NoticeKind.Warning);
        }

        /// <summary>Pays out a finished (or abandoned) run, records it and clears the arena's leftovers.</summary>
        void ResolveArena(RiftArena a, bool abandoned)
        {
            if (a == null || a.Resolved) return;
            a.Resolved = true;
            var run = a.Run;
            foreach (var m in a.Motes) if (m != null) Destroy(m.gameObject);
            a.Motes.Clear();
            foreach (var h in a.Hazards) if (h != null) Destroy(h.gameObject);
            a.Hazards.Clear();
            foreach (var c in a.Creatures)
            {
                if (c == null || c.Combatant == null || !c.Combatant.Alive || c.Current == EnemyController.State.Calmed) continue;
                VfxFactory.Poof(c.transform.position + Vector3.up * 0.4f, 0.9f);
                // Cancel casts still aimed at it (a spell resolving on a removed creature would reach a destroyed object).
                foreach (var other in Sim.Combatants) if (other.Casting != null && other.Casting.Target == c.Combatant) other.Casting = null;
                Sim.Unregister(c.Combatant);
                Enemies.Remove(c);
                Destroy(c.gameObject);
            }
            a.Creatures.Clear();
            if (!Running) return;
            string el = GameData.Element(a.Rift.Element)?.displayName ?? a.Rift.Element.ToString();
            var reward = run.Started ? Rifts.Resolve(e => RiftService.MaterialsFor(e, GameData.Items.Values)) : null;
            a.Reward = reward;
            if (reward != null)
            {
                if (reward.Coins > 0) GrantCoins(reward.Coins);
                if (reward.Research > 0) GrantResearchPoints(reward.Research);
                foreach (var it in reward.Items) GrantItem(it.item, it.count);
            }
            AddRiftHistory(RiftService.HistoryEntry(run));
            if (run.Success)
            {
                RecordRift();
                Quests.Report(ObjectiveType.CompleteRift, "any");
                Quests.Report(ObjectiveType.CompleteRift, a.Rift.Element.ToString());
                Quests.Refresh();
                a.ResultTitle = "Rift cleared!";
                a.ResultText = "Step into the portal to go home.";
                GameEvents.RaiseBanner(el + " Rift cleared!", RewardLine(reward));
                GameEvents.RaiseUiSound("quest_done");
                if (Player != null) VfxFactory.LevelUp(Player.transform.position);
                Dragon?.PlayHappy();
            }
            else
            {
                a.ResultTitle = abandoned ? "You left the rift" : "The rift fizzled out";
                a.ResultText = "Try again when the next one opens!";
                if (!abandoned) GameEvents.RaiseBanner("The rift fizzled out", reward != null && reward.Coins > 0 ? $"You still found {reward.Coins} coins. Try again next time!" : "Try again next time!");
            }
            if (CurrentIsle != null && CurrentIsle.ReturnPortal != null)
                VfxFactory.SwirlBurst(CurrentIsle.ReturnPortal.Root.transform.position + Vector3.up * 2.5f, RiftBuilder.Glow(a.Rift.Element));
            SaveNow();
        }

        static string RewardLine(RiftReward r)
        {
            if (r == null) return "";
            var parts = new List<string>();
            if (r.Coins > 0) parts.Add(r.Coins + " coins");
            if (r.Research > 0) parts.Add(r.Research + " research");
            foreach (var it in r.Items) parts.Add(it.count + " " + (GameData.Item(it.item)?.displayName ?? it.item));
            return string.Join(" • ", parts);
        }

        void AddRiftHistory(string entry)
        {
            if (ResearchState == null) return;
            if (ResearchState.riftHistory == null) ResearchState.riftHistory = new List<string>();
            ResearchState.riftHistory.Insert(0, entry);
            int cap = Mathf.Max(1, RiftSettings.historyCap);
            while (ResearchState.riftHistory.Count > cap) ResearchState.riftHistory.RemoveAt(ResearchState.riftHistory.Count - 1);
        }

        /// <summary>Called when a rift pocket is torn down (leaving, loading, quitting to the title).</summary>
        void OnRiftZoneLeft(string zoneId)
        {
            GameData.Isles.Remove(zoneId);
            var a = Arena;
            if (a != null && a.ZoneId == zoneId)
            {
                Arena = null;
                if (!a.Resolved)
                {
                    a.Abandoning = true;
                    if (!a.Run.Finished) a.Run.Abandon();
                    ResolveArena(a, true);
                }
            }
            if (Rifts != null && Rifts.Current != null && Rifts.Current.ZoneId == zoneId) Rifts.Close();
        }

        /// <summary>Rift pockets never reach the save: you are saved back at the fissure on Mother Island.</summary>
        void SanitizeRiftSave(SaveData d)
        {
            if (d.discoveredIslands != null) d.discoveredIslands.RemoveAll(IsRiftZone);
            if (d.unlockedPortals != null) d.unlockedPortals.RemoveAll(IsRiftZone);
            if (d.fog != null) d.fog.RemoveAll(f => f != null && IsRiftZone(f.zone));
            if (!IsRiftZone(d.zone)) return;
            d.zone = MotherIslandLayout.ZoneId;
            Vector3 p = _returnPoint ?? IslandBuilder.OnGround(MotherIslandLayout.Spawn);
            d.px = p.x; d.py = p.y; d.pz = p.z; d.hasPosition = true;
        }
    }

    /// <summary>Drives the Mother Island districts and rifts every frame (after the session's own update).</summary>
    [DefaultExecutionOrder(110)]
    public class MotherIslandDirector : MonoBehaviour
    {
        public GameSession Session;
        void Update() { if (Session != null) Session.TickMother(Time.deltaTime); }
    }

    /// <summary>Keeps the dragon curled up on the nap spot (runs after the companion AI, before the rig animates).</summary>
    [DefaultExecutionOrder(60)]
    public class NapHelper : MonoBehaviour
    {
        public DragonCompanionAI Ai;
        public float Until;

        void Update()
        {
            if (Ai == null || Time.time > Until) return;
            Ai.Rig.Sleeping = true;
            if (Ai.Agent != null && Ai.Agent.isOnNavMesh) Ai.Agent.ResetPath();
            if (Ai.SleepFx != null && !Ai.SleepFx.isPlaying) Ai.SleepFx.Play();
        }
    }
}
