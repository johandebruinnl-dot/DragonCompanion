using UnityEngine;
using UnityEngine.UI;

namespace DragonCompanion
{
    /// <summary>
    /// [PROPOSED] The Auction House listing board (single player for now; online trading comes later): browse a
    /// rotating stock of curiosities and sell your finds to the auctioneer, who pays better than the shops.
    /// </summary>
    public class AuctionPanel : UIPanel
    {
        RectTransform _buyList, _sellList;
        Text _coins, _timer;
        int _lastHash = -1;

        protected override void Build(RectTransform root)
        {
            UI.TextAt(root, "Auctioneer", "Madame Marigold: \"Going once, going twice... treasures for every tamer!\"", 22, UIStyle.Brown, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -112), new Vector2(1100, 30));
            UI.TextAt(root, "BuyTitle", "<b>Listing Board</b>", 28, UIStyle.TextDark, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(220, -164), new Vector2(340, 40), true);
            _timer = UI.TextAt(root, "Timer", "", 18, UIStyle.TextMuted, TextAnchor.MiddleRight, new Vector2(0, 1), new Vector2(520, -164), new Vector2(260, 30));
            UI.TextAt(root, "SellTitle", "<b>Sell to the Auctioneer</b>", 28, UIStyle.TextDark, TextAnchor.MiddleLeft, new Vector2(1, 1), new Vector2(-370, -164), new Vector2(520, 40), true);
            _buyList = UI.Anchored("Buy", root, new Vector2(0, 1), new Vector2(340, -440), new Vector2(560, 500));
            UI.Image(_buyList, UIStyle.Slot, Color.white);
            _sellList = UI.Anchored("Sell", root, new Vector2(1, 1), new Vector2(-340, -440), new Vector2(560, 500));
            UI.Image(_sellList, UIStyle.Slot, Color.white);
            var coinPill = UI.Panel("Coins", root, new Vector2(0.5f, 0), new Vector2(0, 74), new Vector2(300, 56), UIStyle.Pill, Color.white, false);
            UI.Icon(coinPill.transform, "Coin", "coin", new Vector2(0, 0.5f), new Vector2(34, 0), 40);
            _coins = UI.TextAt(coinPill.transform, "T", "", 26, UIStyle.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(20, 0), new Vector2(220, 46), true, true);
            UI.TextAt(root, "Note", "Single-player listings for now; trading with other tamers comes later. Prices are placeholders [PROPOSED]", 16, UIStyle.TextMuted, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(1100, 24));
        }

        public override void OnOpen() => _lastHash = -1;

        public override void Refresh()
        {
            int secs = Mathf.CeilToInt(Session.AuctionSecondsLeft);
            _timer.text = $"New listings in {secs / 60}:{secs % 60:00}";
            var listings = Session.AuctionListings;
            int hash = Session.Coins * 13 + Session.AuctionRotationIndex * 7919;
            for (int i = 0; i < listings.Count; i++) hash = hash * 31 + (Session.IsListingSold(i) ? 1 : 0);
            for (int i = 0; i < Session.Ring.Capacity; i++) { var s = Session.Ring.Get(i); hash = hash * 31 + (s == null ? 0 : s.ItemId.GetHashCode() + s.Count); }
            if (hash == _lastHash) return;
            _lastHash = hash;
            _coins.text = Session.Coins + " Coins";
            foreach (Transform c in _buyList) Destroy(c.gameObject);
            foreach (Transform c in _sellList) Destroy(c.gameObject);
            for (int i = 0; i < listings.Count; i++)
            {
                var l = listings[i];
                var def = GameData.Item(l.Item);
                if (def == null) continue;
                bool sold = Session.IsListingSold(i);
                var r = Row(_buyList, i, def, (l.Count > 1 ? "x" + l.Count + "  •  " : "") + l.Price + " coins", sold);
                int idx = i;
                if (sold) UI.TextAt(r, "Sold", "<b>SOLD</b>", 22, ColorUtil.Hex("#C8322B"), TextAnchor.MiddleCenter, new Vector2(1, 0.5f), new Vector2(-66, 0), new Vector2(110, 40), true);
                else UI.Button(r, "Buy", "Buy", new Vector2(1, 0.5f), new Vector2(-66, 0), new Vector2(108, 50), () => { Session.BuyListing(idx); _lastHash = -1; }, Session.Coins >= l.Price ? UIStyle.ButtonGreen : UIStyle.ButtonDisabled, 22);
            }
            int row = 0;
            for (int i = 0; i < Session.Ring.Capacity && row < 6; i++)
            {
                var s = Session.Ring.Get(i);
                if (s == null) continue;
                var def = GameData.Item(s.ItemId);
                int offer = Session.AuctionOffer(s.ItemId);
                if (def == null || offer <= 0) continue;
                var r = Row(_sellList, row++, def, $"x{s.Count}  •  offer {offer} each", false);
                int slot = i;
                UI.Button(r, "Sell", "Sell 1", new Vector2(1, 0.5f), new Vector2(-66, 0), new Vector2(108, 50), () => { Session.SellToAuctioneer(slot); _lastHash = -1; }, UIStyle.ButtonNavy, 20);
            }
            if (row == 0) UI.TextAt(_sellList, "Empty", "Nothing the auctioneer wants yet.\nBring materials from your adventures!", 22, UIStyle.TextMuted, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500, 120));
        }

        RectTransform Row(RectTransform list, int row, ItemDef def, string sub, bool dim)
        {
            var r = UI.Anchored("Row", list, new Vector2(0.5f, 1), new Vector2(0, -48 - row * 80), new Vector2(530, 72));
            UI.Image(r, UIStyle.Slot, dim ? new Color(0.85f, 0.85f, 0.85f, 0.7f) : new Color(1, 1, 1, 0.85f));
            UI.Icon(r, "Icon", def.icon, new Vector2(0, 0.5f), new Vector2(40, 0), 54);
            UI.TextAt(r, "Name", def.displayName, 22, UIStyle.TextDark, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(214, 13), new Vector2(300, 30), true);
            UI.TextAt(r, "Sub", sub, 17, UIStyle.Brown, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(214, -15), new Vector2(300, 26));
            return r;
        }
    }
}
