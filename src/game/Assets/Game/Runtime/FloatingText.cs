using System.Collections.Generic;
using TypeO.Core;
using UnityEngine;

namespace TypeO
{
    /// <summary>Damage numbers: short, rise and fade; crits bigger and yellow; damage to the player is red.</summary>
    public static class FloatingText
    {
        struct Item { public Vector3 Pos; public string Text; public float T; public Color C; public int Size; }
        static readonly List<Item> Items = new List<Item>();
        static GUIStyle _style;
        public static void Spawn(Vector3 pos, float amount, bool crit, bool onPlayer)
        {
            if (!Settings.DamageNumbers) return;
            if (Items.Count > 60) Items.RemoveAt(0);
            Items.Add(new Item { Pos = pos + Random.insideUnitSphere * 0.3f, Text = Mathf.CeilToInt(amount).ToString(), T = 0f,
                C = onPlayer ? new Color(1f, 0.3f, 0.3f) : crit ? new Color(1f, 0.85f, 0.2f) : Color.white, Size = crit ? 22 : 15 });
        }
        public static void Draw()
        {
            var cam = Camera.main; if (cam == null) return;
            if (_style == null) _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            for (int i = Items.Count - 1; i >= 0; i--)
            {
                var it = Items[i];
                if (Event.current.type == EventType.Repaint) { it.T += Time.unscaledDeltaTime; Items[i] = it; }
                if (it.T > 0.9f) { Items.RemoveAt(i); continue; }
                var sp = cam.WorldToScreenPoint(it.Pos + Vector3.up * it.T * 1.2f);
                if (sp.z < 0) continue;
                _style.fontSize = it.Size; var c = it.C; c.a = 1f - it.T / 0.9f; _style.normal.textColor = c;
                UiText.Label(new Rect(sp.x - 50, Screen.height - sp.y - 15, 100, 30), it.Text, _style);
            }
        }
    }
}
