using UnityEngine;
using UnityEngine.SceneManagement;

namespace TypeO
{
    /// <summary>
    /// Music + ambience (guide Part 21): ambience bed always (wind/forest outside, none in the dungeon), music chosen by
    /// situation: battle when enemies hunt the hero, tavern tune near the village, dark track in dungeons, a soft ambient track in the wilds
    /// (guide: "quiet exploration should not sound like a boss fight"). 1.5 s crossfades. Survives scene changes.
    /// </summary>
    public sealed class MusicDirector : MonoBehaviour
    {
        static MusicDirector _inst;
        AudioSource _a, _b, _amb; string _current = "", _ambCurrent = "";
        float _fade = 1f, _check;
        public static string Playing => _inst != null ? _inst._current : "";

        public static void Ensure()
        {
            if (_inst != null) return;
            var go = new GameObject("MusicDirector"); DontDestroyOnLoad(go);
            _inst = go.AddComponent<MusicDirector>();
        }

        void Awake()
        {
            AudioSource Src() { var s = gameObject.AddComponent<AudioSource>(); s.loop = true; s.playOnAwake = false; s.spatialBlend = 0f; s.volume = 0f; return s; }
            _a = Src(); _b = Src(); _amb = Src();
        }

        static AudioClip Clip(string folder) { var all = Resources.LoadAll<AudioClip>("Audio/" + folder); return all.Length > 0 ? all[Random.Range(0, all.Length)] : null; }   // several tracks per mood (owner's RPG music pack): a different one each time

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if ((_check -= dt) <= 0f) { _check = 0.5f; Decide(); }
            _fade = Mathf.MoveTowards(_fade, 1f, dt / 1.5f);
            float vol = Settings.Volume * 0.35f;
            if (_current == "music_wild") vol *= 0.55f;   // exploration stays quiet (guide Part 21)
            _a.volume = vol * _fade; _b.volume = vol * (1f - _fade);
            if (_fade >= 1f && _b.isPlaying) _b.Stop();
            _amb.volume = Mathf.MoveTowards(_amb.volume, string.IsNullOrEmpty(_ambCurrent) ? 0f : Settings.Volume * 0.25f, dt * 0.5f);
        }

        public static string AmbPlaying = "";
        void Decide()
        {
            var pc = PlayerController.Instance;
            bool dungeon = SceneManager.GetActiveScene().name == "Dungeon";
            string want = "", amb = dungeon ? "" : "amb_wind";
            if (pc != null)
            {
                int hunting = 0;
                foreach (var a in Actor.All)
                {
                    if (a == null || !a.Alive || a.Team != TypeO.Core.Team.Enemy) continue;
                    var b = a.GetComponent<EnemyBrain>();
                    if (b != null && b.State != AiState.Idle && b.State != AiState.Patrol && (a.transform.position - pc.transform.position).sqrMagnitude < 22f * 22f) hunting++;
                }
                if (hunting >= 2 || (Hud.Boss != null && Hud.Boss.Actor.Alive && (Hud.Boss.transform.position - pc.transform.position).sqrMagnitude < 30f * 30f)) want = "music_battle";
                else if (dungeon) want = "music_dungeon";
                else if (WorldInfo.Layout != null)
                {
                    var v = WorldInfo.Layout.Village;
                    if (new Vector2(pc.transform.position.x - v.X, pc.transform.position.z - v.Z).sqrMagnitude < 60f * 60f) want = "music_village";
                    else { want = "music_wild"; amb = Weather.Current == Weather.Kind.Rain ? "amb_rain" : Weather.Current == Weather.Kind.Snow || Weather.Current == Weather.Kind.Embers ? "amb_wind" : "amb_forest"; }   // ambience follows the weather; soft ambient music on top
                }
            }
            if (want != _current) Play(want);
            if (amb != _ambCurrent) { _ambCurrent = amb; var c = string.IsNullOrEmpty(amb) ? null : Clip(amb); if (c != null) { _amb.clip = c; _amb.Play(); } AmbPlaying = amb; }
        }

        void Play(string folder)
        {
            _current = folder;
            (_a, _b) = (_b, _a);   // old track fades out on _b
            _fade = 0f;
            var clip = string.IsNullOrEmpty(folder) ? null : Clip(folder);
            if (clip != null) { _a.clip = clip; _a.Play(); } else _a.Stop();
        }
    }
}
