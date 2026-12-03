using System.Collections.Generic;
using TypeO.Core;
using UnityEngine;
using UnityEngine.AI;

namespace TypeO
{
    /// <summary>
    /// Enemy AI (guide Part 9.4): idle/patrol -> detect -> chase -> attack (telegraphed) -> recover, ranged keep distance,
    /// at most 3 melee attackers at once (attack tokens) so crowds circle instead of stacking, stagger on poise break,
    /// knockback through NavMeshAgent.Move so enemies never leave the mesh. Elites add affix behaviour; bosses add phases.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Actor))]
    public sealed class EnemyBrain : MonoBehaviour
    {
        public string EnemyId = "husk";
        public EliteAffix[] Affixes = new EliteAffix[0];
        public Vector3[] PatrolPoints = new Vector3[0];
        public Transform Body;
        public CharacterVisual Visual;

        public EnemyDef Def { get; private set; }
        public AiState State { get; private set; } = AiState.Idle;
        public Actor Actor { get; private set; }
        public int BossPhase { get; private set; } = 1;
        public int Tier = 1;
        public bool IsElite => Affixes != null && Affixes.Length > 0;
        public bool IsBoss => Def != null && Def.Role == EnemyRole.Boss;
        public static event System.Action<EnemyBrain, int> BossPhaseChanged;
        public static event System.Action<EnemyBrain> Killed;

        NavMeshAgent _agent; Actor _target;
        float _stateTime, _attackCd, _repath, _summonCd = 6f, _trailCd, _strafeSign = 1f;
        int _patrolIdx; bool _hasToken;
        Telegraph _tele; Vector3 _telePos, _teleFwd; float _teleRadius, _teleArc; string _attackKind = "swing";
        static readonly HashSet<EnemyBrain> Tokens = new HashSet<EnemyBrain>();
        const int MaxMeleeTokens = 3;

        void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            Actor = GetComponent<Actor>();
        }

        void Start()
        {
            Def = EnemyDef.Defaults.TryGetValue(EnemyId, out var d) ? d : EnemyDef.Defaults["husk"];
            var stats = Def.ToStats();
            Elites.ApplyAll(stats, Affixes);
            if (Tier > 1)   // world tiers: +60% health, +35% damage, +25% xp per tier above 1
            {
                stats.Add(new StatMod(StatId.MaxHealth, 0f, 0.6f * (Tier - 1), "tier"));
                stats.Add(new StatMod(StatId.Damage, 0.35f * (Tier - 1), 0f, "tier"));
            }
            Actor.Init(stats);
            Actor.Team = Team.Enemy; Actor.DisplayName = IsElite ? $"{Def.Name} ({string.Join(", ", Affixes)})" : Def.Name;
            Actor.XpValue = Def.Xp * (IsElite ? 3f : 1f) * (1f + 0.25f * (Tier - 1));
            Actor.Radius = Def.Role == EnemyRole.Boss ? 1.4f : Def.Role == EnemyRole.Brute ? 0.8f : 0.45f;
            if (IsElite) Actor.SetTint(EliteColor(Affixes[0]) * 1.5f);
            Actor.OnHit += OnHit;
            Actor.OnDeath += OnDeath;
            _agent.speed = stats[StatId.MoveSpeed];
            _agent.acceleration = 30f; _agent.angularSpeed = 720f;
            _agent.stoppingDistance = Def.KeepDistance > 0 ? Def.KeepDistance : Def.AttackRange * 0.8f;
            _agent.radius = Actor.Radius;
            _agent.avoidancePriority = Def.Role == EnemyRole.Boss ? 10 : Def.Role == EnemyRole.Brute ? 30 : 50 + Random.Range(0, 20);
            _attackCd = Random.Range(0.2f, 1f);
            _strafeSign = Random.value < 0.5f ? -1f : 1f;
            if (PatrolPoints.Length > 0) State = AiState.Patrol;
        }

