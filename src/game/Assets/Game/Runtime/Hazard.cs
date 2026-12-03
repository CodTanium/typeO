using TypeO.Core;
using UnityEngine;
using UnityEngine.AI;

namespace TypeO
{
    /// <summary>Ground hazard (molten trail, fire pools): damages the player standing in it, twice per second.</summary>
    public sealed class Hazard : MonoBehaviour
    {
        float _radius, _dps, _life, _tick;
        public static Hazard Fire(Vector3 pos, float radius, float life, float dps)
        {
            var go = Fx.Shape(pos, Vector3.forward, radius, 360f, Fx.TeleMat, new Color(1f, 0.4f, 0f, 0.5f), life);
            go.GetComponent<FxFade>().Grow = 0f;
            var h = go.AddComponent<Hazard>(); h._radius = radius; h._life = life; h._dps = dps;
            return h;
        }
        void Update()
        {
            _life -= Time.deltaTime; _tick -= Time.deltaTime;
            if (_tick > 0f) return;
            _tick = 0.5f;
            var pc = PlayerController.Instance;
            if (pc == null || !pc.Actor.Alive) return;
            var d = pc.transform.position - transform.position; d.y = 0f;
            if (d.magnitude <= _radius) pc.Actor.TakeHit(new HitSpec { BaseDamage = _dps * 0.5f, Type = DamageType.Fire }, null, pc.transform.position);
        }
    }
}
