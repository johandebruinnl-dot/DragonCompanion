using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DragonCompanion
{
    /// <summary>Fantasy UI theme: navy/gold banners (like the island map labels) and parchment panels.</summary>
    public static class UIStyle
    {
        public static Font Heading, Body;
        public static readonly Color Navy = ColorUtil.Hex("#1B2541");
        public static readonly Color NavyLight = ColorUtil.Hex("#2C3D66");
        public static readonly Color Gold = ColorUtil.Hex("#E9C46A");
        public static readonly Color GoldDark = ColorUtil.Hex("#A87A2A");
        public static readonly Color Parchment = ColorUtil.Hex("#F8EED6");
        public static readonly Color ParchmentDark = ColorUtil.Hex("#E7D3A8");
        public static readonly Color Brown = ColorUtil.Hex("#7A4E2E");
        public static readonly Color TextLight = ColorUtil.Hex("#FFF8E7");
        public static readonly Color TextDark = ColorUtil.Hex("#3B2A1E");
        public static readonly Color TextMuted = ColorUtil.Hex("#8A7660");
        public static readonly Color Green = ColorUtil.Hex("#79D27F");
        public static readonly Color Red = ColorUtil.Hex("#FF6B6B");
        public static readonly Color Blue = ColorUtil.Hex("#66B6FF");
        public static readonly Color Yellow = ColorUtil.Hex("#FFD166");
        public static readonly Color Health = ColorUtil.Hex("#F0545C");
        public static readonly Color Mana = ColorUtil.Hex("#4FA6FF");
        public static readonly Color Stamina = ColorUtil.Hex("#9BDB4D");
        public static readonly Color Xp = ColorUtil.Hex("#F6C343");

        public static Sprite PanelDark, PanelParchment, ButtonGold, ButtonNavy, ButtonGreen, ButtonDisabled, Slot, SlotSelected, Circle, CircleGold, BarBack, BarFill, Pill, White, Glow;

        static bool _init;

        public static void Init()
        {
            if (_init) return;
            _init = true;
            Heading = MakeFont(new[] { "Georgia", "Palatino Linotype", "Book Antiqua", "Noto Serif", "Droid Serif", "Times New Roman" }, true);
            Body = MakeFont(new[] { "Trebuchet MS", "Segoe UI", "Verdana", "Roboto", "Noto Sans", "Arial" }, false);
            PanelDark = TextureFactory.Panel("ui_panel_dark", ColorUtil.Hex("#2B3A60"), ColorUtil.Hex("#18213A"), Gold, 18, 3, new Color(1, 1, 1, 0.12f));
            PanelParchment = TextureFactory.Panel("ui_panel_parch", ColorUtil.Hex("#FBF3DF"), ColorUtil.Hex("#EBDBB4"), ColorUtil.Hex("#8A5A32"), 18, 4, new Color(1, 1, 1, 0.5f));
            ButtonGold = TextureFactory.Panel("ui_btn_gold", ColorUtil.Hex("#FFE08A"), ColorUtil.Hex("#E0A93A"), ColorUtil.Hex("#7A4E1E"), 14, 3, new Color(1, 1, 1, 0.6f));
            ButtonNavy = TextureFactory.Panel("ui_btn_navy", ColorUtil.Hex("#3A5088"), ColorUtil.Hex("#1F2C4E"), Gold, 14, 3, new Color(1, 1, 1, 0.25f));
            ButtonGreen = TextureFactory.Panel("ui_btn_green", ColorUtil.Hex("#9BE07A"), ColorUtil.Hex("#4FA84A"), ColorUtil.Hex("#2E5E2A"), 14, 3, new Color(1, 1, 1, 0.5f));
            ButtonDisabled = TextureFactory.Panel("ui_btn_disabled", ColorUtil.Hex("#B9B2A6"), ColorUtil.Hex("#8E877C"), ColorUtil.Hex("#5E574C"), 14, 3, new Color(1, 1, 1, 0.2f));
            Slot = TextureFactory.Panel("ui_slot", ColorUtil.Hex("#EADBB8"), ColorUtil.Hex("#D9C49A"), ColorUtil.Hex("#9A6E44"), 12, 3, new Color(1, 1, 1, 0.5f));
            SlotSelected = TextureFactory.Panel("ui_slot_sel", ColorUtil.Hex("#FFF0B8"), ColorUtil.Hex("#F5D77A"), ColorUtil.Hex("#E08A1E"), 12, 4, new Color(1, 1, 1, 0.7f));
            Circle = TextureFactory.Circle("ui_circle", ColorUtil.Hex("#22305A"), Gold, 128, 7);
            CircleGold = TextureFactory.Circle("ui_circle_gold", ColorUtil.Hex("#FFE08A"), ColorUtil.Hex("#7A4E1E"), 128, 6);
            BarBack = TextureFactory.Panel("ui_bar_back", ColorUtil.Hex("#141B2E"), ColorUtil.Hex("#0B1020"), ColorUtil.Hex("#C9A04E"), 10, 2, new Color(1, 1, 1, 0.08f));
            BarFill = TextureFactory.BarFill();
            Pill = TextureFactory.Panel("ui_pill", ColorUtil.Hex("#26345A"), ColorUtil.Hex("#18213A"), Gold, 16, 2, new Color(1, 1, 1, 0.1f));
            White = TextureFactory.White();
            Glow = Sprite.Create(TextureFactory.SoftCircle(), new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100);
        }

        static Font MakeFont(string[] names, bool heading)
        {
            Font f = null;
            try { f = Font.CreateDynamicFontFromOSFont(names, 32); } catch (Exception) { }
            if (f == null) f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return f;
        }
    }

    /// <summary>Small uGUI construction helpers so screens can be built entirely in code.</summary>
    public static class UI
    {
        public static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Element anchored to a point of its parent; pos is the element CENTRE relative to that point.</summary>
        public static RectTransform Anchored(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
            => Rect(name, parent, anchor, anchor, new Vector2(0.5f, 0.5f), pos, size);

        public static RectTransform Fill(string name, Transform parent, float pad = 0f)
        {
            var rt = Rect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.offsetMin = new Vector2(pad, pad);
            rt.offsetMax = new Vector2(-pad, -pad);
            return rt;
        }

        public static Image Image(RectTransform rt, Sprite sprite, Color color, bool sliced = true, bool raycast = false)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = sliced && sprite != null && sprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.raycastTarget = raycast;
            return img;
        }

        public static Image Panel(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Sprite sprite, Color? tint = null, bool raycast = true)
        {
            var rt = Anchored(name, parent, anchor, pos, size);
            return Image(rt, sprite, tint ?? Color.white, true, raycast);
        }

        public static Text Text(Transform parent, string name, string text, int size, Color color, TextAnchor align, bool heading = false, bool shadow = false)
        {
            var rt = Fill(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = heading ? UIStyle.Heading : UIStyle.Body;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            if (heading) t.fontStyle = FontStyle.Bold;
            if (shadow)
            {
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0.05f, 0.04f, 0.08f, 0.85f);
                o.effectDistance = new Vector2(1.6f, -1.6f);
            }
            return t;
        }

        public static Text TextAt(Transform parent, string name, string text, int size, Color color, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 boxSize, bool heading = false, bool shadow = false)
        {
            var holder = Anchored(name, parent, anchor, pos, boxSize);
            var t = Text(holder, "Text", text, size, color, align, heading, shadow);
            return t;
        }

        public static Button Button(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size, UnityAction onClick, Sprite sprite = null, int fontSize = 26, Color? textColor = null)
        {
            var rt = Anchored(name, parent, anchor, pos, size);
            var img = Image(rt, sprite ?? UIStyle.ButtonGold, Color.white, true, true);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.8f);
            colors.fadeDuration = 0.08f;
            b.colors = colors;
            if (onClick != null) b.onClick.AddListener(onClick);
            b.onClick.AddListener(() => GameEvents.RaiseUiSound("click"));
            if (!string.IsNullOrEmpty(label))
            {
                Color tc = textColor ?? (sprite == UIStyle.ButtonNavy ? UIStyle.TextLight : UIStyle.TextDark);
                Text(rt, "Label", label, fontSize, tc, TextAnchor.MiddleCenter, true);
            }
            return b;
        }

        public static Image Icon(Transform parent, string name, string iconKey, Vector2 anchor, Vector2 pos, float size)
        {
            var rt = Anchored(name, parent, anchor, pos, new Vector2(size, size));
            var img = Image(rt, IconLibrary.Get(iconKey), Color.white, false);
            img.preserveAspect = true;
            return img;
        }

        /// <summary>Rounded bar with background, fill (Filled horizontal) and an optional centred label.</summary>
        public static Image Bar(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color fillColor, out Text label, int fontSize = 18)
        {
            var back = Anchored(name, parent, anchor, pos, size);
            Image(back, UIStyle.BarBack, Color.white);
            var fillRt = Fill("Fill", back, 3f);
            var fill = fillRt.gameObject.AddComponent<Image>();
            fill.sprite = UIStyle.BarFill;
            fill.type = UnityEngine.UI.Image.Type.Filled;
            fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            fill.color = fillColor;
            fill.raycastTarget = false;
            label = fontSize > 0 ? Text(back, "Label", "", fontSize, UIStyle.TextLight, TextAnchor.MiddleCenter, false, true) : null;
            return fill;
        }

        public static void SetAlpha(Graphic g, float a)
        {
            var c = g.color; c.a = a; g.color = c;
        }

        public static CanvasGroup Group(GameObject go)
        {
            var g = go.GetComponent<CanvasGroup>();
            return g != null ? g : go.AddComponent<CanvasGroup>();
        }
    }
}
