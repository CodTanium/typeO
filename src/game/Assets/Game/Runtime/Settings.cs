using UnityEngine;
using UnityEngine.InputSystem;

namespace TypeO
{
    /// <summary>Player settings (guide 26.2 + 27), stored in PlayerPrefs and applied at start and on every change.</summary>
    public static class Settings
    {
        public static bool Fullscreen, VSync = true, ScreenShake = true, DamageNumbers = true;
        public static int FpsCap = 120;          // 0 = unlimited
        public static float Volume = 0.8f, UiScale = 0.8f, WeatherAmount = 1f, Zoom = 1f;   // Zoom: camera distance factor (mouse wheel)   // weather 0 = off (slow PCs)
        static bool _loaded;

        public static void Load()
        {
            if (_loaded) return; _loaded = true;
            Fullscreen = PlayerPrefs.GetInt("fullscreen", 0) == 1; VSync = PlayerPrefs.GetInt("vsync", 1) == 1;
            ScreenShake = PlayerPrefs.GetInt("shake", 1) == 1; DamageNumbers = PlayerPrefs.GetInt("dmgnums", 1) == 1;
            FpsCap = PlayerPrefs.GetInt("fpscap", 120); Volume = PlayerPrefs.GetFloat("volume", 0.8f); UiScale = PlayerPrefs.GetFloat("uiscale2", 0.8f); Zoom = PlayerPrefs.GetFloat("zoom", 1f); WeatherAmount = PlayerPrefs.GetFloat("weather", 1f);
            Apply();
        }

        public static void Apply()
        {
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            Application.targetFrameRate = FpsCap <= 0 ? -1 : FpsCap;
            Sfx.Volume = Volume; AudioListener.volume = 1f;
            if (Screen.fullScreen != Fullscreen) Screen.fullScreenMode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            PlayerPrefs.SetInt("fullscreen", Fullscreen ? 1 : 0); PlayerPrefs.SetInt("vsync", VSync ? 1 : 0);
            PlayerPrefs.SetInt("shake", ScreenShake ? 1 : 0); PlayerPrefs.SetInt("dmgnums", DamageNumbers ? 1 : 0);
            PlayerPrefs.SetInt("fpscap", FpsCap); PlayerPrefs.SetFloat("volume", Volume); PlayerPrefs.SetFloat("uiscale2", UiScale); PlayerPrefs.SetFloat("zoom", Zoom); PlayerPrefs.SetFloat("weather", WeatherAmount);
            PlayerPrefs.Save();
        }
    }
}
