using System;
using System.Collections.Generic;

namespace TypeO.Core
{
    public enum AttackPhase { Idle, Windup, Active, Recovery }
    public enum AbilityShape { Arc, Circle, Leap, Self, Projectile }

    /// <summary>One skill as data. Times are at attack speed 1.0 and scale with it.</summary>
    [Serializable]
    public sealed class AbilityDef
    {
        public string Id = "", Name = "";
        public AbilityShape Shape = AbilityShape.Arc;
        public float Windup = 0.15f, Active = 0.1f, Recovery = 0.25f;
        public float CancelFrom = 0.6f;          // fraction of recovery after which a buffered input may cancel it
        public float Range = 2.2f, Radius = 2.2f, ArcDegrees = 140f;
        public float Damage = 10f; public DamageType Type = DamageType.Physical;
        public float Force = 3f, Poise = 10f, Weight = 0.3f;
        public float Cost, Generate, Cooldown;
        public float MoveLock = 1f;              // 1 = rooted during windup/active, 0 = free movement
        public float Lunge;                      // metres moved forward during active frames
        public float SelfDr, SelfDrTime, Chill, BurnDps, Vulnerable, Stun;

        public AbilityDef Clone() => (AbilityDef)MemberwiseClone();

        public HitSpec ToHit(float mult = 1f) => new HitSpec
        {
            BaseDamage = Damage * mult, Type = Type, Force = Force, PoiseDamage = Poise, Weight = Weight,
            ApplyChill = Chill, ApplyBurnDps = BurnDps
        };
    }

    /// <summary>
    /// Wind-up -> active -> recovery state machine with a 0.2 s input buffer.
    /// Pressing during recovery (after CancelFrom) or slightly before an attack ends chains into the next one: combos never drop.
    /// Hit detection happens exactly once, on the first Active frame (ActiveStarted).
    /// </summary>
    public sealed class AttackRunner
    {
        public const float BufferTime = 0.2f;
        public AttackPhase Phase { get; private set; } = AttackPhase.Idle;
        public AbilityDef Current { get; private set; }
        public float PhaseTime { get; private set; }
        public float Speed = 1f;
        public bool ActiveStarted { get; private set; }   // true for exactly one Tick
        public bool Finished { get; private set; }        // true for exactly one Tick
        AbilityDef _buffered; float _bufferAge;

        public bool Busy => Phase != AttackPhase.Idle;
        public bool CanCancel => Phase == AttackPhase.Recovery && Current != null && PhaseTime >= Current.Recovery / Speed * Current.CancelFrom;

        /// <summary>Request an attack. Starts now if idle or cancellable, else buffers it.</summary>
        public bool Request(AbilityDef a)
        {
            if (!Busy || CanCancel) { Start(a); return true; }
            _buffered = a; _bufferAge = 0f; return false;
        }

        public void Interrupt() { Phase = AttackPhase.Idle; Current = null; _buffered = null; PhaseTime = 0f; }

        void Start(AbilityDef a) { Current = a; Phase = AttackPhase.Windup; PhaseTime = 0f; _buffered = null; }

        public void Tick(float dt)
        {
            ActiveStarted = false; Finished = false;
            if (_buffered != null) { _bufferAge += dt; if (_bufferAge > BufferTime) _buffered = null; }
            if (Phase == AttackPhase.Idle) return;
            PhaseTime += dt;
            float s = Math.Max(0.1f, Speed);
            switch (Phase)
            {
                case AttackPhase.Windup:
                    if (PhaseTime >= Current.Windup / s) { Phase = AttackPhase.Active; PhaseTime = 0f; ActiveStarted = true; }
                    break;
                case AttackPhase.Active:
                    if (PhaseTime >= Current.Active / s) { Phase = AttackPhase.Recovery; PhaseTime = 0f; }
                    break;
                case AttackPhase.Recovery:
                    if (_buffered != null && CanCancel) { Finished = true; Start(_buffered); break; }
                    if (PhaseTime >= Current.Recovery / s)
                    {
                        Finished = true;
                        if (_buffered != null) Start(_buffered); else { Phase = AttackPhase.Idle; Current = null; }
                    }
                    break;
            }
        }
    }

    public sealed class Cooldowns
    {
        readonly Dictionary<string, float> _left = new Dictionary<string, float>();
        public bool Ready(string id) => !_left.TryGetValue(id, out var t) || t <= 0f;
        public float Left(string id) => _left.TryGetValue(id, out var t) ? Math.Max(0f, t) : 0f;
        public void Start(string id, float seconds, float cdr = 0f) { if (seconds > 0f) _left[id] = seconds * (1f - MathX.Clamp(cdr, 0f, 0.6f)); }
        public void Tick(float dt) { var keys = new List<string>(_left.Keys); foreach (var k in keys) _left[k] -= dt; }
    }

    /// <summary>Pure geometry for melee arcs on the ground plane (x,z). Unity layer passes positions in.</summary>
    public static class HitShapes
    {
        public static bool InArc(float ox, float oz, float fx, float fz, float tx, float tz, float range, float arcDeg, float targetRadius = 0.4f)
        {
            float dx = tx - ox, dz = tz - oz;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d > range + targetRadius) return false;
            if (d < 0.3f || arcDeg >= 360f) return true;
            float fl = (float)Math.Sqrt(fx * fx + fz * fz); if (fl < 1e-4f) return true;
            float cos = (dx * fx + dz * fz) / (d * fl);
            float half = arcDeg * 0.5f * (float)Math.PI / 180f;
            // widen by the target's radius so big enemies at the edge still get hit
            float pad = (float)Math.Atan2(targetRadius, d);
            return cos >= Math.Cos(Math.Min(Math.PI, half + pad));
        }
    }
}
