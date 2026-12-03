using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// Global hit-stop: time nearly freezes for 50-150 ms on impact (the "weight" of a hit).
    /// Uses unscaled time to recover, never stacks beyond 0.2 s, and never touches a paused game (timeScale 0).
    /// </summary>
    public sealed class HitStop : MonoBehaviour
    {
        static HitStop _inst;
        float _left;
        public static float TotalTriggered;   // for the game test
        public const float SlowScale = 0.05f, MaxStop = 0.2f;

        public static void Trigger(float seconds)
        {
            if (seconds <= 0f) return;
            if (_inst == null) _inst = new GameObject("HitStop").AddComponent<HitStop>();
            _inst._left = Mathf.Min(MaxStop, Mathf.Max(_inst._left, seconds));
            TotalTriggered += seconds;
            if (Time.timeScale > 0f) Time.timeScale = SlowScale;
        }

        void Update()
        {
            if (_left <= 0f) return;
            _left -= Time.unscaledDeltaTime;
            if (_left <= 0f && Time.timeScale > 0f) Time.timeScale = 1f;
        }

        void OnDestroy() { if (_inst == this) { Time.timeScale = 1f; _inst = null; } }
    }
}
