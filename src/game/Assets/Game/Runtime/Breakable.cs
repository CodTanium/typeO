using TypeO.Core;
using UnityEngine;
using UnityEngine.AI;

namespace TypeO
{
    /// <summary>
    /// Breakable prop (guide 4.4): has health, breaks into physics debris, optional explosion (barrels).
    /// Debris uses real Rigidbody physics and cleans itself up.
    /// </summary>
    [RequireComponent(typeof(Actor))]
    public sealed class Breakable : MonoBehaviour
    {
        public float Health = 15f; public bool Explodes; public float ExplodeRadius = 3.5f, ExplodeDamage = 30f;
        public Color DebrisColor = new Color(0.45f, 0.3f, 0.18f);
        public static int Broken;

        void Start()
        {
            var a = GetComponent<Actor>();
            a.Team = Team.Neutral; a.Radius = 0.5f; a.DisplayName = name;
            a.Init(new Stats().Set(StatId.MaxHealth, Health).Set(StatId.Mass, 3f));
            a.OnDeath += _ => Break();
        }

        void Break()
        {
            Broken++;
            var pos = transform.position;
            Sfx.Play(Explodes ? "explode" : "break_wood", pos, Explodes ? 1f : 0.8f, Explodes ? 0.7f : 1f);
            var size = GetComponent<Renderer>() != null ? GetComponent<Renderer>().bounds.size : Vector3.one;
            for (int i = 0; i < 8; i++)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Cube);
                d.transform.position = pos + Vector3.up * size.y * 0.5f + Random.insideUnitSphere * 0.3f;
                d.transform.localScale = size * Random.Range(0.18f, 0.32f);
                d.transform.rotation = Random.rotation;
                var mr = d.GetComponent<MeshRenderer>(); mr.sharedMaterial = GetComponent<MeshRenderer>() != null ? GetComponent<MeshRenderer>().sharedMaterial : mr.sharedMaterial;
                var rb = d.AddComponent<Rigidbody>(); rb.mass = 0.3f;
                rb.AddExplosionForce(Explodes ? 9f : 4f, pos, 3f, 0.6f, ForceMode.Impulse);
                d.layer = LayerMask.NameToLayer("Ignore Raycast");
                Object.Destroy(d, 3f + Random.value);
            }
            if (Explodes)
            {
                foreach (var t in Actor.Query(pos, Vector3.forward, ExplodeRadius, 360f, Team.Neutral))
                    t.TakeHit(new HitSpec { BaseDamage = ExplodeDamage, Type = DamageType.Fire, Force = 8f, PoiseDamage = 40f, Weight = 1f, ApplyBurnDps = 5f }, null, pos);
                Fx.Ring(pos, ExplodeRadius, new Color(1f, 0.5f, 0.1f)); CameraRig.Shake(0.5f);
            }
            Destroy(gameObject);
        }
    }
}
