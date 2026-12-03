using System.Collections.Generic;
using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// Sound events: Sfx.Play("hit_heavy", pos). Clips come from Resources/Audio/&lt;event&gt;/ (tools/import-audio.ps1).
    /// A random clip + ±8% pitch each time so repeats never sound mechanical; 24 pooled sources; a per-event limiter
    /// (max 4 within 50 ms) keeps a 40-enemy fight from turning into noise. Missing events are silent, never errors.
    /// </summary>
    public static class Sfx
    {
        static readonly Dictionary<string, AudioClip[]> Clips = new Dictionary<string, AudioClip[]>();
        static readonly Dictionary<string, (float t, int n)> Recent = new Dictionary<string, (float, int)>();
        static AudioSource[] _pool; static int _next;
        public static float Volume = 0.8f;
        public static int Played;   // for the game test

        static void Init()
        {
            if (_pool != null && _pool[0] != null) return;
            var go = new GameObject("Sfx"); Object.DontDestroyOnLoad(go);
            _pool = new AudioSource[24];
            for (int i = 0; i < _pool.Length; i++)
            {
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false; s.spatialBlend = 0.35f; s.rolloffMode = AudioRolloffMode.Linear; s.maxDistance = 60f; s.dopplerLevel = 0f;
                _pool[i] = s;
            }
        }

        public static void Play(string evt, Vector3 pos, float volume = 1f, float pitch = 1f)
        {
            if (!Clips.TryGetValue(evt, out var clips)) { clips = Resources.LoadAll<AudioClip>("Audio/" + evt); Clips[evt] = clips; }
            if (clips == null || clips.Length == 0) return;
            float now = Time.unscaledTime;
            if (Recent.TryGetValue(evt, out var r) && now - r.t < 0.05f) { if (r.n >= 4) return; Recent[evt] = (r.t, r.n + 1); }
            else Recent[evt] = (now, 1);
            Init();
            var s = _pool[_next = (_next + 1) % _pool.Length];
            s.transform.position = pos;
            s.clip = clips[Random.Range(0, clips.Length)];
            s.pitch = pitch * Random.Range(0.92f, 1.08f) * (Time.timeScale < 0.5f ? 0.9f : 1f);   // slightly lower during hit-stop: weight
            s.volume = Mathf.Clamp01(volume * Volume);
            s.Play(); Played++;
        }
    }
}