        static Color EliteColor(EliteAffix a) => a switch
        {
            EliteAffix.Swift => new Color(0.2f, 0.9f, 1f), EliteAffix.Brutal => new Color(1f, 0.2f, 0.1f),
            EliteAffix.Warded => new Color(0.9f, 0.9f, 0.3f), EliteAffix.MoltenTrail => new Color(1f, 0.45f, 0f),
            EliteAffix.Summoner => new Color(0.6f, 0.2f, 1f), _ => new Color(0.6f, 0f, 0.2f)
        };

        void OnHit(Actor attacker, DamageResult r, HitReaction reaction)
        {
            if (_target == null && attacker != null) _target = attacker;   // aggro on hit
            if (reaction == HitReaction.Stagger) { Enter(AiState.Stagger); Visual?.Hit(); }
            else if (reaction == HitReaction.Flinch && State != AiState.Windup && Def.Role != EnemyRole.Boss) Visual?.Hit();   // flinch on every hit, but never cancels a telegraphed attack
            if (IsBoss)
            {
                int p = BossPhases.PhaseFor(Actor.Health.Fraction);
                if (p != BossPhase)
                {
                    BossPhase = p;
                    Actor.Stats.Add(new StatMod(StatId.AttackSpeed, 0f, 0.2f, "phase"));
                    Actor.Stats.Add(new StatMod(StatId.MoveSpeed, 0f, 0.15f, "phase"));
                    Actor.Health.InvulnerableTime = 1.2f;   // roar: short break the player can read
                    CameraRig.Shake(0.7f);
                    Sfx.Play("boss_phase", transform.position, 1f, 0.6f);
                    Fx.Ring(transform.position, 6f, new Color(1f, 0.3f, 0.1f));
                    Enter(AiState.Recover); _stateTime = -0.8f;
                    BossPhaseChanged?.Invoke(this, p);
                }
            }
        }

        void OnDeath(Actor a)
        {
            Enter(AiState.Dead);
            Visual?.Dead(true);
            // layer 2 death physics: the killing blow throws the body (lighter = further), then gravity + ground friction
            _deathVel = Actor.Knockback * 1.3f + Vector3.up * Mathf.Clamp(Actor.Knockback.magnitude * 0.5f, 1.5f, 6f);
            _groundY = transform.position.y;   // the killing blow's knockback arrives after this event: DeathAnim picks it up
            ReleaseToken();
            if (_tele != null) _tele.Cancel();
            if (_agent.isOnNavMesh) _agent.isStopped = true;
            _agent.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            LootDrop.Spawn(transform.position, IsBoss, IsElite);
            Killed?.Invoke(this);
            Destroy(gameObject, 4f);
        }

        void Enter(AiState s) { if (State == AiState.Dead) return; State = s; _stateTime = 0f; if (s != AiState.Windup && _tele != null) { _tele.Cancel(); _tele = null; } }

        void Update()
        {
            float dt = Time.deltaTime;
            if (State == AiState.Dead) { DeathAnim(dt); return; }
            _stateTime += dt; _attackCd -= dt; _repath -= dt;
            if (_agent.isOnNavMesh) _agent.speed = Actor.Stats[StatId.MoveSpeed] * Actor.Status.MoveFactor;

            if (Actor.Knockback.sqrMagnitude > 0.01f && _agent.isOnNavMesh) _agent.Move(Actor.Knockback * dt);   // stays on the navmesh
            if (Actor.Status.CannotAct) { Stop(); if (_tele != null) { _tele.Cancel(); _tele = null; State = AiState.Recover; } return; }

            Affixes_Tick(dt);
            if (_target == null || !_target.Alive) _target = FindTarget();

            switch (State)
            {
                case AiState.Idle: Stop(); if (_target != null) Enter(AiState.Chase); break;
                case AiState.Patrol: Patrol(); if (_target != null) Enter(AiState.Chase); break;
                case AiState.Chase: Chase(); break;
                case AiState.Reposition: Reposition(); break;
                case AiState.Windup: Windup(); break;
                case AiState.Recover:
                    Stop();
                    if (_stateTime >= Def.Recovery / Actor.Stats[StatId.AttackSpeed]) { ReleaseToken(); Enter(AiState.Chase); }
                    break;
                case AiState.Stagger:
                    Stop(); ReleaseToken();
                    if (!Actor.Health.Staggered) Enter(AiState.Chase);
                    break;
            }
            AnimateBody(dt);
        }

