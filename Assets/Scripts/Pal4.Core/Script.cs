// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Ported to C# from OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

// Instruction semantics follow AngelScript 2.2.0 source/as_context.cpp. This is an altered
// reimplementation, not the original engine. Original notice:
//   AngelCode Scripting Library, Copyright (c) 2003-2005 Andreas Jonsson.
//   This software is provided 'as-is', without any express or implied warranty. Permission is
//   granted to anyone to use this software for any purpose, including commercial applications, and
//   to alter it and redistribute it freely, subject to: 1. the origin must not be misrepresented;
//   2. altered source versions must be plainly marked as such; 3. this notice may not be removed.
//   http://www.angelcode.com/angelscript/
using System;
using System.Collections.Generic;
using System.IO;

namespace Pal4.Core
{
    public struct CsbInstruction { public int Offset; public byte Op, Size; public ulong Operand; public int Target; }
    public sealed class CsbFunction { public string Name, ObjectType; public uint ResultToken; public int ParameterCount, Id; public CsbInstruction[] Code; public int[] ObjectVariables; public int StackSlots; public string[] ObjectVariableTypes; }
    public sealed class CsbModule
    {
        static readonly byte[] Sizes = {
            6,6,8,4,6,4,4,6,6,4,4,4,8,6,8,8, 8,4,4,4,4,4,4,4,4,4,4,4,4,4,4,4, 4,4,4,4,4,4,4,4,4,4,4,4,4,4,4,4, 4,4,4,4,4,4,4,4,4,4,4,4,4,4,4,4,
            6,8,12,4,4,4,4,4,4,4,4,4,4,4,4,4, 4,4,4,4,4,4,4,4,4,4,6,8,8,8,8,8, 8,8,8,8,8,8,8,8,8,8,8,8,4,12,8,6, 6,6,8,4,4,4,6,6,4,4,8 };
        public List<string> UsedTypes = new List<string>(); public int GlobalSlots, StructCount, ImportCount; public CsbFunction Initialize, Finalize;
        public List<CsbFunction> Functions = new List<CsbFunction>(); public List<string> Strings = new List<string>(); readonly Dictionary<string, CsbFunction> _byName = new Dictionary<string, CsbFunction>(), _anyCase = new Dictionary<string, CsbFunction>(StringComparer.OrdinalIgnoreCase);
        public CsbFunction Find(string name) => _byName.TryGetValue(name, out CsbFunction f) || _anyCase.TryGetValue(name, out f) ? f : null;
        public static bool IsJump(byte op) => op >= 14 && op <= 16 || op >= 91 && op <= 94;

