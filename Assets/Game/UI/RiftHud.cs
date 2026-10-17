using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DragonCompanion
{
    /// <summary>
    /// [PROPOSED] Rift HUD. On Mother Island: a status pill and a tag over the open fissure (element, rank and time
    /// left), plus minimap and map pins. Inside a rift pocket: the challenge panel (goal, timer, motes / creatures /
    /// shields) and the "3, 2, 1, Go!" countdown; the result itself is announced by the banner.
    /// </summary>
    public class RiftHud : MonoBehaviour
    {
        GameSession _s;
        RectTransform _rt;
        RectTransform _pill, _tag, _arena;
        Image _pillIcon, _tagIcon, _arenaIcon, _bar;
        Text _pillText, _tagTitle, _tagSub, _arenaTitle, _arenaGoal, _arenaTimer, _arenaCount, _big, _bigSub;
        readonly List<Image> _shields = new List<Image>();
        CanvasGroup _bigGroup;
        float _bigT = -1f;
        RiftArena _shownArena;
        bool _resultShown;

        public void Bind(GameSession s, UIRoot root)
        {
            _s = s;
            _rt = (RectTransform)transform;

            _pill = UI.Anchored("RiftPill", _rt, new Vector2(1, 1), new Vector2(-190, -608), new Vector2(350, 70));
            UI.Image(_pill, UIStyle.PanelDark, new Color(1, 1, 1, 0.9f));
            _pillIcon = UI.Icon(_pill, "Icon", "rift", new Vector2(0, 0.5f), new Vector2(36, 0), 48);
            _pillText = UI.TextAt(_pill, "Text", "", 19, UIStyle.TextLight, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(200, 0), new Vector2(270, 62), false, true);

            _tag = UI.Anchored("RiftTag", _rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(250, 76));
            UI.Image(_tag, UIStyle.PanelDark, new Color(1, 1, 1, 0.92f));
            _tagIcon = UI.Icon(_tag, "Icon", "Fire", new Vector2(0, 0.5f), new Vector2(34, 0), 46);
            _tagTitle = UI.TextAt(_tag, "Title", "", 22, UIStyle.Gold, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(150, 14), new Vector2(190, 30), true, true);
            _tagSub = UI.TextAt(_tag, "Sub", "", 17, UIStyle.TextLight, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(150, -15), new Vector2(190, 26), false, true);

            // Right column under the quest tracker: clear of the target frame and the big banners.
            _arena = UI.Anchored("RiftArena", _rt, new Vector2(1, 1), new Vector2(-222, -668), new Vector2(424, 150));
            UI.Image(_arena, UIStyle.PanelDark, new Color(1, 1, 1, 0.93f));
            _arenaIcon = UI.Icon(_arena, "Icon", "rift", new Vector2(0, 1), new Vector2(40, -40), 54);
            _arenaTitle = UI.TextAt(_arena, "Title", "", 22, UIStyle.Gold, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(190, -26), new Vector2(240, 30), true, true);
            _arenaTitle.resizeTextForBestFit = true; _arenaTitle.resizeTextMinSize = 14; _arenaTitle.resizeTextMaxSize = 22;
            _arenaTitle.horizontalOverflow = HorizontalWrapMode.Wrap; _arenaTitle.verticalOverflow = VerticalWrapMode.Truncate;   // lets best fit shrink it to one line
            _arenaGoal = UI.TextAt(_arena, "Goal", "", 17, UIStyle.TextLight, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(210, -78), new Vector2(380, 50), false, true);
            _arenaTimer = UI.TextAt(_arena, "Timer", "", 34, UIStyle.TextLight, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-62, -28), new Vector2(110, 44), true, true);
            _bar = UI.Bar(_arena, "Progress", new Vector2(0, 0), new Vector2(212, 24), new Vector2(380, 22), UIStyle.Yellow, out _arenaCount, 15);
            for (int i = 0; i < 6; i++) _shields.Add(UI.Icon(_arena, "Shield" + i, "heart", new Vector2(0, 0), new Vector2(40 + i * 40, 26), 34));

            var big = UI.Anchored("RiftBig", _rt, new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(900, 200));
            _bigGroup = UI.Group(big.gameObject);
            _big = UI.TextAt(big, "Big", "", 96, UIStyle.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(900, 120), true, true);
            _bigSub = UI.TextAt(big, "Sub", "", 30, UIStyle.TextLight, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.15f), Vector2.zero, new Vector2(900, 50), false, true);
            _bigGroup.alpha = 0f;

            _pill.gameObject.SetActive(false);
            _tag.gameObject.SetActive(false);
            _arena.gameObject.SetActive(false);

            MapPanel.DynamicMarkers = OpenRiftMarkers;
        }

        IEnumerable<(string label, Vector3 pos)> OpenRiftMarkers()
        {
            var r = _s != null && _s.Rifts != null ? _s.Rifts.Current : null;
            if (r == null || r.Entered) yield break;
            string el = GameData.Element(r.Element)?.displayName ?? r.Element.ToString();
            yield return (el + " Rift!", new Vector3(r.X, 0, r.Z));
        }

        static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        void LateUpdate()
        {
            if (_s == null) return;
            bool running = _s.Running && _s.Player != null;
            var rift = running && _s.Rifts != null ? _s.Rifts.Current : null;
            bool open = rift != null && !rift.Entered && _s.OnMother && _s.RiftView != null;

            // ---- Mother Island: pill + tag over the fissure + minimap pin
            _pill.gameObject.SetActive(open);
            if (open)
            {
                string el = GameData.Element(rift.Element)?.displayName ?? rift.Element.ToString();
                var ch = _s.RiftSettings.Challenge(rift.Challenge);
                _pillIcon.sprite = IconLibrary.Get(rift.Element.ToString());
                _pillText.text = $"<b>{el} Rift</b>  •  rank {GameData.RankLabel(rift.Rank)}\n<size=17>{ch.title}  •  closes in {Clock(rift.TimeLeft)}</size>";
                Minimap.Pins["rift"] = ("rift", new Vector3(rift.X, 0, rift.Z));
                Vector3 world = _s.RiftView.transform.position + Vector3.up * 4.6f;
                var cam = _s.Cam.Camera;
                Vector3 sp = cam.WorldToScreenPoint(world);
                bool vis = sp.z > 0.1f && (_s.Player.transform.position - world).WithY(0).magnitude < 40f;
                _tag.gameObject.SetActive(vis);
                if (vis)
                {
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(_rt, sp, null, out var local);
                    _tag.anchoredPosition = local;
                    _tag.localScale = Vector3.one * Mathf.Clamp(22f / sp.z, 0.6f, 1.05f);
                    _tagIcon.sprite = IconLibrary.Get(rift.Element.ToString());
                    _tagTitle.text = el + " Rift";
                    _tagSub.text = $"Rank {GameData.RankLabel(rift.Rank)}  •  {Clock(rift.TimeLeft)}";
                }
            }
            else
            {
                _tag.gameObject.SetActive(false);
                Minimap.Pins.Remove("rift");
            }

            // ---- inside a rift pocket
            var a = running ? _s.Arena : null;
            bool inArena = a != null && _s.CurrentIsle != null && _s.CurrentIsle.Def.id == a.ZoneId && !_s.Travelling && a.Ready;
            _arena.gameObject.SetActive(inArena);
            if (a != _shownArena) { _shownArena = a; _resultShown = false; }
            if (inArena)
            {
                var run = a.Run;
                var ch = _s.RiftSettings.Challenge(run.Challenge);
                string el = GameData.Element(a.Rift.Element)?.displayName ?? a.Rift.Element.ToString();
                _arenaIcon.sprite = IconLibrary.Get(a.Rift.Element.ToString());
                _arenaTitle.text = $"{el} Rift • {ch.title}";
                _arenaGoal.text = a.Resolved ? (a.ResultText ?? "") : _s.Rifts.Goal(run);
                _arenaTimer.text = run.Started ? Clock(run.TimeLeft) : Clock(run.Duration);
                _arenaTimer.color = run.Started && !run.Finished && run.TimeLeft < 10f ? UIStyle.Red : UIStyle.TextLight;
                bool survive = run.Challenge == RiftChallenge.Survive;
                _bar.transform.parent.gameObject.SetActive(!survive);
                if (!survive)
                {
                    _bar.fillAmount = run.Target > 0 ? run.Progress / (float)run.Target : 0f;
                    _arenaCount.text = (run.Challenge == RiftChallenge.ResourceRush ? "Motes " : "Calmed ") + run.Progress + " / " + run.Target;
                }
                for (int i = 0; i < _shields.Count; i++)
                {
                    bool show = survive && i < run.MaxShields;
                    _shields[i].gameObject.SetActive(show);
                    if (show) _shields[i].sprite = IconLibrary.Get(i < run.Shields ? "heart" : "heart_empty");
                }
                // Countdown and result.
                if (!run.Started && !a.Resolved && a.Countdown > 0f)
                {
                    int n = Mathf.CeilToInt(a.Countdown - 0.2f);
                    Show(n > 0 ? n.ToString() : "Go!", _s.Rifts.Goal(run), 0.5f);
                }
                // The result (cleared or fizzled) is announced by the banner; the panel keeps its text.
                if (a.Resolved && !_resultShown)
                {
                    _resultShown = true;
                    _bigT = -1f;
                    _bigGroup.alpha = 0f;
                }
            }
            if (_bigT >= 0f)
            {
                _bigT -= Time.deltaTime;
                _bigGroup.alpha = Mathf.Clamp01(_bigT / 0.4f);
                if (_bigT < 0f) _bigGroup.alpha = 0f;
            }
        }

        void Show(string big, string sub, float seconds)
        {
            _big.text = big;
            _bigSub.text = sub;
            _bigT = Mathf.Max(_bigT, seconds);
            _bigGroup.alpha = 1f;
        }
    }
}
