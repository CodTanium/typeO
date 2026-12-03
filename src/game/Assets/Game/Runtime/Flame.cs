using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// A living fire (graphics pass G4): the light flickers (two noise speeds = calm sway + quick crackle) and, when
    /// ShowFire is on, small additive flames and rising sparks are drawn at the light's foot. Sits on torch / campfire
    /// lights made by the world builder; edit Intensity / ShowFire in the Inspector.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public sealed class Flame : MonoBehaviour
    {
        public float Intensity = 2.5f, Flicker = 0.35f, FireHeight = 1.6f;
        public bool ShowFire = true;
        public static int Burning;   // for the game test
        Light _l; float _seed;

        void OnEnable() { Burning++; }
        void OnDisable() { Burning--; }

        void Start()
        {
            _l = GetComponent<Light>(); _seed = Random.value * 100f;
            if (ShowFire) MakeFire();
        }

        void Update()
        {
            float t = Time.time;
            float n = Mathf.PerlinNoise(_seed, t * 1.3f) * 0.6f + Mathf.PerlinNoise(_seed + 7f, t * 9f) * 0.4f;   // sway + crackle
            _l.intensity = Intensity * (1f - Flicker + Flicker * 2f * n);
        }

        void MakeFire()
        {
            var foot = transform.position + Vector3.down * FireHeight;
            Make("Flames", foot, new Color(1f, 0.55f, 0.15f, 0.8f), 0.9f, 0.5f, 1.2f, 0.35f, 30f, -0.15f);
            Make("Sparks", foot + Vector3.up * 0.3f, new Color(1f, 0.75f, 0.35f, 1f), 1.8f, 0.05f, 2.2f, 0.25f, 8f, -0.05f);
        }

        void Make(string name, Vector3 at, Color c, float life, float size, float speed, float radius, float rate, float gravity)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, true); go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);   // cone points up
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size); main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startColor = c; main.gravityModifier = gravity; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 200;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 12f; shape.radius = radius;
            var em = ps.emission; em.rateOverTime = rate;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.4f, 0.1f), 0.6f), new GradientColorKey(new Color(0.3f, 0.05f, 0f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 1.5f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Weather.SoftMaterial(c);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }
    }
}
