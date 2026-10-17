using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace DragonCompanion
{
    /// <summary>
    /// Event-driven audio: a small music state machine (exploration → alert → combat → victory → exploration)
    /// with crossfades, zone ambience blending (plaza / glade), 3D fountain & waterfall loops, pooled SFX,
    /// per-character voices with ducking, and volume categories (master/music/sfx/voice/ambience).
    /// Audio is synthesised on a background thread at startup so it never blocks the first frame.
    ///
    /// Licensed production audio replaces the placeholders by name, with no code changes: put a clip called e.g.
    /// "music_explore" in Assets/Game/Resources/Audio/ (compiled in, works on every platform), or drop
    /// "music_explore.ogg" / ".wav" / ".mp3" into StreamingAssets/Audio/ (desktop: also works in an existing build,
    /// in DragonCompanion_Data/StreamingAssets/Audio/). See StreamingAssets/Audio/README.txt for every name.
    /// </summary>
    public class AudioDirector : MonoBehaviour
    {
        public SettingsData Settings;
        public bool Ready { get; private set; }
        /// <summary>Extra music/ambience duck for scripted moments (1 = none), e.g. the hatching scene.</summary>
        public float ExternalDuck = 1f;
        /// <summary>Clip names currently served by licensed files instead of the synthesiser.</summary>
        public readonly List<string> Overrides = new List<string>();

        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        AudioSource _musicA, _musicB, _stinger, _ambMeadow, _ambGlade, _voice;
        readonly List<AudioSource> _sfx = new List<AudioSource>();
        readonly List<AudioSource> _sfx3d = new List<AudioSource>();
        AudioSource _activeMusic;
        MusicState _state = MusicState.Exploration;
        string _pendingMusic;
        float _duck = 1f;
        Task<List<SynthAudio.ClipData>> _task;
        int _sfxIndex, _sfx3dIndex;
        Transform _listener;
        readonly List<AudioSource> _emitters = new List<AudioSource>();
        readonly Dictionary<string, float> _lastPlayed = new Dictionary<string, float>();

        public static AudioDirector Create(SettingsData settings)
        {
            var go = new GameObject("AudioDirector");
            var ad = go.AddComponent<AudioDirector>();
            ad.Settings = settings;
            ad._musicA = ad.Source("MusicA", true);
            ad._musicB = ad.Source("MusicB", true);
            ad._stinger = ad.Source("Stinger", false);
            ad._ambMeadow = ad.Source("AmbMeadow", true);
            ad._ambGlade = ad.Source("AmbGlade", true);
            ad._voice = ad.Source("Voice", false);
            for (int i = 0; i < 10; i++) ad._sfx.Add(ad.Source("Sfx" + i, false));
            for (int i = 0; i < 10; i++)
            {
                var s = ad.Source("Sfx3D" + i, false);
                s.spatialBlend = 1f;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 3f;
                s.maxDistance = 38f;
                s.dopplerLevel = 0f;
                ad._sfx3d.Add(s);
            }
            ad._activeMusic = ad._musicA;
            ad.Subscribe();
            ad.StartGeneration();
            return ad;
        }

        AudioSource Source(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            return s;
        }

        void Subscribe()
        {
            GameEvents.UiSound += id => PlaySfx(id);
            GameEvents.ItemCollected += (id, n) => PlaySfx("pickup");
            GameEvents.RankChanged += r => PlaySfx("quest_done");
        }

        void StartGeneration()
        {
            var pitches = new Dictionary<ElementId, float>();
            foreach (var kv in GameData.Dragons) pitches[kv.Key] = kv.Value.voicePitch;
            _task = Task.Run(() =>
            {
                var list = new List<SynthAudio.ClipData>
                {
                    SynthAudio.ExplorationMusic(), SynthAudio.CombatMusic(), SynthAudio.AlertStinger(), SynthAudio.VictoryJingle(),
                    SynthAudio.MeadowAmbience(), SynthAudio.GladeAmbience(), SynthAudio.WaterLoop(false), SynthAudio.WaterLoop(true)
                };
                list.AddRange(SynthAudio.Sfx());
                // Source-filter baby-dragon voices (style chosen by ear on docs/audio_audition/index.html).
                foreach (var kv in pitches) list.AddRange(SynthAudio.DragonVoice2(kv.Key, kv.Value, SynthAudio.DragonVoiceStyle, "dragon_" + kv.Key + "_"));
                return list;
            });
        }

        void Update()
        {
            if (!Ready && _task != null && _task.IsCompleted)
            {
                if (_task.Exception != null) Debug.LogError("[AudioDirector] Synthesis failed: " + _task.Exception);
                else
                {
                    foreach (var c in _task.Result)
                    {
                        var clip = AudioClip.Create(c.Name, c.Samples.Length, 1, SynthAudio.Rate, false);
                        clip.SetData(c.Samples, 0);
                        _clips[c.Name] = clip;
                    }
                    foreach (var c in Resources.LoadAll<AudioClip>("Audio"))
                    {
                        _clips[c.name] = c;
                        Overrides.Add(c.name);
                    }
                    Ready = true;
                    StartCoroutine(LoadStreamingOverrides());
                    _ambMeadow.clip = Clip("amb_meadow");
                    _ambGlade.clip = Clip("amb_glade");
                    _ambMeadow.Play();
                    _ambGlade.Play();
                    foreach (var e in _emitters) { e.clip = Clip(e.name == "Fountain" ? "amb_fountain" : "amb_waterfall"); e.Play(); }
                    if (_pendingMusic != null) StartMusic(_pendingMusic, true);
                    Debug.Log($"[AudioDirector] {_clips.Count} procedural clips ready.");
                }
            }
            if (_listener == null && Camera.main != null) _listener = Camera.main.transform;

            float master = Settings != null ? Settings.master : 1f;
            float music = Settings != null ? Settings.music : 1f;
            float amb = Settings != null ? Settings.ambience : 1f;
            float voiceVol = Settings != null ? Settings.voice : 1f;
            float dt = Time.unscaledDeltaTime;

            // Duck music/ambience under dialogue voice.
            float duckTarget = (_voice.isPlaying ? 0.55f : 1f) * Mathf.Clamp01(ExternalDuck);
            _duck = Mathf.MoveTowards(_duck, duckTarget, dt * 2f);

            // Music crossfade.
            var other = _activeMusic == _musicA ? _musicB : _musicA;
            float baseMusic = master * music * 0.55f * _duck;
            _activeMusic.volume = Mathf.MoveTowards(_activeMusic.volume, baseMusic, dt * 0.6f);
            other.volume = Mathf.MoveTowards(other.volume, 0f, dt * 0.8f);
            if (other.volume <= 0.001f && other.isPlaying) other.Stop();
            _stinger.volume = master * music * 0.8f;

            // Zone ambience: glade layer fades in near the Mossy Glade.
            float glade = 0f;
            var session = GameSession.Instance;
            if (session != null && session.Player != null && string.IsNullOrEmpty(_zoneAmbience))
            {
                float d = Vector3.Distance(session.Player.transform.position, MotherIslandLayout.GladeCenter);
                glade = 1f - Mathf.Clamp01((d - 10f) / 12f);
            }
            _ambMeadow.volume = master * amb * 0.5f * (1f - glade * 0.5f) * _duck;
            _ambGlade.volume = master * amb * 0.55f * glade * _duck;
            foreach (var e in _emitters) e.volume = master * amb * 0.9f;
            _voice.volume = master * voiceVol;
        }

        public AudioClip Clip(string name) => _clips.TryGetValue(name, out var c) ? c : null;

        /// <summary>Loads drop-in .ogg/.wav/.mp3 files from StreamingAssets/Audio (desktop) and re-binds the loops.</summary>
        IEnumerator LoadStreamingOverrides()
        {
            if (Application.platform == RuntimePlatform.Android) yield break; // inside the APK; use Resources/Audio there
            string dir = Path.Combine(Application.streamingAssetsPath, "Audio");
            if (!Directory.Exists(dir)) yield break;
            int loaded = 0;
            foreach (var file in Directory.GetFiles(dir))
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                AudioType type = ext == ".ogg" ? AudioType.OGGVORBIS : ext == ".wav" ? AudioType.WAV : ext == ".mp3" ? AudioType.MPEG : AudioType.UNKNOWN;
                if (type == AudioType.UNKNOWN) continue;
                using (var req = UnityWebRequestMultimedia.GetAudioClip("file:///" + file.Replace('\\', '/'), type))
                {
                    yield return req.SendWebRequest();
                    if (req.result != UnityWebRequest.Result.Success) { Debug.LogWarning("[AudioDirector] Could not load " + file + ": " + req.error); continue; }
                    var clip = DownloadHandlerAudioClip.GetContent(req);
                    clip.name = Path.GetFileNameWithoutExtension(file);
                    _clips[clip.name] = clip;
                    if (!Overrides.Contains(clip.name)) Overrides.Add(clip.name);
                    loaded++;
                }
            }
            if (loaded == 0) yield break;
            _ambMeadow.clip = Clip("amb_meadow"); _ambMeadow.Play();
            _ambGlade.clip = Clip("amb_glade"); _ambGlade.Play();
            foreach (var e in _emitters) { e.clip = Clip(e.name == "Fountain" ? "amb_fountain" : "amb_waterfall"); e.Play(); }
            var current = _activeMusic.clip != null ? _activeMusic.clip.name : null;
            if (current != null && Clip(current) != _activeMusic.clip) { _activeMusic.clip = Clip(current); _activeMusic.Play(); }
            Debug.Log($"[AudioDirector] {loaded} licensed clip(s) loaded from StreamingAssets/Audio: {string.Join(", ", Overrides)}");
        }

        /// <summary>Adds a looping 3D ambience emitter (fountain, waterfall).</summary>
        public void AddEmitter(string kind, Vector3 pos)
        {
            var go = new GameObject(kind);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            var s = go.AddComponent<AudioSource>();
            s.loop = true;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = kind == "Fountain" ? 2f : 4f;
            s.maxDistance = kind == "Fountain" ? 16f : 30f;
            s.dopplerLevel = 0f;
            s.playOnAwake = false;
            _emitters.Add(s);
            if (Ready) { s.clip = Clip(kind == "Fountain" ? "amb_fountain" : "amb_waterfall"); s.Play(); }
        }

        // ------------------------------------------------------------------ zone profiles

        string _zoneAmbience, _zoneMusic;
        string ExploreTrack => !string.IsNullOrEmpty(_zoneMusic) && Clip(_zoneMusic) != null ? _zoneMusic : "music_explore";

        /// <summary>Isle ambience bed (null = Mother Island meadow + glade blend). Missing clips fall back to the meadow.</summary>
        public void SetZoneAmbience(string clipName, string musicName = null)
        {
            _zoneAmbience = clipName;
            _zoneMusic = musicName;
            if (!Ready) return;
            var bed = !string.IsNullOrEmpty(clipName) && Clip(clipName) != null ? Clip(clipName) : Clip("amb_meadow");
            if (_ambMeadow.clip != bed) { _ambMeadow.clip = bed; _ambMeadow.Play(); }
        }

        // ------------------------------------------------------------------ music state machine

        public void SetMusic(MusicState s, bool immediate = false)
        {
            var prev = _state;
            _state = s;
            switch (s)
            {
                case MusicState.Exploration: StartMusic(ExploreTrack, immediate); break;
                case MusicState.Alert:
                    PlayStinger("stinger_alert");
                    StartMusic("music_combat", false);
                    break;
                case MusicState.Combat:
                    if (prev != MusicState.Alert) StartMusic("music_combat", false);
                    break;
                case MusicState.Boss:
                    PlayStinger("stinger_alert");
                    StartMusic(Clip("music_boss") != null ? "music_boss" : "music_combat", false);
                    break;
                case MusicState.Victory:
                    PlayStinger("jingle_victory");
                    StartMusic(ExploreTrack, false);
                    break;
            }
        }

        void StartMusic(string name, bool immediate)
        {
            if (!Ready) { _pendingMusic = name; return; }
            var clip = Clip(name);
            if (clip == null) return;
            if (_activeMusic.clip == clip && _activeMusic.isPlaying) return;
            var next = _activeMusic == _musicA ? _musicB : _musicA;
            next.clip = clip;
            next.volume = immediate ? (Settings != null ? Settings.master * Settings.music * 0.55f : 0.5f) : 0f;
            next.Play();
            if (immediate) _activeMusic.Stop();
            _activeMusic = next;
        }

        void PlayStinger(string name)
        {
            var c = Clip(name);
            if (c == null) return;
            _stinger.Stop();
            _stinger.clip = c;
            _stinger.Play();
        }

        // ------------------------------------------------------------------ one-shots

        public void PlaySfx(string id, Vector3? pos = null, float volume = 1f, float pitch = 1f)
        {
            if (!Ready || string.IsNullOrEmpty(id)) return;
            if (id == "alert") id = "shroom_alert";
            var clip = Clip(id);
            if (clip == null) return;
            // Prevent harsh stacking of identical sounds in the same instant.
            if (_lastPlayed.TryGetValue(id, out float last) && Time.unscaledTime - last < 0.04f) return;
            _lastPlayed[id] = Time.unscaledTime;
            float vol = (Settings != null ? Settings.master * Settings.sfx : 1f) * volume;
            AudioSource s;
            if (pos.HasValue)
            {
                s = _sfx3d[_sfx3dIndex++ % _sfx3d.Count];
                s.transform.position = pos.Value;
            }
            else s = _sfx[_sfxIndex++ % _sfx.Count];
            s.pitch = pitch * Random.Range(0.96f, 1.04f);
            s.PlayOneShot(clip, vol);
        }

        public void PlayFootstep(bool stone, Vector3 pos, float volume)
        {
            PlaySfx((stone ? "step_stone" : "step_grass") + Random.Range(0, 3), pos, volume * 0.55f, Random.Range(0.92f, 1.08f));
        }

        public void PlayDragonVocal(string kind, ElementId element, float pitch, Vector3 pos)
        {
            if (!Ready) return;
            if (kind == "happy" && Random.value > 0.5f) kind = "happy2";
            string name = "dragon_" + element + "_" + kind;
            var clip = Clip(name);
            // Recorded creature voices are shared by every element ("dragon_any_*") and pitched per dragon.
            bool shared = false;
            if (!Overrides.Contains(name))
            {
                var any = Clip("dragon_any_" + kind);
                if (any != null) { clip = any; shared = true; }
            }
            if (clip == null) return;
            var s = _sfx3d[_sfx3dIndex++ % _sfx3d.Count];
            s.transform.position = pos;
            s.pitch = (shared ? Mathf.Clamp(pitch, 0.75f, 1.4f) : 1f) * Random.Range(0.95f, 1.06f);
            s.PlayOneShot(clip, (Settings != null ? Settings.master * Settings.voice : 1f) * 0.9f);
        }

        /// <summary>Plays a short babble for a speaking character (subtitles always carry the words).</summary>
        public void PlayVoice(string speakerId, float pitch, string text)
        {
            if (!Ready) return;
            int syl = Mathf.Clamp(string.IsNullOrEmpty(text) ? 3 : text.Length / 7, 3, 14);
            var data = SynthAudio.Babble(pitch, syl, (speakerId + text).GetHashCode());
            var clip = AudioClip.Create("voice", data.Length, 1, SynthAudio.Rate, false);
            clip.SetData(data, 0);
            _voice.Stop();
            if (_voice.clip != null && _voice.clip.name == "voice") Destroy(_voice.clip);
            _voice.clip = clip;
            _voice.pitch = 1f;
            _voice.Play();
        }
    }
}
