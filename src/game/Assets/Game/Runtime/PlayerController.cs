using System.Collections.Generic;
using TypeO.Core;
using UnityEngine;
using UnityEngine.AI;

namespace TypeO
{
    /// <summary>
    /// The Warden. Movement has weight (acceleration, turn rate, exact stop), click-to-move follows NavMesh paths,
    /// WASD/stick moves camera-relative. Attacks: wind-up/active/recovery with lunge, buffered combos, dodge with i-frames.
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(Actor))]
    public sealed class PlayerController : MonoBehaviour
    {
        [Header("Movement feel")]
        public float Acceleration = 45f, Deceleration = 60f, TurnSpeed = 1080f, Gravity = 25f, StopDistance = 0.15f;
        [Header("Refs")] public Transform Body;   // visual child: leans on wind-up, squashes on impact (capsule only)
        public CharacterVisual Visual;            // animated model, when built (then the Animator replaces the lean)
        float _lastSwing = -9f; bool _wasStaggered, _wasDodging;

        public static PlayerController Instance { get; private set; }
        public GameInput Input { get; private set; }
        public Actor Actor { get; private set; }
        public ResourcePool Fury { get; private set; }
        public Progression Progress { get; } = new Progression();
        public readonly Cooldowns Cooldowns = new Cooldowns();
        public readonly AttackRunner Runner = new AttackRunner();
        public AbilityDef Cleave, Sunder, Leap, Shout;
        public Inventory Inventory { get; private set; }
        public readonly PotionBelt Potions = new PotionBelt();
        public SkillTree Tree { get; private set; }
        static bool IsLeap(AbilityDef a) => a != null && a.Shape == AbilityShape.Leap;

        /// <summary>Snapshot for saving / carrying the character into another scene.</summary>
        public SaveData ToSave(string map)
        {
            var d = new SaveData { Level = Progress.Level, Xp = Progress.Xp, SkillPoints = Progress.SkillPoints, Gold = Inventory.Gold,
                                   Materials = Inventory.Materials, HealthFraction = Mathf.Max(0.1f, Actor.Health.Fraction), Map = map };
            d.Bag.AddRange(Inventory.Bag); d.Equipped.AddRange(Inventory.Equipped.Values);
            foreach (var kv in Tree.Ranks) d.Tree[kv.Key] = kv.Value;
            if (QuestBook.Log != null) d.Quests = QuestBook.Log.Snapshot();
            return d;
        }

        public void ApplySave(SaveData d)
        {
            Progress.Restore(d.Level, d.Xp, d.SkillPoints);
            foreach (var slot in new System.Collections.Generic.List<ItemSlot>(Inventory.Equipped.Keys)) Actor.Stats.RemoveSource("equip:" + slot);
            Inventory.Equipped.Clear(); Inventory.Bag.Clear();
            Inventory.Gold = d.Gold; Inventory.Materials = d.Materials;
            foreach (var it in d.Equipped) Inventory.Equip(it);
            foreach (var it in d.Bag) Inventory.Add(it);
            Tree.Ranks.Clear(); foreach (var kv in d.Tree) Tree.Ranks[kv.Key] = kv.Value; Tree.Reapply();
            Actor.Health.Revive(d.HealthFraction);
            if (d.Quests.Count > 0) { if (QuestBook.Log != null) QuestBook.Log.Restore(d.Quests); else QuestBook.Pending = d.Quests; }
        }
        public AbilityDef[] Bar => new[] { Cleave, Sunder, Leap, Shout };
        public Vector3 PlanarVelocity => _vel;
        public bool Dodging => _dodgeLeft > 0f;
        public int HitsLanded { get; private set; }
        public int Kills { get; private set; }

        CharacterController _cc; Camera _cam;
        Vector3 _vel, _face = Vector3.forward, _moveTarget, _leapFrom, _leapTo, _dodgeDir;
        bool _hasTarget, _leapLanded; float _vy, _dodgeLeft;
        Actor _attackTarget;
        AbilityDef _pending; Vector3 _pendingAim; float _pendingAge, _stepDist;
        readonly List<Vector3> _corners = new List<Vector3>(); int _corner;
        NavMeshPath _path;
        int _groundMask;

        void Awake()
        {
            Instance = this;
            _cc = GetComponent<CharacterController>();
            Actor = GetComponent<Actor>();
            Actor.Team = Team.Player; Actor.DisplayName = "Warden";
            Actor.Init(WardenKit.BaseStats());
            Fury = new ResourcePool(100f, 0f, 6f, 4f);
            Inventory = new Inventory(Actor.Stats, 30);
            Tree = new SkillTree(Actor.Stats, SkillTree.WardenTree());
            Cleave = GameData.Ability("cleave", WardenKit.Cleave); Sunder = GameData.Ability("sunder", WardenKit.Sunder);
            Leap = GameData.Ability("leap", WardenKit.LeapStrike); Shout = GameData.Ability("shout", WardenKit.IronShout);
            Input = new GameInput();
            _path = new NavMeshPath();
            _groundMask = LayerMask.GetMask("Default", "Ground");
            Actor.OnDeath += _ => { Runner.Interrupt(); _hasTarget = false; };
        }

        void OnDestroy() { Input?.Dispose(); if (Instance == this) Instance = null; }

        void Update()
        {
            float dt = Time.deltaTime;
            if (PauseMenu.Open) { Input.ClearSim(); return; }   // clicks on the menu must not move the hero
            if (_cam == null) _cam = Camera.main;
            Cooldowns.Tick(dt); Fury.Tick(dt); Potions.Tick(dt);
            if (Input.Potion.WasPressedThisFrame() && Potions.TryDrink(Actor.Health)) { Visual?.Potion(); Fx.Ring(transform.position, 1.5f, new Color(0.9f, 0.1f, 0.1f, 0.6f)); Sfx.Play("potion", transform.position); }
            Runner.Speed = Actor.Stats[StatId.AttackSpeed];

            if (!Actor.Alive) { ApplyMotion(Vector3.zero, dt); Input.ClearSim(); return; }

            bool cannotAct = Actor.Status.CannotAct || Actor.Health.Staggered;
            if (cannotAct && Runner.Busy) Runner.Interrupt();

            if (!cannotAct) ReadCommands();
            if (_pending != null)
            {
                _pendingAge += dt;
                if (_pendingAge > AttackRunner.BufferTime || cannotAct) _pending = null;
                else if (!Runner.Busy || Runner.CanCancel) { var p = _pending; _pending = null; TryAbility(p, _pendingAim); }
            }
            bool wasActive = Runner.Phase == AttackPhase.Active;
            Runner.Tick(dt);
            if (Runner.ActiveStarted) OnActive(Runner.Current);
            if (wasActive && Runner.Phase != AttackPhase.Active && IsLeap(Runner.Current) && !_leapLanded) LandLeap();

            Vector3 desired = cannotAct ? Vector3.zero : DesiredVelocity(dt);
            ApplyMotion(desired, dt);
            AnimateBody(dt);
            Input.ClearSim();
        }

        // ---------------------------------------------------------------- commands
        void ReadCommands()
        {
            Vector3 cursor = transform.position + _face * 3f;
            bool hasCursor = Input.CursorGround(_cam, transform.position.y, out var cp, _groundMask);
            if (hasCursor) cursor = cp;
            if (Input.SimMoveTarget.HasValue) { SetMoveTarget(Input.SimMoveTarget.Value); Input.SimMoveTarget = null; }

            if (Input.DodgeDown && Cooldowns.Ready("dodge")) { StartDodge(cursor); return; }
            if (Dodging) return;

            int skill = Input.SkillDown;
            if (skill == 1) TryAbility(Leap, cursor);
            else if (skill == 2) TryAbility(Shout, cursor);
            if (Input.SecondaryDown) TryAbility(Sunder, cursor);

            if (Input.PrimaryHeld && Input.MoveVector.sqrMagnitude < 0.01f && (!Hud.PanelOpen || Input.SimPrimary))
            {
                var enemy = EnemyUnderCursor(cursor);
                if (enemy != null || Input.SimPrimary) { _attackTarget = enemy; _hasTarget = false; }
                else if (Input.PrimaryDown || !Runner.Busy) { _attackTarget = null; if (hasCursor) SetMoveTarget(cursor); }
            }
            // attack-move: walk to the clicked enemy, swing when in reach (held button keeps swinging)
            if (_attackTarget != null)
            {
                if (!_attackTarget.Alive) _attackTarget = null;
                else
                {
                    var to = _attackTarget.transform.position - transform.position; to.y = 0f;
                    if (to.magnitude <= Cleave.Range + _attackTarget.Radius - 0.2f)
                    {
                        _hasTarget = false;
                        if (Input.PrimaryHeld || Input.PrimaryDown) TryAbility(Cleave, _attackTarget.transform.position);
                        if (!Input.PrimaryHeld) _attackTarget = null;
                    }
                    else SetMoveTarget(_attackTarget.transform.position);
                }
            }
            else if (Input.SimPrimary) TryAbility(Cleave, cursor);
        }

        Actor EnemyUnderCursor(Vector3 cursor)
        {
            Actor best = null; float bestD = 1.2f;
            foreach (var a in Actor.All)
            {
                if (a == null || !a.Alive || a.Team == Team.Player) continue;
                var d = a.transform.position - cursor; d.y = 0f;
                float m = d.magnitude - a.Radius;
                if (m < bestD) { bestD = m; best = a; }
            }
            return best;
        }

        public bool TryAbility(AbilityDef a, Vector3 aimPoint)
        {
            if (Dodging || !Cooldowns.Ready(a.Id)) return false;
            // busy: buffer it here (not in the runner) so cost, cooldown and facing are applied when it really starts
            if (Runner.Busy && !Runner.CanCancel) { _pending = a; _pendingAim = aimPoint; _pendingAge = 0f; return false; }
            a = Tree != null ? Tree.Modify(a) : a;   // skill-tree upgrades (damage, cooldown, cost)
            if (a.Cost > 0f && !Fury.TrySpend(a.Cost)) return false;
            Runner.Request(a);
            if (Runner.Current != a) return false;
            Cooldowns.Start(a.Id, a.Cooldown, Actor.Stats[StatId.CooldownReduction]);
            if (Visual != null)
            {
                float hitAt = (a.Windup + (a.Shape == AbilityShape.Leap ? a.Active : 0f)) / Mathf.Max(0.1f, Actor.Stats[StatId.AttackSpeed]);   // when the hit lands
                switch (a.Id)
                {
                    case "cleave": Visual.Attack(Time.time - _lastSwing, hitAt); _lastSwing = Time.time; break;
                    case "sunder": Visual.Heavy(hitAt); break;
                    case "leap": Visual.Leap(hitAt); break;
                    case "shout": Visual.Shout(hitAt); break;
                }
            }
            var dir = aimPoint - transform.position; dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f) { _face = dir.normalized; transform.rotation = Quaternion.LookRotation(_face); }   // snap: responsiveness
            _hasTarget = false;
            if (a.Shape == AbilityShape.Leap)
            {
                _leapFrom = transform.position;
                var off = Vector3.ClampMagnitude(dir, a.Range);
                _leapTo = transform.position + off;
                if (NavMesh.SamplePosition(_leapTo, out var hit, 2f, NavMesh.AllAreas)) _leapTo = hit.position;
                _leapLanded = false;
            }
            return true;
        }

        void OnActive(AbilityDef a)
        {
            if (a.Shape == AbilityShape.Self)
            {
                if (a.SelfDr > 0f) Actor.Status.AddDamageReduction(a.SelfDr, a.SelfDrTime);
                CameraRig.Shake(0.15f);
                return;
            }
            if (a.Shape == AbilityShape.Leap) { Actor.Health.InvulnerableTime = Mathf.Max(Actor.Health.InvulnerableTime, a.Active); return; }
            HitArea(a, transform.position, _face, a.Range, a.ArcDegrees);
        }

        void LandLeap()
        {
            _leapLanded = true;
            var lp = Runner.Current != null && Runner.Current.Id == "leap" ? Runner.Current : Leap;
            HitArea(lp, transform.position, _face, lp.Radius, 360f);
            CameraRig.Shake(0.5f); Particles.Puff(transform.position, 3f);
            Fx.Ring(transform.position, lp.Radius, new Color(1f, 0.6f, 0.2f));
        }

        void HitArea(AbilityDef a, Vector3 origin, Vector3 fwd, float range, float arc)
        {
            var targets = Actor.Query(origin, fwd, range, arc, Team.Player);
            foreach (var t in targets)
            {
                var reaction = t.TakeHit(a.ToHit(), Actor, origin);
                if (reaction == HitReaction.None) continue;
                HitsLanded++;
                if (a.Vulnerable > 0f) t.Status.AddVulnerable(a.Vulnerable);
                if (a.Stun > 0f) t.Status.AddStun(a.Stun);
                if (reaction == HitReaction.Dead)
                {
                    Kills++; Progress.AddXp(t.XpValue);
                    if (t.Team == Team.Enemy && Random.value < 0.12f) { Potions.Refill(); Hud.Toast("Potion refilled"); }
                }
            }
            if (targets.Count > 0 && a.Generate > 0f) Fury.Gain(a.Generate, 1f + Actor.Stats[StatId.ResourceGen]);
            if (targets.Count > 0) CameraRig.Kick(fwd, 0.12f + 0.3f * a.Weight);   // layer 2: the view moves with the blow
            Fx.Slash(origin, fwd, range, arc, a.Weight);
            Sfx.Play("swing", origin, 0.45f, a.Weight >= 0.7f ? 0.8f : 1f);
        }

        void StartDodge(Vector3 cursor)
        {
            Runner.Interrupt();   // dodge cancels everything: the player is never locked in
            var mv = CameraRelative(Input.MoveVector);
            _dodgeDir = mv.sqrMagnitude > 0.01f ? mv.normalized : (cursor - transform.position).WithY(0f).normalized;
            if (_dodgeDir.sqrMagnitude < 0.01f) _dodgeDir = _face;
            _dodgeLeft = WardenKit.DodgeTime;
            Actor.Health.InvulnerableTime = WardenKit.DodgeIFrames;
            Cooldowns.Start("dodge", WardenKit.DodgeCooldown);
            Visual?.Dodge(WardenKit.DodgeTime);
            _face = _dodgeDir; _hasTarget = false; _attackTarget = null;
        }

        public void SetMoveTarget(Vector3 p)
        {
            _moveTarget = p; _hasTarget = true; _corners.Clear(); _corner = 0;
            if (NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas) &&
                NavMesh.CalculatePath(transform.position, hit.position, NavMesh.AllAreas, _path) && _path.status != NavMeshPathStatus.PathInvalid)
            { _corners.AddRange(_path.corners); _corner = _corners.Count > 1 ? 1 : 0; }
            else _corners.Add(p);   // no navmesh (editor test scene): walk straight, CharacterController still collides
        }

        // ---------------------------------------------------------------- movement
        Vector3 CameraRelative(Vector2 v)
        {
            if (v.sqrMagnitude < 0.0001f) return Vector3.zero;
            var cf = _cam != null ? _cam.transform.forward : Vector3.forward; cf.y = 0f; cf.Normalize();
            var cr = new Vector3(cf.z, 0f, -cf.x);
            return cr * v.x + cf * v.y;
        }

        Vector3 DesiredVelocity(float dt)
        {
            float speed = Actor.Stats[StatId.MoveSpeed] * Actor.Status.MoveFactor;
            if (Dodging)
            {
                _dodgeLeft -= dt;
                return _dodgeDir * (WardenKit.DodgeDistance / WardenKit.DodgeTime);
            }
            if (Runner.Busy && Runner.Current != null)
            {
                var a = Runner.Current;
                if (a.Shape == AbilityShape.Leap) return Vector3.zero;   // position driven in ApplyMotion
                if (Runner.Phase == AttackPhase.Active && a.Lunge > 0f) return _face * (a.Lunge / Mathf.Max(0.02f, a.Active));
                float free = Runner.Phase == AttackPhase.Recovery ? 0.5f : 1f - a.MoveLock;
                var mv = CameraRelative(Input.MoveVector);
                return mv * speed * free;
            }
            var wasd = CameraRelative(Input.MoveVector);
            if (wasd.sqrMagnitude > 0.01f) { _hasTarget = false; _attackTarget = null; return wasd * speed; }
            if (_hasTarget && _corners.Count > 0)
            {
                var c = _corners[Mathf.Min(_corner, _corners.Count - 1)];
                var to = c - transform.position; to.y = 0f;
                bool last = _corner >= _corners.Count - 1;
                if (to.magnitude < (last ? StopDistance : 0.4f)) { if (last) { _hasTarget = false; return Vector3.zero; } _corner++; return DesiredVelocity(0f); }
                // arrive: slow down inside the braking distance so the stop is exact (no overshoot, no jitter)
                float brake = speed * speed / (2f * Deceleration);
                float s = last && to.magnitude < brake ? Mathf.Lerp(0.2f, 1f, to.magnitude / brake) * speed : speed;
                return to.normalized * s;
            }
            return Vector3.zero;
        }

        void ApplyMotion(Vector3 desired, float dt)
        {
            if (dt <= 0f) return;
            if (Runner.Busy && IsLeap(Runner.Current) && !_leapLanded)
            {
                float t = Runner.Phase == AttackPhase.Windup ? 0f : Mathf.Clamp01(Runner.PhaseTime / Runner.Current.Active);
                var p = Vector3.Lerp(_leapFrom, _leapTo, t);
                p.y = Mathf.Lerp(_leapFrom.y, _leapTo.y, t) + Mathf.Sin(t * Mathf.PI) * 2.2f;
                _cc.Move(p - transform.position); _vel = Vector3.zero; _vy = 0f; return;
            }
            float rate = desired.sqrMagnitude > _vel.sqrMagnitude ? Acceleration : Deceleration;
            if (Dodging) rate = 1000f;
            // roll just ended: drop straight to walking speed (no 1 m slide at roll speed = no floaty feel)
            else if (_wasDodging) _vel = Vector3.ClampMagnitude(_vel, Actor.Stats[StatId.MoveSpeed] * 0.5f);
            _wasDodging = Dodging;
            // layer 2 momentum: a sharp turn at speed bleeds speed first (plant the feet), then accelerates the new way
            if (!Dodging && _vel.sqrMagnitude > 4f && desired.sqrMagnitude > 1f)
            {
                float turn = Vector3.Angle(_vel, desired);
                if (turn > 50f) _vel *= Mathf.Lerp(1f, 0.35f, Mathf.Clamp01((turn - 50f) / 130f) * Mathf.Clamp01(dt * 12f));
            }
            _vel = Vector3.MoveTowards(_vel, desired, rate * dt);
            if (_cc.isGrounded && _vy < 0f) _vy = -2f; else _vy -= Gravity * dt;
            var motion = (_vel + Actor.Knockback) * dt + Vector3.up * _vy * dt;
            _cc.Move(motion);
            if (_cc.isGrounded) { _stepDist += _vel.magnitude * dt; if (_stepDist > 2.2f) { _stepDist = 0f; Sfx.Play("footstep", transform.position, 0.22f); Particles.Puff(transform.position, 0.4f); } }
            var look = Runner.Busy ? _face : _vel;
            look.y = 0f;
            if (look.sqrMagnitude > 0.04f)
            {
                if (!Runner.Busy) _face = look.normalized;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), TurnSpeed * dt);
            }
        }

        /// <summary>Layer 2 crowd physics: walking into an enemy shoulders it aside by mass instead of stopping dead.</summary>
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var other = hit.collider.GetComponentInParent<Actor>();
            if (other == null || other == Actor || !other.Alive || other.Team == Team.Player) return;
            var push = hit.moveDirection; push.y = 0f;
            if (push.sqrMagnitude < 0.01f) return;
            float ratio = Actor.Stats[StatId.Mass] / Mathf.Max(0.3f, other.Stats[StatId.Mass]);
            other.Knockback += push.normalized * Mathf.Clamp(ratio, 0.1f, 2.5f) * 0.6f;
            ShoulderPushes++;
        }
        public int ShoulderPushes { get; private set; }

        void AnimateBody(float dt)
        {
            if (Visual != null)
            {
                Visual.Speed(_vel.magnitude);
                var cur = Runner.Current;   // trail from the second half of the wind-up through the first part of recovery
                Visual.SetTrail(cur != null && cur.Shape != AbilityShape.Self && (Runner.Phase == AttackPhase.Active || (Runner.Phase == AttackPhase.Windup && Runner.PhaseTime > cur.Windup * 0.5f) || (Runner.Phase == AttackPhase.Recovery && Runner.PhaseTime < 0.12f)));
                Visual.Dead(!Actor.Alive);
                if (Actor.Health.Staggered && !_wasStaggered) Visual.Hit();
                _wasStaggered = Actor.Health.Staggered;
                return;
            }
            if (Body == null) return;
            float lean = 0f, squash = 1f;
            if (Runner.Busy && Runner.Current != null)
            {
                var a = Runner.Current;
                if (Runner.Phase == AttackPhase.Windup) lean = -12f * (Runner.PhaseTime / Mathf.Max(0.01f, a.Windup));
                else if (Runner.Phase == AttackPhase.Active) { lean = 22f; squash = 0.9f; }
                else lean = 22f * (1f - Mathf.Clamp01(Runner.PhaseTime / Mathf.Max(0.01f, a.Recovery)));
            }
            if (Dodging) { lean = 35f; squash = 0.75f; }
            if (Actor.Health.Staggered) lean = -20f;
            Body.localRotation = Quaternion.Slerp(Body.localRotation, Quaternion.Euler(lean, 0f, 0f), 1f - Mathf.Exp(-25f * dt));
            var targetScale = new Vector3(1f / Mathf.Sqrt(squash), squash, 1f / Mathf.Sqrt(squash));
            Body.localScale = Vector3.Lerp(Body.localScale, targetScale, 1f - Mathf.Exp(-20f * dt));
        }
    }
}
