// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The light of the party (Pal4Hero.hlsl). As in a film somebody stands in a light of his own: the main one comes from where the sun of the place is, drawn towards the camera so that a face is never a black shape, a weak one fills the other side, and one from behind draws the outline. Each of them throws a fine shadow on himself: hair on the forehead, the chin on the neck, sleeves on the body. These shadows are seen by nobody else; those on the ground stay as they are (Sun.cs).

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Pal4.Game
{
    public static class HeroLamp
    {
        /* the nearest one has the left half of the picture, the others a quarter of the right half each */ public const int Places = 5, High = 2048, Wide = High * 2; const float Far = 520, Deep = 320; public static int Pictures { get; private set; }
        static readonly int KeyId = Shader.PropertyToID("_HeroKey"), FillId = Shader.PropertyToID("_HeroFill"), RimId = Shader.PropertyToID("_HeroRim"), OnId = Shader.PropertyToID("_HeroShadow"), VpId = Shader.PropertyToID("_HeroVP"), CastId = Shader.PropertyToID("_HeroCast"), TexId = Shader.PropertyToID("_HeroShadowTex"), BaldId = Shader.PropertyToID("_HeroBald");
        sealed class Stand { public Actor A; public Matrix4x4 Cast; public Rect Place; } static readonly List<Stand> Stands = new List<Stand>(); static readonly List<(float far, Actor a)> Near = new List<(float, Actor)>(); static readonly Matrix4x4[] Seen = new Matrix4x4[Places]; static float _side = 1, _sideRun; static Vector3 _key, _eye; static Pass _pass; static Camera _for; public static Vector3 Key => _key; public static int Lit => Stands.Count;
        static Vector4 W(Vector3 v, float w) => new Vector4(v.x, v.y, v.z, w);
        static Vector4 _k, _f, _r; static readonly Vector3 Plain = new Vector3(0.45f, 0.8f, -0.35f).normalized;
        /// The three lights as a camera sees them. side: 1 when the main one comes from its right.
        static Vector3 Light(Transform t, float side, Vector3 from, bool shines, out Vector3 fill, out Vector3 rim)
        {
            Vector3 ahead = t.forward, right = t.right; ahead.y = 0; ahead = ahead.sqrMagnitude < 1e-4f ? t.up : ahead.normalized; fill = (-right * side * 0.75f + Vector3.up * 0.15f - ahead * 0.8f).normalized; rim = (-right * side * 0.62f + Vector3.up * 0.42f + ahead * 0.9f).normalized;
            Vector3 own = (right * (0.78f * side) + Vector3.up * 0.72f - ahead * 0.62f).normalized, key = Vector3.Lerp(from, own, shines ? 0.55f : 0.72f).normalized; if (key.y < 0.32f) { key.y = 0.32f; key.Normalize(); } return key;
        }
        /// Every frame, after everybody and the camera have moved.
        public static void Aim(Camera eye, bool on)
        {
            Stands.Clear(); _for = eye; Near.Clear(); Transform t = eye.transform; foreach (Actor a in Actor.All) { if (a == null || !a.Hero) continue; float far = on && a.Seen && (eye.cullingMask & 1 << a.gameObject.layer) != 0 ? Vector3.Distance(t.position, a.transform.position + Vector3.up * a.Height * 0.6f) : float.MaxValue; if (far < Far) Near.Add((far, a)); else a.Place(0); } if (!on) return;
            /* the side from which the main light comes stays the same while the camera moves on, and is chosen anew after a cut */ SceneSun sun = SceneView.Live != null ? SceneView.Live.Sun : null; bool shines = sun != null && sun.On; Vector3 from = shines ? -(Quaternion.Euler(sun.Look.Pitch, sun.Look.Yaw, 0) * Vector3.forward) : Plain; float d = Vector3.Dot(from, t.right), want = Mathf.Abs(d) < 0.12f ? _side < 0 ? -1 : 1 : Mathf.Sign(d); bool cut = _key == Vector3.zero || Vector3.Distance(_eye, t.position) > 60; _eye = t.position; _side = cut ? want : Mathf.SmoothDamp(_side, want, ref _sideRun, 0.5f, 9, Time.unscaledDeltaTime);
            Vector3 key = Light(t, _side, from, shines, out Vector3 fill, out Vector3 rim); _key = cut ? key : Vector3.Slerp(_key, key, 1 - Mathf.Exp(-6 * Time.unscaledDeltaTime)); _k = W(_key, shines ? 1 - 0.5f * WeatherView.Dull : 1); _f = W(fill, 1); _r = W(rim, shines ? 1 : 0.75f); if (Near.Count == 0) return; bool shadows = !Visuals.Thrifty;
            Near.Sort((x, y) => x.far.CompareTo(y.far)); for (int i = 0; i < Near.Count; i++)
            {
                Actor a = Near[i].a; if (i >= Places || !shadows) { a.Place(0); continue; } a.Place(i + 1); Rect r = i == 0 ? new Rect(0, 0, High, High) : new Rect(High + (i - 1) % 2 * High / 2, (i - 1) / 2 * High / 2, High / 2, High / 2); float half = a.Height * 0.66f * a.transform.lossyScale.y; Vector3 mid = a.Middle; Quaternion look = Quaternion.LookRotation(-_key, Mathf.Abs(_key.y) > 0.98f ? Vector3.forward : Vector3.up);
                /* in whole points, so that the edges do not crawl while somebody walks */ float point = 2 * half / r.width; Vector3 q = Quaternion.Inverse(look) * mid; q.x = Mathf.Round(q.x / point) * point; q.y = Mathf.Round(q.y / point) * point; mid = look * q; Matrix4x4 view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.TRS(mid + _key * (Deep / 2), look, Vector3.one).inverse, lens = Matrix4x4.Ortho(-half, half, -half, half, 0, Deep); Stands.Add(new Stand { A = a, Place = r, Cast = GL.GetGPUProjectionMatrix(lens, true) * view }); Matrix4x4 p = lens; if (SystemInfo.usesReversedZBuffer) for (int k = 0; k < 4; k++) p[2, k] = -p[2, k]; var bias = Matrix4x4.identity; bias.m00 = bias.m11 = bias.m22 = bias.m03 = bias.m13 = bias.m23 = 0.5f; var part = Matrix4x4.identity; part.m00 = r.width / Wide; part.m11 = r.height / High; part.m03 = r.x / Wide; part.m13 = r.y / High; Seen[i] = part * bias * p * view;
            }
            Shader.SetGlobalMatrixArray(VpId, Seen);
        }
        /// Before a camera draws: only the one of the game has these shadows.
        public static void Begin(Camera c, bool mirror) { Shader.SetGlobalVector(OnId, Vector4.zero); if (!Visuals.HeroLight) return; Vector4 k = _k, f = _f, r = _r; if (c != _for && !mirror) { /* somebody in a menu */ k = W(Light(c.transform, 1, Plain, false, out Vector3 fill, out Vector3 rim), 1); f = W(fill, 1); r = W(rim, 0.75f); } Shader.SetGlobalVector(KeyId, k); Shader.SetGlobalVector(FillId, f); Shader.SetGlobalVector(RimId, r); if (c != _for || Stands.Count == 0) return; if (_pass == null) _pass = new Pass(); c.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(_pass); }
        public static void Close() { _pass?.Release(); _pass = null; Stands.Clear(); _for = null; _key = Vector3.zero; }

        sealed class Pass : ScriptableRenderPass
        {
            RTHandle _map; sealed class Data { } static readonly List<Material> Mats = new List<Material>(); static readonly List<Renderer> All = new List<Renderer>(); static readonly Dictionary<Shader, int> Ways = new Dictionary<Shader, int>();
            public Pass() { renderPassEvent = RenderPassEvent.BeforeRenderingPrePasses; } public void Release() { _map?.Release(); _map = null; }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                ShadowUtils.ShadowRTReAllocateIfNeeded(ref _map, Wide, High, 16, name: "_HeroShadowTex"); TextureHandle map = graph.ImportTexture(_map); using (var b = graph.AddRasterRenderPass<Data>("Hero shadows", out Data _)) { b.SetRenderAttachmentDepth(map, AccessFlags.Write); b.AllowPassCulling(false); b.AllowGlobalStateModification(true); b.SetGlobalTextureAfterPass(map, TexId); b.SetRenderFunc(static (Data d, RasterGraphContext c) => Draw(c.cmd)); } Pictures++;
            }
            static int Way(Shader s) { if (Ways.TryGetValue(s, out int k)) return k; k = -1; for (int i = 0; i < s.passCount; i++) if (s.FindPassTagValue(i, Tag).name == "Pal4HeroShadow") k = i; return Ways[s] = k; } static readonly ShaderTagId Tag = new ShaderTagId("LightMode");
            static void Draw(RasterCommandBuffer cmd)
            {
                cmd.ClearRenderTarget(true, false, UnityEngine.Color.clear); cmd.SetGlobalDepthBias(1, 1.6f); foreach (Stand s in Stands)
                {
                    if (s.A == null) continue; cmd.SetViewport(s.Place); cmd.SetGlobalMatrix(CastId, s.Cast); cmd.SetGlobalFloat(BaldId, s.A.Bald ? 1 : 0); All.Clear(); s.A.Parts(All); foreach (Renderer r in All)
                    {
                        if (r == null || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue; r.GetSharedMaterials(Mats); for (int i = 0; i < Mats.Count; i++) { Material m = Mats[i]; if (m == null) continue; int way = Way(m.shader); if (way >= 0) cmd.DrawRenderer(r, m, i, way); }
                    }
                }
                cmd.SetGlobalDepthBias(0, 0); cmd.SetGlobalVector(OnId, new Vector4(1f / Wide, 1f / High, Deep, 1));
            }
        }
    }
}