        public CsbModule(byte[] data)
        {
            var r = new ByteReader(data); if (r.U32() != data.Length - 4) throw new InvalidDataException("CSB length");
            for (StructCount = r.Count(65536); Structs < StructCount; Structs++) { r.Text(); r.U32(); for (int n = r.Count(65536); n > 0; n--) Property(r); }
            for (int n = r.Count(65536); n > 0; n--) UsedTypes.Add(r.Text()); for (int n = r.Count(65536); n > 0; n--) Property(r);
            GlobalSlots = r.Count(65536); Initialize = Function(r); Finalize = Function(r);
            for (int n = r.Count(65536); n > 0; n--) { CsbFunction f = Function(r); Functions.Add(f); if (!_byName.ContainsKey(f.Name)) _byName[f.Name] = f; if (!_anyCase.ContainsKey(f.Name)) _anyCase[f.Name] = f; }
            for (int n = r.Count(65536); n > 0; n--) Strings.Add(r.Text()); ImportCount = r.Count(65536); for (int n = ImportCount; n > 0; n--) { Function(r); r.U32(); }
            if (r.Remaining != 0) throw new InvalidDataException("CSB trailing data");
        }
        int Structs;
        static uint Type(ByteReader r, int depth = 0) { if (depth > 64) throw new InvalidDataException("CSB type"); bool array = r.U8() != 0; uint token = 0; if (!array) { token = r.U32(); r.Text(); } r.U32(); if (array) Type(r, depth + 1); return token; }
        static void Property(ByteReader r) { r.Text(); Type(r); r.U32(); }
        static CsbFunction Function(ByteReader r)
        {
            var f = new CsbFunction { Name = r.Text(), ResultToken = Type(r), ParameterCount = r.Count(256) }; for (int i = 0; i < f.ParameterCount; i++) Type(r); f.Id = r.I32();
            int bytes = r.Count(16 << 20), pos = 0; var code = new List<CsbInstruction>(); var at = new Dictionary<int, int>();
            while (pos < bytes)
            {
                byte op = r.U8(); if (op >= Sizes.Length) throw new InvalidDataException("CSB opcode " + op); int size = Sizes[op]; ulong v = 0; for (int i = 0; i < size - 4; i++) v |= (ulong)r.U8() << (i * 8);
                at[pos] = code.Count; code.Add(new CsbInstruction { Offset = pos, Op = op, Size = (byte)size, Operand = v, Target = -1 }); pos += size;
            }
            if (pos != bytes) throw new InvalidDataException("CSB bytecode size"); f.Code = code.ToArray();
            for (int i = 0; i < f.Code.Length; i++) if (IsJump(f.Code[i].Op) && !at.TryGetValue(f.Code[i].Offset + f.Code[i].Size + (int)(uint)f.Code[i].Operand, out f.Code[i].Target)) throw new InvalidDataException("CSB jump target");
            int ov = r.Count(65536); f.ObjectVariables = new int[ov]; f.ObjectVariableTypes = new string[ov]; for (int i = 0; i < ov; i++) { f.ObjectVariableTypes[i] = r.Text(); f.ObjectVariables[i] = r.I32(); }
            f.StackSlots = r.Count(65536); f.ObjectType = r.Text(); for (int n = r.Count(65536); n > 0; n--) r.U32(); return f;
        }
        internal int IndexOfOffset(CsbFunction f, int offset) { int lo = 0, hi = f.Code.Length - 1; while (lo <= hi) { int m = (lo + hi) / 2, o = f.Code[m].Offset; if (o == offset) return m; if (o < offset) lo = m + 1; else hi = m - 1; } throw new InvalidDataException("CSB indexed jump"); }
    }

    public struct ScriptArgs { public int Id; public object[] Values; public int I(int i) => (int)Values[i]; public bool B(int i) => (bool)Values[i]; public float F(int i) => (float)Values[i]; public double D(int i) => (double)Values[i]; public string S(int i) => (string)Values[i]; }
    /// Returns the callback result (null for void). Set Wait to block the script until it reports true.
    public interface IScriptHost { object Invoke(ScriptArgs call, out Func<bool> wait); }
    public sealed class ScriptException : Exception { public ScriptException(string m) : base(m) { } }
    public sealed class ModuleState { public readonly CsbModule Module; public readonly uint[] Globals; public bool Ready; public ModuleState(CsbModule m) { Module = m; Globals = new uint[m.GlobalSlots]; } }

    /// One running script entry. 32-bit slots, checked references instead of raw pointers.
    public sealed class ScriptContext
    {
        sealed class Str { public string V = ""; }
        enum Kind : byte { Num, Stack, Shared, Module, Text }
        struct Cell { public Kind K; public uint N; public Str S; public static implicit operator Cell(uint v) => new Cell { N = v }; }
        struct Frame { public CsbFunction F; public int Pc, Fp, Sp; }
        const int StackSize = 16384;
        readonly ModuleState _m; readonly int[] _shared; readonly IScriptHost _host; readonly Cell[] _st = new Cell[StackSize]; int _sp = StackSize, _fp = StackSize, _pc; CsbFunction _f; readonly Stack<Frame> _frames = new Stack<Frame>();
        Cell _temp; Str _obj; uint _ret; Func<bool> _wait; bool _atOnce; readonly List<Func<bool>> _held = new List<Func<bool>>(); public bool Finished { get; private set; } public readonly string Entry; public string Module; public bool Waiting => _wait != null;
        public string Where => $"{_f?.Name}@{Math.Max(0, _pc - 1)}";

