// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Ported to C# from OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.
// Reproduces original PAL4 NPC autonomous patrol behaviors (OpenSteer pedestrian,
// wander, animation idle, and curve-follow path seeking) and their event/task scheduler.

using System;
using System.Collections.Generic;

namespace Pal4.Core
{
    /// Precomputed polyline tube for original pathway.pwy queries (PathwayGrid, IDA 65DB70..65DF20).
    public sealed class PathwayGrid
    {
        public readonly ScenePath Source;
        public readonly Vec3[] Positions;
        public readonly float[] Lengths;
        public readonly Vec3[] Directions;
        public readonly float TotalLength;
        public float Radius => Source.Radius;
        public bool Loop => Source.Loop != 0;
        public int PointCount => Positions.Length;
        public Vec3 FirstPoint => Positions.Length > 0 ? Positions[0] : default;
        public Vec3 LastPoint => Positions.Length > 0 ? Positions[Positions.Length - 1] : default;

        public PathwayGrid(ScenePath source)
        {
            Source = source;
            int srcCount = source.Points.Count;
            bool loop = source.Loop != 0 && srcCount > 0;
            int count = srcCount + (loop ? 1 : 0);
            Positions = new Vec3[count];
            Lengths = new float[count];
            Directions = new Vec3[count];
            for (int i = 0; i < count; i++) Positions[i] = source.Points[i == srcCount ? 0 : i];
            float total = 0;
            for (int i = 1; i < count; i++)
            {
                Vec3 d = Positions[i] - Positions[i - 1];
                float len = (float)Math.Sqrt(d.X * d.X + d.Y * d.Y + d.Z * d.Z);
                Lengths[i] = len;
                if (len > 0) { float inv = 1f / len; Directions[i] = new Vec3(d.X * inv, d.Y * inv, d.Z * inv); }
                total += len;
            }
            TotalLength = total;
        }

        static float DistanceToSegment(Vec3 point, Vec3 first, Vec3 last, Vec3 dir, float segLen, out Vec3 nearest, out float projection)
        {
            Vec3 diff = point - first;
            float proj = dir.Z * diff.Z + dir.Y * diff.Y + dir.X * diff.X;
            if (proj < 0) { nearest = first; projection = 0; }
            else if (proj > segLen) { nearest = last; projection = segLen; }
            else { nearest = new Vec3(first.X + proj * dir.X, first.Y + proj * dir.Y, first.Z + proj * dir.Z); projection = proj; }
            Vec3 e = point - nearest;
            return (float)Math.Sqrt(e.Z * e.Z + e.Y * e.Y + e.X * e.X);
        }

        public float FindClosestPosition(Vec3 point)
        {
            float bestDist = float.MaxValue, bestPos = 0, acc = 0;
            for (int i = 1; i < Positions.Length; i++)
            {
                float d = DistanceToSegment(point, Positions[i - 1], Positions[i], Directions[i], Lengths[i], out _, out float proj);
                if (d < bestDist) { bestDist = d; bestPos = acc + proj; }
                acc += Lengths[i];
            }
            return bestPos;
        }

        public Vec3 ProjectToTube(Vec3 point, out Vec3 tangent, out float outside)
        {
            float bestDist = float.MaxValue;
            Vec3 nearest = default;
            tangent = default;
            for (int i = 1; i < Positions.Length; i++)
            {
                float d = DistanceToSegment(point, Positions[i - 1], Positions[i], Directions[i], Lengths[i], out Vec3 n, out _);
                if (d < bestDist) { bestDist = d; nearest = n; tangent = Directions[i]; }
            }
            Vec3 e = nearest - point;
            outside = (float)Math.Sqrt(e.Z * e.Z + e.Y * e.Y + e.X * e.X) - Radius;
            return nearest;
        }

        public Vec3 CoordinatesAt(float distance)
        {
            if (Positions.Length == 0) return default;
            if (distance < 0) return Positions[0];
            if (!(distance < TotalLength)) return Positions[Positions.Length - 1];
            for (int i = 1; i < Positions.Length; i++)
            {
                float len = Lengths[i];
                if (distance <= len)
                {
                    float f = len == 0 ? 0 : distance / len;
                    Vec3 a = Positions[i - 1], b = Positions[i];
                    return new Vec3(a.X + (b.X - a.X) * f, a.Y + (b.Y - a.Y) * f, a.Z + (b.Z - a.Z) * f);
                }
                distance -= len;
            }
            return default;
        }
    }

    public sealed class NpcBehaviorChoice
    {
        public int ClassId;
        public int Proportion;
        public int WaitMode;
        public float WaitTime;
        public float ExpectTime;
        public float MaxSpeed;
        public float MaxForce;
        public bool PathFollow;
        public float MaxRange;
    }

    /// Parsed NPCINFO_Behavior_Group (matches GameObjectNpcBehaviorConfig::Process).
    public sealed class NpcBehaviorGroup
    {
        public int Mode = 3;
        public string PathWayId = "NOPathWay";
        public readonly List<NpcBehaviorChoice> Choices = new List<NpcBehaviorChoice>();

