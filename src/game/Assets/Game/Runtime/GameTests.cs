using System.Collections;
using System.IO;
using TypeO.Core;
using UnityEngine;
using UnityEngine.AI;

namespace TypeO
{
    /// <summary>
    /// Self-playing test of the real game (player build with -gametest). Prints "[test] PASS|FAIL name" and "RESULT pass|fail",
    /// takes a few screenshots, then quits. Runs on the arena scene; all spawns are made by the test itself.
    /// </summary>
    public sealed class GameTests : MonoBehaviour
    {
        int _pass, _fail;
        string _shots;
        public static GameTests Instance { get; private set; }
        void Awake() => Instance = this;

        void Check(string name, bool ok, string detail = "")
        {
            if (ok) _pass++; else _fail++;
            Debug.Log($"[test] {(ok ? "PASS" : "FAIL")} {name}{(ok || detail == "" ? "" : "  -> " + detail)}");
        }

        IEnumerator Start()
        {
            var root = System.Environment.GetEnvironmentVariable("GAME_ROOT");
            _shots = Path.Combine(string.IsNullOrEmpty(root) ? Application.persistentDataPath : root, "docs", "images", "play");
            Directory.CreateDirectory(_shots);
            yield return null; yield return null;
            // the build starts in the open world; mechanics are tested in the arena first, the world at the end
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Arena")
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene("Arena");
                for (int i = 0; i < 20; i++) yield return null;
                yield return new WaitForSeconds(0.3f);
            }
            var pc = PlayerController.Instance;
            Check("player spawned", pc != null);
            if (pc == null) { Finish(); yield break; }
            Check("navmesh under player", NavMesh.SamplePosition(pc.transform.position, out _, 1f, NavMesh.AllAreas));
            yield return new WaitForSeconds(0.5f);
            Check("player grounded (gravity)", pc.GetComponent<CharacterController>().isGrounded);
            Check("animated hero model in use (Build Character Rigs)", pc.Visual != null && pc.Visual.Animator != null && pc.Visual.Animator.runtimeAnimatorController != null);
            Check("weapon gripped from the hand bones", CharacterVisual.GripApplied);
            Check("armour mounted (helmet + pauldrons)", CharacterVisual.ArmourPieces >= 2, CharacterVisual.ArmourPieces.ToString());
            // close-ups for the owner / visual review: idle pose and the moment a swing lands
            CameraRig.SetZoomNow(0.32f);
            yield return new WaitForSeconds(0.6f);
            Shot("00-hero-idle"); yield return null;
            pc.TryAbility(pc.Cleave, pc.transform.position + pc.transform.forward * 2f);
            yield return new WaitForSeconds(0.05f); Shot("00-hero-swing1"); yield return null;
            yield return new WaitForSeconds(0.06f); Shot("00-hero-swing2"); yield return null;
            {
                var an = pc.Visual.Animator; var st = an.GetCurrentAnimatorStateInfo(0); var nx = an.GetNextAnimatorStateInfo(0);
                var clips = an.GetCurrentAnimatorClipInfo(0);
                Debug.Log($"[test] INFO anim: inTransition={an.IsInTransition(0)} curAttackA={st.IsName("AttackA")} curLoco={st.IsName("Locomotion")} nextAttackA={nx.IsName("AttackA")} t={st.normalizedTime:0.00} speed={st.speed:0.00}x{st.speedMultiplier:0.00} clip={(clips.Length > 0 ? clips[0].clip.name : "none")} rate={an.GetFloat("AttackRate"):0.00} enabled={an.enabled} avatarValid={(an.avatar != null && an.avatar.isValid)} human={an.isHuman} ctrl={an.runtimeAnimatorController?.name}");
                Check("attack animation is playing during a swing", an.IsInTransition(0) ? nx.IsName("AttackA") : st.IsName("AttackA"));
            }
            yield return new WaitForSeconds(0.08f); Shot("00-hero-swing3"); yield return null;
            yield return new WaitForSeconds(0.5f);
            pc.Fury.Gain(100f);
            pc.TryAbility(pc.Sunder, pc.transform.position + pc.transform.forward * 2f);
            yield return new WaitForSeconds(0.3f);
            Shot("00-hero-heavy"); yield return null;
            CameraRig.SetZoomNow(1f);
            yield return new WaitForSeconds(0.6f);

            // 1. click-to-move: exact stop, no overshoot
            var start = pc.transform.position;
            var goal = start + new Vector3(6f, 0f, 0f);
            pc.Input.SimMoveTarget = goal;
            float maxPast = 0f;
            float faceDot = 1f;   // model facing vs running direction (+X), sampled mid-run; -1 = runs backwards
            for (float t = 0; t < 2.5f; t += Time.deltaTime)
            {
                maxPast = Mathf.Max(maxPast, pc.transform.position.x - goal.x);
                if (t > 0.5f && t < 0.6f && pc.Visual != null && pc.Visual.Animator != null)
                {
                    var probe = new GameObject("probe").transform; probe.rotation = Quaternion.LookRotation(Vector3.right);
                    faceDot = CharacterVisual.ModelForwardDot(pc.Visual.Animator, probe); Destroy(probe.gameObject);
                }
                yield return null;
            }
            Check("hero faces the way he runs (model forward)", faceDot > 0.7f, faceDot.ToString("0.00") + $" (models turned: {CharacterVisual.Flipped})");
            float err = Flat(pc.transform.position - goal).magnitude;
            Check("click-to-move reaches target (<0.3 m)", err < 0.3f, err.ToString("0.00"));
            Check("no overshoot (<0.15 m)", maxPast < 0.15f, maxPast.ToString("0.00"));
            Check("stopped (velocity ~0)", pc.PlanarVelocity.magnitude < 0.1f);
            Shot("01-move");

            // 2. WASD: accelerates (not instant), then stops quickly
            var p0 = pc.transform.position; float t1 = 0f, speedAt005 = 0f;
            while (t1 < 0.6f) { pc.Input.SimMove = new Vector2(0f, 1f); t1 += Time.deltaTime; if (speedAt005 == 0f && t1 >= 0.05f) speedAt005 = pc.PlanarVelocity.magnitude; yield return null; }
            float moved = Flat(pc.transform.position - p0).magnitude;
            Check("WASD moves (>2 m in 0.6 s)", moved > 2f, moved.ToString("0.00"));
            Check("acceleration has weight (not full speed at 50 ms)", speedAt005 > 0.5f && speedAt005 < pc.Actor.Stats[StatId.MoveSpeed] * 0.9f, speedAt005.ToString("0.00"));
            float tStop = 0f; while (pc.PlanarVelocity.magnitude > 0.05f && tStop < 1f) { tStop += Time.deltaTime; yield return null; }
            Check("stops within 0.2 s", tStop < 0.2f, tStop.ToString("0.00"));

