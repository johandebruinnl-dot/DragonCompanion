using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DragonCompanion
{
    public enum PanelId { None, Ring, Journal, Map, Rank, Shop, Academy, Settings, Portal, Bank, Auction, Research }

    /// <summary>
    /// Root canvas with layered containers (world labels, HUD, panels, dialogue, touch controls, overlays).
    /// Uses a 1920×1080 reference with a Canvas Scaler and a safe-area container so it adapts to phones.
    /// </summary>
    public class UIRoot : MonoBehaviour
    {
        public Canvas Canvas { get; private set; }
        public RectTransform Safe { get; private set; }
        public RectTransform WorldLayer { get; private set; }
        public RectTransform HudLayer { get; private set; }
        public RectTransform PanelLayer { get; private set; }
        public RectTransform DialogueLayer { get; private set; }
        public RectTransform TouchLayer { get; private set; }
        public RectTransform ScreenLayer { get; private set; }
        public RectTransform OverlayLayer { get; private set; }

        public HudController Hud { get; private set; }
        public DialogueUI DialogueUi { get; private set; }
        public WorldUI World { get; private set; }
        public PanelManager Panels { get; private set; }
        public TouchControls Touch { get; private set; }
        public ScreenFader Fader { get; private set; }
        public Toasts Toasts { get; private set; }
        public bool ModalScreenOpen { get; set; }

        Rect _lastSafe;

        public static UIRoot Create()
        {
            UIStyle.Init();
            var go = new GameObject("UIRoot");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();

            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                var module = es.AddComponent<InputSystemUIInputModule>();
                module.AssignDefaultActions();
            }

            var root = go.AddComponent<UIRoot>();
            root.Canvas = canvas;
            var full = (RectTransform)go.transform;
            root.WorldLayer = UI.Fill("WorldLayer", full);
            root.Safe = UI.Fill("SafeArea", full);
            root.HudLayer = UI.Fill("HudLayer", root.Safe);
            root.DialogueLayer = UI.Fill("DialogueLayer", root.Safe);
            root.TouchLayer = UI.Fill("TouchLayer", root.Safe);
            root.PanelLayer = UI.Fill("PanelLayer", root.Safe);
            root.ScreenLayer = UI.Fill("ScreenLayer", full);
            root.OverlayLayer = UI.Fill("OverlayLayer", full);

            root.World = root.WorldLayer.gameObject.AddComponent<WorldUI>();
            root.Hud = root.HudLayer.gameObject.AddComponent<HudController>();
            root.DialogueUi = root.DialogueLayer.gameObject.AddComponent<DialogueUI>();
            root.Panels = root.PanelLayer.gameObject.AddComponent<PanelManager>();
            root.Touch = root.TouchLayer.gameObject.AddComponent<TouchControls>();
            root.Toasts = root.OverlayLayer.gameObject.AddComponent<Toasts>();
            root.Fader = root.OverlayLayer.gameObject.AddComponent<ScreenFader>();
            root.Panels.Root = root;
            root.Fader.Build(root.OverlayLayer);
            root.Toasts.Build(root.OverlayLayer);
            root.Toasts.Suppress = () => root.Panels.IsAnyOpen || root.ModalScreenOpen;
            root.ApplySafeArea();
            return root;
        }

        public void BindSession(GameSession s)
        {
            World.Bind(s, this);
            Hud.Build(s, this);
            DialogueUi.Build(s, this);
            Panels.Build(s, this);
            Touch.Build(s, this);
            SetGameplayVisible(false);
        }

        public void SetGameplayVisible(bool visible)
        {
            HudLayer.gameObject.SetActive(visible);
            WorldLayer.gameObject.SetActive(visible);
            TouchLayer.gameObject.SetActive(visible && Touch.ShouldShow);
            if (!visible) Panels.CloseAll();
        }

        void Update()
        {
            if (Screen.safeArea != _lastSafe) ApplySafeArea();
            if (HudLayer.gameObject.activeSelf) TouchLayer.gameObject.SetActive(Touch.ShouldShow);
        }

        void ApplySafeArea()
        {
            _lastSafe = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            Vector2 min = _lastSafe.position, max = _lastSafe.position + _lastSafe.size;
            min.x /= Screen.width; min.y /= Screen.height; max.x /= Screen.width; max.y /= Screen.height;
            Safe.anchorMin = min;
            Safe.anchorMax = max;
            Safe.offsetMin = Safe.offsetMax = Vector2.zero;
        }
    }

    /// <summary>Full-screen fade used for transitions (title → game, faint → respawn).</summary>
    public class ScreenFader : MonoBehaviour
    {
        Image _img;

        public void Build(RectTransform parent)
        {
            var rt = UI.Fill("Fader", parent);
            _img = UI.Image(rt, UIStyle.White, new Color(0.04f, 0.05f, 0.1f, 0f), false, false);
            rt.SetAsLastSibling();
        }

        public void SetAlpha(float a)
        {
            UI.SetAlpha(_img, a);
            _img.raycastTarget = a > 0.5f;
        }

        public IEnumerator FadeTo(float target, float duration)
        {
            float start = _img.color.a;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                SetAlpha(Mathf.Lerp(start, target, t / duration));
                yield return null;
            }
            SetAlpha(target);
        }
    }

    /// <summary>Stacked notifications on the left plus big centred banners (quest/rank events).</summary>
    public class Toasts : MonoBehaviour
    {
        class Toast { public RectTransform Rt; public CanvasGroup G; public float Age; public float Life; }

        RectTransform _stack;
        RectTransform _banner;
        Text _bannerTitle, _bannerSub;
        CanvasGroup _bannerGroup;
        readonly List<Toast> _toasts = new List<Toast>();
        readonly Queue<(string, string)> _bannerQueue = new Queue<(string, string)>();
        /// <summary>When true, banners are held back (e.g. while a menu panel is open).</summary>
        public System.Func<bool> Suppress;
        float _bannerT = -1f;
        bool _built;

        public void Build(RectTransform parent)
        {
            _stack = UI.Rect("ToastStack", parent, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(40, -40), new Vector2(560, 420));
            _banner = UI.Anchored("Banner", parent, new Vector2(0.5f, 0.78f), Vector2.zero, new Vector2(820, 150));
            var bg = UI.Image(_banner, UIStyle.PanelDark, new Color(1, 1, 1, 0.94f));
            _bannerGroup = UI.Group(_banner.gameObject);
            var deco = UI.Anchored("Glow", _banner, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 240));
            UI.Image(deco, UIStyle.Glow, new Color(1f, 0.85f, 0.4f, 0.25f), false).transform.SetAsFirstSibling();
            _bannerTitle = UI.TextAt(_banner, "Title", "", 52, UIStyle.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(800, 70), true, true);
            _bannerSub = UI.TextAt(_banner, "Sub", "", 28, UIStyle.TextLight, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.26f), Vector2.zero, new Vector2(780, 44), false, true);
            _bannerGroup.alpha = 0f;
            _banner.gameObject.SetActive(false);
            GameEvents.Notice += Show;
            GameEvents.Banner += (t, s) => _bannerQueue.Enqueue((t, s));
            GameEvents.ItemCollected += (id, n) =>
            {
                var def = GameData.Item(id);
                Show("+" + n + "  " + (def != null ? def.displayName : id), NoticeKind.Item, id);
            };
            _built = true;
        }

        public void Show(string text, NoticeKind kind) => Show(text, kind, null);

        public void Show(string text, NoticeKind kind, string itemId)
        {
            if (!_built) return;
            var rt = UI.Rect("Toast", _stack, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), Vector2.zero, new Vector2(540, 54));
            var bg = UI.Image(rt, UIStyle.Pill, new Color(1, 1, 1, 0.92f));
            Color accent = kind switch
            {
                NoticeKind.Warning => UIStyle.Red,
                NoticeKind.Quest => UIStyle.Yellow,
                NoticeKind.Reward => UIStyle.Green,
                NoticeKind.Rank => UIStyle.Gold,
                NoticeKind.Item => UIStyle.TextLight,
                _ => UIStyle.Blue
            };
            string icon = itemId != null ? (GameData.Item(itemId)?.icon ?? "star") : kind switch
            {
                NoticeKind.Warning => "quest",
                NoticeKind.Quest => "scroll",
                NoticeKind.Reward => "star",
                NoticeKind.Rank => "rank",
                _ => "spark"
            };
            UI.Icon(rt, "Icon", icon, new Vector2(0, 0.5f), new Vector2(30, 0), 40);
            var t = UI.TextAt(rt, "Text", text, 24, accent, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(290, 0), new Vector2(470, 50), false, true);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var toast = new Toast { Rt = rt, G = UI.Group(rt.gameObject), Life = kind == NoticeKind.Warning ? 3.2f : 4f };
            _toasts.Add(toast);
            if (_toasts.Count > 6) { Destroy(_toasts[0].Rt.gameObject); _toasts.RemoveAt(0); }
        }

        void Update()
        {
            if (!_built) return;
            float dt = Time.unscaledDeltaTime;
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                var t = _toasts[i];
                t.Age += dt;
                if (t.Age > t.Life) { Destroy(t.Rt.gameObject); _toasts.RemoveAt(i); continue; }
            }
            for (int i = 0; i < _toasts.Count; i++)
            {
                var t = _toasts[i];
                int fromBottom = _toasts.Count - 1 - i;
                Vector2 target = new Vector2(0, fromBottom * 60f);
                float slide = Mathf.Clamp01(t.Age / 0.25f);
                t.Rt.anchoredPosition = Vector2.Lerp(t.Rt.anchoredPosition == Vector2.zero ? target - new Vector2(60, 0) : t.Rt.anchoredPosition, target, 0.25f);
                t.G.alpha = Mathf.Min(slide, Mathf.Clamp01((t.Life - t.Age) / 0.6f));
            }

            // Banner sequencing (paused while a panel is open so menus stay readable).
            bool suppressed = Suppress != null && Suppress();
            if (suppressed)
            {
                if (_bannerT >= 0f) { _bannerGroup.alpha = 0f; }
                return;
            }
            if (_bannerT < 0f && _bannerQueue.Count > 0)
            {
                var (title, sub) = _bannerQueue.Dequeue();
                _bannerTitle.text = title;
                _bannerSub.text = sub;
                _bannerT = 0f;
                _banner.gameObject.SetActive(true);
            }
            if (_bannerT >= 0f)
            {
                _bannerT += dt;
                float a = Mathf.Min(Mathf.Clamp01(_bannerT / 0.3f), Mathf.Clamp01((2.8f - _bannerT) / 0.5f));
                _bannerGroup.alpha = a;
                _banner.localScale = Vector3.one * (0.9f + 0.1f * Mathf.Clamp01(_bannerT / 0.3f));
                if (_bannerT > 2.8f) { _bannerT = -1f; _banner.gameObject.SetActive(false); }
            }
        }
    }

    /// <summary>Base for modal panels (ring, journal, map, rank, shop, academy, settings).</summary>
    public abstract class UIPanel : MonoBehaviour
    {
        public RectTransform Root;
        protected GameSession Session;
        protected UIRoot UiRoot;
        public bool IsOpen => Root != null && Root.gameObject.activeSelf;

        public void Init(GameSession s, UIRoot root, RectTransform parent, string title, Vector2 size, string icon)
        {
            Session = s;
            UiRoot = root;
            Root = UI.Anchored(GetType().Name, parent, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            UI.Image(Root, UIStyle.PanelParchment, Color.white, true, true);
            var header = UI.Anchored("Header", Root, new Vector2(0.5f, 1f), new Vector2(0, -44), new Vector2(Mathf.Min(560, size.x - 80), 78));
            UI.Image(header, UIStyle.PanelDark, Color.white);
            UI.Icon(header, "Icon", icon, new Vector2(0, 0.5f), new Vector2(46, 0), 54);
            UI.TextAt(header, "Title", title, 36, UIStyle.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(20, 0), new Vector2(440, 70), true, true);
            var close = UI.Button(Root, "Close", "", new Vector2(1f, 1f), new Vector2(-34, -34), new Vector2(56, 56), () => root.Panels.CloseAll(), UIStyle.ButtonNavy);
            UI.Icon(close.transform, "X", "close", new Vector2(0.5f, 0.5f), Vector2.zero, 34);
            Build(Root);
            Root.gameObject.SetActive(false);
        }

        protected abstract void Build(RectTransform root);
        public virtual void OnOpen() { }
        public virtual void Refresh() { }
    }

    public class PanelManager : MonoBehaviour
    {
        public UIRoot Root;
        readonly Dictionary<PanelId, UIPanel> _panels = new Dictionary<PanelId, UIPanel>();
        RectTransform _dim;
        public PanelId Current { get; private set; } = PanelId.None;
        public bool IsAnyOpen => Current != PanelId.None;

        public void Build(GameSession s, UIRoot root)
        {
            _dim = UI.Fill("Dim", transform as RectTransform);
            UI.Image(_dim, UIStyle.White, new Color(0.03f, 0.04f, 0.08f, 0.45f), false, true);
            _dim.gameObject.SetActive(false);
            Add<RingPanel>(PanelId.Ring, s, root, "Storage Ring", new Vector2(980, 760), "ring");
            Add<JournalPanel>(PanelId.Journal, s, root, "Quest Journal", new Vector2(1100, 780), "journal");
            Add<MapPanel>(PanelId.Map, s, root, "Mother Island", new Vector2(1240, 900), "map");
            Add<RankPanel>(PanelId.Rank, s, root, "Rank Progress", new Vector2(1060, 820), "rank");
            Add<ShopPanel>(PanelId.Shop, s, root, "Forest Shop", new Vector2(1060, 780), "Forest");
            Add<AcademyPanel>(PanelId.Academy, s, root, "Dragon Academy", new Vector2(1100, 800), "academy");
            Add<SettingsPanel>(PanelId.Settings, s, root, "Settings", new Vector2(900, 920), "settings");
            Add<PortalPanel>(PanelId.Portal, s, root, "Waystone Portal", new Vector2(1060, 860), "map");
            foreach (var extra in ExtraPanels) extra(this, s, root);
        }

        /// <summary>Panels contributed by other packages (bank, auction board, research tree…), added at build time.</summary>
        public static readonly List<System.Action<PanelManager, GameSession, UIRoot>> ExtraPanels = new List<System.Action<PanelManager, GameSession, UIRoot>>();

        public void Add<T>(PanelId id, GameSession s, UIRoot root, string title, Vector2 size, string icon) where T : UIPanel
        {
            var go = new GameObject(id + "Panel");
            go.transform.SetParent(transform, false);
            var p = go.AddComponent<T>();
            p.Init(s, root, (RectTransform)transform, title, size, icon);
            _panels[id] = p;
        }

        public T Get<T>(PanelId id) where T : UIPanel => _panels.TryGetValue(id, out var p) ? p as T : null;

        public void Open(PanelId id)
        {
            if (!_panels.TryGetValue(id, out var p)) return;
            if (Current != PanelId.None && Current != id) _panels[Current].Root.gameObject.SetActive(false);
            Current = id;
            _dim.gameObject.SetActive(true);
            _dim.SetAsFirstSibling();
            p.Root.gameObject.SetActive(true);
            p.Root.SetAsLastSibling();
            p.OnOpen();
            p.Refresh();
            GameEvents.RaiseUiSound("open");
            if (id == PanelId.Rank) GameSession.Instance?.ReportVisit("rank_panel");
        }

        public void Toggle(PanelId id)
        {
            if (Current == id) CloseAll(); else Open(id);
        }

        public void CloseAll()
        {
            if (Current == PanelId.None) return;
            _panels[Current].Root.gameObject.SetActive(false);
            Current = PanelId.None;
            _dim.gameObject.SetActive(false);
            GameEvents.RaiseUiSound("close");
        }

        void Update()
        {
            if (Current != PanelId.None) _panels[Current].Refresh();
        }
    }
}