        /// Monsters have the same groups under names of their own: MSTINFO in place of NPCINFO, MST in place of NPC, and no way on which they only seek (type 4).
        public static NpcBehaviorGroup Parse(XmlNode behaviorRoot, string info = "NPCINFO", string who = "NPC")
        {
            if (behaviorRoot == null || behaviorRoot.Children.Count == 0) return null;
            XmlNode g = behaviorRoot.Children[0];
            int mode = (int)g.Float(info + "_Behavior_GroupMode", 3);
            if (mode == 3) return null;
            var result = new NpcBehaviorGroup { Mode = mode, PathWayId = g.Text(info + "_Behavior_GroupPathWayID", "NOPathWay") };
            foreach (XmlNode child in g.Children)
            {
                int type = (int)child.Float(info + "_Behavior_ObjectType", -1);
                int prop = (int)child.Float(info + "_Behavior_ObjectProportion", -1);
                int waitMode = (int)child.Float(info + "_Behavior_ObjectWaitMode", 0);
                float waitTime = child.Float(info + "_Behavior_ObjectWaitTime", -1f);
                float expectTime = child.Float(info + "_Behavior_ObjectExpectTime", -1f);
                if (type < 0 || prop < 0 || waitMode <= 0) return null;
                int classId = type >= 0 && type <= (who == "NPC" ? 4 : 3) ? type : -1;
                var choice = new NpcBehaviorChoice { ClassId = classId, Proportion = prop, WaitMode = waitMode, WaitTime = waitTime, ExpectTime = expectTime };
                XmlNode p = child.Child("AAB_" + who + "_parameters");
                if (p != null)
                {
                    if (classId == 0)
                    {
                        choice.MaxSpeed = p.Float("AABPedestrian_" + who + "_walk_max_speed", 0f);
                        choice.MaxForce = p.Float("AABPedestrian_" + who + "_walk_max_force", 0f);
                        choice.PathFollow = (int)p.Float("AABPedestrian_" + who + "_walk_pathfollow", 0) > 0;
                    }
                    else if (classId == 1)
                    {
                        choice.MaxSpeed = p.Float("AABPedestrian_" + who + "_run_max_speed", 0f);
                        choice.MaxForce = p.Float("AABPedestrian_" + who + "_run_max_force", 0f);
                        choice.PathFollow = (int)p.Float("AABPedestrian_" + who + "_walk_pathfollow", 0) > 0;
                    }
                    else if (classId == 3)
                    {
                        choice.MaxSpeed = p.Float("AABWander_" + who + "_max_speed", 0f);
                        choice.MaxForce = p.Float("AABWander_" + who + "_max_force", 0f);
                        choice.MaxRange = p.Float("AABWander_" + who + "_max_range", 0f);
                    }
                    else if (classId == 4)
                    {
                        choice.MaxSpeed = p.Float("AABSeekOnPath_" + who + "_walk_max_speed", 0f);
                    }
                }
                result.Choices.Add(choice);
            }
            return result.Choices.Count > 0 ? result : null;
        }

        public NpcBehaviorChoice FirstOfClass(int classId)
        {
            foreach (NpcBehaviorChoice c in Choices) if (c.ClassId == classId) return c;
            return null;
        }
    }

    /// Persistent behAIAtomicMgr-memory per NPC across behavior rounds and pause/resume.
    public sealed class NpcBehaviorMemory
    {
        public int LastBehaviorId = int.MaxValue;
        public float Speed;
        public float ActionTime;
        public int PathDirection = 1;
        public bool Wander;
        public bool HasWanderStart;
        public Vec3 WanderStart;
    }

    /// Host bridge between pure C# patrol logic (RenderWare right-handed space) and scene actors.
    public interface INpcPatrolActor
    {
        string Name { get; }
        float Radius { get; }
        bool Visible { get; }
        bool ScriptBusy { get; }
        void GetTransform(out Vec3 right, out Vec3 up, out Vec3 forward, out Vec3 position);
        bool AdjustFloor(ref Vec3 position, float above, float below);
        void ApplyOrientation(float yawDegrees, Vec3 position);
        bool SelectAction(string action, float blendSeconds = 0.2f);
        float ActionTime { get; }
        void SeekActionTime(float time);
        bool ActionCompleted { get; }
    }

    /// One live helper registered in the scene's OpenSteer spatial world.
    public sealed class NpcPatrolHelper
    {
        public int Kind;
        public INpcPatrolActor Actor;
        public bool Active;
        public bool Moved;
        public Vec3 Side = new Vec3(1, 0, 0), Up = new Vec3(0, 1, 0), Forward = new Vec3(0, 0, 1), Position;
        public float WanderSide, WanderUp;
        public float Mass = 1f, Radius = 0.5f, Speed, MaxForce = 0.1f, MaxSpeed = 1f;
        public Vec3 SmoothedAcceleration, SmoothedPosition, LastForward, LastPosition;
        public float Curvature, SmoothedCurvature;
        public PathwayGrid Path;
        public int PathDirection = 1;
        public bool Wander, PathFollow;
        public float MaxRange, WanderInterval = 2f, WanderElapsed;
        public Vec3 WanderHeading, WanderStart;
    }

