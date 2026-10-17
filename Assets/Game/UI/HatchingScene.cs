using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DragonCompanion
{
    /// <summary>
    /// [PROPOSED] hatching & bonding scene (brief §5 "Hatching scene"). After choosing a starter its egg rests in
    /// the Hatching Nest, floats up, wobbles, and cracks organically (glowing irregular cracks spreading from one
    /// point), sending out tiny bursts of elemental light. It settles, the light gathers and the shell breaks with
    /// dust and an element-specific burst; the newborn wakes, gives its first call and asks to become your
    /// companion. "Yes" bonds you (the adventure begins); "Not yet, little one" leaves it curled up in the nest —
    /// it waits, and greets you if you come back to it. Presentation only: the session starts after acceptance.
    /// Esc skips the animation (never the choice). Keys 1 / 2 or clicks answer.
    /// </summary>
    public class HatchingScene : MonoBehaviour
    {
        public enum Stage { Idle, Rising, Cracking, Hatched, Asking, Answered }

        public Stage Phase { get; private set; } = Stage.Idle;
        public bool IsPlaying => Phase != Stage.Idle;
        public float CrackProgress { get; private set; }
        public int ShellPieces { get; private set; }
        public int ChoicesShown { get; private set; }
        public bool? Accepted { get; private set; }
        public ElementId Element { get; private set; }
        public DragonRig Hatchling { get; private set; }
        public string CurrentLine => _fullLine;

        /// <summary>Hatchlings that were told "not yet" this run; they wait in the nest instead of re-hatching.</summary>
        static readonly HashSet<ElementId> Waiting = new HashSet<ElementId>();

        CameraRig _cam;
        HatchingNest _nest;
        RectTransform _root;
        CanvasGroup _panelGroup, _titleGroup, _choiceGroup, _hintGroup;
        Text _speaker, _line, _title, _subtitle, _hint;
        Image _portraitIcon;
        GameObject _stage;
        HatchingEgg _egg;
        ParticleSystem _gather;
        Action<bool> _onDone;
        bool _skip, _choicesOpen;
        string _fullLine = "";
        float _typed;
        float _lift, _liftTarget, _liftSpeed = 1f, _wobble, _spinYaw, _glow, _glowTarget, _crack;
        float _titleAlpha, _panelAlpha, _choiceAlpha;
        float _newbornScale = 1f;
        Vector3 _rest;

        static AudioDirector Audio => GameSession.Instance != null ? GameSession.Instance.Audio : null;

        // ------------------------------------------------------------------ UI

        public void Build(RectTransform parent, CameraRig cam, HatchingNest nest)
        {
            _cam = cam;
            _nest = nest;
            _root = UI.Fill("Hatching", parent);

            var title = UI.Anchored("Title", _root, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(1400, 190));
            _titleGroup = UI.Group(title.gameObject);
            var glow = UI.Anchored("Glow", title, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 260));
            UI.Image(glow, UIStyle.Glow, new Color(1f, 0.92f, 0.65f, 0.35f), false);
            _title = UI.TextAt(title, "Name", "", 76, UIStyle.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(1400, 100), true, true);
            var o = _title.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.25f, 0.12f, 0.05f, 0.95f);
            o.effectDistance = new Vector2(3, -3);
            _subtitle = UI.TextAt(title, "Sub", "", 32, UIStyle.TextLight, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.18f), Vector2.zero, new Vector2(1200, 50), true, true);

            var hint = UI.Anchored("Hint", _root, new Vector2(1f, 1f), new Vector2(-150, -50), new Vector2(240, 46));
            _hintGroup = UI.Group(hint.gameObject);
            UI.Image(hint, UIStyle.Pill, new Color(0.1f, 0.12f, 0.22f, 0.7f));
            _hint = UI.Text(hint, "T", "", 22, UIStyle.TextLight, TextAnchor.MiddleCenter, true);

            var panel = UI.Anchored("Dialogue", _root, new Vector2(0.5f, 0f), new Vector2(0, 175), new Vector2(1180, 260));
            _panelGroup = UI.Group(panel.gameObject);
            UI.Image(panel, UIStyle.PanelParchment, Color.white, true, true);
            var portrait = UI.Anchored("Portrait", panel, new Vector2(0f, 0.5f), new Vector2(115, 8), new Vector2(170, 170));
            UI.Image(portrait, UIStyle.CircleGold, Color.white, false);
            _portraitIcon = UI.Icon(portrait, "Icon", "Forest", new Vector2(0.5f, 0.5f), Vector2.zero, 104);
            _speaker = UI.TextAt(panel, "Speaker", "", 34, UIStyle.Brown, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(480, -40), new Vector2(520, 46), true);
            _line = UI.TextAt(panel, "Line", "", 29, UIStyle.TextDark, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(690, -122), new Vector2(920, 110));

            var choices = UI.Anchored("Choices", panel, new Vector2(0f, 0f), new Vector2(690, 52), new Vector2(940, 70));
            _choiceGroup = UI.Group(choices.gameObject);
            UI.Button(choices, "Accept", "", new Vector2(0f, 0.5f), new Vector2(250, 0), new Vector2(500, 66), () => Choose(0), UIStyle.ButtonGold);
            UI.Button(choices, "Decline", "", new Vector2(0f, 0.5f), new Vector2(725, 0), new Vector2(420, 66), () => Choose(1), UIStyle.ButtonNavy);
            _root.gameObject.SetActive(false);
        }

        void SetChoiceLabels()
        {
            var texts = GameData.Hatching;
            var buttons = _choiceGroup.GetComponentsInChildren<Button>(true);
            SetButtonLabel(buttons[0], "1   " + texts.acceptChoice, UIStyle.TextDark);
            SetButtonLabel(buttons[1], "2   " + texts.declineChoice, UIStyle.TextLight);
        }

        static void SetButtonLabel(Button b, string label, Color color)
        {
            var t = b.GetComponentInChildren<Text>();
            if (t == null) t = UI.Text((RectTransform)b.transform, "Label", label, 25, color, TextAnchor.MiddleCenter, true);
            t.text = label;
        }

        // ------------------------------------------------------------------ public API

        public void Begin(ElementId element, Action<bool> onDone)
        {
            End();
            Element = element;
            _onDone = onDone;
            _skip = false;
            Accepted = null;
            ShellPieces = 0;
            ChoicesShown = 0;
            CrackProgress = 0f;
            _root.gameObject.SetActive(true);
            _titleAlpha = _panelAlpha = _choiceAlpha = 0f;
            _titleGroup.alpha = _panelGroup.alpha = _choiceGroup.alpha = 0f;
            _choiceGroup.interactable = _choiceGroup.blocksRaycasts = false;
            _hint.text = GameData.Hatching.skipHint;
            _hintGroup.alpha = 1f;
            _portraitIcon.sprite = IconLibrary.Get(element.ToString());
            SetChoiceLabels();
            StartCoroutine(Run(Waiting.Contains(element)));
        }

        /// <summary>Jumps to the question (the choice itself is never skipped).</summary>
        public void Skip() { if (Phase != Stage.Asking && Phase != Stage.Answered) _skip = true; }

        /// <summary>0 = accept, 1 = "Not yet, little one". Also used by the automated test.</summary>
        public void Choose(int index)
        {
            if (!_choicesOpen) return;
            _choicesOpen = false;
            Accepted = index == 0;
            GameEvents.RaiseUiSound("click");
        }

        public void End()
        {
            StopAllCoroutines();
            if (_stage != null) Destroy(_stage);
            _stage = null;
            _egg = null;
            Hatchling = null;
            _gather = null;
            _choicesOpen = false;
            if (_nest != null) _nest.Glow(null);
            if (Audio != null) Audio.ExternalDuck = 1f;
            if (_root != null) _root.gameObject.SetActive(false);
            Phase = Stage.Idle;
        }

        // ------------------------------------------------------------------ sequence

        IEnumerator Hold(float seconds)
        {
            float t = 0f;
            while (t < seconds && !_skip) { t += Time.deltaTime; yield return null; }
        }

        IEnumerator Run(bool reunion)
        {
            var def = GameData.Dragons[Element];
            _rest = _nest.EggRest;
            _stage = new GameObject("HatchingStage");
            _nest.Glow(Element);
            if (Audio != null) Audio.ExternalDuck = 0.45f;

            Hatchling = DragonFactory.Create(Element, def.defaultName);
            Hatchling.transform.SetParent(_stage.transform, true);
            Hatchling.transform.position = _rest + Vector3.up * 0.01f;
            Hatchling.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            Hatchling.Sleeping = true;

            Vector3 focus = _rest + Vector3.up * 0.45f;
            _cam.SetOverride(focus, 2.75f, 13f, 180f);
            _cam.SnapTo(focus);

            if (reunion)
            {
                // The hatchling waited in the nest: it wakes up happily instead of hatching again.
                Phase = Stage.Hatched;
                _hintGroup.alpha = 0f;
                yield return new WaitForSeconds(1.0f);
                Hatchling.Sleeping = false;
                Audio?.PlayDragonVocal("wake", Element, def.voicePitch, Hatchling.transform.position);
                yield return new WaitForSeconds(0.8f);
                Hatchling.LookPoint = _cam.Camera.transform.position;
                Hatchling.PlayHappy();
                Audio?.PlayDragonVocal("happy", Element, def.voicePitch, Hatchling.transform.position);
                yield return new WaitForSeconds(0.7f);
                yield return Ask(def, GameData.Hatching.returnLine + " " + def.hatchLine);
                yield break;
            }

            Hatchling.gameObject.SetActive(false);
            _egg = HatchingEgg.Create(Element, 4000 + (int)Element * 31 + UnityEngine.Random.Range(0, 1000));
            _egg.transform.SetParent(_stage.transform, false);
            _egg.transform.position = _rest;
            _gather = VfxFactory.HatchGather(_stage.transform, _rest + Vector3.up * 0.4f, Element);
            Audio?.PlaySfx("hatch_hum", _rest, 0.9f);

            yield return Timeline(def);
            if (_skip) FastForward();
            _hintGroup.alpha = 0f;
            yield return Ask(def, def.hatchLine);
        }

        IEnumerator Timeline(DragonDef def)
        {
            Phase = Stage.Rising;
            _glowTarget = 0.25f;
            yield return Hold(0.9f);
            if (_skip) yield break;

            // Float up out of the nest.
            _liftTarget = 1f; _liftSpeed = 0.7f; _glowTarget = 0.55f;
            yield return Hold(1.6f);
            if (_skip) yield break;

            // First wobble and a heartbeat.
            Wobble(9f);
            yield return Hold(0.55f);
            Audio?.PlaySfx("hatch_heartbeat", _rest, 0.8f);
            yield return Hold(0.5f);
            if (_skip) yield break;

            // First crack.
            Phase = Stage.Cracking;
            yield return CrackTo(0.24f, 0.25f, 0, def);
            _glowTarget = 0.95f;
            yield return Hold(0.6f);
            Audio?.PlaySfx("hatch_heartbeat", _rest, 0.9f);
            yield return Hold(0.5f);
            if (_skip) yield break;

            // Bigger wobble, second crack.
            Wobble(13f);
            yield return Hold(0.4f);
            yield return CrackTo(0.52f, 0.3f, 1, def);
            _glowTarget = 1.35f;
            yield return Hold(1.0f);
            if (_skip) yield break;

            // Settle back into the nest with a soft thump of dust.
            _liftTarget = 0f; _liftSpeed = 1.5f;
            yield return Hold(0.75f);
            Audio?.PlaySfx("egg_wobble", _rest, 1f, 0.8f);
            VfxFactory.Poof(_rest + Vector3.up * 0.02f, 0.45f);
            yield return Hold(0.5f);
            if (_skip) yield break;

            // The light gathers... and the shell gives way.
            Audio?.PlaySfx("hatch_shimmer", _rest, 0.9f);
            _glowTarget = 3.2f;
            float t = 0f;
            while (t < 1.3f && !_skip)
            {
                t += Time.deltaTime;
                _wobble = Mathf.Max(_wobble, 3.5f);
                SetCrack(Mathf.Lerp(0.52f, 1f, MathUtil.Smooth(0f, 1f, t / 1.1f)));
                if (t > 0.15f && t - Time.deltaTime <= 0.15f) { Audio?.PlaySfx("egg_crack2", _rest); SparkAtCrack(); }
                if (t > 0.7f && t - Time.deltaTime <= 0.7f) SparkAtCrack();
                yield return null;
            }
            if (_skip) yield break;
            Hatch(def, true);
            yield return Hold(0.7f);
            if (_skip) yield break;

            // The newborn wakes up, looks around, and calls out for the first time.
            Hatchling.Sleeping = false;
            yield return Hold(0.35f);
            Audio?.PlayDragonVocal("newborn", Element, def.voicePitch, Hatchling.transform.position);
            Hatchling.Vocalize(1.25f);
            yield return Hold(1.0f);
            Hatchling.LookPoint = _cam.Camera.transform.position;
            Hatchling.PlayHappy();
            Hatchling.Flap();
            VfxFactory.CrackSpark(Hatchling.Head != null ? Hatchling.Head.position : _rest + Vector3.up * 0.5f, Element);
            yield return Hold(1.5f);
        }

        IEnumerator CrackTo(float target, float duration, int sound, DragonDef def)
        {
            Audio?.PlaySfx("egg_crack" + sound, _rest);
            _cam.Shake(0.08f + sound * 0.04f);
            float from = _crack, t = 0f;
            SparkAtCrack();
            while (t < duration && !_skip)
            {
                t += Time.deltaTime;
                SetCrack(Mathf.Lerp(from, target, MathUtil.Smooth(0f, 1f, t / duration)));
                yield return null;
            }
            SetCrack(target);
            SparkAtCrack();
        }

        void Wobble(float degrees)
        {
            _wobble = Mathf.Max(_wobble, degrees);
            Audio?.PlaySfx("egg_wobble", _rest, 0.9f, UnityEngine.Random.Range(0.95f, 1.1f));
        }

        void SetCrack(float v)
        {
            _crack = v;
            CrackProgress = v;
        }

        void SparkAtCrack()
        {
            if (_egg == null) return;
            // A point on the egg surface near the current crack front.
            Vector3 origin = _egg.Pivot.TransformPoint(_egg.CrackOriginLocal);
            Vector3 c = _egg.Pivot.TransformPoint(new Vector3(0, HatchingEgg.BottomHeight, 0));
            Vector3 dir = (origin - c).normalized;
            Vector3 jitter = UnityEngine.Random.onUnitSphere * _crack * 0.9f;
            Vector3 p = c + (dir + jitter).normalized * HatchingEgg.Radius * 1.15f;
            VfxFactory.CrackSpark(p, Element);
        }

        void Hatch(DragonDef def, bool withFx)
        {
            Phase = Stage.Hatched;
            if (_egg != null)
            {
                ShellPieces = _egg.Pieces.Count;
                SetCrack(1f);
                if (withFx) _egg.Break(_rest.y - 0.06f, UnityEngine.Random.Range(0, 9999));
                else _egg.ClearPieces();
            }
            if (_gather != null) { _gather.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
            _glowTarget = 0f;
            _glow = withFx ? 2f : 0f;
            _liftTarget = _lift = 0f;
            Hatchling.gameObject.SetActive(true);
            _newbornScale = withFx ? 0.35f : 1f;
            Hatchling.transform.localScale = Vector3.one * _newbornScale;
            if (withFx)
            {
                Audio?.PlaySfx("egg_break", _rest, 1f);
                VfxFactory.HatchBurst(_rest + Vector3.up * 0.32f, _rest, Element);
                _cam.Shake(0.22f);
                _cam.SetOverride(_rest + Vector3.up * 0.38f, 2.35f, 12f, 180f);
            }
            var texts = GameData.Hatching;
            var elDef = GameData.Element(Element);
            string elName = elDef != null ? elDef.displayName : Element.ToString();
            _title.text = texts.hatchedTitle.Replace("{dragon}", def.defaultName).Replace("{element}", elName);
            _subtitle.text = texts.hatchedSubtitle.Replace("{dragon}", def.defaultName).Replace("{element}", elName);
            _titleAlpha = 1f;
        }

        /// <summary>Skipped: show the end state of the hatching straight away.</summary>
        void FastForward()
        {
            _skip = false;
            var def = GameData.Dragons[Element];
            if (Phase != Stage.Hatched) Hatch(def, false);
            else if (_egg != null) _egg.ClearPieces();
            Hatchling.transform.localScale = Vector3.one;
            _newbornScale = 1f;
            Hatchling.Sleeping = false;
            Hatchling.LookPoint = _cam.Camera.transform.position;
            _cam.SetOverride(_rest + Vector3.up * 0.38f, 2.35f, 12f, 180f);
        }

        IEnumerator Ask(DragonDef def, string line)
        {
            Phase = Stage.Asking;
            _titleAlpha = 0f;
            Hatchling.LookPoint = _cam.Camera.transform.position;
            _speaker.text = def.defaultName;
            ShowLine(line);
            _panelAlpha = 1f;
            Audio?.PlayDragonVocal("happy", Element, def.voicePitch, Hatchling.transform.position);
            while (!LineComplete) yield return null;
            yield return new WaitForSeconds(0.25f);
            _choicesOpen = true;
            ChoicesShown = 2;
            _choiceAlpha = 1f;
            _choiceGroup.interactable = _choiceGroup.blocksRaycasts = true;
            while (Accepted == null) yield return null;

            Phase = Stage.Answered;
            _choiceAlpha = 0f;
            _choiceGroup.interactable = _choiceGroup.blocksRaycasts = false;
            if (Accepted.Value)
            {
                Waiting.Remove(Element);
                ShowLine(def.acceptLine);
                Hatchling.PlayHappy();
                Hatchling.Flap();
                Audio?.PlaySfx("bond_chime", _rest, 1f);
                Audio?.PlayDragonVocal("happy", Element, def.voicePitch, Hatchling.transform.position);
                Vector3 p = Hatchling.transform.position;
                VfxFactory.Burst(p + Vector3.up * 0.5f, ColorUtil.Hex("#FF8FC0"), 22, 1.1f, 0.14f, 1.5f, true, -0.15f, 0.8f);
                VfxFactory.RingPulse(p, ColorUtil.Hex("#FFD27A"), 2.2f, 0.9f);
                VfxFactory.LevelUp(p);
            }
            else
            {
                Waiting.Add(Element);
                ShowLine(def.waitLine);
                Audio?.PlayDragonVocal("sleepy", Element, def.voicePitch, Hatchling.transform.position);
                yield return new WaitForSeconds(0.9f);
                Hatchling.LookPoint = null;
                Hatchling.Sleeping = true;
                VfxFactory.SleepZs(Hatchling.transform);
                _nest.Glow(null);
            }
            float t = 0f;
            while ((!LineComplete || t < 2.2f) && t < 6f) { t += Time.deltaTime; yield return null; }
            _panelAlpha = 0f;
            var done = _onDone;
            _onDone = null;
            done?.Invoke(Accepted.Value);
        }

        void ShowLine(string text)
        {
            _fullLine = text ?? "";
            _typed = 0f;
            _line.text = "";
        }

        bool LineComplete => _typed >= _fullLine.Length;

        // ------------------------------------------------------------------ per-frame presentation

        void Update()
        {
            if (Phase == Stage.Idle) return;
            float dt = Time.deltaTime;

            // Typewriter.
            if (!LineComplete)
            {
                _typed = Mathf.Min(_fullLine.Length, _typed + dt * 44f);
                _line.text = _fullLine.Substring(0, Mathf.FloorToInt(_typed));
            }

            // Egg float / wobble / glow.
            if (_egg != null)
            {
                _lift = Mathf.MoveTowards(_lift, _liftTarget, dt * _liftSpeed);
                float lift = MathUtil.Smooth(0f, 1f, _lift);
                float bob = Mathf.Sin(Time.time * 2.1f) * 0.025f * lift;
                _egg.transform.position = _rest + Vector3.up * (0.36f * lift + bob);
                _spinYaw += dt * 18f * lift;
                _wobble = Mathf.MoveTowards(_wobble, 0f, dt * 14f);
                float w = Mathf.Sin(Time.time * 15f) * _wobble;
                _egg.Pivot.localRotation = Quaternion.Euler(w * 0.6f, Mathf.Sin(_spinYaw * Mathf.Deg2Rad) * 20f, w);
                _glow = Mathf.MoveTowards(_glow, _glowTarget, dt * 1.6f);
                float pulse = 1f + Mathf.Sin(Time.time * (4f + _glow * 3f)) * 0.25f * Mathf.Clamp01(_glow);
                _egg.SetCrack(_crack, _glow * pulse);
            }

            // Newborn pops out of the cup with a squash-and-stretch overshoot.
            if (Hatchling != null && Hatchling.gameObject.activeSelf && _newbornScale < 1f)
            {
                _newbornScale = Mathf.MoveTowards(_newbornScale, 1f, dt * 1.6f);
                float k = _newbornScale;
                float over = Mathf.Sin(Mathf.InverseLerp(0.35f, 1f, k) * Mathf.PI) * 0.12f;
                Hatchling.transform.localScale = new Vector3(k + over, k + over * 0.4f, k + over);
            }

            // UI fades.
            _titleGroup.alpha = Mathf.MoveTowards(_titleGroup.alpha, _titleAlpha, dt * 2.2f);
            _panelGroup.alpha = Mathf.MoveTowards(_panelGroup.alpha, _panelAlpha, dt * 4f);
            _choiceGroup.alpha = Mathf.MoveTowards(_choiceGroup.alpha, _choiceAlpha, dt * 5f);

            // Input.
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) Skip();
            if (Phase == Stage.Asking || Phase == Stage.Answered)
            {
                bool advance = kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame;
                if (advance && !LineComplete) _typed = _fullLine.Length;
                if (_choicesOpen)
                {
                    if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Choose(0);
                    else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Choose(1);
                }
            }
        }
    }
}
