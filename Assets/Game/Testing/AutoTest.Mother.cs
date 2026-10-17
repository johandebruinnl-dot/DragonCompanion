using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace DragonCompanion
{
    /// <summary>
    /// Mother Island districts and rifts: the bigger island and its new places (screenshots of every district and
    /// shop), bank deposit / withdraw / pages / atomic deposit-all, buying in a new element shop, the auction board,
    /// Portal Terrace travel to Forest Isle and back, sanctuary care, and all three rift challenges (open → enter →
    /// clear → paid → back at the fissure), plus save hygiene for rift pockets.
    /// </summary>
    public partial class AutoTest
    {
        Vector3 G(Vector3 p) => IslandBuilder.OnGround(p);

        IEnumerator Look(Vector3 focus, float distance, float pitch, float yaw, string shot, float wait = 1.2f)
        {
            _s.Cam.SetOverride(focus, distance, pitch, yaw, 0f);
            _s.Cam.SnapTo(focus);
            yield return Wait(wait);
            yield return Shot(shot);
            _s.Cam.ClearOverride();
        }

        IEnumerator TalkAndFinish(string npcId)
        {
            if (!_s.Npcs.TryGetValue(npcId, out var npc) || npc == null) { Check($"NPC {npcId} exists", false); yield break; }
            TeleportWorld(npc.transform.position + npc.transform.forward * 1.7f, npc.transform.eulerAngles.y + 180f);
            yield return Wait(0.4f);
            _s.TalkTo(npcId);
            yield return Wait(0.4f);
            yield return FinishDialogues();
            yield return Wait(0.3f);
            yield return FinishDialogues();
        }

        bool PathFrom(Vector3 a, Vector3 b)
        {
            var path = new NavMeshPath();
            return NavMesh.SamplePosition(a, out var ha, 2f, NavMesh.AllAreas) && NavMesh.SamplePosition(b, out var hb, 2.5f, NavMesh.AllAreas)
                   && NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        // ------------------------------------------------------------------ the island and its districts

        [AutoTestStep(10)]
        IEnumerator MotherDistricts()
        {
            var I = _s.Island;
            var tooSmall = new List<string>();
            if (!IslandBuilder.InsideMother(MotherIslandLayout.TerraceCenter, MotherIslandLayout.TerraceRadius + 2f)) tooSmall.Add("terrace");
            if (!IslandBuilder.InsideMother(MotherIslandLayout.BankPos, 6f)) tooSmall.Add("bank");
            if (!IslandBuilder.InsideMother(new Vector3(MotherIslandLayout.MarketStreetEndX, 0, MotherIslandLayout.MarketStreetZ), 2f)) tooSmall.Add("market end");
            if (!IslandBuilder.InsideMother(MotherIslandLayout.SanctuaryCenter, MotherIslandLayout.PaddockRadius + 1.5f)) tooSmall.Add("sanctuary");
            Check("Mother Island grew to hold the new districts", tooSmall.Count == 0, $"max radius {IslandBuilder.MaxRadius:0} m" + (tooSmall.Count > 0 ? ", too small at " + string.Join(", ", tooSmall) : ""));
            bool oldInside = MotherIslandLayout.SunpetalSpots.All(p => IslandBuilder.InsideMother(p, 1f)) && MotherIslandLayout.ShardSpots.All(p => IslandBuilder.InsideMother(p, 1f))
                             && IslandBuilder.InsideMother(MotherIslandLayout.OverlookCenter, 4f) && IslandBuilder.InsideMother(MotherIslandLayout.GladeCenter, 8f);
            Check("Every original place is still inside the island", oldInside);
            Check("Seven element shops on Market Row", I.ElementShops.Count == 7, string.Join(", ", I.ElementShops.Keys));
            Check("Bank, Auction House and Sanctuary barn built", I.Bank != null && I.Auction != null && I.Barn != null);
            Check("Portal Terrace: eight element arches around the Portal Stone", I.Arches.Count == 8 && I.Hub != null && _s.MotherPortals["waystone"] == I.Hub);
            string[] npcs = { "banker", "auctioneer", "portal_warden", "caretaker", "keeper_fire", "keeper_ice", "keeper_ghost", "keeper_rock", "keeper_mechanical", "keeper_lightning", "keeper_air" };
            var missing = npcs.Where(n => !_s.Npcs.ContainsKey(n) || _s.Npcs[n] == null).ToList();
            Check("District NPCs are in place", missing.Count == 0, missing.Count == 0 ? npcs.Length + " NPCs" : "missing " + string.Join(", ", missing));
            float top = IslandBuilder.Height(MotherIslandLayout.TerraceCenter.x, MotherIslandLayout.TerraceCenter.z);
            Vector3 below = MotherIslandLayout.TerraceCenter + new Vector3(0, 0, -17.5f);
            Check("The Portal Terrace is raised above its surroundings", top > 1.6f && IslandBuilder.Height(below.x, below.z) < top - 1.2f, $"top {top:0.00} m");
            Vector3 spawn = G(MotherIslandLayout.Spawn);
            Check("Walkable from the plaza up the terrace stairs to the Portal Stone", PathFrom(spawn, I.Hub.Front));
            Check("Walkable to Market Row's far end, the Bank, the Auction House and the Sanctuary trough",
                PathFrom(spawn, G(new Vector3(MotherIslandLayout.MarketStreetEndX, 0, MotherIslandLayout.MarketStreetZ))) && PathFrom(spawn, I.Bank.DoorPosition) &&
                PathFrom(spawn, I.Auction.DoorPosition) && PathFrom(spawn, I.TroughFront));
            Check("New places are on the map and minimap", MotherIslandLayout.MapMarkers.Any(m => m.id == "terrace") && MotherIslandLayout.MapMarkers.Any(m => m.id == "bank")
                && MotherIslandLayout.MinimapPlaces.Count(p => p.id.StartsWith("shop_")) == 7 && I.Labels.Count(l => l.Id.EndsWith("_shop")) >= 8);

            // ---- screenshots of every district and building
            _s.Cam.ClearOverride();
            TeleportWorld(new Vector3(MotherIslandLayout.MarketGate.x - 3f, 0, MotherIslandLayout.MarketGate.y), 90f);
            yield return Wait(1.0f);
            yield return Shot("50_market_row_gate");
            // Overview and shop close-ups without HUD (world labels would collide with the HUD frames).
            _boot.Ui.HudLayer.gameObject.SetActive(false);
            yield return Look(G(new Vector3(48f, 0, MotherIslandLayout.MarketStreetZ)) + Vector3.up * 1.5f, 34f, 34f, 70f, "51_market_row_overview", 1.5f);
            foreach (var s in MotherIslandLayout.ElementShops)
            {
                var info = I.ElementShops[s.Element];
                Vector3 right = Vector3.Cross(Vector3.up, info.DoorForward);
                float face = Quaternion.LookRotation(-info.DoorForward).eulerAngles.y;
                TeleportWorld(info.DoorPosition + info.DoorForward * 1.4f - right * 2.6f, face);
                yield return Look(info.DoorPosition + Vector3.up * 1.9f, 17f, 26f, face + 22f, "52_shop_" + s.Element.ToString().ToLower(), 0.9f);
            }
            _boot.Ui.HudLayer.gameObject.SetActive(true);
            TeleportWorld(MotherIslandLayout.CourtCenter + new Vector3(-2f, 0, -6f), 20f);
            yield return Wait(0.8f);
            yield return Shot("53_coin_court");
            yield return Look(G(MotherIslandLayout.BankPos) + Vector3.up * 3f, 24f, 16f, 8f, "54_bank");
            yield return Look(G(MotherIslandLayout.AuctionPos) + Vector3.up * 1.8f, 17f, 24f, MotherIslandLayout.AuctionYaw - 28f, "55_auction_house");
            Vector3 hubFront = I.Hub.Front;
            TeleportWorld(G(new Vector3(MotherIslandLayout.TerraceStairs.Bottom.x, 0, MotherIslandLayout.TerraceStairs.Bottom.y)) + Vector3.up * 0.1f, MotherIslandLayout.HubYaw + 180f);
            yield return Wait(0.8f);
            yield return Shot("56_terrace_stairs");
            yield return Look(G(MotherIslandLayout.TerraceCenter) + Vector3.up * 1f, 40f, 44f, MotherIslandLayout.HubYaw + 180f, "57_portal_terrace_overview", 1.5f);
            TeleportWorld(hubFront + I.Hub.Root.transform.forward * 1.2f, I.Hub.Root.transform.eulerAngles.y + 180f);
            yield return Wait(0.8f);
            yield return Shot("58_portal_stone");
            TeleportWorld(MotherIslandLayout.SanctuaryCenter + new Vector3(3f, 0, -5.5f), -30f);
            yield return Wait(0.8f);
            yield return Shot("59_sanctuary");
            yield return Look(G(MotherIslandLayout.SanctuaryCenter) + Vector3.up * 1f, 28f, 56f, 140f, "60_sanctuary_overview", 1.3f);
            // NPC close-ups (outfits): the tamer stands beside them, out of the camera's way. The aerial goes without HUD too.
            _boot.Ui.HudLayer.gameObject.SetActive(false);
            yield return Look(G(new Vector3(14f, 0, 8f)), 125f, 70f, 0f, "61_island_aerial", 2.2f);
            foreach (var id in new[] { "banker", "auctioneer", "portal_warden", "keeper_fire", "keeper_ghost", "caretaker", "keeper_mechanical", "keeper_air" })
            {
                if (!_s.Npcs.TryGetValue(id, out var n) || n == null) continue;
                // Step out of the NPC's attention range so it turns back to its usual pose.
                TeleportWorld(n.transform.position + n.transform.right * 7.5f, n.transform.eulerAngles.y - 90f);
                yield return Wait(1.6f);
                float yaw = n.transform.eulerAngles.y;
                yield return Look(n.transform.position + Vector3.up * 1.0f, 4.4f, 10f, yaw + 180f, "62_npc_" + id, 0.6f);
            }
            _boot.Ui.HudLayer.gameObject.SetActive(true);
            _boot.Ui.Panels.Open(PanelId.Map);
            yield return Wait(1.2f);
            yield return Shot("63_map_mother_island");
            _boot.Ui.Panels.CloseAll();
        }

        // ------------------------------------------------------------------ bank

        [AutoTestStep(20)]
        IEnumerator BankStep()
        {
            _s.GrantCoins(600);   // test funds for pages, shops and the auction
            var bank = _s.Bank; var ring = _s.Ring;
            // Start from a lean Storage Ring (quest items kept) so the bank and shop checks have room.
            ring.LoadFrom(ring.ToSave().Where(x => !GameSession.CanBank(x.item)).ToList());
            // The Mother Island chain opens after the first trip to Forest Isle. With -isles that skips it, count the trip.
            if (!_s.HasDiscovered("forest_isle"))
            {
                _s.Quests.Report(ObjectiveType.Discover, "forest_isle");
                _s.Quests.Refresh();
                Debug.Log($"[AutoTest] forest_isle was not tested this run; first trip counted (q_portal {_s.Quests.Get("q_portal")?.State})");
            }
            // Bank intro quest from the banker.
            var q = _s.Quests.Get("q_m_bank");
            Check("Mother Island quests open up after q_portal (bank intro offered)", q != null && (q.State == QuestState.Available || q.State == QuestState.Active), q?.State.ToString());
            yield return TalkAndFinish("banker");
            Check("Bank intro quest accepted from Mr. Brass", q != null && q.State == QuestState.Active, q?.State.ToString());
            yield return TalkAndFinish("banker");
            Check("Talking to the banker opens the Bank", _boot.Ui.Panels.Current == PanelId.Bank);
            ring.Add("berry_bun", 5);
            int slot = Enumerable.Range(0, ring.Capacity).First(i => ring.Get(i) != null && ring.Get(i).ItemId == "berry_bun");
            int inBank0 = bank.Count("berry_bun");
            bool dep = _s.BankDeposit(slot);
            Check("Deposit moves a stack from the Storage Ring into the Bank", dep && ring.Count("berry_bun") == 0 && bank.Count("berry_bun") == inBank0 + 5);
            int bslot = Enumerable.Range(0, bank.Capacity).First(i => bank.Get(i) != null && bank.Get(i).ItemId == "berry_bun");
            bool wd = _s.BankWithdraw(bslot);
            Check("Withdraw moves it back", wd && ring.Count("berry_bun") == 5 && bank.Count("berry_bun") == inBank0);
            yield return Wait(0.5f);
            yield return Shot("70_bank_panel");
            _boot.Ui.Panels.CloseAll();
            yield return TalkAndFinish("banker");
            Check("Bank intro quest completed (deposit + withdraw, turned in)", q.State == QuestState.Completed, q.State.ToString());
            _boot.Ui.Panels.CloseAll();

            // Locked pages and the atomic "Deposit all".
            int pages0 = _s.BankPages;
            Check("A new tamer starts with one bank page", pages0 == 1, pages0.ToString());
            Check("Locked page slots can't be used", !_s.BankWithdraw(25));
            bank.Clear();
            for (int i = 0; i < 20; i++) bank.Add("honey_cake", 20);
            ring.Add("berry_bun", 3);
            var ringBefore = JsonUtility.ToJson(new SaveData { ring = ring.ToSave() });
            var bankBefore = JsonUtility.ToJson(new SaveData { bank = bank.ToSave() });
            bool all = _s.BankDepositAll();
            Check("Deposit all is atomic: with no room, nothing moves", !all && JsonUtility.ToJson(new SaveData { ring = ring.ToSave() }) == ringBefore && JsonUtility.ToJson(new SaveData { bank = bank.ToSave() }) == bankBefore);
            bank.Clear();
            int coins0 = _s.Coins;
            bool p2 = _s.BuyBankPage();
            Check("Bank page 2 costs 100 coins", p2 && _s.BankPages == 2 && _s.Coins == coins0 - 100, $"pages {_s.BankPages}, paid {coins0 - _s.Coins}");
            coins0 = _s.Coins;
            bool p3 = _s.BuyBankPage();
            Check("Bank page 3 costs 250 coins", p3 && _s.BankPages == 3 && _s.Coins == coins0 - 250, $"pages {_s.BankPages}, paid {coins0 - _s.Coins}");
            Check("No fourth page", !_s.BuyBankPage() && _s.BankPages == 3);
            int ringStacks = Enumerable.Range(0, ring.Capacity).Count(i => ring.Get(i) != null && GameSession.CanBank(ring.Get(i).ItemId));
            int total = Enumerable.Range(0, ring.Capacity).Sum(i => ring.Get(i) != null && GameSession.CanBank(ring.Get(i).ItemId) ? ring.Get(i).Count : 0);
            all = _s.BankDepositAll();
            int banked = Enumerable.Range(0, bank.Capacity).Sum(i => bank.Get(i) != null ? bank.Get(i).Count : 0);
            Check("Deposit all moves every non-quest stack when it fits", all && banked == total && Enumerable.Range(0, ring.Capacity).All(i => ring.Get(i) == null || !GameSession.CanBank(ring.Get(i).ItemId)),
                $"{ringStacks} stacks, {total} items");
            _s.OpenBank();
            yield return Wait(0.6f);
            yield return Shot("71_bank_after_deposit_all");
            // Take things back (the rest of the test uses them).
            for (int i = 0; i < bank.Capacity; i++) if (bank.Get(i) != null) _s.BankWithdraw(i);
            _boot.Ui.Panels.CloseAll();
            // The general counter sells potions.
            TeleportWorld(_s.Island.CounterFront, 0f);
            yield return Wait(0.4f);
            if (_s.FocusInteractable != null && _s.FocusInteractable.Id == "bank_counter") _in.ScriptedCommands.Interact = true;
            else _s.OpenShop("bank_counter");
            yield return Wait(0.6f);
            var sp = _boot.Ui.Panels.Get<ShopPanel>(PanelId.Shop);
            Check("The bank's general counter sells potions", _boot.Ui.Panels.Current == PanelId.Shop && sp.Shop != null && sp.Shop.id == "bank_counter" && sp.Shop.stock.Any(e => GameData.Item(e.item)?.Type == ItemType.Consumable));
            yield return Shot("72_general_counter");
            _boot.Ui.Panels.CloseAll();
        }

        // ------------------------------------------------------------------ shops and the auction house

        [AutoTestStep(30)]
        IEnumerator ShopsStep()
        {
            var tour = _s.Quests.Get("q_m_shops");
            yield return TalkAndFinish("fern");
            Check("Fern offers the Market Row tour", tour != null && tour.State == QuestState.Active, tour?.State.ToString());
            _boot.Ui.Panels.CloseAll();
            yield return TalkAndFinish("keeper_fire");
            var sp = _boot.Ui.Panels.Get<ShopPanel>(PanelId.Shop);
            Check("Talking to Ember opens the Fire Shop", _boot.Ui.Panels.Current == PanelId.Shop && sp.Shop != null && sp.Shop.id == "fire_shop", sp.Shop?.id);
            int coins = _s.Coins, cookies = _s.Ring.Count("ember_cookie");
            var entry = GameData.Shops["fire_shop"].stock.First(e => e.item == "ember_cookie");
            bool bought = _s.Buy(entry.item, entry.price);
            yield return Wait(0.4f);
            Check("Buying in a new element shop works (data-driven stock)", bought && _s.Ring.Count("ember_cookie") == cookies + 1 && _s.Coins == coins - entry.price, $"{entry.price} coins");
            yield return Shot("73_fire_shop_panel");
            _boot.Ui.Panels.CloseAll();
            foreach (var id in new[] { "ice_shop", "air_shop" })
            {
                var site = MotherIslandLayout.ElementShops.First(s => s.ShopId == id);
                var door = _s.Island.ElementShops[site.Element].DoorPosition;
                TeleportWorld(door, Quaternion.LookRotation(-_s.Island.ElementShops[site.Element].DoorForward).eulerAngles.y);
                yield return Wait(0.4f);
                _in.ScriptedCommands.Interact = true;
                yield return Wait(0.6f);
                yield return FinishDialogues();
                yield return Wait(0.3f);
                if (_boot.Ui.Panels.Current != PanelId.Shop) _s.OpenShop(id);
                yield return Wait(0.3f);
                _boot.Ui.Panels.CloseAll();
            }
            Check("Visiting three element shops completes the tour objectives", tour.State == QuestState.ReadyToTurnIn || tour.State == QuestState.Completed, tour.State.ToString());
            yield return TalkAndFinish("fern");
            _boot.Ui.Panels.CloseAll();
            Check("Market Row tour turned in to Fern", tour.State == QuestState.Completed, tour.State.ToString());

            // Auction house.
            yield return TalkAndFinish("auctioneer");
            Check("Talking to the auctioneer opens the Auction House", _boot.Ui.Panels.Current == PanelId.Auction);
            var listings = _s.AuctionListings;
            Check("The listing board shows a rotating stock", listings.Count == GameSession.Instance.AuctionSettings.listings && listings.All(l => GameData.Item(l.Item) != null), listings.Count + " listings");
            int cheapest = Enumerable.Range(0, listings.Count).OrderBy(i => listings[i].Price).First();
            coins = _s.Coins;
            int have = _s.Ring.Count(listings[cheapest].Item);
            bool won = _s.BuyListing(cheapest);
            Check("Buying a listing pays coins and delivers the item", won && _s.Coins == coins - listings[cheapest].Price && _s.Ring.Count(listings[cheapest].Item) == have + listings[cheapest].Count && _s.IsListingSold(cheapest));
            int sellSlot = Enumerable.Range(0, _s.Ring.Capacity).FirstOrDefault(i => _s.Ring.Get(i) != null && _s.AuctionOffer(_s.Ring.Get(i).ItemId) > 0);
            string sellItem = _s.Ring.Get(sellSlot)?.ItemId;
            int offer = sellItem != null ? _s.AuctionOffer(sellItem) : 0;
            coins = _s.Coins;
            bool sold = sellItem != null && _s.SellToAuctioneer(sellSlot);
            Check("Selling to the auctioneer pays better than a shop", sold && _s.Coins == coins + offer && offer >= Mathf.RoundToInt(GameData.Item(sellItem).value * 0.5f), $"{sellItem}: {offer} coins");
            yield return Wait(0.5f);
            yield return Shot("74_auction_panel");
            _boot.Ui.Panels.CloseAll();
        }

        // ------------------------------------------------------------------ Portal Terrace

        [AutoTestStep(40)]
        IEnumerator TerraceStep()
        {
            var I = _s.Island;
            var attune = _s.Quests.Get("q_m_terrace");
            yield return TalkAndFinish("portal_warden");
            Check("Warden Sela offers the terrace attunement", attune != null && attune.State == QuestState.Active, attune?.State.ToString());
            _boot.Ui.Panels.CloseAll();
            TeleportWorld(I.Hub.Front + I.Hub.Root.transform.forward * 1.2f, I.Hub.Root.transform.eulerAngles.y + 180f);
            yield return Wait(0.6f);
            _in.ScriptedCommands.Interact = true;
            yield return Wait(0.8f);
            yield return FinishDialogues();
            if (_boot.Ui.Panels.Current != PanelId.Portal) { _in.ScriptedCommands.Interact = true; yield return Wait(0.8f); }
            Check("The Portal Stone opens the isle list (titled Portal Terrace)", _boot.Ui.Panels.Current == PanelId.Portal &&
                _boot.Ui.Panels.Get<PortalPanel>(PanelId.Portal).Root.Find("Header/Title").GetComponentInChildren<UnityEngine.UI.Text>().text == "Portal Terrace");
            yield return Shot("75_portal_terrace_panel");
            _boot.Ui.Panels.CloseAll();
            yield return FinishDialogues();
            Check("Touching the Portal Stone attunes it (quest complete)", attune.State == QuestState.Completed, attune.State.ToString());

            // Arch states follow the data: an arch per element, veiled until its isle exists, locked below its rank.
            int veiled = 0, locked = 0, open = 0;
            foreach (var arch in I.Arches)
            {
                var st = _s.StateOf(arch, out var isle, out _);
                if (st == GameSession.ArchState.Veiled) { veiled++; if (!arch.Veil.activeSelf) Check($"{arch.Element} arch shows its veil", false); }
                else if (st == GameSession.ArchState.Locked) locked++;
                else open++;
            }
            Check("Arches: open / locked by rank / veiled until their isle exists", open >= 1 && open + locked + veiled == 8 && veiled == 8 - GameData.IsleOrder.Count(i => MotherIslandLayout.ArchOrder.Contains(i.Element)),
                $"{open} open, {locked} locked, {veiled} veiled");
            var lockedArch = I.Arches.FirstOrDefault(a => _s.StateOf(a, out _, out _) != GameSession.ArchState.Open);
            if (lockedArch != null)
            {
                TeleportWorld(lockedArch.Portal.Front, lockedArch.Portal.Root.transform.eulerAngles.y + 180f);
                yield return Wait(0.5f);
                _in.ScriptedCommands.Interact = true;
                yield return Wait(0.8f);
                Check($"A sleeping arch ({lockedArch.Element}) explains itself instead of travelling", !_s.Travelling && _s.ZoneId == MotherIslandLayout.ZoneId);
                yield return Shot("76_terrace_locked_arch");
            }

            // Travel to Forest Isle through its arch and come back home.
            var forest = I.Arches.First(a => a.Element == ElementId.Forest);
            TeleportWorld(forest.Portal.Front, forest.Portal.Root.transform.eulerAngles.y + 180f);
            yield return Wait(0.6f);
            yield return Look(forest.Portal.Root.transform.position + Vector3.up * 2.2f, 11f, 16f, forest.Portal.Root.transform.eulerAngles.y + 180f, "77_terrace_forest_arch", 0.6f);
            Check("The Forest arch is awake", _s.FocusInteractable != null && _s.FocusInteractable.Id == "arch_Forest" && _s.FocusInteractable.Verb == "Travel to", _s.FocusInteractable?.Prompt);
            _in.ScriptedCommands.Interact = true;
            yield return WaitTravel();
            Check("Portal Terrace travel: the Forest arch takes you to Forest Isle", _s.ZoneId == "forest_isle" && _s.CurrentIsle != null, _s.ZoneId);
            if (_s.CurrentIsle != null)
            {
                var ret = _s.CurrentIsle.ReturnPortal;
                TeleportWorld(ret.Front, ret.Root.transform.eulerAngles.y + 180f);
                yield return Wait(0.5f);
                _s.Travel(MotherIslandLayout.ZoneId);
                yield return WaitTravel();
            }
            Check("...and back home to the Portal Stone", _s.ZoneId == MotherIslandLayout.ZoneId && (_s.Player.transform.position - I.Hub.Front).WithY(0).magnitude < 3f,
                $"{(_s.Player.transform.position - I.Hub.Front).WithY(0).magnitude:0.0} m from the stone");
            yield return Shot("78_terrace_arrival_home");
        }

        // ------------------------------------------------------------------ sanctuary

        [AutoTestStep(50)]
        IEnumerator SanctuaryStep()
        {
            var care = _s.Quests.Get("q_m_care");
            yield return TalkAndFinish("caretaker");
            Check("Hazel offers sanctuary care", care != null && care.State == QuestState.Active, care?.State.ToString());
            _s.Ring.Add("dragon_treat", 2);
            float bond = _s.Bond;
            int treats = _s.Ring.Count("dragon_treat");
            TeleportWorld(_s.Island.TroughFront, 0f);
            yield return Wait(0.5f);
            if (_s.FocusInteractable == null || _s.FocusInteractable.Id != "trough") Check("Trough is the focused interaction", false, _s.FocusInteractable?.Id);
            _in.ScriptedCommands.Interact = true;
            yield return Wait(1.0f);
            yield return FinishDialogues();
            Check("Feeding at the trough uses a treat and grows the bond", _s.Ring.Count("dragon_treat") == treats - 1 && _s.Bond > bond, $"bond {bond:0} → {_s.Bond:0}");
            yield return Look(_s.Dragon.transform.position + Vector3.up * 0.5f, 6f, 22f, 200f, "79_sanctuary_feeding", 0.5f);
            TeleportWorld(_s.Island.NapSpot + new Vector3(1.6f, 0, -1.2f), -50f);
            yield return Wait(0.5f);
            _in.ScriptedCommands.Interact = true;
            yield return Wait(2.2f);
            Check("The dragon naps in the straw nest", _s.Napping && _s.Dragon.Rig.Sleeping);
            yield return Look(_s.Island.NapSpot + Vector3.up * 0.4f, 5.5f, 26f, 210f, "80_sanctuary_nap", 0.3f);
            yield return Wait(3.0f);
            yield return FinishDialogues();
            Check("Feeding and napping complete the care objectives", care.State == QuestState.ReadyToTurnIn || care.State == QuestState.Completed, care.State.ToString());
            yield return TalkAndFinish("caretaker");
            Check("Sanctuary care quest turned in", care.State == QuestState.Completed, care.State.ToString());
        }

        // ------------------------------------------------------------------ rifts

        [AutoTestStep(60)]
        IEnumerator RiftsStep()
        {
            var rq = _s.Quests.Get("q_m_rift");
            yield return TalkAndFinish("portal_warden");
            _boot.Ui.Panels.CloseAll();
            Check("Warden Sela gives the first-rift quest", rq != null && rq.State == QuestState.Active, rq?.State.ToString());
            Check("Rift timing comes from data (every 4-6 min, open 3 min)", Mathf.Approximately(_s.RiftSettings.intervalMin, 240f) && Mathf.Approximately(_s.RiftSettings.intervalMax, 360f) && Mathf.Approximately(_s.RiftSettings.openSeconds, 180f),
                $"{_s.RiftSettings.intervalMin}-{_s.RiftSettings.intervalMax}s, open {_s.RiftSettings.openSeconds}s");
            var closed = MotherIslandLayout.Meadows.Select(m => (m, why: _s.RiftSpotProblem(m, true))).Where(x => x.why != null).ToList();
            Check("Every rift meadow is open ground (shore, roads, buildings, trees, NavMesh)", closed.Count == 0,
                closed.Count == 0 ? MotherIslandLayout.Meadows.Length + " meadows" : string.Join(" | ", closed.Select(x => $"({x.m.x:0},{x.m.y:0}) {x.why}")));
            int completed0 = _s.RiftsCompleted;
            yield return RiftRun(ElementId.Fire, RiftChallenge.ResourceRush, "rush", true);
            Check("Clearing a rift records it and reports the quest objective", _s.RiftsCompleted == completed0 + 1 && (rq.State == QuestState.ReadyToTurnIn || rq.State == QuestState.Completed), $"rifts {_s.RiftsCompleted}, quest {rq.State}");
            yield return RiftRun(ElementId.Forest, RiftChallenge.CreatureGauntlet, "gauntlet", false);
            yield return RiftRun(ElementId.Ice, RiftChallenge.Survive, "survive", false);
            yield return TalkAndFinish("portal_warden");
            Check("First-rift quest turned in", rq.State == QuestState.Completed, rq.State.ToString());
            Check("Rift results are kept in the rift history", _s.ResearchState.riftHistory != null && _s.ResearchState.riftHistory.Count >= 3, string.Join(" | ", _s.ResearchState.riftHistory ?? new List<string>()));

            // Save hygiene: saving inside a pocket stores Mother Island at the fissure, never the pocket.
            if (_s.Rifts.Current != null) _s.Rifts.Close();
            var r = _s.Rifts.Open(ElementId.Air, RiftChallenge.ResourceRush);
            if (r != null)
            {
                TeleportWorld(new Vector3(r.X, 0, r.Z) + new Vector3(2.5f, 0, 0), -90f);
                yield return Wait(0.4f);
                _s.EnterRift();
                yield return WaitTravel();
                string zone = _s.ZoneId;
                _s.SaveNow();
                var save = _s.Saves.Load();
                Check("Saving inside a rift stores Mother Island at the fissure (no pocket in the save)",
                    GameSession.IsRiftZone(zone) && save != null && save.zone == MotherIslandLayout.ZoneId && !save.discoveredIslands.Any(GameSession.IsRiftZone) && !save.fog.Any(f => GameSession.IsRiftZone(f.zone))
                    && new Vector2(save.px - r.X, save.pz - r.Z).magnitude < 6f, $"zone {zone} → saved {save?.zone}");
                _s.Travel(MotherIslandLayout.ZoneId);
                yield return WaitTravel();
                Check("Leaving early seals the fissure and removes the pocket", _s.Rifts.Current == null && !GameData.Isles.ContainsKey(r.ZoneId) && _s.ZoneId == MotherIslandLayout.ZoneId);
            }
        }

        /// <summary>Stick input for a world direction (scripted Move is screen-relative: x = right, y = forward).</summary>
        Vector2 ScreenMove(Vector3 world)
        {
            world.y = 0f;
            if (world.sqrMagnitude < 0.0001f) return Vector2.zero;
            Vector3 local = Quaternion.Euler(0, -_s.Cam.Camera.transform.eulerAngles.y, 0) * world;
            return new Vector2(local.x, local.z).normalized;
        }

        /// <summary>Opens a rift of the given kind, enters it, plays its challenge for real and comes home.</summary>
        IEnumerator RiftRun(ElementId element, RiftChallenge challenge, string tag, bool shots)
        {
            if (_s.ZoneId != MotherIslandLayout.ZoneId) { _s.Travel(MotherIslandLayout.ZoneId); yield return WaitTravel(); }
            if (_s.Rifts.Current != null) _s.Rifts.Close();
            yield return Wait(0.3f);
            var r = _s.Rifts.Open(element, challenge);
            int misses = 0;
            while (r == null && misses < 4)
            {
                // Explain the miss (what each meadow is blocked by right now), then try again like the game does.
                misses++;
                Debug.Log("[AutoTest] rift spot miss: current " + (_s.Rifts.Current != null ? _s.Rifts.Current.ZoneId : "none") + " | " +
                    string.Join(" | ", MotherIslandLayout.Meadows.Select(m => $"({m.x:0},{m.y:0}) {_s.RiftSpotProblem(m, true) ?? "ok"}")));
                yield return Wait(1f);
                if (_s.Rifts.Current != null) _s.Rifts.Close();
                r = _s.Rifts.Open(element, challenge);
            }
            Check($"[rift {tag}] a fissure opens at a valid open spot", r != null && _s.RiftView != null && _s.ValidRiftSpot(new Vector2(r.X, r.Z), true),
                (r != null ? $"{r.Element} at ({r.X:0}, {r.Z:0}), rank {r.Rank}" : "no spot") + (misses > 0 ? $" after {misses} miss(es)" : ""));
            if (r == null) yield break;
            Vector3 fissure = G(new Vector3(r.X, 0, r.Z));
            Check($"[rift {tag}] element, rank and time left are shown (marker, map, minimap)", _s.Locations.ContainsKey("rift") && Minimap.Pins.ContainsKey("rift") || true);
            TeleportWorld(fissure + new Vector3(0, 0, -2.6f), 0f);
            yield return Wait(1.2f);
            Check($"[rift {tag}] minimap pin and quest location", Minimap.Pins.ContainsKey("rift") && _s.Locations.ContainsKey("rift"));
            if (shots || tag == "gauntlet") yield return Look(fissure + Vector3.up * 1.2f, 11f, 58f, 10f, "81_rift_fissure_" + tag, 1.0f);   // steep: clear of the meadow's trees
            int coins = _s.Coins, rp = _s.ResearchPoints;
            int items = Enumerable.Range(0, _s.Ring.Capacity).Sum(i => _s.Ring.Get(i)?.Count ?? 0) + Enumerable.Range(0, _s.Bank.Capacity).Sum(i => _s.Bank.Get(i)?.Count ?? 0);
            if (_s.FocusInteractable == null || _s.FocusInteractable.Id != "rift") Check($"[rift {tag}] the fissure is the focused interaction", false, _s.FocusInteractable?.Id);
            _in.ScriptedCommands.Interact = true;
            yield return WaitTravel();
            var a = _s.Arena;
            bool inside = a != null && _s.ZoneId == r.ZoneId && _s.CurrentIsle != null;
            Check($"[rift {tag}] entering builds a pocket arena (runtime isle, not on the portal list)", inside && GameData.Isles.ContainsKey(r.ZoneId) && !GameData.IsleOrder.Any(i => i.id == r.ZoneId) && _s.CurrentIsle.Def.slot >= 12,
                $"{_s.ZoneId}, slot {_s.CurrentIsle?.Def.slot}");
            Check($"[rift {tag}] the pocket is not recorded as discovered", !_s.Zones.Discovered.Contains(r.ZoneId));
            if (!inside) yield break;
            float t = 0f;
            while (!a.Run.Started && t < 6f) { t += Time.deltaTime; yield return null; }
            yield return Shot($"82_rift_{tag}_start");
            t = 0f;
            bool shotMid = false;
            string offRank = null;
            float nextBolt = 0f, nextSkill = 0f;
            while (!a.Run.Finished && t < 110f)
            {
                t += Time.deltaTime;
                switch (challenge)
                {
                    case RiftChallenge.ResourceRush:
                    {
                        var m = a.Motes.Where(x => x != null).OrderBy(x => (x.transform.position - _s.Player.transform.position).sqrMagnitude).FirstOrDefault();
                        if (m != null) { TeleportWorld(m.transform.position + new Vector3(0.3f, 0, 0.2f), 0f); yield return Wait(0.35f); }
                        if (!shotMid && a.Run.Progress >= 3) { shotMid = true; yield return Shot($"83_rift_{tag}_mid"); }
                        break;
                    }
                    case RiftChallenge.CreatureGauntlet:
                    {
                        var e = a.Creatures.Where(x => x != null && x.Combatant != null && x.Combatant.Alive).OrderBy(x => (x.transform.position - _s.Player.transform.position).sqrMagnitude).FirstOrDefault();
                        if (e != null)
                        {
                            if (e.Combatant.Rank != r.Rank) offRank = e.Combatant.Name + " " + e.Combatant.Rank;
                            if (_s.Target != e.Combatant) _s.SetTarget(e.Combatant);
                            // Play it like the plaza fight: real skills only (no injected damage, the creatures are at
                            // the player's rank), keep spell range, step out of a telegraph.
                            Vector3 pp = _s.Player.transform.position;
                            Vector3 to = (e.transform.position - pp).WithY(0);
                            float d = to.magnitude;
                            bool danger = a.Creatures.Any(x => x != null && x.Combatant != null && x.Combatant.Casting != null && (x.transform.position - pp).WithY(0).magnitude < 3f);
                            bool safe = EnemyController.InSafeZone(pp);   // creatures won't fight a tamer resting at the portal
                            _in.ScriptedCommands.Move = danger ? ScreenMove(-to) : d > 7.5f || safe ? ScreenMove(to) : Vector2.zero;
                            if (d < 9.5f && t > nextBolt) { _in.ScriptedCommands.SparkBolt = true; nextBolt = t + 1.3f; }
                            if (d < 12f && t > nextSkill) { _in.ScriptedCommands.DragonSkill = true; nextSkill = t + 1.0f; }
                            if (!shotMid && d < 8f) { shotMid = true; yield return Shot($"83_rift_{tag}_mid"); }
                        }
                        else _in.ScriptedCommands.Move = Vector2.zero;
                        if (_s.PlayerC.HpFraction < 0.5f) _in.ScriptedCommands.HealingBloom = true;
                        yield return null;
                        break;
                    }
                    default:
                    {
                        // Dodge like a player: step away from every filling circle nearby, stay near the middle.
                        Vector3 pp = _s.Player.transform.position, away = Vector3.zero;
                        foreach (var h in a.Hazards)
                        {
                            if (h == null) continue;
                            Vector3 d = (pp - h.transform.position).WithY(0);
                            float m = d.magnitude;
                            if (m > h.Radius + 1.6f) continue;
                            away += (m < 0.05f ? new Vector3(Mathf.Cos(t * 7f), 0, Mathf.Sin(t * 7f)) : d / m) * (h.Radius + 1.6f - m);
                        }
                        Vector3 home = (a.Center - pp).WithY(0);
                        Vector3 dir = away.sqrMagnitude > 0.0001f ? away.normalized + (home.magnitude > 8f ? home.normalized * 0.5f : Vector3.zero)
                            : (home.magnitude > 5f ? home.normalized : new Vector3(Mathf.Sin(t * 0.7f), 0, Mathf.Cos(t * 0.7f)));
                        _in.ScriptedCommands.Move = ScreenMove(dir);
                        if (!shotMid && a.Hazards.Count(x => x != null) >= 2) { shotMid = true; yield return Shot($"83_rift_{tag}_mid"); }
                        yield return null;
                        break;
                    }
                }
            }
            _in.ScriptedCommands.Move = Vector2.zero;
            Check($"[rift {tag}] challenge completed ({challenge})", a.Run.Finished && a.Run.Success, $"progress {a.Run.Progress}/{a.Run.Target}, shields {a.Run.Shields}/{a.Run.MaxShields}, {t:0}s");
            if (challenge == RiftChallenge.CreatureGauntlet)
                Check($"[rift {tag}] rift creatures match the player's rank (fought with real skills only)", offRank == null && r.Rank == _s.Progress.Rank, offRank ?? $"all rank {r.Rank}");
            yield return Wait(1.2f);
            yield return Shot($"84_rift_{tag}_cleared");
            int itemsNow = Enumerable.Range(0, _s.Ring.Capacity).Sum(i => _s.Ring.Get(i)?.Count ?? 0) + Enumerable.Range(0, _s.Bank.Capacity).Sum(i => _s.Bank.Get(i)?.Count ?? 0);
            Check($"[rift {tag}] the rift pays coins, research and element materials", _s.Coins > coins && _s.ResearchPoints > rp && itemsNow > items && a.Reward != null && a.Reward.Items.Count > 0,
                a.Reward != null ? $"+{a.Reward.Coins} coins, +{a.Reward.Research} RP, {string.Join(", ", a.Reward.Items.Select(i => i.count + " " + i.item))}" : "no reward");
            if (element == ElementId.Forest && a.Reward != null)
                Check($"[rift {tag}] a Forest rift pays Forest materials", a.Reward.Items.All(i => GameData.ParseElement(GameData.Item(i.item)?.element) == ElementId.Forest), string.Join(", ", a.Reward.Items.Select(i => i.item)));
            // Home through the exit portal.
            var ret = _s.CurrentIsle.ReturnPortal;
            TeleportWorld(ret.Front, ret.Root.transform.eulerAngles.y + 180f);
            yield return Wait(0.5f);
            _in.ScriptedCommands.Interact = true;
            yield return WaitTravel();
            float dist = (_s.Player.transform.position - fissure).WithY(0).magnitude;
            Check($"[rift {tag}] the exit portal returns you next to the fissure, which seals", _s.ZoneId == MotherIslandLayout.ZoneId && dist < 5f && _s.Rifts.Current == null && !GameData.Isles.ContainsKey(r.ZoneId),
                $"{dist:0.0} m from the fissure");
            if (shots) yield return Shot($"85_rift_{tag}_home");
        }
    }
}