        public ScriptContext(ModuleState m, string entry, int[] shared, IScriptHost host)
        {
            _m = m; _shared = shared; _host = host; Entry = entry;
            if (!m.Ready) { m.Ready = true; if (m.Module.StructCount > 0 || m.Module.ImportCount > 0) throw new ScriptException("module structures/imports unsupported"); if (m.Module.Initialize.Code.Length > 0) { _f = m.Module.Initialize; while (!Finished) if (!Run(1000000)) throw new ScriptException("module initializer blocked"); Finished = false; _sp = _fp = StackSize; _pc = 0; } }
            _f = m.Module.Find(entry) ?? throw new ScriptException("no script entry " + entry); if (_f.ParameterCount != 0) throw new ScriptException("entry takes parameters");
        }
        /// Runs until a service blocks, the entry returns, or the budget is spent. True while it can continue at once.
        public bool Run(int budget = 200000)
        {
            if (Finished) return false; if (_wait != null) { if (!_wait()) return false; _wait = null; }
            try { while (!Finished && _wait == null) { if (budget-- <= 0) return true; if (_pc >= _f.Code.Length) throw new ScriptException("fell outside function"); Step(_f.Code[_pc++]); } }
            catch (Exception e) when (!(e is ScriptException)) { throw new ScriptException($"{Where} op {_f.Code[Math.Max(0, _pc - 1)].Op}: {e.Message}"); }
            return Finished;
        }
        /// Looks ahead without running anything: which service has to do with somebody of the place, or with one of the party, next; empty when none has. Leaves tells that it takes them away or puts them elsewhere.
        public string Next(string npc, int player, out bool leaves)
        {
            leaves = false; if (_f == null) return ""; CsbInstruction[] c = _f.Code; bool Zero(int i) => i >= 0 && (c[i].Op == 63 || c[i].Op == 2 && (uint)c[i].Operand == 0); int named = -1;
            for (int i = _pc; i < c.Length; i++)
            {
                if (c[i].Op == 90 && npc != null && npc.Equals(_m.Module.Strings[(int)((uint)c[i].Operand & 65535)], StringComparison.OrdinalIgnoreCase)) named = i; if (c[i].Op != 97 || !GameFunctions.All.TryGetValue(-(int)(uint)c[i].Operand, out GameFunction g)) continue; string n = g.Name; int was = named; named = -1;
                if (npc != null ? was < 0 : !n.StartsWith("giPlayer", StringComparison.Ordinal) || n.Contains("Current") || n.Contains("Team") || i == 0 || !(player == 0 && Zero(i - 1) || c[i - 1].Op == 2 && (int)(uint)c[i - 1].Operand == player)) continue;
                leaves = n == "giSetNpcVisible" ? Zero(was - 1) : n == "giPlayerSetVisible" ? Zero(i - 2) : n.StartsWith("giNpcSetPos", StringComparison.Ordinal) || n.StartsWith("giPlayerSetPos", StringComparison.Ordinal); return n;
            }
            return "";
        }
        void Push(Cell c) { if (_sp == 0) throw new ScriptException("stack overflow"); _st[--_sp] = c; }
        Cell Pop() { if (_sp >= StackSize) throw new ScriptException("stack underflow"); Cell c = _st[_sp]; _st[_sp++] = default; return c; }
        static uint Num(Cell c) => c.K == Kind.Num ? c.N : throw new ScriptException("number expected, got " + c.K);
        uint PopN() => Num(Pop()); int PopI() => (int)Num(Pop()); float PopF() => ToF(Num(Pop())); double PopD() { ulong lo = PopN(), hi = PopN(); return BitConverter.Int64BitsToDouble((long)(lo | hi << 32)); }
        void PushD(double d) { long v = BitConverter.DoubleToInt64Bits(d); Push((uint)(v >> 32)); Push((uint)v); }
        static float ToF(uint v) => BitConverter.ToSingle(BitConverter.GetBytes(v), 0); static uint Bits(float v) => BitConverter.ToUInt32(BitConverter.GetBytes(v), 0);
        uint TopN { get => Num(_st[_sp]); set => _st[_sp] = value; }
        Cell Read(Cell r) { switch (r.K) { case Kind.Stack: return _st[r.N]; case Kind.Shared: return (uint)_shared[r.N]; case Kind.Module: return _m.Globals[r.N]; default: throw new ScriptException("reference expected"); } }
        void Write(Cell r, Cell v) { switch (r.K) { case Kind.Stack: _st[r.N] = v; break; case Kind.Shared: _shared[r.N] = (int)Num(v); break; case Kind.Module: _m.Globals[r.N] = Num(v); break; default: throw new ScriptException("reference expected"); } }
        Str Text(Cell c) { if (c.K != Kind.Text && c.K != Kind.Num) c = Read(c); return c.K == Kind.Text ? c.S : throw new ScriptException("string expected"); }
        static Cell Global(int s) => s < 0 ? new Cell { K = Kind.Shared, N = (uint)(-(long)s - 1) } : new Cell { K = Kind.Module, N = (uint)s & 65535 };
        static uint Sign(double d) => d == 0 ? 0u : d < 0 ? uint.MaxValue : 1u;

