using System;
using System.Collections.Generic;
using TypeO.Core;
using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// Anything that can be hit: player, enemy, boss. Wraps the Core rules (Stats, HealthModel, StatusSet) and
    /// turns a hit into feel: hit-stop, knockback impulse, flash, camera shake, damage number.
    /// Movement components (PlayerController / EnemyBrain) read Knockback and the reaction state.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Actor : MonoBehaviour
    {
        public static readonly List<Actor> All = new List<Actor>();
        public static Rng Rng = new Rng(12345);

        public Team Team = Team.Enemy;
        public float Radius = 0.45f;
        public string DisplayName = "";
        public Stats Stats { get; private set; }
        public HealthModel Health { get; private set; }
        public StatusSet Status { get; } = new StatusSet();
        public Vector3 Knockback;                 // m/s, decays; the mover applies it
        public float FlinchTime { get; private set; }
        public bool Alive => Health != null && !Health.Dead;
        public float XpValue;

        public event Action<Actor, DamageResult, HitReaction> OnHit;   // (attacker, result, reaction)
        public event Action<Actor> OnDeath;

        Renderer[] _renderers; MaterialPropertyBlock _mpb; float _flash;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), EmissionId = Shader.PropertyToID("_EmissionColor");
        Color _tint = Color.clear;

        public void Init(Stats stats)
        {
            Stats = stats;
            Health = new HealthModel(stats);
            Health.Died += () => OnDeath?.Invoke(this);
        }

        void Awake() { _mpb = new MaterialPropertyBlock(); if (Stats == null) Init(new Stats().Set(StatId.MaxHealth, 50f)); }
        // Start, not Awake: spawners add the body parts after AddComponent<Actor>(), so renderers exist only now
        void Start() => _renderers = GetComponentsInChildren<Renderer>();
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public void SetTint(Color c) { _tint = c; }

        /// <summary>Main entry for all damage. Returns the reaction (None if dodged / dead).</summary>
        public HitReaction TakeHit(in HitSpec spec, Actor attacker, Vector3 from)
        {
            if (!Alive) return HitReaction.None;
            var r = DamageCalc.Resolve(spec, attacker != null ? attacker.Stats : null, Stats, Status, Rng);
            var reaction = Health.Apply(r);
            if (reaction == HitReaction.None) return reaction;

            if (spec.ApplyChill > 0) Status.AddChill(spec.ApplyChill);
            if (spec.ApplyBurnDps > 0) Status.AddBurn(spec.ApplyBurnDps, 3f);
            if (spec.ApplyPoisonDps > 0) Status.AddPoison(spec.ApplyPoisonDps, 4f);

            // knockback away from the attacker on the ground plane; staggered/dead targets fly further
            var dir = transform.position - from; dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) dir = -transform.forward;
            float mult = reaction == HitReaction.Stagger ? 1.6f : reaction == HitReaction.Dead ? 2f : 1f;
            Knockback += dir.normalized * r.Force * mult;
            FlinchTime = reaction == HitReaction.Flinch ? 0.18f : 0f;
            _flash = 0.12f;

            HitStop.Trigger(DamageCalc.HitStop(r.Weight, r.Crit) * (reaction == HitReaction.Dead ? 1.3f : 1f));
            if (Team == Team.Player || r.Weight >= 0.7f || r.Crit) CameraRig.Shake(Team == Team.Player ? 0.35f : 0.2f + 0.3f * r.Weight);
            FloatingText.Spawn(transform.position + Vector3.up * 2f, r.Amount, r.Crit, Team == Team.Player);
            Particles.Hit(transform.position + Vector3.up * 1.1f - dir.normalized * Radius, dir, r.Weight, Team != Team.Neutral, r.Crit);
            if (Team != Team.Neutral)
                Sfx.Play(Team == Team.Player ? "hit_player" : r.Weight >= 0.7f || r.Crit ? "hit_heavy" : "hit_light", transform.position, 0.55f + 0.45f * r.Weight);
            OnHit?.Invoke(attacker, r, reaction);
            return reaction;
        }

        void Update()
        {
            if (Health == null) return;
            float dt = Time.deltaTime;
            Health.Tick(dt);
            var (fire, poison) = Status.Tick(dt);
            if (Alive && fire + poison > 0f)
                Health.Apply(new DamageResult { Amount = fire * (1f - Stats[StatId.ResistFire]) + poison * (1f - Stats[StatId.ResistPoison]) });
            if (Team == Team.Enemy && Alive) ImpactChain(dt);
            // knockback decays fast (ground friction): ~90% gone in 0.25 s
            Knockback = Vector3.Lerp(Knockback, Vector3.zero, 1f - Mathf.Exp(-9f * dt));
            if (FlinchTime > 0f) FlinchTime -= dt;
            UpdateFlash(dt);
        }

        // ---------------------------------------------------------------- layer 2: impact chain
        public const float ChainSpeed = 3f, SlamSpeed = 4f;
        public static int ChainHits, WallSlams;   // for the game test
        float _chainCd;

        /// <summary>
        /// A body flying from knockback hits whatever is in its way: other enemies take a share of the impulse (by mass)
        /// and a small hit; a wall stops it hard = "wall slam": damage by speed and a stagger. Builds on layer 1 knockback.
        /// </summary>
        static readonly RaycastHit[] _hits = new RaycastHit[16];
        /// <summary>
        /// Nearest real wall along a ray: static or kinematic geometry only. Actors (alive or dead), loose physics debris
        /// and loot are not walls, so a flying body is not stopped by a crate shard lying on the floor.
        /// </summary>
        public static bool WallAhead(Vector3 origin, Vector3 dir, float dist, out RaycastHit wall)
        {
            wall = default; float best = float.MaxValue;
            int n = Physics.RaycastNonAlloc(origin, dir, _hits, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = _hits[i].collider;
                if (_hits[i].distance >= best || c.GetComponentInParent<Actor>() != null) continue;
                if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue;
                if (c.GetComponentInParent<LootDrop>() != null) continue;
                best = _hits[i].distance; wall = _hits[i];
            }
            return best < float.MaxValue;
        }

        void ImpactChain(float dt)
        {
            if ((_chainCd -= dt) > 0f) return;
            float speed = Knockback.magnitude;
            if (speed < ChainSpeed) return;
            var dir = Knockback / speed;
            var pos = transform.position;
            foreach (var o in All)
            {
                if (o == this || o == null || !o.Alive || o.Team != Team.Enemy) continue;
                var d = o.transform.position - pos; d.y = 0f;
                if (d.magnitude > Radius + o.Radius + 0.15f || Vector3.Dot(d, dir) <= 0f) continue;
                float share = Stats[StatId.Mass] / (Stats[StatId.Mass] + o.Stats[StatId.Mass]);
                o.Knockback += dir * speed * share * 1.2f;
                Knockback *= 1f - share;
                o.TakeHit(new HitSpec { BaseDamage = speed * 0.8f, PoiseDamage = speed * 3f, Weight = 0.3f }, null, pos);
                ChainHits++; _chainCd = 0.25f;
                return;
            }
            if (speed >= SlamSpeed && WallAhead(pos + Vector3.up * 0.8f, dir, Radius + 0.35f, out var hit))
            {
                Knockback = Vector3.zero;
                TakeHit(new HitSpec { BaseDamage = speed * 2.5f, PoiseDamage = 999f, Weight = 0.8f }, null, pos + dir);
                Knockback = -dir * 0.5f;   // small bounce off the wall
                Fx.Ring(hit.point, 1.2f, new Color(1f, 0.9f, 0.6f, 0.6f));
                WallSlams++; _chainCd = 0.4f;
            }
        }

        void UpdateFlash(float dt)
        {
            if (_renderers == null) return;
            _flash = Mathf.Max(0f, _flash - dt);
            Color emis = _flash > 0f ? Color.white * 2.5f * (_flash / 0.12f)
                : Status.Frozen ? new Color(0.3f, 0.6f, 1f) : _tint;
            foreach (var r in _renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionId, emis);
                r.SetPropertyBlock(_mpb);
            }
        }

        /// <summary>All living actors of the other team inside an arc/circle (ground plane).</summary>
        public static List<Actor> Query(Vector3 origin, Vector3 forward, float range, float arcDeg, Team notTeam)
        {
            var list = new List<Actor>();
            foreach (var a in All)
            {
                if (a == null || !a.Alive || a.Team == notTeam) continue;
                var p = a.transform.position;
                if (Mathf.Abs(p.y - origin.y) > 3f) continue;
                if (HitShapes.InArc(origin.x, origin.z, forward.x, forward.z, p.x, p.z, range, arcDeg, a.Radius)) list.Add(a);
            }
            return list;
        }
    }
}
