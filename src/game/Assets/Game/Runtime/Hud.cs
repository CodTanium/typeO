using System.Collections.Generic;
using TypeO.Core;
using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// Placeholder HUD (IMGUI: no assets, no fonts to break). Health + Fury globes, skill bar with cooldowns,
    /// XP bar, boss bar, toasts, controls help (F1). Art: UiArt (globes, bronze frames), drawn in code.
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        static Hud _inst;
        readonly List<(string text, float until)> _toasts = new List<(string, float)>();
        bool _help = true, _helpPinned;
        Texture2D _white;
        public static EnemyBrain Boss;

        void Awake() { _inst = this; _white = Texture2D.whiteTexture; }
        public static void Toast(string t) { if (_inst != null) _inst._toasts.Add((t, Time.unscaledTime + 2.5f)); }

        bool _inv, _tree; Vector2 _invScroll;
        static float SW = 1600, SH = 900;   // screen size in scaled UI units
        /// <summary>True while a menu is open: the player ignores mouse clicks (no walking under the UI).</summary>
        public static bool PanelOpen => _inst != null && (_inst._inv || _inst._tree);
        static readonly Color[] RarityCol = { new Color(0.8f, 0.8f, 0.8f), new Color(0.4f, 0.6f, 1f), new Color(1f, 0.9f, 0.3f), new Color(1f, 0.55f, 0.1f), new Color(0.85f, 0.7f, 0.4f), new Color(1f, 0.2f, 0.2f) };

        void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current; if (kb == null) return;
            if (kb.f1Key.wasPressedThisFrame) { _help = !_help; _helpPinned = _help; }
            if (kb.iKey.wasPressedThisFrame) _inv = !_inv;
            if (kb.kKey.wasPressedThisFrame) _tree = !_tree;
        }

        // ------------------------------------------------------------------ inventory (owner 2026-12-03: Diablo-style layout)
        // header plate + emblem; stats column (left) + paper doll with the hero rendered live and 8 equipment slots (right);
        // bag grid below (10 columns, rarity-coloured cells, green arrow = upgrade); tooltip with mods + comparison.
        // Click a bag item = equip, right click = salvage, click an equipped slot = take it off.
        bool _details;
        public static int InvSlotsDrawn, BagCellsDrawn;   // for the game test
        public static void OpenInventory(bool open) { if (_inst != null) _inst._inv = open; }
        static readonly Color Bone = new Color(0.93f, 0.86f, 0.72f), Gold = new Color(1f, 0.82f, 0.45f), Dim = new Color(0.8f, 0.72f, 0.58f);
        static readonly Color[] RarityBg = { new Color(0.35f, 0.33f, 0.3f), new Color(0.15f, 0.3f, 0.75f), new Color(0.75f, 0.62f, 0.1f), new Color(0.8f, 0.38f, 0.05f), new Color(0.55f, 0.45f, 0.2f), new Color(0.7f, 0.08f, 0.08f) };
        Item _tip; float _tipDelta; bool _tipEquipped;

        void LateUpdate() { if (_inv && PlayerController.Instance != null) HeroPortrait.Tick(PlayerController.Instance.transform); }

        static GUIStyle _title, _stat, _statR, _tipName, _tipLine;
        static GUIStyle Title() => _title ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, fontStyle = FontStyle.Bold, normal = { textColor = Gold } };
        static GUIStyle StatL() => _stat ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontSize = 13, normal = { textColor = Dim } };
        static GUIStyle StatR() => _statR ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, fontSize = 13, fontStyle = FontStyle.Bold, normal = { textColor = Bone } };
        static GUIStyle TipName() => _tipName ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, fontStyle = FontStyle.Bold, wordWrap = true };
        static GUIStyle TipLine() => _tipLine ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontSize = 12, wordWrap = true, normal = { textColor = Bone } };

        static string SlotIcon(ItemSlot s) => "slot_" + s.ToString().ToLowerInvariant();

        void InventoryPanel(PlayerController pc)
        {
            var inv = pc.Inventory; var st = pc.Actor.Stats;
            const float w = 440f;
            int rows = Mathf.CeilToInt(inv.Capacity / 10f);
            float h = 44f + 300f + 34f + rows * 41f + 22f;
            const float zoom = 1.25f;   // the window is drawn 1.25x larger around the top-right corner (first version was too small)
            float x = SW - w - 16f, y = Mathf.Max(30f, Mathf.Min(60f, (SH - 190f) / zoom - h));
            _tip = null;
            var keep = GUI.matrix; GUIUtility.ScaleAroundPivot(new Vector2(zoom, zoom), new Vector2(SW, 0f));
            try { InventoryBody(pc, inv, st, w, h, rows, x, y); } finally { GUI.matrix = keep; }
        }

        void InventoryBody(PlayerController pc, Inventory inv, Stats st, float w, float h, int rows, float x, float y)
        {
            // frame: dark body + bronze frame + header plate with the emblem medallion
            UiArt.Draw(new Rect(x, y, w, h), UiArt.Frame, new Color(0.9f, 0.85f, 0.8f, 0.97f));
            UiArt.Draw(new Rect(x + 8, y + 8, w - 16, 34), UiArt.Bar, new Color(0.22f, 0.12f, 0.08f, 0.95f));
            UiArt.Draw(new Rect(x + 8, y + 41, w - 16, 2), UiArt.Bar, new Color(0.9f, 0.68f, 0.35f, 0.8f));
            UiText.Label(new Rect(x, y + 8, w, 34), "INVENTORY", Title());
            var med = new Rect(x + w * 0.5f - 22f, y - 34f, 44f, 44f);   // medallion sits above the title bar
            UiArt.Draw(med, UiArt.Orb, new Color(0.12f, 0.07f, 0.05f, 0.98f)); UiArt.Draw(med, UiArt.Ring, Color.white);
            var em = UiArt.Icon("emblem"); if (em != null) UiArt.Draw(new Rect(med.x + 10, med.y + 10, 24, 24), em, Gold);

            // ---- stats column
            float sx = x + 14f, sy = y + 54f, sw = 150f;
            UiArt.Draw(new Rect(sx - 4, sy - 4, sw + 8, 292f), UiArt.Bar, new Color(0.08f, 0.06f, 0.05f, 0.85f));
            void Row(string k, string v) { UiText.Label(new Rect(sx + 2, sy, sw, 20), k, StatL()); UiText.Label(new Rect(sx, sy, sw - 4, 20), v, StatR()); sy += 21f; }
            Row("Level", pc.Progress.Level.ToString());
            Row("Health", Mathf.CeilToInt(pc.Actor.Health.Max).ToString());
            Row("Armor", st[StatId.Armor].ToString("0"));
            Row("Damage", "+" + (st[StatId.Damage] * 100f).ToString("0") + "%");
            Row("Crit", (st[StatId.CritChance] * 100f).ToString("0.0") + "%");
            Row("Atk speed", (1f + st[StatId.AttackSpeed]).ToString("0.00"));
            sy += 4f;
            if (GUI.Button(new Rect(sx + 20, sy, sw - 40, 22), _details ? "Less" : "Details")) _details = !_details;
            sy += 28f;
            if (_details)
            {
                Row("Crit dmg", "+" + (st[StatId.CritDamage] * 100f).ToString("0") + "%");
                Row("Move", st[StatId.MoveSpeed].ToString("0.0"));
                Row("Cooldown", "-" + (st[StatId.CooldownReduction] * 100f).ToString("0") + "%");
                Row("Fury gain", "+" + (st[StatId.ResourceGen] * 100f).ToString("0") + "%");
                Row("Res fire", (st[StatId.ResistFire] * 100f).ToString("0") + "%");
                Row("Res cold", (st[StatId.ResistCold] * 100f).ToString("0") + "%");
                Row("Res poison", (st[StatId.ResistPoison] * 100f).ToString("0") + "%");
            }
            else Row("Materials", inv.Materials.ToString());
            // gold, at the foot of the column
            var gy = y + 54f + 292f - 30f;
            UiArt.Draw(new Rect(sx, gy, sw, 24), UiArt.Frame, Color.white);
            var coin = UiArt.Icon("coins"); if (coin != null) UiArt.Draw(new Rect(sx + 6, gy + 4, 16, 16), coin, Gold);
            UiText.Label(new Rect(sx, gy + 2, sw - 8, 20), inv.Gold.ToString("N0"), StatR());

            // ---- paper doll: hero picture + slots around him
            float dx = x + 178f, dy = y + 50f, dw = w - 178f - 12f, dh = 296f, cx = dx + dw * 0.5f;
            UiArt.Draw(new Rect(dx, dy, dw, dh), UiArt.Bar, new Color(0.06f, 0.045f, 0.04f, 0.9f));
            var pic = HeroPortrait.Picture;
            if (pic != null) { var old = GUI.color; GUI.color = new Color(1f, 1f, 1f, 0.95f); GUI.DrawTexture(new Rect(cx - 84f, dy + 6f, 168f, 224f), pic, ScaleMode.ScaleAndCrop); GUI.color = old; }
            DollSlot(inv, ItemSlot.Helm, new Rect(cx - 26f, dy + 6f, 52f, 52f));
            DollSlot(inv, ItemSlot.Amulet, new Rect(cx + 40f, dy + 16f, 42f, 42f));
            DollSlot(inv, ItemSlot.Chest, new Rect(cx - 31f, dy + 66f, 62f, 78f));
            DollSlot(inv, ItemSlot.Gloves, new Rect(dx + 8f, dy + 74f, 54f, 60f));
            DollSlot(inv, ItemSlot.Ring, new Rect(dx + dw - 54f, dy + 88f, 44f, 44f));
            DollSlot(inv, ItemSlot.Legs, new Rect(cx - 28f, dy + 152f, 56f, 62f));
            DollSlot(inv, ItemSlot.Weapon, new Rect(dx + 8f, dy + 146f, 54f, 112f));
            DollSlot(inv, ItemSlot.Boots, new Rect(cx - 28f, dy + 224f, 56f, 58f));

            // ---- bag grid
            float by = y + 44f + 300f + 4f;
            UiArt.Draw(new Rect(x + 8, by - 2, w - 16, 2), UiArt.Bar, new Color(0.9f, 0.68f, 0.35f, 0.6f));
            UiText.Label(new Rect(x + 14, by + 4, 200, 22), $"Bag  {inv.Bag.Count}/{inv.Capacity}", StatL());
            UiText.Label(new Rect(x + 128, by + 4, 230, 22), "Click wear  -  R-click salvage", StatL());
            if (GUI.Button(new Rect(x + w - 74, by + 3, 60, 22), "Sort")) inv.Sort();
            float gx0 = x + 15f, gy0 = by + 30f; const float cell = 41f;
            for (int i = 0; i < rows * 10; i++)
            {
                var r = new Rect(gx0 + (i % 10) * cell, gy0 + (i / 10) * cell, cell - 3f, cell - 3f);
                UiArt.Draw(r, UiArt.Frame, new Color(0.75f, 0.7f, 0.65f));
                BagCellsDrawn++;
                if (i >= inv.Bag.Count) continue;
                var it = inv.Bag[i]; float delta = inv.Compare(it);
                ItemCell(r, it);
                if (delta > 0f) UiText.Label(new Rect(r.xMax - 13, r.y + 1, 12, 14), "+", Up());
                if (r.Contains(Event.current.mousePosition)) { _tip = it; _tipDelta = delta; _tipEquipped = false; }
                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    if (Event.current.button == 1) inv.Salvage(it); else inv.Equip(it);
                    return;
                }
            }
            if (_tip != null) Tooltip(x - 272f, Mathf.Clamp(Event.current.mousePosition.y - 40f, 10f, SH - 260f), _tip, _tipDelta, _tipEquipped);
        }

        static GUIStyle _up;
        static GUIStyle Up() => _up ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 10, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.35f, 1f, 0.35f) } };

        /// <summary>An item picture: rarity glow behind the slot's icon.</summary>
        static void ItemCell(Rect r, Item it)
        {
            var inner = new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8);
            UiArt.Draw(inner, UiArt.Glass, RarityBg[(int)it.Rarity]);
            UiArt.Draw(inner, UiArt.Bar, new Color(RarityBg[(int)it.Rarity].r, RarityBg[(int)it.Rarity].g, RarityBg[(int)it.Rarity].b, 0.35f));
            var ic = UiArt.Icon(SlotIcon(it.Slot));
            float s = Mathf.Min(inner.width, inner.height) * 0.86f;
            if (ic != null) { UiArt.Draw(new Rect(inner.center.x - s * 0.5f, inner.center.y - s * 0.5f, s, s), ic, Color.Lerp(Bone, RarityCol[(int)it.Rarity], 0.35f)); UiArt.IconsDrawn++; }
        }

        void DollSlot(Inventory inv, ItemSlot s, Rect r)
        {
            bool worn = inv.Equipped.ContainsKey(s);
            UiArt.Draw(r, UiArt.Frame, worn ? Color.white : new Color(1f, 1f, 1f, 0.45f));   // empty: see-through, the hero shows
            InvSlotsDrawn++;
            if (inv.Equipped.TryGetValue(s, out var e))
            {
                ItemCell(r, e);
                if (r.Contains(Event.current.mousePosition)) { _tip = e; _tipDelta = 0f; _tipEquipped = true; }
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) inv.Unequip(s);
            }
            else
            {
                var ic = UiArt.Icon(SlotIcon(s));   // empty slot: a faint outline of what belongs there
                float sz = Mathf.Min(r.width, r.height) * 0.7f;
                if (ic != null) UiArt.Draw(new Rect(r.center.x - sz * 0.5f, r.center.y - sz * 0.5f, sz, sz), ic, new Color(1f, 0.9f, 0.7f, 0.16f));
            }
        }

        /// <summary>Item card: name in rarity colour, kind + level, every mod, then the comparison with what is worn.</summary>
        static void Tooltip(float x, float y, Item it, float delta, bool equipped)
        {
            var lines = new List<string> { $"{it.Rarity} {it.Slot}  -  item level {it.ItemLevel}" };
            foreach (var m in it.Mods) lines.Add(m.Pct != 0 ? $"+{m.Pct * 100f:0}% {Nice(m.Stat)}" : $"+{(m.Flat < 1f ? (m.Flat * 100f).ToString("0") + "%" : m.Flat.ToString("0"))} {Nice(m.Stat)}");
            if (it.Mods.Count == 0) lines.Add("(no magic properties)");
            float h = 44f + lines.Count * 20f + 30f;
            UiArt.Draw(new Rect(x, y, 260f, h), UiArt.Frame, new Color(0.95f, 0.9f, 0.85f, 0.98f));
            UiArt.Draw(new Rect(x + 6, y + 6, 248f, 32f), UiArt.Bar, new Color(RarityBg[(int)it.Rarity].r * 0.5f, RarityBg[(int)it.Rarity].g * 0.5f, RarityBg[(int)it.Rarity].b * 0.5f, 0.9f));
            var ns = TipName(); ns.normal.textColor = RarityCol[(int)it.Rarity];
            UiText.Label(new Rect(x, y + 6, 260f, 32f), it.Name, ns);
            float ly = y + 44f;
            foreach (var l in lines) { UiText.Label(new Rect(x + 14, ly, 236f, 20f), l, TipLine()); ly += 20f; }
            var cmp = new GUIStyle(TipLine()); cmp.normal.textColor = equipped ? Gold : delta > 0f ? new Color(0.4f, 1f, 0.4f) : delta < 0f ? new Color(1f, 0.4f, 0.35f) : Dim;
            UiText.Label(new Rect(x + 14, ly + 4, 236f, 20f), equipped ? $"Equipped  -  power {it.Power:0}" : $"Power {it.Power:0}  ({(delta >= 0 ? "+" : "")}{delta:0} vs worn)", cmp);
        }

        static string Nice(StatId s) => s switch
        {
            StatId.MaxHealth => "Health", StatId.CritChance => "Crit Chance", StatId.CritDamage => "Crit Damage", StatId.AttackSpeed => "Attack Speed",
            StatId.MoveSpeed => "Move Speed", StatId.CooldownReduction => "Cooldown Reduction", StatId.ResourceGen => "Fury Gain",
            StatId.ResistFire => "Fire Resist", StatId.ResistCold => "Cold Resist", StatId.ResistPoison => "Poison Resist", _ => s.ToString()
        };

        /// <summary>Health bars over damaged enemies near the hero; elites get their name + affixes in gold (guide 8.8 / Part 10).</summary>
        void EnemyBars(PlayerController pc, float sc)
        {
            var cam = Camera.main; if (cam == null) return;
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 11, fontStyle = FontStyle.Bold };
            foreach (var a in Actor.All)
            {
                if (a == null || !a.Alive || a.Team != TypeO.Core.Team.Enemy || a.Health == null) continue;
                var brain = a.GetComponent<EnemyBrain>(); if (brain == null || brain.IsBoss) continue;   // the boss has the big top bar
                bool elite = brain.IsElite;
                if (!elite && a.Health.Fraction >= 0.999f) continue;
                if ((a.transform.position - pc.transform.position).sqrMagnitude > 28f * 28f) continue;
                var sp = cam.WorldToScreenPoint(a.transform.position + Vector3.up * (a.Radius * 2f + 1.9f));
                if (sp.z < 0) continue;
                float x = sp.x / sc, y = (Screen.height - sp.y) / sc, w = elite ? 70f : 46f;
                Rect(x - w / 2 - 1, y - 1, w + 2, 6, new Color(0, 0, 0, 0.75f));
                Rect(x - w / 2, y, w * a.Health.Fraction, 4, elite ? new Color(1f, 0.75f, 0.2f) : new Color(0.75f, 0.1f, 0.1f));
                if (elite) { style.normal.textColor = new Color(1f, 0.8f, 0.35f); UiText.Label(new Rect(x - 120, y - 18, 240, 16), a.DisplayName, style); }
            }
        }

        /// <summary>Top-right list of active quests and their objectives (guide 20.2 quest tracking).</summary>
        static void QuestTracker(float W)
        {
            var log = QuestBook.Log; if (log == null) return;
            float y = 40;
            foreach (var q in log.Active)
            {
                bool ready = log.Get(q.Id) == TypeO.Core.QuestState.ReadyToTurnIn;
                UiText.Label(new Rect(W - 330, y, 320, 20), (ready ? "✔ " : "") + q.Title + (ready ? "  (return to " + (q.TurnIn == "" ? q.Giver : q.TurnIn) + ")" : "")); y += 18;
                if (!ready) foreach (var o in q.Objectives) { UiText.Label(new Rect(W - 318, y, 310, 20), $"- {o.Text}  {o.Have}/{o.Need}"); y += 17; }
                y += 4;
            }
        }

        void TreePanel(PlayerController pc)
        {
            var t = pc.Tree; float x = 20, y = 180;
            GUI.Box(new Rect(x, y, 420, 40 + t.Nodes.Count * 26), $"Warden skills   points: {pc.Progress.SkillPoints}   spent: {t.Spent}   (tier N needs N x {SkillTree.PointsPerTier})");
            for (int i = 0; i < t.Nodes.Count; i++)
            {
                var n = t.Nodes[i]; bool can = t.CanSpend(n.Id, out var why) && pc.Progress.SkillPoints > 0;
                GUI.enabled = can;
                if (GUI.Button(new Rect(x + 8, y + 28 + i * 26, 404, 22), $"T{n.Tier}  {n.Name}  {t.Rank(n.Id)}/{n.MaxRank}{(can ? "" : "   " + (why == "" ? "no points" : why))}") && pc.Progress.SpendPoint())
                    t.Spend(n.Id);
            }
            GUI.enabled = true;
            if (GUI.Button(new Rect(x + 8, y + 32 + t.Nodes.Count * 26, 120, 20), "Respec")) pc.Progress.RefundPoints(t.Reset());
        }

        void Rect(float x, float y, float w, float h, Color c) { var old = GUI.color; GUI.color = c; GUI.DrawTexture(new Rect(x, y, w, h), _white); GUI.color = old; }

        void Globe(float cx, float cy, float r, float fill, Color c, string label)
        {
            UiArt.Globe(cx, cy, r, fill, c);
            UiArt.Surface(cx, cy, r, fill, c);
            UiText.Label(new Rect(cx - r, cy - 10, r * 2, 20), label, Center());
        }

        static GUIStyle _center;
        static GUIStyle Center() { if (_center == null) { _center = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold }; _center.normal.textColor = new Color(0.93f, 0.86f, 0.72f); } return _center; }
        static GUIStyle _small, _right;
        static GUIStyle Small() { if (_small == null) { _small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 11, fontStyle = FontStyle.Bold }; _small.normal.textColor = new Color(0.85f, 0.75f, 0.55f); } return _small; }
        static GUIStyle Right() { if (_right == null) { _right = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperRight, fontStyle = FontStyle.Bold, fontSize = 12 }; _right.normal.textColor = Color.white; } return _right; }

        void OnGUI()
        {
            var pc = PlayerController.Instance;
            UiArt.Skin();   // Cinzel + bronze frames for every IMGUI box / button (the skin is shared by all OnGUI code)
            if (UiArt.SkinChanged) { _center = null; _small = null; _right = null; UiArt.SkinChanged = false; }
            float sc = Mathf.Max(0.5f, Settings.UiScale); GUI.matrix = Matrix4x4.Scale(new Vector3(sc, sc, 1f));
            float W = Screen.width / sc, H = Screen.height / sc; SW = W; SH = H;
            if (pc != null && pc.Actor.Health != null)
            {
                var hp = pc.Actor.Health;
                // bottom bar (G6b): bronze-framed plate between the globes, icon slots, potion + dodge, XP inside the plate
                float plateW = 560f, px = W * 0.5f - plateW * 0.5f, py = H - 112f;
                UiArt.Plate(new Rect(px, py, plateW, 108f));
                Globe(96, H - 92, 76, hp.Fraction, new Color(0.62f, 0.04f, 0.04f), $"{Mathf.CeilToInt(hp.Health)}/{Mathf.CeilToInt(hp.Max)}");
                Globe(W - 96, H - 92, 76, pc.Fury.Value / pc.Fury.Max, new Color(0.85f, 0.38f, 0.05f), $"{Mathf.FloorToInt(pc.Fury.Value)}");
                UiText.Label(new Rect(W - 172, H - 186, 152, 20), "Fury", Center());
                string[] keys = { "LMB", "RMB", "1", "2" };
                var bar = pc.Bar; const float slot = 66f, gap = 8f;
                float bx = W * 0.5f - (bar.Length * (slot + gap) - gap) * 0.5f, by = py + 14f;
                for (int i = 0; i < bar.Length; i++)
                {
                    var a = bar[i]; var r = new Rect(bx + i * (slot + gap), by, slot, slot);
                    float left = pc.Cooldowns.Left(a.Id);
                    UiArt.Slot(r, a.Id, keys[i], left > 0f && a.Cooldown > 0f ? left / a.Cooldown : 0f, left, a.Cost > pc.Fury.Value, Center(), Small());
                    if (r.Contains(Event.current.mousePosition)) UiText.Label(new Rect(r.x - 40, r.y - 26, r.width + 80, 22), a.Cost > 0 ? $"{a.Name}  ({a.Cost:0} Fury)" : a.Name, Center());
                }
                // potion (left) and dodge (right), smaller slots
                const float ss = 50f;
                var pr = new Rect(px + 16, by + 8, ss, ss);
                UiArt.Slot(pr, "potion", "Q", 0f, 0f, pc.Potions.Charges <= 0, Center(), Small());
                UiText.Label(new Rect(pr.x, pr.y + 2, ss - 6, 16), pc.Potions.Charges.ToString(), Right());
                float dl = pc.Cooldowns.Left("dodge");
                var dr = new Rect(px + plateW - 16 - ss, by + 8, ss, ss);
                UiArt.Slot(dr, "dodge", "Spc", dl > 0f ? Mathf.Clamp01(dl / 0.8f) : 0f, dl, false, Center(), Small());
                // xp + level inside the plate
                float need = Progression.XpToNext(pc.Progress.Level);
                var xr = new Rect(px + 24, py + 88, plateW - 48, 10);
                UiArt.Draw(xr, UiArt.Frame, Color.white);
                UiArt.Draw(new Rect(xr.x + 3, xr.y + 3, (xr.width - 6) * Mathf.Clamp01(pc.Progress.Xp / need), 4), UiArt.Bar, new Color(0.85f, 0.7f, 0.3f));
                UiText.Label(new Rect(W * 0.5f - 200, py - 22, 400, 20), $"Level {pc.Progress.Level}", Center());
                if (!pc.Actor.Alive) UiText.Label(new Rect(0, H * 0.4f, W, 40), "YOU DIED  -  press R to rise again", Center());
                if (pc.Progress.SkillPoints > 0 && !_tree) UiText.Label(new Rect(W * 0.5f - 200, py - 44, 400, 20), $"{pc.Progress.SkillPoints} skill point(s): press K", Center());
                if (DungeonBuilder.Current != null) UiText.Label(new Rect(W - 330, 10, 320, 24), "Objective: " + DungeonBuilder.Current.Objective);
                EnemyBars(pc, sc);
                QuestTracker(W);
                if (Npc.Talking != null) Npc.Talking.DrawDialog(W, H);
                else foreach (var n in Npc.All)
                    if (Vector3.Distance(n.transform.position, pc.transform.position) < 3f) { UiText.Label(new Rect(W * 0.5f - 150, H * 0.62f, 300, 22), $"E: talk to {n.DisplayName}", Center()); break; }
                if (_inv) InventoryPanel(pc);
                if (_tree) TreePanel(pc);
                var st = pc.Actor.Status;
                if (st.ExtraDamageReduction > 0) UiText.Label(new Rect(W * 0.5f - 200, py - 66, 400, 20), "Iron Shout", Center());   // above the skill-point line

            }
            if (Boss != null && Boss.Actor.Alive)
            {
                UiArt.Draw(new Rect(W * 0.5f - 304, 28, 608, 22), UiArt.Frame, Color.white);
                UiArt.Draw(new Rect(W * 0.5f - 299, 33, 598 * Boss.Actor.Health.Fraction, 12), UiArt.Bar, new Color(0.65f, 0.06f, 0.05f));
                UiText.Label(new Rect(W * 0.5f - 300, 8, 600, 22), $"{Boss.Def.Name}  -  phase {Boss.BossPhase}", Center());
            }
            _toasts.RemoveAll(t => t.until < Time.unscaledTime);
            for (int i = 0; i < _toasts.Count; i++) UiText.Label(new Rect(W * 0.5f - 200, H * 0.25f + i * 22, 400, 22), _toasts[i].text, Center());
            if (_help && Time.unscaledTime > 15f && !_helpPinned) _help = false;   // help fades away after 15 s (F1 brings it back)
            if (_help)
                GUI.Box(new Rect(10, 10, 360, 168),
                    "typeO prototype (F1 hides)\nLMB: move / attack (hold = combo)\nWASD / stick: move   Space: dodge\nRMB: Sunder (30 Fury)   1: Leap Strike   2: Iron Shout\nI: inventory   K: skills   F6 save   F9 load\nF8: new dungeon   R: revive   F5: restart\nRed ground = enemy attack coming: get out!");
            GUI.matrix = Matrix4x4.identity;
            FloatingText.Draw();
        }
    }
}
