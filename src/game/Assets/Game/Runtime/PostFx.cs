using TypeO.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TypeO
{
    /// <summary>
    /// The dark look (graphics pass G1): a global post-processing volume built in code, so every scene gets it with no
    /// setup. ACES tonemapping, a desaturated contrasty grade, cool shadows / warm highlights, bloom for fire and magic,
    /// a vignette that frames the hero, light film grain. In the open world the grade and the fog follow the region
    /// (warm Thornwick, cold Frostreach, green Mire, red Ashen Reach) and fade over a few seconds.
    /// </summary>
    public sealed class PostFx : MonoBehaviour
    {
        public static PostFx Instance { get; private set; }
        public static bool Active => Instance != null && Instance._vol != null && Instance._vol.enabled;
        Volume _vol;
        ColorAdjustments _ca; Vignette _vig; Bloom _bloom; ShadowsMidtonesHighlights _smh;
        Color _tint = Color.white, _fog;
        bool _world;
        Light _heroLight;
        public static bool HeroLight => Instance != null && Instance._heroLight != null;

        struct Look { public Color Tint, Fog; public float Sat, Exposure; public Look(Color t, Color f, float s, float e) { Tint = t; Fog = f; Sat = s; Exposure = e; } }
        static Look For(Region r) => r switch
        {
            Region.Village => new Look(new Color(0.97f, 0.96f, 0.93f), new Color(0.42f, 0.45f, 0.5f), -16f, 0.2f),   // L1: neutral, cool haze (was warm brown)
            Region.Frostreach => new Look(new Color(0.86f, 0.93f, 1f), new Color(0.6f, 0.66f, 0.74f), -24f, 0.15f),
            Region.SunkenMire => new Look(new Color(0.88f, 0.95f, 0.86f), new Color(0.3f, 0.35f, 0.32f), -24f, 0.15f),
            Region.AshenReach => new Look(new Color(1f, 0.87f, 0.8f), new Color(0.34f, 0.25f, 0.22f), -18f, 0.12f),
            _ => new Look(new Color(0.9f, 0.96f, 0.93f), new Color(0.32f, 0.37f, 0.38f), -20f, 0.25f),   // Gloamwood (dense ferns: a bit brighter)
        };

        public static void Ensure()
        {
            if (Instance != null) return;
            new GameObject("PostFx").AddComponent<PostFx>();
        }

        void Awake()
        {
            Instance = this;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            var tm = p.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES);
            _ca = p.Add<ColorAdjustments>(true);
            _ca.postExposure.Override(0.2f); _ca.contrast.Override(26f); _ca.saturation.Override(-18f); _ca.colorFilter.Override(Color.white);
            _smh = p.Add<ShadowsMidtonesHighlights>(true);
            _smh.shadows.Override(new Vector4(0.92f, 0.96f, 1.08f, -0.04f));      // cool, slightly crushed shadows
            _smh.highlights.Override(new Vector4(1.06f, 1.0f, 0.92f, 0f));        // warm highlights
            _bloom = p.Add<Bloom>(true); _bloom.threshold.Override(0.95f); _bloom.intensity.Override(0.7f); _bloom.scatter.Override(0.65f);
            _vig = p.Add<Vignette>(true); _vig.intensity.Override(0.34f); _vig.smoothness.Override(0.45f); _vig.color.Override(new Color(0.05f, 0.02f, 0.01f));
            var grain = p.Add<FilmGrain>(true); grain.type.Override(FilmGrainLookup.Thin1); grain.intensity.Override(0.12f);
            var go = new GameObject("Global Volume"); go.transform.SetParent(transform, false);
            _vol = go.AddComponent<Volume>(); _vol.isGlobal = true; _vol.priority = 10f; _vol.sharedProfile = p;
            _fog = RenderSettings.fogColor;
        }

        void Start() { _world = WorldInfo.Layout != null && FindAnyObjectByType<WorldInfo>() != null; }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null && !data.renderPostProcessing) { data.renderPostProcessing = true; data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; }
            }
            var pc = PlayerController.Instance; if (pc == null) return;
            if (!_world)
            {
                // dungeons: a soft warm light rides with the hero (the classic dungeon-crawler light radius)
                if (_heroLight == null)
                {
                    _ca.colorFilter.value = new Color(1f, 0.9f, 0.78f);                 // warm torch-lit stone, not cold blue
                    _smh.shadows.value = new Vector4(1.05f, 0.98f, 0.92f, -0.02f);
                    _ca.postExposure.value = 0.45f;
                    _heroLight = new GameObject("Hero light").AddComponent<Light>(); _heroLight.transform.SetParent(pc.transform, false);
                    _heroLight.transform.localPosition = new Vector3(0f, 3f, 0f); _heroLight.type = LightType.Point;
                    _heroLight.range = 11f; _heroLight.intensity = 1.8f; _heroLight.color = new Color(1f, 0.82f, 0.62f); _heroLight.shadows = LightShadows.None;
                }
                return;
            }
            var look = For(WorldInfo.Layout.RegionAt(pc.transform.position.x, pc.transform.position.z));
            float k = 1f - Mathf.Exp(-0.8f * Time.unscaledDeltaTime);
            _tint = Color.Lerp(_tint, look.Tint, k); _fog = Color.Lerp(_fog, look.Fog, k);
            _ca.colorFilter.value = _tint;
            _ca.saturation.value = Mathf.Lerp(_ca.saturation.value, look.Sat, k);
            _ca.postExposure.value = Mathf.Lerp(_ca.postExposure.value, look.Exposure, k);
            RenderSettings.fogColor = _fog;
            if (cam != null && cam.clearFlags == CameraClearFlags.SolidColor) cam.backgroundColor = _fog;
        }
    }
}