        Actor FindTarget()
        {
            var p = PlayerController.Instance;
            if (p == null || !p.Actor.Alive) return null;
            float d = Vector3.Distance(p.transform.position, transform.position);
            if (d > Def.SightRange) return null;
            // line of sight: walls block detection (not for bosses, they own the arena)
            if (!IsBoss && Physics.Linecast(transform.position + Vector3.up, p.transform.position + Vector3.up, out var hit, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<Actor>() == null) return null;
            return p.Actor;
        }

        void Patrol()
        {
            if (PatrolPoints.Length == 0 || !_agent.isOnNavMesh) return;
            _agent.isStopped = false; _agent.speed *= 0.45f;
            if (!_agent.pathPending && _agent.remainingDistance < 0.5f) { _patrolIdx = (_patrolIdx + 1) % PatrolPoints.Length; _agent.SetDestination(PatrolPoints[_patrolIdx]); }
        }

        void Chase()
        {
            if (_target == null) { Enter(PatrolPoints.Length > 0 ? AiState.Patrol : AiState.Idle); return; }
            var tp = _target.transform.position;
            float dist = Flat(tp - transform.position).magnitude - _target.Radius;
            bool ranged = Def.KeepDistance > 0f;

            if (ranged && dist < Def.KeepDistance * 0.6f) { Enter(AiState.Reposition); return; }
            bool inRange = dist <= Def.AttackRange;
            if (inRange && _attackCd <= 0f && (ranged || IsBoss || TryTakeToken())) { BeginAttack(); return; }

            if (!_agent.isOnNavMesh) return;
            _agent.isStopped = false;
            if (inRange && !ranged && !IsBoss && !_hasToken)
            {
                // no token: circle at the edge instead of pushing into the player (readable crowds)
                var side = Vector3.Cross(Vector3.up, Flat(transform.position - tp).normalized) * _strafeSign;
                if (_repath <= 0f) { _agent.SetDestination(tp + Flat(transform.position - tp).normalized * (Def.AttackRange + 1.2f) + side * 1.5f); _repath = 0.5f; }
                return;
            }
            if (_repath <= 0f) { _agent.SetDestination(tp); _repath = 0.2f; }
            if (ranged && inRange) { Stop(); Face(tp, Time.deltaTime); }
        }

        void Reposition()
        {
            if (_target == null || !_agent.isOnNavMesh) { Enter(AiState.Chase); return; }
            var away = Flat(transform.position - _target.transform.position).normalized;
            var dest = transform.position + away * 4f + Vector3.Cross(Vector3.up, away) * _strafeSign * 2f;
            if (NavMesh.SamplePosition(dest, out var hit, 3f, NavMesh.AllAreas)) { _agent.isStopped = false; _agent.SetDestination(hit.position); }
            if (_stateTime > 1.2f) Enter(AiState.Chase);
        }

        bool TryTakeToken()
        {
            if (_hasToken) return true;
            Tokens.RemoveWhere(b => b == null || b.State == AiState.Dead);
            if (Def.Role == EnemyRole.Brute || Tokens.Count < MaxMeleeTokens) { Tokens.Add(this); _hasToken = true; }
            return _hasToken;
        }
        void ReleaseToken() { if (_hasToken) { Tokens.Remove(this); _hasToken = false; } }

        void BeginAttack()
        {
            Stop();
            var tp = _target.transform.position;
            Face(tp, 1f);
            _teleFwd = Flat(tp - transform.position).normalized;
            if (_teleFwd.sqrMagnitude < 0.01f) _teleFwd = transform.forward;
            float windup = Def.Windup / Actor.Stats[StatId.AttackSpeed];
            _attackKind = "swing"; _telePos = transform.position; _teleRadius = Def.AttackRange + 0.4f; _teleArc = 110f;
            if (Def.KeepDistance > 0f) { _attackKind = "shoot"; _teleRadius = 0f; }
            else if (Def.Role == EnemyRole.Brute) { _teleArc = 70f; _teleRadius = Def.AttackRange + 0.8f; }
            else if (IsBoss) PickBossAttack(tp, ref windup);
            if (_teleRadius > 0f && (Def.Role != EnemyRole.Swarm)) _tele = Telegraph.Show(_telePos, _teleFwd, _teleRadius, _teleArc, windup);
            if (Visual != null) { if (Def.Role == EnemyRole.Brute || IsBoss) Visual.Heavy(windup); else if (_attackKind == "shoot") Visual.Shout(windup); else Visual.Attack(9f, windup); }
            Enter(AiState.Windup);
            _stateTime = 0f; _windupTime = windup;
        }
        float _windupTime;

        void PickBossAttack(Vector3 tp, ref float windup)
        {
            float r = Random.value;
            if (BossPhase >= 2 && _summonCd <= 0f) { _attackKind = "summon"; _teleRadius = 0f; windup = 0.8f; _summonCd = 12f; return; }
            if (BossPhase >= 3 && r < 0.3f) { _attackKind = "nova"; _telePos = transform.position; _teleRadius = 7f; _teleArc = 360f; windup = 1.4f; return; }
            if (r < 0.5f) { _attackKind = "slam"; _telePos = tp; _teleRadius = 3.2f; _teleArc = 360f; windup = 1.0f / Actor.Stats[StatId.AttackSpeed]; return; }
            _attackKind = "sweep"; _telePos = transform.position; _teleRadius = 5.5f; _teleArc = 160f;
        }

        void Windup()
        {
            if (_stateTime < _windupTime) { if (_attackKind == "shoot" && _target != null) Face(_target.transform.position, Time.deltaTime); return; }
            _tele = null;
            var hit = new HitSpec { BaseDamage = Def.Damage, Type = DamageType.Physical, Force = Def.Force, PoiseDamage = Def.Damage, Weight = IsBoss ? 1f : Def.Role == EnemyRole.Brute ? 0.8f : 0.3f };
            if (Affixes != null && System.Array.IndexOf(Affixes, EliteAffix.Brutal) >= 0) hit.BaseDamage *= 1.6f;
            if (Def.HitType != DamageType.Physical) { hit.Type = Def.HitType; hit.ApplyChill = Def.HitChill; hit.ApplyBurnDps = Def.HitBurnDps; hit.ApplyPoisonDps = Def.HitPoisonDps; }
            switch (_attackKind)
            {
                case "shoot":
                    if (_target != null) Projectile.Fire(transform.position + Vector3.up * 1.2f + transform.forward * 0.6f, Flat(_target.transform.position - transform.position).normalized, 16f, hit, Actor);
                    break;
                case "summon":
                    for (int i = 0; i < 3; i++) Spawner.SpawnEnemy("thrall", transform.position + Quaternion.Euler(0, i * 120f, 0) * Vector3.forward * 3f, null);
                    CameraRig.Shake(0.3f);
                    break;
                case "nova": hit.Type = DamageType.Fire; hit.ApplyBurnDps = 6f; DealArea(hit, _telePos, _teleFwd, _teleRadius, 360f); break;
                default: DealArea(hit, _telePos, _teleFwd, _teleRadius, _teleArc); break;
            }
            _attackCd = Def.AttackCooldown * Random.Range(0.85f, 1.2f) / Actor.Stats[StatId.AttackSpeed];
            Enter(AiState.Recover);
        }

        void DealArea(HitSpec hit, Vector3 pos, Vector3 fwd, float radius, float arc)
        {
            foreach (var t in Actor.Query(pos, fwd, radius, arc, Team.Enemy))
                if (t.Team == Team.Player) t.TakeHit(hit, Actor, pos);
            if (radius >= 3f) { Fx.Ring(pos, radius, new Color(1f, 0.4f, 0.1f)); CameraRig.Shake(0.25f); }
        }

        void Affixes_Tick(float dt)
        {
            if (IsBoss) _summonCd -= dt;
            if (Affixes == null) return;
            foreach (var a in Affixes)
            {
                if (a == EliteAffix.MoltenTrail && (_trailCd -= dt) <= 0f) { Hazard.Fire(transform.position, 1.4f, 5f, 8f); _trailCd = 0.9f; }
                if (a == EliteAffix.Summoner && (_summonCd -= dt) <= 0f && _target != null)
                { for (int i = 0; i < 2; i++) Spawner.SpawnEnemy("thrall", transform.position + Random.insideUnitSphere.WithY(0f) * 2.5f, null); _summonCd = 9f; }
            }
        }

        void Stop() { if (_agent.isOnNavMesh) { _agent.isStopped = true; _agent.velocity = Vector3.zero; } }
        void Face(Vector3 p, float t)
        {
            var d = Flat(p - transform.position);
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 720f * Mathf.Max(t, 0.016f));
        }
        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        void AnimateBody(float dt)
        {
            if (Visual != null) { Visual.Speed(_agent.enabled ? _agent.velocity.magnitude : 0f); return; }   // the Animator shows it
            if (Body == null) return;
            float lean = State == AiState.Windup ? -15f * Mathf.Clamp01(_stateTime / Mathf.Max(0.01f, _windupTime))
                : State == AiState.Recover && _stateTime < 0.15f ? 25f : State == AiState.Stagger ? -25f : Actor.FlinchTime > 0f ? -10f : 0f;
            Body.localRotation = Quaternion.Slerp(Body.localRotation, Quaternion.Euler(lean, 0f, 0f), 1f - Mathf.Exp(-20f * dt));
        }

