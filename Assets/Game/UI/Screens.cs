using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DragonCompanion
{
    /// <summary>Title screen over a slow aerial orbit of Mother Island.</summary>
    public class TitleScreen : MonoBehaviour
    {
        RectTransform _root;
        Button _continue;
        public Action OnNewGame, OnContinue, OnQuit;

        public void Build(RectTransform parent)
        {
            _root = UI.Fill("Title", parent);
            var vignette = UI.Fill("Shade", _root);
            UI.Image(vignette, UIStyle.Glow, new Color(0.05f, 0.08f, 0.2f, 0.0f), false);
            var logoBg = UI.Anchored("LogoGlow", _root, new Vector2(0.5f, 0.74f), Vector2.zero, new Vector2(1300, 420));
            UI.Image(logoBg, UIStyle.Glow, new Color(1f, 0.92f, 0.65f, 0.35f), false);
            var title = UI.TextAt(_root, "Logo", "Dragon Companion", 112, UIStyle.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.78f), Vector2.zero, new Vector2(1500, 150), true, true);
            var outline = title.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.25f, 0.12f, 0.05f, 0.95f);
            outline.effectDistance = new Vector2(4, -4);
            var sub = UI.TextAt(_root, "Sub", "THE LOST ISLES", 46, UIStyle.TextLight, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.68f), Vector2.zero, new Vector2(900, 70), true, true);
            var els = GameData.StarterElements;
            for (int i = 0; i < els.Length; i++)
                UI.Icon(_root, "El" + i, els[i].ToString(), new Vector2(0.5f, 0.6f), new Vector2(-350 + i * 100, 0), 64);

            UI.Button(_root, "New", "New Adventure", new Vector2(0.5f, 0.38f), Vector2.zero, new Vector2(460, 84), () => OnNewGame?.Invoke(), UIStyle.ButtonGold, 34);
            _continue = UI.Button(_root, "Continue", "Continue", new Vector2(0.5f, 0.38f), new Vector2(0, -104), new Vector2(460, 84), () => OnContinue?.Invoke(), UIStyle.ButtonNavy, 32);
            UI.Button(_root, "Quit", "Quit", new Vector2(0.5f, 0.38f), new Vector2(0, -208), new Vector2(460, 84), () => OnQuit?.Invoke(), UIStyle.ButtonNavy, 32);
            UI.TextAt(_root, "Footer", "Vertical slice 0.1  •  Mother Island prototype  •  PC first, Android-ready  •  All art & audio generated procedurally (placeholder)", 20, UIStyle.TextLight, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(1500, 30), false, true);
        }

        public void Show(bool hasSave)
        {
            _root.gameObject.SetActive(true);
            _continue.interactable = hasSave;
            _continue.GetComponent<Image>().sprite = hasSave ? UIStyle.ButtonNavy : UIStyle.ButtonDisabled;
        }

        public void Hide() => _root.gameObject.SetActive(false);

        void Update()
        {
            if (!_root.gameObject.activeSelf) return;
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) OnNewGame?.Invoke();
        }
    }

    /// <summary>
    /// Starter selection: all eight elemental babies on pedestals at the Sky Overlook. The camera frames the
    /// highlighted dragon; the info card explains personality, special move and stats.
    /// </summary>
    public class StarterSelectScreen : MonoBehaviour
    {
        RectTransform _root;
        Text _name, _title, _desc, _skill;
        Image _elementIcon;
        Image[] _statFills;
        Button _choose;
        readonly List<Image> _cards = new List<Image>();
        readonly List<HatchingEgg> _eggs = new List<HatchingEgg>();
        GameObject _stage;
        CameraRig _cam;
        int _index = 2;
        float _vocalCooldown, _hop = 1f;
        public Action<ElementId> OnChosen;
        public Action OnBack;
        public bool IsOpen => _root.gameObject.activeSelf;
        public int Index => _index;
        /// <summary>Eggs on the pedestals (the dragons stay a surprise until one hatches).</summary>
        public int EggCount => _eggs.Count;
        public int DragonCount => _stage != null ? _stage.GetComponentsInChildren<DragonRig>(true).Length : 0;

        public void Build(RectTransform parent, CameraRig cam)
        {
            _cam = cam;
            _root = UI.Fill("StarterSelect", parent);
            var header = UI.Anchored("Header", _root, new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(900, 96));
            UI.Image(header, UIStyle.PanelDark, Color.white);
            UI.Text(header, "T", "Choose your dragon egg", 44, UIStyle.Gold, TextAnchor.MiddleCenter, true, true);

            var card = UI.Anchored("Info", _root, new Vector2(1, 0.5f), new Vector2(-300, 60), new Vector2(520, 680));
            UI.Image(card, UIStyle.PanelParchment, Color.white);
            _elementIcon = UI.Icon(card, "El", "Forest", new Vector2(0.5f, 1), new Vector2(0, -70), 96);
            _name = UI.TextAt(card, "Name", "", 46, UIStyle.TextDark, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -148), new Vector2(480, 60), true);
            _title = UI.TextAt(card, "Title", "", 24, UIStyle.Brown, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -200), new Vector2(480, 34), true);
            _desc = UI.TextAt(card, "Desc", "", 22, UIStyle.TextDark, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -256), new Vector2(460, 90));
            _skill = UI.TextAt(card, "Skill", "", 21, UIStyle.TextDark, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -342), new Vector2(460, 80));
            string[] stats = { "Health", "Power", "Defense", "Speed" };
            _statFills = new Image[stats.Length];
            for (int i = 0; i < stats.Length; i++)
            {
                UI.TextAt(card, stats[i], stats[i], 20, UIStyle.TextDark, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(110, -420 - i * 38), new Vector2(160, 30), true);
                _statFills[i] = UI.Bar(card, "Stat" + i, new Vector2(0, 1), new Vector2(330, -420 - i * 38), new Vector2(260, 20), UIStyle.Gold, out _, 0);
            }
            _choose = UI.Button(card, "Choose", "Choose!", new Vector2(0.5f, 0), new Vector2(0, 56), new Vector2(380, 74), () => Confirm(), UIStyle.ButtonGold, 32);

            var row = UI.Anchored("Cards", _root, new Vector2(0.5f, 0), new Vector2(-260, 90), new Vector2(1180, 130));
            var els = GameData.StarterElements;
            for (int i = 0; i < els.Length; i++)
            {
                int idx = i;
                var b = UI.Button(row, "Card" + i, "", new Vector2(0, 0.5f), new Vector2(70 + i * 148, 0), new Vector2(134, 124), () => Select(idx), UIStyle.ButtonNavy);
                UI.Icon(b.transform, "Icon", els[i].ToString(), new Vector2(0.5f, 0.6f), Vector2.zero, 62);
                string eggName = ElementName(els[i]) + " Egg";
                var label = UI.TextAt(b.transform, "Name", eggName, 20, UIStyle.TextLight, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(126, 26), true, true);
                // Long names ("Mechanical Egg") shrink to fit on one line instead of wrapping out of the card.
                label.verticalOverflow = VerticalWrapMode.Truncate;   // best fit only shrinks when the box clips
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 11;
                label.resizeTextMaxSize = 20;
                _cards.Add(b.GetComponent<Image>());
            }
            UI.TextAt(_root, "Help", "A / D or arrows to browse  •  Enter to hatch  •  Every dragon starts its journey on Forest Isle", 20, UIStyle.TextLight, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(-260, 24), new Vector2(1200, 30), false, true);
            _root.gameObject.SetActive(false);
        }

        public void Show()
        {
            _root.gameObject.SetActive(true);
            BuildStage();
            Select(_index);
        }

        public void Hide()
        {
            _root.gameObject.SetActive(false);
            if (_stage != null) Destroy(_stage);
            _eggs.Clear();
        }

        static string ElementName(ElementId e) => e.ToString();

        void BuildStage()
        {
            if (_stage != null) Destroy(_stage);
            _eggs.Clear();
            _stage = new GameObject("StarterStage");
            Vector3 c = IslandBuilder.OnGround(MotherIslandLayout.OverlookCenter);
            var pedestal = new MeshBuilder();
            Color stone = ColorUtil.Hex("#E3D8C4");
            pedestal.Lathe(new List<Vector2> { new Vector2(0.42f, 0), new Vector2(0.38f, 0.08f), new Vector2(0.3f, 0.12f), new Vector2(0.3f, 0.32f), new Vector2(0.4f, 0.36f), new Vector2(0.4f, 0.42f) }, 16, (t, u) => t > 0.7f ? stone.Lighten(0.1f) : stone);
            pedestal.Disc(new Vector3(0, 0.42f, 0), 0.4f, 16, stone.Lighten(0.15f), true);
            var pedMesh = pedestal.ToMesh("Pedestal");
            var els = GameData.StarterElements;
            for (int i = 0; i < els.Length; i++)
            {
                float a = Mathf.Lerp(205f, 335f, i / (float)(els.Length - 1)) * Mathf.Deg2Rad;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 2.7f;
                PropFactory.Spawn("Pedestal", pedMesh, MaterialLibrary.VertexToon(0.8f), p, Quaternion.identity, Vector3.one, _stage.transform);
                // The same egg the hatching scene cracks open; the dragon inside stays a surprise.
                var egg = HatchingEgg.Create(els[i], 1000 + i * 37);
                egg.transform.SetParent(_stage.transform, true);
                egg.transform.position = p + Vector3.up * 0.42f;
                egg.transform.rotation = Quaternion.LookRotation(new Vector3(c.x, 0, c.z + 1.5f) - new Vector3(p.x, 0, p.z));
                egg.transform.localScale = Vector3.one * 1.15f;
                VfxFactory.ElementAura(egg.transform, els[i]);
                _eggs.Add(egg);
            }
        }

        public void Select(int i)
        {
            _index = (i + _eggs.Count) % Mathf.Max(1, _eggs.Count);
            var el = GameData.StarterElements[_index];
            var def = GameData.Dragons[el];
            var skill = GameData.Ability(def.skillAbility);
            _elementIcon.sprite = IconLibrary.Get(el.ToString());
            _name.text = ElementName(el) + " Dragon Egg";
            _title.text = def.personality + " " + ElementName(el) + " dragon";
            _desc.text = def.description;
            _skill.text = "<b>Special move:</b> " + skill.displayName + "\n<size=18>" + skill.description + "</size>";
            _statFills[0].fillAmount = def.stats.health / 130f;
            _statFills[1].fillAmount = def.stats.power / 15f;
            _statFills[2].fillAmount = def.stats.defense / 10f;
            _statFills[3].fillAmount = def.stats.moveSpeed / 6f;
            _choose.GetComponentInChildren<Text>().text = "Hatch this egg!";
            for (int k = 0; k < _cards.Count; k++) _cards[k].sprite = k == _index ? UIStyle.ButtonGold : UIStyle.ButtonNavy;
            if (_eggs.Count > _index)
            {
                var egg = _eggs[_index];
                _hop = 0f;
                _cam.SetOverride(egg.transform.position + Vector3.up * 0.34f + new Vector3(-0.7f, 0, 0), 4.3f, 15f, 180f);
                if (_vocalCooldown <= 0f)
                {
                    // A tiny peep from inside the shell.
                    GameSession.Instance?.Audio?.PlayDragonVocal("happy", el, def.voicePitch * 1.25f, egg.transform.position);
                    _vocalCooldown = 0.25f;
                }
            }
            GameEvents.RaiseUiSound("click");
        }

        public void SelectElement(ElementId element)
        {
            int i = System.Array.IndexOf(GameData.StarterElements, element);
            if (i >= 0) Select(i);
        }

        public void Confirm()
        {
            var el = GameData.StarterElements[_index];
            OnChosen?.Invoke(el);
        }

        void Update()
        {
            if (!IsOpen) return;
            _vocalCooldown -= Time.deltaTime;
            _hop += Time.deltaTime;
            float t = Time.time;
            for (int i = 0; i < _eggs.Count; i++)
            {
                var egg = _eggs[i];
                if (egg == null) continue;
                bool sel = i == _index;
                // Every egg rocks a little; the chosen one wiggles, hops once and glows from inside.
                float amp = sel ? 1f : 0.35f;
                float wiggle = sel ? Mathf.Sin(t * 9f) * Mathf.Max(0f, Mathf.Sin(t * 1.3f)) * 9f : 0f;
                egg.Pivot.localRotation = Quaternion.Euler(Mathf.Sin(t * 2.1f + i) * 3f * amp, 0f, Mathf.Sin(t * 1.7f + i * 1.3f) * 4f * amp + wiggle);
                float hop = sel ? Mathf.Sin(Mathf.Clamp01(_hop / 0.35f) * Mathf.PI) * 0.06f : 0f;
                egg.Pivot.localPosition = Vector3.up * hop;
                egg.transform.localScale = Vector3.one * Mathf.Lerp(egg.transform.localScale.x, sel ? 1.3f : 1.15f, Time.deltaTime * 6f);
                egg.Material.SetFloat("_Glow", sel ? 0.35f + 0.15f * Mathf.Sin(t * 3f) : 0.04f);
            }
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) Select(_index - 1);
            if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) Select(_index + 1);
            if (kb.enterKey.wasPressedThisFrame) Confirm();
            if (kb.escapeKey.wasPressedThisFrame) OnBack?.Invoke();
        }
    }
}
