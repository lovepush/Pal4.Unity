// Validates pathway.pwy parsing, PathwayGrid geometry, NpcPatrol unit rules,
// and full 29-scene / 121-NPC autonomous patrol simulation against original PAL4 data.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pal4.Core;

static class PatrolTests
{
    static void Check(bool cond, string msg) { if (!cond) throw new Exception("FAIL: " + msg); }

    sealed class FloorMesh
    {
        readonly List<Vec3> _t = new List<Vec3>();
        readonly Dictionary<long, List<int>> _grid = new Dictionary<long, List<int>>();
        const float Cell = 64f;
        static long Key(int x, int z) => (long)x << 32 | (uint)z;
        static int F(float v) => (int)Math.Floor(v / Cell);

        public FloorMesh(RwClump c)
        {
            if (c == null) return;
            Mat[] w = c.WorldFrames();
            if (c.Atomics.Count > 0) foreach (RwAtomic a in c.Atomics) Add(c.Geometries[a.Geometry], w[a.Frame]);
            else foreach (RwMesh g in c.Geometries) Add(g, Mat.Identity);
        }

        void Add(RwMesh g, Mat m)
        {
            foreach (var p in g.Parts)
                for (int i = 0; i + 2 < p.Value.Count; i += 3)
                    AddTri(m.Point(g.Positions[p.Value[i]]), m.Point(g.Positions[p.Value[i + 1]]), m.Point(g.Positions[p.Value[i + 2]]));
        }

        void AddTri(Vec3 a, Vec3 b, Vec3 c)
        {
            int id = _t.Count / 3;
            _t.Add(a); _t.Add(b); _t.Add(c);
            int x0 = F(Math.Min(a.X, Math.Min(b.X, c.X))), x1 = F(Math.Max(a.X, Math.Max(b.X, c.X)));
            int z0 = F(Math.Min(a.Z, Math.Min(b.Z, c.Z))), z1 = F(Math.Max(a.Z, Math.Max(b.Z, c.Z)));
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    long k = Key(x, z);
                    if (!_grid.TryGetValue(k, out List<int> l)) _grid[k] = l = new List<int>();
                    l.Add(id);
                }
        }

