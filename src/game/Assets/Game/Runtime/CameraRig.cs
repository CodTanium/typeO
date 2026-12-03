using Unity.Cinemachine;
using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// Isometric 3/4 camera (Cinemachine 3): fixed pitch 52°, yaw 45°, follows the player with light damping.
    /// Shake = trauma model (offset noise, decays fast). Boss focus = smooth zoom out.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public float Pitch = 50f, Yaw = 45f, Distance = 13f, Fov = 32f,   // L1: closer + slightly lower: more depth, bigger hero
                     Damping = 0.18f;
        public static CameraRig Instance { get; private set; }
        public Camera Cam { get; private set; }

        CinemachineCamera _vcam; CinemachineFollow _follow;
        float _trauma, _zoom = 1f, _zoomTarget = 1f, _seed;

        public static CameraRig Create(Transform target)
        {
            var root = new GameObject("CameraRig");
            var rig = root.AddComponent<CameraRig>();
            rig.Setup(target);
            return rig;
        }

        void Setup(Transform target)
        {
            Instance = this;
            Cam = Camera.main;
            if (Cam == null) { var go = new GameObject("Main Camera") { tag = "MainCamera" }; Cam = go.AddComponent<Camera>(); go.AddComponent<AudioListener>(); }
            if (Cam.GetComponent<CinemachineBrain>() == null) Cam.gameObject.AddComponent<CinemachineBrain>();
            Cam.nearClipPlane = 0.5f; Cam.farClipPlane = 200f;

            var v = new GameObject("IsoVCam"); v.transform.SetParent(transform, false);
            _vcam = v.AddComponent<CinemachineCamera>();
            _vcam.Follow = target;
            _vcam.Lens = new LensSettings { FieldOfView = Fov, NearClipPlane = 0.5f, FarClipPlane = 200f };
            _follow = v.AddComponent<CinemachineFollow>();
            var ts = _follow.TrackerSettings;
            ts.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.WorldSpace;
            ts.PositionDamping = new Vector3(Damping, Damping, Damping);
            _follow.TrackerSettings = ts;
            v.transform.rotation = Quaternion.Euler(Pitch, Yaw, 0f);   // no Aim component: rotation stays fixed (true isometric feel)
            _seed = Random.value * 100f;
            Apply(Vector3.zero);
        }

        Vector3 BaseOffset() => Quaternion.Euler(Pitch, Yaw, 0f) * new Vector3(0f, 0f, -Distance * _zoom * _user);
        float _user = -1f;   // player zoom (mouse wheel): 0.6 = close .. 1.7 = 70% further out; saved in Settings.Zoom
        public const float ZoomMin = 0.6f, ZoomMax = 1.7f;
        public static float UserZoom => Instance != null && Instance._user > 0f ? Instance._user : Settings.Zoom;

        void Apply(Vector3 shake) { if (_follow != null) _follow.FollowOffset = BaseOffset() + shake; }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            _zoom = Mathf.Lerp(_zoom, _zoomTarget, 1f - Mathf.Exp(-2.5f * dt));
            if (_user < 0f) _user = Settings.Zoom;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && !Hud.PanelOpen && !PauseMenu.Open)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f) { Settings.Zoom = Mathf.Clamp(Settings.Zoom - Mathf.Sign(wheel) * 0.1f, ZoomMin, ZoomMax); Settings.Apply(); }
            }
            _user = Mathf.Lerp(_user, Settings.Zoom, 1f - Mathf.Exp(-10f * dt));   // smooth wheel steps
            _trauma = Mathf.Max(0f, _trauma - 1.8f * dt);
            float s = _trauma * _trauma * 0.6f, t = Time.unscaledTime * 30f;
            var shake = new Vector3(Mathf.PerlinNoise(_seed, t) - 0.5f, Mathf.PerlinNoise(_seed + 1f, t) - 0.5f, Mathf.PerlinNoise(_seed + 2f, t) - 0.5f) * 2f * s;
            _kick = Vector3.Lerp(_kick, Vector3.zero, 1f - Mathf.Exp(-14f * dt));
            Apply(shake + _kick);
        }

        Vector3 _kick;
        /// <summary>Directional nudge: the camera moves a little the way the blow went, then settles (decays in ~0.2 s).</summary>
        public static void Kick(Vector3 dir, float amount)
        { if (Instance != null && Settings.ScreenShake) { dir.y = 0f; Instance._kick += dir.normalized * Mathf.Min(0.6f, amount); } }

        public static void Shake(float amount) { if (Instance != null && Settings.ScreenShake) Instance._trauma = Mathf.Min(1f, Instance._trauma + amount); }
        /// <summary>1 = normal, 1.35 = boss arena.</summary>
        /// <summary>Jump straight to a zoom (screenshots / cutscenes).</summary>
        public static void SetZoomNow(float zoom) { if (Instance != null) { Instance._zoom = Instance._zoomTarget = zoom; Instance._hold = !Mathf.Approximately(zoom, 1f); } }
        bool _hold;   // while held, Focus() from gameplay is ignored
        /// <summary>After a teleport: jump to the target instead of gliding there (no damping for one frame).</summary>
        public static void Snap() { if (Instance != null && Instance._vcam != null) Instance._vcam.PreviousStateIsValid = false; }
        public static void Focus(float zoom) { if (Instance != null && !Instance._hold) Instance._zoomTarget = zoom; }
    }
}