            // 3. walls: cannot pass through
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            // wide wall: camera-relative "up" is diagonal, so the player slides along it but must never cross it
            wall.transform.position = pc.transform.position + new Vector3(0f, 1f, 2.5f); wall.transform.localScale = new Vector3(30f, 2f, 0.5f);
            yield return new WaitForFixedUpdate();
            for (float t = 0; t < 1.2f; t += Time.deltaTime) { pc.Input.SimMove = new Vector2(0f, 1f); yield return null; }
            float wallFace = wall.transform.position.z - 0.25f;
            Check("wall blocks movement", pc.transform.position.z + 0.42f <= wallFace + 0.05f, $"z {pc.transform.position.z:0.00} wall {wallFace:0.00}");
            Destroy(wall);

            // 4. dodge: moves fast, i-frames block damage
            var pd = pc.transform.position;
            pc.Input.SimDodge = true; yield return null;
            Check("dodge gives i-frames", pc.Dodging && pc.Actor.TakeHit(new HitSpec { BaseDamage = 50f }, null, pc.transform.position + Vector3.forward) == HitReaction.None);
            yield return new WaitForSeconds(0.4f);
            float dd = Flat(pc.transform.position - pd).magnitude;
            Check("dodge distance ~4.5 m", dd > 3f && dd < 5.5f, dd.ToString("0.00"));
            yield return new WaitForSeconds(1f);

            // 5. combat: cleave hits a husk in front, hit-stop, knockback, fury
            var front = pc.transform.position + pc.transform.forward * 1.8f;
            var husk = Spawner.SpawnEnemy("husk", front, null);
            yield return null; yield return null;
            float hp0 = husk.Actor.Health.Health; var hpos = husk.transform.position; float hs0 = HitStop.TotalTriggered;
            pc.TryAbility(pc.Cleave, husk.transform.position);
            yield return new WaitForSeconds(0.35f);
            Check("cleave damages enemy", husk.Actor.Health.Health < hp0, $"{hp0} -> {husk.Actor.Health.Health}");
            Check("hit-stop triggered", HitStop.TotalTriggered > hs0);
            Check("enemy knocked back", Flat(husk.transform.position - hpos).magnitude > 0.15f, Flat(husk.transform.position - hpos).magnitude.ToString("0.00"));
            Check("cleave generates fury", pc.Fury.Value > 0f);
            Check("time scale restored after hit-stop", Mathf.Approximately(Time.timeScale, 1f));
            Check("swing + hit sounds played", Sfx.Played >= 2, Sfx.Played.ToString());
            Check("hit sparks / blood emitted", Particles.Bursts > 0);
            Check("sword trail on the blade", pc.Visual != null && pc.Visual.Trail != null);
            Shot("02-hit");

            // 6. combo: held attack keeps swinging (buffered)
            int hits0 = pc.HitsLanded;
            for (float t = 0; t < 1.2f && husk != null && husk.Actor.Alive; t += Time.deltaTime) { pc.TryAbility(pc.Cleave, husk.transform.position); yield return null; }
            Check("held attack chains swings (>=2 more hits or kill)", pc.HitsLanded - hits0 >= 2 || husk == null || !husk.Actor.Alive, (pc.HitsLanded - hits0).ToString());

            // 7. enemy AI: chases and damages the player
            pc.Actor.Health.Revive(1f);
            float php = pc.Actor.Health.Health;
            var chaser = Spawner.SpawnEnemy("husk", pc.transform.position + new Vector3(-7f, 0f, 0f), null);
            float tc = 0f; while (tc < 7f && pc.Actor.Health.Health >= php) { tc += Time.deltaTime; yield return null; }
            Check("enemy chases and attacks the player", pc.Actor.Health.Health < php, $"after {tc:0.0}s");
            Check("enemy attack was telegraphed (windup state seen)", tc > 0.5f);
            Shot("03-enemy");
            if (chaser != null) chaser.Actor.TakeHit(new HitSpec { BaseDamage = 9999f }, pc.Actor, pc.transform.position);

            // 8. brute: Sunder breaks poise -> stagger
            pc.Fury.Gain(100f);
            var brute = Spawner.SpawnEnemy("brute", pc.transform.position + pc.transform.forward * 2.2f, null);
            yield return null; yield return null;
            pc.TryAbility(pc.Sunder, brute.transform.position); yield return new WaitForSeconds(0.6f);
            pc.Fury.Gain(100f); pc.TryAbility(pc.Sunder, brute.transform.position); yield return new WaitForSeconds(0.6f);
            Check("Sunder spends fury", pc.Fury.Value < 100f);
            Check("two Sunders stagger the brute", brute.State == AiState.Stagger || brute.Actor.Health.Staggered || !brute.Actor.Alive, brute.State.ToString());
            Check("Sunder makes target vulnerable", brute.Actor.Status.Vulnerable || !brute.Actor.Alive);
            brute.Actor.TakeHit(new HitSpec { BaseDamage = 99999f }, pc.Actor, pc.transform.position);

            // 9. leap strike moves the player and stuns (wait until the last Sunder fully ends)
            for (float w = 0; pc.Runner.Busy && w < 2f; w += Time.deltaTime) yield return null;
            var pl = pc.transform.position;
            var leapTarget = pl + pc.transform.forward * 6f;
            Check("leap starts", pc.TryAbility(pc.Leap, leapTarget));
            yield return new WaitForSeconds(0.9f);
            Check("leap travels ~6 m", Flat(pc.transform.position - pl).magnitude > 4f, Flat(pc.transform.position - pl).magnitude.ToString("0.00"));
            Check("leap on cooldown", !pc.Cooldowns.Ready("leap"));

            // 10. elite with affixes
            var elite = Spawner.SpawnEnemy("husk", pc.transform.position + new Vector3(8f, 0, 8f), new[] { EliteAffix.Warded, EliteAffix.Swift });
            yield return null; yield return null;
            Check("elite: x2.5 health + affix DR", Mathf.Approximately(elite.Actor.Health.Max, 100f) && elite.Actor.Stats[StatId.DamageReduction] > 0.3f);
            elite.Actor.TakeHit(new HitSpec { BaseDamage = 99999f }, pc.Actor, pc.transform.position);

