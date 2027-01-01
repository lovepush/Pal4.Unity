// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Behaviour follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Pal3.Core.DataReader.Bink;
using Pal4.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace Pal4.Game
{
    /// Music (.smp packages), voices (.mp3) and effects (.wav) from the original data.
    public sealed class Sound : MonoBehaviour
    {
        AudioSource _music, _past, _voice; /* the tune before fades out while the next one begins */ float _pastFade, _pastSpeed; bool _comes, _once, _held, _broken; readonly List<AudioSource> _fx = new List<AudioSource>(); readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>(); public string Music { get; private set; } = ""; float _fade = 1, _fadeSpeed; int _voiceId; public bool VoicePlaying => _voice.isPlaying; public string LastError = "";
        void Awake() { _music = gameObject.AddComponent<AudioSource>(); _music.loop = true; _past = gameObject.AddComponent<AudioSource>(); _voice = gameObject.AddComponent<AudioSource>(); foreach (AudioSource a in new[] { _music, _past, _voice }) { a.playOnAwake = false; a.spatialBlend = 0; } }
        float _lastSfxVol = -1;
        void Update() { Guard(); if (_fadeSpeed != 0) { _fade = Mathf.Clamp01(_fade + _fadeSpeed * Time.unscaledDeltaTime); if (_fade <= 0 && _fadeSpeed < 0) { _music.Stop(); _fadeSpeed = 0; } } float sfx = Options.Sound; if (sfx != _lastSfxVol) { _lastSfxVol = sfx; _voice.volume = sfx; foreach (AudioSource a in _fx) a.volume = sfx; } float loud = Options.Music * (Options.Duck && _voice.isPlaying ? 0.6f : 1); _music.volume = loud * _fade; if (_past.clip != null) { _pastFade -= _pastSpeed * Time.unscaledDeltaTime; _past.volume = loud * Mathf.Max(0, _pastFade); if (_pastFade <= 0) Clear(_past); } }
        // ---- other headphones, a call, another program that takes the sound: the system throws away everything that plays
        int _lost; bool _sang, _talks; float _songAt, _talkAt, _from; string _line; readonly Dictionary<AudioSource, string> _loops = new Dictionary<AudioSource, string>(); /* for the tests */ public int Mended { get; private set; } public float MusicAt => _music.clip == null ? 0 : _music.time;
        void OnEnable() => AudioSettings.OnAudioConfigurationChanged += Lost; void OnDisable() => AudioSettings.OnAudioConfigurationChanged -= Lost; void Lost(bool device) => _lost = 4; void OnApplicationPause(bool on) { if (!on && _lost == 0) _lost = 4; }
        /// Remembers in every frame what plays, and brings it back a few frames after it was lost.
        void Guard()
        {
            if (_lost == 0) { if (_sang = _music.isPlaying) _songAt = _music.time; if (_talks = _voice.isPlaying) _talkAt = _voice.time; return; } if (--_lost > 0) return; Mended++; Debug.Log($"[sound] output changed: music {_sang}/{_music.isPlaying} voice {_talks}/{_voice.isPlaying}");
            if (_sang && !_music.isPlaying && !_held && !_comes && Music.Length > 0) { string name = Music; bool loop = _music.loop; string f = null; try { f = MusicFile(name); } catch (Exception e) { LastError = e.Message; } if (f != null) StartCoroutine(Load(f, AudioType.MPEG, false, (c, e) => { if (c == null) { LastError = e; return; } if (_comes || _music.isPlaying || !name.Equals(Music, StringComparison.OrdinalIgnoreCase)) { Destroy(c); return; } Clear(_music); _music.clip = c; _music.loop = loop; _music.time = Mathf.Clamp(_songAt, 0, Mathf.Max(0, c.length - 0.1f)); _music.Play(); })); }
            if (_talks && !_voice.isPlaying && _line != null && _voice.clip != null && _talkAt < _voice.clip.length - 0.3f) { float at = _talkAt; Voice(_line); _from = at; }
            if (_fx.Exists(a => a.isPlaying)) return; foreach (AudioClip c in _clips.Values) if (c != null) Destroy(c); _clips.Clear(); var again = new List<string>(_loops.Values); _loops.Clear(); foreach (AudioSource a in _fx) a.clip = null; foreach (string n in again) Effect(n, 0);
        }
        static void Clear(AudioSource a) { a.Stop(); if (a.clip != null) Destroy(a.clip); a.clip = null; }
        static IEnumerator Load(string file, AudioType type, bool stream, Action<AudioClip, string> done)
        {
            using (UnityWebRequest q = UnityWebRequestMultimedia.GetAudioClip(new Uri(file).AbsoluteUri, type))
            {
                ((DownloadHandlerAudioClip)q.downloadHandler).streamAudio = stream; yield return q.SendWebRequest(); AudioClip c = null; string e = q.error; if (q.result == UnityWebRequest.Result.Success) try { c = DownloadHandlerAudioClip.GetContent(q); } catch (Exception x) { e = x.Message; } done(c, e);
            }
        }
        /// A .smp file is a CPK package with one mp3 inside.
        static string MusicFile(string name)
        {
            if (name.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4); string smp = GameData.Loose($"Music/{name}.smp"); if (smp == null) return GameData.Loose($"Music/{name}.mp3"); string dir = Path.Combine(Application.temporaryCachePath, "music"), o = Path.Combine(dir, name.ToLowerInvariant() + ".mp3"); if (File.Exists(o)) return o;
            using (var a = new CpkArchive(smp)) foreach (string f in a.ListFiles()) { Directory.CreateDirectory(dir); string t = o + "." + Guid.NewGuid().ToString("N"); File.WriteAllBytes(t, a.Read(f)); try { File.Move(t, o); } catch (IOException) { if (!File.Exists(o)) throw; File.Delete(t); } return o; } return null;
        }
        /// With <paramref name="once"/> the tune ends by itself, as the ones after a fight do. What played before fades out in the seconds of <paramref name="away"/>. With <paramref name="anew"/> it begins from its start even if it plays already.
        public void PlayMusic(string name, float fade = 1, bool once = false, float away = 1, bool anew = false)
        {
            if (string.IsNullOrEmpty(name)) return; if (name.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4); if (!anew && name.Equals(Music, StringComparison.OrdinalIgnoreCase) && (_comes || _music.isPlaying)) { _once = once; if (!_comes) { _music.loop = !once; _fadeSpeed = 1 / Mathf.Max(0.1f, fade); } return; } Music = name; _once = once; _comes = true; _held = _broken = false; if (_music.isPlaying) _fadeSpeed = -1 / Mathf.Max(0.1f, away); string f = null; try { f = MusicFile(name); } catch (Exception e) { LastError = e.Message; } if (f == null) { _comes = false; _broken = true; Debug.LogWarning("music missing: " + name); return; }
            StartCoroutine(Load(f, AudioType.MPEG, false, (c, e) => { bool meant = _comes && name.Equals(Music, StringComparison.OrdinalIgnoreCase); if (c == null) { LastError = e; Debug.LogWarning($"music {name}: {e}"); if (meant) { _comes = false; _broken = true; } return; } if (!meant) { Destroy(c); return; } _comes = false; Clear(_past); if (_music.isPlaying) { (_music, _past) = (_past, _music); _pastFade = _fade; _pastSpeed = 1 / Mathf.Max(0.1f, away); } else Clear(_music); _music.clip = c; _music.loop = !_once; _fade = 0; _fadeSpeed = 1 / Mathf.Max(0.1f, fade); _music.Play(); if (_held) _music.Pause(); /* a script held it before its file was read */ }));
        }
        public bool Endless => _music.loop; public bool Playing => _music.isPlaying; /* seconds to its end; none while the file is still read */ public float Left => _comes || !_music.isPlaying || _music.clip == null ? float.MaxValue : _music.clip.length - _music.time; /// A tune that plays once has come to its end.
        /* for tests: near the end of the tune */ public void Hasten(float left) { if (_music.clip != null) _music.time = Mathf.Max(0, _music.clip.length - left); } public bool Over => Music.Length > 0 && !_comes && !_held && (_broken || !_music.loop && !_music.isPlaying); /* the tune that plays may go to its end, but not begin again */ public void Last() { _once = true; if (!_comes) _music.loop = false; }
        public void StopMusic(float fade) { Music = ""; _comes = _held = false; _fadeSpeed = -1 / Mathf.Max(0.1f, fade); }
        public void PauseMusic(bool on) { _held = on; if (on) _music.Pause(); else { _music.UnPause(); if (!_music.isPlaying && _music.clip != null && Music.Length > 0) _music.Play(); } }
        /// Nothing new is heard while a scene is skipped.
        public bool Hush; bool _voiceComes; /* the line has a voice that has not ended yet */ public bool VoiceBusy => _voiceComes || _voice.isPlaying; public bool Spoke { get; private set; } public float VoiceLength => _voice.clip == null ? 0 : _voice.clip.length;
        IEnumerator Quicker(AudioClip c, float speed, int id)
        {
            var x = new float[c.samples * c.channels]; int ch = c.channels, rate = c.frequency; if (!c.GetData(x, 0)) { Say(c, id); yield break; } var t = System.Threading.Tasks.Task.Run(() => Stretch.Faster(x, ch, rate, speed)); while (!t.IsCompleted) yield return null; if (t.IsFaulted || t.Result.Length < ch) { Say(c, id); yield break; }
            AudioClip f = AudioClip.Create(c.name, t.Result.Length / ch, ch, rate, false); f.SetData(t.Result, 0); Destroy(c); Say(f, id);
        }
        void Say(AudioClip c, int id) { if (id != _voiceId) { Destroy(c); return; } _voiceComes = false; Spoke = true; _voice.clip = c; if (_from > 0 && _from < c.length) _voice.time = _from; _from = 0; _voice.Play(); }
        public void Voice(string id) { StopVoice(); _line = id; _from = 0; Spoke = false; if (Hush) return; if (string.IsNullOrEmpty(id)) return; string f = GameData.Loose($"PALSound/{id}.mp3"); if (f == null) return; int n = ++_voiceId; _voiceComes = true; StartCoroutine(Load(f, AudioType.MPEG, false, (c, e) => { if (c == null) { LastError = e; if (n == _voiceId) _voiceComes = false; return; } if (n != _voiceId) { Destroy(c); return; } if (Options.StorySpeed > 1) StartCoroutine(Quicker(c, Options.StorySpeed, n)); else Say(c, n); })); }
        public void StopVoice() { _voiceId++; _voiceComes = false; if (_voice.clip != null) { _voice.Stop(); Destroy(_voice.clip); _voice.clip = null; } }
        /// The small sounds of the windows, from the weakest to the strongest: another row, a button, a question, a message, something that cannot be pressed.
        static readonly string[] Softs = { "wa02", "wa01", "wa03", "wa04", "wa05" }; string _soft; int _heard = -1; /* for the tests */ public readonly List<string> Told = new List<string>();
        /// One of them at most is heard in a frame, and none when what was pressed makes a sound of its own.
        public void Soft(string name) { if (Array.IndexOf(Softs, name) >= Array.IndexOf(Softs, _soft)) _soft = name; }
        void LateUpdate() { if (_soft == null) return; string n = _soft; _soft = null; if (_heard != Time.frameCount) Effect(n, 1); }
        /* a place that waits for its file is taken: two new sounds at once took the same one, and only the second was heard */ readonly HashSet<AudioSource> _waits = new HashSet<AudioSource>(); readonly Dictionary<AudioSource, int> _cues = new Dictionary<AudioSource, int>(); int _cue;
        /// Cuts one sound short; the number is what Effect has given. It does nothing when something else is heard there by now.
        public void Cut(int cue) { foreach (AudioSource s in _fx) if (_cues.TryGetValue(s, out int c) && c == cue) { _cues[s] = 0; _loops.Remove(s); s.Stop(); return; } }
        public int Effect(string name, int loops)
        {
            _heard = Time.frameCount; Told.Add(name); if (Told.Count > 60) Told.RemoveRange(0, 30); if (Hush) return 0; string f = GameData.Loose($"PALSound/{name}.wav") ?? GameData.Loose($"PALSound/{name}.mp3") ?? GameData.Loose($"PALSound/{name}"); if (f == null) { Debug.LogWarning("sound missing: " + name); return 0; } AudioSource s = _fx.Find(a => !a.isPlaying && !_waits.Contains(a)); if (s == null) { s = gameObject.AddComponent<AudioSource>(); s.playOnAwake = false; s.volume = Options.Sound; _fx.Add(s); } bool loop = loops <= 0;
            int cue = _cues[s] = ++_cue; _loops.Remove(s); if (loop) _loops[s] = name; void Go(AudioClip c) { _waits.Remove(s); if (_cues[s] != cue) return; s.clip = c; s.loop = loop; s.Play(); } if (_clips.TryGetValue(f, out AudioClip k)) { Go(k); return cue; } _waits.Add(s); StartCoroutine(Load(f, f.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) ? AudioType.MPEG : AudioType.WAV, false, (c, e) => { if (c == null) { _waits.Remove(s); LastError = e; Debug.LogWarning($"sound {name}: {e}"); return; } _clips[f] = c; Go(c); })); return cue;
        }
        /* the steps are no news: they neither hush the small sounds of the windows nor count as told */ AudioSource _feet; public int Steps { get; private set; } public string Trod { get; private set; } = "";
        public void Step(string name, float loud)
        {
            if (Hush || loud <= 0) return; string f = GameData.Loose($"PALSound/{name}.wav"); if (f == null) return; Steps++; Trod = name; if (_feet == null) { _feet = gameObject.AddComponent<AudioSource>(); _feet.playOnAwake = false; } void Go(AudioClip c) => _feet.PlayOneShot(c, loud * Options.Sound);
            if (_clips.TryGetValue(f, out AudioClip k) && k != null) { Go(k); return; } StartCoroutine(Load(f, AudioType.WAV, false, (c, e) => { if (c == null) { LastError = e; return; } _clips[f] = c; Go(c); }));
        }
        public void StopEffects() { _loops.Clear(); foreach (AudioSource a in _fx) a.Stop(); }
    }

    /// Decides which music plays, by the rules of the original. Every scene has a tune (or none). A script may put one in front of it: 0 until it is stopped, even in other scenes; 1 once; 2 as long as the scene lasts. When that one ends or is taken away, the tune of the scene comes back. The big map, the goods of a shop and the title have tunes of their own, which take the place of any other.
    public sealed class Jukebox
    {
        enum By { Scene, Fight, Script, Special } By _by; int _mode; float _away = 1, _near; bool _story; readonly Main _g; Sound S => _g.Sound; public Jukebox(Main g) { _g = g; } public string State => $"{_by}/{_mode} scene {(_g.AreaMusic.Length > 0 ? _g.AreaMusic : "-")}";
        public void Reset() { _by = By.Scene; _mode = 0; _away = 1; _near = 0; _story = false; }
        void Tell(string what) => Debug.Log($"[music] {what}: {State}");
        void Back(float away) { bool anew = _by == By.Script; _by = By.Scene; if (_g.AreaMusic.Length > 0) S.PlayMusic(_g.AreaMusic, 3, false, away, anew); else S.StopMusic(away); }
        /// A scene has been entered, or a fight is over; its tune is known.
        public void Enter() { if (_by != By.Script || _mode != 0) Back(_by == By.Script ? _away : 1); Tell("enter"); }
        public void Fight() { _story = _by == By.Script; _by = By.Fight; Tell("fight"); }
        /// The tune of the fight itself: the one that the story has asked for, else that of the ground. It is there at once.
        public void Fight(string track, bool asked) => S.PlayMusic(track, 0.1f, false, asked && _story ? _away : 1, true);
        /// The big map, the goods of a shop, the title. Whoever shuts them brings the tune of the place back with Main.Music.
        public void Special(string track) { float away = _by == By.Script ? _away : 1; _by = By.Special; S.PlayMusic(track, 3, false, away, true); Tell("special " + track); }
        public void Play(string track, int mode, float fade, float away) { _away = away; if (string.IsNullOrEmpty(track)) return; _by = By.Script; _mode = mode; _near = 0; S.PlayMusic(track, fade, mode == 1, 1, true); Tell("script " + track); }
        public void Stop(int mode, float fade) { if (mode == 0) { if (_by == By.Script || _g.AreaMusic.Length > 0) Back(_by == By.Script ? fade : 1); } else { _mode = mode; _away = fade; if (mode == 1 && _by == By.Script) { S.Last(); _near = fade; } } Tell($"stop {mode}"); }
        public void Tick()
        {
            /* the last seconds of a tune that may end lie over the first of the next */ if (_by == By.Script && _mode == 1 && (S.Over || S.Left <= _near)) { Back(_away); Tell("over"); }
            /* its window has gone in another way */ if (_by == By.Special && _g.Windows.Count == 0 && !_g.Scripts.Busy && !_g.Loading && _g.Scene != null) _g.Music(_g.Scene.World);
        }
    }

    /// Plays the original Bink movies. Decoding runs on its own thread.
    public sealed class Movie : MonoBehaviour
    {
        public Texture2D Texture { get; private set; } public bool Finished { get; private set; } = true; public string Error; bool _paused; public bool Paused { get => _paused; set { if (_paused == value || Finished) return; _paused = value; if (_source != null) { if (value) _source.Pause(); else _source.UnPause(); } } } BinkMediaPlayer _player; Thread _thread; volatile bool _stop, _end; readonly ConcurrentQueue<byte[]> _frames = new ConcurrentQueue<byte[]>(), _free = new ConcurrentQueue<byte[]>(); readonly ConcurrentQueue<float[]> _audio = new ConcurrentQueue<float[]>(); float[] _part; int _at; AudioSource _source; double _clock; int _shown; public int Shown => _shown; double _frame; volatile int _buffered;
        public bool Play(string file)
        {
            Close(); byte[] b = GameData.Read("videoa.cpk", file) ?? GameData.Read("videob.cpk", file); if (b == null) { Error = "movie missing: " + file; return false; }
            try { _player = new BinkMediaPlayer(new MemoryStream(b, false), AudioSettings.outputSampleRate); } catch (Exception e) { Error = e.Message; return false; }
            BinkVideoInfo i = _player.Info; Texture = new Texture2D(i.Width, i.Height, TextureFormat.RGBA32, false); _frame = _player.FrameDurationSeconds; _clock = 0; _shown = 0; _stop = _end = false; Finished = false; int size = i.Width * i.Height * 4; BinkMediaPlayer p = _player;
            _thread = new Thread(() =>
            {
                var pcm = new float[4096];
                try { while (!_stop) { if (_frames.Count >= 12) { Thread.Sleep(3); continue; } if (!p.DecodeNextFrame()) break; if (!_free.TryDequeue(out byte[] f)) f = new byte[size]; p.Video.CopyRgba32(f); _frames.Enqueue(f); for (int n; (n = p.ReadAudioSamples(pcm)) > 0;) { var c = new float[n]; Array.Copy(pcm, c, n); _audio.Enqueue(c); _buffered += n; } } }
                catch (Exception e) { Error = e.Message; } _end = true;
            }) { IsBackground = true, Name = "bink" }; _thread.Start();
            if (_source == null) { _source = gameObject.AddComponent<AudioSource>(); _source.playOnAwake = false; _source.loop = true; } if (p.HasAudio) { _rate = AudioSettings.outputSampleRate; Listen(); } return true;
        }
        int _rate, _lost; void Listen() { _source.clip = AudioClip.Create("movie", _rate, 2, _rate, true, Fill); _source.Play(); if (_paused) _source.Pause(); }
        void OnEnable() => AudioSettings.OnAudioConfigurationChanged += Lost; void OnDisable() => AudioSettings.OnAudioConfigurationChanged -= Lost; void Lost(bool device) => _lost = 4;
        void Fill(float[] d) { for (int i = 0; i < d.Length;) { if (_part == null && !_audio.TryDequeue(out _part)) { Array.Clear(d, i, d.Length - i); return; } int n = Math.Min(d.Length - i, _part.Length - _at); Array.Copy(_part, _at, d, i, n); i += n; _at += n; if (_at >= _part.Length) { _part = null; _at = 0; } } }
        void Update()
        {
            if (_lost > 0 && --_lost == 0 && !Finished && _source != null && _source.clip != null && (_paused || !_source.isPlaying)) Listen(); if (Finished || _paused) return; if (_shown == 0 && _frames.Count < 4 && !_end) return; _clock += Mathf.Min(0.25f, Time.unscaledDeltaTime); /* no leap after a call */ bool got = false; byte[] f = null; while (_shown * _frame <= _clock && _frames.TryDequeue(out byte[] n)) { if (f != null) _free.Enqueue(f); f = n; _shown++; got = true; }
            if (got) { Texture.LoadRawTextureData(f); Texture.Apply(false); _free.Enqueue(f); } else if (_end && _frames.IsEmpty) Close();
        }
        public void Close() { _stop = true; _paused = false; if (_thread != null) { _thread.Join(2000); _thread = null; } if (_source != null) { _source.Stop(); _source.clip = null; } _player?.Dispose(); _player = null; while (_frames.TryDequeue(out _)) { } while (_free.TryDequeue(out _)) { } while (_audio.TryDequeue(out _)) { } _part = null; _at = 0; if (Texture != null) { Destroy(Texture); Texture = null; } Finished = true; }
        void OnDestroy() => Close();
    }
}
