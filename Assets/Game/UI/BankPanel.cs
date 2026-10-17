using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DragonCompanion
{
    /// <summary>
    /// [PROPOSED] The Bank: your Storage Ring on the left, one bank page of 20 slots on the right. Click a ring item
    /// to deposit it, a bank item to take it out. Pages 2 and 3 are bought with coins (owner decision: 100 and 250).
    /// "Deposit all" moves everything except quest items, or nothing if it would not all fit.
    /// </summary>
    public class BankPanel : UIPanel
    {
        class SlotView { public RectTransform Rt; public Image Frame, Icon, Lock; public Text Count; }

        readonly List<SlotView> _ring = new List<SlotView>();
        readonly List<SlotView> _bank = new List<SlotView>();
        readonly List<(Button b, Text t, Image lockIcon)> _tabs = new List<(Button, Text, Image)>();
        Text _ringUsage, _bankTitle, _coins, _info, _pageNote;
        Button _buyPage, _depositAll;
        Text _buyLabel;
        int _page;
        int _lastHash = -1;

        protected override void Build(RectTransform root)
        {
            UI.TextAt(root, "Banker", "Mr. Brass: \"Your treasures are safe with me! Click an item to move it.\"", 22, UIStyle.Brown, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -112), new Vector2(1300, 30));

            // Storage Ring (left).
            UI.TextAt(root, "RingTitle", "<b>Storage Ring</b>", 28, UIStyle.TextDark, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(190, -164), new Vector2(300, 40), true);
            _ringUsage = UI.TextAt(root, "RingUsage", "", 19, UIStyle.TextMuted, TextAnchor.MiddleRight, new Vector2(0, 1), new Vector2(470, -164), new Vector2(240, 30));
            var ringGrid = UI.Anchored("RingGrid", root, new Vector2(0, 1), new Vector2(330, -420), new Vector2(560, 450));
            UI.Image(ringGrid, UIStyle.Slot, new Color(1, 1, 1, 0.55f));
            for (int i = 0; i < InventoryService.SlotCount; i++) _ring.Add(MakeSlot(ringGrid, i, true));

            // Bank page (right) with tabs.
            _bankTitle = UI.TextAt(root, "BankTitle", "<b>Bank</b>", 28, UIStyle.TextDark, TextAnchor.MiddleLeft, new Vector2(1, 1), new Vector2(-570, -164), new Vector2(300, 40), true);
            for (int p = 0; p < 3; p++)
            {
                int page = p;
                var b = UI.Button(root, "Tab" + p, "", new Vector2(1, 1), new Vector2(-330 + p * 120, -164), new Vector2(112, 46), () => { _page = page; _lastHash = -1; GameEvents.RaiseUiSound("click"); }, UIStyle.ButtonNavy, 20);
                var t = UI.Text(b.transform, "Label", "Page " + (p + 1), 20, UIStyle.TextLight, TextAnchor.MiddleCenter, true);
                var lk = UI.Icon(b.transform, "Lock", "lock", new Vector2(1, 1), new Vector2(-8, -8), 26);
                _tabs.Add((b, t, lk));
            }
            var bankGrid = UI.Anchored("BankGrid", root, new Vector2(1, 1), new Vector2(-330, -420), new Vector2(560, 450));
            UI.Image(bankGrid, UIStyle.Slot, new Color(1, 1, 1, 0.55f));
            for (int i = 0; i < 20; i++) _bank.Add(MakeSlot(bankGrid, i, false));
            _pageNote = UI.TextAt(bankGrid, "PageNote", "", 24, UIStyle.TextDark, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460, 120), true);

            // Middle column: coins, deposit all, buy page.
            var coinPill = UI.Panel("Coins", root, new Vector2(0.5f, 1), new Vector2(0, -250), new Vector2(240, 56), UIStyle.Pill, Color.white, false);
            UI.Icon(coinPill.transform, "Coin", "coin", new Vector2(0, 0.5f), new Vector2(30, 0), 38);
            _coins = UI.TextAt(coinPill.transform, "T", "", 24, UIStyle.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(18, 0), new Vector2(180, 46), true, true);
            _depositAll = UI.Button(root, "DepositAll", "Deposit all", new Vector2(0.5f, 1), new Vector2(0, -340), new Vector2(240, 62), () => { Session.BankDepositAll(); _lastHash = -1; }, UIStyle.ButtonGreen, 24);
            _buyPage = UI.Button(root, "BuyPage", "Unlock", new Vector2(0.5f, 1), new Vector2(0, -420), new Vector2(240, 74), () => { if (Session.BuyBankPage()) _page = Session.BankPages - 1; _lastHash = -1; }, UIStyle.ButtonGold, 20);
            _buyLabel = _buyPage.GetComponentInChildren<Text>();
            _info = UI.TextAt(root, "Info", "", 19, UIStyle.TextDark, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -560), new Vector2(250, 200));

            UI.TextAt(root, "Help", "Click a Ring item to deposit it  •  Click a bank item to take it out  •  Quest items stay in your Ring", 18, UIStyle.TextMuted, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 74), new Vector2(1300, 28));
            UI.TextAt(root, "Note", "Potions and tonics: the General Counter beside the bank steps.  Prices are placeholders [PROPOSED]", 16, UIStyle.TextMuted, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(1300, 24));
        }

        SlotView MakeSlot(RectTransform grid, int i, bool ring)
        {
            int x = i % 5, y = i / 5;
            var rt = UI.Anchored("Slot" + i, grid, new Vector2(0, 1), new Vector2(64 + x * 108, -64 - y * 108), new Vector2(100, 100));
            var v = new SlotView { Rt = rt };
            v.Frame = UI.Image(rt, UIStyle.Slot, Color.white, true, true);
            v.Icon = UI.Icon(rt, "Icon", "star", new Vector2(0.5f, 0.5f), new Vector2(0, 4), 68);
            v.Count = UI.TextAt(rt, "Count", "", 22, UIStyle.TextDark, TextAnchor.LowerRight, new Vector2(1, 0), new Vector2(-36, 22), new Vector2(60, 28), true);
            v.Lock = UI.Icon(rt, "Lock", "lock", new Vector2(0.5f, 0.5f), Vector2.zero, 40);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = v.Frame;
            int idx = i;
            if (ring) b.onClick.AddListener(() => { Session.BankDeposit(idx); _lastHash = -1; });
            else b.onClick.AddListener(() => { Session.BankWithdraw(_page * 20 + idx); _lastHash = -1; });
            return v;
        }

        public override void OnOpen()
        {
            _lastHash = -1;
            _page = Mathf.Clamp(_page, 0, 2);
        }

        public override void Refresh()
        {
            var ring = Session.Ring;
            var bank = Session.Bank;
            int hash = Session.Coins * 7 + Session.BankPages * 131 + _page * 977;
            for (int i = 0; i < ring.Capacity; i++) { var s = ring.Get(i); hash = hash * 31 + (s == null ? 0 : s.ItemId.GetHashCode() + s.Count); }
            for (int i = 0; i < bank.Capacity; i++) { var s = bank.Get(i); hash = hash * 31 + (s == null ? 0 : s.ItemId.GetHashCode() + s.Count); }
            if (hash == _lastHash) return;
            _lastHash = hash;

            _ringUsage.text = $"{ring.Capacity - ring.FreeSlots}/{ring.Capacity} slots";
            for (int i = 0; i < _ring.Count; i++)
            {
                var s = ring.Get(i);
                var v = _ring[i];
                v.Icon.gameObject.SetActive(s != null);
                v.Lock.gameObject.SetActive(false);
                v.Count.text = s != null && s.Count > 1 ? s.Count.ToString() : "";
                if (s != null) v.Icon.sprite = IconLibrary.ForItem(s.ItemId);
                v.Icon.color = s != null && !GameSession.CanBank(s.ItemId) ? new Color(1, 1, 1, 0.45f) : Color.white;
            }

            int pages = Session.BankPages;
            bool unlocked = _page < pages;
            int used = 0;
            for (int i = 0; i < Session.BankUnlockedSlots && i < bank.Capacity; i++) if (bank.Get(i) != null) used++;
            _bankTitle.text = $"<b>Bank</b>  <size=19>{used}/{Session.BankUnlockedSlots} slots</size>";
            for (int i = 0; i < _bank.Count; i++)
            {
                var s = bank.Get(_page * 20 + i);
                var v = _bank[i];
                v.Icon.gameObject.SetActive(s != null);
                v.Count.text = s != null && s.Count > 1 ? s.Count.ToString() : "";
                if (s != null) v.Icon.sprite = IconLibrary.ForItem(s.ItemId);
                v.Icon.color = unlocked ? Color.white : new Color(1, 1, 1, 0.35f);
                v.Frame.color = unlocked ? Color.white : new Color(0.7f, 0.7f, 0.75f, 0.8f);
                v.Lock.gameObject.SetActive(!unlocked && s == null && i % 6 == 0);
            }
            for (int p = 0; p < _tabs.Count; p++)
            {
                var (b, t, lk) = _tabs[p];
                b.GetComponent<Image>().sprite = p == _page ? UIStyle.ButtonGold : UIStyle.ButtonNavy;
                t.color = p == _page ? UIStyle.TextDark : UIStyle.TextLight;
                lk.gameObject.SetActive(p >= pages);
            }
            int price = Session.NextBankPagePrice;
            _pageNote.gameObject.SetActive(!unlocked);
            if (!unlocked)
                _pageNote.text = _page == pages ? $"Page {_page + 1} is locked.\n<size=20>Unlock it for {price} coins.</size>" : $"Page {_page + 1} is locked.\n<size=20>Unlock page {pages + 1} first.</size>";
            _coins.text = Session.Coins + " Coins";
            if (price > 0)
            {
                _buyPage.gameObject.SetActive(true);
                _buyLabel.text = $"Unlock page {pages + 1}\n<size=17>{price} coins</size>";
                bool can = Session.Coins >= price;
                _buyPage.GetComponent<Image>().sprite = can ? UIStyle.ButtonGold : UIStyle.ButtonDisabled;
            }
            else _buyPage.gameObject.SetActive(false);
            _info.text = $"<b>{pages} of {Session.BankSettings.maxPages} pages</b>\n{Session.BankUnlockedSlots} bank slots\n\n<size=17>Your bank keeps items safe while you adventure. A full Storage Ring sends new finds here too.</size>";
        }
    }
}