    /// Scene-wide patrol world: holds pathways, active NPC helpers, and runs OpenSteer physics.
    public sealed class NpcPatrolWorld
    {
        const float RandScale = 1f / 32767f;
        const float RandGateThreshold = 0.1f;

        readonly List<PathwayGrid> _paths = new List<PathwayGrid>();
        readonly List<NpcPatrolHelper> _helpers = new List<NpcPatrolHelper>();
        readonly List<NpcPatrolHelper> _neighbors = new List<NpcPatrolHelper>();
        readonly Func<int> _rand15;

        public bool PrimeColdStartSpeed = true;
        /// Monsters take more room than people when they walk.
        public bool Beasts;

        public NpcPatrolWorld(IReadOnlyList<ScenePath> paths, Func<int> rand15 = null)
        {
            if (paths != null)
                foreach (ScenePath p in paths)
                    if (p.GridMarker != 0 && p.Points.Count > 0) _paths.Add(new PathwayGrid(p));
            if (rand15 != null) _rand15 = rand15;
            else { var rng = new Random(); _rand15 = () => rng.Next(0, 32768); }
        }

        public int Rand15() => _rand15() & 0x7fff;
        public int ActiveHelperCount => _helpers.Count;

        public PathwayGrid FindPath(string name)
        {
            if (string.IsNullOrEmpty(name) || name == "NOPathWay") return null;
            for (int i = 0; i < _paths.Count; i++) if (_paths[i].Source.Name == name) return _paths[i];
            return null;
        }

        public void AddHelper(NpcPatrolHelper h) { if (!_helpers.Contains(h)) _helpers.Add(h); }
        public void RemoveHelper(NpcPatrolHelper h) => _helpers.Remove(h);

        /// Phase 1 of a scene frame (GridManagerMembers::UpdateElements): update all registered helpers.
        public void Advance(float dt)
        {
            if (dt < 0 || float.IsNaN(dt) || float.IsInfinity(dt)) return;
            for (int i = 0; i < _helpers.Count; i++)
            {
                NpcPatrolHelper h = _helpers[i];
                if (!h.Active) continue;
                if (h.Actor != null && (!h.Actor.Visible || h.Actor.ScriptBusy)) continue;
                switch (h.Kind)
                {
                    case 0:
                    case 1:
                        UpdatePathEndpoint(h, dt);
                        break;
                    case 2:
                        // Stationary animation helper stays in grid for neighbor avoidance only.
                        break;
                    case 3:
                        UpdateRandomWander(h, dt);
                        break;
                    case 4:
                        UpdateSeekOnPath(h, dt);
                        break;
                }
            }
        }

        static float Dot(Vec3 a, Vec3 b) => a.Z * b.Z + a.Y * b.Y + a.X * b.X;
        static float Length(Vec3 v) => (float)Math.Sqrt(v.Z * v.Z + v.Y * v.Y + v.X * v.X);
        static Vec3 Scale(Vec3 v, float s) => new Vec3(v.X * s, v.Y * s, v.Z * s);
        static Vec3 Cross(Vec3 a, Vec3 b) => new Vec3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        static bool IsZero(Vec3 v) => v.X == 0 && v.Y == 0 && v.Z == 0;

        static Vec3 Normalize(Vec3 v)
        {
            float l = Length(v);
            if (!(l > 0)) return v;
            float inv = 1f / l;
            return new Vec3(v.X * inv, v.Y * inv, v.Z * inv);
        }

        static Vec3 LimitLength(Vec3 v, float limit)
        {
            float sq = Dot(v, v);
            if (!(sq > limit * limit)) return v;
            float l = (float)Math.Sqrt(sq);
            if (l <= 0) return default;
            float s = limit / l;
            return new Vec3(v.X * s, v.Y * s, v.Z * s);
        }

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v >= hi ? hi : v;
        static Vec3 Lerp(float t, Vec3 a, Vec3 b) => new Vec3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);

        static Vec3 SubtractProjection(Vec3 v, Vec3 axis)
        {
            float d = axis.X * v.X + v.Z * axis.Z + v.Y * axis.Y;
            return new Vec3(v.X - d * axis.X, v.Y - d * axis.Y, v.Z - d * axis.Z);
        }

        bool PassesRandomGate() => Rand15() * (double)RandScale > RandGateThreshold;

        public Vec3 RandomInsideUnitSphere()
        {
            for (int guard = 0; guard < 128; guard++)
            {
                float y = Rand15() * RandScale * 2f - 1f;
                float x = Rand15() * RandScale * 2f - 1f;
                float z = Rand15() * RandScale * 2f - 1f;
                if (Math.Sqrt(y * y + z * z + x * x) < 1f) return new Vec3(x, y, z);
            }
            return new Vec3(0, 0, 0.5f);
        }

