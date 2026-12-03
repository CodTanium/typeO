// Core rule tests: one line per check, RESULT pass|fail at the end (exit code 0|1).
using System;
using System.Collections.Generic;
using System.Linq;
using TypeO.Core;

static class Program
{
    static int _pass, _fail;
    static void Check(string name, bool ok, string detail = "")
    {
        if (ok) _pass++; else _fail++;
        Console.WriteLine($"[test] {(ok ? "PASS" : "FAIL")} {name}{(ok || detail == "" ? "" : "  -> " + detail)}");
    }
    static bool Near(float a, float b, float eps = 0.01f) => Math.Abs(a - b) <= eps;

    /// <summary>"dotnet run -- export &lt;dir&gt;": write enemies.json + warden.json (Unity JsonUtility format: public fields, enums as numbers).</summary>
    static int Export(string dir)
    {
        System.IO.Directory.CreateDirectory(dir);
        var o = new System.Text.Json.JsonSerializerOptions { IncludeFields = true, WriteIndented = true };
        var enemies = new { Enemies = new List<EnemyDef>(EnemyDef.Defaults.Values) };
        var kit = new { Abilities = new[] { WardenKit.Cleave(), WardenKit.Sunder(), WardenKit.LeapStrike(), WardenKit.IronShout() } };
        System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "enemies.json"), System.Text.Json.JsonSerializer.Serialize(enemies, o));
        System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "warden.json"), System.Text.Json.JsonSerializer.Serialize(kit, o));
        Console.WriteLine($"exported {EnemyDef.Defaults.Count} enemies + 4 abilities -> {dir}");
        return 0;
    }

    /// <summary>"dotnet run -- map &lt;file.svg&gt; seed1 seed2 ...": draw dungeon layouts side by side (rooms coloured by kind).</summary>
    static int Map(string file, int[] seeds)
    {
        const int s = 6; var sb = new System.Text.StringBuilder();
        int w = 64 * s + 20;
        sb.Append($"<svg xmlns='http://www.w3.org/2000/svg' width='{w * seeds.Length}' height='{64 * s + 40}' style='background:#111'>");
        for (int k = 0; k < seeds.Length; k++)
        {
            var d = DungeonLayout.Generate(seeds[k]); int ox = k * w + 10;
            sb.Append($"<text x='{ox}' y='{64 * s + 30}' fill='#ccc' font-family='sans-serif' font-size='14'>seed {seeds[k]}: {d.Rooms.Count} rooms</text>");
            for (int x = 0; x < d.Width; x++) for (int y = 0; y < d.Height; y++)
                if (d.Cells[x, y] != 0) sb.Append($"<rect x='{ox + x * s}' y='{10 + y * s}' width='{s}' height='{s}' fill='{(d.Cells[x, y] == 1 ? "#555" : "#3a3a3a")}'/>");
            foreach (var r in d.Rooms)
            {
                string c = r.Kind switch { RoomKind.Start => "#3c3", RoomKind.Boss => "#e33", RoomKind.Key => "#fd3", RoomKind.Elite => "#f80", RoomKind.Treasure => "#39f", RoomKind.Ambush => "#a5a", _ => "#888" };
                sb.Append($"<rect x='{ox + r.X * s}' y='{10 + r.Y * s}' width='{r.W * s}' height='{r.H * s}' fill='none' stroke='{c}' stroke-width='2'/>");
                sb.Append($"<text x='{ox + r.X * s + 3}' y='{10 + r.Y * s + 13}' fill='{c}' font-family='sans-serif' font-size='11'>{r.Kind} d{r.Depth}</text>");
            }
            foreach (var (x, y) in d.Entrances(d.Boss)) sb.Append($"<rect x='{ox + x * s}' y='{10 + y * s}' width='{s}' height='{s}' fill='#f0f'/>");
        }
        sb.Append("</svg>");
        System.IO.File.WriteAllText(file, sb.ToString());
        Console.WriteLine("map -> " + file);
        return 0;
    }

    static int Main(string[] args)
    {
        if (args.Length >= 2 && args[0] == "export") return Export(args[1]);
        if (args.Length >= 3 && args[0] == "map") return Map(args[1], args.Skip(2).Select(int.Parse).ToArray());
        // --- RNG is deterministic
        var r1 = new Rng(42); var r2 = new Rng(42);
        bool same = true; for (int i = 0; i < 100; i++) same &= r1.NextUInt() == r2.NextUInt();
        Check("rng deterministic", same);
        var r3 = new Rng(7); bool inRange = true; for (int i = 0; i < 1000; i++) { var f = r3.Next01(); inRange &= f >= 0f && f < 1f; }
        Check("rng 0..1", inRange);

        // --- Stats: (base + flat) * (1 + pct), mods removable by source
        var s = new Stats().Set(StatId.MaxHealth, 100f);
        s.Add(new StatMod(StatId.MaxHealth, 20f, 0.5f, "ring"));
        Check("stats flat+pct", Near(s[StatId.MaxHealth], 180f), s[StatId.MaxHealth].ToString());
        s.RemoveSource("ring");
        Check("stats remove source", Near(s[StatId.MaxHealth], 100f));

        // --- Damage: armor only reduces physical, resist caps at 75%, vulnerable +20%
        var def = new Stats().Set(StatId.MaxHealth, 100f).Set(StatId.Armor, 200f).Set(StatId.ResistFire, 2f);
        var rng = new Rng(1);
        var phys = DamageCalc.Resolve(new HitSpec { BaseDamage = 100f, Type = DamageType.Physical }, null, def, null, rng);
        Check("armor 200 halves physical", Near(phys.Amount, 50f), phys.Amount.ToString());
        var fire = DamageCalc.Resolve(new HitSpec { BaseDamage = 100f, Type = DamageType.Fire }, null, def, null, rng);
        Check("resist capped at 75%", Near(fire.Amount, 25f), fire.Amount.ToString());
        var st = new StatusSet(); st.AddVulnerable(2f);
        var vul = DamageCalc.Resolve(new HitSpec { BaseDamage = 100f, Type = DamageType.Cold }, null, new Stats(), st, rng);
        Check("vulnerable +20%", Near(vul.Amount, 120f), vul.Amount.ToString());
        var atk = new Stats().Set(StatId.CritChance, 1f);
        var cr = DamageCalc.Resolve(new HitSpec { BaseDamage = 100f, Type = DamageType.Cold }, atk, new Stats(), null, rng);
        Check("crit x1.5", cr.Crit && Near(cr.Amount, 150f), cr.Amount.ToString());
        var heavy = DamageCalc.Resolve(new HitSpec { BaseDamage = 1f, Force = 10f }, null, new Stats().Set(StatId.Mass, 4f), null, rng);
        Check("knockback = force / mass", Near(heavy.Force, 2.5f), heavy.Force.ToString());
        Check("hit-stop heavy > light", DamageCalc.HitStop(1f, false) > DamageCalc.HitStop(0.2f, false) && DamageCalc.HitStop(1f, false) <= 0.16f);

        // --- Health + poise: poise break -> stagger, i-frames block damage, death fires once
        var hs = new Stats().Set(StatId.MaxHealth, 100f).Set(StatId.MaxPoise, 30f);
        var h = new HealthModel(hs);
        int deaths = 0; h.Died += () => deaths++;
        var react1 = h.Apply(new DamageResult { Amount = 10f, PoiseDamage = 20f });
        var react2 = h.Apply(new DamageResult { Amount = 10f, PoiseDamage = 20f });
        Check("flinch then stagger on poise break", react1 == HitReaction.Flinch && react2 == HitReaction.Stagger && h.Staggered);
        h.InvulnerableTime = 0.2f;
        Check("i-frames block damage", h.Apply(new DamageResult { Amount = 50f }) == HitReaction.None && Near(h.Health, 80f));
        h.Tick(0.3f);
        h.Apply(new DamageResult { Amount = 500f }); h.Apply(new DamageResult { Amount = 5f });
        Check("death once", h.Dead && deaths == 1);

        // --- Status: 5 chill = freeze, freeze ends, then short immunity; poison stacks; burn ticks
        var ss = new StatusSet();
        for (int i = 0; i < 5; i++) ss.AddChill(1f);
        Check("5 chill -> frozen", ss.Frozen && ss.MoveFactor == 0f);
        ss.Tick(StatusSet.FreezeDuration + 0.01f);
        ss.AddChill(5f);
        Check("freeze immunity after thaw", !ss.Frozen);
        ss.AddPoison(10f, 2f); ss.AddPoison(10f, 2f);
        var (f1, p1) = ss.Tick(1f);
        Check("poison stacks (20 dps)", Near(p1, 20f), p1.ToString());
        ss.AddBurn(8f, 0.5f); var (f2, _) = ss.Tick(1f);
        Check("burn stops at its time", Near(f2, 4f), f2.ToString());

        // --- Resource
        var fury = new ResourcePool(100f, 0f, 10f, 2f);
        fury.Gain(8f); fury.Gain(30f);
        Check("fury gain", Near(fury.Value, 38f));
        Check("fury spend blocks when short", !fury.TrySpend(40f) && fury.TrySpend(30f) && Near(fury.Value, 8f));
        fury.Tick(1f); Check("no decay inside delay", Near(fury.Value, 8f)); fury.Tick(2f); Check("decay after delay", fury.Value < 8f);

        // --- Attack runner: phases, single active frame, buffered combo, cancel window
        var cleave = WardenKit.Cleave();
        var run = new AttackRunner();
        run.Request(cleave);
        int activeFrames = 0; float t = 0f; bool chained = false;
        const float dt = 1f / 120f;
        while (t < 1.5f)
        {
            run.Tick(dt); t += dt;
            if (run.ActiveStarted) activeFrames++;
            if (activeFrames == 1 && run.Phase == AttackPhase.Recovery && !chained) { run.Request(cleave); chained = true; }
        }
        Check("buffered combo -> 2 hits", activeFrames == 2, activeFrames.ToString());
        Check("runner returns to idle", !run.Busy);
        var run2 = new AttackRunner(); run2.Request(cleave); run2.Tick(0.01f);
        Check("request in windup is buffered, not instant", !run2.Request(cleave) && run2.Phase == AttackPhase.Windup);
        var run3 = new AttackRunner(); run3.Request(cleave); run3.Interrupt();
        Check("interrupt (stagger) cancels attack", !run3.Busy);
        var fast = new AttackRunner { Speed = 2f }; fast.Request(cleave); float tf = 0f;
        while (fast.Busy && tf < 2f) { fast.Tick(dt); tf += dt; }
        Check("attack speed 2x halves time", Near(tf, (cleave.Windup + cleave.Active + cleave.Recovery) / 2f, 0.03f), tf.ToString());

        // --- Cooldowns with CDR cap
        var cd = new Cooldowns(); cd.Start("leap", 8f, 0.9f);
        Check("cdr capped at 60%", Near(cd.Left("leap"), 3.2f)); cd.Tick(3.3f); Check("cooldown ready", cd.Ready("leap"));

        // --- Arc hit test
        Check("arc: in front hit", HitShapes.InArc(0, 0, 0, 1, 0, 2, 2.4f, 150f));
        Check("arc: behind missed", !HitShapes.InArc(0, 0, 0, 1, 0, -2, 2.4f, 150f));
        Check("arc: out of range missed", !HitShapes.InArc(0, 0, 0, 1, 0, 3.5f, 2.4f, 150f));
        Check("arc: big target at edge hit", HitShapes.InArc(0, 0, 0, 1, 2.0f, 0.5f, 2.4f, 150f, 1.0f));

        // --- Elites + boss phases
        var es = EnemyDef.Defaults["husk"].ToStats(); Elites.ApplyAll(es, new[] { EliteAffix.Warded });
        Check("elite x2.5 health + warded DR", Near(es[StatId.MaxHealth], 100f) && Near(es[StatId.DamageReduction], 0.35f));
        var es2 = EnemyDef.Defaults["husk"].ToStats(); Elites.ApplyAll(es2, new[] { EliteAffix.Warded, EliteAffix.Swift });
        Check("2 affixes: health bonus applied once (x2.5, not x4)", Near(es2[StatId.MaxHealth], 100f), es2[StatId.MaxHealth].ToString());
        var aff = Elites.Roll(new Rng(3), 2); Check("elite rolls 2 distinct affixes", aff.Length == 2 && aff[0] != aff[1]);
        Check("boss phases 1/2/3", BossPhases.PhaseFor(0.9f) == 1 && BossPhases.PhaseFor(0.5f) == 2 && BossPhases.PhaseFor(0.1f) == 3);

        // --- Progression + loot distribution
        var pr = new Progression(); int ups = 0; pr.LevelUp += _ => ups++;
        pr.AddXp(Progression.XpToNext(1) + Progression.XpToNext(2) + 1f);
        Check("xp -> level 3, 2 points", pr.Level == 3 && pr.SkillPoints == 2 && ups == 2);
        var lr = new Rng(99); var counts = new Dictionary<Rarity, int>();
        for (int i = 0; i < 10000; i++) { var rr = Loot.RollRarity(lr); counts[rr] = counts.TryGetValue(rr, out var c) ? c + 1 : 1; }
        Check("loot: common most, legendary rare (~2%)", counts[Rarity.Common] > 5000 && counts.GetValueOrDefault(Rarity.Legendary) is > 80 and < 350, string.Join(",", counts));
        Check("boss never drops common", !Loot.RollRarity(new Rng(5), 0f, true).Equals(Rarity.Common));
        bool modsOk = true; var ir = new Rng(11);
        for (int i = 0; i < 500; i++)
        {
            var it = Loot.Roll(ir, 10);
            int lo = it.Rarity == Rarity.Common ? 0 : it.Rarity == Rarity.Magic ? 1 : it.Rarity == Rarity.Rare ? 3 : 4;
            int hi = it.Rarity == Rarity.Common ? 0 : it.Rarity == Rarity.Magic ? 2 : 4;
            modsOk &= it.Mods.Count >= lo && it.Mods.Count <= hi && it.Power > 0f;
        }
        Check("item affix count matches rarity (500 rolls)", modsOk);

        // --- Potions
        var ph = new HealthModel(new Stats().Set(StatId.MaxHealth, 100f)); var belt = new PotionBelt();
        Check("no potion at full health", !belt.TryDrink(ph) && belt.Charges == 3);
        ph.Apply(new DamageResult { Amount = 70f });
        Check("potion heals 40%", belt.TryDrink(ph) && Near(ph.Health, 70f) && belt.Charges == 2);
        Check("potion cooldown blocks spam", !belt.TryDrink(ph));
        belt.Tick(1.1f); belt.TryDrink(ph); belt.Tick(1.1f); ph.Apply(new DamageResult { Amount = 50f }); belt.TryDrink(ph);
        bool emptyRefused = belt.Charges == 0 && !belt.TryDrink(ph);
        belt.Refill(5);
        Check("empty belt refuses, refill caps at max", emptyRefused && belt.Charges == 3);

        // --- Inventory + equipment
        var ps = WardenKit.BaseStats(); var inv = new Inventory(ps, 3);
        float arm0 = ps[StatId.Armor];
        var helm = new Item { Name = "Helm A", Slot = ItemSlot.Helm, Rarity = Rarity.Rare, Power = 50f }; helm.Mods.Add(new StatMod(StatId.Armor, 20f, 0f, "item"));
        var helm2 = new Item { Name = "Helm B", Slot = ItemSlot.Helm, Rarity = Rarity.Magic, Power = 30f }; helm2.Mods.Add(new StatMod(StatId.Armor, 10f, 0f, "item"));
        Check("bag add", inv.Add(helm) && inv.Add(helm2) && inv.Bag.Count == 2);
        inv.Equip(helm);
        Check("equip applies mods", Near(ps[StatId.Armor], arm0 + 20f) && inv.Bag.Count == 1);
        Check("compare: weaker helm = negative", inv.Compare(helm2) < 0f);
        inv.Equip(helm2);
        Check("swap: old item back in bag, only new mods", Near(ps[StatId.Armor], arm0 + 10f) && inv.Bag.Contains(helm));
        Check("unequip removes mods", inv.Unequip(ItemSlot.Helm) && Near(ps[StatId.Armor], arm0));
        inv.Add(new Item { Slot = ItemSlot.Ring });
        Check("bag full refuses", inv.Full && !inv.Add(new Item()));
        int mats = inv.Salvage(helm); Check("salvage rare -> 5 materials", mats == 5 && inv.Materials == 5);

        // --- Skill tree: tiers, prerequisites, stat + ability mods, respec
        var ts = WardenKit.BaseStats(); var tree = new SkillTree(ts, SkillTree.WardenTree());
        Check("tier 1 locked at 0 points", !tree.CanSpend("vigor", out _));
        tree.Spend("iron_skin"); tree.Spend("iron_skin"); tree.Spend("honed_edge");
        Check("iron skin x2 = +50 armor", Near(ts[StatId.Armor], 60f + 50f));
        Check("tier 1 open after 3 points", tree.CanSpend("vigor", out _) && tree.CanSpend("crushing_sunder", out _));
        Check("max rank respected", tree.Spend("honed_edge") && tree.Spend("honed_edge") && !tree.Spend("honed_edge"));
        var cl = tree.Modify(WardenKit.Cleave());
        Check("ability mod: cleave +45% (3 ranks)", Near(cl.Damage, 18f * 1.45f) && Near(WardenKit.Cleave().Damage, 18f));
        Check("unbroken needs tier 2 (6 pts) + iron skin 2", !tree.CanSpend("unbroken", out _));
        tree.Spend("vigor"); Check("unbroken opens at 6 points", tree.CanSpend("unbroken", out _));
        int back = tree.Reset(); Check("respec returns points + removes mods", back == 6 && Near(ts[StatId.Armor], 60f));

        // --- Save: round trip, checksum, backup fallback, version guard
        var sd = new SaveData { Level = 7, Xp = 123.5f, SkillPoints = 2, Gold = 99, Materials = 4, Map = "Arena", HealthFraction = 0.5f };
        sd.Tree["iron_skin"] = 2; sd.Bag.Add(Loot.Roll(new Rng(4), 6)); sd.Equipped.Add(helm2);
        var txt = sd.Serialize(); var back2 = SaveData.Parse(txt, out var perr);
        Check("save round trip", back2 != null && back2.Level == 7 && Near(back2.Xp, 123.5f) && back2.Tree["iron_skin"] == 2 && back2.Bag.Count == 1 && back2.Equipped[0].Mods.Count == 1, perr);
        Check("tampered save rejected", SaveData.Parse(txt.Replace("gold=99", "gold=99999"), out var terr) == null && terr == "checksum mismatch");
        var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "typeo-savetest-" + Environment.ProcessId);
        var sp = System.IO.Path.Combine(dir, "save.txt");
        SaveData.WriteFile(sp, sd); sd.Level = 8; SaveData.WriteFile(sp, sd);
        System.IO.File.WriteAllText(sp, "garbage");   // simulate a crash that corrupted the main file
        var rec = SaveData.ReadFile(sp, out var src, out _);
        Check("corrupt save -> backup loads", rec != null && src == "backup" && rec.Level == 7, src);
        var future = new SaveData { Version = 99 }.Serialize();
        Check("newer save version refused", SaveData.Parse(future, out _) == null);
        var prg = new Progression(); prg.Restore(back2.Level, back2.Xp, back2.SkillPoints);
        Check("progression restore", prg.Level == 7 && prg.SkillPoints == 2);

        // --- Dungeon generator: 200 seeds
        bool allOk = true; string bad = "";
        for (int seed = 1; seed <= 200; seed++)
        {
            var dg = DungeonLayout.Generate(seed);
            bool ok = dg.Rooms.Count >= 7
                && dg.Rooms.Count(r => r.Kind == RoomKind.Boss) == 1 && dg.Rooms.Count(r => r.Kind == RoomKind.Key) == 1
                && dg.FloorConnected()
                && dg.Boss.Depth == dg.Rooms.Max(r => r.Depth)
                && !dg.ReachableWithoutKey().Contains(dg.Boss.Id)
                && dg.ReachableWithoutKey().Contains(dg.Rooms.First(r => r.Kind == RoomKind.Key).Id);
            var sealedFlood = dg.FloodFrom(dg.Start.CenterX, dg.Start.CenterY, dg.Boss);
            ok &= dg.Rooms.Where(r => r != dg.Boss).All(r => sealedFlood[r.CenterX, r.CenterY]);
            for (int i = 0; i < dg.Rooms.Count && ok; i++) for (int j = i + 1; j < dg.Rooms.Count; j++) ok &= !dg.Rooms[i].Overlaps(dg.Rooms[j], 0);
            if (!ok) { allOk = false; bad = seed.ToString(); break; }
        }
        Check("dungeon: 200 seeds valid (connected, boss deepest + sealed, key reachable, no overlap)", allOk, "seed " + bad);
        var g1 = DungeonLayout.Generate(42); var g2 = DungeonLayout.Generate(42);
        Check("dungeon: same seed same layout", g1.Rooms.Count == g2.Rooms.Count && g1.Rooms.Zip(g2.Rooms, (a, b) => a.X == b.X && a.Y == b.Y && a.Kind == b.Kind).All(x => x));
        Check("dungeon: different seeds differ", DungeonLayout.Generate(1).Rooms[0].X != DungeonLayout.Generate(2).Rooms[0].X || DungeonLayout.Generate(1).Rooms.Count != DungeonLayout.Generate(2).Rooms.Count);

        // --- Open world generator
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var wl = WorldLayout.Generate(7);
        Check("world generates < 5 s", sw.ElapsedMilliseconds < 5000, sw.ElapsedMilliseconds + " ms");
        var campsW = wl.Places.Where(p => p.Kind == PlaceKind.Camp).ToList();
        Check("world: 14 camps + village + dungeon + ruins", campsW.Count == 14 && wl.Places.Count(p => p.Kind == PlaceKind.Dungeon) == 1 && wl.Places.Count(p => p.Kind == PlaceKind.Ruin) >= 3, $"camps {campsW.Count}");
        bool hOk = true; foreach (var hv in wl.Height) hOk &= hv >= 0f && hv <= 1f;
        Check("world: heights in 0..1", hOk);
        float vy = wl.HeightAt(wl.Village.X, wl.Village.Z), vmax = 0f;
        for (float a = 0; a < 6.28f; a += 0.5f) vmax = Math.Max(vmax, Math.Abs(wl.HeightAt(wl.Village.X + (float)Math.Cos(a) * 25f, wl.Village.Z + (float)Math.Sin(a) * 25f) - vy));
        Check("world: village is flat (< 1 m within 25 m)", vmax < 1f, vmax.ToString("0.00"));
        Check("world: every place reachable by road", wl.Places.Where(p => p.Kind != PlaceKind.Village).All(wl.ReachableByRoad));
        bool spaced = true; for (int i = 0; i < campsW.Count; i++) for (int j = i + 1; j < campsW.Count; j++) spaced &= Math.Sqrt(Math.Pow(campsW[i].X - campsW[j].X, 2) + Math.Pow(campsW[i].Z - campsW[j].Z, 2)) > 40;
        Check("world: camps spaced > 40 m", spaced);
        var near = campsW.OrderBy(p => Math.Abs(p.X - wl.Village.X) + Math.Abs(p.Z - wl.Village.Z)).First(); var farC = campsW.OrderBy(p => Math.Abs(p.X - wl.Village.X) + Math.Abs(p.Z - wl.Village.Z)).Last();
        Check("world: far camps are harder (tier)", farC.Tier > near.Tier, $"{near.Tier} -> {farC.Tier}");
        Check("world: lots of scatter, none on roads", wl.Props.Count > 1000 && !wl.Props.Any(s => wl.IsRoad(s.X, s.Z)), wl.Props.Count.ToString());
        Check("world: deterministic", WorldLayout.Generate(7).Props.Count == wl.Props.Count);
        var marks = wl.Landmarks.ToList();
        Check("world: 40+ landmarks (shrines, graves, farms, stones, wrecks, outposts, pools)", marks.Count >= 40, marks.Count.ToString());
        Check("world: every region has 4+ landmarks", Enum.GetValues(typeof(Region)).Cast<Region>().All(r => marks.Count(m => m.Region == r) >= 4 || r == Region.Village),
              string.Join(" ", Enum.GetValues(typeof(Region)).Cast<Region>().Select(r => $"{r}:{marks.Count(m => m.Region == r)}")));
        Check("world: 7 landmark kinds used", marks.Select(m => m.Kind).Distinct().Count() >= 7, marks.Select(m => m.Kind).Distinct().Count().ToString());
        Check("world: 60+ roaming packs, none within 70 m of the village", wl.Packs.Count >= 60 && wl.Packs.All(q => Math.Sqrt((q.X - wl.Village.X) * (q.X - wl.Village.X) + (q.Z - wl.Village.Z) * (q.Z - wl.Village.Z)) >= 70), wl.Packs.Count.ToString());
        Check("world: far packs are bigger/harder", wl.Packs.Where(q => q.Tier >= 3).DefaultIfEmpty().Average(q => q.Count) > wl.Packs.Where(q => q.Tier == 1).DefaultIfEmpty().Average(q => q.Count));
        string[] regional = { "frost_revenant", "mire_lurker", "ash_cinder" };
        Check("enemies: regional kinds exist with an element + a real model", regional.All(id => EnemyDef.Defaults.TryGetValue(id, out var d) && d.HitType != DamageType.Physical && EnemyDef.ModelKnown(d.ModelId)));
        Check("enemies: every region mixes 3+ monster kinds in its packs (owner packs 2026-12-03)", new[] { Region.Gloamwood, Region.AshenReach, Region.SunkenMire, Region.Frostreach }.All(r => wl.Packs.Where(q => q.Region == r).Select(q => q.EnemyId).Distinct().Count() >= 3),
              string.Join(" ", new[] { Region.Gloamwood, Region.AshenReach, Region.SunkenMire, Region.Frostreach }.Select(r => r + ":" + string.Join("/", wl.Packs.Where(q => q.Region == r).Select(q => q.EnemyId).Distinct()))));
        Check("enemies: every kind points at a known model", EnemyDef.Defaults.Values.All(d => EnemyDef.ModelKnown(d.ModelId)));
        var wrong = campsW.Where(cp => !WorldLayout.RegionKinds(cp.Region).Contains(cp.EnemyId)).ToList();
        Check("world: regional camps hold their region's monsters", wrong.Count == 0 && campsW.Select(cp => cp.EnemyId).Distinct().Count() >= 4,
              wrong.Count > 0 ? string.Join(" ", wrong.Select(cp => cp.Region + ":" + cp.EnemyId)) : string.Join("/", campsW.Select(cp => cp.EnemyId).Distinct()));
        Check("enemies: every regional kind exists", Enum.GetValues(typeof(Region)).Cast<Region>().All(r => WorldLayout.RegionKinds(r).All(EnemyDef.Defaults.ContainsKey)));

        // --- Quests
        var ql = new QuestLog(QuestLog.ForWorld(wl));
        Check("quests: chain locked until previous done", ql.CanStart("main1") && !ql.CanStart("main2"));
        ql.Start("main1"); ql.Start("side_hunt");
        ql.Event(ObjectiveKind.Kill, "husk", 19);
        Check("quests: kill counting", ql.Defs["side_hunt"].Objectives[0].Have == 19 && ql.Get("side_hunt") == QuestState.Active);
        ql.Event(ObjectiveKind.Kill, "husk", 5);
        Check("quests: ready at goal (capped)", ql.Get("side_hunt") == QuestState.ReadyToTurnIn && ql.Defs["side_hunt"].Objectives[0].Have == 20);
        Check("quests: turn in at the giver pays reward", ql.TurnInAt("captain")?.Id == "side_hunt" && ql.TurnIn("side_hunt").xp == 120 && ql.Get("side_hunt") == QuestState.Done);
        ql.Event(ObjectiveKind.ClearCamp, campsW.OrderBy(p => p.Tier).ThenBy(p => Math.Abs(p.X - wl.Village.X) + Math.Abs(p.Z - wl.Village.Z)).First().Id.ToString());
        Check("quests: clear camp completes main1, unlocks main2 after turn-in", ql.Get("main1") == QuestState.ReadyToTurnIn && ql.TurnIn("main1").xp > 0 && ql.CanStart("main2"));
        var snapQ = ql.Snapshot(); var ql2 = new QuestLog(QuestLog.ForWorld(wl)); ql2.Restore(snapQ);
        Check("quests: snapshot restore", ql2.Get("main1") == QuestState.Done && ql2.Get("side_hunt") == QuestState.Done);
        Check("quests: wildcard camp objective", ql2.Start("side_camps") && ql2.Defs["side_camps"].Objectives[0].Target == "*");

        Console.WriteLine($"RESULT {(_fail == 0 ? "pass" : "fail")} ({_pass} passed, {_fail} failed)");
        return _fail == 0 ? 0 : 1;
    }
}
