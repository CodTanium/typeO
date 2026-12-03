using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace TypeO
{
    /// <summary>
    /// One per scene. On Play: spawns the player at PlayerStart, the camera, the HUD and every SpawnPoint.
    /// Any scene with a GameDirector + PlayerStart + baked NavMeshSurface is a playable map (that is the map-editor contract).
    /// Command line -gametest starts the automatic play test (GameTests).
    /// </summary>
    public sealed class GameDirector : MonoBehaviour
    {
        public bool SpawnOnStart = true;
        public static GameDirector Instance { get; private set; }
        public PlayerController Player { get; private set; }

        void Awake()
        {
            Instance = this;
            Settings.Load();
            Time.timeScale = 1f;
            if (FindFirstObjectByType<PauseMenu>() == null) gameObject.AddComponent<PauseMenu>();
            Physics.simulationMode = SimulationMode.FixedUpdate;
        }

        void Start()
        {
            var start = FindFirstObjectByType<PlayerStart>();
            Player = Spawner.SpawnPlayer(start != null ? start.transform.position : Vector3.zero);
            if (Session.Carry != null) { Player.ApplySave(Session.Carry); Session.Carry = null; }
            CameraRig.Create(Player.transform);
            MusicDirector.Ensure(); PostFx.Ensure();
            if (FindFirstObjectByType<Hud>() == null) new GameObject("Hud").AddComponent<Hud>();
            Hud.Boss = null;
            foreach (var spot in FindObjectsByType<PortalSpot>(FindObjectsSortMode.None)) Portal.Create(spot.transform.position, spot.Scene, spot.NewSeed, new Color(0.6f, 0.2f, 1f, 0.7f));
            bool test = System.Environment.GetCommandLineArgs().Contains("-gametest");
            if (SpawnOnStart && (!test || DungeonBuilder.Current != null)) SpawnAll();
            if (test && GameTests.Instance == null) { var t = new GameObject("GameTests"); DontDestroyOnLoad(t); t.AddComponent<GameTests>(); }
            EnemyBrain.BossPhaseChanged -= OnBossPhase; EnemyBrain.BossPhaseChanged += OnBossPhase;
        }

        static void OnBossPhase(EnemyBrain b, int p) => Hud.Toast($"{b.Def.Name} enters phase {p}!");
        void OnDestroy() { EnemyBrain.BossPhaseChanged -= OnBossPhase; }

        public void SpawnAll()
        {
            foreach (var sp in FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None))
            {
                var patrol = sp.Patrol.Where(t => t != null).Select(t => t.position).ToArray();
                for (int i = 0; i < Mathf.Max(1, sp.Count); i++)
                {
                    var off = sp.Count > 1 ? Quaternion.Euler(0, i * 360f / sp.Count, 0) * Vector3.forward * sp.Spread : Vector3.zero;
                    var e = Spawner.SpawnEnemy(sp.EnemyId, sp.transform.position + off, sp.Affixes, patrol);
                    if (sp.EnemyId == "warden_of_ash") Hud.Boss = e;
                }
            }
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.rKey.wasPressedThisFrame && Player != null && !Player.Actor.Alive) { Player.Actor.Health.Revive(1f); Hud.Toast("You rise again."); }
            if (kb.f5Key.wasPressedThisFrame) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            if (kb.f6Key.wasPressedThisFrame) Session.Save();
            if (kb.f9Key.wasPressedThisFrame) Session.Load();
            if (kb.f8Key.wasPressedThisFrame) { Session.DungeonSeed = Random.Range(1, 100000); Session.Travel("Dungeon"); }
            // boss arena zoom: wider view when the boss is close
            if (Hud.Boss != null && Hud.Boss.Actor.Alive && Player != null)
                CameraRig.Focus(Vector3.Distance(Hud.Boss.transform.position, Player.transform.position) < 16f ? 1.3f : 1f);
            else CameraRig.Focus(1f);
        }
    }
}
