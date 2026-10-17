using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace DragonCompanion
{
    /// <summary>Renders a live 3D portrait of a character (only its own layer) into a RenderTexture.</summary>
    public class PortraitCamera : MonoBehaviour
    {
        public Transform Subject;
        public Vector3 LocalOffset;
        public float LookHeight;
        public RenderTexture Texture { get; private set; }
        Camera _cam;

        public static PortraitCamera Create(string name, int layer, float fov, int size = 256)
        {
            var go = new GameObject(name);
            var pc = go.AddComponent<PortraitCamera>();
            pc.Texture = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { name = name + "_RT", antiAliasing = 2 };
            var cam = go.AddComponent<Camera>();
            cam.cullingMask = 1 << layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 20f;
            cam.targetTexture = pc.Texture;
            cam.depth = -5;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;
            pc._cam = cam;
            return pc;
        }

        void LateUpdate()
        {
            _cam.enabled = Subject != null;
            if (Subject == null) return;
            Vector3 pos = Subject.position + Subject.rotation * LocalOffset;
            transform.position = pos;
            transform.LookAt(Subject.position + Vector3.up * LookHeight);
        }

        void OnDestroy() { if (Texture != null) Texture.Release(); }
    }

    /// <summary>The in-game HUD (PC layout; touch controls are layered separately by TouchControls).</summary>
    public class HudController : MonoBehaviour
    {
        GameSession _s;
        UIRoot _root;

        Image _hp, _mp, _st, _dragonHp, _xp;
        Text _hpText, _mpText, _stText, _dragonHpText, _xpText;
        Text _playerName, _dragonName, _rankLetter, _winsText, _coins;
        Image _dragonElement;
        Image[] _hearts;
        RawImage _playerPortrait, _dragonPortrait;
        PortraitCamera _playerCam, _dragonCam;
        Text _dragonState;

        RectTransform _questPanel;
        Text _questTitle, _questBody;

        class Slot { public Image Icon, Cooldown, Frame; public Text Key, Count, Name; public RectTransform Rt; }
        readonly List<Slot> _slots = new List<Slot>();

        RectTransform _prompt;
        Text _promptText;
        Image _promptIcon;

        RectTransform _targetFrame;
        Text _targetName, _targetRank;
        Image _targetHp, _targetElement;

        Text _caption;
        float _captionT;

        Minimap _minimap;
        RectTransform _questArrow;

        RectTransform _bossFrame;
        Text _bossName, _bossPhase;
        Image _bossHp, _bossShield;
        EnemyController _boss;

        public void Build(GameSession s, UIRoot root)
        {
            _s = s;
            _root = root;
            var rt = (RectTransform)transform;

            // ---------------------------------------------------------------- player frame
            var pf = UI.Panel("PlayerFrame", rt, new Vector2(0, 1), new Vector2(232, -84), new Vector2(430, 140), UIStyle.PanelDark, new Color(1, 1, 1, 0.92f), false);
            var portraitBg = UI.Panel("Portrait", pf.transform, new Vector2(0, 0.5f), new Vector2(70, 0), new Vector2(150, 150), UIStyle.Circle, Color.white, false);
            _playerPortrait = AddRaw(portraitBg.rectTransform, 132);
            _playerName = UI.TextAt(pf.transform, "Name", "Tamer", 26, UIStyle.Gold, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(290, -28), new Vector2(250, 34), true, true);
            _hp = UI.Bar(pf.transform, "HP", new Vector2(0, 1), new Vector2(290, -62), new Vector2(250, 26), UIStyle.Health, out _hpText, 17);
            _mp = UI.Bar(pf.transform, "MP", new Vector2(0, 1), new Vector2(290, -92), new Vector2(250, 22), UIStyle.Mana, out _mpText, 15);
            _st = UI.Bar(pf.transform, "ST", new Vector2(0, 1), new Vector2(290, -118), new Vector2(250, 18), UIStyle.Stamina, out _stText, 13);

            // ---------------------------------------------------------------- dragon frame
            var df = UI.Panel("DragonFrame", rt, new Vector2(0, 1), new Vector2(200, -238), new Vector2(370, 120), UIStyle.PanelDark, new Color(1, 1, 1, 0.92f), false);
            var dportBg = UI.Panel("Portrait", df.transform, new Vector2(0, 0.5f), new Vector2(58, 0), new Vector2(124, 124), UIStyle.Circle, Color.white, false);
            _dragonPortrait = AddRaw(dportBg.rectTransform, 108);
            _dragonName = UI.TextAt(df.transform, "Name", "Sprout", 24, UIStyle.Gold, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(240, -26), new Vector2(200, 32), true, true);
            _dragonElement = UI.Icon(df.transform, "Element", "Forest", new Vector2(1, 1), new Vector2(-26, -24), 34);
            _dragonHp = UI.Bar(df.transform, "HP", new Vector2(0, 1), new Vector2(240, -58), new Vector2(210, 22), UIStyle.Health, out _dragonHpText, 15);
            _hearts = new Image[5];
            for (int i = 0; i < 5; i++) _hearts[i] = UI.Icon(df.transform, "Heart" + i, "heart", new Vector2(0, 1), new Vector2(140 + i * 30, -88), 28);
            _dragonState = UI.TextAt(df.transform, "State", "", 17, UIStyle.TextLight, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(322, -88), new Vector2(84, 26), false, true);

            // ---------------------------------------------------------------- minimap + rank (top right)
            _minimap = gameObject.AddComponent<Minimap>();
            _minimap.Build(s, rt, new Vector2(1, 1), new Vector2(-150, -150), 250);

            var rank = UI.Panel("Rank", rt, new Vector2(1, 1), new Vector2(-150, -318), new Vector2(270, 74), UIStyle.PanelDark, new Color(1, 1, 1, 0.92f), false);
            var badge = UI.Panel("Badge", rank.transform, new Vector2(0, 0.5f), new Vector2(40, 0), new Vector2(84, 84), UIStyle.CircleGold, Color.white, false);
            _rankLetter = UI.Text(badge.transform, "Letter", "F", 40, UIStyle.TextDark, TextAnchor.MiddleCenter, true);
            _xp = UI.Bar(rank.transform, "XP", new Vector2(0, 1), new Vector2(158, -26), new Vector2(150, 18), UIStyle.Xp, out _xpText, 12);
            _winsText = UI.TextAt(rank.transform, "Wins", "", 18, UIStyle.TextLight, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(160, -54), new Vector2(160, 26), false, true);

            // ---------------------------------------------------------------- quest tracker (right)
            _questPanel = UI.Anchored("Quest", rt, new Vector2(1, 1), new Vector2(-190, -470), new Vector2(350, 190));
            UI.Image(_questPanel, UIStyle.PanelDark, new Color(1, 1, 1, 0.85f));
            UI.Icon(_questPanel, "Icon", "scroll", new Vector2(0, 1), new Vector2(30, -30), 40);
            _questTitle = UI.TextAt(_questPanel, "Title", "", 24, UIStyle.Gold, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(196, -30), new Vector2(290, 40), true, true);
            _questTitle.resizeTextForBestFit = true;
            _questTitle.resizeTextMinSize = 14;
            _questTitle.resizeTextMaxSize = 24;
            _questTitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            _questBody = UI.TextAt(_questPanel, "Body", "", 20, UIStyle.TextLight, TextAnchor.UpperLeft, new Vector2(0.5f, 1), new Vector2(0, -104), new Vector2(316, 110), false, true);

            // ---------------------------------------------------------------- ability bar (bottom centre)
            var bar = UI.Anchored("AbilityBar", rt, new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(640, 116));
            UI.Image(bar, UIStyle.PanelDark, new Color(1, 1, 1, 0.9f));
            string[] keys = { "1", "2", "3", "4", "Space" };
            for (int i = 0; i < 5; i++)
            {
                var slot = new Slot();
                slot.Rt = UI.Anchored("Slot" + i, bar, new Vector2(0, 0.5f), new Vector2(72 + i * 124, 6), new Vector2(98, 98));
                slot.Frame = UI.Image(slot.Rt, UIStyle.CircleGold, Color.white);
                slot.Icon = UI.Icon(slot.Rt, "Icon", "spark", new Vector2(0.5f, 0.5f), Vector2.zero, 64);
                var cdRt = UI.Fill("Cooldown", slot.Rt, 6);
                slot.Cooldown = cdRt.gameObject.AddComponent<Image>();
                slot.Cooldown.sprite = TextureFactory.Circle("ui_cd", Color.white, Color.white, 128, 0);
                slot.Cooldown.type = Image.Type.Filled;
                slot.Cooldown.fillMethod = Image.FillMethod.Radial360;
                slot.Cooldown.fillOrigin = 2;
                slot.Cooldown.fillClockwise = false;
                slot.Cooldown.color = new Color(0.05f, 0.06f, 0.12f, 0.7f);
                slot.Cooldown.raycastTarget = false;
                var keyBg = UI.Panel("KeyBg", slot.Rt, new Vector2(0.5f, 1f), new Vector2(0, 2), new Vector2(i == 4 ? 70 : 34, 30), UIStyle.Pill, Color.white, false);
                slot.Key = UI.Text(keyBg.transform, "Key", keys[i], 18, UIStyle.Gold, TextAnchor.MiddleCenter, true);
                slot.Count = UI.TextAt(slot.Rt, "Count", "", 20, UIStyle.TextLight, TextAnchor.LowerRight, new Vector2(1, 0), new Vector2(-26, 22), new Vector2(60, 30), true, true);
                slot.Name = UI.TextAt(slot.Rt, "Name", "", 15, UIStyle.TextLight, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, -8), new Vector2(130, 22), false, true);
                int idx = i;
                var btn = slot.Rt.gameObject.AddComponent<Button>();
                btn.targetGraphic = slot.Frame;
                btn.onClick.AddListener(() => OnSlotClicked(idx));
                _slots.Add(slot);
            }

            // ---------------------------------------------------------------- interaction prompt
            _prompt = UI.Anchored("Prompt", rt, new Vector2(0.5f, 0), new Vector2(0, 182), new Vector2(520, 60));
            UI.Image(_prompt, UIStyle.Pill, new Color(1, 1, 1, 0.95f), true, true);
            var promptBtn = _prompt.gameObject.AddComponent<Button>();
            promptBtn.onClick.AddListener(() => _s.FocusInteractable?.OnInteract?.Invoke());
            var keyPill = UI.Panel("Key", _prompt, new Vector2(0, 0.5f), new Vector2(36, 0), new Vector2(44, 40), UIStyle.ButtonGold, Color.white, false);
            UI.Text(keyPill.transform, "K", "E", 24, UIStyle.TextDark, TextAnchor.MiddleCenter, true);
            _promptIcon = UI.Icon(_prompt, "Icon", "talk", new Vector2(0, 0.5f), new Vector2(92, 0), 38);
            _promptText = UI.TextAt(_prompt, "Text", "", 25, UIStyle.TextLight, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(300, 0), new Vector2(380, 50), false, true);

            // ---------------------------------------------------------------- target frame
            _targetFrame = UI.Anchored("Target", rt, new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(460, 86));
            UI.Image(_targetFrame, UIStyle.PanelDark, new Color(1, 1, 1, 0.92f));
            _targetElement = UI.Icon(_targetFrame, "Element", "Forest", new Vector2(0, 0.5f), new Vector2(42, 0), 50);
            _targetName = UI.TextAt(_targetFrame, "Name", "", 24, UIStyle.TextLight, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(240, -24), new Vector2(300, 32), true, true);
            var tb = UI.Panel("RankBadge", _targetFrame, new Vector2(1, 0.5f), new Vector2(-36, 0), new Vector2(54, 54), UIStyle.CircleGold, Color.white, false);
            _targetRank = UI.Text(tb.transform, "R", "F", 26, UIStyle.TextDark, TextAnchor.MiddleCenter, true);
            _targetHp = UI.Bar(_targetFrame, "HP", new Vector2(0, 1), new Vector2(232, -58), new Vector2(300, 20), UIStyle.Health, out _, 0);

            // ---------------------------------------------------------------- menu buttons (bottom right) & coins
            string[] icons = { "ring", "journal", "map", "rank", "settings" };
            string[] labels = { "I", "J", "M", "R", "Esc" };
            PanelId[] ids = { PanelId.Ring, PanelId.Journal, PanelId.Map, PanelId.Rank, PanelId.Settings };
            for (int i = 0; i < icons.Length; i++)
            {
                var id = ids[i];
                var b = UI.Button(rt, "Menu" + i, "", new Vector2(1, 0), new Vector2(-60 - (icons.Length - 1 - i) * 84, 56), new Vector2(74, 74), () => _root.Panels.Toggle(id), UIStyle.ButtonNavy);
                UI.Icon(b.transform, "Icon", icons[i], new Vector2(0.5f, 0.5f), new Vector2(0, 4), 46);
                UI.TextAt(b.transform, "Key", labels[i], 14, UIStyle.Gold, TextAnchor.LowerCenter, new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(60, 20), true, true);
            }
            var coins = UI.Panel("Coins", rt, new Vector2(1, 0), new Vector2(-120, 128), new Vector2(200, 46), UIStyle.Pill, Color.white, false);
            UI.Icon(coins.transform, "Coin", "coin", new Vector2(0, 0.5f), new Vector2(26, 0), 34);
            _coins = UI.TextAt(coins.transform, "Text", "0", 24, UIStyle.Gold, TextAnchor.MiddleRight, new Vector2(1, 0.5f), new Vector2(-60, 0), new Vector2(110, 40), true, true);

            _caption = UI.TextAt(rt, "Caption", "", 22, UIStyle.Yellow, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(240, 210), new Vector2(420, 34), false, true);

            // Quest direction arrow around the player (screen space).
            _questArrow = UI.Anchored("QuestArrow", rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44, 44));
            var arrowImg = UI.Image(_questArrow, IconLibrary.Get("pin"), Color.white, false);
            arrowImg.preserveAspect = true;

            // Portrait cameras.
            _playerCam = PortraitCamera.Create("PlayerPortraitCam", 12, 22f);
            _playerPortrait.texture = _playerCam.Texture;
            _dragonCam = PortraitCamera.Create("DragonPortraitCam", 13, 24f);
            _dragonPortrait.texture = _dragonCam.Texture;

            // ---------------------------------------------------------------- guardian bar (top centre)
            _bossFrame = UI.Anchored("BossBar", rt, new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(760, 92));
            UI.Image(_bossFrame, UIStyle.PanelDark, new Color(1, 1, 1, 0.92f));
            _bossName = UI.TextAt(_bossFrame, "Name", "", 28, UIStyle.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -22), new Vector2(700, 36), true, true);
            _bossHp = UI.Bar(_bossFrame, "HP", new Vector2(0.5f, 0), new Vector2(0, 28), new Vector2(680, 26), UIStyle.Health, out _, 0);
            _bossShield = UI.Bar(_bossFrame, "Shield", new Vector2(0.5f, 0), new Vector2(0, 28), new Vector2(680, 10), new Color(0.55f, 0.85f, 1f), out _, 0);
            _bossPhase = UI.TextAt(_bossFrame, "Phase", "", 18, UIStyle.TextLight, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-70, -22), new Vector2(120, 30), false, true);
            _bossFrame.gameObject.SetActive(false);
            GameEvents.BossEngaged += e => _boss = e;

            GameEvents.MusicStateRequested += m =>
            {
                if (_s.Settings == null || !_s.Settings.subtitles) return;
                if (m == MusicState.Alert || m == MusicState.Combat) ShowCaption("[ Tense music — a creature noticed you! ]");
                else if (m == MusicState.Victory) ShowCaption("[ Victory chime ]");
            };
        }

        RawImage AddRaw(RectTransform parent, float size)
        {
            var mask = UI.Anchored("Mask", parent, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            var mi = UI.Image(mask, TextureFactory.Circle("ui_mask", Color.white, Color.white, 128, 0), Color.white, false);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var raw = UI.Fill("Raw", mask).gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            mi.raycastTarget = false;
            return raw;
        }

        public void ShowCaption(string text)
        {
            _caption.text = text;
            _captionT = 3f;
        }

        void OnSlotClicked(int i)
        {
            if (_s == null || !_s.Running) return;
            switch (i)
            {
                case 0: _s.CommandDragonSkill(); break;
                case 1: _s.CastSparkBolt(); break;
                case 2: _s.CastHeal(); break;
                case 3: _s.UseTonic(); break;
                case 4:
                    if (_s.Player.TryDodge(_s.Player.transform.forward)) GameEvents.RaiseUiSound("dodge");
                    break;
            }
        }

        void Update()
        {
            if (_s == null || !_s.Running || _s.PlayerC == null) return;
            var p = _s.PlayerC;
            var d = _s.DragonC;

            _playerCam.Subject = _s.Player.Rig.Head;
            _playerCam.LocalOffset = new Vector3(0, 0.12f, 0.75f);
            _playerCam.LookHeight = 0.13f;
            _dragonCam.Subject = _s.Dragon.Rig.Head;
            _dragonCam.LocalOffset = new Vector3(0.05f, 0.1f, 0.62f);
            _dragonCam.LookHeight = 0.06f;

            _playerName.text = _s.PlayerName;
            SetBar(_hp, _hpText, p.Hp, p.MaxHp);
            SetBar(_mp, _mpText, p.Mana, p.MaxMana);
            SetBar(_st, _stText, p.Stamina, p.MaxStamina);

            _dragonName.text = _s.DragonName;
            _dragonElement.sprite = IconLibrary.Get(_s.StarterElement.ToString());
            SetBar(_dragonHp, _dragonHpText, d.Hp, d.MaxHp);
            int full = Mathf.FloorToInt(_s.Bond / 20f);
            for (int i = 0; i < 5; i++) _hearts[i].sprite = IconLibrary.Get(i < full || (i == full && _s.Bond % 20f >= 10f) ? "heart" : "heart_empty");
            _dragonState.text = d.Exhausted ? "Tired" : _s.Dragon.Current == DragonCompanionAI.Mode.Sleep ? "Napping" : _s.Dragon.Current == DragonCompanionAI.Mode.Combat ? "Battling!" : "";

            var prog = _s.Progress;
            _rankLetter.text = GameData.RankLabel(prog.Rank) == "Legendary" ? "L" : GameData.RankLabel(prog.Rank);
            _xp.fillAmount = Mathf.Lerp(_xp.fillAmount, prog.XpProgress, 0.2f);
            var rd = prog.CurrentDef;
            _xpText.text = rd != null ? $"{prog.Xp}/{rd.xpRequired} XP" : prog.Xp + " XP";
            _winsText.text = $"Wins {Mathf.Min(prog.SameRankWins, prog.WinsRequired)}/{prog.WinsRequired}";
            _coins.text = _s.Coins.ToString();

            UpdateQuest();
            UpdateBoss();
            UpdateSlots();
            UpdatePrompt();
            UpdateTarget();
            UpdateQuestArrow();

            if (_captionT > 0f) { _captionT -= Time.deltaTime; UI.SetAlpha(_caption, Mathf.Clamp01(_captionT)); }
            else _caption.text = "";
        }

        void UpdateBoss()
        {
            bool show = _boss != null && _boss.Combatant != null && _boss.Current != EnemyController.State.Calmed;
            _bossFrame.gameObject.SetActive(show);
            if (!show) return;
            var c = _boss.Combatant;
            _bossName.text = _boss.Def.displayName + "  <size=20>[Guardian · rank " + GameData.RankLabel(_boss.Def.Rank) + "]</size>";
            _bossHp.fillAmount = Mathf.Lerp(_bossHp.fillAmount, c.HpFraction, 0.2f);
            _bossShield.fillAmount = c.ShieldHp > 0 ? Mathf.Clamp01(c.ShieldHp / (float)Mathf.Max(1, c.MaxHp) * 3f) : 0f;
            int ph = _boss.Boss != null ? _boss.Boss.Phase : 0;
            int pc = _boss.Boss != null ? Mathf.Max(1, _boss.Boss.PhaseCount) : 1;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < pc; i++) sb.Append(i <= ph ? "● " : "○ ");
            _bossPhase.text = sb.ToString();
        }

        static void SetBar(Image fill, Text label, float v, float max)
        {
            float f = max > 0 ? Mathf.Clamp01(v / max) : 0f;
            fill.fillAmount = Mathf.Lerp(fill.fillAmount, f, 0.25f);
            if (label != null) label.text = $"{Mathf.CeilToInt(v)}/{Mathf.RoundToInt(max)}";
        }

        void UpdateQuest()
        {
            var q = _s.Quests.Tracked;
            _questPanel.gameObject.SetActive(q != null);
            if (q == null) return;
            _questTitle.text = q.Def.title;
            var sb = new System.Text.StringBuilder();
            if (q.State == QuestState.ReadyToTurnIn)
            {
                string who = GameData.Npcs.TryGetValue(q.Def.turnInNpc, out var n) ? n.displayName : q.Def.turnInNpc;
                sb.Append("<color=#9BEA8A>Done! Return to ").Append(who).Append("</color>");
            }
            else
            {
                for (int i = 0; i < q.Def.objectives.Length; i++)
                {
                    var o = q.Def.objectives[i];
                    bool done = q.Counts[i] >= o.count;
                    sb.Append(done ? "<color=#9BEA8A>• " : "• ").Append(o.text);
                    if (o.Type == ObjectiveType.Explore && o.count > 1) sb.Append($"  {q.Counts[i]}%/{o.count}%");
                    else if (o.count > 1) sb.Append($"  {q.Counts[i]}/{o.count}");
                    if (done) sb.Append("</color>");
                    sb.Append('\n');
                }
            }
            _questBody.text = sb.ToString();
        }

        void UpdateSlots()
        {
            var skill = GameData.Ability(_s.Dragon.Def.skillAbility);
            var sim = _s.Sim;
            Set(0, _s.StarterElement.ToString(), skill.displayName, sim.CooldownRemaining(_s.DragonC, skill.id) / skill.cooldown, _s.DragonC.Exhausted, "");
            var spark = GameData.Ability("spark_bolt");
            Set(1, "spark", spark.displayName, sim.CooldownRemaining(_s.PlayerC, spark.id) / spark.cooldown, _s.PlayerC.Mana < spark.manaCost, "");
            var heal = GameData.Ability("healing_bloom");
            Set(2, "heal", heal.displayName, sim.CooldownRemaining(_s.PlayerC, heal.id) / heal.cooldown, _s.PlayerC.Mana < heal.manaCost, "");
            int tonics = _s.Ring.Count("healing_tonic");
            Set(3, "potion", "Tonic", 0f, tonics == 0, tonics > 0 ? tonics.ToString() : "");
            Set(4, "dodge", "Dodge", 0f, _s.PlayerC.Stamina < _s.Player.DodgeStamina, "");
        }

        void Set(int i, string icon, string name, float cd, bool disabled, string count)
        {
            var s = _slots[i];
            s.Icon.sprite = IconLibrary.Get(icon);
            s.Icon.color = disabled ? new Color(0.5f, 0.5f, 0.55f, 0.9f) : Color.white;
            s.Cooldown.fillAmount = Mathf.Clamp01(cd);
            s.Count.text = count;
            s.Name.text = name;
        }

        void UpdatePrompt()
        {
            var f = _s.FocusInteractable;
            bool show = f != null && !_s.Dialogue.Active && !_root.Panels.IsAnyOpen;
            _prompt.gameObject.SetActive(show);
            if (!show) return;
            _promptText.text = f.Prompt;
            _promptIcon.sprite = IconLibrary.Get(string.IsNullOrEmpty(f.Icon) ? "spark" : f.Icon);
            if (f.GetComponent<GatherableNode>() is GatherableNode g) _promptIcon.sprite = IconLibrary.ForItem(g.ItemId);
        }

        void UpdateTarget()
        {
            var t = _s.Target;
            _targetFrame.gameObject.SetActive(t != null && t.Alive);
            if (t == null) return;
            _targetName.text = t.Name;
            _targetRank.text = GameData.RankLabel(t.Rank);
            _targetElement.sprite = IconLibrary.Get(t.Element.ToString());
            _targetHp.fillAmount = Mathf.Lerp(_targetHp.fillAmount, t.HpFraction, 0.3f);
        }

        void UpdateQuestArrow()
        {
            var target = _s.QuestTargetPosition();
            var cam = _s.Cam.Camera;
            bool show = target.HasValue && !_s.Dialogue.Active;
            if (show)
            {
                Vector3 sp = cam.WorldToScreenPoint(target.Value + Vector3.up * 2f);
                bool onScreen = sp.z > 0 && sp.x > 0 && sp.x < Screen.width && sp.y > 0 && sp.y < Screen.height;
                float dist = Vector3.Distance(target.Value, _s.Player.transform.position);
                if (onScreen && dist < 30f)
                {
                    // Bouncing pin above the objective.
                    RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, sp, null, out var local);
                    _questArrow.anchoredPosition = local + new Vector2(0, 14f + Mathf.Sin(Time.time * 4f) * 8f);
                    _questArrow.localRotation = Quaternion.identity;
                }
                else
                {
                    // Edge arrow pointing towards the objective from around the player.
                    Vector3 pp = cam.WorldToScreenPoint(_s.Player.transform.position + Vector3.up);
                    Vector3 dir3 = sp.z > 0 ? sp - pp : pp - sp;
                    Vector2 dir = new Vector2(dir3.x, dir3.y).normalized;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, pp, null, out var lp);
                    _questArrow.anchoredPosition = lp + dir * 150f;
                    _questArrow.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 90f);
                }
            }
            _questArrow.gameObject.SetActive(show);
        }
    }

    /// <summary>North-up live minimap with player arrow, NPCs, buildings, creatures and quest pin.</summary>
    public class Minimap : MonoBehaviour
    {
        GameSession _s;
        Camera _cam;
        RenderTexture _rt;
        RectTransform _map;
        RectTransform _player;
        float _radiusPx;
        readonly Dictionary<object, RectTransform> _icons = new Dictionary<object, RectTransform>();
        RectTransform _pin;
        int _frame;
        public float OrthoSize = 26f;
        RawImage _fog;
        /// <summary>Extra Mother Island pins that come and go (an open rift fissure): key -> icon, world position.</summary>
        public static readonly Dictionary<string, (string icon, Vector3 pos)> Pins = new Dictionary<string, (string, Vector3)>();

        public void Build(GameSession s, RectTransform parent, Vector2 anchor, Vector2 pos, float size)
        {
            _s = s;
            _radiusPx = size * 0.5f - 12f;
            var frame = UI.Panel("Minimap", parent, anchor, pos, new Vector2(size, size), UIStyle.Circle, Color.white, false);
            var mask = UI.Anchored("Mask", frame.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size - 16, size - 16));
            UI.Image(mask, TextureFactory.Circle("ui_mask", Color.white, Color.white, 128, 0), Color.white, false);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var raw = UI.Fill("Map", mask).gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            _map = mask;
            _rt = new RenderTexture(320, 320, 16) { name = "MinimapRT" };
            raw.texture = _rt;
            var go = new GameObject("MinimapCamera");
            _cam = go.AddComponent<Camera>();
            _cam.orthographic = true;
            _cam.orthographicSize = OrthoSize;
            _cam.transform.rotation = Quaternion.Euler(90, 0, 0);
            _cam.targetTexture = _rt;
            _cam.cullingMask = ~((1 << 5) | (1 << 11) | (1 << 12) | (1 << 13) | (1 << 15));
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = ColorUtil.Hex("#6FA3E0");
            _cam.farClipPlane = 200f;
            _fog = UI.Fill("Fog", mask).gameObject.AddComponent<RawImage>();
            _fog.raycastTarget = false;
            _fog.gameObject.SetActive(false);
            _cam.depth = -10;
            var data = _cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            _cam.enabled = true;

            var north = UI.TextAt(frame.transform, "N", "N", 24, UIStyle.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(40, 30), true, true);
            _player = UI.Anchored("Player", _map, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30, 30));
            var arrowSprite = TextureFactory.Icon("ui_arrow", p => TextureFactory.SdPolygon(p, new[] { new Vector2(0.5f, 0.95f), new Vector2(0.85f, 0.1f), new Vector2(0.5f, 0.3f), new Vector2(0.15f, 0.1f) }),
                Color.white, ColorUtil.Hex("#FFD166"));
            UI.Image(_player, arrowSprite, Color.white, false);
            _pin = UI.Anchored("QuestPin", _map, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28, 28));
            UI.Image(_pin, IconLibrary.Get("quest"), Color.white, false).preserveAspect = true;
        }

        RectTransform Icon(object key, string icon, float size, Color tint)
        {
            if (_icons.TryGetValue(key, out var rt) && rt != null) return rt;
            rt = UI.Anchored("Icon", _map, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            var img = UI.Image(rt, IconLibrary.Get(icon), tint, false);
            img.preserveAspect = true;
            _icons[key] = rt;
            _player.SetAsLastSibling();
            _pin.SetAsLastSibling();
            return rt;
        }

        void Place(RectTransform rt, Vector3 world, Vector3 center, bool clampToEdge)
        {
            Vector2 d = new Vector2(world.x - center.x, world.z - center.z) / OrthoSize * _radiusPx;
            bool inside = d.magnitude <= _radiusPx;
            if (!inside && clampToEdge) d = d.normalized * (_radiusPx - 6f);
            rt.anchoredPosition = d;
            rt.gameObject.SetActive(inside || clampToEdge);
        }

        void LateUpdate()
        {
            if (_s == null || !_s.Running || _s.Player == null) return;
            Vector3 c = _s.Player.transform.position;
            _cam.transform.position = new Vector3(c.x, c.y + 80f, c.z);
            _cam.enabled = _frame++ % 3 == 0;   // refresh the minimap every third frame
            _player.localRotation = Quaternion.Euler(0, 0, -_s.Player.transform.eulerAngles.y);

            bool mother = _s.OnMother;
            foreach (var place in MotherIslandLayout.MinimapPlaces)
            {
                var icon = Icon("place_" + place.id, place.icon, place.clamp ? 30 : 26, Color.white);
                icon.gameObject.SetActive(mother);
                if (mother) Place(icon, place.pos, c, place.clamp);
            }
            foreach (var kv in _icons) if (kv.Key is string k && k.StartsWith("pin_") && !Pins.ContainsKey(k.Substring(4))) kv.Value.gameObject.SetActive(false);
            foreach (var pin in Pins)
            {
                var icon = Icon("pin_" + pin.Key, pin.Value.icon, 34, Color.white);
                icon.gameObject.SetActive(mother);
                if (mother) Place(icon, pin.Value.pos, c, true);
            }
            var isle = _s.CurrentIsle;
            var ret = Icon("return_portal", "map", 26, Color.white);
            ret.gameObject.SetActive(isle != null);
            if (isle != null) Place(ret, isle.ReturnPortal.Root.transform.position, c, true);
            var fogView = _s.GetComponent<FogOfWarPresenter>();
            bool fog = isle != null && fogView != null && fogView.Grid != null;
            _fog.gameObject.SetActive(fog);
            if (fog)
            {
                _fog.texture = fogView.MapOverlay;
                var g = fogView.Grid;
                float w = g.W * g.Cell, h = g.H * g.Cell;
                _fog.uvRect = new Rect((c.x - OrthoSize - g.MinX) / w, (c.z - OrthoSize - g.MinZ) / h, OrthoSize * 2f / w, OrthoSize * 2f / h);
                _fog.rectTransform.SetSiblingIndex(1);
            }
            foreach (var n in _s.Npcs.Values) if (n != null) Place(Icon(n, "talk", 22, Color.white), n.transform.position, c, false);
            if (_s.Dragon != null) Place(Icon("dragon", "dragon", 22, Color.white), _s.Dragon.transform.position, c, false);
            var stale = new List<object>();
            foreach (var kv in _icons) if ((kv.Key is EnemyController ec && ec == null) || (kv.Key is NpcController nc && nc == null)) stale.Add(kv.Key);
            foreach (var k in stale) { if (_icons[k] != null) Destroy(_icons[k].gameObject); _icons.Remove(k); }
            foreach (var e in _s.Enemies)
                if (e != null) Place(Icon(e, e.IsBoss ? "quest" : "mushroom", e.IsBoss ? 30 : 20, e.Def.Rank > _s.Progress.Rank && !e.IsBoss ? new Color(1f, 0.55f, 0.55f) : Color.white), e.transform.position, c, false);
            var q = _s.QuestTargetPosition();
            _pin.gameObject.SetActive(q.HasValue);
            if (q.HasValue) Place(_pin, q.Value, c, true);
        }

        void OnDestroy() { if (_rt != null) _rt.Release(); }
    }
}
