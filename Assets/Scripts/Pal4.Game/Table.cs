// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
using System.Collections.Generic;
using UnityEngine;

namespace Pal4.Game
{
    /// Places as one number. The usual hash of joined numbers puts neighbours into the same few boxes, and that of pairs and triples is slow; this one is neither.
    sealed class Mixed : IEqualityComparer<long>
    {
        public static readonly Mixed One = new Mixed(); public bool Equals(long a, long b) => a == b; public int GetHashCode(long k) => (int)((ulong)k * 0x9E3779B97F4A7C15UL >> 33);
        public static long Of(int x, int z) => (long)x << 32 | (uint)z; public static long Of(int x, int y, int z) => (long)(x & 0x1fffff) << 42 | (long)(y & 0x1fffff) << 21 | (long)(z & 0x1fffff);
    }
    /// Numbers at places, for a great many questions: no lists, no calls. A place without a number has 0.
    sealed class Thickness
    {
        long[] _key = new long[1024]; float[] _value = new float[1024]; bool[] _has = new bool[1024]; public int Count { get; private set; }
        int At(long k) { int m = _key.Length - 1, i = (int)((ulong)k * 0x9E3779B97F4A7C15UL >> 33) & m; while (_has[i] && _key[i] != k) i = i + 1 & m; return i; }
        public float this[long k] { get { int i = At(k); return _has[i] ? _value[i] : 0; } }
        public void Add(long k, float v) { int i = At(k); if (!_has[i]) { if (Count * 2 >= _key.Length) { Grow(); i = At(k); } _has[i] = true; _key[i] = k; Count++; } _value[i] += v; }
        void Grow() { long[] k = _key; float[] v = _value; bool[] h = _has; int n = k.Length * 2; _key = new long[n]; _value = new float[n]; _has = new bool[n]; for (int i = 0; i < k.Length; i++) if (h[i]) { int j = At(k[i]); _has[j] = true; _key[j] = k[i]; _value[j] = v[i]; } }
        public IEnumerable<KeyValuePair<long, float>> All() { for (int i = 0; i < _key.Length; i++) if (_has[i]) yield return new KeyValuePair<long, float>(_key[i], _value[i]); }
    }
}