        public bool Floor(Vec3 p, float above, float below, out float y)
        {
            y = float.MinValue;
            if (!_grid.TryGetValue(Key(F(p.X), F(p.Z)), out List<int> l)) return false;
            foreach (int id in l)
            {
                Vec3 a = _t[id * 3], b = _t[id * 3 + 1], c = _t[id * 3 + 2];
                float d = (b.Z - c.Z) * (a.X - c.X) + (c.X - b.X) * (a.Z - c.Z);
                if (Math.Abs(d) < 1e-6f) continue;
                float u = ((b.Z - c.Z) * (p.X - c.X) + (c.X - b.X) * (p.Z - c.Z)) / d;
                float v = ((c.Z - a.Z) * (p.X - c.X) + (a.X - c.X) * (p.Z - c.Z)) / d;
                const float e = -0.002f;
                if (u < e || v < e || 1 - u - v < e) continue;
                float h = u * a.Y + v * b.Y + (1 - u - v) * c.Y;
                if (h <= p.Y + above && h >= p.Y - below && h > y) y = h;
            }
            return y > float.MinValue;
        }
    }

    sealed class SimActor : INpcPatrolActor
    {
        public string Name { get; set; }
        public float Radius { get; set; } = 20f;
        public bool Visible { get; set; } = true;
        public bool ScriptBusy { get; set; }
        public Vec3 Position, StartPosition;
        public float Yaw;
        public string CurrentAction = "C01";
        public float ActionTime { get; private set; }
        public bool ActionCompleted { get; private set; }
        public Dictionary<string, float> ClipDurations = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        public FloorMesh Floor;
        public int FloorHits, FloorMisses, ActionChanges;
        public float TotalTravel, MaxDistFromStart;

        public void GetTransform(out Vec3 right, out Vec3 up, out Vec3 forward, out Vec3 position)
        {
            double rad = Yaw * (Math.PI / 180.0);
            float sx = (float)Math.Sin(rad), cz = (float)Math.Cos(rad);
            forward = new Vec3(sx, 0, cz);
            up = new Vec3(0, 1, 0);
            right = new Vec3(cz, 0, -sx);
            position = Position;
        }

        public bool AdjustFloor(ref Vec3 position, float above, float below)
        {
            if (Floor == null) return false;
            if (Floor.Floor(position, above, below, out float y)) { position.Y = y; FloorHits++; return true; }
            FloorMisses++;
            return false;
        }

        public void ApplyOrientation(float yawDegrees, Vec3 position)
        {
            Vec3 d = position - Position;
            float step = (float)Math.Sqrt(d.X * d.X + d.Y * d.Y + d.Z * d.Z);
            if (float.IsNaN(step) || float.IsInfinity(step)) throw new Exception($"NaN position on {Name}");
            TotalTravel += step;
            Position = position;
            Yaw = yawDegrees;
            Vec3 fromStart = Position - StartPosition;
            float fs = (float)Math.Sqrt(fromStart.X * fromStart.X + fromStart.Z * fromStart.Z);
            if (fs > MaxDistFromStart) MaxDistFromStart = fs;
        }

        public bool SelectAction(string action, float blendSeconds = 0.2f)
        {
            if (ClipDurations.Count > 0 && !ClipDurations.ContainsKey(action)) return false;
            CurrentAction = action;
            ActionTime = 0;
            ActionCompleted = false;
            ActionChanges++;
            return true;
        }

        public void SeekActionTime(float time)
        {
            float dur = ClipDurations.TryGetValue(CurrentAction, out float d) && d > 0 ? d : 1f;
            ActionTime = time % dur;
            if (ActionTime < 0) ActionTime = 0;
        }

        public void TickAnimation(float dt)
        {
            if (!Visible) return;
            float dur = ClipDurations.TryGetValue(CurrentAction, out float d) && d > 0 ? d : 1f;
            ActionTime += dt;
            if (ActionTime >= dur) { ActionTime %= dur; ActionCompleted = true; }
        }
    }

    static void UnitTests()
    {
        // 1. PathwayGrid geometry: open and looped paths
        var openPath = new ScenePath { Name = "p1", GridMarker = 1, Radius = 10f, Loop = 0, Points = { new Vec3(0, 0, 0), new Vec3(0, 0, 100), new Vec3(100, 0, 100) } };
        var pg = new PathwayGrid(openPath);
        Check(Math.Abs(pg.TotalLength - 200f) < 1e-3f, "open length");
        Check(Math.Abs(pg.FindClosestPosition(new Vec3(0, 0, 50)) - 50f) < 1e-3f, "closest mid");
        Vec3 pt = pg.CoordinatesAt(150f);
        Check(Math.Abs(pt.X - 50f) < 1e-3f && Math.Abs(pt.Z - 100f) < 1e-3f, "coords at 150");
        Vec3 near = pg.ProjectToTube(new Vec3(25, 0, 50), out _, out float outside);
        Check(Math.Abs(near.X) < 1e-3f && Math.Abs(near.Z - 50f) < 1e-3f && Math.Abs(outside - 15f) < 1e-3f, "project to tube");

        var loopPath = new ScenePath { Name = "loop", GridMarker = 1, Radius = 5f, Loop = 1, Points = { new Vec3(0, 0, 0), new Vec3(100, 0, 0), new Vec3(100, 0, 100) } };
        var lpg = new PathwayGrid(loopPath);
        Check(lpg.PointCount == 4 && Math.Abs(lpg.LastPoint.X) < 1e-3f && Math.Abs(lpg.LastPoint.Z) < 1e-3f, "loop closes");

        // 2. All 5 classes (0, 1, 2, 3, 4) + GroupMode 0 chained waitMode 1 + Pause/Resume
        int seed = 1;
        int Rand() { seed = seed * 214013 + 2531011; return (seed >> 16) & 0x7fff; }
        var world = new NpcPatrolWorld(new[] { openPath }, Rand);

        // Class 0 + Class 1 + Class 2 + Class 3 + Class 4 sequential test via GroupMode 0
        var g = new NpcBehaviorGroup { Mode = 0, PathWayId = "p1" };
        g.Choices.Add(new NpcBehaviorChoice { ClassId = 0, Proportion = 100, WaitMode = 3, WaitTime = 0, ExpectTime = 2f, MaxSpeed = 30f, MaxForce = 40f, PathFollow = false });
        g.Choices.Add(new NpcBehaviorChoice { ClassId = 1, Proportion = 100, WaitMode = 1, WaitTime = 0.5f, ExpectTime = 2f, MaxSpeed = 60f, MaxForce = 80f, PathFollow = true });
        g.Choices.Add(new NpcBehaviorChoice { ClassId = 2, Proportion = 100, WaitMode = 1, WaitTime = 0.5f, ExpectTime = 10f });
        g.Choices.Add(new NpcBehaviorChoice { ClassId = 3, Proportion = 100, WaitMode = 1, WaitTime = 0.5f, ExpectTime = 3f, MaxSpeed = 20f, MaxForce = 40f, MaxRange = 15f });
        g.Choices.Add(new NpcBehaviorChoice { ClassId = 4, Proportion = 100, WaitMode = 1, WaitTime = 0.5f, ExpectTime = 2f, MaxSpeed = 25f });

        var actor = new SimActor { Name = "test", Position = new Vec3(0, 0, 10), StartPosition = new Vec3(0, 0, 10), Radius = 15f };
        actor.ClipDurations["C01"] = 1.0f; actor.ClipDurations["C02"] = 0.8f; actor.ClipDurations["C03"] = 0.6f; actor.ClipDurations["C13"] = 1.2f;
        var agent = new NpcPatrolAgent(world, g, actor);
        var seenKinds = new HashSet<int>();
        for (int f = 0; f < 900; f++)
        {
            world.Advance(1f / 60f);
            actor.TickAnimation(1f / 60f);
            agent.Advance(1f / 60f);
            if (agent.ActiveKind >= 0) seenKinds.Add(agent.ActiveKind);
        }
        Check(seenKinds.SetEquals(new[] { 0, 1, 2, 3, 4 }), "all 5 classes ran in GroupMode=0: " + string.Join(",", seenKinds));
        Check(actor.TotalTravel > 100f, "actor moved across all classes: " + actor.TotalTravel);

        // Pause & Resume test
        agent.Pause();
        Check(!agent.Enabled && world.ActiveHelperCount == 0 && actor.CurrentAction == "C01", "pause stops helper and restores C01");
        Vec3 frozenPos = actor.Position;
        for (int f = 0; f < 60; f++) { world.Advance(1f / 60f); agent.Advance(1f / 60f); }
        Check(actor.Position.X == frozenPos.X && actor.Position.Z == frozenPos.Z, "paused NPC stays still");
        agent.Resume();
        Check(agent.Enabled, "resume re-enables scheduler");
        int startedBefore = agent.Started;
        for (int f = 0; f < 120; f++) { world.Advance(1f / 60f); actor.TickAnimation(1f / 60f); agent.Advance(1f / 60f); }
        Check(agent.Started > startedBefore, "resumed NPC starts new patrol tasks");

        // Neighbor avoidance test: two NPCs walking head-on
        var straight = new ScenePath { Name = "line", GridMarker = 1, Radius = 20f, Loop = 0, Points = { new Vec3(0, 0, 0), new Vec3(0, 0, 400) } };
        var w2 = new NpcPatrolWorld(new[] { straight }, Rand);
        var ga = new NpcBehaviorGroup { Mode = 2, PathWayId = "line" };
        ga.Choices.Add(new NpcBehaviorChoice { ClassId = 0, Proportion = 100, WaitMode = 3, WaitTime = 0, ExpectTime = 10f, MaxSpeed = 40f, MaxForce = 60f, PathFollow = false });
        var a1 = new SimActor { Name = "A", Position = new Vec3(0, 0, 50), StartPosition = new Vec3(0, 0, 50), Yaw = 0, Radius = 18f };
        var a2 = new SimActor { Name = "B", Position = new Vec3(0, 0, 200), StartPosition = new Vec3(0, 0, 200), Yaw = 180, Radius = 18f };
        var ag1 = new NpcPatrolAgent(w2, ga, a1);
        var ag2 = new NpcPatrolAgent(w2, ga, a2);
        float maxLat = 0;
        for (int f = 0; f < 300; f++)
        {
            w2.Advance(1f / 60f);
            ag1.Advance(1f / 60f);
            ag2.Advance(1f / 60f);
            maxLat = Math.Max(maxLat, Math.Max(Math.Abs(a1.Position.X), Math.Abs(a2.Position.X)));
        }
        Check(maxLat > 2f, "head-on NPCs steer laterally to avoid each other: maxLat=" + maxLat);
        Console.WriteLine($"UnitTests OK (all 5 classes, pause/resume, neighbor avoidance maxLat={maxLat:0.1})");
    }

    static void SimulateAllOriginalScenes(string root, bool primeColdStart)
    {
        using var sceneCpk = new CpkArchive(Path.Combine(root, "scenedata.cpk"));
        using var actorCpk = new CpkArchive(Path.Combine(root, "palactor.cpk"));
        var radiusCache = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        var clipCache = new Dictionary<string, Dictionary<string, float>>(StringComparer.OrdinalIgnoreCase);

        float RadiusOf(string res)
        {
            if (radiusCache.TryGetValue(res, out float r)) return r;
            string path = $"{res}\\{res}.dff";
            byte[] b = actorCpk.Exists(path) ? actorCpk.Read(path) : null;
            r = b != null ? RenderWare.ReadClump(b).BindSphereRadius() : 20f;
            if (r <= 0) r = 20f;
            return radiusCache[res] = r;
        }
        Dictionary<string, float> ClipsOf(string res)
        {
            if (clipCache.TryGetValue(res, out var d)) return d;
            d = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            foreach (var act in new[] { "C01", "C02", "C03", "C13", "Z01", "Z02" })
            {
                string path = $"{res}\\{act}.anm";
                if (actorCpk.Exists(path)) d[act] = RenderWare.ReadAnimation(actorCpk.Read(path)).Duration;
            }
            return clipCache[res] = d;
        }

        int totalAgents = 0, movedAgents = 0, animOnlyAgents = 0, stuckAgents = 0, floorMissAgents = 0, farDriftAgents = 0;
        var notes = new List<string>();
        int rngSeed = 12345;
        int Rand15() { rngSeed = rngSeed * 214013 + 2531011; return (rngSeed >> 16) & 0x7fff; }

        foreach (string f in sceneCpk.ListFiles().Where(x => x.EndsWith("npcInfo.npc", StringComparison.OrdinalIgnoreCase)).OrderBy(x => x))
        {
            string norm = f.Replace('\\', '/');
            string[] segs = norm.Split('/');
            if (segs.Length < 3) continue;
            string world = segs[0], variant = segs[1];
            var npcs = SceneData.Npcs(sceneCpk.Read(f));
            var parsed = new List<(SceneNpc npc, NpcBehaviorGroup group)>();
            foreach (var n in npcs) { var g = NpcBehaviorGroup.Parse(n.Behavior); if (g != null) parsed.Add((n, g)); }
            if (parsed.Count == 0) continue;

            // Load pathway.pwy
            string pwyPath = $"{world}\\{variant}\\pathway.pwy";
            var paths = sceneCpk.Exists(pwyPath) ? SceneData.Paths(sceneCpk.Read(pwyPath)) : new List<ScenePath>();

            // Find floor dff (same variant or base scene name without trailing Y/P/etc.)
            string floorPath = $"{world}\\{variant}\\{variant}_floor.dff";
            if (!sceneCpk.Exists(floorPath))
            {
                string alt = sceneCpk.ListFiles().FirstOrDefault(x => x.StartsWith(world + "\\", StringComparison.OrdinalIgnoreCase) && x.EndsWith("_floor.dff", StringComparison.OrdinalIgnoreCase) && variant.StartsWith(Path.GetFileNameWithoutExtension(x).Replace("_floor", ""), StringComparison.OrdinalIgnoreCase));
                if (alt != null) floorPath = alt;
            }
            FloorMesh floor = sceneCpk.Exists(floorPath) ? new FloorMesh(RenderWare.ReadClump(sceneCpk.Read(floorPath))) : null;

            var pw = new NpcPatrolWorld(paths, Rand15) { PrimeColdStartSpeed = primeColdStart };
            var sims = new List<(SimActor actor, NpcPatrolAgent agent, NpcBehaviorGroup group)>();
            foreach (var (n, g) in parsed)
            {
                var sa = new SimActor
                {
                    Name = $"{world}/{variant}:{n.Name}",
                    Position = n.Position,
                    StartPosition = n.Position,
                    Yaw = n.Rotation.Y,
                    Radius = RadiusOf(n.Resource),
                    ClipDurations = ClipsOf(n.Resource),
                    Floor = floor
                };
                if (floor != null && floor.Floor(sa.Position, 30, 200, out float gy)) sa.Position.Y = sa.StartPosition.Y = gy;
                var ag = new NpcPatrolAgent(pw, g, sa);
                sims.Add((sa, ag, g));
            }
            sims.Sort((a, b) => string.CompareOrdinal(a.actor.Name, b.actor.Name));

            // Simulate 120 seconds @ 30fps (3600 frames)
            const float dt = 1f / 30f;
            for (int frame = 0; frame < 3600; frame++)
            {
                pw.Advance(dt);
                for (int i = 0; i < sims.Count; i++)
                {
                    sims[i].actor.TickAnimation(dt);
                    sims[i].agent.Advance(dt);
                }
            }

            foreach (var (sa, ag, g) in sims)
            {
                totalAgents++;
                bool hasMovement = g.Choices.Any(c => c.ClassId != 2);
                if (!hasMovement)
                {
                    animOnlyAgents++;
                    if (ag.Saved == 0) { stuckAgents++; notes.Add($"ANIM_STUCK {sa.Name} started={ag.Started} saved={ag.Saved}"); }
                }
                else
                {
                    if (sa.TotalTravel > 10f) movedAgents++;
                    else { stuckAgents++; notes.Add($"STUCK {sa.Name} travel={sa.TotalTravel:0.1} started={ag.Started} saved={ag.Saved} rad={sa.Radius:0.1}"); }

                    // Check max distance from path or wander start
                    PathwayGrid pg = pw.FindPath(g.PathWayId);
                    if (pg != null)
                    {
                        pg.ProjectToTube(sa.Position, out _, out float outside);
                        if (outside > 300f) { farDriftAgents++; notes.Add($"FAR_DRIFT {sa.Name} outside={outside:0.1} travel={sa.TotalTravel:0.0} hits={sa.FloorHits} misses={sa.FloorMisses}"); }
                    }
                    else
                    {
                        float maxR = g.Choices.Where(c => c.ClassId == 3).Select(c => c.MaxRange).DefaultIfEmpty(0).Max();
                        if (sa.MaxDistFromStart > Math.Max(150f, maxR * 3f + 80f))
                        {
                            farDriftAgents++;
                            notes.Add($"WANDER_DRIFT {sa.Name} maxDist={sa.MaxDistFromStart:0.1} maxRange={maxR:0.1} travel={sa.TotalTravel:0.0}");
                        }
                    }
                    if (sa.FloorMisses > sa.FloorHits && sa.FloorMisses > 100)
                    {
                        floorMissAgents++;
                        notes.Add($"FLOOR_MISS {sa.Name} hits={sa.FloorHits} misses={sa.FloorMisses} travel={sa.TotalTravel:0.0}");
                    }
                }
            }
        }

        Console.WriteLine($"Full 120s simulation (primeColdStart={primeColdStart}): total={totalAgents} moved={movedAgents} animOnly={animOnlyAgents} stuck={stuckAgents} farDrift={farDriftAgents} floorMiss={floorMissAgents}");
        foreach (string n in notes.Take(40)) Console.WriteLine("  " + n);
        Check(totalAgents == 121, "expected 121 active patrol NPCs, got " + totalAgents);
        Check(stuckAgents == 0, "no patrol NPC should be stuck");
    }

    public static int Run(string root)
    {
        UnitTests();
        SimulateAllOriginalScenes(root, primeColdStart: false);
        SimulateAllOriginalScenes(root, primeColdStart: true);
        Console.WriteLine("PatrolTests PASSED");
        return 0;
    }
}