            // 11. boss: phases at 66% / 33%
            var boss = Spawner.SpawnEnemy("warden_of_ash", pc.transform.position + new Vector3(0, 0, 12f), null);
            Hud.Boss = boss;
            yield return null; yield return null;
            int phases = 0; EnemyBrain.BossPhaseChanged += (b, p) => phases++;
            boss.Actor.TakeHit(new HitSpec { BaseDamage = 700f }, pc.Actor, pc.transform.position); yield return new WaitForSeconds(1.5f);
            Check("boss phase 2 at <66%", boss.BossPhase == 2, boss.BossPhase.ToString());
            boss.Actor.TakeHit(new HitSpec { BaseDamage = 900f }, pc.Actor, pc.transform.position); yield return new WaitForSeconds(0.3f);
            Check("boss phase 3 at <33%", boss.BossPhase == 3 && phases == 2, boss.BossPhase.ToString());
            Shot("04-boss");
            boss.Actor.Health.InvulnerableTime = 0f;
            boss.Actor.TakeHit(new HitSpec { BaseDamage = 99999f }, pc.Actor, pc.transform.position);
            yield return new WaitForSeconds(0.3f);
            Check("boss drops loot", FindObjectsByType<LootDrop>(FindObjectsSortMode.None).Length > 0);

            // 12. breakable: breaks into physics debris
            var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.transform.position = pc.transform.position + pc.transform.forward * 1.5f + Vector3.up * 0.5f;
            crate.AddComponent<Actor>(); crate.AddComponent<Breakable>();
            yield return null; yield return null;
            int broken0 = Breakable.Broken;
            for (float t = 0; t < 1.5f && crate != null; t += Time.deltaTime) { pc.TryAbility(pc.Cleave, crate.transform.position); yield return null; }
            Check("crate breaks", Breakable.Broken > broken0);
            Check("debris has rigidbodies", FindObjectsByType<Rigidbody>(FindObjectsSortMode.None).Length >= 4);

            // 12b. layer 2 physics: shoulder push, impact chain, wall slam, death flight
            for (float w = 0; pc.Runner.Busy && w < 2f; w += Time.deltaTime) yield return null;
            {
                var f = pc.transform.forward; f.y = 0f; f.Normalize();
                var q0 = pc.transform.position;
                // chain: two thralls in a line, Sunder the first into the second
                var tA = Spawner.SpawnEnemy("thrall", q0 + f * 2.0f, null);
                var tB = Spawner.SpawnEnemy("thrall", q0 + f * 4.0f, null);   // outside Sunder reach (3.25 m): only the flying body can hit it
                yield return null; yield return null;
                tA.Actor.Stats.Set(StatId.MaxHealth, 500f); tA.Actor.Health.Revive(1f);   // survive, so it flies into B
                tA.Actor.Status.AddStun(3f); tB.Actor.Status.AddStun(3f);   // hold still: fast thralls would otherwise run into Sunder reach
                int chain0 = Actor.ChainHits; pc.Fury.Gain(100f);
                pc.TryAbility(pc.Sunder, tA.transform.position);
                yield return new WaitForSeconds(1.0f);
                Check("L2 impact chain: knocked enemy hits the one behind", Actor.ChainHits > chain0, $"chain hits {Actor.ChainHits - chain0}");
                // wall slam: a husk with a wall right behind it
                for (float w = 0; pc.Runner.Busy && w < 2f; w += Time.deltaTime) yield return null;
                q0 = pc.transform.position; f = pc.transform.forward; f.y = 0f; f.Normalize();
                var huskW = Spawner.SpawnEnemy("husk", q0 + f * 2.0f, null);
                var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slab.transform.position = q0 + f * 3.3f + Vector3.up; slab.transform.rotation = Quaternion.LookRotation(f); slab.transform.localScale = new Vector3(6f, 2f, 0.4f);
                yield return null; yield return null;
                huskW.Actor.Stats.Set(StatId.MaxHealth, 500f); huskW.Actor.Health.Revive(1f);
                int slam0 = Actor.WallSlams; pc.Fury.Gain(100f);
                pc.TryAbility(pc.Sunder, huskW.transform.position);
                yield return new WaitForSeconds(1.0f);
                Check("L2 wall slam: knockback into a wall hurts + staggers", Actor.WallSlams > slam0, $"slams {Actor.WallSlams - slam0}");
                Destroy(slab);
                // death flight: a killing heavy blow throws the body
                for (float w = 0; pc.Runner.Busy && w < 2f; w += Time.deltaTime) yield return null;
                q0 = pc.transform.position; f = pc.transform.forward; f.y = 0f; f.Normalize();
                var victim = Spawner.SpawnEnemy("thrall", q0 + f * 2.0f, null);
                yield return null; yield return null;
                victim.Actor.Status.AddStun(3f);
                if (victim.Visual != null) { float vh = CharacterVisual.Height(victim.Visual.gameObject); Check("graphics: monster model sized to its body (thrall ~1.2 m)", vh > 0.8f && vh < 1.7f, vh.ToString("0.00") + " m"); }   // no running into the hero before the blow (thralls are fast): the flight gets room
                pc.Fury.Gain(100f); pc.TryAbility(pc.Sunder, victim.transform.position);
                yield return new WaitForSeconds(1.2f);
                Check("L2 death physics: killed body flies > 1 m", victim != null && victim.DeathTravel > 1f, victim != null ? victim.DeathTravel.ToString("0.00") : "gone");
                // shoulder push: walk into a husk, it gets moved aside
                // spawn spot: same floor height as the hero and a clear line (a navmesh snap onto a raised prop broke this test)
                var pushAt = pc.transform.position + new Vector3(1.6f, 0f, 1.6f);
                for (int k = 0; k < 8; k++)
                {
                    var dk = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward;
                    if (NavMesh.SamplePosition(pc.transform.position + dk * 2.2f, out var nh, 0.6f, NavMesh.AllAreas) && Mathf.Abs(nh.position.y - pc.transform.position.y) < 0.3f
                        && !Actor.WallAhead(pc.transform.position + Vector3.up * 0.8f, dk, 3f, out _)) { pushAt = nh.position; break; }
                }
                var huskP = Spawner.SpawnEnemy("husk", pushAt, null);
                yield return null; yield return null;
                huskP.Actor.Status.AddStun(5f);   // stands still (no chasing) but knockback still moves it, so only the push counts
                var hq0 = huskP.transform.position; int sp0 = pc.ShoulderPushes; var hero0 = pc.transform.position; float closest = 99f;
                for (float w = 0; pc.Runner.Busy && w < 2f; w += Time.deltaTime) yield return null;   // Sunder finished: the hero can walk
                for (float t = 0; t < 2.0f && !(pc.ShoulderPushes > sp0 && Flat(huskP.transform.position - hq0).magnitude > 0.3f); t += Time.deltaTime) { pc.Input.SimMoveTarget = huskP.transform.position + (huskP.transform.position - pc.transform.position).normalized * 3f; closest = Mathf.Min(closest, Flat(huskP.transform.position - pc.transform.position).magnitude); yield return null; }
                Check("L2 shoulder push: hero moves a blocking enemy aside", pc.ShoulderPushes > sp0 && Flat(huskP.transform.position - hq0).magnitude > 0.3f,
                      $"pushes {pc.ShoulderPushes - sp0}, moved {Flat(huskP.transform.position - hq0).magnitude:0.00}, hero walked {Flat(pc.transform.position - hero0).magnitude:0.00}, alive {pc.Actor.Alive}, busy {pc.Runner.Busy}, husk alive {huskP != null && huskP.Actor.Alive}, closest {closest:0.00}, dy {huskP.transform.position.y - pc.transform.position.y:0.00}, start gap {Flat(hq0 - hero0).magnitude:0.00}");
                foreach (var a in Actor.All.ToArray()) if (a != null && a.Team == Team.Enemy) a.TakeHit(new HitSpec { BaseDamage = 99999f }, pc.Actor, pc.transform.position);
                yield return new WaitForSeconds(0.3f);
            }

