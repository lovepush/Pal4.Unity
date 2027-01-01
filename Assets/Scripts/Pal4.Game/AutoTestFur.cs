// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended test of fur: no hide may be seen between the hairs, from no side, and it has to stir.

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.LowLevel;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// The pelt from eight sides, as painted and as hairs, and which part of its hide shows. Then somebody stands, walks and runs, and every hair is watched: six pictures from the front and six from behind lie in one.
        IEnumerator Pelt(Actor a, Vector3 at, Quaternion front)
        {
            void Set(bool on) { Options.Hair = on; Visuals.Instance.Changed(false); } IEnumerator Grown() { float end = Time.realtimeSinceStartup + 15; while (Time.realtimeSinceStartup < end && (AttireLook.Busy || a.Strands == null || !a.Strands.Drawn)) yield return null; yield return new WaitForSecondsRealtime(0.4f); }
            _worst = _slit = 0; _where = _slitAt = ""; if (Arg("-early") == null) AfterBodies();
            string id = a.Model.Id; foreach (var (name, turn, up) in new[] { ("front", 0f, 14f), ("left", -35f, 14f), ("right", 35f, 14f), ("sideL", -90f, 12f), ("sideR", 90f, 12f), ("rear", 180f, 16f), ("above", 0f, 48f), ("low", 15f, -14f) })
            {
                Vector3 look = at + Vector3.up * (a.Height * 0.8f), off = front * Quaternion.Euler(-up, turn, 0) * Vector3.forward * 46; _g.Rig.Fix(look + off, look); if (Arg("-old") != null) { Set(false); yield return Wait(5); yield return Shot($"{id}_fur_{name}_old"); } Set(true); yield return Grown(); yield return Shot($"{id}_fur_{name}_new");
                yield return Bare(a, name);
            }
            if (Arg("-still") == null) yield return Stirs(a, at, front); Expect(_worst < 8, $"{id} hardly any hide shows between the hairs: {_worst:0.00}% at most ({_where})"); Expect(_slit < 3, $"{id} the fur has no slits: {_slit:0.00}% at most ({_slitAt})");
        }
        /// Without a window the test draws by itself, and at the end of LateUpdate the bodies still have the shape of the picture before: they would lag one behind their hairs. From here on it draws after them, as the game does.
        void AfterBodies()
        {
            if (_rt == null || _late) return; PlayerLoopSystem all = PlayerLoop.GetCurrentPlayerLoop(); for (int i = 0; i < all.subSystemList.Length; i++)
            {
                if (all.subSystemList[i].type != typeof(UnityEngine.PlayerLoop.PostLateUpdate)) continue; var s = new List<PlayerLoopSystem>(all.subSystemList[i].subSystemList); int k = s.FindIndex(x => x.type == typeof(UnityEngine.PlayerLoop.PostLateUpdate.UpdateAllSkinnedMeshes)); if (k < 0) break; s.Insert(k + 1, new PlayerLoopSystem { type = typeof(AutoTest), updateDelegate = () => { if (this != null && _late) Draw(); } }); all.subSystemList[i].subSystemList = s.ToArray(); PlayerLoop.SetPlayerLoop(all); _late = true;
            }
            Expect(_late, "the test draws after the bodies");
        }
        Color32[] Points() { RenderTexture old = RenderTexture.active; RenderTexture.active = _rt; var t = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); Color32[] c = t.GetPixels32(); Destroy(t); RenderTexture.active = old; return c; } static bool Pink(Color32 c) => c.r > 90 && c.r > c.g * 2 + 20 && c.b > c.g * 2 + 20;
        float _worst, _slit; string _where, _slitAt;
        /// How much of what shows lies together. Single points between hairs of the same colour are fur, a slit is not.
        int Slits(Color32[] c)
        {
            int w = _rt.width, h = _rt.height, n = 0; const int S = 11; var sum = new int[(w + 1) * (h + 1)]; for (int y = 0; y < h; y++) { int row = 0; for (int x = 0; x < w; x++) { if (Pink(c[y * w + x])) row++; sum[(y + 1) * (w + 1) + x + 1] = sum[y * (w + 1) + x + 1] + row; } }
            for (int y = S; y <= h; y++) for (int x = S; x <= w; x++) if (sum[y * (w + 1) + x] - sum[(y - S) * (w + 1) + x] - sum[y * (w + 1) + x - S] + sum[(y - S) * (w + 1) + x - S] > S * S * 6 / 10) n++; return n;
        }
        /// Which part of the hide can be seen between the hairs: it gets a colour that is nowhere else, below them and without them.
        IEnumerator Bare(Actor a, string name)
        {
            Time.timeScale = 0; StrandModel m = a.Strands.Model; a.Model.Ground(m.Rules, true, m.Growth.Root, new Vector3(2, 0, 2)); yield return Wait(4); Color32[] with = Points(); if (Arg("-hides") != null) yield return Shot($"{a.Model.Id}_fur_{name}_hide"); a.Strands.Renderer.forceRenderingOff = true; yield return Wait(4); Color32[] bare = Points(); a.Strands.Renderer.forceRenderingOff = false; a.Model.Ground(m.Rules, true, m.Growth.Root, m.Growth.Hide); yield return Wait(2); Time.timeScale = 1;
            int all = 0, seen = 0; for (int i = 0; i < bare.Length; i++) if (Pink(bare[i])) { all++; if (Pink(with[i])) seen++; } float share = 100f * seen / Mathf.Max(1, all); if (share > _worst) { _worst = share; _where = name; } float slit = 100f * Slits(with) / Mathf.Max(1, all); if (slit > _slit) { _slit = slit; _slitAt = name; } Note($"{a.Model.Id} fur {name}: hide {all} points, {share:0.00}% of it shows, {slit:0.00}% in slits"); /* from below one looks at its inner side, where nothing grows */ if (share >= 4 || slit >= (name == "low" ? 3 : 1)) Debug.LogError($"{a.Model.Id} fur {name}: the hide shows");
        }
        IEnumerator Stirs(Actor a, Vector3 at, Quaternion front)
        {
            StrandModel m = a.Strands.Model; StrandGrowth g = m.Growth; const int P = StrandGrowth.Points; int from = g.Hairs, n = g.Furs; var kind = new Vector4[m.Kind.count]; m.Kind.GetData(kind); var now = new Vector4[a.Strands.Points.count]; var aim = new Vector4[now.Length]; float unit = Mathf.Clamp(a.Height / 72, 0.5f, 3); Vector3 way = front * Vector3.forward, home = at + Vector3.up * 700; Time.captureDeltaTime = 1 / 60f; int Side = Mathf.Min(1000, _rt.height); string id = a.Model.Id;
            foreach (var (clip, speed, what) in new[] { ("C01", 0f, "stands"), ("C02", Actor.WalkSpeed, "walks"), ("C03", Actor.RunSpeed, "runs") })
            {
                if (a.Model.Clip(clip) == null) continue; var open = new Dictionary<int, int>(); float most = 0, gape = 0; /* as it is, then with the hide in a colour that is nowhere else, then that without the hairs. Nothing stops meanwhile: some of it would only be seen in motion */ for (int pass = speed > 0 ? 2 : 0; pass >= 0; pass--)
                {
                if (pass > 0) a.Model.Ground(m.Rules, true, g.Root, new Vector3(2, 0, 2)); else a.Model.Ground(m.Rules, true, g.Root, g.Hide); a.Strands.Renderer.forceRenderingOff = pass == 2; a.Place(home, a.Yaw); a.Play(clip, -1, 0, true); var lo = new Vector3[n]; var hi = new Vector3[n]; var sum = new Vector3[n]; for (int i = 0; i < n; i++) { lo[i] = Vector3.one * 1e6f; hi[i] = -lo[i]; } int seen = 0; float jump = 0; var last = new Vector3[n]; var sheet = new Texture2D(Side * 6, Side * 2, TextureFormat.RGB24, false);
                for (int f = 0; f < 190; f++)
                {
                    a.transform.position += way * (speed / 60); bool behind = f >= 130; Vector3 look = a.transform.position + Vector3.up * (a.Height * 0.78f); _g.Rig.Fix(look + front * Quaternion.Euler(-14, behind ? 160 : 20, 0) * Vector3.forward * 46, look); yield return null; if (f < 60) continue; a.Strands.Points.GetData(now); a.Strands.Aims.GetData(aim); seen++;
                    for (int i = 0; i < n; i++) { int k = (from + i) * P + P - 1; Vector3 d = (now[k] - aim[k]) / unit; if (seen > 1) jump += (d - last[i]).magnitude / n; last[i] = d; lo[i] = Vector3.Min(lo[i], d); hi[i] = Vector3.Max(hi[i], d); sum[i] += d; }
                    int shot = f - (behind ? 138 : 74); if (shot >= 0 && shot < 48 && shot % 8 == 0) { RenderTexture old = RenderTexture.active; RenderTexture.active = _rt; sheet.ReadPixels(new Rect((_rt.width - Side) / 2, (_rt.height - Side) / 2, Side, Side), shot / 8 * Side, behind ? 0 : Side); RenderTexture.active = old; if (pass > 0) { Color32[] c = Points(); int some = 0; foreach (Color32 x in c) if (Pink(x)) some++; if (pass == 2) open[f] = some; else { float share = 100f * some / Mathf.Max(1, open[f]); most = Mathf.Max(most, share); if (share > _worst) { _worst = share; _where = $"{what} {f}"; } float slit = 100f * Slits(c) / Mathf.Max(1, open[f]); gape = Mathf.Max(gape, slit); if (slit > _slit) { _slit = slit; _slitAt = $"{what} {f}"; } } } }
                }
                if (pass == 0 || pass == 1 && Arg("-hides") != null) System.IO.File.WriteAllBytes(System.IO.Path.Combine(_dir, $"{id}_fur_{what}{(pass == 1 ? "_hide" : "")}.jpg"), sheet.EncodeToJPG(92)); Destroy(sheet); if (pass > 0) continue; if (speed > 0) Note($"{id} fur {what}: {most:0.00}% of the hide shows at most, {gape:0.00}% in slits"); var swing = new List<float>(); float lean = 0; for (int i = 0; i < n; i++) { swing.Add((hi[i] - lo[i]).magnitude); lean += (sum[i] / seen).magnitude / n; } swing.Sort(); float usual = swing[n / 2]; Note($"{id} fur {what}: the tips swing {swing[n / 10]:0.00} {usual:0.00} {swing[n * 9 / 10]:0.00}, lean {lean:0.00}, {jump / Mathf.Max(1, seen - 1):0.000} from picture to picture"); if (speed > 100) Expect(usual > 0.4f && swing[n * 9 / 10] < 4, $"{id} the fur stirs while it {what}: {usual:0.00}"); }
            }
            Time.captureDeltaTime = 0; a.Stop(); a.Place(at, a.Yaw);
        }
    }
}
