using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DragonCompanion
{
    /// <summary>Bottom dialogue box: speaker plate, typewriter subtitles, continue hint and choice buttons.</summary>
    public class DialogueUI : MonoBehaviour
    {
        GameSession _s;
        RectTransform _box;
        Text _name, _role, _body, _hint;
        Image _portraitIcon;
        RectTransform _choices;
        readonly List<Button> _choiceButtons = new List<Button>();
        string _full = "";
        float _shown;
        bool _typing;
        public const float CharsPerSecond = 48f;

        public void Build(GameSession s, UIRoot root)
        {
            _s = s;
            var rt = (RectTransform)transform;
            _box = UI.Anchored("DialogueBox", rt, new Vector2(0.5f, 0), new Vector2(0, 200), new Vector2(1240, 250));
            UI.Image(_box, UIStyle.PanelParchment, new Color(1, 1, 1, 0.97f), true, true);
            var clickArea = _box.gameObject.AddComponent<Button>();
            clickArea.transition = Selectable.Transition.None;
            clickArea.onClick.AddListener(AdvanceOrComplete);

            var plate = UI.Anchored("NamePlate", _box, new Vector2(0, 1), new Vector2(230, 6), new Vector2(380, 64));
            UI.Image(plate, UIStyle.PanelDark, Color.white);
            _portraitIcon = UI.Icon(plate, "Icon", "talk", new Vector2(0, 0.5f), new Vector2(36, 0), 46);
            _name = UI.TextAt(plate, "Name", "", 28, UIStyle.Gold, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(214, 8), new Vector2(300, 40), true, true);
            _role = UI.TextAt(plate, "Role", "", 16, UIStyle.TextLight, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(214, -18), new Vector2(300, 24), false, true);
            _body = UI.TextAt(_box, "Body", "", 31, UIStyle.TextDark, TextAnchor.UpperLeft, new Vector2(0.5f, 0.5f), new Vector2(0, -16), new Vector2(1160, 170));
            _hint = UI.TextAt(_box, "Hint", "Space / E / Click to continue", 18, UIStyle.TextMuted, TextAnchor.LowerRight, new Vector2(1, 0), new Vector2(-150, 22), new Vector2(280, 30));
            _choices = UI.Anchored("Choices", _box, new Vector2(1, 1), new Vector2(-300, 120), new Vector2(560, 220));
            _box.gameObject.SetActive(false);

            s.Dialogue.LineShown += OnLine;
            s.Dialogue.ChoicesShown += OnChoices;
            s.Dialogue.Ended += () => _box.gameObject.SetActive(false);
        }

        void OnLine(DialogueLine line, string text)
        {
            _box.gameObject.SetActive(true);
            ClearChoices();
            _full = text;
            _shown = 0f;
            _typing = true;
            _body.text = "";
            _hint.gameObject.SetActive(false);
            string speakerName, role, icon;
            float pitch = 1f;
            if (line.speaker == "dragon")
            {
                speakerName = _s.DragonName;
                role = (GameData.Dragons.TryGetValue(_s.StarterElement, out var dd) ? dd.title : "Dragon");
                icon = _s.StarterElement.ToString();
                _s.Audio?.PlayDragonVocal("happy", _s.StarterElement, dd != null ? dd.voicePitch : 1f, _s.Dragon.transform.position);
                _s.Dragon?.PlayHappy();
            }
            else if (GameData.Npcs.TryGetValue(line.speaker, out var npc))
            {
                speakerName = npc.displayName;
                role = npc.role;
                icon = "talk";
                pitch = npc.voicePitch;
                _s.Audio?.PlayVoice(npc.id, pitch, text);
            }
            else { speakerName = line.speaker; role = ""; icon = "talk"; }
            _name.text = speakerName;
            _role.text = role;
            _portraitIcon.sprite = IconLibrary.Get(icon);
            GameEvents.RaiseDialogueVoice(line.speaker, text);
        }

        void OnChoices(DialogueChoice[] choices)
        {
            CompleteTyping();
            ClearChoices();
            _hint.gameObject.SetActive(false);
            for (int i = 0; i < choices.Length; i++)
            {
                int idx = i;
                var b = UI.Button(_choices, "Choice" + i, (i + 1) + ".  " + choices[i].text, new Vector2(0.5f, 1), new Vector2(0, -36 - i * 74), new Vector2(540, 62),
                    () => _s.Dialogue.Choose(idx), i == 0 ? UIStyle.ButtonGold : UIStyle.ButtonNavy, 24);
                _choiceButtons.Add(b);
            }
        }

        void ClearChoices()
        {
            foreach (var b in _choiceButtons) if (b != null) Destroy(b.gameObject);
            _choiceButtons.Clear();
        }

        void CompleteTyping()
        {
            _typing = false;
            _shown = _full.Length;
            _body.text = _full;
            _hint.gameObject.SetActive(!_s.Dialogue.ShowingChoices);
        }

        /// <summary>First press completes the typewriter line; next press advances.</summary>
        public void AdvanceOrComplete()
        {
            if (!_s.Dialogue.Active || _s.Dialogue.ShowingChoices) return;
            if (_typing) { CompleteTyping(); return; }
            _s.Dialogue.Advance();
        }

        void Update()
        {
            if (!_box.gameObject.activeSelf) return;
            if (_typing)
            {
                _shown += Time.unscaledDeltaTime * CharsPerSecond;
                int n = Mathf.Min(_full.Length, Mathf.FloorToInt(_shown));
                _body.text = _full.Substring(0, n);
                if (n >= _full.Length) CompleteTyping();
            }
            // Number keys pick dialogue choices.
            var kb = Keyboard.current;
            if (_s.Dialogue.ShowingChoices && kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) _s.Dialogue.Choose(0);
                else if (kb.digit2Key.wasPressedThisFrame) _s.Dialogue.Choose(1);
                else if (kb.digit3Key.wasPressedThisFrame) _s.Dialogue.Choose(2);
            }
            if (_hint.gameObject.activeSelf) UI.SetAlpha(_hint, 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 4f));
        }
    }

    /// <summary>World-anchored UI: building banners (like the island map), nameplates, floating numbers.</summary>
    public class WorldUI : MonoBehaviour
    {
        GameSession _s;
        RectTransform _rt;

        class Label { public RectTransform Rt; public Vector3 World; public CanvasGroup G; public string Zone; }
        class Plate { public RectTransform Rt; public Image Hp; public Text Name; public CanvasGroup G; }
        class Floater { public RectTransform Rt; public Text T; public Vector3 World; public float Age; public float Life; public Vector2 Drift; }

        readonly List<Label> _labels = new List<Label>();
        readonly Dictionary<EnemyController, Plate> _enemyPlates = new Dictionary<EnemyController, Plate>();
        readonly Dictionary<NpcController, Plate> _npcPlates = new Dictionary<NpcController, Plate>();
        readonly List<Floater> _floaters = new List<Floater>();

        public void Bind(GameSession s, UIRoot root)
        {
            _s = s;
            _rt = (RectTransform)transform;
            foreach (var l in s.Island.Labels) AddLabel(l, MotherIslandLayout.ZoneId);
            GameEvents.FloatingText += AddFloater;
            GameEvents.ZoneChanged += OnZoneChanged;
        }

        /// <summary>Isle banners come and go with the isle; Mother Island's stay.</summary>
        void OnZoneChanged(string zone)
        {
            for (int i = _labels.Count - 1; i >= 0; i--)
                if (_labels[i].Zone != MotherIslandLayout.ZoneId) { Destroy(_labels[i].Rt.gameObject); _labels.RemoveAt(i); }
            // Mother Island labels added after Bind (waystone, new districts).
            foreach (var l in _s.Island.Labels)
            {
                bool have = false;
                foreach (var x in _labels) if (x.Rt.name == "Label_" + l.Id) have = true;
                if (!have) AddLabel(l, MotherIslandLayout.ZoneId);
            }
            if (_s.CurrentIsle != null) foreach (var l in _s.CurrentIsle.Labels) AddLabel(l, _s.CurrentIsle.Def.id);
        }

        void AddLabel(WorldLabelInfo info, string zone)
        {
            var rt = UI.Anchored("Label_" + info.Id, _rt, new Vector2(0, 0), Vector2.zero, new Vector2(330, 58));
            rt.pivot = new Vector2(0.5f, 0.5f);
            UI.Image(rt, UIStyle.PanelDark, new Color(1, 1, 1, 0.95f));
            UI.Icon(rt, "Icon", info.Icon, new Vector2(0, 0.5f), new Vector2(34, 0), 42);
            var t = UI.TextAt(rt, "Text", info.Text, 26, UIStyle.TextLight, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(18, 0), new Vector2(260, 50), true, true);
            _labels.Add(new Label { Rt = rt, World = info.Position, G = UI.Group(rt.gameObject), Zone = zone });
        }

        Plate MakePlate(string name, bool hp, Color nameColor)
        {
            var rt = UI.Anchored("Plate", _rt, Vector2.zero, Vector2.zero, new Vector2(320, hp ? 46 : 32));
            rt.pivot = new Vector2(0.5f, 0f);
            var p = new Plate { Rt = rt, G = UI.Group(rt.gameObject) };
            p.Name = UI.TextAt(rt, "Name", name, 20, nameColor, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(320, 26), true, true);
            p.Name.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (hp) p.Hp = UI.Bar(rt, "HP", new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(130, 14), UIStyle.Health, out _, 0);
            return p;
        }

        void AddFloater(Vector3 world, string text, Color color, float scale)
        {
            var rt = UI.Anchored("Float", _rt, Vector2.zero, Vector2.zero, new Vector2(320, 60));
            rt.pivot = new Vector2(0.5f, 0.5f);
            var t = UI.Text(rt, "T", text, Mathf.RoundToInt(34 * scale), color, TextAnchor.MiddleCenter, true, true);
            _floaters.Add(new Floater { Rt = rt, T = t, World = world, Life = text == "!" ? 0.9f : 1.2f, Drift = new Vector2(Random.Range(-30f, 30f), 0) });
        }

        bool ToCanvas(Vector3 world, out Vector2 pos, out float depth)
        {
            var cam = _s.Cam.Camera;
            Vector3 sp = cam.WorldToScreenPoint(world);
            depth = sp.z;
            pos = Vector2.zero;
            if (sp.z <= 0.1f) return false;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_rt, sp, null, out var local);
            pos = local + _rt.rect.size * 0.5f;   // anchors are bottom-left
            return true;
        }

        void LateUpdate()
        {
            if (_s == null || !_s.Running || _s.Cam == null) return;
            float dt = Time.deltaTime;

            string zoneNow = _s.ZoneId;
            foreach (var l in _labels)
            {
                bool vis = l.Zone == zoneNow && (l.Zone == MotherIslandLayout.ZoneId || _s.Fog.IsRevealed(zoneNow, l.World.x, l.World.z)) && ToCanvas(l.World, out _, out _);
                Vector2 p = Vector2.zero; float depth = 0f;
                if (vis) ToCanvas(l.World, out p, out depth);
                l.Rt.gameObject.SetActive(vis);
                if (!vis) continue;
                l.Rt.anchoredPosition = p;
                float k = Mathf.Clamp(22f / depth, 0.55f, 1.05f);
                l.Rt.localScale = Vector3.one * k;
                // Fade labels that sit right on top of the player to keep the action readable.
                l.G.alpha = Mathf.Clamp01((depth - 6f) / 6f);
            }

            // Enemy nameplates (HP + rank) — only when engaged, targeted or nearby.
            var seen = new HashSet<EnemyController>();
            foreach (var e in _s.Enemies)
            {
                if (e == null || e.Combatant == null) continue;
                seen.Add(e);
                bool strong = e.Def.Rank > _s.Progress.Rank && !e.IsBoss;
                if (!_enemyPlates.TryGetValue(e, out var plate))
                {
                    plate = MakePlate($"{e.Def.displayName}  [{GameData.RankLabel(e.Def.Rank)}]" + (strong ? "  <color=#FF6B6B>too strong!</color>" : ""), true, ColorUtil.Hex("#FFB4A8"));
                    _enemyPlates[e] = plate;
                }
                float dist = Vector3.Distance(e.transform.position, _s.Player.transform.position);
                bool show = !e.IsBoss && e.Current != EnemyController.State.Calmed && (dist < 12f || e.Engaged || _s.Target == e.Combatant);
                Vector2 pos = Vector2.zero;
                bool vis = show && ToCanvas(e.transform.position + Vector3.up * Mathf.Max(1.25f, e.Rig.Height + 0.3f), out pos, out _);
                plate.Rt.gameObject.SetActive(vis);
                if (!vis) continue;
                plate.Rt.anchoredPosition = pos;
                plate.Hp.fillAmount = Mathf.Lerp(plate.Hp.fillAmount, e.Combatant.HpFraction, 0.3f);
                plate.Name.color = _s.Target == e.Combatant ? UIStyle.Yellow : strong ? ColorUtil.Hex("#FF8A8A") : ColorUtil.Hex("#FFB4A8");
            }
            var dead = new List<EnemyController>();
            foreach (var kv in _enemyPlates) if (!seen.Contains(kv.Key)) { Destroy(kv.Value.Rt.gameObject); dead.Add(kv.Key); }
            foreach (var d in dead) _enemyPlates.Remove(d);

            var goneNpcs = new List<NpcController>();
            foreach (var kv in _npcPlates) if (kv.Key == null || !_s.Npcs.ContainsValue(kv.Key)) goneNpcs.Add(kv.Key);
            foreach (var g in goneNpcs) { if (_npcPlates[g].Rt != null) Destroy(_npcPlates[g].Rt.gameObject); _npcPlates.Remove(g); }
            foreach (var n in _s.Npcs.Values)
            {
                if (n == null) continue;
                if (!_npcPlates.TryGetValue(n, out var plate))
                {
                    plate = MakePlate(n.Def.displayName, false, UIStyle.TextLight);
                    _npcPlates[n] = plate;
                }
                float dist = Vector3.Distance(n.transform.position, _s.Player.transform.position);
                Vector2 pos = Vector2.zero;
                bool vis = dist < 14f && !_s.Dialogue.Active && ToCanvas(n.transform.position + Vector3.up * 2.75f, out pos, out _);
                plate.Rt.gameObject.SetActive(vis);
                if (vis) plate.Rt.anchoredPosition = pos;
            }

            for (int i = _floaters.Count - 1; i >= 0; i--)
            {
                var f = _floaters[i];
                f.Age += dt;
                if (f.Age > f.Life) { Destroy(f.Rt.gameObject); _floaters.RemoveAt(i); continue; }
                bool vis = ToCanvas(f.World, out var pos, out _);
                f.Rt.gameObject.SetActive(vis);
                float k = f.Age / f.Life;
                f.Rt.anchoredPosition = pos + new Vector2(f.Drift.x * k, 70f * (1f - (1f - k) * (1f - k)));
                float pop = f.Age < 0.12f ? 1f + (0.12f - f.Age) * 4f : 1f;
                f.Rt.localScale = Vector3.one * pop;
                UI.SetAlpha(f.T, Mathf.Clamp01((f.Life - f.Age) / 0.35f));
            }
        }
    }
}