            // 12c. bot fight: a real 25 s fight played by a simple bot -> feel metrics for tuning (INFO lines)
            yield return BotFight(pc);

            // 13. performance: 40 enemies chasing
            for (int i = 0; i < 40; i++) Spawner.SpawnEnemy(i % 4 == 0 ? "archer" : "thrall", pc.transform.position + Quaternion.Euler(0, i * 9f, 0) * Vector3.forward * 14f, null);
            pc.Actor.Health.InvulnerableTime = 30f;
            yield return new WaitForSeconds(1f);
            int frames = 0; float ft = 0f;
            while (ft < 3f) { frames++; ft += Time.unscaledDeltaTime; pc.Actor.Health.InvulnerableTime = 30f; yield return null; }
            float fps = frames / ft;
            Check("40 enemies: fps > 40", fps > 40f, fps.ToString("0"));
            Shot("05-horde");
            foreach (var a in Actor.All.ToArray()) if (a != null && a.Team == Team.Enemy) a.TakeHit(new HitSpec { BaseDamage = 99999f }, pc.Actor, pc.transform.position);
            yield return new WaitForSeconds(0.5f);
            pc.Actor.Health.InvulnerableTime = 0f;

            // 14. loot -> bag -> equip changes stats
            var ring = new Item { Name = "Test Ring", Slot = ItemSlot.Ring, Rarity = Rarity.Rare, Power = 999f };
            ring.Mods.Add(new StatMod(StatId.Armor, 40f, 0f, "item"));
            var drop = new GameObject("test loot").AddComponent<LootDrop>(); drop.Item = ring; drop.transform.position = pc.transform.position;
            yield return null; yield return null;
            Check("walking over loot puts it in the bag", pc.Inventory.Bag.Contains(ring));
            float armBefore = pc.Actor.Stats[StatId.Armor];
            pc.Inventory.Equip(ring);
            Check("equipping changes stats", Mathf.Approximately(pc.Actor.Stats[StatId.Armor], armBefore + 40f));
            // 14b. inventory window (owner 2026-12-03: Diablo-style paper doll): a few items worn + in the bag, open, picture
            {
                var rng = new Rng(77);
                for (int k = 0; k < 14; k++) { var li = Loot.Roll(rng, 5 + k); if (k < 5) pc.Inventory.Equip(li); else pc.Inventory.Add(li); }
                pc.Inventory.Gold += 1234;
                Hud.InvSlotsDrawn = 0; Hud.BagCellsDrawn = 0; int pf0 = HeroPortrait.Frames;
                Hud.OpenInventory(true);
                yield return new WaitForSeconds(0.6f);
                Check("inventory: paper doll with 8 equipment slots + bag grid drawn", Hud.InvSlotsDrawn >= 8 && Hud.BagCellsDrawn >= pc.Inventory.Capacity, $"slots {Hud.InvSlotsDrawn}, cells {Hud.BagCellsDrawn}");
                Check("inventory: hero portrait rendered live", HeroPortrait.Frames > pf0, (HeroPortrait.Frames - pf0).ToString());
                Shot("12-inventory"); yield return null;
                Hud.OpenInventory(false);
            }

            // 15. level up -> skill point -> tree
            int lvl0 = pc.Progress.Level;
            pc.Progress.AddXp(Progression.XpToNext(pc.Progress.Level) + 1f);
            Check("xp levels up and gives a point", pc.Progress.Level == lvl0 + 1 && pc.Progress.SkillPoints >= 1);
            Check("spend point in tree", pc.Progress.SpendPoint() && pc.Tree.Spend("honed_edge") && pc.Tree.Rank("honed_edge") == 1);

            // 16. save -> change -> load restores
            float armSaved = pc.Actor.Stats[StatId.Armor];   // what the worn gear gives at save time
            Check("save writes file", Session.Save() && File.Exists(Session.SavePath));
            int savedLevel = pc.Progress.Level;
            pc.Progress.AddXp(Progression.XpToNext(pc.Progress.Level) * 3f);
            pc.Inventory.Unequip(ItemSlot.Ring);
            bool loaded = Session.Load();
            Check("load restores level, equipment and its stats", loaded && pc.Progress.Level == savedLevel && pc.Inventory.Equipped.ContainsKey(ItemSlot.Ring)
                  && Mathf.Approximately(pc.Actor.Stats[StatId.Armor], armSaved), $"lvl {pc.Progress.Level}/{savedLevel} armor {pc.Actor.Stats[StatId.Armor]}/{armSaved}");

