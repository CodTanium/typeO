using TypeO.Core;
using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// Regional weather (open world): snow in Frostreach, rain in the Sunken Mire and Gloamwood, drifting embers in the
    /// Ashen Reach, clear skies over Thornwick. A box of particles rides above the player; when the region changes the old
    /// weather fades out and the new one fades in over a few seconds (no hard switch at the border).
    /// Added by WorldInfo, so every open-world scene gets it with no setup.
    /// </summary>
    public sealed class Weather : MonoBehaviour
    {
        public enum Kind { Clear, Rain, Snow, Embers }
        public static Kind Current { get; private set; }
        public static int LiveParticles { get; private set; }
        public float FadeSeconds = 3f;

        ParticleSystem _rain, _snow, _embers;
        float _wRain, _wSnow, _wEmbers;   // 0..1 blend per kind

        void Start()
        {
            _rain = Make("Rain", new Color(0.55f, 0.62f, 0.75f, 0.35f), 1.1f, 0.6f, 0.04f, 18f, true);
            _snow = Make("Snow", new Color(0.9f, 0.95f, 1f, 0.8f), 0.04f, 7f, 0.09f, 1.5f, false);
            _embers = Make("Embers", new Color(1f, 0.45f, 0.12f, 0.9f), -0.03f, 5f, 0.08f, 0.8f, false);
        }

        ParticleSystem Make(string name, Color c, float gravity, float life, float size, float speed, bool streak)
        {
            var go = new GameObject("Weather " + name); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.playOnAwake = false; main.maxParticles = 3000;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = gravity;
            main.startLifetime = life; main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.7f, speed); main.startColor = c;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(44f, 1f, 44f);
            shape.rotation = new Vector3(90f, 0f, 0f);   // box emits along its local +Z: turned to point down
            var em = ps.emission; em.rateOverTime = 0f;
            var noise = ps.noise; noise.enabled = !streak; noise.strength = 0.6f; noise.frequency = 0.3f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SoftMaterial(c);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            if (streak) { r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.06f; r.lengthScale = 2f; }
            ps.Play();
            return ps;
        }

        /// <summary>Additive material with the soft round dot: weather, flames, sparks.</summary>
        public static Material SoftMaterial(Color c)
        {
            var m = new Material(Fx.AddMat); m.SetColor("_BaseColor", c); m.color = c; m.mainTexture = Dot;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", Dot);
            return m;
        }
        static Texture2D _dot;
        /// <summary>Soft round flake (made in code, no asset): bright centre fading to clear, so particles are not squares.</summary>
        static Texture2D Dot
        {
            get
            {
                if (_dot != null) return _dot;
                const int n = 32; _dot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "WeatherDot" };
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
                    float a = Mathf.Clamp01(1f - d); a *= a;
                    _dot.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
                _dot.Apply(); return _dot;
            }
        }

        public static Kind For(Region r) => r switch
        {
            Region.Frostreach => Kind.Snow, Region.SunkenMire => Kind.Rain, Region.Gloamwood => Kind.Rain,
            Region.AshenReach => Kind.Embers, _ => Kind.Clear
        };

        void LateUpdate()
        {
            var pc = PlayerController.Instance; var layout = WorldInfo.Layout;
            if (pc == null || layout == null || _rain == null) return;
            var p = pc.transform.position;
            Current = For(layout.RegionAt(p.x, p.z));
            float k = Time.deltaTime / Mathf.Max(0.1f, FadeSeconds);
            _wRain = Mathf.MoveTowards(_wRain, Current == Kind.Rain ? 1f : 0f, k);
            _wSnow = Mathf.MoveTowards(_wSnow, Current == Kind.Snow ? 1f : 0f, k);
            _wEmbers = Mathf.MoveTowards(_wEmbers, Current == Kind.Embers ? 1f : 0f, k);
            Place(_rain, p, 16f, 900f * _wRain * Settings.WeatherAmount);
            Place(_snow, p, 12f, 350f * _wSnow * Settings.WeatherAmount);
            Place(_embers, p, 0.5f, 60f * _wEmbers * Settings.WeatherAmount);
            LiveParticles = _rain.particleCount + _snow.particleCount + _embers.particleCount;
        }

        static void Place(ParticleSystem ps, Vector3 player, float height, float rate)
        {
            ps.transform.position = player + Vector3.up * height;
            var em = ps.emission; em.rateOverTime = rate;
        }
    }
}
