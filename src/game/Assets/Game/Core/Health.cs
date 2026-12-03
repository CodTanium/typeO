using System;

namespace TypeO.Core
{
    public enum HitReaction { None, Flinch, Stagger, Dead }

    /// <summary>Health + poise. Poise breaks -> stagger (long reaction, interrupts attacks), then refills.</summary>
    public sealed class HealthModel
    {
        public float Health { get; private set; }
        public float Poise { get; private set; }
        public bool Dead => Health <= 0f;
        public float InvulnerableTime;      // i-frames (dodge)
        public float StaggerTime { get; private set; }
        public const float StaggerDuration = 0.9f, PoiseRegenDelay = 2f;
        float _sincePoiseHit;
        readonly Stats _stats;

        public event Action<DamageResult, HitReaction> Damaged;
        public event Action Died;

        public HealthModel(Stats stats) { _stats = stats; Health = stats[StatId.MaxHealth]; Poise = stats[StatId.MaxPoise]; }

        public float Max => _stats[StatId.MaxHealth];
        public float Fraction => Max <= 0 ? 0 : Health / Max;
        public bool Staggered => StaggerTime > 0f;

        public HitReaction Apply(in DamageResult r)
        {
            if (Dead || InvulnerableTime > 0f) return HitReaction.None;
            Health = Math.Max(0f, Health - r.Amount);
            if (Dead) { Damaged?.Invoke(r, HitReaction.Dead); Died?.Invoke(); return HitReaction.Dead; }
            var reaction = HitReaction.Flinch;
            if (_stats[StatId.MaxPoise] > 0f && !Staggered)
            {
                Poise -= r.PoiseDamage; _sincePoiseHit = 0f;
                if (Poise <= 0f) { StaggerTime = StaggerDuration; Poise = _stats[StatId.MaxPoise]; reaction = HitReaction.Stagger; }
            }
            Damaged?.Invoke(r, reaction);
            return reaction;
        }

        public void Heal(float amount) { if (!Dead) Health = Math.Min(Max, Health + Math.Max(0f, amount)); }

        public void Tick(float dt)
        {
            if (Dead) return;
            if (InvulnerableTime > 0f) InvulnerableTime -= dt;
            if (StaggerTime > 0f) StaggerTime -= dt;
            _sincePoiseHit += dt;
            if (_sincePoiseHit > PoiseRegenDelay) Poise = Math.Min(_stats[StatId.MaxPoise], Poise + _stats[StatId.MaxPoise] * 0.5f * dt);
            float regen = _stats[StatId.HealthRegen];
            if (regen > 0f) Heal(regen * dt);
        }

        public void Revive(float fraction = 1f) { Health = Max * MathX.Clamp01(fraction); StaggerTime = 0f; }
    }
}
