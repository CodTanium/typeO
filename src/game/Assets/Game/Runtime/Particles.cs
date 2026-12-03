using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// Code-made particle bursts (no asset needed): hit sparks along the blow, blood drops with gravity, dust puffs.
    /// One pooled system per kind; Emit() with per-particle velocity keeps 40-enemy fights cheap.
    /// </summary>
    public static class Particles
    {
        static ParticleSystem _sparks, _blood, _dust;
        public static int Bursts;   // for the game test

        static ParticleSystem Make(string name, float gravity, float lifetime, Material mat)
        {
            var go = new GameObject("FX " + name); Object.DontDestroyOnLoad(go);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.playOnAwake = false; main.maxParticles = 2000;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = gravity; main.startLifetime = lifetime;
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.04f; r.lengthScale = 1f;
            return ps;
        }

        static ParticleSystem Sparks => _sparks != null ? _sparks : (_sparks = Make("sparks", 0.6f, 0.25f, Fx.AddMat));
        static ParticleSystem Blood => _blood != null ? _blood : (_blood = Make("blood", 2.2f, 0.6f, Fx.TeleMat));
        static ParticleSystem Dust
        {
            get
            {
                if (_dust != null) return _dust;
                _dust = Make("dust", -0.05f, 0.7f, Fx.TeleMat);
                _dust.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;
                return _dust;
            }
        }

        static void Emit(ParticleSystem ps, Vector3 pos, Vector3 dir, int count, float speed, float spread, Color c, float size)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                var v = (dir.normalized + Random.insideUnitSphere * spread).normalized * speed * Random.Range(0.5f, 1.2f);
                ep.position = pos + Random.insideUnitSphere * 0.1f; ep.velocity = v;
                ep.startColor = c; ep.startSize = size * Random.Range(0.6f, 1.3f);
                ps.Emit(ep, 1);
            }
            Bursts++;
        }

        /// <summary>A blade hit: sparks in the blow direction (more for heavy hits), plus blood for living flesh.</summary>
        public static void Hit(Vector3 pos, Vector3 blowDir, float weight, bool flesh, bool crit)
        {
            blowDir.y = Mathf.Max(0.2f, blowDir.y);
            Emit(Sparks, pos, blowDir, (int)(8 + 14 * weight) + (crit ? 10 : 0), 7f + 6f * weight, 0.6f, crit ? new Color(1f, 0.85f, 0.3f) : new Color(1f, 0.6f, 0.25f), 0.08f);
            if (flesh) Emit(Blood, pos, blowDir + Vector3.up * 0.6f, (int)(6 + 10 * weight), 3.5f + 2f * weight, 0.7f, new Color(0.35f, 0.02f, 0.02f, 0.9f), 0.12f);
        }

        public static void Puff(Vector3 pos, float amount)
        {
            Emit(Dust, pos + Vector3.up * 0.1f, Vector3.up, Mathf.Max(2, (int)(6 * amount)), 1.2f, 1.2f, new Color(0.45f, 0.4f, 0.33f, 0.35f), 0.6f * Mathf.Max(0.5f, amount));
        }
    }
}