        void Call(int id)
        {
            switch (id)
            {
                case 48: _ret = Bits((float)Math.Sqrt(PopF())); return;
                case 19: PopN(); _obj = new Str { V = Text(Pop()).V }; return;
                case 17: case 18: { Str d = Text(Pop()), v = Text(Pop()); d.V = id == 17 ? v.V : d.V + v.V; _obj = d; return; }
                case 34: case 35: { Str d = Text(Pop()); string v = PopI().ToString(); d.V = id == 34 ? v : d.V + v; _obj = d; return; }
                case 26: { string a = Text(Pop()).V, b = Text(Pop()).V; _obj = new Str { V = a + b }; return; }
                case 36: { string t = Text(Pop()).V; _obj = new Str { V = t + PopI() }; return; }
                case 37: { int v = PopI(); _obj = new Str { V = v + Text(Pop()).V }; return; }
            }
            if (!GameFunctions.All.TryGetValue(id, out GameFunction g)) throw new ScriptException("unknown service " + id);
            var a2 = new object[g.Args.Length]; for (int i = 0; i < a2.Length; i++) switch (g.Args[i]) { case ArgType.Int: a2[i] = PopI(); break; case ArgType.Bool: a2[i] = (PopN() & 255) != 0; break; case ArgType.Float: a2[i] = PopF(); break; case ArgType.Double: a2[i] = PopD(); break; default: a2[i] = Text(Pop()).V; break; }
            Service = g.Name; object r = _host.Invoke(new ScriptArgs { Id = id, Values = a2 }, out Func<bool> wait);
            /* between giIMMBegin and giIMMEnd everything begins in the same picture, as in the original, and is waited for together afterwards: a thing and its light fly side by side, not one after the other */
            if (id == 55) _atOnce = true; else if (id == 56) _atOnce = false; if (wait != null) _held.Add(wait); if (!_atOnce && _held.Count > 0) _wait = () => { _held.RemoveAll(x => x()); return _held.Count == 0; };
            switch (g.Result) { case 'i': _ret = (uint)Convert.ToInt32(r ?? 0); break; case 'b': _ret = r is bool x && x ? 1u : 0u; break; case 'f': _ret = Bits(Convert.ToSingle(r ?? 0f)); break; case 's': _obj = new Str { V = r as string ?? "" }; break; }
        }
        /// What was asked of the game last.
        public string Service = "";
        /// For the tests: the conditions before this instruction are passed over, whatever they say.
        public int From;
        void Step(CsbInstruction i)
        {
            if (_pc <= From && _frames.Count == 0 && (i.Op == 14 || i.Op == 15 || i.Op == 16 || i.Op >= 91 && i.Op <= 94)) { if (i.Op != 14) Pop(); return; }
            uint u = (uint)i.Operand; int s = (int)u; short l = (short)u;
            switch (i.Op)
            {
                case 0: for (uint n = u & 65535; n > 0; n--) Pop(); break; case 1: for (uint n = u & 65535; n > 0; n--) Push(0u); break; case 2: Push(u); break; case 3: _st[_sp] = Read(_st[_sp]); break;
                case 4: Push(_st[_fp - l]); break; case 5: { Cell r = Pop(); Write(r, _st[_sp]); break; } case 6: { Cell r = Pop(); Write(r, Pop()); break; }
                case 7: Push(new Cell { K = Kind.Stack, N = (uint)(_fp - l) }); break; case 8: _st[_fp - l] = Pop(); break; case 9: { Cell t = _st[_sp]; _st[_sp] = _st[_sp + 1]; _st[_sp + 1] = t; break; } case 10: _temp = _st[_sp]; break; case 11: Push(_temp); break;
                case 12: { if (s < 0 || (u & 0x40000000) != 0) throw new ScriptException("bad call"); CsbFunction t = _m.Module.Functions[(int)(u & 65535)]; if (_frames.Count >= 256) throw new ScriptException("call depth"); _frames.Push(new Frame { F = _f, Pc = _pc, Fp = _fp, Sp = _sp }); _f = t; _pc = 0; _fp = _sp; foreach (int v in t.ObjectVariables) _st[_fp - v] = 0u; break; }
                case 13: { if (_frames.Count == 0) { Finished = true; break; } Frame p = _frames.Pop(); while (_sp < _fp) Pop(); _f = p.F; _pc = p.Pc; _fp = p.Fp; _sp = p.Sp; for (uint n = u & 65535; n > 0; n--) Pop(); break; }
                case 14: _pc = i.Target; break; case 85: _pc = _m.Module.IndexOfOffset(_f, i.Offset + i.Size + PopI() * 8); break;
                case 15: if (PopI() == 0) _pc = i.Target; break; case 16: if (PopI() != 0) _pc = i.Target; break; case 91: if (PopI() < 0) _pc = i.Target; break; case 92: if (PopI() >= 0) _pc = i.Target; break; case 93: if (PopI() > 0) _pc = i.Target; break; case 94: if (PopI() <= 0) _pc = i.Target; break;
                case 17: TopN = (int)TopN == 0 ? 1u : 0; break; case 18: TopN = (int)TopN != 0 ? 1u : 0; break; case 19: TopN = (int)TopN < 0 ? 1u : 0; break; case 20: TopN = (int)TopN >= 0 ? 1u : 0; break; case 21: TopN = (int)TopN > 0 ? 1u : 0; break; case 22: TopN = (int)TopN <= 0 ? 1u : 0; break;
                case 23: { uint r = PopN(); TopN = unchecked(TopN + r); break; } case 24: { uint r = PopN(); TopN = unchecked(TopN - r); break; } case 25: { uint r = PopN(); TopN = unchecked(TopN * r); break; } case 26: { int r = PopI(); TopN = (uint)((int)TopN / r); break; } case 27: { int r = PopI(); TopN = (uint)((int)TopN % r); break; }
                case 28: TopN = unchecked(0u - TopN); break; case 29: { uint r = PopN(); int d = unchecked((int)(TopN - r)); TopN = d < 0 ? uint.MaxValue : d != 0 ? 1u : 0; break; } case 30: { Cell r = _st[_sp]; Write(r, unchecked(Num(Read(r)) + 1)); break; } case 31: { Cell r = _st[_sp]; Write(r, unchecked(Num(Read(r)) - 1)); break; } case 32: TopN = Bits((float)(int)TopN); break;
                case 33: { float r = PopF(); TopN = Bits(ToF(TopN) + r); break; } case 34: { float r = PopF(); TopN = Bits(ToF(TopN) - r); break; } case 35: { float r = PopF(); TopN = Bits(ToF(TopN) * r); break; } case 36: { float r = PopF(); if (r == 0) throw new ScriptException("float divide by zero"); TopN = Bits(ToF(TopN) / r); break; }
                case 38: TopN = Bits(-ToF(TopN)); break; case 39: { float r = PopF(); TopN = Sign(ToF(TopN) - r); break; } case 42: TopN = (uint)(int)ToF(TopN); break; case 53: TopN = (uint)(sbyte)TopN; break; case 54: TopN = (uint)(short)TopN; break; case 55: TopN &= 255; break; case 56: TopN &= 65535; break;
                case 57: case 58: { Cell d = Pop(); uint mask = i.Op == 57 ? 255u : 65535u; Write(d, Num(Read(d)) & ~mask | TopN & mask); break; } case 63: Push(0u); break; case 65: Push(Global(s)); break; case 66: Push((uint)(i.Operand >> 32)); Push(u); break;
                case 72: { double r = PopD(); PushD(PopD() + r); break; } case 73: { double r = PopD(); PushD(PopD() - r); break; } case 74: { double r = PopD(); PushD(PopD() * r); break; } case 75: { double r = PopD(); if (r == 0) throw new ScriptException("double divide by zero"); PushD(PopD() / r); break; } case 78: { double r = PopD(); Push(Sign(PopD() - r)); break; }
                case 81: Push(Bits((float)PopD())); break; case 82: PushD(PopI()); break; case 84: PushD(PopF()); break; case 86: _ret = PopN(); break; case 88: Push(_ret); break;
                case 90: { string t = _m.Module.Strings[(int)(u & 65535)]; Push(new Cell { K = Kind.Text, S = new Str { V = t } }); Push((uint)t.Length); break; }
                case 95: { int v = (int)TopN; TopN = v < s ? uint.MaxValue : v > s ? 1u : 0; break; } case 96: { uint v = TopN; TopN = v < u ? uint.MaxValue : v > u ? 1u : 0; break; } case 97: Call(-s); break; case 99: Push(Read(Global(s))); break; case 100: Write(Global(s), Pop()); break;
                case 101: TopN = unchecked(TopN + u); break; case 102: TopN = unchecked(TopN - u); break; case 103: TopN = Sign(ToF(TopN) - ToF(u)); break; case 104: TopN = Bits(ToF(TopN) + ToF(u)); break; case 105: TopN = Bits(ToF(TopN) - ToF(u)); break; case 108: break;
                case 109: if (_m.Module.UsedTypes[s] != "string" || (int)(uint)(i.Operand >> 32) != -14) throw new ScriptException("allocator"); Write(_st[_sp], new Cell { K = Kind.Text, S = new Str() }); Pop(); break; case 110: Write(Pop(), 0u); break; case 111: _obj = Text(_st[_fp - l]); _st[_fp - l] = 0u; break; case 112: _st[_fp - l] = new Cell { K = Kind.Text, S = _obj }; _obj = null; break;
                case 115: { Cell c = _st[_sp]; if (c.K == Kind.Num && c.N == 0 || c.K == Kind.Text && c.S == null) throw new ScriptException("null reference"); break; } case 116: case 117: { Cell c = _st[_sp]; uint v = Num(c.K == Kind.Num ? c : Read(c)); TopN = i.Op == 116 ? v & 255 : v & 65535; break; }
                case 118: { int at = _sp + (int)(u & 65535); _st[at] = _st[_fp - (int)Num(_st[at])]; break; }
                default: throw new ScriptException("opcode not supported: " + i.Op);
            }
        }
    }

