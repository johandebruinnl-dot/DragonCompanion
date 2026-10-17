using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DragonCompanion
{
    /// <summary>
    /// Android layout: virtual joystick (bottom-left) and large touch buttons (bottom-right) that feed the
    /// same InputAdapter as the keyboard, so gameplay code is identical on PC and phones. Shown automatically
    /// on touch devices, or forced on/off in Settings.
    /// </summary>
    public class TouchControls : MonoBehaviour
    {
        GameSession _s;
        public bool ShouldShow
        {
            get
            {
                if (_s == null || _s.Settings == null) return false;
                switch (_s.Settings.touchControls)
                {
                    case "On": return true;
                    case "Off": return false;
                    default: return Application.isMobilePlatform || (Touchscreen.current != null && Mouse.current == null);
                }
            }
        }

        Image _skillIcon;

        void Update()
        {
            if (_skillIcon != null && _s != null && _s.Running) _skillIcon.sprite = IconLibrary.Get(_s.StarterElement.ToString());
        }

        public void Build(GameSession s, UIRoot root)
        {
            _s = s;
            var rt = (RectTransform)transform;
            var stickBg = UI.Anchored("Joystick", rt, new Vector2(0, 0), new Vector2(230, 230), new Vector2(300, 300));
            UI.Image(stickBg, TextureFactory.Circle("ui_stick_bg", new Color(0.1f, 0.14f, 0.25f, 0.45f), new Color(0.91f, 0.77f, 0.42f, 0.8f), 128, 5), Color.white, false, true);
            var knob = UI.Anchored("Knob", stickBg, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130, 130));
            UI.Image(knob, UIStyle.CircleGold, new Color(1, 1, 1, 0.9f), false);
            var js = stickBg.gameObject.AddComponent<VirtualJoystick>();
            js.Knob = knob;
            js.Radius = 110f;

            _skillIcon = Btn(rt, "skill", s.StarterElement.ToString(), new Vector2(-150, 250), 150);
            Btn(rt, "spark", "spark", new Vector2(-330, 170), 120);
            Btn(rt, "heal", "heal", new Vector2(-300, 340), 110);
            Btn(rt, "interact", "talk", new Vector2(-150, 440), 120);
            Btn(rt, "dodge", "dodge", new Vector2(-470, 110), 100);
            Btn(rt, "target", "pin", new Vector2(-470, 260), 96);
            Btn(rt, "pet", "heart", new Vector2(-330, 500), 96);
        }

        Image Btn(RectTransform parent, string action, string icon, Vector2 pos, float size)
        {
            var b = UI.Anchored("Touch_" + action, parent, new Vector2(1, 0), pos, new Vector2(size, size));
            UI.Image(b, TextureFactory.Circle("ui_touch_btn", new Color(0.12f, 0.17f, 0.3f, 0.7f), new Color(0.91f, 0.77f, 0.42f, 0.95f), 128, 6), Color.white, false, true);
            var img = UI.Icon(b, "Icon", icon, new Vector2(0.5f, 0.5f), Vector2.zero, size * 0.62f);
            var tb = b.gameObject.AddComponent<TouchButton>();
            tb.Action = action;
            return img;
        }
    }

    public class TouchButton : MonoBehaviour, IPointerDownHandler
    {
        public string Action;
        public void OnPointerDown(PointerEventData e)
        {
            InputAdapter.Instance?.TouchPress(Action);
            transform.localScale = Vector3.one * 0.9f;
        }
        void Update() => transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one, Time.unscaledDeltaTime * 12f);
    }

    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform Knob;
        public float Radius = 110f;

        public void OnPointerDown(PointerEventData e) => OnDrag(e);

        public void OnDrag(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out var local);
            Vector2 v = Vector2.ClampMagnitude(local, Radius);
            Knob.anchoredPosition = v;
            if (InputAdapter.Instance != null) InputAdapter.Instance.TouchMove = v / Radius;
        }

        public void OnPointerUp(PointerEventData e)
        {
            Knob.anchoredPosition = Vector2.zero;
            if (InputAdapter.Instance != null) InputAdapter.Instance.TouchMove = Vector2.zero;
        }

        void OnDisable()
        {
            if (InputAdapter.Instance != null) InputAdapter.Instance.TouchMove = Vector2.zero;
        }
    }
}
