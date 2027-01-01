// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Weather that comes and goes by itself, in towns, in mazes and in the battles there. Rain, snow, mist, sand and petals are the effects of the original, which it shows only where a story asks for them. A part of the enhanced look.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Pal4.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pal4.Game
{
    /// Shows what the clock of the weather says. What a script or a cheat has chosen comes first, and scenes with a camera of their own are left as they are.
    [DefaultExecutionOrder(500)] public sealed class WeatherView : MonoBehaviour
    {
        /* what is left of the light, how far the sun is hidden, how much stronger the wind is, how loud rain and wind are; birds hide from what is rough */
        sealed class Kind { public string Effect; public Color Light = Color.white; public float Dull, Gust, Rain, Blow, Much = 1; public bool Rough, Thunder; }
        static readonly Kind[] Kinds =
        {
            new Kind(), new Kind { Effect = "w_rain_S", Light = new Color(0.8f, 0.84f, 0.9f), Dull = 0.8f, Gust = 0.3f, Rain = 0.3f, Rough = true }, new Kind { Effect = "w_rain_L", Light = new Color(0.64f, 0.69f, 0.78f), Dull = 1, Gust = 0.9f, Rain = 0.55f, Blow = 0.12f, Rough = true, Thunder = true },
            new Kind { Effect = "w_snow_S", Light = new Color(0.88f, 0.92f, 0.98f), Dull = 0.7f, Rough = true }, new Kind { Effect = "w_snowStorm", Light = new Color(0.78f, 0.83f, 0.92f), Dull = 1, Gust = 1.2f, Blow = 0.4f, Rough = true }, new Kind { Effect = "w_fog_L", Light = new Color(0.9f, 0.93f, 0.96f), Dull = 0.6f },
            new Kind { Effect = "w_sandStorm", Light = new Color(0.94f, 0.85f, 0.7f), Dull = 0.7f, Gust = 1.2f, Blow = 0.45f, Rough = true }, /* ten petals are enough for a story, but nobody would notice them here */ new Kind { Effect = "w_flower_rain", Gust = 0.15f, Much = 6 }
        };
        const string Low = "w_fog_S"; const float Soft = 5, Quick = 2;
        /* a test sees the places as they are, unless it wants the weather too */ public static bool Held = Array.IndexOf(Environment.GetCommandLineArgs(), "-autotest") >= 0 && Array.FindIndex(Environment.GetCommandLineArgs(), x => x.StartsWith("-weather")) < 0 && Array.IndexOf(Environment.GetCommandLineArgs(), "-withweather") < 0;
        public static bool On => !Held && Visuals.Enhanced && Options.Weather; /* for the sun, the clouds and the plants */ public static float Dull { get; private set; } public static float Gust { get; private set; } = 1;
        Main _g; readonly WeatherClock _clock = new WeatherClock(Environment.TickCount); readonly System.Random _dice = new System.Random(); SceneView _in, _field; int[] _climate; EffectView _view; string _shown; Kind _look = Kinds[0]; float _power, _day = 1, _bolt = 9, _flash, _rumble; bool _stir; readonly Dictionary<(int, int), float> _tops = new Dictionary<(int, int), float>();
        public Sky Now => _climate == null ? Sky.Clear : _clock.Now; public string Shown => _view == null ? null : _shown; public float Power => _power; public int Drops => _view == null ? 0 : _view.Drops; public int[] Place => _climate; public bool Rough => _power > 0.3f && _look.Rough; internal WeatherClock Clock => _clock; internal static string EffectOf(Sky s, bool low) => s == Sky.Fog && low ? Low : Kinds[(int)s].Effect; public int Bolts { get; private set; } public float Day => _day;
        public static WeatherView Create(Main g) { var v = g.gameObject.AddComponent<WeatherView>(); v._g = g; return v; }
        /// Somebody has just switched it on and wants to see it.
        public void Stir() => _stir = true;

        void LateUpdate()
        {
            SceneView s = SceneView.Live, field = _g.Scene; if (!On || !_g.InGame || _g.Loading || field == null || s == null || !s.Done || !s.isActiveAndEnabled) { Drop(); _in = null; _look = Kinds[0]; _shown = null; _power = _flash = Dull = 0; Gust = 1; Light(Color.white); Hear(0, 0); return; }
            float dt = Time.deltaTime; bool fresh = s != _in || _g.Ui.Veiled, fight = _g.Battle != null && _g.Battle.Ground == s; if (s != _in) { Drop(); _shown = null; _in = s; _tops.Clear(); }
            if (field != _field) { _field = field; _climate = _g.KindOf(field.World, field.Variant) == 1 ? null : Climate.Of(field.World, field.Scene); _clock.Enter(_climate); SunLook sun = SunLook.Of(field.Place); _day = sun == null ? 1 : Mathf.InverseLerp(0.15f, 0.5f, GroundLight.Bright(sun.Lit)); } if (_stir) { _stir = false; _clock.Stir(); }
            /* it does not change during a fight, a scene or while somebody reads in a window */ bool scene = !fight && _g.Rig.Scripted && _g.Story.Scene || _g.Hud.LookNow >= 0; if (!fight && !scene && _g.Windows.Count == 0) _clock.Tick(dt);
            int asked = _g.Hud.SkyNow; bool roof = fight && Climate.Roofed(s.Scene), mist = asked >= 3 && asked <= 5 || asked == 9; Kind want = asked >= 0 ? Kinds[0] : Kinds[(int)Now]; string effect = want.Effect;
            /* the field shows by itself what a script has chosen; a fight there gets the same */ if (asked >= 0) effect = fight && (!roof || mist) ? Hud.Skies[asked] : null; else if (Now == Sky.Fog) { if (roof || Climate.Covered(_climate)) { effect = Low; want = Kinds[0]; } } else if (roof) { effect = null; want = Kinds[0]; }
            if (effect != _shown && (fresh || _power <= 0 && _view == null)) { Drop(); _shown = effect; _look = want; Debug.Log($"[weather] {s.Place}: {effect ?? "clear"}"); } float to = effect != null && effect == _shown && !scene ? 1 : 0; _power = fresh ? to : Mathf.MoveTowards(_power, to, dt / (scene || asked >= 0 ? Quick : Soft));
            if (_shown != null && _power > 0 && _view == null) _view = EffectView.Create(_shown, s.transform, Vector3.zero, Quaternion.identity, 1)?.Matte();
            float day = fight && Climate.Dark(s.Scene) ? 0.2f : _day; if (_view != null) { Transform t = _view.transform; Vector3 f = _g.Rig.transform.forward; f.y = 0; t.position = fight ? Vector3.zero : _g.Rig.Looked; if (f.sqrMagnitude > 0.01f) t.rotation = Quaternion.LookRotation(f); _view.Dense(_power * _look.Much, /* mist shines at night if nobody dims it */ 0.35f + 0.65f * day, _look == Kinds[0] || _look == Kinds[(int)Sky.Fog] ? null : (Func<Vector3, float>)Top); if (_power <= 0 && _view.Drops == 0) Drop(); }
            Dull = _power * _look.Dull; Gust = 1 + _power * _look.Gust; Storm(dt); float k = _power * (0.45f + 0.55f * day); Light(Color.Lerp(Color.white, _look.Light, k) * (1 + 0.45f * _flash * _flash)); Hear(_power * _look.Rain, _power * _look.Blow);
        }
        void Drop() { if (_view != null) Destroy(_view.gameObject); _view = null; }
        /// How high the ground or a roof lies under the open sky; nothing falls any further. The grounds of battles have their sky among the walls.
        internal float Top(Vector3 p) { const float cell = 24; var k = (Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.z / cell)); if (_tops.TryGetValue(k, out float y)) return y; if (!_in.Solid.Floor(new Vector3((k.Item1 + 0.5f) * cell, 0, (k.Item2 + 0.5f) * cell), _in.Fight ? 330 : 1e6f, 1e6f, out y)) y = float.MinValue; if (_tops.Count > 60000) _tops.Clear(); return _tops[k] = y; }
        /// A soft light every now and then, and the thunder after it.
        void Storm(float dt)
        {
            _flash = Mathf.MoveTowards(_flash, 0, dt * 1.8f); if (_rumble > 0 && (_rumble -= dt) <= 0) Roll(); if (!_look.Thunder || _power < 0.9f || (_bolt -= dt) > 0) return; _bolt = 9 + 17 * (float)_dice.NextDouble(); _rumble = 0.5f + 1.9f * (float)_dice.NextDouble(); _flash = 1; Bolts++;
        }

        // ---- the light under the clouds
        static readonly int ToneId = Shader.PropertyToID("_Tone"); MeshRenderer _veil; Material _tone; public Color Tone { get; private set; } = Color.white;
        void Light(Color c)
        {
            Tone = c; bool any = Mathf.Abs(c.r - 1) + Mathf.Abs(c.g - 1) + Mathf.Abs(c.b - 1) > 0.006f; if (_veil == null) { if (!any) return; Shader sh = Resources.Load<Shader>("Shaders/Pal4Weather"); if (sh == null) return; var m = new Mesh { name = "overcast", vertices = new[] { new Vector3(-1, -1), new Vector3(-1, 3), new Vector3(3, -1) }, triangles = new[] { 0, 1, 2 }, bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f) };
                var o = new GameObject("overcast") { layer = 4 /* not in the mirrors */ }; o.transform.SetParent(_g.Rig.Camera.transform, false); o.AddComponent<MeshFilter>().sharedMesh = m; _veil = o.AddComponent<MeshRenderer>(); _veil.shadowCastingMode = ShadowCastingMode.Off; _veil.receiveShadows = false; _veil.motionVectorGenerationMode = MotionVectorGenerationMode.Camera; _veil.sharedMaterial = _tone = new Material(sh); }
            _veil.enabled = any; if (any) _tone.SetVector(ToneId, new Vector4(Mathf.Min(1, c.r), Mathf.Min(1, c.g), Mathf.Min(1, c.b), Mathf.Clamp01(Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - 1)));
        }

        // ---- what one hears: the game has no such sounds, so they are reckoned
        AudioSource _fall, _blow, _roll; AudioClip _thunder; Task<(float[] rain, float[] wind, float[] thunder)> _noise; float _rain, _wind; public float Loud => Mathf.Max(_rain, _wind);
        void Hear(float rain, float wind)
        {
            if (_g.Sound.Hush || !_g.Movie.Finished) rain = wind = _rain = _wind = 0; float dt = Mathf.Min(0.1f, Time.unscaledDeltaTime); _rain = Mathf.MoveTowards(_rain, rain, dt * 0.4f); _wind = Mathf.MoveTowards(_wind, wind, dt * 0.4f);
            if (_fall == null) { if (rain + wind <= 0) return; if (_noise == null) _noise = Task.Run(() => (WeatherNoise.Rain(), WeatherNoise.Wind(), WeatherNoise.Thunder())); if (!_noise.IsCompleted) return; if (_noise.IsFaulted) { Debug.LogWarning("weather sounds: " + _noise.Exception.GetBaseException().Message); _noise = Task.FromResult((new float[64], new float[64], new float[64])); return; }
                AudioClip Clip(string name, float[] x) { AudioClip c = AudioClip.Create(name, x.Length, 1, WeatherNoise.Rate, false); c.SetData(x, 0); return c; } AudioSource Source(AudioClip c, bool loop) { AudioSource a = gameObject.AddComponent<AudioSource>(); a.playOnAwake = false; a.clip = c; a.loop = loop; a.volume = 0; return a; } var n = _noise.Result; _thunder = Clip("thunder", n.thunder); _fall = Source(Clip("rain", n.rain), true); _blow = Source(Clip("wind", n.wind), true); _roll = Source(null, false); }
            void Set(AudioSource a, float loud) { a.volume = loud * Options.Sound; if (loud > 0.001f != a.isPlaying) { if (a.isPlaying) a.Stop(); else a.Play(); } } Set(_fall, _rain); Set(_blow, _wind);
        }
        void Roll() { if (_roll == null || _g.Sound.Hush || !_g.Movie.Finished) return; _roll.volume = 1; _roll.pitch = 0.85f + 0.3f * (float)_dice.NextDouble(); _roll.PlayOneShot(_thunder, (0.35f + 0.3f * (float)_dice.NextDouble()) * Options.Sound); }
    }

    /// Rain, wind and thunder made of noise. The first two can be repeated without a seam.
    public static class WeatherNoise
    {
        public const int Rate = 22050;
        sealed class Pass { float _y; public float Low(float x, float hertz) => _y += (1 - (float)Math.Exp(-2 * Math.PI * hertz / Rate)) * (x - _y); }
        /// The end runs over into the beginning.
        static float[] Ring(float[] x, int over) { var y = new float[x.Length - over]; Array.Copy(x, y, y.Length); for (int i = 0; i < over; i++) { double k = (i + 0.5) / over * Math.PI / 2; y[i] = (float)(x[i] * Math.Sin(k) + x[y.Length + i] * Math.Cos(k)); } return y; }
        static float[] Even(float[] x, float want) { double sum = 0; foreach (float v in x) sum += v * v; float k = want / (float)Math.Sqrt(Math.Max(1e-12, sum / x.Length)); for (int i = 0; i < x.Length; i++) x[i] = (float)Math.Tanh(x[i] * k); return x; }
        public static float[] Rain()
        {
            var dice = new System.Random(11); int over = Rate / 2; var x = new float[Rate * 7 + over]; Pass top = new Pass(), low = new Pass(), deep = new Pass(); for (int i = 0; i < x.Length; i++) { float w = (float)dice.NextDouble() * 2 - 1, a = top.Low(w, 6500); x[i] = a - 0.85f * low.Low(a, 700) + 0.5f * deep.Low(w, 240); }
            /* single drops close by */ for (int n = 0; n < 420; n++) { int at = dice.Next(x.Length - 400); double f = 1300 + 2600 * dice.NextDouble(), loud = 0.25 + 0.5 * dice.NextDouble() * dice.NextDouble(); for (int i = 0; i < 400; i++) x[at + i] += (float)(loud * Math.Exp(-i / 70.0) * Math.Sin(2 * Math.PI * f * i / Rate)); } return Even(Ring(x, over), 0.16f);
        }
        public static float[] Wind()
        {
            var dice = new System.Random(12); int over = Rate, length = Rate * 10; var x = new float[length + over]; Pass a = new Pass(), b = new Pass(), c = new Pass(); for (int i = 0; i < x.Length; i++) { double t = 2 * Math.PI * i / length; float w = (float)dice.NextDouble() * 2 - 1, f = (float)(330 + 130 * Math.Sin(t * 2) + 80 * Math.Sin(t * 5 + 1)), y = b.Low(a.Low(w, f), f); x[i] = (y - c.Low(y, 90)) * (float)(0.68 + 0.22 * Math.Sin(t * 3 + 2) + 0.1 * Math.Sin(t * 7)); } return Even(Ring(x, over), 0.2f);
        }
        public static float[] Thunder()
        {
            var dice = new System.Random(13); var x = new float[Rate * 5]; Pass a = new Pass(), b = new Pass(); double[] at = { 0, 0.35, 0.8, 1.5, 2.1 }, loud = { 1, 0.7, 0.85, 0.45, 0.3 }; for (int i = 0; i < x.Length; i++) { double t = (double)i / Rate, e = 0; for (int k = 0; k < at.Length; k++) if (t > at[k]) e += loud[k] * Math.Min(1, (t - at[k]) / 0.06) * Math.Exp(-(t - at[k]) / 0.55); x[i] = b.Low(a.Low((float)dice.NextDouble() * 2 - 1, 170), 170) * (float)(e * Math.Min(1, (5 - t) / 0.8)); } return Even(x, 0.2f);
        }
    }
}