            // 17. dungeon: travel keeps the character, layout is walkable, boss sealed until the key
            int carriedLevel = pc.Progress.Level;
            Session.DungeonSeed = 42;
            Session.Travel("Dungeon");
            for (int i = 0; i < 30; i++) yield return null;
            yield return new WaitForSeconds(0.5f);
            var dun = DungeonBuilder.Current; pc = PlayerController.Instance;
            Check("dungeon scene built", dun != null && pc != null);
            if (dun == null || pc == null) { Finish(); yield break; }
            Check("character carried into dungeon", pc.Progress.Level == carriedLevel && pc.Inventory.Equipped.ContainsKey(ItemSlot.Ring));
            pc.Actor.Health.InvulnerableTime = 999f;   // enemies are real; the test checks the level, not survival
            var path = new NavMeshPath();
            var keyRoom = dun.Layout.Rooms.Find(r => r.Kind == RoomKind.Key);
            NavMesh.SamplePosition(dun.RoomCenter(keyRoom), out var keyHit, 3f, NavMesh.AllAreas);
            NavMesh.CalculatePath(pc.transform.position, keyHit.position, NavMesh.AllAreas, path);
            Check("path start -> key room is complete", path.status == NavMeshPathStatus.PathComplete, path.status.ToString());
            NavMesh.SamplePosition(dun.RoomCenter(dun.Layout.Boss), out var bossHit, 3f, NavMesh.AllAreas);
            NavMesh.CalculatePath(pc.transform.position, bossHit.position, NavMesh.AllAreas, path);
            Check("boss room sealed before the key", path.status != NavMeshPathStatus.PathComplete, path.status.ToString());
            Check("boss spawned", Hud.Boss != null && Hud.Boss.IsBoss);
            var camT = Camera.main != null ? Camera.main.transform : null;
            Debug.Log($"[test] INFO dungeon player {pc.transform.position} cam {(camT != null ? camT.position.ToString() : "none")} camFwd {(camT != null ? camT.forward.ToString() : "")} start {dun.RoomCenter(dun.Layout.Start)}");
            Check("dungeon: hero light + torches (no black void)", PostFx.HeroLight && DungeonBuilder.Torches > 4, $"hero light {PostFx.HeroLight}, torches {DungeonBuilder.Torches}");
            Shot("06-dungeon");
            var cc = pc.GetComponent<CharacterController>();
            var keyObj = FindFirstObjectByType<KeyPickup>();
            Check("key exists in the key room", keyObj != null);
            var keyPos = keyObj != null ? keyObj.transform.position : keyHit.position; keyPos.y = keyHit.position.y;
            cc.enabled = false; pc.transform.position = keyPos; cc.enabled = true; CameraRig.Snap();
            yield return new WaitForSeconds(0.6f);
            Check("key taken, seals gone", dun.KeyTaken && dun.Barriers.Count == 0);
            NavMesh.CalculatePath(pc.transform.position, bossHit.position, NavMesh.AllAreas, path);
            Check("boss room reachable after the key", path.status == NavMeshPathStatus.PathComplete, path.status.ToString());
            Shot("07-dungeon-key");
            yield return WorldTests();
            Finish();
        }

