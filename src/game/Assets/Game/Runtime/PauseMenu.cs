using UnityEngine;
using UnityEngine.InputSystem;

namespace TypeO
{
    /// <summary>Esc: pause (time stops), resume, save, load, settings, quit. IMGUI placeholder until the UI art pass.</summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        public static bool Open { get; private set; }
        bool _settings;

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Toggle();
        }

        void Toggle()
        {
            Open = !Open; _settings = false;
            Time.timeScale = Open ? 0f : 1f;
        }

        void OnDestroy() { if (Open) { Open = false; Time.timeScale = 1f; } }

        void OnGUI()
        {
            if (!Open) return;
            float w = 320, h = _settings ? 420 : 240, x = (Screen.width - w) / 2, y = (Screen.height - h) / 2;
            GUI.Box(new Rect(0, 0, Screen.width, Screen.height), "");
            GUI.Box(new Rect(x, y, w, h), _settings ? "Settings" : "Paused");
            float yy = y + 30;
            bool Btn(string t) { var r = GUI.Button(new Rect(x + 20, yy, w - 40, 26), t); yy += 32; return r; }
            if (!_settings)
            {
                if (Btn("Resume")) Toggle();
                if (Btn("Save (F6)")) Session.Save();
                if (Btn("Load (F9)")) Session.Load();
                if (Btn("Settings")) _settings = true;
                if (Btn("Quit game")) Application.Quit();
                GUI.Label(new Rect(x, y + h - 4, w, 40), "Icons: Lorc, Delapouite, Felbrigg (game-icons.net, CC BY 3.0) · Font: Cinzel (OFL)", new GUIStyle(GUI.skin.label) { fontSize = 9, alignment = TextAnchor.UpperCenter, wordWrap = true });
                return;
            }
            bool changed = false;
            bool Tog(ref bool v, string t) { bool n = GUI.Toggle(new Rect(x + 20, yy, w - 40, 22), v, t); yy += 26; if (n != v) { v = n; return true; } return false; }
            changed |= Tog(ref Settings.Fullscreen, "Fullscreen");
            changed |= Tog(ref Settings.VSync, "VSync");
            changed |= Tog(ref Settings.ScreenShake, "Screen shake");
            changed |= Tog(ref Settings.DamageNumbers, "Damage numbers");
            UiText.Label(new Rect(x + 20, yy, 120, 22), $"FPS cap: {(Settings.FpsCap == 0 ? "off" : Settings.FpsCap.ToString())}");
            int[] caps = { 30, 60, 120, 144, 0 }; int idx = System.Array.IndexOf(caps, Settings.FpsCap);
            if (GUI.Button(new Rect(x + 150, yy, 60, 22), "change")) { Settings.FpsCap = caps[(idx + 1) % caps.Length]; changed = true; }
            yy += 28;
            UiText.Label(new Rect(x + 20, yy, 120, 22), $"Volume {Settings.Volume:P0}");
            float v = GUI.HorizontalSlider(new Rect(x + 150, yy + 6, 140, 16), Settings.Volume, 0f, 1f); if (!Mathf.Approximately(v, Settings.Volume)) { Settings.Volume = v; changed = true; }
            yy += 28;
            UiText.Label(new Rect(x + 20, yy, 120, 22), $"UI scale {Settings.UiScale:0.0}");
            float u = GUI.HorizontalSlider(new Rect(x + 150, yy + 6, 140, 16), Settings.UiScale, 0.5f, 2f); if (!Mathf.Approximately(u, Settings.UiScale)) { Settings.UiScale = u; changed = true; }
            yy += 28;
            UiText.Label(new Rect(x + 20, yy, 120, 22), $"Zoom out {Settings.Zoom:0.0}x");
            float zm = GUI.HorizontalSlider(new Rect(x + 150, yy + 6, 140, 16), Settings.Zoom, CameraRig.ZoomMin, CameraRig.ZoomMax); if (!Mathf.Approximately(zm, Settings.Zoom)) { Settings.Zoom = zm; changed = true; }
            yy += 28;
            UiText.Label(new Rect(x + 20, yy, 120, 22), $"Weather {Settings.WeatherAmount:P0}");
            float wa = GUI.HorizontalSlider(new Rect(x + 150, yy + 6, 140, 16), Settings.WeatherAmount, 0f, 1f); if (!Mathf.Approximately(wa, Settings.WeatherAmount)) { Settings.WeatherAmount = wa; changed = true; }
            yy += 34;
            if (changed) Settings.Apply();
            if (Btn("Back")) _settings = false;
        }
    }
}
