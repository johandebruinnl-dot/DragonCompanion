using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace DragonCompanion
{
    // ====================================================================== Storage Ring

    public class RingPanel : UIPanel
    {
        class SlotView { public RectTransform Rt; public Image Frame, Icon; public Text Count; }
        readonly List<SlotView> _slots = new List<SlotView>();
        int _selected = -1;
        bool _dirty = true;
        Text _usage, _detailName, _detailMeta, _detailDesc;
        Image _detailIcon;
        Button _useBtn, _splitBtn;
        RectTransform _ghost;
        Image _ghostIcon;
        public int DragFrom = -1;

        protected override void Build(RectTransform root)
        {
            _usage = UI.TextAt(root, "Usage", "", 22, UIStyle.TextMuted, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(330, -110), new Vector2(560, 30));
            var grid = UI.Anchored("Grid", root, new Vector2(0, 1), new Vector2(330, -410), new Vector2(580, 470));
            for (int i = 0; i < InventoryService.SlotCount; i++)
            {
                int x = i % 5, y = i / 5;
                var rt = UI.Anchored("Slot" + i, grid, new Vector2(0, 1), new Vector2(56 + x * 116, -56 - y * 116), new Vector2(106, 106));
                var sv = new SlotView { Rt = rt };
                sv.Frame = UI.Image(rt, UIStyle.Slot, Color.white, true, true);
                sv.Icon = UI.Icon(rt, "Icon", "star", new Vector2(0.5f, 0.5f), new Vector2(0, 4), 72);
                sv.Count = UI.TextAt(rt, "Count", "", 24, UIStyle.TextDark, TextAnchor.LowerRight, new Vector2(1, 0), new Vector2(-38, 24), new Vector2(60, 30), true);
                var h = rt.gameObject.AddComponent<RingSlotHandler>();
                h.Panel = this;
                h.Index = i;
                _slots.Add(sv);
            }
            // Detail pane.
            var detail = UI.Anchored("Detail", root, new Vector2(1, 1), new Vector2(-200, -380), new Vector2(330, 520));
            UI.Image(detail, UIStyle.Slot, Color.white);
            _detailIcon = UI.Icon(detail, "Icon", "star", new Vector2(0.5f, 1), new Vector2(0, -80), 110);
            _detailName = UI.TextAt(detail, "Name", "", 28, UIStyle.TextDark, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -160), new Vector2(310, 40), true);
            _detailMeta = UI.TextAt(detail, "Meta", "", 19, UIStyle.Brown, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -196), new Vector2(310, 30));
            _detailDesc = UI.TextAt(detail, "Desc", "Select an item.", 21, UIStyle.TextDark, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -290), new Vector2(290, 150));
            _useBtn = UI.Button(detail, "Use", "Use", new Vector2(0.5f, 0), new Vector2(-75, 50), new Vector2(140, 56), UseSelected, UIStyle.ButtonGreen, 24);
            _splitBtn = UI.Button(detail, "Split", "Split", new Vector2(0.5f, 0), new Vector2(75, 50), new Vector2(140, 56), SplitSelected, UIStyle.ButtonNavy, 24);
            UI.TextAt(root, "Help", "Drag to move or merge stacks  •  Shift+Click to split  •  20 slots, up to 20 per stack", 18, UIStyle.TextMuted, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(900, 30));
            _ghost = UI.Anchored("Ghost", root, new Vector2(0, 0), Vector2.zero, new Vector2(80, 80));
            _ghostIcon = UI.Image(_ghost, null, new Color(1, 1, 1, 0.85f), false);
            _ghost.gameObject.SetActive(false);
        }

        public override void OnOpen()
        {
            Session.Ring.Changed -= MarkDirty;
            Session.Ring.Changed += MarkDirty;
            _dirty = true;
        }

        void MarkDirty() => _dirty = true;

        public void Select(int i) { _selected = i; _dirty = true; GameEvents.RaiseUiSound("click"); }

        public void ShiftSplit(int i)
        {
            var s = Session.Ring.Get(i);
            if (s != null && s.Count > 1 && !Session.Ring.Split(i, s.Count / 2)) GameEvents.RaiseNotice("No free slot to split into.", NoticeKind.Warning);
        }

        public void BeginDrag(int i, Vector2 screen)
        {
            var s = Session.Ring.Get(i);
            if (s == null) return;
            DragFrom = i;
            _ghost.gameObject.SetActive(true);
            _ghostIcon.sprite = IconLibrary.ForItem(s.ItemId);
            MoveGhost(screen);
        }

        public void MoveGhost(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, screen, null, out var local);
            _ghost.anchoredPosition = local + Root.rect.size * 0.5f;
            _ghost.SetAsLastSibling();
        }

        public void EndDrag() { DragFrom = -1; _ghost.gameObject.SetActive(false); }

        public void DropOn(int to)
        {
            if (DragFrom >= 0 && DragFrom != to)
            {
                Session.Ring.Move(DragFrom, to);
                _selected = to;
                GameEvents.RaiseUiSound("click");
            }
            EndDrag();
        }

        void UseSelected()
        {
            var s = Session.Ring.Get(_selected);
            if (s == null) return;
            Session.UseItem(s.ItemId);
        }

        void SplitSelected()
        {
            if (_selected >= 0) ShiftSplit(_selected);
        }

        public override void Refresh()
        {
            if (!_dirty) return;
            _dirty = false;
            var ring = Session.Ring;
            int used = ring.Capacity - ring.FreeSlots;
            _usage.text = $"Slots used: {used}/{ring.Capacity}";
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = ring.Get(i);
                var v = _slots[i];
                v.Frame.sprite = i == _selected ? UIStyle.SlotSelected : UIStyle.Slot;
                v.Icon.gameObject.SetActive(s != null);
                v.Count.text = s != null && s.Count > 1 ? s.Count.ToString() : "";
                if (s != null) v.Icon.sprite = IconLibrary.ForItem(s.ItemId);
            }
            var sel = ring.Get(_selected);
            var def = sel != null ? GameData.Item(sel.ItemId) : null;
            _detailIcon.gameObject.SetActive(def != null);
            if (def != null)
            {
                _detailIcon.sprite = IconLibrary.ForItem(def.id);
                _detailName.text = def.displayName;
                int limit = ring.StackLimit(def.id);
                _detailMeta.text = $"{def.rarity} {def.type}  •  {sel.Count}/{limit}  •  {def.value} coins";
                _detailDesc.text = def.description;
            }
            else { _detailName.text = ""; _detailMeta.text = ""; _detailDesc.text = "Select an item to see its details."; }
            _useBtn.gameObject.SetActive(def != null && (def.Type == ItemType.Food || def.Type == ItemType.Consumable));
            _splitBtn.gameObject.SetActive(sel != null && sel.Count > 1);
        }
    }

    public class RingSlotHandler : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        public RingPanel Panel;
        public int Index;

        public void OnPointerClick(PointerEventData e)
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed)) Panel.ShiftSplit(Index);
            else Panel.Select(Index);
        }
        public void OnBeginDrag(PointerEventData e) => Panel.BeginDrag(Index, e.position);
        public void OnDrag(PointerEventData e) => Panel.MoveGhost(e.position);
        public void OnEndDrag(PointerEventData e) => Panel.EndDrag();
        public void OnDrop(PointerEventData e) => Panel.DropOn(Index);
    }

    // ====================================================================== Journal

    public class JournalPanel : UIPanel
    {
        RectTransform _list;
        Text _detail;
        int _lastHash;

        protected override void Build(RectTransform root)
        {
            _list = UI.Anchored("List", root, new Vector2(0, 1), new Vector2(250, -400), new Vector2(420, 620));
            UI.Image(_list, UIStyle.Slot, Color.white);
            var right = UI.Anchored("Detail", root, new Vector2(1, 1), new Vector2(-320, -400), new Vector2(580, 620));
            UI.Image(right, UIStyle.Slot, Color.white);
            _detail = UI.TextAt(right, "Text", "", 24, UIStyle.TextDark, TextAnchor.UpperLeft, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(530, 580));
        }

        public override void OnOpen() => _lastHash = 0;

        public override void Refresh()
        {
            int hash = 17;
            var t = Session.Quests.Tracked;
            hash = hash * 31 + (t != null ? t.Def.id.GetHashCode() : 0);
            foreach (var q in Session.Quests.All)
            {
                hash = hash * 31 + (int)q.State;
                foreach (var c in q.Counts) hash = hash * 31 + c;
            }
            if (hash == _lastHash) return;
            _lastHash = hash;

            foreach (Transform c in _list) Destroy(c.gameObject);
            int row = 0;
            // Open quests first (click to track), then quests on offer, then a few finished ones.
            foreach (var pass in new[] { 0, 1, 2 })
                foreach (var q in Session.Quests.All)
                {
                    bool show = pass == 0 ? q.IsOpen : pass == 1 ? q.State == QuestState.Available && !q.Def.hidden : q.State == QuestState.Completed && !q.Def.repeatable;
                    if (!show || row >= 9) continue;
                    var r = UI.Anchored("Quest", _list, new Vector2(0.5f, 1), new Vector2(0, -38 - row * 66), new Vector2(392, 60));
                    bool tracked = t == q;
                    UI.Image(r, UIStyle.Slot, tracked ? new Color(1f, 0.93f, 0.7f) : new Color(1, 1, 1, 0.75f));
                    string badge = q.State == QuestState.Completed ? "<color=#4E8F35>Done</color>" : q.State == QuestState.ReadyToTurnIn ? "<color=#C8641E>Return</color>" : q.State == QuestState.Available ? "<color=#B8861E>New!</color>" : "<color=#2E5E9A>Active</color>";
                    UI.TextAt(r, "T", $"<b>{q.Def.title}</b>\n<size=16>{badge} · {q.Def.category}</size>", 20, UIStyle.TextDark, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(6, 0), new Vector2(370, 56));
                    if (q.IsOpen)
                    {
                        string id = q.Def.id;
                        var b = r.gameObject.AddComponent<Button>();
                        b.onClick.AddListener(() => { Session.Quests.TrackedId = id; _lastHash = 0; GameEvents.RaiseUiSound("target"); });
                    }
                    row++;
                }
            if (row == 0) UI.TextAt(_list, "Empty", "No quests yet. Talk to Master Rowan at the fountain!", 22, UIStyle.TextMuted, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(380, 120));

            var d = new StringBuilder();
            if (t == null)
            {
                bool offers = false;
                foreach (var q in Session.Quests.All) if (q.State == QuestState.Available && !q.Def.hidden) offers = true;
                d.Append(offers ? "<b>New quests are waiting!</b>\n\nLook for a yellow <b>!</b> above someone's head." : "<b>All current quests complete!</b>\n\nCalm creatures and gather materials to prepare for your next rank.");
            }
            else
            {
                d.Append("<size=30><b>").Append(t.Def.title).Append("</b></size>\n<i>").Append(t.Def.summary).Append("</i>\n\n<b>Objectives</b>\n");
                for (int i = 0; i < t.Def.objectives.Length; i++)
                {
                    var o = t.Def.objectives[i];
                    bool done = t.Counts[i] >= o.count;
                    string unit = o.Type == ObjectiveType.Explore && o.count > 1 ? "%" : "";
                    d.Append(done ? "<color=#4E8F35>• " : "• ").Append(o.text).Append($"  ({t.Counts[i]}{unit}/{o.count}{unit})").Append(done ? " - done</color>" : "").Append('\n');
                }
                if (t.State == QuestState.ReadyToTurnIn)
                {
                    string who = GameData.Npcs.TryGetValue(t.Def.turnInNpc, out var n) ? n.displayName : t.Def.turnInNpc;
                    d.Append("\n<color=#C8641E><b>Return to ").Append(who).Append(" for your reward!</b></color>\n");
                }
                d.Append("\n<b>Rewards</b>\n");
                if (t.Def.rewardXp > 0) d.Append("• ").Append(t.Def.rewardXp).Append(" XP\n");
                if (t.Def.rewardCoins > 0) d.Append("• ").Append(t.Def.rewardCoins).Append(" Coins\n");
                foreach (var r in t.Def.rewardItems) d.Append("• ").Append(r.count).Append("x ").Append(GameData.Item(r.item)?.displayName ?? r.item).Append('\n');
                if (t.Def.rewardBond > 0) d.Append("• Bond +").Append(t.Def.rewardBond).Append('\n');
                if (t.Def.rewardResearch > 0) d.Append("• ").Append(t.Def.rewardResearch).Append(" Research Points\n");
                d.Append("\n<size=18><i>Click a quest on the left to track it.</i></size>");
            }
            _detail.text = d.ToString();
        }
    }

    // ====================================================================== Map

    public class MapPanel : UIPanel
    {
        RawImage _image, _fog;
        RenderTexture _rt;
        Camera _cam;
        RectTransform _area, _player, _pin;
        Text _legend, _title;
        readonly List<(RectTransform rt, Vector3 world)> _markers = new List<(RectTransform, Vector3)>();
        float _ortho = MotherIslandLayout.MapOrtho;
        Vector3 _center = MotherIslandLayout.MapCenter;
        string _zone;
        /// <summary>Extra Mother Island markers that come and go (an open rift fissure).</summary>
        public static System.Func<IEnumerable<(string label, Vector3 pos)>> DynamicMarkers;

        protected override void Build(RectTransform root)
        {
            _area = UI.Anchored("Area", root, new Vector2(0, 1), new Vector2(420, -470), new Vector2(760, 760));
            UI.Image(_area, UIStyle.Slot, Color.white);
            _image = UI.Fill("Map", _area, 10).gameObject.AddComponent<RawImage>();
            _image.raycastTarget = false;
            _fog = UI.Fill("Fog", _area, 10).gameObject.AddComponent<RawImage>();
            _fog.raycastTarget = false;
            _rt = new RenderTexture(1024, 1024, 24) { name = "MapRT", antiAliasing = 2 };
            _image.texture = _rt;
            var go = new GameObject("MapCamera");
            _cam = go.AddComponent<Camera>();
            _cam.orthographic = true;
            _cam.targetTexture = _rt;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = ColorUtil.Hex("#6FA3E0");
            _cam.cullingMask = ~((1 << 5) | (1 << 11) | (1 << 12) | (1 << 13) | (1 << 15));
            _cam.farClipPlane = 260f;
            var data = _cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = true;
            _cam.enabled = false;

            _player = UI.Anchored("Player", _area, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40));
            UI.Image(_player, TextureFactory.GetCachedSprite("ui_arrow") ?? IconLibrary.Get("player"), Color.white, false);
            _pin = UI.Anchored("Pin", _area, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40));
            UI.Image(_pin, IconLibrary.Get("pin"), Color.white, false).preserveAspect = true;

            var legend = UI.Anchored("Legend", root, new Vector2(1, 1), new Vector2(-225, -470), new Vector2(400, 760));
            UI.Image(legend, UIStyle.Slot, Color.white);
            _legend = UI.TextAt(legend, "Text", "", 21, UIStyle.TextDark, TextAnchor.UpperLeft, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360, 720));
        }

        int _renderFrames;

        public override void OnOpen()
        {
            Rebuild();
            _cam.orthographicSize = _ortho;
            _cam.transform.SetPositionAndRotation(_center + Vector3.up * 150f, Quaternion.Euler(90, 0, 0));
            // Let the map camera render for a couple of frames, then switch it off again.
            _cam.enabled = true;
            _renderFrames = 3;
        }

        void Rebuild()
        {
            _zone = Session.ZoneId;
            var header = Root.Find("Header/Title")?.GetComponentInChildren<Text>();
            if (header != null) header.text = Session.CurrentIsle != null ? Session.CurrentIsle.Def.displayName : "Mother Island";
            foreach (var m in _markers) if (m.rt != null) Destroy(m.rt.gameObject);
            _markers.Clear();
            var sb = new StringBuilder();
            var isle = Session.CurrentIsle;
            if (isle == null)
            {
                _center = MotherIslandLayout.MapCenter;
                _ortho = MotherIslandLayout.MapOrtho;
                foreach (var m in MotherIslandLayout.MapMarkers) AddMarker(m.label, m.pos);
                if (DynamicMarkers != null) foreach (var d in DynamicMarkers()) AddMarker(d.label, d.pos, true);
                sb.Append("<b><size=26>Mother Island</size></b>\n<i>Heart of the Lost Isles</i>\n\n<b>Places</b>\n");
                foreach (var m in MotherIslandLayout.MapMarkers) sb.Append("• ").Append(m.label).Append('\n');
                sb.Append('\n');
                sb.Append("<b>Dragon's Head Isles</b>\n");
                foreach (var def in GameData.IsleOrder)
                {
                    bool known = Session.HasDiscovered(def.id);
                    var block = Session.Zones.CanTravel(def.id, Session.Progress.Rank, q => Session.Quests.Get(q)?.State == QuestState.Completed);
                    string state = known ? "<color=#2E7A2A>discovered</color>" : block == TravelBlock.None ? "<color=#2E5E9A>portal awake</color>" : "<color=#8A7660>rank " + def.minRank + "</color>";
                    sb.Append("• ").Append(known || block == TravelBlock.None ? def.displayName : "???").Append(" — ").Append(state).Append('\n');
                }
            }
            else
            {
                var b = isle.Shape.LocalBounds();
                _center = isle.Shape.Origin + new Vector3((b.x + b.z) * 0.5f, 0, (b.y + b.w) * 0.5f);
                _ortho = Mathf.Max(b.z - b.x, b.w - b.y) * 0.56f;
                AddMarker("Portal home", isle.ReturnPortal.Root.transform.position);
                foreach (var p in isle.Def.points) if (!string.IsNullOrEmpty(p.label)) AddMarker(p.label, isle.Shape.LocalToWorld(p.x, p.z));
                foreach (var a in isle.Def.areas) AddMarker(a.displayName, isle.Shape.LocalToWorld(a.x, a.z), true);
                sb.Append("<b><size=26>").Append(isle.Def.displayName).Append("</size></b>\n<i>").Append(isle.Def.subtitle).Append("</i>\n");
                sb.Append("Rank band ").Append(isle.Def.rankBand).Append("\n\n<b>Areas</b>\n");
                foreach (var a in isle.Def.areas)
                {
                    bool open = Session.IsAreaUnlocked(a);
                    sb.Append("• ").Append(a.displayName).Append("  <size=17>rank ").Append(a.rank).Append("</size> ").Append(open ? "" : "<color=#8A5A30>(closed)</color>").Append('\n');
                }
                sb.Append("\nExplored: <b>").Append(Mathf.FloorToInt(Session.Fog.ExploredFraction(isle.Def.id) * 100f)).Append("%</b>\n");
            }
            sb.Append("\n<size=18><color=#C8322B>Red pin</color> = current quest\n<color=#B8861E>Arrow</color> = you</size>");
            _legend.text = sb.ToString();
            _player.SetAsLastSibling();
            _pin.SetAsLastSibling();
        }

        void AddMarker(string label, Vector3 world, bool area = false)
        {
            var rt = UI.Anchored("Marker", _area, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(area ? 210 : 230, area ? 34 : 40));
            UI.Image(rt, UIStyle.Pill, area ? new Color(0.85f, 0.95f, 0.85f, 0.85f) : new Color(1, 1, 1, 0.92f));
            UI.Text(rt, "T", label, area ? 17 : 19, UIStyle.TextLight, TextAnchor.MiddleCenter, true, true);
            _markers.Add((rt, world));
        }

        Vector2 ToMap(Vector3 w)
        {
            float half = (_area.rect.width - 20f) * 0.5f;
            return new Vector2(w.x - _center.x, w.z - _center.z) / _ortho * half;
        }

        public override void Refresh()
        {
            if (_renderFrames > 0 && --_renderFrames == 0) _cam.enabled = false;
            if (Session.Player == null) return;
            var fogView = Session.GetComponent<FogOfWarPresenter>();
            bool fog = Session.CurrentIsle != null && fogView != null && fogView.Grid != null;
            _fog.gameObject.SetActive(fog);
            if (fog)
            {
                var g = fogView.Grid;
                float w = g.W * g.Cell, h = g.H * g.Cell;
                _fog.texture = fogView.MapOverlay;
                _fog.uvRect = new Rect((_center.x - _ortho - g.MinX) / w, (_center.z - _ortho - g.MinZ) / h, _ortho * 2f / w, _ortho * 2f / h);
            }
            foreach (var m in _markers)
            {
                // Map markers appear only once their spot has been explored.
                bool seen = !fog || Session.Fog.IsRevealed(Session.ZoneId, m.world.x, m.world.z);
                m.rt.gameObject.SetActive(seen);
                m.rt.anchoredPosition = ToMap(m.world) + new Vector2(0, 26);
            }
            _player.anchoredPosition = ToMap(Session.Player.transform.position);
            _player.localRotation = Quaternion.Euler(0, 0, -Session.Player.transform.eulerAngles.y);
            var q = Session.QuestTargetPosition();
            _pin.gameObject.SetActive(q.HasValue);
            if (q.HasValue) _pin.anchoredPosition = ToMap(q.Value) + new Vector2(0, 18 + Mathf.Sin(Time.unscaledTime * 4f) * 5f);
            _player.SetAsLastSibling();
        }
    }

    // ====================================================================== Portal

    /// <summary>The Waystone / Portal Terrace: pick an isle. Locked isles say what they need.</summary>
    public class PortalPanel : UIPanel
    {
        RectTransform _list;
        Text _note;
        int _lastHash = -1;

        protected override void Build(RectTransform root)
        {
            UI.TextAt(root, "Intro", "Step through to the Dragon's Head Isles. Isles wake up as you and your dragon grow.", 22, UIStyle.Brown, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -112), new Vector2(980, 30));
            _list = UI.Anchored("List", root, new Vector2(0.5f, 1), new Vector2(0, -470), new Vector2(980, 640));
            UI.Image(_list, UIStyle.Slot, Color.white);
            _note = UI.TextAt(root, "Note", "", 18, UIStyle.TextMuted, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(900, 26));
        }

        public override void OnOpen() => _lastHash = -1;

        public override void Refresh()
        {
            int hash = (int)Session.Progress.Rank * 31 + (Session.Zones.ExplorerMode ? 7 : 0) + Session.Zones.Discovered.Count * 101;
            foreach (var q in Session.Quests.All) hash = hash * 17 + (int)q.State;
            if (hash == _lastHash) return;
            _lastHash = hash;
            foreach (Transform c in _list) Destroy(c.gameObject);
            int row = 0;
            foreach (var def in GameData.IsleOrder)
            {
                var block = Session.Zones.CanTravel(def.id, Session.Progress.Rank, q => Session.Quests.Get(q)?.State == QuestState.Completed);
                bool open = block == TravelBlock.None;
                bool known = Session.HasDiscovered(def.id);
                int col = row % 2, line = row / 2;
                var r = UI.Anchored("Isle", _list, new Vector2(0.5f, 1), new Vector2(col == 0 ? -240 : 240, -64 - line * 140), new Vector2(460, 124));
                UI.Image(r, UIStyle.Slot, open ? Color.white : new Color(0.85f, 0.85f, 0.85f, 0.9f));
                UI.Icon(r, "Icon", def.element, new Vector2(0, 0.5f), new Vector2(54, 10), 70);
                UI.TextAt(r, "Name", open || known ? def.displayName : "??? (" + def.element + ")", 24, UIStyle.TextDark, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(250, -28), new Vector2(300, 32), true);
                string sub = "Rank " + def.rankBand + (known ? "  •  discovered" : "");
                if (!open) sub = ZoneService.BlockMessage(block, def);
                UI.TextAt(r, "Sub", sub, 17, open ? UIStyle.Brown : ColorUtil.Hex("#8A5A30"), TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(250, -72), new Vector2(300, 52));
                string id = def.id;
                if (open && Session.ZoneId != id)
                    UI.Button(r, "Go", "Travel", new Vector2(1, 0.5f), new Vector2(-62, -28), new Vector2(104, 48), () => { UiRoot.Panels.CloseAll(); Session.Travel(id); }, UIStyle.ButtonGreen, 22);
                row++;
            }
            _note.text = Session.Zones.ExplorerMode ? "Explorer mode (testing) is on: every isle is open." : "Isles open at their rank. Calm each isle's guardian to earn your next rank.";
        }
    }

    // ====================================================================== Rank

    public class RankPanel : UIPanel
    {
        readonly List<Image> _ladder = new List<Image>();
        readonly List<Text> _ladderText = new List<Text>();
        Text _reqs, _dragonInfo, _note;
        Button _promote;
        int _lastHash;

        protected override void Build(RectTransform root)
        {
            var ranks = new[] { "F", "E", "D", "C", "B", "A", "S", "SS", "SSS", "L" };
            for (int i = 0; i < ranks.Length; i++)
            {
                var b = UI.Panel("Rank" + i, root, new Vector2(0.5f, 1), new Vector2(-405 + i * 90, -140), new Vector2(76, 76), UIStyle.CircleGold, Color.white, false);
                _ladder.Add(b);
                _ladderText.Add(UI.Text(b.transform, "T", ranks[i], ranks[i].Length > 2 ? 22 : 32, UIStyle.TextDark, TextAnchor.MiddleCenter, true));
            }
            UI.TextAt(root, "RideNote", "Riding & flying unlock at rank S", 18, UIStyle.TextMuted, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(135, -196), new Vector2(400, 26));
            var left = UI.Anchored("Reqs", root, new Vector2(0, 1), new Vector2(300, -470), new Vector2(540, 470));
            UI.Image(left, UIStyle.Slot, Color.white);
            _reqs = UI.TextAt(left, "Text", "", 23, UIStyle.TextDark, TextAnchor.UpperLeft, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500, 440));
            var right = UI.Anchored("Dragon", root, new Vector2(1, 1), new Vector2(-250, -470), new Vector2(440, 470));
            UI.Image(right, UIStyle.Slot, Color.white);
            _dragonInfo = UI.TextAt(right, "Text", "", 22, UIStyle.TextDark, TextAnchor.UpperLeft, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400, 440));
            _promote = UI.Button(root, "Promote", "Promote to next rank", new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(380, 66), () => Session.TryPromote(), UIStyle.ButtonGold, 26);
            _note = UI.TextAt(root, "Note", "", 18, UIStyle.TextMuted, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(940, 30));
        }

        public override void Refresh()
        {
            var p = Session.Progress;
            var lines = p.Requirements(Session.Ring, id => GameData.Item(id)?.displayName ?? id);
            int hash = (int)p.Rank * 1000 + p.Xp;
            foreach (var l in lines) hash = hash * 31 + l.Current;
            if (hash == _lastHash) return;
            _lastHash = hash;
            for (int i = 0; i < _ladder.Count; i++)
            {
                bool current = i == (int)p.Rank, past = i < (int)p.Rank;
                _ladder[i].color = current ? Color.white : past ? new Color(0.85f, 1f, 0.85f) : new Color(0.55f, 0.55f, 0.6f, 0.9f);
                _ladder[i].transform.localScale = Vector3.one * (current ? 1.18f : 1f);
            }
            var sb = new StringBuilder();
            sb.Append("<size=28><b>Rank ").Append(GameData.RankLabel(p.Rank)).Append(" to ").Append(p.Rank < Rank.Legendary ? GameData.RankLabel(p.Rank + 1) : "-").Append("</b></size>\n\n");
            bool guardianLocked = false;
            foreach (var l in lines)
            {
                string mark = l.Met ? "<color=#3E8A3A>[x]</color>" : l.Unavailable ? "<color=#8A7660>[locked]</color>" : "<color=#C8322B>[ ]</color>";
                sb.Append(mark).Append(' ').Append(l.Label);
                if (l.Required > 1) sb.Append($"  <b>{Mathf.Min(l.Current, l.Required)}/{l.Required}</b>");
                sb.Append('\n');
                if (l.Unavailable) guardianLocked = true;
            }
            _reqs.text = sb.ToString();
            bool can = p.CanPromote(Session.Ring);
            _promote.interactable = can;
            _promote.GetComponent<Image>().sprite = can ? UIStyle.ButtonGold : UIStyle.ButtonDisabled;
            _note.text = guardianLocked ? "The Forest Isle guardian encounter is planned for a later milestone, so rank E can't be reached in this build yet." : (p.CurrentDef?.unlockText ?? "");

            var def = GameData.Dragons[Session.StarterElement];
            var skill = GameData.Ability(def.skillAbility);
            var ds = new StringBuilder();
            ds.Append("<size=28><b>").Append(Session.DragonName).Append("</b></size>\n").Append(def.title).Append(" • ").Append(def.personality).Append("\n\n");
            ds.Append("<b>Special move:</b> ").Append(skill.displayName).Append("\n<size=19>").Append(skill.description).Append("</size>\n\n");
            ds.Append("<b>Bond:</b> ").Append(Mathf.RoundToInt(Session.Bond)).Append("/100\n\n");
            ds.Append("<b>Strong against</b> <size=17>[PROPOSED]</size>\n");
            var strong = new List<string>(); var weak = new List<string>();
            foreach (var e in GameData.StarterElements)
            {
                float m = GameData.Matrix.Get(Session.StarterElement, e);
                if (m > 1.05f) strong.Add(GameData.Element(e).displayName);
                float r = GameData.Matrix.Get(e, Session.StarterElement);
                if (r > 1.05f) weak.Add(GameData.Element(e).displayName);
            }
            ds.Append(strong.Count > 0 ? string.Join(", ", strong) : "-").Append("\n<b>Careful against</b>\n").Append(weak.Count > 0 ? string.Join(", ", weak) : "-");
            _dragonInfo.text = ds.ToString();
        }
    }

    // ====================================================================== Shop

    public class ShopPanel : UIPanel
    {
        RectTransform _buyList, _sellList;
        Text _coins;
        int _lastHash = -1;
        ShopDef _shop;

        Text _keeper, _title;

        /// <summary>The shop currently shown.</summary>
        public ShopDef Shop => _shop;

        /// <summary>Which shop the panel shows (shops.json / isle files).</summary>
        public void SetShop(string id)
        {
            if (!GameData.Shops.TryGetValue(id ?? "", out var shop) || shop == _shop) return;
            _shop = shop;
            _lastHash = -1;
            string keeper = GameData.Npcs.TryGetValue(shop.keeper ?? "", out var n) ? n.displayName : shop.displayName;
            _keeper.text = keeper + ": \"Welcome! Take a look around.\"";
            var title = Root.Find("Header/Title")?.GetComponentInChildren<Text>();
            if (title != null) title.text = shop.displayName;
            var icon = Root.Find("Header/Icon")?.GetComponent<Image>();
            if (icon != null) icon.sprite = IconLibrary.Get(string.IsNullOrEmpty(shop.element) || shop.element == "Neutral" ? "shop" : shop.element);
        }

        protected override void Build(RectTransform root)
        {
            _shop = GameData.Shops["forest_shop"];
            _keeper = UI.TextAt(root, "Keeper", "Fern: \"Welcome! Treats for your dragon, tonics for you!\"", 22, UIStyle.Brown, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -112), new Vector2(900, 30));
            UI.TextAt(root, "BuyTitle", "<b>Buy</b>", 28, UIStyle.TextDark, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(160, -160), new Vector2(240, 40), true);
            UI.TextAt(root, "SellTitle", "<b>Sell from your Ring</b>", 28, UIStyle.TextDark, TextAnchor.MiddleLeft, new Vector2(1, 1), new Vector2(-290, -160), new Vector2(460, 40), true);
            _buyList = UI.Anchored("Buy", root, new Vector2(0, 1), new Vector2(270, -420), new Vector2(460, 460));
            UI.Image(_buyList, UIStyle.Slot, Color.white);
            _sellList = UI.Anchored("Sell", root, new Vector2(1, 1), new Vector2(-270, -420), new Vector2(460, 460));
            UI.Image(_sellList, UIStyle.Slot, Color.white);
            var coinPill = UI.Panel("Coins", root, new Vector2(0.5f, 0), new Vector2(0, 60), new Vector2(300, 56), UIStyle.Pill, Color.white, false);
            UI.Icon(coinPill.transform, "Coin", "coin", new Vector2(0, 0.5f), new Vector2(34, 0), 40);
            _coins = UI.TextAt(coinPill.transform, "T", "", 26, UIStyle.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(20, 0), new Vector2(220, 46), true, true);
            UI.TextAt(root, "Note", "Currency name and prices are placeholders [PROPOSED]", 16, UIStyle.TextMuted, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(700, 24));
        }

        public override void Refresh()
        {
            int hash = Session.Coins;
            for (int i = 0; i < Session.Ring.Capacity; i++) { var s = Session.Ring.Get(i); hash = hash * 31 + (s == null ? 0 : s.ItemId.GetHashCode() + s.Count); }
            if (hash == _lastHash) return;
            _lastHash = hash;
            _coins.text = Session.Coins + " Coins";
            foreach (Transform c in _buyList) Destroy(c.gameObject);
            foreach (Transform c in _sellList) Destroy(c.gameObject);
            int row = 0;
            foreach (var entry in _shop.stock)
            {
                var def = GameData.Item(entry.item);
                var r = Row(_buyList, row++, def, entry.price + " coins");
                string id = entry.item; int price = entry.price;
                UI.Button(r, "Buy", "Buy", new Vector2(1, 0.5f), new Vector2(-62, 0), new Vector2(104, 50), () => { Session.Buy(id, price); _lastHash = -1; }, Session.Coins >= price ? UIStyle.ButtonGreen : UIStyle.ButtonDisabled, 22);
            }
            row = 0;
            for (int i = 0; i < Session.Ring.Capacity && row < 6; i++)
            {
                var s = Session.Ring.Get(i);
                if (s == null) continue;
                var def = GameData.Item(s.ItemId);
                if (def == null || def.Type == ItemType.Quest) continue;
                int price = Mathf.Max(1, Mathf.RoundToInt(def.value * _shop.sellRate));
                var r = Row(_sellList, row++, def, $"x{s.Count}  •  {price} each");
                int slot = i;
                UI.Button(r, "Sell", "Sell 1", new Vector2(1, 0.5f), new Vector2(-62, 0), new Vector2(104, 50), () => { Session.SellSlot(slot, _shop.sellRate); _lastHash = -1; }, UIStyle.ButtonNavy, 20);
            }
            if (row == 0) UI.TextAt(_sellList, "Empty", "Nothing to sell yet.\nGather flowers and herbs in the Mossy Glade!", 22, UIStyle.TextMuted, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420, 120));
        }

        RectTransform Row(RectTransform list, int row, ItemDef def, string sub)
        {
            var r = UI.Anchored("Row", list, new Vector2(0.5f, 1), new Vector2(0, -44 - row * 74), new Vector2(430, 68));
            UI.Image(r, UIStyle.Slot, new Color(1, 1, 1, 0.8f));
            UI.Icon(r, "Icon", def.icon, new Vector2(0, 0.5f), new Vector2(38, 0), 52);
            UI.TextAt(r, "Name", def.displayName, 22, UIStyle.TextDark, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(190, 12), new Vector2(240, 30), true);
            UI.TextAt(r, "Sub", sub, 17, UIStyle.Brown, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(190, -14), new Vector2(240, 26));
            return r;
        }
    }

    // ====================================================================== Academy

    public class AcademyPanel : UIPanel
    {
        Text _research, _tips;
        Button _study;
        int _lastHash = -1;

        protected override void Build(RectTransform root)
        {
            UI.TextAt(root, "Teacher", "Professor Lumi: \"Every great tamer is also a great student!\"", 22, UIStyle.Brown, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -112), new Vector2(980, 30));
            var left = UI.Anchored("Research", root, new Vector2(0, 1), new Vector2(290, -440), new Vector2(520, 520));
            UI.Image(left, UIStyle.Slot, Color.white);
            _research = UI.TextAt(left, "Text", "", 23, UIStyle.TextDark, TextAnchor.UpperLeft, new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(480, 440));
            _study = UI.Button(left, "Study", "Study Forest Studies I", new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(380, 62), () => { Session.TryResearch("forest_basics"); _lastHash = -1; }, UIStyle.ButtonGold, 24);
            var right = UI.Anchored("Tips", root, new Vector2(1, 1), new Vector2(-280, -440), new Vector2(500, 520));
            UI.Image(right, UIStyle.Slot, Color.white);
            _tips = UI.TextAt(right, "Text", "", 21, UIStyle.TextDark, TextAnchor.UpperLeft, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460, 490));
        }

        public override void Refresh()
        {
            var def = GameData.Research["forest_basics"];
            bool done = Session.Progress.HasResearch(def.id);
            int hash = done ? 1 : 0;
            foreach (var c in def.cost) hash = hash * 31 + Session.Ring.Count(c.item);
            if (hash == _lastHash) return;
            _lastHash = hash;
            var sb = new StringBuilder();
            sb.Append("<size=28><b>").Append(def.displayName).Append("</b></size>\n<i>").Append(def.description).Append("</i>\n\n");
            if (done) sb.Append("<color=#3E8A3A><b>Completed!</b></color>\n");
            else
            {
                sb.Append("<b>Materials needed</b>\n");
                foreach (var c in def.cost)
                {
                    int have = Session.Ring.Count(c.item);
                    string name = GameData.Item(c.item)?.displayName ?? c.item;
                    sb.Append(have >= c.count ? "<color=#3E8A3A>[x]</color> " : "<color=#C8322B>[ ]</color> ").Append(name).Append($"  <b>{Mathf.Min(have, c.count)}/{c.count}</b>\n");
                }
                sb.Append("\nReward: ").Append(def.xpReward).Append(" XP");
            }
            _research.text = sb.ToString();
            bool can = !done && Session.Ring.HasAll(def.cost);
            _study.interactable = can;
            _study.GetComponent<Image>().sprite = can ? UIStyle.ButtonGold : UIStyle.ButtonDisabled;
            _study.gameObject.SetActive(!done);

            var t = new StringBuilder();
            t.Append("<b>Tamer tips</b>\n\n");
            t.Append("• Click a creature, then press <b>1</b> for your dragon's special move and <b>2</b> for Spark Bolt.\n\n");
            t.Append("• When a glowing circle appears under a creature, step out of it!\n\n");
            t.Append("• Press <b>3</b> for Healing Bloom — it heals you and your dragon.\n\n");
            t.Append("• Feed your dragon treats with <b>F</b> to grow your bond.\n\n");
            t.Append("• Ten wins against creatures of your own rank, plus XP, materials and research, earn a promotion.");
            _tips.text = t.ToString();
        }
    }

    // ====================================================================== Settings

    public class SettingsPanel : UIPanel
    {
        readonly List<(Slider s, System.Func<float> get, System.Action<float> set)> _sliders = new List<(Slider, System.Func<float>, System.Action<float>)>();
        Text _subs, _touch, _scale, _explorer, _saveStatus;

        protected override void Build(RectTransform root)
        {
            float y = -130;
            AddSlider(root, "Master volume", ref y, () => Session.Settings.master, v => Session.Settings.master = v);
            AddSlider(root, "Music", ref y, () => Session.Settings.music, v => Session.Settings.music = v);
            AddSlider(root, "Sound effects", ref y, () => Session.Settings.sfx, v => Session.Settings.sfx = v);
            AddSlider(root, "Voices", ref y, () => Session.Settings.voice, v => Session.Settings.voice = v);
            AddSlider(root, "Ambience", ref y, () => Session.Settings.ambience, v => Session.Settings.ambience = v);
            _subs = Toggle(root, ref y, () =>
            {
                Session.Settings.subtitles = !Session.Settings.subtitles;
            });
            _touch = Toggle(root, ref y, () =>
            {
                var s = Session.Settings;
                s.touchControls = s.touchControls == "Auto" ? "On" : s.touchControls == "On" ? "Off" : "Auto";
            });
            _scale = Toggle(root, ref y, () =>
            {
                Session.Settings.showScaleChart = !Session.Settings.showScaleChart;
                if (Session.Island.ScaleChart != null) Session.Island.ScaleChart.SetActive(Session.Settings.showScaleChart);
            });
            _explorer = Toggle(root, ref y, () => Session.SetExplorerMode(!Session.Settings.explorerMode));
            UI.Button(root, "Save", "Save Game", new Vector2(0.5f, 0), new Vector2(-280, 70), new Vector2(250, 62), () =>
            {
                bool ok = Session.SaveNow();
                _saveStatus.text = ok ? "Game saved!" : "Save failed: " + Session.Saves.LastError;
            }, UIStyle.ButtonGreen, 24);
            UI.Button(root, "Title", "Title Screen", new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(250, 62), () => GameBootstrap.Instance.ReturnToTitle(), UIStyle.ButtonNavy, 24);
            UI.Button(root, "Quit", "Quit Game", new Vector2(0.5f, 0), new Vector2(280, 70), new Vector2(250, 62), () => { Session.SaveNow(); Application.Quit(); }, UIStyle.ButtonNavy, 24);
            _saveStatus = UI.TextAt(root, "Status", "", 20, UIStyle.Brown, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 130), new Vector2(700, 30));
        }

        void AddSlider(RectTransform root, string label, ref float y, System.Func<float> get, System.Action<float> set)
        {
            UI.TextAt(root, label, label, 24, UIStyle.TextDark, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(230, y), new Vector2(300, 40), true);
            var slider = MakeSlider(root, new Vector2(0, 1), new Vector2(600, y), new Vector2(420, 34));
            slider.value = get();
            slider.onValueChanged.AddListener(v => { set(v); Session.Saves.SaveSettings(Session.Settings); });
            _sliders.Add((slider, get, set));
            y -= 64;
        }

        Text Toggle(RectTransform root, ref float y, UnityEngine.Events.UnityAction onClick)
        {
            var b = UI.Button(root, "Toggle", "", new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(640, 54), () => { onClick(); Session.Saves.SaveSettings(Session.Settings); }, UIStyle.ButtonNavy, 22);
            var t = UI.Text(b.transform, "Label", "", 22, UIStyle.TextLight, TextAnchor.MiddleCenter, true);
            y -= 66;
            return t;
        }

        public static Slider MakeSlider(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var rt = UI.Anchored("Slider", parent, anchor, pos, size);
            var bg = UI.Fill("Background", rt, 6);
            UI.Image(bg, UIStyle.BarBack, Color.white);
            var fillArea = UI.Fill("Fill Area", rt, 8);
            var fill = UI.Fill("Fill", fillArea);
            UI.Image(fill, UIStyle.BarFill, UIStyle.Gold);
            var handleArea = UI.Fill("Handle Slide Area", rt);
            handleArea.offsetMin = new Vector2(14, 0);
            handleArea.offsetMax = new Vector2(-14, 0);
            var handle = UI.Rect("Handle", handleArea, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36, 8));
            var hImg = UI.Image(handle, UIStyle.CircleGold, Color.white, false, true);
            var s = rt.gameObject.AddComponent<Slider>();
            s.fillRect = fill;
            s.handleRect = handle;
            s.targetGraphic = hImg;
            s.direction = Slider.Direction.LeftToRight;
            s.minValue = 0f;
            s.maxValue = 1f;
            return s;
        }

        public override void OnOpen()
        {
            foreach (var x in _sliders) x.s.SetValueWithoutNotify(x.get());
            _saveStatus.text = "";
        }

        public override void Refresh()
        {
            var st = Session.Settings;
            _subs.text = "Subtitles & sound captions: " + (st.subtitles ? "On" : "Off");
            _touch.text = "Touch controls: " + st.touchControls;
            _scale.text = "Scale reference chart (F1): " + (st.showScaleChart ? "Shown" : "Hidden");
            _explorer.text = "Explorer mode (testing — opens every isle): " + (st.explorerMode ? "On" : "Off");
        }
    }
}
