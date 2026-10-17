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
        readonly List<DragonRig> _dragons = new List<DragonRig>();
        GameObject _stage;
        CameraRig _cam;
        int _index = 2;
        float _vocalCooldown;
        public Action<ElementId> OnChosen;
        public Action OnBack;
        public bool IsOpen => _root.gameObject.activeSelf;
        public int Index => _index;

        public void Build(RectTransform parent, CameraRig cam)
        {
            _cam = cam;
            _root = UI.Fill("StarterSelect", parent);
            var header = UI.Anchored("Header", _root, new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(900, 96));
            UI.Image(header, UIStyle.PanelDark, Color.white);
            UI.Text(header, "T", "Choose your baby dragon", 44, UIStyle.Gold, TextAnchor.MiddleCenter, true, true);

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
                UI.TextAt(b.transform, "Name", GameData.Dragons[els[i]].defaultName, 20, UIStyle.TextLight, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(130, 28), true, true);
                _cards.Add(b.GetComponent<Image>());
            }
            UI.TextAt(_root, "Help", "A / D or arrows to browse  •  Enter to choose  •  Every dragon starts its journey on Forest Isle", 20, UIStyle.TextLight, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(-260, 24), new Vector2(1200, 30), false, true);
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
            _dragons.Clear();
        }

        void BuildStage()
        {
            if (_stage != null) Destroy(_stage);
            _dragons.Clear();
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
                var d = DragonFactory.Create(els[i], GameData.Dragons[els[i]].defaultName);
                d.transform.SetParent(_stage.transform, true);
                d.transform.position = p + Vector3.up * 0.42f;
                d.transform.rotation = Quaternion.LookRotation(new Vector3(c.x, 0, c.z + 1.5f) - new Vector3(p.x, 0, p.z));
                VfxFactory.ElementAura(d.Model, els[i]);
                _dragons.Add(d);
            }
        }

        public void Select(int i)
        {
            _index = (i + _dragons.Count) % Mathf.Max(1, _dragons.Count);
            var el = GameData.StarterElements[_index];
            var def = GameData.Dragons[el];
            var skill = GameData.Ability(def.skillAbility);
            _elementIcon.sprite = IconLibrary.Get(el.ToString());
            _name.text = def.defaultName;
            _title.text = def.title + "  •  " + def.personality;
            _desc.text = def.description;
            _skill.text = "<b>Special move:</b> " + skill.displayName + "\n<size=18>" + skill.description + "</size>";
            _statFills[0].fillAmount = def.stats.health / 130f;
            _statFills[1].fillAmount = def.stats.power / 15f;
            _statFills[2].fillAmount = def.stats.defense / 10f;
            _statFills[3].fillAmount = def.stats.moveSpeed / 6f;
            _choose.GetComponentInChildren<Text>().text = "Choose " + def.defaultName + "!";
            for (int k = 0; k < _cards.Count; k++) _cards[k].sprite = k == _index ? UIStyle.ButtonGold : UIStyle.ButtonNavy;
            if (_dragons.Count > _index)
            {
                var d = _dragons[_index];
                d.PlayHappy();
                _cam.SetOverride(d.transform.position + Vector3.up * 0.32f + new Vector3(-0.55f, 0, 0), 3.4f, 14f, 180f);
                if (_vocalCooldown <= 0f)
                {
                    GameSession.Instance?.Audio?.PlayDragonVocal("happy", el, def.voicePitch, d.transform.position);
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
            for (int i = 0; i < _dragons.Count; i++)
            {
                var d = _dragons[i];
                if (d == null) continue;
                // Look at the camera; the selected one bounces.
                d.LookPoint = _cam.Camera.transform.position;
                d.transform.localScale = Vector3.one * Mathf.Lerp(d.transform.localScale.x, i == _index ? 1.12f : 1f, Time.deltaTime * 6f);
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