        float RandomRangeClamped(float center, float radius)
        {
            double sample = Rand15() * (double)RandScale;
            double value = (sample + sample - 1.0) * radius + center;
            if (value < -1.0) return -1f;
            if (value > 1.0) return 1f;
            return (float)value;
        }

        void QuerySphere(Vec3 center, float radius)
        {
            _neighbors.Clear();
            float rSq = radius * radius;
            for (int i = 0; i < _helpers.Count; i++)
            {
                NpcPatrolHelper h = _helpers[i];
                if (!h.Active) continue;
                if (h.Actor != null && (!h.Actor.Visible || h.Actor.ScriptBusy)) continue;
                Vec3 d = h.Position - center;
                if (d.X * d.X + d.Y * d.Y + d.Z * d.Z <= rSq) _neighbors.Add(h);
            }
        }

        static bool WithinRadius(Vec3 a, Vec3 b, float radius)
        {
            double x = a.X - b.X, y = a.Y - b.Y, z = a.Z - b.Z;
            return Math.Sqrt(x * x + y * y + z * z) < radius;
        }

        static void CheckEndpointFlip(NpcPatrolHelper h, Vec3 pos)
        {
            if (!h.PathFollow || h.Path == null) return;
            if (WithinRadius(pos, h.Path.FirstPoint, h.Path.Radius)) h.PathDirection = 1;
            if (WithinRadius(pos, h.Path.LastPoint, h.Path.Radius)) h.PathDirection = -1;
        }

        /// OpenSteer steerToAvoidNeighbors (ObjectComplexCollision::Process, IDA 42C220).
        Vec3 ComplexCollision(NpcPatrolHelper self, float maxTime, bool notifyEndpoints)
        {
            for (int i = 0; i < _neighbors.Count; i++)
            {
                NpcPatrolHelper other = _neighbors[i];
                if (other == self) continue;
                float rSum = other.Radius + self.Radius;
                Vec3 sep = other.Position - self.Position;
                if (Length(sep) < rSum)
                {
                    if (notifyEndpoints) CheckEndpointFlip(self, other.Position);
                    Vec3 away = SubtractProjection(Scale(sep, -1f), self.Forward);
                    if (!IsZero(away)) return away;
                    break;
                }
            }

            NpcPatrolHelper selected = null;
            float bestTime = maxTime;
            Vec3 selectedOther = default;
            Vec3 selfVel = Scale(self.Forward, self.Speed);
            float diameter = self.Radius * 2f;

            for (int i = 0; i < _neighbors.Count; i++)
            {
                NpcPatrolHelper other = _neighbors[i];
                if (other == self) continue;
                Vec3 otherVel = Scale(other.Forward, other.Speed);
                Vec3 relVel = otherVel - selfVel;
                float relSpeed = Length(relVel);
                float t = 0;
                if (relSpeed != 0)
                {
                    Vec3 n = Scale(relVel, 1f / relSpeed);
                    t = Dot(n, self.Position - other.Position) / relSpeed;
                    if (t < 0) continue;
                }
                if (!(t < bestTime)) continue;
                Vec3 projSelf = self.Position + Scale(selfVel, t);
                Vec3 projOther = other.Position + Scale(otherVel, t);
                if (!(Length(projSelf - projOther) < diameter)) continue;
                selected = other;
                selectedOther = projOther;
                bestTime = t;
            }

            float sign = 0;
            if (selected != null)
            {
                float align = Dot(self.Forward, selected.Forward);
                if (align < -0.70700002f)
                    sign = Dot(selectedOther - self.Position, self.Side) > 0 ? -1f : 1f;
                else if (align < 0.70700002f)
                    sign = Dot(selected.Position - self.Position, self.Side) > 0 ? -1f : 1f;
                else
                    sign = !(self.Speed < selected.Speed) ? (Dot(Scale(selected.Forward, selected.Speed), self.Side) > 0 ? -1f : 1f) : -1f;
                if (notifyEndpoints) CheckEndpointFlip(self, selectedOther);
            }
            return Scale(self.Side, sign);
        }

        /// OpenSteer steerToFollowPath / steerToStayOnPath (ObjectCollisionProcessor, IDA 42B940/42BAD0).
        static Vec3 PathSteering(NpcPatrolHelper h, float predictTime)
        {
            Vec3 vel = Scale(h.Forward, h.Speed);
            Vec3 future = h.Position + Scale(vel, predictTime);
            Vec3 nearest = h.Path.ProjectToTube(future, out _, out float outside);
            if (h.PathFollow)
            {
                float range = h.Speed * h.PathDirection * predictTime;
                float curDist = h.Path.FindClosestPosition(h.Position);
                float futDist = h.Path.FindClosestPosition(future);
                bool signGate = range > 0 ? curDist < futDist : curDist > futDist;
                if (outside < 0 && signGate) return default;
                Vec3 target = h.Path.CoordinatesAt(curDist + range);
                return target - h.Position - vel;
            }
            if (outside < 0) return default;
            return nearest - h.Position - vel;
        }