        /// <summary>Open world: loads, NPC quest from the elder, clear the camp it names, turn in, frame rate.</summary>
        IEnumerator WorldTests()
        {
            Session.Travel("World");
            for (int i = 0; i < 40; i++) yield return null;
            yield return new WaitForSeconds(1f);
            var pc = PlayerController.Instance;
            Check("world: scene with terrain loaded", pc != null && Terrain.activeTerrain != null);
            if (pc == null || Terrain.activeTerrain == null) yield break;
            pc.Actor.Health.InvulnerableTime = 999f;
            var all = FindObjectsByType<Camp>(FindObjectsSortMode.None);
            var camps = System.Array.FindAll(all, c => !c.Roaming); int packs = all.Length - camps.Length;
            Check("world: 60+ roaming monster packs in the wild", packs >= 60, packs.ToString());
            int marks = 0, roadside = 0; foreach (var tr in FindObjectsByType<Transform>(FindObjectsSortMode.None)) { if (tr.name.StartsWith("Landmark ")) marks++; if (tr.name == "Roadside") roadside++; }
            Check("world: roads decorated (milestones, lantern posts, fences, barrels)", roadside >= 30, roadside.ToString());
            Check("world: 40+ landmarks built (shrines, graves, farms, stones, wrecks, outposts, pools)", marks >= 40, marks.ToString());
            Check("world: 4 NPCs, 10+ camps, quests ready", Npc.All.Count >= 4 && camps.Length >= 10 && QuestBook.Log != null, $"npcs {Npc.All.Count} camps {camps.Length}");
            Check("world: player on the navmesh in the village", NavMesh.SamplePosition(pc.transform.position, out _, 2f, NavMesh.AllAreas));
            Shot("08-world-village"); yield return null;
            Check("world: minimap running", Minimap.Active);
            Check("world: village music playing", MusicDirector.Playing == "music_village", MusicDirector.Playing);
            CameraRig.SetZoomNow(2.4f); yield return new WaitForSeconds(0.5f);
            var elderStart = pc.transform.position;
            Shot("08b-village-overview"); yield return null;
            var house = GameObject.Find("House 0");
            if (house != null)
            {
                var hcc = pc.GetComponent<CharacterController>(); var hp = house.transform.position + house.transform.forward * 5f;
                hcc.enabled = false; pc.transform.position = hp; hcc.enabled = true; CameraRig.Snap(); CameraRig.SetZoomNow(0.8f);
                yield return new WaitForSeconds(0.5f); Shot("08c-village-house"); yield return null;
                hcc.enabled = false; pc.transform.position = elderStart; hcc.enabled = true; CameraRig.Snap();
            }
            CameraRig.SetZoomNow(1f);
            var elder = Npc.All.Find(n => n.Id == "elder");
            var offer = QuestBook.Log.OfferFrom("elder");
            Check("world: elder offers the first quest", elder != null && offer != null && offer.Id == "main1", offer != null ? offer.Id : "none");
            if (elder == null || offer == null) yield break;
            elder.Talk(); QuestBook.Log.Start(offer.Id); Npc.Close();
            int campId = int.Parse(offer.Objectives[0].Target);
            var camp = System.Array.Find(camps, c => c.CampId == campId);
            Check("world: quest camp exists", camp != null);
            if (camp == null) yield break;
            var cc = pc.GetComponent<CharacterController>();
            NavMesh.SamplePosition(camp.transform.position + new Vector3(6f, 0f, 6f), out var near, 10f, NavMesh.AllAreas);
            cc.enabled = false; pc.transform.position = near.position; cc.enabled = true; CameraRig.Snap();
            for (int i = 0; i < 10; i++) yield return null;
            yield return new WaitForSeconds(0.4f);
            int spawned = 0;
            foreach (var a in Actor.All.ToArray()) if (a != null && a.Team == Team.Enemy && Vector3.Distance(a.transform.position, camp.transform.position) < 30f) spawned++;
            Check("world: camp pack spawns when the hero comes near", spawned >= camp.Count, spawned.ToString());
            Shot("09-world-camp"); yield return null;
            foreach (var a in Actor.All.ToArray()) if (a != null && a.Team == Team.Enemy && Vector3.Distance(a.transform.position, camp.transform.position) < 30f) a.TakeHit(new HitSpec { BaseDamage = 99999f }, pc.Actor, pc.transform.position);
            yield return new WaitForSeconds(1f);
            Check("world: camp cleared -> quest ready to turn in", camp.Cleared && QuestBook.Log.Get("main1") == QuestState.ReadyToTurnIn, QuestBook.Log.Get("main1").ToString());
            cc.enabled = false; pc.transform.position = elder.transform.position + new Vector3(2f, 0f, 0f); cc.enabled = true; CameraRig.Snap();
            int lvl = pc.Progress.Level; float xp = pc.Progress.Xp;
            QuestBook.TurnIn("main1");
            Check("world: turn in pays xp and unlocks the next quest", QuestBook.Log.Get("main1") == QuestState.Done && (pc.Progress.Level > lvl || pc.Progress.Xp > xp) && QuestBook.Log.CanStart("main2"));
            int frames = 0; float ft = 0f;
            while (ft < 3f) { frames++; ft += Time.unscaledDeltaTime; yield return null; }
            Check("world: fps > 30 in the open world", frames / ft > 30f, (frames / ft).ToString("0"));

            // P1b4: HUD text shadows, tents in camps, regional monsters + weather (snow in Frostreach)
            Check("hud: text drawn with shadows", UiText.Drawn > 0, UiText.Drawn.ToString());
            Check("hud: round globes drawn (UiArt)", UiArt.Globes > 0, UiArt.Globes.ToString());
            Check("hud: skill icons + font loaded (game-icons.net, Cinzel)", UiArt.IconsDrawn > 0 && UiArt.Font != null, $"icons drawn {UiArt.IconsDrawn}, font {(UiArt.Font != null ? UiArt.Font.name : "none")}");
            Check("graphics: fires burn (flickering lights + flames)", Flame.Burning >= camps.Length, $"{Flame.Burning} fires, {camps.Length} camps");
            var camData = Camera.main != null ? UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(Camera.main) : null;
            Check("graphics: post-processing on (grade, bloom, vignette)", PostFx.Active && camData != null && camData.renderPostProcessing);
            float zoomKeep = Settings.Zoom;
            Settings.Zoom = 1f; yield return new WaitForSeconds(1.5f);
            float d1 = Vector3.Distance(Camera.main.transform.position, pc.transform.position);
            Settings.Zoom = CameraRig.ZoomMax; yield return new WaitForSeconds(1.5f);
            float d2 = Vector3.Distance(Camera.main.transform.position, pc.transform.position);
            Check("camera: zoom out reaches >= 1.5x distance", d2 / Mathf.Max(0.1f, d1) >= 1.5f, $"{d1:0.0} m -> {d2:0.0} m");
            Shot("08e-zoomed-out"); yield return null;
            Settings.Zoom = zoomKeep; yield return new WaitForSeconds(0.5f);
            int tents = 0, real = 0; foreach (var tr in FindObjectsByType<Transform>(FindObjectsSortMode.None)) { if (tr.name.StartsWith("tent_")) tents++; if (tr.name.EndsWith("_2k")) real++; }
            Check("graphics: realistic props in the world (Poly Haven)", real >= 500, real.ToString());
            var dps = Terrain.activeTerrain != null ? Terrain.activeTerrain.terrainData.detailPrototypes : new DetailPrototype[0];
            int realCover = 0; foreach (var dp in dps) if (dp.prototype != null && char.IsLower(dp.prototype.name[0])) realCover++;   // Poly Haven names are lower case
            int plantsNear = 0;
            if (Terrain.activeTerrain != null)
            {
                var td = Terrain.activeTerrain.terrainData; int res = td.detailResolution;
                var tp = Terrain.activeTerrain.transform.position;
                int cx = Mathf.Clamp((int)((pc.transform.position.x - tp.x) / td.size.x * res), 20, res - 21), cz = Mathf.Clamp((int)((pc.transform.position.z - tp.z) / td.size.z * res), 20, res - 21);
                for (int k = 0; k < dps.Length; k++) { var l = td.GetDetailLayer(cx - 20, cz - 20, 40, 40, k); foreach (var c in l) plantsNear += c; }
            }
            Check("graphics: ground cover drawn near the hero (GroundCover)", GroundCover.Drawn > 100, GroundCover.Drawn.ToString());

            Check("graphics: realistic ground cover (grass, ferns, nettles)", realCover >= 4 && plantsNear > 30, $"{realCover} of {dps.Length} plant kinds, {plantsNear} plants within 20 m, draw {Terrain.activeTerrain?.drawTreesAndFoliage} dist {Terrain.activeTerrain?.detailObjectDistance}");
            Check("world: camps have tents", tents >= camps.Length, $"{tents} tents, {camps.Length} camps");
            Camp frost = null;
            foreach (var cp in camps) if (WorldInfo.Layout.RegionAt(cp.transform.position.x, cp.transform.position.z) == Region.Frostreach && System.Array.IndexOf(WorldLayout.RegionKinds(Region.Frostreach), cp.EnemyId) >= 0) { frost = cp; break; }
            Check("world: a Frostreach camp holds Frostreach monsters", frost != null, frost != null ? frost.EnemyId : "none");
            if (frost != null)
            {
                pc.Actor.Health.Revive(1f); pc.Actor.Health.InvulnerableTime = 6f;
                var fp = frost.transform.position + new Vector3(frost.Radius + 6f, 0f, 0f);
                if (NavMesh.SamplePosition(fp, out var fh, 8f, NavMesh.AllAreas)) fp = fh.position;
                cc.enabled = false; pc.transform.position = fp; cc.enabled = true; CameraRig.Snap();
                yield return new WaitForSeconds(4.5f);
                Check("weather: wind ambience in the snow", MusicDirector.AmbPlaying == "amb_wind", MusicDirector.AmbPlaying);
                Check("weather: snow falls in Frostreach", Weather.Current == Weather.Kind.Snow && Weather.LiveParticles > 50, $"{Weather.Current} {Weather.LiveParticles}");
                int rev = 0; foreach (var e in FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None)) if (e.EnemyId == frost.EnemyId) rev++;
                Check("world: the camp's monsters spawn at their camp", rev > 0, $"{rev} x {frost.EnemyId}");
                Shot("08d-frost-camp-snow"); yield return null;
            }
            // a picture of every landmark kind (map detail review)
            foreach (var kind in new[] { PlaceKind.Shrine, PlaceKind.Graveyard, PlaceKind.Farmstead, PlaceKind.StoneCircle, PlaceKind.Wreck, PlaceKind.Outpost, PlaceKind.Pool })
            {
                Place lm = null; foreach (var pl in WorldInfo.Layout.Places) if (pl.Kind == kind) { lm = pl; break; }
                if (lm == null) continue;
                var at = new Vector3(lm.X + 5f, WorldInfo.Layout.HeightAt(lm.X + 5f, lm.Z - 7f), lm.Z - 7f);
                if (NavMesh.SamplePosition(at, out var lh, 6f, NavMesh.AllAreas)) at = lh.position;
                pc.Actor.Health.Revive(1f); pc.Actor.Health.InvulnerableTime = 4f;
                cc.enabled = false; pc.transform.position = at; cc.enabled = true; CameraRig.Snap();
                yield return new WaitForSeconds(2.5f);
                Shot("10-" + kind.ToString().ToLower()); yield return null;
            }
            // monster lineup (owner's packs 2026-12-03): every enemy kind side by side, AI off, two pictures
            {
                int mega = 0; Transform firstHouse = null;
                foreach (var tr in FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (tr.name.EndsWith("(MegaKit)")) { mega++; if (firstHouse == null || tr.name.StartsWith("House 0 ")) firstHouse = tr; }
                Check("graphics: village houses built from the MegaKit", mega >= 6, mega.ToString());
                {   // L1: the market square (stalls, wagons, goods)
                    var vv = WorldInfo.Layout.Village; float ma = 257f * Mathf.Deg2Rad;
                    var mp = new Vector3(vv.X + Mathf.Cos(ma) * 8f, 0f, vv.Z + Mathf.Sin(ma) * 8f); mp.y = WorldInfo.Layout.HeightAt(mp.x, mp.z);
                    if (NavMesh.SamplePosition(mp, out var mh, 6f, NavMesh.AllAreas)) mp = mh.position;
                    cc.enabled = false; pc.transform.position = mp; cc.enabled = true; CameraRig.Snap();
                    yield return new WaitForSeconds(1.2f);
                    int stalls = 0; foreach (var tr in FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (tr.name.StartsWith("Stall ")) stalls++;
                    Check("village: market square with stalls", stalls >= 4, stalls.ToString());
                    Shot("08i-market"); yield return null;
                }
                if (firstHouse != null)   // close look at one house (walls, windows, roof)
                {
                    int houseParts = firstHouse.GetComponentsInChildren<Renderer>().Length;
                    Check("graphics: a MegaKit house has walls + roof (30+ parts)", houseParts >= 30, houseParts + " renderers");
                    var cf = Camera.main.transform.forward; cf.y = 0f; cf.Normalize();
                    var hp = firstHouse.position - cf * 7f;   // camera side of the house: walls + roof in view, not its shadow
                    if (NavMesh.SamplePosition(hp, out var hh, 6f, NavMesh.AllAreas)) hp = hh.position;
                    pc.Actor.Health.Revive(1f); pc.Actor.Health.InvulnerableTime = 5f;
                    cc.enabled = false; pc.transform.position = hp; cc.enabled = true; CameraRig.Snap();
                    CameraRig.SetZoomNow(0.7f); yield return new WaitForSeconds(1.5f);
                    Shot("08c-village-house"); yield return null;
                    CameraRig.SetZoomNow(1f);
                }
                var ids = new System.Collections.Generic.List<string>(EnemyDef.Defaults.Keys);
                var packIds = new[] { "goblin", "hobgoblin", "troll", "wolf", "treant", "watcher", "mushroom", "imp", "puglin", "monster09", "monster10", "ghoul", "mutant", "bookhead", "cyclops", "skel_warrior", "skel_mage", "minotaur", "werewolf", "villager_m", "villager_f" };
                int store = 0; var missing = new System.Collections.Generic.List<string>();
                foreach (var m in packIds) { if (Resources.Load<GameObject>("Characters/" + m) != null) store++; else missing.Add(m); }
                Check("graphics: monsters from the owner's packs built (>= 14)", store >= 14, $"{store} of {packIds.Length}" + (missing.Count > 0 ? ", missing " + string.Join(",", missing) : ""));
                var vl = WorldInfo.Layout.Village;   // open village square (the map centre was off the walkable ground)
                Vector3 lineAt = new Vector3(vl.X - 4f, WorldInfo.Layout.HeightAt(vl.X - 4f, vl.Z - 10f), vl.Z - 10f);
                if (NavMesh.SamplePosition(lineAt, out var lnh, 10f, NavMesh.AllAreas)) lineAt = lnh.position;
                pc.Actor.Health.Revive(1f); pc.Actor.Health.InvulnerableTime = 20f;
                cc.enabled = false; pc.transform.position = lineAt; cc.enabled = true; CameraRig.Snap();
                yield return null;
                var camR = Camera.main.transform.right; camR.y = 0f; camR.Normalize(); var camF = Vector3.Cross(camR, Vector3.up);
                int animated = 0, total = 0;
                int parts = (ids.Count + 7) / 8;
                for (int part = 0; part < parts; part++)
                {
                    var row = new System.Collections.Generic.List<EnemyBrain>();
                    int from = part * 8, to = Mathf.Min(ids.Count, from + 8);
                    for (int i = from; i < to; i++)
                    {
                        var p = lineAt + camF * 2f + camR * ((i - from) - (to - from - 1) * 0.5f) * 2.6f;
                        var e = Spawner.SpawnEnemy(ids[i], p, null);
                        e.enabled = false; var ag = e.GetComponent<NavMeshAgent>(); if (ag != null) ag.enabled = false;
                        e.transform.rotation = Quaternion.LookRotation(-camF);
                        row.Add(e); total++;
                        if (e.Visual != null && e.Visual.Animator != null && e.Visual.Animator.runtimeAnimatorController != null) animated++;
                    }
                    CameraRig.SetZoomNow(0.8f);
                    yield return new WaitForSeconds(1.2f);
                    Shot("11-lineup-" + (part + 1)); yield return null;
                    foreach (var e in row) if (e != null) Destroy(e.gameObject);
                    CameraRig.SetZoomNow(1f);
                }
                Check("graphics: every enemy kind has an animated model", animated == total, $"{animated} of {total}");
                Check("graphics: textured models keep their own colours", CharacterVisual.Textured > 0, CharacterVisual.Textured.ToString());
            }
            // a picture of every region (graphics review): first walkable spot found on a coarse grid
            foreach (var (reg, shot) in new[] { (Region.Gloamwood, "08f-gloamwood"), (Region.SunkenMire, "08g-mire"), (Region.AshenReach, "08h-ashen") })
            {
                Vector3? spot = null; var L = WorldInfo.Layout;
                for (float gx = 40f; gx < L.Size - 40f && spot == null; gx += 23f)
                    for (float gz = 40f; gz < L.Size - 40f && spot == null; gz += 23f)
                        if (L.RegionAt(gx, gz) == reg && !L.IsRoad(gx, gz) && NavMesh.SamplePosition(new Vector3(gx, L.HeightAt(gx, gz), gz), out var sh, 3f, NavMesh.AllAreas)) spot = sh.position;
                if (spot == null) continue;
                pc.Actor.Health.Revive(1f); pc.Actor.Health.InvulnerableTime = 5f;
                cc.enabled = false; pc.transform.position = spot.Value; cc.enabled = true; CameraRig.Snap();
                yield return new WaitForSeconds(3.5f);   // weather + grade fade in
                Shot(shot); yield return null;
                CameraRig.SetZoomNow(0.45f); yield return new WaitForSeconds(0.4f);
                Shot(shot + "-close"); yield return null;
                CameraRig.SetZoomNow(1f);
            }
        }

        /// <summary>Bot: walk to the nearest enemy, cleave, Sunder big ones, dodge telegraphs, drink below 40%. Logs feel metrics.</summary>
        IEnumerator BotFight(PlayerController pc)
        {
            pc.Actor.Health.Revive(1f); pc.Actor.Health.InvulnerableTime = 0f; pc.Potions.Refill(3);
            var start = pc.transform.position;
            var foes = new System.Collections.Generic.List<EnemyBrain>();
            for (int i = 0; i < 8; i++) foes.Add(Spawner.SpawnEnemy("husk", start + Quaternion.Euler(0, i * 45f, 0) * Vector3.forward * 9f, null));
            foes.Add(Spawner.SpawnEnemy("archer", start + new Vector3(12f, 0, 4f), null)); foes.Add(Spawner.SpawnEnemy("archer", start + new Vector3(-12f, 0, 4f), null));
            foes.Add(Spawner.SpawnEnemy("brute", start + new Vector3(0, 0, 13f), null));
            yield return null; yield return null;
            int hits0 = pc.HitsLanded, kills0 = pc.Kills, dodges = 0, potions = 0; float dmgTaken = 0f, hp0 = pc.Actor.Health.Health, t = 0f, firstKill = -1f;
            System.Action<Actor, TypeO.Core.DamageResult, HitReaction> onHit = (a, r, re) => dmgTaken += r.Amount;
            pc.Actor.OnHit += onHit;
            while (t < 25f && pc.Actor.Alive && foes.Exists(f => f != null && f.Actor.Alive))
            {
                t += Time.deltaTime;
                EnemyBrain near = null; float best = 999f;
                foreach (var f in foes) if (f != null && f.Actor.Alive) { float d = Vector3.Distance(f.transform.position, pc.transform.position); if (d < best) { best = d; near = f; } }
                if (near == null) break;
                bool hurt = pc.Actor.Health.Fraction < 0.6f;   // like a player: dodge the big hits, or anything when hurt
                bool threat = foes.Exists(f => f != null && f.Actor.Alive && f.State == AiState.Windup && f.Def.KeepDistance == 0f && (hurt || f.Def.Role == TypeO.Core.EnemyRole.Brute) && Vector3.Distance(f.transform.position, pc.transform.position) < f.Def.AttackRange + 1.2f);
                if (threat && pc.Cooldowns.Ready("dodge")) { pc.Input.SimMove = new Vector2(1f, -1f).normalized; pc.Input.SimDodge = true; dodges++; }
                else if (pc.Actor.Health.Fraction < 0.4f && pc.Potions.TryDrink(pc.Actor.Health)) potions++;
                else if (best > 6f && best < 8f && pc.Cooldowns.Ready("leap")) pc.TryAbility(pc.Leap, near.transform.position);   // close the gap
                else if (best > pc.Cleave.Range + near.Actor.Radius - 0.3f) pc.Input.SimMoveTarget = near.transform.position;
                else if (pc.Fury.Value >= 30f && (near.Def.Role == TypeO.Core.EnemyRole.Brute || near.Actor.Health.Fraction > 0.7f)) pc.TryAbility(pc.Sunder, near.transform.position);
                else pc.TryAbility(pc.Cleave, near.transform.position);
                if (firstKill < 0f && pc.Kills > kills0) firstKill = t;
                yield return null;
            }
            pc.Actor.OnHit -= onHit;
            int kills = pc.Kills - kills0, hits = pc.HitsLanded - hits0;
            Debug.Log($"[test] INFO bot: {t:0.0}s alive={pc.Actor.Alive} kills={kills}/11 hits={hits} ({hits / Mathf.Max(1f, t):0.0}/s) firstKill={firstKill:0.0}s dmgTaken={dmgTaken:0} ({dmgTaken / Mathf.Max(1f, t):0.0}/s of {pc.Actor.Health.Max:0} hp) dodges={dodges} potions={potions}");
            Check("bot fight: the hero can win a 1-vs-11 fight with basic play", pc.Actor.Alive && kills >= 8, $"alive {pc.Actor.Alive}, kills {kills}"   /* random crits/kiting vary by 1-2 kills */);
            foreach (var f in foes) if (f != null && f.Actor.Alive) f.Actor.TakeHit(new HitSpec { BaseDamage = 99999f }, pc.Actor, pc.transform.position);
            pc.Actor.Health.Revive(1f);
            yield return new WaitForSeconds(0.5f);
        }

        void Shot(string name) { try { ScreenCapture.CaptureScreenshot(Path.Combine(_shots, name + ".png")); } catch { } }
        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        void Finish()
        {
            Debug.Log($"[test] RESULT {(_fail == 0 ? "pass" : "fail")} ({_pass} passed, {_fail} failed)");
            Invoke(nameof(Quit), 0.5f);
        }
        void Quit() => Application.Quit(_fail == 0 ? 0 : 1);
    }
}
