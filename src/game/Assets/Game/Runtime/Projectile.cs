using TypeO.Core;
using UnityEngine;
using UnityEngine.AI;

namespace TypeO
{
    /// <summary>Straight projectile; dodge i-frames avoid it, walls stop it.</summary>
    public sealed class Projectile : MonoBehaviour
    {
        HitSpec _hit; Actor _owner; Vector3 _dir; float _speed, _life = 3f;
        public static Projectile Fire(Vector3 pos, Vector3 dir, float speed, HitSpec hit, Actor owner)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.position = pos; go.transform.localScale = Vector3.one * 0.3f;
            go.GetComponent<MeshRenderer>().sharedMaterial = Fx.AddMat;
            var p = go.AddComponent<Projectile>();
            p._hit = hit; p._owner = owner; p._dir = dir.normalized; p._speed = speed;
            return p;
        }
        void Update()
        {
            float step = _speed * Time.deltaTime;
            if (Physics.Raycast(transform.position, _dir, out var wall, step, ~0, QueryTriggerInteraction.Ignore) && wall.collider.GetComponentInParent<Actor>() == null)
            { Destroy(gameObject); return; }
            transform.position += _dir * step;
            var pc = PlayerController.Instance;
            if (pc != null && pc.Actor.Alive)
            {
                var d = pc.transform.position + Vector3.up - transform.position;
                if (d.magnitude < pc.Actor.Radius + 0.3f) { pc.Actor.TakeHit(_hit, _owner, transform.position - _dir); Destroy(gameObject); return; }
            }
            if ((_life -= Time.deltaTime) <= 0f) Destroy(gameObject);
        }
    }
}