        /// OpenSteer SimpleVehicle::applySteeringForce (GridManager::UpdatePositionAndVelocity + ConstrainVelocity).
        static void Integrate(NpcPatrolHelper h, Vec3 requested, float dt)
        {
            Vec3 constrained = requested;
            float limit = h.MaxSpeed * 0.2f;
            if (h.Speed <= limit && !IsZero(requested) && limit != 0)
            {
                float ratio = h.Speed / limit;
                float threshold = -2f * (float)Math.Pow(ratio, 20.0) + 1f;
                constrained = ConstrainDirection(requested, threshold, h.Forward);
            }

            Vec3 force = LimitLength(constrained, h.MaxForce);
            float invMass = h.Mass > 0 ? 1f / h.Mass : 1f;
            Vec3 accel = Scale(force, invMass);
            Vec3 prevVel = Scale(h.Forward, h.Speed);
            if (dt > 0)
            {
                float blend = Clamp(Clamp(dt * 9f, 0.15000001f, 0.40000001f), 0f, 1f);
                h.SmoothedAcceleration = Lerp(blend, h.SmoothedAcceleration, accel);
            }
            Vec3 vel = LimitLength(prevVel + Scale(h.SmoothedAcceleration, dt), h.MaxSpeed);
            h.Speed = Length(vel);
            h.Position = h.Position + Scale(vel, dt);
            if (h.Speed > 0)
            {
                Vec3 dir = Scale(vel, 1f / h.Speed);
                h.Forward = dir;
                Vec3 side = Cross(h.Up, dir);
                if (Length(side) > 0) h.Side = Normalize(side);
                h.Up = Cross(dir, h.Side);
            }
            if (dt > 0)
            {
                Vec3 disp = h.LastPosition - h.Position;
                float dist = Length(disp);
                if (dist > 0)
                {
                    Vec3 df = Scale(h.LastForward - h.Forward, 1f / dist);
                    float p = Dot(df, h.Forward);
                    Vec3 tan = df - Scale(h.Forward, p);
                    float sign = Dot(tan, h.Side) >= 0 ? -1f : 1f;
                    h.Curvature = sign * Length(tan);
                    h.SmoothedCurvature += (h.Curvature - h.SmoothedCurvature) * Clamp(dt * 4f, 0f, 1f);
                }
                h.LastForward = h.Forward;
                h.LastPosition = h.Position;
            }
            h.SmoothedPosition = Lerp(Clamp(dt * 0.059999999f, 0f, 1f), h.SmoothedPosition, h.Position);
        }

        static Vec3 ConstrainDirection(Vec3 v, float threshold, Vec3 normal)
        {
            float len = Length(v);
            if (len == 0) return v;
            Vec3 unit = Scale(v, 1f / len);
            if (!(Dot(unit, normal) < threshold)) return v;
            Vec3 tangent = v - Scale(normal, Dot(v, normal));
            Vec3 unitTan = Normalize(tangent);
            float lateral = (float)Math.Sqrt(Math.Max(0.0, 1.0 - threshold * threshold));
            return new Vec3((unitTan.X * lateral + threshold * normal.X) * len,
                            (unitTan.Y * lateral + threshold * normal.Y) * len,
                            (unitTan.Z * lateral + threshold * normal.Z) * len);
        }

        void UpdatePathEndpoint(NpcPatrolHelper h, float dt)
        {
            if (h.Path == null) { h.Moved = false; return; }
            Vec3 steer = h.Forward;
            // Static obstacle list is empty in original scenes; consume RNG gate to match draw stream.
            PassesRandomGate();

            QuerySphere(h.Position, h.MaxSpeed * 6f);
            Vec3 avoid = PassesRandomGate() ? Scale(ComplexCollision(h, 3f, true), 10f) : default;
            if (!IsZero(avoid)) steer = steer + avoid;
            else
            {
                if (h.Wander)
                {
                    float r = dt * 12f;
                    h.WanderSide = RandomRangeClamped(h.WanderSide, r);
                    h.WanderUp = RandomRangeClamped(h.WanderUp, r);
                    steer = steer + Scale(h.Side, h.WanderSide) + Scale(h.Up, h.WanderUp);
                }
                steer = steer + Scale(PathSteering(h, 2.5f), 0.5f);
            }
            steer.Y = 0;
            Integrate(h, steer, dt);
            CheckEndpointFlip(h, h.Position);
            h.Moved = true;
        }

        void UpdateRandomWander(NpcPatrolHelper h, float dt)
        {
            if (h.MaxRange <= 0) return;
            Vec3 steer = h.Forward;
            PassesRandomGate();

            QuerySphere(h.Position, h.MaxSpeed * 6f);
            Vec3 avoid = PassesRandomGate() ? Scale(ComplexCollision(h, 3f, false), 10f) : default;
            if (!IsZero(avoid)) steer = steer + avoid;
            else
            {
                Vec3 diff = h.Position - h.WanderStart;
                float dist = (float)Math.Sqrt(diff.Z * diff.Z + diff.X * diff.X + diff.Y * diff.Y);
                if (dist >= h.MaxRange)
                {
                    Vec3 back = h.WanderStart - h.Position;
                    h.WanderHeading = Normalize(back);
                }
                else if (!(h.WanderElapsed >= h.WanderInterval))
                {
                    h.WanderElapsed += dt;
                }
                else
                {
                    Vec3 rnd = RandomInsideUnitSphere();
                    h.WanderHeading = Normalize(new Vec3(rnd.X, 0, rnd.Z));
                    h.WanderElapsed = 0;
                }
                steer = steer + Scale(h.WanderHeading, h.Speed);
            }
            steer.Y = 0;
            Integrate(h, steer, dt);
            h.Moved = true;
        }

