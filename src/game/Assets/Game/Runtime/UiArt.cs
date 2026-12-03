using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// HUD art made in code (graphics pass G6, no image files to lose): a shaded orb for the health / Fury globes,
    /// a bronze rim, a glass highlight and a bevelled bronze slot frame. Textures are white/grey so GUI.color tints them.
    /// </summary>
    public static class UiArt
    {
        static Texture2D _orb, _ring, _glass, _frame, _bar;
        const int N = 128;

        /// <summary>Sphere-shaded disc: bright centre, darker towards the edge (looks like liquid in a glass ball).</summary>
        public static Texture2D Orb => _orb != null ? _orb : (_orb = Make(N, (x, y) =>
        {
            float d = Dist(x, y, N); if (d > 1f) return Color.clear;
            float shade = Mathf.Lerp(1f, 0.35f, d * d);
            float lightUp = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y) / N, new Vector2(0.38f, 0.66f)) * 1.6f) * 0.35f;   // light from the top-left
            return new Color(shade + lightUp, shade + lightUp, shade + lightUp, Edge(d));
        }));

        /// <summary>Bronze rim with a bevel (light top, dark bottom), transparent inside.</summary>
        public static Texture2D Ring => _ring != null ? _ring : (_ring = Make(N, (x, y) =>
        {
            float d = Dist(x, y, N); const float inner = 0.86f;
            if (d > 1f || d < inner - 0.02f) return Color.clear;
            float t = (d - inner) / (1f - inner);                   // 0 inner edge .. 1 outer edge
            float bevel = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);  // rounded profile
            float top = (float)y / N;                               // light from above
            var c = Color.Lerp(new Color(0.25f, 0.17f, 0.08f), new Color(0.85f, 0.66f, 0.38f), bevel * Mathf.Lerp(0.55f, 1f, top));
            c.a = Mathf.Min(Edge(d), Mathf.Clamp01((d - (inner - 0.02f)) / 0.02f));
            return c;
        }));

        /// <summary>Soft white glint for the top of a glass globe.</summary>
        public static Texture2D Glass => _glass != null ? _glass : (_glass = Make(N, (x, y) =>
        {
            var p = new Vector2((x + 0.5f) / N - 0.42f, ((y + 0.5f) / N - 0.72f) * 1.8f);
            float a = Mathf.Clamp01(1f - p.magnitude / 0.28f); a *= a * 0.5f;
            return new Color(1f, 1f, 1f, Dist(x, y, N) > 0.95f ? 0f : a);
        }));

        /// <summary>Slot frame: bevelled bronze border, dark gradient inside.</summary>
        public static Texture2D Frame => _frame != null ? _frame : (_frame = Make(64, (x, y) =>
        {
            int b = Mathf.Min(Mathf.Min(x, y), Mathf.Min(63 - x, 63 - y));
            if (b < 4)
            {
                bool lit = (63 - y) == b || x == b;                     // top or left edge: lit from the top-left
                float k = b == 0 || b == 3 ? 0.45f : 0.85f;             // dark outline, bright bevel in the middle
                return Color.Lerp(new Color(0.22f, 0.15f, 0.07f), new Color(0.82f, 0.64f, 0.38f), k * (lit ? 1f : 0.6f));
            }
            float g = Mathf.Lerp(0.05f, 0.12f, y / 63f);
            return new Color(g, g * 0.95f, g * 0.9f, 0.9f);
        }));

        /// <summary>1 px tall gradient for bars (light top edge, dark bottom).</summary>
        public static Texture2D Bar => _bar != null ? _bar : (_bar = Make(16, (x, y) => { float v = Mathf.Lerp(0.55f, 1f, y / 15f); if (y == 15) v = 1.2f; return new Color(v, v, v, 1f); }));

        static float Dist(int x, int y, int n) => Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
        static float Edge(float d) => Mathf.Clamp01((1f - d) * 40f);   // anti-aliased rim

        static Texture2D Make(int n, System.Func<int, int, Color> f)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) px[y * n + x] = f(x, y);
            t.SetPixels(px); t.Apply(false, true);
            return t;
        }

        public static void Draw(Rect r, Texture2D t, Color c) { var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, t); GUI.color = old; }

        /// <summary>Round globe: dark glass, liquid filled from the bottom (clipped), glint, bronze rim.</summary>
        public static void Globe(float cx, float cy, float r, float fill, Color liquid)
        {
            var full = new Rect(cx - r, cy - r, r * 2, r * 2);
            Draw(full, Orb, new Color(0.08f, 0.06f, 0.05f, 0.92f));
            float h = r * 2 * Mathf.Clamp01(fill);
            if (h > 0.5f)
            {
                GUI.BeginGroup(new Rect(cx - r, cy + r - h, r * 2, h));
                Draw(new Rect(0, -(r * 2 - h), r * 2, r * 2), Orb, liquid);
                GUI.EndGroup();
            }
            Draw(full, Glass, Color.white);
            float rr = r * 1.1f; Draw(new Rect(cx - rr, cy - rr, rr * 2, rr * 2), Ring, Color.white);
            Globes++;
        }
        public static int Globes;   // for the game test

        // ---- icons + font (Resources/UI, see tools/import-ui.ps1; icons: game-icons.net CC BY 3.0, font: Cinzel OFL)
        static readonly System.Collections.Generic.Dictionary<string, Texture2D> _icons = new System.Collections.Generic.Dictionary<string, Texture2D>();
        public static Texture2D Icon(string id)
        {
            if (_icons.TryGetValue(id, out var t)) return t;
            return _icons[id] = Resources.Load<Texture2D>("UI/Icons/" + id);
        }
        static Font _font; static bool _fontTried;
        public static Font Font { get { if (!_fontTried) { _fontTried = true; _font = Resources.Load<Font>("UI/Fonts/Cinzel"); } return _font; } }
        public static int IconsDrawn;
        public static bool SkinChanged;
        static bool _skinned;
        /// <summary>Once: Cinzel font, bronze-frame backgrounds (9-sliced) for boxes, buttons, windows; warm text colours.</summary>
        public static void Skin()
        {
            if (_skinned) return; _skinned = true; SkinChanged = true;
            var sk = GUI.skin; var bone = new Color(0.93f, 0.86f, 0.72f); var gold = new Color(1f, 0.82f, 0.45f);
            if (Font != null) sk.font = Font;
            var border = new RectOffset(6, 6, 6, 6);
            foreach (var st in new[] { sk.box, sk.button, sk.window })
            {
                st.normal.background = Frame; st.border = border; st.normal.textColor = bone;
                st.hover.background = Frame; st.hover.textColor = gold; st.active.background = Frame; st.active.textColor = Color.white;
                st.onNormal.background = Frame; st.onNormal.textColor = gold;
            }
            sk.box.padding = new RectOffset(10, 10, 8, 8);
            sk.label.normal.textColor = bone;
            sk.toggle.normal.textColor = bone; sk.toggle.onNormal.textColor = gold;
        }

        /// <summary>The bar plate: dark gradient with a bronze frame (the Frame texture, 9-sliced by GUI.DrawTexture borders).</summary>
        public static void Plate(Rect r)
        {
            Draw(r, Frame, new Color(0.85f, 0.8f, 0.75f, 0.96f));
            Draw(new Rect(r.x + 6, r.y + 4, r.width - 12, 2), Bar, new Color(0.9f, 0.7f, 0.4f, 0.5f));   // lit top edge
        }

        /// <summary>A skill slot: frame, icon (bone white, red when unaffordable), cooldown shade + seconds, key tag.</summary>
        public static void Slot(Rect r, string iconId, string key, float cdFrac, float cdLeft, bool cant, GUIStyle center, GUIStyle small)
        {
            Draw(r, Frame, cant ? new Color(1f, 0.6f, 0.55f) : Color.white);
            var ic = Icon(iconId);
            var inner = new Rect(r.x + 7, r.y + 7, r.width - 14, r.height - 14);
            if (ic != null) { Draw(inner, ic, cant ? new Color(0.75f, 0.25f, 0.2f, 0.9f) : new Color(0.93f, 0.86f, 0.7f)); IconsDrawn++; }
            if (cdFrac > 0f)
            {
                Draw(new Rect(inner.x, inner.y, inner.width, inner.height * cdFrac), Bar, new Color(0f, 0f, 0f, 0.72f));
                UiText.Label(inner, cdLeft.ToString(cdLeft < 1f ? "0.0" : "0"), center);
            }
            var tag = new Rect(r.xMax - 30, r.yMax - 18, 28, 16);
            Draw(tag, Bar, new Color(0.05f, 0.04f, 0.03f, 0.85f));
            UiText.Label(tag, key, small);
        }

        /// <summary>Thin bright line where the liquid surface meets the glass (width = chord of the circle at that height).</summary>
        public static void Surface(float cx, float cy, float r, float fill, Color c)
        {
            if (fill <= 0.02f || fill >= 0.98f) return;
            float y = cy + r - r * 2f * fill, dy = y - cy, half = Mathf.Sqrt(Mathf.Max(0f, r * r - dy * dy)) * 0.92f;
            Draw(new Rect(cx - half, y - 1, half * 2, 3), Bar, new Color(Mathf.Min(1f, c.r * 1.8f + 0.2f), Mathf.Min(1f, c.g * 1.8f + 0.15f), Mathf.Min(1f, c.b * 1.8f + 0.1f), 0.7f));
        }
    }
}