        float _deathT, _groundY;
        Vector3 _deathVel;
        public float DeathTravel { get; private set; }   // for the game test
        void DeathAnim(float dt)
        {
            _deathT += dt;
            if (Body != null && Visual == null) Body.localRotation = Quaternion.Slerp(Body.localRotation, Quaternion.Euler(-85f, 0f, 0f), 1f - Mathf.Exp(-8f * dt));
            var p = transform.position;
            if (Actor.Knockback.sqrMagnitude > 0.01f)
            {
                var kb = Actor.Knockback; Actor.Knockback = Vector3.zero;
                _deathVel += kb * 1.3f; _deathVel.y = Mathf.Max(_deathVel.y, Mathf.Clamp(kb.magnitude * 0.5f, 1.5f, 6f));
            }
            if (_deathT < 2f)
            {
                _deathVel.y -= 22f * dt;
                var step = _deathVel * dt;
                // do not fly through walls: stop horizontal travel at the first wall
                var flat = new Vector3(step.x, 0f, step.z);
                if (flat.sqrMagnitude > 1e-6f && Actor.WallAhead(p + Vector3.up * 0.6f, flat.normalized, flat.magnitude + 0.3f, out _))
                { step.x = 0f; step.z = 0f; _deathVel.x = 0f; _deathVel.z = 0f; }
                p += step;
                if (p.y <= _groundY) { p.y = _groundY; _deathVel.y = 0f; _deathVel.x *= 1f - Mathf.Clamp01(8f * dt); _deathVel.z *= 1f - Mathf.Clamp01(8f * dt); }
                DeathTravel += flat.magnitude;
            }
            else p += Vector3.down * 0.5f * dt;   // sink away
            transform.position = p;
        }

        void OnDestroy() => Tokens.Remove(this);
    }
}