        static void UpdateSeekOnPath(NpcPatrolHelper h, float dt)
        {
            if (h.Path == null) { h.Moved = false; return; }
            float curDist = h.Path.FindClosestPosition(h.Position);
            float targetDist = curDist + h.Speed * dt;
            Vec3 pathPt = !(h.Path.TotalLength <= targetDist) ? h.Path.CoordinatesAt(targetDist) : h.Path.LastPoint;
            Vec3 dir = pathPt - h.Position;
            float mag = (float)Math.Sqrt(dir.X * dir.X + dir.Y * dir.Y + dir.Z * dir.Z);
            if (mag > 0)
            {
                dir = new Vec3(dir.X / mag, dir.Y / mag, dir.Z / mag);
                h.Forward = dir;
                Vec3 side = Cross(h.Up, dir);
                if (Length(side) > 0) h.Side = Normalize(side);
                h.Up = Cross(dir, h.Side);
            }
            float step = h.Speed * dt;
            h.Position = new Vec3(h.Position.X + dir.X * step, h.Position.Y + dir.Y * step, h.Position.Z + dir.Z * step);
            h.Moved = true;
        }

        /// Original BaseObjectOrientation::Update (IDA 4440C0): forward vector -> PAL4 yaw degrees.
        public static float YawFromForward(Vec3 direction)
        {
            Vec3 n = Normalize(direction);
            double z = n.Z < -1.0 ? -1.0 : n.Z > 1.0 ? 1.0 : n.Z;
            double rad = Math.Acos(z);
            if (n.X < 0) rad = (float)(6.283185307179586 - rad);
            return (float)(57.295780181884766 * rad);
        }
    }

    /// Per-NPC autonomous behavior controller (SceneNpcBehavior + MonsterBehaviorScheduler + GomTaskContainer).
    public sealed class NpcPatrolAgent
    {
        sealed class TaskSlot
        {
            public NpcBehaviorChoice Choice;
            public int Phase; // 2=Waiting, 3=Running, 4=Finished
            public float TotalElapsed, WaitElapsed, RunElapsed, FinishLatch;
            public NpcPatrolHelper Helper;
        }

        const float RandScale = 1f / 32767f;
        const float PercentScale = 0.01f;

        readonly NpcPatrolWorld _world;
        readonly NpcBehaviorGroup _group;
        readonly INpcPatrolActor _actor;
        readonly List<TaskSlot> _tasks = new List<TaskSlot>();

        public readonly NpcBehaviorMemory Memory = new NpcBehaviorMemory();
        public bool Enabled { get; private set; }
        public bool Ready { get; private set; } = true;
        public int Dispatches { get; private set; }
        public int Started { get; private set; }
        public int Saved { get; private set; }
        public int ActiveKind { get { for (int i = 0; i < _tasks.Count; i++) if (_tasks[i].Phase == 3) return _tasks[i].Choice.ClassId; return -1; } }

        public NpcPatrolAgent(NpcPatrolWorld world, NpcBehaviorGroup group, INpcPatrolActor actor)
        {
            _world = world;
            _group = group;
            _actor = actor;
            Resume();
        }

        /// giNpcPauseBeh (ScriptNpcBehavior::Pause): save/release live helpers, clear queue, idle C01/Z01.
        public void Pause()
        {
            Enabled = false;
            CancelTasks();
            if (!_actor.SelectAction("C01")) _actor.SelectAction("Z01");
        }

        /// giNpcResumeBeh (ScriptNpcBehavior::Resume): clear queue and re-enable scheduler (memory preserved).
        public void Resume()
        {
            CancelTasks();
            Enabled = true;
        }

        /// Called when the NPC is hidden or scene is torn down without forcing an idle animation switch.
        public void Suspend()
        {
            CancelTasks();
        }

        /// Syncs active helper position if a script teleports the NPC directly (giNpcSetPos).
        public void Teleport(Vec3 pos)
        {
            for (int i = 0; i < _tasks.Count; i++)
            {
                NpcPatrolHelper h = _tasks[i].Helper;
                if (h == null) continue;
                h.Position = h.LastPosition = h.SmoothedPosition = pos;
                h.Moved = false;
            }
        }

        void CancelTasks(bool save = true)
        {
            for (int i = 0; i < _tasks.Count; i++) ReleaseHelper(_tasks[i], save);
            _tasks.Clear();
            Ready = true;
        }

        /// Phase 2 of a scene frame (SceneNpcs::Advance): dispatch/update tasks and apply ground/orientation.
        public void Advance(float dt)
        {
            if (!Enabled) return;
            if (!_actor.Visible || _actor.ScriptBusy)
            {
                // Release live helpers without overriding a script's animation so the NPC won't snap back afterward.
                if (_tasks.Count > 0) CancelTasks(save: false);
                return;
            }
            if (Ready)
            {
                if (!Dispatch()) return;
            }
            UpdateTasks(dt);
        }

        bool Dispatch()
        {
            CancelTasks();
            int mode = _group.Mode;
            if (mode == 0)
            {
                for (int i = 0; i < _group.Choices.Count; i++) AddChoice(_group.Choices[i]);
            }
            else if (mode == 1)
            {
                float sample = (float)(_world.Rand15() * (double)RandScale);
                float cumulative = 0;
                NpcBehaviorChoice picked = null;
                for (int i = 0; i < _group.Choices.Count; i++)
                {
                    cumulative = (float)(_group.Choices[i].Proportion * (double)PercentScale + cumulative);
                    if (sample <= cumulative) { picked = _group.Choices[i]; break; }
                }
                if (picked == null) return false;
                AddChoice(picked);
            }
            else if (mode == 2)
            {
                int count = _group.Choices.Count;
                if (count == 0) return false;
                int index = count == 1 ? 0 : _world.Rand15() % count;
                AddChoice(_group.Choices[index]);
            }
            else return false;

            if (_tasks.Count == 0) return false;
            for (int i = 0; i < _tasks.Count; i++) _tasks[i].Phase = 2;
            Ready = false;
            Dispatches++;
            return true;
        }

        void AddChoice(NpcBehaviorChoice c)
        {
            if (c.ClassId < 0 || c.ClassId > 4) return;
            _tasks.Add(new TaskSlot { Choice = c, Phase = 0 });
        }

        void UpdateTasks(float dt)
        {
            int remaining = _tasks.Count;
            if (remaining <= 0) { Ready = true; return; }
            for (int i = 0; i < _tasks.Count; i++)
            {
                TaskSlot t = _tasks[i];
                if (t.Phase == 2)
                {
                    t.TotalElapsed += dt;
                    t.WaitElapsed += dt;
                    if (IsWaitComplete(i, t))
                    {
                        BeginRun(t);
                        t.Phase = 3;
                    }
                }
                else if (t.Phase == 3)
                {
                    t.TotalElapsed += dt;
                    t.RunElapsed += dt;
                    TickTask(t);
                    if (IsDurationComplete(t))
                    {
                        t.FinishLatch = t.TotalElapsed;
                        ReleaseHelper(t, save: true);
                        t.Phase = 4;
                    }
                }
                else if (t.Phase == 4)
                {
                    remaining--;
                }
            }
            if (remaining <= 0)
            {
                for (int i = 0; i < _tasks.Count; i++) ReleaseHelper(_tasks[i], save: true);
                _tasks.Clear();
                Ready = true;
            }
        }

        bool IsWaitComplete(int index, TaskSlot t)
        {
            switch (t.Choice.WaitMode)
            {
                case 1:
                    if (index > 0)
                    {
                        TaskSlot prev = _tasks[index - 1];
                        if (prev.Phase != 4) return false;
                        return (double)t.WaitElapsed - (double)prev.FinishLatch > (double)t.Choice.WaitTime;
                    }
                    return t.WaitElapsed >= t.Choice.WaitTime;
                case 2:
                    return t.WaitElapsed >= t.Choice.WaitTime;
                case 3:
                    return true;
                default:
                    return false;
            }
        }

        bool IsDurationComplete(TaskSlot t)
        {
            if (t.Choice.ClassId == 2) return t.Helper != null && _actor.ActionCompleted;
            return t.Choice.ExpectTime >= 0 && t.RunElapsed >= t.Choice.ExpectTime;
        }

        void BeginRun(TaskSlot t)
        {
            int kind = t.Choice.ClassId;
            // Match original AcceptVariant: parameters are fetched from the first matching ObjectType node.
            NpcBehaviorChoice paramChoice = _group.FirstOfClass(kind) ?? t.Choice;
            var h = new NpcPatrolHelper { Kind = kind, Actor = _actor };
            float actorRadius = _actor.Radius > 0 ? _actor.Radius : 15f;

            _actor.GetTransform(out Vec3 right, out Vec3 up, out Vec3 forward, out Vec3 pos);
            h.Side = right;
            h.Up = up;
            h.Forward = forward;
            h.Position = pos;
            h.LastForward = forward;
            h.LastPosition = pos;
            h.SmoothedPosition = pos;

            if (kind == 0 || kind == 1)
            {
                h.Path = _world.FindPath(_group.PathWayId);
                h.MaxSpeed = paramChoice.MaxSpeed;
                h.MaxForce = paramChoice.MaxForce;
                h.Radius = actorRadius * (kind == 1 || _world.Beasts ? 1.5f : 1.0f);
                h.Speed = Memory.Speed;
                // OpenPAL4 SceneNpcBehavior::Action::Enter: prime cold-start C02 speed when patrol begins.
                if (_world.PrimeColdStartSpeed && kind == 0 && h.Path != null && h.Speed == 0f && h.MaxSpeed > 0f)
                    h.Speed = h.MaxSpeed;
                h.PathDirection = Memory.PathDirection;
                h.Wander = Memory.Wander;
                h.PathFollow = paramChoice.PathFollow;
                h.Active = true;
                _world.AddHelper(h);
                string act = kind == 1 ? "C03" : "C02";
                if (!_actor.SelectAction(act)) _actor.SelectAction("Z02");
                if (Memory.LastBehaviorId == kind) _actor.SeekActionTime(Memory.ActionTime);
            }
            else if (kind == 2)
            {
                h.Speed = 0f;
                h.Radius = actorRadius * 1.5f;
                h.Active = true;
                _world.AddHelper(h);
                if (!_actor.SelectAction("C13") && !_actor.SelectAction("C01")) _actor.SelectAction("Z01");
                if (Memory.LastBehaviorId == 2) _actor.SeekActionTime(Memory.ActionTime);
            }
            else if (kind == 3)
            {
                h.MaxSpeed = paramChoice.MaxSpeed;
                h.MaxForce = paramChoice.MaxForce;
                h.MaxRange = paramChoice.MaxRange;
                h.Radius = actorRadius * 1.5f;
                h.Speed = Memory.Speed;
                h.WanderInterval = 2f;
                h.WanderElapsed = 0f;
                Vec3 rnd = _world.RandomInsideUnitSphere();
                float hl = (float)Math.Sqrt(rnd.X * rnd.X + rnd.Z * rnd.Z);
                h.WanderHeading = hl > 0 ? new Vec3(rnd.X / hl, 0, rnd.Z / hl) : new Vec3(rnd.X, 0, rnd.Z);
                if (Memory.LastBehaviorId == 3 && Memory.HasWanderStart) h.WanderStart = Memory.WanderStart;
                else h.WanderStart = pos;
                h.Active = true;
                _world.AddHelper(h);
                if (!_actor.SelectAction("C02")) _actor.SelectAction("Z02");
                if (Memory.LastBehaviorId == 3) _actor.SeekActionTime(Memory.ActionTime);
            }
            else if (kind == 4)
            {
                h.Path = _world.FindPath(_group.PathWayId);
                h.MaxSpeed = paramChoice.MaxSpeed;
                h.Speed = paramChoice.MaxSpeed;
                h.Radius = actorRadius;
                h.Active = true;
                _world.AddHelper(h);
                if (!_actor.SelectAction("C02")) _actor.SelectAction("Z02");
                if (Memory.LastBehaviorId == 4) _actor.SeekActionTime(Memory.ActionTime);
            }

            t.Helper = h;
            Started++;
        }

        void TickTask(TaskSlot t)
        {
            NpcPatrolHelper h = t.Helper;
            if (h == null || !h.Active || h.Kind == 2 || !h.Moved) return;
            // Match GameObjectOrientationUpdater (IDA 435D30/436730/437550):
            // above = radius * 2 * 0.35, below = radius * 2 * 2.53.
            float diameter = (_actor.Radius > 0 ? _actor.Radius : 15f) * 2f;
            float above = (float)(diameter * 0.3499999940395355);
            float below = (float)(diameter * 2.5299999713897705);
            Vec3 candidate = h.Position;
            if (_actor.AdjustFloor(ref candidate, above, below)) h.Position = candidate;
            float yaw = NpcPatrolWorld.YawFromForward(h.Forward);
            _actor.ApplyOrientation(yaw, candidate);
        }

        void ReleaseHelper(TaskSlot t, bool save)
        {
            NpcPatrolHelper h = t.Helper;
            if (h == null) return;
            t.Helper = null;
            bool wasActive = h.Active;
            h.Active = false;
            _world.RemoveHelper(h);
            if (!save || !wasActive) return;

            int kind = h.Kind;
            Memory.LastBehaviorId = kind;
            Memory.ActionTime = _actor.ActionTime;
            if (kind == 0 || kind == 1)
            {
                Memory.Speed = h.Speed;
                Memory.PathDirection = h.PathDirection;
                Memory.Wander = h.Wander;
                if (!_actor.SelectAction("C01", 0.5f)) _actor.SelectAction("Z01", 0.5f);
            }
            else if (kind == 2)
            {
                if (!_actor.SelectAction("C01")) _actor.SelectAction("Z01");
            }
            else if (kind == 3)
            {
                Memory.Speed = h.Speed;
                Memory.HasWanderStart = true;
                Memory.WanderStart = h.WanderStart;
                if (!_actor.SelectAction("C01", 0.5f)) _actor.SelectAction("Z01", 0.5f);
            }
            else if (kind == 4)
            {
                Memory.Speed = h.Speed;
                if (!_actor.SelectAction("C01", 0.5f)) _actor.SelectAction("Z01", 0.5f);
            }
            Saved++;
        }
    }
}
