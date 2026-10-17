using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace DragonCompanion
{
    /// <summary>One frame of player intent, independent of the device that produced it.</summary>
    public struct PlayerCommands
    {
        public Vector2 Move;          // screen-relative: x = right, y = up/forward
        public bool Sprint;
        public bool Interact;
        public bool Dodge;
        public bool DragonSkill;
        public bool SparkBolt;
        public bool HealingBloom;
        public bool UseTonic;
        public bool PetDragon;
        public bool TargetNext;
        public bool Click;            // primary pointer press on the world (not over UI)
        public Vector2 PointerPosition;
        public bool OpenRing, OpenMap, OpenJournal, OpenRank, Pause, ToggleScaleChart;
        public bool Advance;          // dialogue advance (Space / E / click)
        public float Zoom;
    }

    /// <summary>
    /// Input abstraction: PC keyboard/mouse bindings, Android virtual joystick/buttons (fed by TouchControls)
    /// and a scripted channel used by the automated runtime test. Gameplay only ever reads Current.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class InputAdapter : MonoBehaviour
    {
        public static InputAdapter Instance { get; private set; }

        public PlayerCommands Current;

        // Touch channel (written by TouchControls).
        [System.NonSerialized] public Vector2 TouchMove;
        bool _touchInteract, _touchDodge, _touchSkill, _touchSpark, _touchHeal, _touchPet, _touchTarget;

        // Scripted channel (written by AutoTest). When active it replaces device input entirely.
        public bool Scripted;
        public PlayerCommands ScriptedCommands;

        void Awake() { Instance = this; }

        public void TouchPress(string action)
        {
            switch (action)
            {
                case "interact": _touchInteract = true; break;
                case "dodge": _touchDodge = true; break;
                case "skill": _touchSkill = true; break;
                case "spark": _touchSpark = true; break;
                case "heal": _touchHeal = true; break;
                case "pet": _touchPet = true; break;
                case "target": _touchTarget = true; break;
            }
        }

        void Update()
        {
            if (Scripted)
            {
                Current = ScriptedCommands;
                // Edge-triggered scripted actions fire once.
                ScriptedCommands.Interact = ScriptedCommands.Dodge = ScriptedCommands.DragonSkill = ScriptedCommands.SparkBolt = false;
                ScriptedCommands.HealingBloom = ScriptedCommands.UseTonic = ScriptedCommands.PetDragon = ScriptedCommands.TargetNext = false;
                ScriptedCommands.Click = ScriptedCommands.Advance = ScriptedCommands.OpenRing = ScriptedCommands.OpenMap = false;
                ScriptedCommands.OpenJournal = ScriptedCommands.OpenRank = ScriptedCommands.Pause = ScriptedCommands.ToggleScaleChart = false;
                return;
            }

            var c = new PlayerCommands();
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null)
            {
                Vector2 m = Vector2.zero;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) m.y += 1;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) m.y -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) m.x += 1;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) m.x -= 1;
                c.Move = m.sqrMagnitude > 1 ? m.normalized : m;
                c.Sprint = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                c.Interact = kb.eKey.wasPressedThisFrame;
                c.Dodge = kb.spaceKey.wasPressedThisFrame;
                c.DragonSkill = kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame;
                c.SparkBolt = kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame;
                c.HealingBloom = kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame;
                c.UseTonic = kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame;
                c.PetDragon = kb.fKey.wasPressedThisFrame;
                c.TargetNext = kb.tabKey.wasPressedThisFrame;
                c.OpenRing = kb.iKey.wasPressedThisFrame || kb.bKey.wasPressedThisFrame;
                c.OpenMap = kb.mKey.wasPressedThisFrame;
                c.OpenJournal = kb.jKey.wasPressedThisFrame;
                c.OpenRank = kb.rKey.wasPressedThisFrame;
                c.Pause = kb.escapeKey.wasPressedThisFrame;
                c.ToggleScaleChart = kb.f1Key.wasPressedThisFrame;
                c.Advance = kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame;
            }
            if (mouse != null)
            {
                c.PointerPosition = mouse.position.ReadValue();
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                c.Click = mouse.leftButton.wasPressedThisFrame && !overUi;
                c.Zoom = overUi ? 0f : mouse.scroll.ReadValue().y;
                if (mouse.leftButton.wasPressedThisFrame && !overUi) c.Advance = true;
            }
            // Touch channel merges in.
            if (TouchMove.sqrMagnitude > 0.0001f) c.Move = Vector2.ClampMagnitude(TouchMove, 1f);
            if (TouchMove.magnitude > 0.92f) c.Sprint = true;
            c.Interact |= _touchInteract; c.Dodge |= _touchDodge; c.DragonSkill |= _touchSkill; c.SparkBolt |= _touchSpark;
            c.HealingBloom |= _touchHeal; c.PetDragon |= _touchPet; c.TargetNext |= _touchTarget;
            c.Advance |= _touchInteract;
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.wasPressedThisFrame)
            {
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(ts.primaryTouch.touchId.ReadValue());
                if (!overUi) { c.Click = true; c.PointerPosition = ts.primaryTouch.position.ReadValue(); c.Advance = true; }
            }
            _touchInteract = _touchDodge = _touchSkill = _touchSpark = _touchHeal = _touchPet = _touchTarget = false;
            Current = c;
        }
    }
}
