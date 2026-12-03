using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// HUD text with a drop shadow, so labels stay readable over bright grass, fire and snow.
    /// Draws the text once in black (offset 1.5 px) and then normally; contentColor multiplies the style colour,
    /// so no extra GUIStyle is allocated.
    /// </summary>
    public static class UiText
    {
        public static int Drawn;   // counted for the game test
        static readonly Color Shadow = new Color(0f, 0f, 0f, 0.85f);

        public static void Label(Rect r, string text) => Label(r, text, GUI.skin.label);
        public static void Label(Rect r, string text, GUIStyle style)
        {
            var c = GUI.contentColor;
            GUI.contentColor = new Color(Shadow.r, Shadow.g, Shadow.b, Shadow.a * c.a);
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), text, style);
            GUI.contentColor = c;
            GUI.Label(r, text, style);
            Drawn++;
        }
    }
}