    public sealed class GameDatabase
    {
        public sealed class Table { public string Name; public string[] Fields; public List<object[]> Rows = new List<object[]>(); public int Col(string f) => Array.IndexOf(Fields, f); public object Get(object[] row, string f) { int c = Col(f); return c < 0 ? null : row[c]; } }
        public readonly Dictionary<string, Table> Tables = new Dictionary<string, Table>();
        public GameDatabase(byte[] b)
        {
            var r = new ByteReader(b); void Mark(uint v) { if (r.U32() != v) throw new InvalidDataException($"database marker {v} at {r.Pos - 4}"); }
            if (r.Text() != "GAME_DB_FLAG") throw new InvalidDataException("not a PAL4 database"); Mark(20060228);
            for (int n = r.Count(4096); n > 0; n--) { r.Text(); Mark(20060303); r.Text(); for (int k = r.Count(100000); k > 0; k--) { r.U32(); r.Text(); } Mark(20060304); }
            for (int n = r.Count(4096); n > 0; n--)
            {
                var t = new Table { Name = r.Text() }; Mark(20060225); r.Text(); r.Text(); r.U32(); int f = r.Count(4096), rows = r.Count(100000); t.Fields = new string[f]; var kind = new uint[f]; for (int i = 0; i < f; i++) { t.Fields[i] = r.Text(); kind[i] = r.U32(); r.Text(); r.Text(); }
                for (int i = 0; i < rows; i++) { Mark(20060223); var row = new object[f]; for (int k = 0; k < f; k++) row[k] = kind[k] == 2 ? r.Text() : kind[k] == 3 ? (object)r.F32() : r.I32(); Mark(20060224); t.Rows.Add(row); }
                Mark(20060226); Tables[t.Name] = t;
            }
        }
    }
}
