using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace DragonCompanion.EditorTools
{
    /// <summary>
    /// Turns the licensed (CC0) downloads in ArtSource/AudioDownloads into the game's named clips in
    /// Assets/Game/Resources/Audio, which AudioDirector uses instead of the synthesised placeholders.
    /// Each source is decoded by Unity, trimmed, faded, loudness-matched per category and (for loops) crossfaded
    /// end-to-start, then written as 16-bit WAV. Batch entry points:
    ///   -executeMethod DragonCompanion.EditorTools.AudioCurator.Analyze   (report only)
    ///   -executeMethod DragonCompanion.EditorTools.AudioCurator.Build     (writes the clips)
    /// The source → clip mapping (with licences) lives in Map below and in docs/ASSETS_AND_LICENSES.md.
    /// </summary>
    public static class AudioCurator
    {
        const string Downloads = "ArtSource/AudioDownloads";
        const string Staging = "Assets/Game/Editor/_AudioStaging";
        const string Output = "Assets/Game/Resources/Audio";

        public enum Cat { Music, Ambience, Ui, Sfx, Voice, Jingle }

        public class Entry
        {
            public string Name, Source;
            public Cat Cat;
            public float MaxSeconds;      // 0 = keep all
            public bool Loop;
            public float GainDb;          // extra trim after normalisation
            public float StartSeconds;    // skip into the file
            public float Pitch = 1f;      // resample (e.g. make a creature sound younger)
            public bool Seamless;         // already a designed loop: keep its loop point, no crossfade
            public Entry(string name, string source, Cat cat) { Name = name; Source = source; Cat = cat; }
        }

        static Entry Seamless(Entry e) { e.Seamless = true; return e; }

        static Entry E(string name, string source, Cat cat, float max = 0f, bool loop = false, float gain = 0f, float start = 0f, float pitch = 1f)
            => new Entry(name, source, cat) { MaxSeconds = max, Loop = loop, GainDb = gain, StartSeconds = start, Pitch = pitch };

        const string KI = "kenney_impact/extracted/Audio/", KF = "kenney_interface/extracted/Audio/", KR = "kenney_rpg/extracted/Audio/",
            KJ = "kenney_jingles/extracted/Audio/", CR = "oga_creature_sfx/extracted/", SW = "oga_swishes/extracted/swishes/", MG = "oga_magic_spell_sfx/";

        /// <summary>Clip name → licensed source. Every source here is CC0 (see docs/ASSETS_AND_LICENSES.md).</summary>
        public static readonly List<Entry> Map = new List<Entry>();

        [MenuItem("Dragon Companion/Audio/Analyze downloads")]
        public static void Analyze()
        {
            var sb = new StringBuilder();
            sb.AppendLine("file\tseconds\tchannels\trate\tpeak_db\trms_db\tlead_silence_s\tloop_match");
            foreach (var path in AllSources())
            {
                var clip = Stage(path, out string asset);
                if (clip == null) { sb.AppendLine(path + "\tLOAD FAILED"); continue; }
                var data = Read(clip);
                Stats(data, clip.channels, clip.frequency, out float peak, out float rms, out float lead, out float loopMatch);
                sb.AppendLine($"{path}\t{clip.length:0.00}\t{clip.channels}\t{clip.frequency}\t{Db(peak):0.0}\t{Db(rms):0.0}\t{lead:0.00}\t{loopMatch:0.00}");
                AssetDatabase.DeleteAsset(asset);
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/audio_analysis.tsv", sb.ToString());
            Debug.Log("[AudioCurator] Analysis written to Logs/audio_analysis.tsv\n" + sb);
            Cleanup();
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        [MenuItem("Dragon Companion/Audio/Build licensed clips")]
        public static void Build()
        {
            DefineMap();
            Directory.CreateDirectory(Output);
            var report = new StringBuilder();
            int ok = 0;
            foreach (var e in Map)
            {
                var clip = Stage(e.Source, out string asset);
                if (clip == null) { report.AppendLine("MISSING " + e.Source); continue; }
                var data = Read(clip);
                int ch = clip.channels, rate = clip.frequency;
                AssetDatabase.DeleteAsset(asset);
                var mono = ch == 2 && e.Cat != Cat.Music && e.Cat != Cat.Ambience ? ToMono(data) : data;
                if (mono != data) ch = 1;
                var processed = Process(mono, ch, rate, e);
                string outPath = Path.Combine(Output, e.Name + ".wav");
                WriteWav(outPath, processed, ch, rate);
                report.AppendLine($"{e.Name}\t<- {e.Source}\t{processed.Length / (float)(ch * rate):0.00}s");
                ok++;
            }
            AssetDatabase.Refresh();
            ConfigureImports();
            Cleanup();
            File.WriteAllText("Logs/audio_build.txt", report.ToString());
            Debug.Log($"[AudioCurator] {ok}/{Map.Count} clips written to {Output}\n{report}");
            if (Application.isBatchMode) EditorApplication.Exit(ok == Map.Count ? 0 : 1);
        }

        // ------------------------------------------------------------------ mapping

        static void DefineMap()
        {
            Map.Clear();
            // Music (RandomMind / MintoDog / Dizzy Crow, OpenGameArt, CC0).
            Map.Add(Seamless(E("music_explore", "oga_bards_tale/Loop_The_Bards_Tale.wav", Cat.Music, 0, true)));
            Map.Add(Seamless(E("music_combat", "oga_fairy_battles/fairy_battles_bpm180_0.ogg", Cat.Music, 0, true, -1.5f)));
            Map.Add(E("jingle_victory", "oga_medieval_victory/victory_0.mp3", Cat.Jingle, 7f));
            Map.Add(E("quest_done", "oga_orchestral_excitement/Excitement_0.ogg", Cat.Jingle, 6f));
            Map.Add(E("stinger_alert", KJ + "Pizzicato jingles/jingles_PIZZI10.ogg", Cat.Jingle, 3f, false, -2f));
            Map.Add(E("quest_new", KJ + "Steel jingles/jingles_STEEL00.ogg", Cat.Jingle, 3f, false, -4f));
            Map.Add(E("bond_chime", KJ + "Steel jingles/jingles_STEEL06.ogg", Cat.Jingle, 4f, false, -3f));
            // Ambience (TinyWorlds, OpenGameArt, CC0). Meadow, fountain and waterfall stay synthesised for now.
            Map.Add(Seamless(E("amb_glade", "oga_forest_ambience/Forest_Ambience.mp3", Cat.Ambience, 0, true)));
            // Footsteps (Kenney Impact Sounds, CC0).
            for (int i = 0; i < 3; i++)
            {
                Map.Add(E("step_grass" + i, KI + "footstep_grass_00" + i + ".ogg", Cat.Sfx, 0.6f, false, -5f));
                Map.Add(E("step_stone" + i, KI + "footstep_concrete_00" + i + ".ogg", Cat.Sfx, 0.6f, false, -5f));
            }
            // Interface (Kenney Interface Sounds / RPG Audio, CC0).
            Map.Add(E("click", KF + "click_002.ogg", Cat.Ui));
            Map.Add(E("target", KF + "select_002.ogg", Cat.Ui));
            Map.Add(E("open", KF + "open_001.ogg", Cat.Ui));
            Map.Add(E("close", KF + "close_001.ogg", Cat.Ui));
            Map.Add(E("error", KF + "error_004.ogg", Cat.Ui));
            Map.Add(E("quest_ready", KF + "confirmation_002.ogg", Cat.Ui));
            Map.Add(E("pickup", KF + "confirmation_001.ogg", Cat.Ui));
            Map.Add(E("coin", KR + "handleCoins.ogg", Cat.Sfx));
            // Combat (Kenney Impact Sounds, artisticdude swishes, JaggedStone magic SFX; all CC0). Soft, non-gory.
            Map.Add(E("hit", KI + "impactSoft_medium_001.ogg", Cat.Sfx));
            Map.Add(E("hit_heavy", KI + "impactSoft_heavy_002.ogg", Cat.Sfx));
            Map.Add(E("hit_magic", KI + "impactGlass_light_002.ogg", Cat.Sfx, 0, false, -3f));
            Map.Add(E("whoosh", SW + "swish-1.wav", Cat.Sfx));
            Map.Add(E("dodge", SW + "swish-3.wav", Cat.Sfx));
            Map.Add(E("cast", MG + "magical_1_0.ogg", Cat.Sfx));
            Map.Add(E("spark", MG + "magical_3.ogg", Cat.Sfx));
            Map.Add(E("heal_cast", MG + "magical_4.ogg", Cat.Sfx));
            Map.Add(E("hatch_shimmer", MG + "magical_7_0.ogg", Cat.Sfx, 0, false, -2f));
            // Baby dragon voices: the CC0 creature recordings tried here sounded like a cat and a snoring pig, so the
            // dragons keep their synthesised chirps until proper creature vocals are sourced (see AUDIO notes).
        }

        // ------------------------------------------------------------------ processing

        static float[] Process(float[] data, int ch, int rate, Entry e)
        {
            int frames = data.Length / ch;
            // Optional resample (pitch up = shorter & higher, like a smaller creature).
            if (Math.Abs(e.Pitch - 1f) > 0.001f) { data = Resample(data, ch, e.Pitch); frames = data.Length / ch; }
            // Trim leading silence (not for loops), then skip/limit.
            int start = (int)(e.StartSeconds * rate);
            if (!e.Loop) start = Math.Max(start, LeadSilence(data, ch, 0.004f));
            int end = frames;
            if (e.MaxSeconds > 0f) end = Math.Min(frames, start + (int)(e.MaxSeconds * rate));
            // Trim trailing silence.
            if (!e.Loop) end = TrailEnd(data, ch, start, end, 0.002f);
            int n = Math.Max(1, end - start);
            var o = new float[n * ch];
            Array.Copy(data, start * ch, o, 0, n * ch);
            // Fades: short in, longer out when cut.
            Fade(o, ch, rate, 0.004f, e.MaxSeconds > 0f && end < frames ? 0.6f : 0.02f, e.Loop);
            if (e.Loop && !e.Seamless) o = LoopCrossfade(o, ch, rate, 1.2f);
            // Loudness: RMS target per category, peak-limited.
            Stats(o, ch, rate, out float peak, out float rms, out _, out _);
            float targetRms = e.Cat == Cat.Music ? Lin(-19f) : e.Cat == Cat.Ambience ? Lin(-24f) : e.Cat == Cat.Jingle ? Lin(-17f) : e.Cat == Cat.Ui ? Lin(-21f) : e.Cat == Cat.Voice ? Lin(-18f) : Lin(-18f);
            float g = rms > 1e-6f ? targetRms / rms : 1f;
            g *= Lin(e.GainDb);
            float ceiling = Lin(-1.5f);
            if (peak * g > ceiling) g = ceiling / Math.Max(peak, 1e-6f);
            for (int i = 0; i < o.Length; i++) o[i] *= g;
            return o;
        }

        static float[] Resample(float[] d, int ch, float pitch)
        {
            int frames = d.Length / ch;
            int nf = (int)(frames / pitch);
            var o = new float[nf * ch];
            for (int i = 0; i < nf; i++)
            {
                float src = i * pitch;
                int a = (int)src;
                float t = src - a;
                int b = Math.Min(a + 1, frames - 1);
                for (int c = 0; c < ch; c++) o[i * ch + c] = d[a * ch + c] * (1 - t) + d[b * ch + c] * t;
            }
            return o;
        }

        static int LeadSilence(float[] d, int ch, float thr)
        {
            int frames = d.Length / ch;
            for (int i = 0; i < frames; i++)
                for (int c = 0; c < ch; c++) if (Math.Abs(d[i * ch + c]) > thr) return Math.Max(0, i - 64);
            return 0;
        }

        static int TrailEnd(float[] d, int ch, int start, int end, float thr)
        {
            for (int i = end - 1; i > start; i--)
                for (int c = 0; c < ch; c++) if (Math.Abs(d[i * ch + c]) > thr) return Math.Min(end, i + 2048);
            return end;
        }

        static void Fade(float[] d, int ch, int rate, float inSec, float outSec, bool loop)
        {
            int frames = d.Length / ch;
            if (loop) return;
            int fi = Math.Min(frames / 4, (int)(inSec * rate)), fo = Math.Min(frames / 2, (int)(outSec * rate));
            for (int i = 0; i < fi; i++) for (int c = 0; c < ch; c++) d[i * ch + c] *= i / (float)fi;
            for (int i = 0; i < fo; i++) for (int c = 0; c < ch; c++) d[(frames - 1 - i) * ch + c] *= i / (float)fo;
        }

        /// <summary>Equal-power crossfade of the tail into the head so the loop point is seamless.</summary>
        static float[] LoopCrossfade(float[] d, int ch, int rate, float seconds)
        {
            int frames = d.Length / ch;
            int f = Math.Min(frames / 4, (int)(seconds * rate));
            int n = frames - f;
            var o = new float[n * ch];
            Array.Copy(d, o, n * ch);
            for (int i = 0; i < f; i++)
            {
                float t = i / (float)f;
                float a = (float)Math.Sin(t * Math.PI * 0.5), b = (float)Math.Cos(t * Math.PI * 0.5);
                for (int c = 0; c < ch; c++) o[i * ch + c] = d[i * ch + c] * a + d[(n + i) * ch + c] * b;
            }
            return o;
        }

        static float[] ToMono(float[] d)
        {
            var o = new float[d.Length / 2];
            for (int i = 0; i < o.Length; i++) o[i] = (d[i * 2] + d[i * 2 + 1]) * 0.5f;
            return o;
        }

        static void Stats(float[] d, int ch, int rate, out float peak, out float rms, out float leadSilence, out float loopMatch)
        {
            peak = 0f; double sum = 0;
            for (int i = 0; i < d.Length; i++) { float a = Math.Abs(d[i]); if (a > peak) peak = a; sum += d[i] * d[i]; }
            rms = (float)Math.Sqrt(sum / Math.Max(1, d.Length));
            leadSilence = LeadSilence(d, ch, 0.004f) / (float)rate;
            int frames = d.Length / ch, w = Math.Min(frames / 4, rate / 4);
            double head = 0, tail = 0;
            for (int i = 0; i < w; i++) { head += d[i * ch] * d[i * ch]; tail += d[(frames - 1 - i) * ch] * d[(frames - 1 - i) * ch]; }
            loopMatch = (float)(Math.Min(head, tail) / Math.Max(Math.Max(head, tail), 1e-9));
        }

        static float Db(float a) => 20f * (float)Math.Log10(Math.Max(a, 1e-9f));
        static float Lin(float db) => (float)Math.Pow(10.0, db / 20.0);

        // ------------------------------------------------------------------ import plumbing

        static IEnumerable<string> AllSources()
        {
            if (!Directory.Exists(Downloads)) yield break;
            foreach (var f in Directory.GetFiles(Downloads, "*.*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext != ".ogg" && ext != ".wav" && ext != ".mp3") continue;
                string rel = f.Replace('\\', '/').Substring(Downloads.Length + 1);
                if (rel.Contains("/._")) continue; // macOS resource forks inside zips
                yield return rel;
            }
        }

        static AudioClip Stage(string relSource, out string asset)
        {
            asset = null;
            string src = Path.Combine(Downloads, relSource);
            if (!File.Exists(src)) { Debug.LogWarning("[AudioCurator] Missing " + src); return null; }
            Directory.CreateDirectory(Staging);
            string safe = relSource.Replace('/', '_').Replace(' ', '_');
            asset = Staging + "/" + safe;
            File.Copy(src, asset, true);
            AssetDatabase.ImportAsset(asset, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(asset) as AudioImporter;
            if (imp == null) return null;
            var s = imp.defaultSampleSettings;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.PCM;
            imp.defaultSampleSettings = s;
            imp.loadInBackground = false;
            imp.forceToMono = false;
            imp.SaveAndReimport();
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(asset);
            if (clip != null) clip.LoadAudioData();
            return clip;
        }

        static float[] Read(AudioClip clip)
        {
            var d = new float[clip.samples * clip.channels];
            clip.GetData(d, 0);
            return d;
        }

        static void WriteWav(string path, float[] data, int ch, int rate)
        {
            using (var fs = new FileStream(path, FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                int bytes = data.Length * 2;
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVE"));
                w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)ch); w.Write(rate);
                w.Write(rate * ch * 2); w.Write((short)(ch * 2)); w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes);
                foreach (var f in data) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(f * 32767f), -32768, 32767));
            }
        }

        /// <summary>Long music/ambience streams (Vorbis); short sounds decompress on load.</summary>
        static void ConfigureImports()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Output }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(p) as AudioImporter;
                if (imp == null) continue;
                string n = Path.GetFileNameWithoutExtension(p);
                bool longClip = n.StartsWith("music_") || n.StartsWith("amb_");
                var s = imp.defaultSampleSettings;
                s.loadType = longClip ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = longClip ? 0.6f : 0.75f;
                imp.defaultSampleSettings = s;
                imp.loadInBackground = longClip;
                imp.SaveAndReimport();
            }
        }

        static void Cleanup()
        {
            if (AssetDatabase.IsValidFolder(Staging)) AssetDatabase.DeleteAsset(Staging);
            AssetDatabase.Refresh();
        }
    }
}
